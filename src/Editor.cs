using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace XTyping
{
    internal sealed class Editor : RichTextBox, IProofed
    {
        readonly Session session;
        readonly Bilingual engine;
        public Alphabet Code { get; set; }
        int expectedCaret = -1;
        readonly Sentence sentence = new Sentence();

        public Editor(Bilingual engine)
        {
            this.engine = engine;
            session = new Session(engine);
            DetectUrls = false;
            BorderStyle = BorderStyle.None;
            HideSelection = false;
            ScrollBars = RichTextBoxScrollBars.Vertical;
            ShortcutsEnabled = true;
        }
        public Proofreader Proof;
        int stamp;
        // Called on the thread of the proofreader. The answer comes from the thread of this control.
        public bool? Amend(IDictionary<long, string> words, int when)
        {
            if (!IsHandleCreated || IsDisposed) return false;
            bool changed = false;
            int taken = 0; // 1: by this control, 2: given up
            IAsyncResult call;
            try
            {
                call = BeginInvoke(new Action(() =>
                {
                    if (Interlocked.CompareExchange(ref taken, 1, 0) != 0) return;
                    if (when != stamp || ReadOnly || SelectionLength > 0 || SelectionStart != expectedCaret) return;
                    Edit edit = session.Amend(words);
                    if (edit == null) return;
                    Change(edit);
                    changed = true;
                }));
            }
            catch (InvalidOperationException) { return false; /* The window was closed meanwhile. */ }
            if (call.AsyncWaitHandle.WaitOne(3000)) return changed;
            // A window that is busy for so long is asked again; the change must not come after that.
            if (Interlocked.CompareExchange(ref taken, 2, 0) == 0) return null;
            return call.AsyncWaitHandle.WaitOne(3000) && changed;
        }
        public Func<bool> LocalToggle;
        // Consume Ctrl+Space before Windows translates it into a character.
        public override bool PreProcessMessage(ref Message msg)
        {
            if (msg.Msg == 0x100 && msg.WParam.ToInt32() == (int)Keys.Space && ModifierKeys == Keys.Control)
            {
                if ((msg.LParam.ToInt64() & (1L << 30)) != 0 || LocalToggle?.Invoke() == true) return true;
            }
            return base.PreProcessMessage(ref msg);
        }
        public void Forget()
        {
            expectedCaret = -1;
            stamp++;
            session.Reset();
            sentence.Forget();
        }
        protected override void OnMouseDown(MouseEventArgs e) { Forget(); base.OnMouseDown(e); }
        protected override void OnLostFocus(EventArgs e) { Forget(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Modifiers == Keys.None && e.KeyCode == Keys.F9 && session.Active &&
                SelectionLength == 0 && SelectionStart == expectedCaret)
            {
                Change(session.Toggle());
                e.SuppressKeyPress = true;
                return;
            }
            // The control inserts the new line before OnKeyPress is called.
            if (e.KeyCode == Keys.Enter && !e.Control && !e.Alt && !ReadOnly && engine.Vietnamese &&
                SelectionLength == 0 && SelectionStart == expectedCaret)
            {
                Edit settled = session.Settle('\n', true);
                if (settled != null) Change(settled);
            }
            if (e.Control || e.Alt || e.KeyCode == Keys.Delete ||
                (e.KeyCode >= Keys.PageUp && e.KeyCode <= Keys.Down)) Forget();
            base.OnKeyDown(e);
        }
        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            if (!ReadOnly && (ModifierKeys & (Keys.Control | Keys.Alt)) == 0)
                e.Handled = Feed(e.KeyChar);
            base.OnKeyPress(e);
        }
        public bool Feed(char key)
        {
            if (!engine.Vietnamese) { Forget(); return false; }
            if (expectedCaret != SelectionStart || SelectionLength > 0)
            {
                Forget();
                string text = Text;
                int caret = Math.Min(SelectionStart, text.Length), from = Math.Max(0, caret - 40);
                string before = (from > 0 ? "\uFFFF" : "") + text.Substring(from, caret - from);
                sentence.Seed(before);
                session.Join(before, Code);
            }
            if (!session.Active && !session.Literally && SelectionLength == 0 && Code == Alphabet.Unicode &&
                "sfrxjzwaeod".IndexOf(char.ToLowerInvariant(key)) >= 0) Reopen(key);
            Edit edit = null;
            bool active = session.Active;
            if (char.IsLetter(key))
            {
                if (sentence.Letter(key, !active) && engine.Capitals && !session.Literally) key = char.ToUpperInvariant(key);
                if (sentence.Raised && session.Camel(key)) session.Lower();
                if (Bilingual.IsLatin(key)) edit = session.Letter(key, Code, sentence.Raised);
                else session.End();
            }
            else if (key == '\b')
            {
                edit = session.Backspace();
                if (!session.Restored) sentence.Erase(active, session.Active || session.Stranded);
            }
            else
            {
                if (sentence.Unwanted(key, session.IsAddress)) session.Lower();
                sentence.Other(key);
                if (char.IsDigit(key) || key == '@' || key == '_')
                {
                    edit = session.Literal();
                    edit.Insert += key;
                }
                else if (" ,.;:!?".IndexOf(key) >= 0) edit = session.Commit(key);
                else
                {
                    edit = session.Settle(key, true);
                    // Tab is left to the control.
                    if (edit != null && char.IsControl(key)) { Change(edit); Forget(); return false; }
                    if (edit != null) edit.Insert += key;
                }
            }
            // The control handles the key itself and the caret moves by one.
            if (edit == null) expectedCaret = SelectionStart + (key == '\b' ? -1 : 1);
            else Change(edit);
            if (" ,.;:!?".IndexOf(key) >= 0) Proof?.Note(this, session.Review(), stamp);
            return edit != null;
        }
        // Marks can be added to the word that ends at the caret, wherever it came from.
        void Reopen(char key)
        {
            string text = Text;
            int end = SelectionStart, start = end;
            if (end > text.Length || (end < text.Length && char.IsLetterOrDigit(text[end]))) return;
            while (start > 0 && char.IsLetter(text[start - 1])) start--;
            if (start == end || (start > 0 && (char.IsDigit(text[start - 1]) || "_@".IndexOf(text[start - 1]) >= 0))) return;
            if (session.Adopt(text.Substring(start, end - start), key)) expectedCaret = end;
        }
        void Change(Edit edit)
        {
            if (edit.Remove > SelectionStart) { Forget(); return; }
            if (edit.Remove != 0) Select(SelectionStart - edit.Remove, edit.Remove);
            SelectedText = edit.Insert;
            expectedCaret = SelectionStart;
        }
    }
}
