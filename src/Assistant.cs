using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace XTyping
{
    // The page of the proofreader: who is asked, where the text goes, what is written down.
    internal sealed partial class MainWindow
    {
        Proofreader proof;
        ComboBox proofing, provider, model;
        TextBox address, secret, reportTo, reportSecret;
        CheckBox keepLog, sendReports;
        Label goes, answer, keyState;
        Button forget;
        LinkLabel keys;

        string ReadText(string name)
        {
            if (settingsKey == null) return "";
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(settingsKey)) return key?.GetValue(name) as string ?? "";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) { return ""; }
        }
        void SaveText(string name, string value)
        {
            if (settingsKey == null) return;
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(settingsKey)) key.SetValue(name, value);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
            { notice.Text = "Đã đổi nhưng không thể lưu cho lần mở sau."; }
        }
        void DeleteText(string name)
        {
            if (settingsKey == null) return;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(settingsKey, true)) key?.DeleteValue(name, false);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
            { notice.Text = "Không thể xóa khỏi cài đặt."; }
        }
        // Whether the user agrees. Tests answer for the user.
        internal Func<string, bool> Agree { get; set; }
        bool Agrees(string question) => Agree != null ? Agree(question) : testing ||
            MessageBox.Show(this, question, "X-Typing", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        TextBox Entry(Panel p, string label, int x, int y, int width, bool hidden = false) => Entry(p, label, x, y, width, hidden, out _);
        TextBox Entry(Panel p, string label, int x, int y, int width, bool hidden, out Label title)
        {
            title = TextAt(p, label, x, y, width, 24, 9.5f, Soft, true);
            var box = new TextBox { AccessibleName = label, Font = Ui(11), BorderStyle = BorderStyle.FixedSingle, UseSystemPasswordChar = hidden, MaxLength = 400 };
            box.SetBounds(x, y + 26, width, 30);
            p.Controls.Add(box);
            return box;
        }
        Provider Chosen => Provider.All[Math.Max(0, provider.SelectedIndex)];
        // Each provider has a key of its own, so that none is ever shown to another.
        static string KeyName(Provider p) => "Key " + p.Name;

        void BuildAssistant(Panel p)
        {
            Heading(p, "Trợ lý AI", "Đọc lại câu khi có từ nghi sai. Phần lớn được quyết định ngay trong máy, AI chỉ được hỏi khi lưỡng lự.");
            proofing = Options(p, "Cách soát", 34, 108, 250, new[] { "Tắt", "Trong máy, không dùng AI", "Hỏi AI khi lưỡng lự" }, (ReadText("Proofing") + "0")[0] - '0');
            provider = Options(p, "Nhà cung cấp", 300, 108, 397, Provider.All.Select(o => o.Name).ToArray(),
                Math.Max(0, Array.FindIndex(Provider.All, o => o.Name == ReadText("Provider"))));
            address = Entry(p, "Địa chỉ", 34, 174, 397);
            model = Options(p, "Mô hình", 447, 174, 250, new[] { "" });
            model.DropDownStyle = ComboBoxStyle.DropDown;
            secret = Entry(p, "Khóa API", 34, 240, 290, true, out keyState);
            keyState.SetBounds(34, 240, 397, 21);
            forget = ActionAt(p, "Xóa khóa", 332, 261, 99, ForgetKey);
            ActionAt(p, "Tải danh sách", 447, 261, 121, ListModels);
            ActionAt(p, "Lưu và thử", 576, 261, 121, SaveAssistant, true);
            keys = new LinkLabel { Text = "Lấy khóa miễn phí", Font = Ui(9.5f, true), LinkColor = Accent, TextAlign = System.Drawing.ContentAlignment.MiddleLeft, BackColor = System.Drawing.Color.Transparent };
            keys.SetBounds(447, 239, 250, 21);
            keys.LinkClicked += (s, e) =>
            {
                try { Process.Start(Chosen.Keys)?.Dispose(); }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException) { answer.Text = "Hãy mở " + Chosen.Keys; }
            };
            p.Controls.Add(keys);
            goes = TextAt(p, "", 34, 301, 663, 54, 9, Soft);
            answer = TextAt(p, "", 34, 356, 663, 33, 9, Accent, true);
            keepLog = Check(p, "Ghi nhật ký các từ đã sửa, chỉ trong máy này", 34, 394, 400);
            keepLog.Checked = ReadSetting("Log", false);
            ActionAt(p, "Mở nhật ký", 576, 390, 121, OpenLog);
            sendReports = Check(p, "Gửi các cặp từ đã sửa về máy chủ để sửa lỗi bộ gõ", 34, 426, 520);
            sendReports.Checked = ReadSetting("Report", false);
            reportTo = Entry(p, "Địa chỉ máy chủ nhận", 34, 460, 397);
            reportTo.Text = ReadText("ReportTo");
            reportSecret = Entry(p, "Mật khẩu", 447, 460, 121, true);
            ActionAt(p, "Lưu và gửi", 576, 481, 121, SaveReports);
            TextAt(p, "Nhật ký chỉ có từ sai, từ đúng, từ đứng trước và ngày. Không có câu, tên người dùng hay tên ứng dụng.", 34, 524, 663, 26, 9, Soft);

            string folder = Path.GetDirectoryName(RulesPath);
            if (!testing) engine.Journal = new Journal(folder);
            proof = new Proofreader(engine);
            windows.Proof = Pad.Proof = proof;
            proof.Said += text =>
            {
                if (IsHandleCreated && !IsDisposed) try { BeginInvoke(new Action(() => answer.Text = text)); } catch (InvalidOperationException) { /* closing */ }
            };
            void Picked()
            {
                Provider o = Chosen;
                bool saved = o.Name == ReadText("Provider");
                string path = o.Tool == null ? null : Cli.Find(o.Tool);
                address.ReadOnly = o.Tool != null;
                address.Text = o.Tool != null ? path ?? "Chưa cài " + o.Tool + " trên máy này" : saved ? ReadText("ProviderUrl") : o.Url;
                model.Items.Clear();
                if (o.Model.Length > 0) model.Items.Add(o.Model);
                model.Text = saved ? ReadText("ProviderModel") : o.Model;
                secret.Enabled = o.Tool == null;
                secret.Text = "";
                Explain();
            }
            provider.SelectedIndexChanged += (s, e) => Picked();
            address.TextChanged += (s, e) => Explain();
            model.TextChanged += (s, e) => Explain();
            proofing.SelectedIndexChanged += (s, e) =>
            {
                Explain();
                // Switching off, or back to this computer only, needs no confirmation.
                if (proofing.SelectedIndex < 2) { SaveText("Proofing", proofing.SelectedIndex.ToString()); Apply(); answer.Text = "Đã lưu."; }
                else answer.Text = "Bấm “Lưu và thử” để bật.";
            };
            keepLog.CheckedChanged += (s, e) => { SaveSetting("Log", keepLog.Checked); ApplyReports(); };
            sendReports.CheckedChanged += (s, e) => { if (!sendReports.Checked) { SaveSetting("Report", false); ApplyReports(); } };
            Picked();
            Apply();
            ApplyReports();
        }

        // Where the text would go, in words.
        string Destination()
        {
            Provider o = Chosen;
            if (o.Tool != null) return o.Tool == "claude" ? "Anthropic, bằng tài khoản Claude Code đang đăng nhập" : "OpenAI, bằng tài khoản Codex đang đăng nhập";
            if (Agent.IsHere(address.Text)) return Agent.Remote(address.Text, model.Text) ? "dịch vụ đám mây đứng sau " + address.Text : null;
            return Uri.TryCreate(address.Text, UriKind.Absolute, out Uri uri) ? uri.Host : "địa chỉ chưa hợp lệ";
        }
        // A saved key is never shown again, not even as dots: only that there is one.
        string Saved(Provider o) => Secret.Fits(ReadText(KeyName(o)), address.Text) ? ReadText(KeyName(o)) : "";
        void Explain()
        {
            string where = Destination();
            bool any = Chosen.Tool == null && ReadText(KeyName(Chosen)).Length > 0;
            keyState.Text = Chosen.Tool != null ? "Khóa API: không cần, dùng tài khoản đã đăng nhập" :
                Saved(Chosen).Length > 0 ? "Khóa API: đã lưu, mã hóa DPAPI. Để trống để giữ nguyên" :
                any ? "Khóa API: khóa đã lưu là của địa chỉ khác, hãy nhập lại" : "Khóa API (mã hóa DPAPI, không lưu khóa gốc)";
            forget.Enabled = any;
            keys.Visible = Chosen.Keys != null;
            goes.Text = proofing.SelectedIndex == 0 ? "Đang tắt: không câu nào được soát lại." :
                proofing.SelectedIndex == 1 ? "Soát bằng thống kê có sẵn trong X-Typing. Không gửi gì ra ngoài." :
                where == null ? "Câu có từ nghi sai chỉ được gửi tới máy chủ trong máy này." :
                "Câu có từ nghi sai (số và địa chỉ được che) sẽ được gửi tới " + where + ".";
            if (proofing.SelectedIndex != 1 && Chosen.Note.Length > 0) goes.Text = (proofing.SelectedIndex == 0 ? "Đang tắt. " : goes.Text + " ") + Chosen.Note;
        }
        IJudge Judge(Provider o, string url, string name, string locked) => o.Tool != null ? new Cli(o.Tool, Cli.Find(o.Tool), name) : (IJudge)new Agent(o, url, name, locked);
        // Uses what was saved, not what is being edited.
        void Apply()
        {
            int mode = Math.Min(2, Math.Max(0, (ReadText("Proofing") + "0")[0] - '0'));
            Provider o = Provider.Named(ReadText("Provider"));
            string url = ReadText("ProviderUrl"), name = ReadText("ProviderModel");
            proof.Use((Proofing)mode, mode == 2 ? Judge(o, url, name, ReadText(KeyName(o))) : null, o.Tool != null || Agent.Remote(url, name), name);
        }
        void ApplyReports() => engine.Journal?.Use(ReadSetting("Log", false), ReadSetting("Report", false), ReadText("ReportTo"), ReadText("ReportKey"));

        void SaveAssistant()
        {
            Provider o = Chosen;
            string url = address.Text.Trim(), name = model.Text.Trim(), where = Destination();
            if (o.Tool == null && !Agent.Allowed(url)) { answer.Text = "Địa chỉ phải là https, hoặc http trong máy và mạng nội bộ."; return; }
            if (o.Tool != null && Cli.Find(o.Tool) == null) { answer.Text = "Chưa cài " + o.Tool + " trên máy này."; return; }
            if (name.Length == 0) { answer.Text = "Chưa chọn mô hình. Bấm “Tải danh sách” hoặc gõ tên."; return; }
            if (o.Tool == null && secret.Text.Trim().Length > 0)
            {
                if (!Agrees(Secret.Warning(url))) { answer.Text = "Chưa lưu khóa."; return; }
                SaveText(KeyName(o), Secret.Lock(secret.Text, url));
                secret.Text = "";
                Explain();
            }
            if (proofing.SelectedIndex == 2 && where != null && !Agrees(
                "Khi có từ nghi sai mà máy không tự quyết được, X-Typing sẽ gửi câu đang gõ tới " + where + ".\n\n" +
                "Mỗi lần gửi tối đa 16 từ vừa gõ. Nút “Sửa đoạn đã dán” gửi từng câu có từ nghi sai trong đoạn bạn chọn, tối đa 40 câu mỗi lần bấm.\n\n" +
                "Số, email, địa chỉ và đường dẫn được che; tên người viết bằng chữ thì không. Không gửi từ Terminal, thanh địa chỉ, trình soạn mã và ô mật khẩu. " +
                "Bên nhận xử lý theo điều khoản của họ, và mỗi lần hỏi được tính vào tài khoản của bạn.\n\nBật soát lỗi qua dịch vụ này?"))
            { answer.Text = "Chưa bật."; return; }
            SaveText("Provider", o.Name);
            SaveText("ProviderUrl", o.Tool != null ? "" : url);
            SaveText("ProviderModel", name);
            SaveText("Proofing", proofing.SelectedIndex.ToString());
            Apply();
            answer.Text = "Đang thử…";
            IJudge judge = Judge(o, url, name, ReadText(KeyName(o)));
            Background(() =>
            {
                const string text = "Tôi đang sữa nhà và trã tiền thợ.";
                var questions = new[] { new Question { Start = 9, Length = 3, Options = new[] { "sữa", "sửa", "sứa" } }, new Question { Start = 20, Length = 3, Options = new[] { "trã", "trả", "trà" } } };
                var watch = Stopwatch.StartNew();
                var chosen = judge.Ask(text, questions);
                bool right = chosen.TryGetValue(0, out string first) && first == "sửa" && chosen.TryGetValue(1, out string second) && second == "trả";
                return (right ? "Hoạt động tốt: sữa nhà → sửa nhà, trã tiền → trả tiền" : "Kết nối được nhưng mô hình này trả lời sai câu thử, nên chọn mô hình khác") +
                    $" ({watch.Elapsed.TotalSeconds:0.0} giây, {judge.Used} token).";
            });
        }
        void ForgetKey()
        {
            DeleteText(KeyName(Chosen));
            secret.Text = "";
            Apply();
            Explain();
            answer.Text = "Đã xóa khóa khỏi máy này. Muốn chắc chắn, hãy thu hồi khóa ở trang của nhà cung cấp.";
        }
        void ListModels()
        {
            Provider o = Chosen;
            if (o.Tool != null) { answer.Text = "Dùng " + o.Model + ", hoặc gõ tên mô hình khác mà " + o.Tool + " có."; return; }
            var agent = new Agent(o, address.Text, "", secret.Text.Trim().Length > 0 ? Secret.Lock(secret.Text, address.Text) : Saved(o));
            answer.Text = "Đang tải…";
            Background(() =>
            {
                string[] names = agent.Models();
                BeginInvoke(new Action(() =>
                {
                    string chosen = model.Text;
                    model.Items.Clear();
                    model.Items.AddRange(names);
                    model.Text = chosen.Length > 0 || names.Length == 0 ? chosen : names[0];
                }));
                return names.Length == 0 ? "Máy chủ này không cho danh sách. Hãy gõ tên mô hình." : "Có " + names.Length + " mô hình. Hãy chọn một.";
            });
        }
        void SaveReports()
        {
            string where = reportTo.Text.Trim();
            if (!Agent.Allowed(where)) { answer.Text = "Địa chỉ máy chủ phải là https, hoặc http trong máy và mạng nội bộ."; return; }
            string password = reportSecret.Text.Trim();
            // It travels in a header, where other letters are lost on the way.
            if (password.Any(c => c < '!' || c > '~')) { answer.Text = "Mật khẩu gửi báo cáo chỉ gồm chữ không dấu, số và ký hiệu, không có dấu cách."; return; }
            if (!Agrees("X-Typing sẽ gửi từ sai, từ đúng, từ đứng trước, cách sửa và số lần tới " + where + " mỗi giờ.\n\nKhông gửi câu, tên người dùng hay tên máy. Bật gửi?")) return;
            if (password.Length > 0 && !Agrees(Secret.Warning(where).Replace("khóa", "mật khẩu").Replace("Khóa", "Mật khẩu"))) return;
            SaveText("ReportTo", where);
            if (password.Length > 0) SaveText("ReportKey", Secret.Lock(password, where));
            reportSecret.Text = "";
            SaveSetting("Report", true);
            sendReports.Checked = true;
            ApplyReports();
            answer.Text = "Đang gửi…";
            Journal journal = engine.Journal;
            if (journal != null) Background(() => "Máy chủ đã nhận " + journal.Send() + " lần sửa.");
        }
        void OpenLog()
        {
            Journal journal = engine.Journal;
            try
            {
                journal?.Flush(true);
                if (journal != null && File.Exists(journal.File)) Process.Start("notepad.exe", "\"" + journal.File + "\"")?.Dispose();
                else answer.Text = "Chưa có nhật ký.";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception) { answer.Text = ex.Message; }
        }
        void Background(Func<string> work) => Task.Run(() =>
        {
            string text;
            try { text = work(); }
            catch (Exception ex) { text = ex is AggregateException all ? all.GetBaseException().Message : ex.Message; }
            try { if (IsHandleCreated) BeginInvoke(new Action(() => answer.Text = text)); }
            catch (InvalidOperationException) { /* The window was closed meanwhile. */ }
        });

        // The second half of “Sửa đoạn đã dán”: whole sentences.
        void ProofreadPad(int start, int length)
        {
            if (proof == null || !proof.On || length == 0) return;
            string all = Pad.Text;
            Alphabet code = Pad.Code;
            string readable = Legacy.Decode(all.Substring(start, length), code), first = notice.Text;
            notice.Text = "Đang soát từng câu…";
            Task.Run(() =>
            {
                string after = null, trouble = "Đoạn văn đã thay đổi trong lúc soát.";
                try { after = proof.Improve(readable); }
                catch (Exception ex) { trouble = "Không soát được: " + ex.Message; }
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (after == null || Pad.Text != all || Pad.Code != code) { notice.Text = trouble; return; }
                        if (after == readable) { notice.Text = first; return; }
                        Pad.Select(start, length);
                        Pad.SelectedText = Legacy.Encode(after, code);
                        notice.Text = "Đã soát từng câu. Nhấn Ctrl+Z để hoàn tác.";
                    }));
                }
                catch (InvalidOperationException) { /* The window was closed meanwhile. */ }
            });
        }
    }
}
