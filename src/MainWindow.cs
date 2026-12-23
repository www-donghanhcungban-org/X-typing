using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

[assembly:System.Reflection.AssemblyTitle("X-Typing")]
[assembly:System.Reflection.AssemblyVersion("1.6.1.0")]
[assembly:System.Reflection.AssemblyInformationalVersion("1.6.1")]
namespace XTyping
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var mutex = new System.Threading.Mutex(true, @"Local\XTypingDesktop", out bool first))
            {
                bool trayOnly = Environment.GetCommandLineArgs().Contains("--tray");
                if (!first)
                {
                    if (!trayOnly) MessageBox.Show("X-Typing đã chạy. Mở từ khay hệ thống.", "X-Typing");
                    return;
                }
                using (var window = new MainWindow(startHidden: trayOnly)) Application.Run(window);
            }
        }
    }

    internal sealed partial class MainWindow : Form
    {
        static readonly Color Ink = Color.FromArgb(19, 40, 58);
        static readonly Color Soft = Color.FromArgb(75, 98, 118);
        static readonly Color Accent = Color.FromArgb(0, 111, 93);
        static readonly Color Fog = Color.FromArgb(242, 246, 249);
        static readonly Color Mint = Color.FromArgb(213, 244, 234);
        static readonly Color Sea = Color.FromArgb(27, 64, 78);
        static readonly string RulesPath = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "X-Typing", "words.txt");
        readonly Bilingual engine = new Bilingual();
        readonly WindowsInput windows;
        readonly Panel[] pages = new Panel[4];
        readonly Button[] links = new Button[4];
        readonly string[] fonts = FontFamily.Families.Select(f => f.Name)
            .OrderBy(s => s, StringComparer.CurrentCultureIgnoreCase).ToArray();
        readonly Timer clock = new Timer { Interval = 600 };
        NotifyIcon tray;
        Button power, updateButton;
        Action checkUpdates;
        Label status, notice;
        ComboBox code, face;
        internal Editor Pad { get; private set; }
        bool testing;
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);

        static Font Ui(float size, bool bold = false) => new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
        static Label TextAt(Control parent, string text, int x, int y, int w, int h,
                            float size = 10, Color? color = null, bool bold = false)
        {
            var label = new Label { Text = text, Font = Ui(size, bold), ForeColor = color ?? Ink,
                BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false, AutoEllipsis = true };
            label.SetBounds(x,y,w,h);
            parent.Controls.Add(label);
            return label;
        }
        static Button ActionAt(Control parent, string text, int x, int y, int w, Action action, bool primary = false)
        {
            var button = new Button { Text = text, Cursor = Cursors.Hand, Font = Ui(10, true),
                BackColor = primary ? Accent : Color.White, ForeColor = primary ? Color.White : Ink,
                FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false };
            button.FlatAppearance.BorderSize = 0;
            button.SetBounds(x,y,w,40);
            button.Click += (sender, e) => action();
            parent.Controls.Add(button);
            return button;
        }
        static ComboBox Options(Control parent, string label, int x, int y, int width, string[] choices, int selected = 0)
        {
            TextAt(parent, label, x, y, width, 24, 9.5f, Soft, true);
            var box = new ComboBox { AccessibleName = label, DropDownStyle = ComboBoxStyle.DropDownList,
                Font = Ui(11), FlatStyle = FlatStyle.Flat, MaxDropDownItems = 12, IntegralHeight = true };
            box.Items.AddRange(choices);
            box.SelectedIndex = Math.Max(selected, 0);
            box.SetBounds(x,y + 26,width,32);
            parent.Controls.Add(box);
            return box;
        }
        static T Card<T>(Control parent, T box, string title, int x, int y, int w, int h) where T : RichTextBox
        {
            var card = new Panel { BackColor = Color.White, Padding = new Padding(18,14,14,14) };
            card.SetBounds(x,y,w,h);
            box.AccessibleName = title;
            box.Dock = DockStyle.Fill;
            box.BorderStyle = BorderStyle.None;
            box.BackColor = Color.White;
            box.ForeColor = Ink;
            box.DetectUrls = false;
            box.Font = Ui(14);
            box.ScrollBars = RichTextBoxScrollBars.Vertical;
            card.Controls.Add(box);
            parent.Controls.Add(card);
            return box;
        }
        static CheckBox Check(Control p, string name, int x, int y, int w)
        {
            var b = new CheckBox { Text = name, Font = Ui(10), ForeColor = Ink, Cursor = Cursors.Hand };
            b.SetBounds(x,y,w,30);
            p.Controls.Add(b);
            return b;
        }
        Icon viIcon, offIcon;
        static Icon Badge(string symbol = "X")
        {
            using (var bmp = new Bitmap(48,48))
            using (var g = Graphics.FromImage(bmp))
            using (var f = Ui(25,true))
            {
                g.Clear(Accent);
                g.DrawString(symbol, f, Brushes.White, new RectangleF(0,-1,48,48),
                    new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
                IntPtr native = bmp.GetHicon();
                try { return (Icon)Icon.FromHandle(native).Clone(); }
                finally { DestroyIcon(native); }
            }
        }
        bool hideFirstShow;
        internal event Action Started;

        protected override void SetVisibleCore(bool value)
        {
            if (value && hideFirstShow)
            {
                // Application.Run requests a visible main form. Create only its
                // handle for hotkeys and dispatch startup on the UI message loop.
                hideFirstShow = false;
                if (!IsHandleCreated) CreateHandle();
                BeginInvoke(new Action(() => Started?.Invoke()));
                return;
            }
            base.SetVisibleCore(value);
        }

        readonly string settingsKey;
        public MainWindow(bool testing = false, bool startHidden = false, string testSettingsKey = null)
        {
            this.testing = testing;
            settingsKey = testing ? testSettingsKey : @"Software\X-Typing";
            windows = new WindowsInput(engine);
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96,96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "X-Typing  •  Tiếng Việt";
            Icon = Badge();
            Font = Ui(10);
            ClientSize = new Size(940,620);
            BackColor = Fog;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            AutoScroll = true;
            var side = new Panel { BackColor = Ink };
            side.SetBounds(0,0,208,620);
            Controls.Add(side);
            TextAt(side,"X-Typing",22,21,170,51,21,Color.White,true);
            TextAt(side,"TELEX   /   TIẾNG VIỆT",25,70,175,21,9,Color.FromArgb(119,222,195),true);
            string[] labels = {"Soạn thảo", "Chuyển mã", "Từ điển riêng", "Trợ lý AI"};
            for (int i = 0; i < pages.Length; i++)
            {
                int index = i;
                var p = pages[i] = new Panel { BackColor = Fog };
                p.SetBounds(208,0,732,572);
                Controls.Add(p);
                var link = links[i] = ActionAt(side,labels[i],14,112 + 48*i,180,() => Navigate(index));
                link.Height = 44;
                link.TextAlign = ContentAlignment.MiddleLeft;
                link.Padding = new Padding(12,0,0,0);
            }
            TextAt(side,"BỘ GÕ WINDOWS",22,368,166,27,9,Color.FromArgb(147,180,190),true);
            power = ActionAt(side,"Bật toàn hệ thống",18,403,172,ToggleSystem,true);
            status = TextAt(side,"Chỉ gõ trong X-Typing",21,447,171,64,9.5f,Color.White);
            updateButton = ActionAt(side,"Cập nhật",18,513,172,() => { if (checkUpdates != null) checkUpdates(); });
            updateButton.Height = 36;
            TextAt(side,"Ctrl+Alt+F8  Gõ trực tiếp\nCtrl+Alt+F7  Gõ nhanh",21,312,181,50,9.5f,Color.White);
            TextAt(side,"1.6.1  •  Telex",21,557,169,32,9,Color.FromArgb(180,203,215));
            notice = TextAt(this,"",242,567,660,40,9.5f,Accent,true);
            BuildPad(pages[0]);
            BuildConversion(pages[1]);
            BuildDictionary(pages[2]);
            BuildAssistant(pages[3]);
            SetupHover(pages[0]);
            Navigate(0);
            hideFirstShow = startHidden;
            Started += () =>
            {
                if (!testing && !windows.Enabled) ToggleSystem();
                if (Visible) Pad.Focus();
            };
            if (!startHidden) Shown += (sender,e) => Started?.Invoke();
            if (!testing) SetTray();
            ResumeLayout(true);
        }

        internal void Navigate(int page)
        {
            Dismiss();
            for (int i = 0; i < pages.Length; ++i)
            {
                pages[i].Visible = i == page;
                links[i].BackColor = i == page ? Mint : Ink;
                links[i].ForeColor = i == page ? Ink : Color.White;
            }
            notice.Text = "";
            if (page == 0) Pad.Focus();
        }
        void Heading(Panel p, string title, string detail)
        {
            TextAt(p,title,30,20,676,52,21,Ink,true);
            TextAt(p,detail,33,74,670,32,10,Soft);
        }
        void SetTray()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Mở X-Typing", null, (s,e) => RestoreWindow());
            var language = menu.Items.Add("", null, (s,e) => ToggleVietnamese());
            menu.Opening += (s,e) => language.Text = (engine.Vietnamese ? "Tắt" : "Bật") + " tiếng Việt    Ctrl+Space";
            correction = new ToolStripMenuItem("Tự sửa từ sai") { Checked = engine.AutoCorrect };
            correction.Click += (s,e) => correctBox.Checked = !correctBox.Checked;
            menu.Items.Add(correction);
            menu.Items.Add("Gõ nhanh Unicode", null, (s,e) => ShowQuickEntry());
            var toggle = menu.Items.Add("Bật gõ toàn hệ thống", null, (s,e) => ToggleSystem());
            menu.Opening += (s,e) => toggle.Text = windows.Enabled ? "Tắt gõ toàn hệ thống" : "Bật gõ toàn hệ thống";
            var login = new ToolStripMenuItem("Khởi động cùng Windows");
            const string key = @"Software\Microsoft\Windows\CurrentVersion\Run";
            string command = "\"" + Application.ExecutablePath + "\" --tray";
            try
            {
                using (var run = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(key))
                    login.Checked = command.Equals(run?.GetValue("X-Typing"));
            }
            catch (Exception) { login.Enabled = false; }
            login.Click += (s,e) =>
            {
                try
                {
                    using (var run = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(key))
                    {
                        if (login.Checked) run.DeleteValue("X-Typing",false);
                        else run.SetValue("X-Typing",command);
                        login.Checked = !login.Checked;
                    }
                }
                catch (Exception ex) { MessageBox.Show(ex.Message,"X-Typing"); }
            };
            string folder = Path.GetDirectoryName(RulesPath);
            string disabled = Path.Combine(folder,"background.disabled");
            RunInBackground = !File.Exists(disabled);
            var background = new ToolStripMenuItem("Chạy nền khi đóng cửa sổ") { Checked = RunInBackground };
            background.Click += (s,e) =>
            {
                try
                {
                    if (RunInBackground)
                    {
                        Directory.CreateDirectory(folder);
                        File.WriteAllText(disabled,"");
                    }
                    else File.Delete(disabled);
                    background.Checked = RunInBackground = !RunInBackground;
                }
                catch (Exception ex) { MessageBox.Show(ex.Message,"X-Typing"); }
            };
            menu.Items.Add(background);
            menu.Items.Add(login);
            AddUpdates(menu);
            menu.Items.Add("Thoát hoàn toàn", null, (s,e) => ExitCompletely());
            viIcon = Badge("V");
            offIcon = Badge("–");
            tray = new NotifyIcon { Icon = engine.Vietnamese ? viIcon : offIcon, Text = "X-Typing", ContextMenuStrip = menu, Visible = true };
            tray.DoubleClick += (s,e) => RestoreWindow();
            Resize += (s,e) => { if (WindowState == FormWindowState.Minimized) Hide(); };
            clock.Tick += (s,e) => status.Text = windows.Status;
            clock.Start();
        }
        internal bool RunInBackground { get; set; } = true;
        bool exiting, backgroundHintShown;
        internal static bool ShouldHide(CloseReason reason, bool enabled, bool exitRequested) =>
            reason == CloseReason.UserClosing && enabled && !exitRequested;

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel || !ShouldHide(e.CloseReason,RunInBackground,exiting)) return;
            e.Cancel = true;
            Dismiss();
            Hide();
            if (!backgroundHintShown)
            {
                backgroundHintShown = true;
                tray?.ShowBalloonTip(3500,"X-Typing đang chạy nền",
                    "Nhấp đúp biểu tượng ở khay để mở lại. Nhấp phải và chọn Thoát hoàn toàn để tắt.",
                    ToolTipIcon.Info);
            }
        }
        internal void ExitCompletely()
        {
            exiting = true;
            Close();
            exiting = false;
        }
        internal void RestoreWindow() { Show(); WindowState = FormWindowState.Normal; Activate(); }
        void ToggleSystem()
        {
            try
            {
                if (windows.Enabled) { UnbindKeys(); windows.Dispose(); }
                else
                {
                    windows.Start();
                }
                power.Text = windows.Enabled ? "Tắt toàn hệ thống" : "Bật toàn hệ thống";
                power.BackColor = windows.Enabled ? Mint : Accent;
                power.ForeColor = windows.Enabled ? Ink : Color.White;
                status.Text = windows.Status;
                UpdateTray();
                notice.Text = windows.Enabled ? "Tự động gõ cả Terminal. Tắt bộ gõ trước khi nhập mật khẩu trong Terminal." : "Đã tắt gõ ngoài ứng dụng.";
                if (windows.Enabled) BindKeys();
            }
            catch (Win32Exception ex) { notice.Text = "Windows chưa cho phép bật bộ gõ. " + ex.Message; }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                StopHover();
                UnbindKeys();
                quick?.Close();
                clock.Dispose();
                windows.Dispose();
                proof?.Dispose();
                engine.Journal?.Dispose();
                if (tray != null) { tray.Visible = false; tray.ContextMenuStrip.Dispose(); tray.Dispose(); viIcon.Dispose(); offIcon.Dispose(); }
            }
            base.Dispose(disposing);
        }

        void SetFace(RichTextBox box, string name, float size)
        {
            if (string.IsNullOrEmpty(name)) return;
            try
            {
                using (var probe = new Font(name, size))
                {
                    if (box.Font.Name != probe.Name || box.Font.Size != size) box.Font = (Font)probe.Clone();
                }
            }
            catch (ArgumentException) { notice.Text = "Font này không hỗ trợ kiểu chữ thường."; }
        }
        ToolStripMenuItem correction;
        CheckBox correctBox;
        void UpdateTray()
        {
            string name = engine.Vietnamese ? "Tiếng Việt" : "Tiếng Việt đang tắt";
            if (quick != null) quick.Text = "X-Typing • Gõ nhanh • " + name;
            if (tray == null) return;
            tray.Icon = !windows.Enabled ? Icon : engine.Vietnamese ? viIcon : offIcon;
            tray.Text = "X-Typing • " + name + (windows.Enabled ? " • Ctrl+Space" : " • Tắt gõ ngoài");
        }
        CheckBox vietnamese;
        internal void ToggleVietnamese() => vietnamese.Checked = !vietnamese.Checked;
        bool ReadSetting(string name, bool standard)
        {
            if (settingsKey == null) return standard;
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(settingsKey))
                    return key?.GetValue(name) is string saved ? saved != "0" : standard;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
            {
                return standard;
            }
        }
        void SaveSetting(string name, bool value)
        {
            if (settingsKey == null) return;
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(settingsKey))
                    key.SetValue(name,value ? "1" : "0");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
            {
                notice.Text = "Đã đổi nhưng không thể lưu cho lần mở sau.";
                tray?.ShowBalloonTip(3000,"X-Typing",notice.Text,ToolTipIcon.Warning);
            }
        }
        void VietnameseChanged(object sender, EventArgs args)
        {
            Pad.Forget();
            quickEditor?.Forget();
            engine.Vietnamese = vietnamese.Checked;
            windows.Reset();
            UpdateTray();
            SaveSetting("Vietnamese",engine.Vietnamese);
        }
        void BuildPad(Panel p)
        {
            Heading(p,"Gõ tiếng Việt","Gõ “Tieengs Vieetj” để nhận “Tiếng Việt”. Từ sai được sửa, từ tiếng Anh được giữ khi bấm dấu cách.");
            code = Options(p,"Bảng mã gõ",34,116,200,Legacy.Names.Take(4).ToArray());
            face = Options(p,"Font trong ô soạn",250,116,260,fonts,Array.IndexOf(fonts,"Segoe UI"));
            vietnamese = Check(p,"Tiếng Việt  (Ctrl+Space)",528,138,190);
            vietnamese.Checked = engine.Vietnamese = ReadSetting("Vietnamese",true);
            vietnamese.CheckedChanged += VietnameseChanged;
            var capitals = Check(p,"Viết hoa đầu câu",528,166,190);
            capitals.Checked = ReadSetting("Capitals",true);
            Pad = Card(p,new Editor(engine),"Vùng soạn thảo",34,196,663,226);
            BindEditor(Pad);
            Pad.Font = Ui(16);
            var modern = Check(p,"Đặt dấu kiểu mới  (hoà, thuý)",34,431,260);
            modern.Checked = ReadSetting("Modern",false);
            correctBox = Check(p,"Tự sửa từ sai",300,431,160);
            correctBox.Checked = ReadSetting("AutoCorrect",true);
            var info = TextAt(p,"Unicode",466,431,231,30,9.5f,Soft);
            info.TextAlign = ContentAlignment.MiddleRight;
            void Changed(object sender, EventArgs e)
            {
                Pad.Forget();
                quickEditor?.Forget();
                engine.AutoCorrect = correctBox.Checked;
                if (correction != null) correction.Checked = engine.AutoCorrect;
                engine.Modern = modern.Checked;
                engine.Capitals = capitals.Checked;
                windows.Target = (Alphabet)code.SelectedIndex;
                windows.Reset();
                string name = face.Text;
                Alphabet target = windows.Target == Alphabet.Auto ? Legacy.FontCode(name) : windows.Target;
                if (Pad.Code != target && Pad.TextLength != 0)
                {
                    int caret = Pad.SelectionStart;
                    Pad.Text = Legacy.Encode(Legacy.Decode(Pad.Text,Pad.Code),target);
                    Pad.SelectionStart = Math.Min(caret, Pad.TextLength);
                }
                Pad.Code = target;
                SetFace(Pad,name,16);
                info.Text = Legacy.Names[(int)target] + (target == Legacy.FontCode(name) ? "" : "  ·  Chọn font cùng bảng mã");
                Pad.Focus();
            }
            code.SelectedIndexChanged += Changed;
            face.SelectedIndexChanged += Changed;
            modern.CheckedChanged += Changed;
            modern.CheckedChanged += (s,e) => SaveSetting("Modern",modern.Checked);
            capitals.CheckedChanged += Changed;
            capitals.CheckedChanged += (s,e) => SaveSetting("Capitals",capitals.Checked);
            correctBox.CheckedChanged += Changed;
            correctBox.CheckedChanged += (s,e) => SaveSetting("AutoCorrect",correctBox.Checked);
            Changed(null,EventArgs.Empty);
            ActionAt(p,"Sao chép",34,481,124,() => Copy(Pad),true);
            ActionAt(p,"Sửa đoạn đã dán",170,481,170,() =>
            {
                Pad.Forget();
                bool selected = Pad.SelectionLength > 0;
                if (!selected) Pad.SelectAll();
                int start = Pad.SelectionStart;
                string before = Pad.SelectedText;
                string after = Legacy.Encode(engine.Repair(Legacy.Decode(before, Pad.Code)), Pad.Code);
                if (before != after) Pad.SelectedText = after;
                else if (!selected) Pad.DeselectAll();
                Pad.Focus();
                notice.Text = before == after ? "Không tìm thấy từ cần sửa." : "Đã sửa đoạn văn. Nhấn Ctrl+Z để hoàn tác.";
                ProofreadPad(start, after.Length);
            });
            ActionAt(p,"Xóa ô",352,481,96,() => { Pad.SelectAll(); Pad.SelectedText = ""; Pad.Focus(); });
            ActionAt(p,"Đưa sang chuyển mã",460,481,237,() =>
            {
                Source.Text = Pad.SelectionLength > 0 ? Pad.SelectedText : Pad.Text;
                from.SelectedIndex = (int)Pad.Code;
                Navigate(1);
                ConvertPreview();
            });
            TextAt(p,"F9  đổi cách đọc từ đang gõ",437,531,263,31,9.5f,Soft);
        }

        void Copy(RichTextBox box)
        {
            if (box.TextLength == 0) { notice.Text = "Chưa có nội dung để sao chép."; return; }
            try
            {
                bool selected = box.SelectionLength > 0;
                var item = new DataObject();
                item.SetText(selected ? box.SelectedText : box.Text, TextDataFormat.UnicodeText);
                item.SetData(DataFormats.Rtf, selected ? box.SelectedRtf : box.Rtf);
                Clipboard.SetDataObject(item, true, 3, 60);
                notice.Text = "Đã sao chép văn bản và định dạng font.";
            }
            catch (ExternalException) { notice.Text = "Clipboard đang bận. Thử lại sau vài giây."; }
        }
        void BuildDictionary(Panel p)
        {
            Heading(p,"Từ điển riêng","Giữ nguyên tên riêng, mã thiết bị hoặc chọn cách gõ cho từ thường bị nhầm.");
            TextAt(p,"Mỗi dòng một từ. Ví dụ",34,120,659,26,11,Ink,true);
            TextAt(p,"Revit     giữ nguyên tên phần mềm                 as=á     luôn đổi as thành á",34,153,658,31,10,Soft);
            var rules = Card(p,new RichTextBox(),"Quy tắc từ điển",34,202,663,202);
            useSpelling = Check(p,"Bổ sung gợi ý từ bộ kiểm tra chính tả Windows trong phiên này",34,413,661);
            TextAt(p,"Chỉ chuyển từ dưới chuột cho dịch vụ chính tả đã cài, nếu có.",34,441,661,27,9.5f,Soft);
            string saved = "";
            try
            {
                if (!testing && File.Exists(RulesPath)) saved = File.ReadAllText(RulesPath);
                rules.Text = saved;
                engine.SetRules(saved);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException)
            { MessageBox.Show("Không đọc được từ điển. " + e.Message,"X-Typing"); }
            ActionAt(p,"Lưu từ điển",34,479,144,() =>
            {
                try
                {
                    var validation = new Bilingual();
                    validation.SetRules(rules.Text);
                    if (!testing)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(RulesPath));
                        File.WriteAllText(RulesPath,rules.Text,Encoding.UTF8);
                    }
                    engine.SetRules(rules.Text);
                    saved = rules.Text;
                    windows.Reset();
                    notice.Text = "Đã áp dụng từ điển.";
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException)
                { notice.Text = e.Message; }
            },true);
            ActionAt(p,"Bỏ thay đổi",192,479,146,() => rules.Text = saved);
            TextAt(p,"Trang này chỉ lưu các quy tắc bạn nhập.",34,530,658,34,10,Soft);
        }
    }
}
