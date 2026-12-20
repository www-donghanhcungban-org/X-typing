using System;
using System.Drawing;
using System.Windows.Forms;

namespace XTyping
{
    internal sealed class Editor : RichTextBox
    {
        readonly Session session;
        readonly Bilingual engine;
        public Alphabet Code { get; set; }
        int expectedCaret = -1;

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
        public void Forget()
        {
            expectedCaret = -1;
            session.Reset();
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
            if (engine.Mode == Mode.Literal) { Forget(); return false; }
            if (expectedCaret != SelectionStart || SelectionLength > 0) Forget();
            Edit edit;
            if (Bilingual.IsLatin(key)) edit = session.Letter(key, Code);
            else if (key == '\b') edit = session.Backspace();
            else if (char.IsDigit(key) || key == '@' || key == '_')
            {
                edit = session.Literal();
                edit.Insert += key;
            }
            else
            {
                session.End(key == ' ');
                expectedCaret = SelectionStart + 1;
                return false;
            }
            if (edit == null) { expectedCaret = SelectionStart + 1; return false; }
            Change(edit);
            return true;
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
