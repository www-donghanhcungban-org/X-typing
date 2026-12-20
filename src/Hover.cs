using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Globalization;

namespace XTyping
{
    internal sealed class Hit
    {
        public string Word;
        public Rectangle Area;
        public Alphabet Code;
        public Func<string,bool> Replace;
        public IntPtr External;
        internal static bool Part(char ch, Alphabet code) =>
            char.IsLetter(ch) || char.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark ||
            ((code == Alphabet.Tcvn || code == Alphabet.Vni) && ch >= 0xA1 && ch <= 0xFF);

        public static Hit InEditor(Editor editor, int index)
        {
            string text = editor.Text;
            var code = editor.Code;
            if (index < 0 || index >= text.Length || !Part(text[index],code) || editor.SelectionLength != 0) return null;
            int start = index, end = index + 1;
            while (start > 0 && Part(text[start - 1],code)) --start;
            while (end < text.Length && Part(text[end],code)) ++end;
            if (end - start > 32 || (start > 0 && (char.IsDigit(text[start - 1]) || text[start - 1] == '_')) ||
                (end < text.Length && (char.IsDigit(text[end]) || text[end] == '_'))) return null;
            string segment = text.Substring(start,end - start);
            Point pos = editor.GetPositionFromCharIndex(start);
            Point last = editor.GetPositionFromCharIndex(end - 1);
            int width = TextRenderer.MeasureText(segment,editor.Font,Size.Empty,TextFormatFlags.NoPadding).Width;
            if (pos.Y != last.Y) return null;
            return new Hit
            {
                Word = Legacy.Decode(segment,code),
                Code = code,
                Area = new Rectangle(editor.PointToScreen(pos),new Size(width,editor.Font.Height + 2)),
                Replace = choice =>
                {
                    if (editor.IsDisposed || editor.ReadOnly || editor.Code != code || text != editor.Text) return false;
                    editor.Forget();
                    editor.Focus();
                    editor.Select(start,end - start);
                    editor.SelectedText = Legacy.Encode(choice,code);
                    return true;
                }
            };
        }
    }

    internal sealed class WordPopup : Form
    {
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= 0x08000000 | 0x80; // no activation, tool window
                return p;
            }
        }
        public WordPopup()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.FromArgb(19,40,58);
            Padding = new Padding(1);
        }
        public void Present(Hit hit, Choices choices, Action<string> select, Action close)
        {
            SuspendLayout();
            while (Controls.Count != 0) Controls[0].Dispose();
            int scale = Math.Max(1,TextRenderer.MeasureText("Ág",Font).Height);
            int row = scale + 16, width = Math.Max(330,scale * 21);
            int n = Math.Max(choices.Vi.Count,choices.En.Count);
            ClientSize = new Size(width,2 + row * (n + 1));
            int half = (width - 2) / 2;
            for (int col = 0; col < 2; ++col)
            {
                var list = col == 0 ? choices.Vi : choices.En;
                int x = 1 + col * half;
                var label = new Label { Text = col == 0 ? "  Tiếng Việt" : "  English", ForeColor = Color.White,
                    TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI",10,FontStyle.Bold) };
                label.SetBounds(x,1,half - (col == 1 ? row : 0),row);
                Controls.Add(label);
                for (int j = 0; j < n; ++j)
                {
                    string item = j < list.Count ? list[j] : "";
                    var button = new Button
                    {
                        Text = item == "" ? (j == 0 ? "—" : "") : item, Enabled = item.Length > 0,
                        AutoEllipsis = true, ForeColor = ForeColor, BackColor = col == 0 ? Color.FromArgb(230,249,243) : Color.White,
                        FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI",10.5f), Cursor = Cursors.Hand,
                        TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8,0,0,0)
                    };
                    button.FlatAppearance.BorderSize = 0;
                    button.FlatAppearance.MouseOverBackColor = Color.FromArgb(155,225,208);
                    button.SetBounds(x,1+(j+1)*row,half,row);
                    button.Click += (s,e) => select(item);
                    Controls.Add(button);
                }
            }
            var dismiss = new Button { Text = "×", AccessibleName = "Đóng gợi ý", ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI",11), Cursor = Cursors.Hand };
            dismiss.FlatAppearance.BorderSize = 0;
            dismiss.SetBounds(width-row-1,1,row,row);
            dismiss.Click += (s,e) => close();
            Controls.Add(dismiss);
            var desktop = Screen.FromRectangle(hit.Area).WorkingArea;
            int left = Math.Max(desktop.Left,Math.Min(hit.Area.Left, desktop.Right - Width));
            int top = hit.Area.Bottom + 3;
            if (top + Height > desktop.Bottom) top = Math.Max(desktop.Top,hit.Area.Top - Height - 3);
            Location = new Point(left,top);
            ResumeLayout(true);
            Show();
        }
    }

    internal sealed partial class MainWindow
    {
        readonly Timer dwell = new Timer { Interval = 95 };
        WordPopup popup;
        Point lastPointer;
        Hit active;
        int still, hoverVersion, awayTicks;
        bool fetching;
        CheckBox hover, outside, useSpelling;
        void SetupHover(Panel page)
        {
            hover = Check(page,"Rê chuột để gợi ý",34,531,185);
            hover.Checked = true;
            outside = Check(page,"Cả ứng dụng khác",226,531,203);
            hover.CheckedChanged += (s,e) => { outside.Enabled = hover.Checked; Dismiss(); };
            outside.CheckedChanged += (s,e) =>
            {
                Dismiss();
                notice.Text = outside.Checked ? "Cần bật bộ gõ Windows. Chỉ đọc từ dưới chuột trong ô soạn thảo hỗ trợ." : "";
            };
            Pad.TextChanged += (s,e) => Dismiss();
            Pad.KeyDown += (s,e) => Dismiss();
            Pad.MouseDown += (s,e) => Dismiss();
            dwell.Tick += (s,e) => PollHover();
            if (!testing) dwell.Start();
        }
        void StopHover() { dwell.Dispose(); Dismiss(); popup?.Dispose(); }
        void Dismiss()
        {
            hoverVersion++;
            active = null;
            still = -1;
            if (popup != null && !popup.IsDisposed) popup.Hide();
        }
        async void PollHover()
        {
            Point pos = Cursor.Position;
            if (active != null)
            {
                bool valid = active.External == IntPtr.Zero ? ContainsFocus && Pad.Visible :
                    windows.Enabled && windows.IsForeground(active.External);
                if (valid && (Rectangle.Inflate(active.Area,6,8).Contains(pos) ||
                    Rectangle.Inflate(popup.Bounds,5,6).Contains(pos))) { awayTicks = 0; return; }
                // Allow a diagonal path to the second column from a short word.
                if (valid && ++awayTicks < 4 && MouseButtons == MouseButtons.None) return;
                Dismiss();
            }
            if (lastPointer != pos) { lastPointer = pos; still = 0; return; }
            if (fetching || !hover.Checked || still < 0 || ++still < 4 || MouseButtons != MouseButtons.None) return;
            still = -1;
            Hit hit = null;
            if (Pad.Visible && ContainsFocus && Pad.RectangleToScreen(Pad.ClientRectangle).Contains(pos))
            {
                int i = Pad.GetCharIndexFromPosition(Pad.PointToClient(pos));
                hit = Hit.InEditor(Pad,i);
                if (hit == null && i > 0) hit = Hit.InEditor(Pad,i-1);
            }
            else if (outside.Checked && windows.Enabled && !windows.Paused)
            {
                int ticket = hoverVersion;
                fetching = true;
                try { hit = await Task.Run(() => windows.AtPoint(pos)); }
                catch (Exception) { return; }
                finally { fetching = false; }
                if (ticket != hoverVersion || IsDisposed || !windows.Enabled || Cursor.Position != pos) return;
            }
            if (hit == null || !hit.Area.Contains(pos)) return;
            Choices supplemental = null;
            if (useSpelling.Checked)
            {
                int ticket = hoverVersion;
                fetching = true;
                try
                {
                    var query = Task.Run(() => WindowsSpelling.Candidates(hit.Word));
                    if (await Task.WhenAny(query,Task.Delay(280)) == query) supplemental = await query;
                }
                catch (Exception) { /* Keep the local suggestions if proofing is unavailable. */ }
                finally { fetching = false; }
                if (IsDisposed || ticket != hoverVersion || Cursor.Position != pos) return;
            }
            var options = engine.Suggest(hit.Word,supplemental);
            if (options.En.Count + options.Vi.Count == 0) return;
            if (popup == null) popup = new WordPopup();
            active = hit;
            awayTicks = 0;
            popup.Present(hit,options,Pick,Dismiss);
        }
        async void Pick(string choice)
        {
            Hit hit = active;
            Dismiss();
            if (hit == null) return;
            if (hit.External == IntPtr.Zero)
            {
                if (hit.Replace(choice)) notice.Text = "Đã thay từ. Nhấn Ctrl+Z để hoàn tác.";
                return;
            }
            if (!windows.Enabled || !outside.Checked) return;
            windows.Reset();
            bool changed = false;
            try { changed = await Task.Run(() => hit.Replace(choice)); }
            catch (Exception) { /* UIA target changed; never guess a selection. */ }
            if (!IsDisposed && !changed) notice.Text = "Không xác nhận được vùng chọn bên ngoài. Đã hủy thay từ.";
        }
    }
}
