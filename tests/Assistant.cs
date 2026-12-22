using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace XTyping
{
    internal static partial class Tests
    {
        // Answers one request after the other with what the test wrote down, and keeps what it was sent.
        sealed class Server : IDisposable
        {
            readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            readonly Queue<string> replies;
            public readonly List<string> Heads = new List<string>(), Bodies = new List<string>();
            public string Url => "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port;
            public Server(params string[] replies)
            {
                this.replies = new Queue<string>(replies);
                listener.Start();
                new Thread(Serve) { IsBackground = true }.Start();
            }
            void Serve()
            {
                try
                {
                    while (replies.Count > 0)
                        using (TcpClient client = listener.AcceptTcpClient())
                        using (NetworkStream stream = client.GetStream())
                        {
                            var bytes = new List<byte>();
                            string head = null;
                            int length = 0;
                            for (int b; (head == null || bytes.Count < length) && (b = stream.ReadByte()) >= 0; )
                            {
                                bytes.Add((byte)b);
                                if (head != null || bytes.Count < 4 || b != '\n' || bytes[bytes.Count - 3] != '\n') continue;
                                head = Encoding.ASCII.GetString(bytes.ToArray());
                                Match size = Regex.Match(head, "(?i)content-length: ([0-9]+)");
                                length = size.Success ? int.Parse(size.Groups[1].Value) : 0;
                                bytes.Clear();
                                if (length == 0) break;
                            }
                            lock (Heads) { Heads.Add(head); Bodies.Add(Encoding.UTF8.GetString(bytes.ToArray())); }
                            string reply = replies.Dequeue();
                            int end = reply.IndexOf('\n');
                            byte[] body = Encoding.UTF8.GetBytes(reply.Substring(end + 1));
                            byte[] start = Encoding.ASCII.GetBytes("HTTP/1.1 " + reply.Substring(0, end).Replace("|", "\r\n") + "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
                            stream.Write(start, 0, start.Length);
                            stream.Write(body, 0, body.Length);
                        }
                }
                catch (Exception e) when (e is SocketException || e is IOException || e is ObjectDisposedException) { /* The test is over. */ }
            }
            public void Dispose() => listener.Stop();
        }
        // Takes a request and never finishes the answer: silent, or one byte at a time.
        sealed class Silent : IDisposable
        {
            readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            volatile bool over;
            public string Url => "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + "/x";
            public Silent(int pause)
            {
                listener.Start();
                new Thread(() =>
                {
                    try
                    {
                        using (TcpClient client = listener.AcceptTcpClient())
                        using (NetworkStream stream = client.GetStream())
                        {
                            byte[] start = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 100000\r\n\r\n");
                            if (pause > 0) stream.Write(start, 0, start.Length);
                            while (!over) { Thread.Sleep(pause > 0 ? pause : 50); if (pause > 0) stream.WriteByte(32); }
                        }
                    }
                    catch (Exception e) when (e is SocketException || e is IOException || e is ObjectDisposedException) { /* The test is over. */ }
                }) { IsBackground = true }.Start();
            }
            public void Dispose() { over = true; listener.Stop(); }
        }
        static string Chat(string content) => "200 OK\n" + Agent.Json.Serialize(new Dictionary<string, object> { ["choices"] =
            new[] { new Dictionary<string, object> { ["message"] = new Dictionary<string, object> { ["content"] = content } } },
            ["usage"] = new Dictionary<string, object> { ["prompt_tokens"] = 20, ["completion_tokens"] = 5 } });
        static readonly Question[] Asked = { new Question { Start = 0, Length = 3, Options = new[] { "sữa", "sửa", "sứa" } }, new Question { Start = 4, Length = 3, Options = new[] { "trã", "trả" } } };
        static string Shown(Dictionary<int, string> chosen) => string.Join(" ", chosen.OrderBy(c => c.Key).Select(c => c.Key + "=" + c.Value));
        static string Trouble(Action work)
        {
            try { work(); return "none"; }
            catch (AgentException e) { return (e.Final ? "final " : "passing ") + e.Message; }
        }

        static void Agents()
        {
            const string right = "{\"answers\":[{\"id\":1,\"word\":\"sửa\"},{\"id\":2,\"word\":\"trả\"}]}";
            foreach (string pair in new[] { right + "→0=sửa 1=trả", "```json\n" + right + "\n```→0=sửa 1=trả", "<think>{\"a\":1}</think>" + right + "→0=sửa 1=trả",
                "{\"answers\":[{\"id\":1,\"word\":\"xóa hết\"},{\"id\":2,\"word\":\"Trả\"}]}→1=trả", "{\"answers\":[{\"id\":1,\"word\":\"sữa\"}]}→", "{\"answers\":[{\"id\":0,\"word\":\"sửa\"},{\"id\":9,\"word\":\"trả\"}]}→",
                "{\"answers\":[{\"id\":1,\"word\":\"sửa\"},{\"id\":1,\"word\":\"sứa\"}]}→", "{\"answers\":[{\"id\":\"2\",\"word\":\"trả\"}]}→1=trả", "{\"answers\":\"sửa\"}→", "sửa→", "{→", "{\"answers\":[1,null,{\"id\":1}]}→" })
                Eq(Shown(Agent.Pick(pair.Split('→')[0], Asked)), pair.Split('→')[1], "answer " + pair);
            foreach (string pair in ("https://api.example.com/v1=True http://localhost:11434/v1=True http://127.0.0.1:1/=True http://192.168.1.9/v1=True http://10.0.0.2=True http://172.31.0.1=True http://172.32.0.1=False " +
                "http://example.com=False http://8.8.8.8=False ftp://localhost=False https://user:x@example.com=False file:///c:/x=False x=False").Split(' '))
                Eq(Agent.Allowed(pair.Substring(0, pair.LastIndexOf('='))).ToString(), pair.Substring(pair.LastIndexOf('=') + 1), "address " + pair);

            // A server that knows neither the schema nor the newer name of the limit.
            using (var server = new Server("400 Bad Request\n{\"error\":{\"message\":\"response_format json_schema is not supported\"}}",
                "400 Bad Request\n{\"error\":{\"message\":\"use max_completion_tokens instead of max_tokens\"}}", Chat(right), Chat(right)))
            {
                var agent = new Agent(new Provider(), server.Url + "/v1/", "small", Secret.Lock("secret-key", server.Url));
                Eq(Shown(agent.Ask("sữa trã", Asked)), "0=sửa 1=trả", "a server that needs persuading");
                Eq(agent.Used, 25, "tokens");
                Eq(Shown(agent.Ask("sữa trã", Asked)), "0=sửa 1=trả", "it remembers what the server accepts");
                Eq(server.Bodies.Count, 4, "four requests");
                Eq(server.Bodies[0].Contains("json_schema") && server.Bodies[0].Contains("\"max_tokens\""), true, "first with everything");
                Eq(server.Bodies[3].Contains("json_object") && server.Bodies[3].Contains("max_completion_tokens"), true, "then with less");
                Eq(server.Bodies.Any(b => b.Contains("temperature")), false, "no temperature");
                Eq(server.Heads.All(h => h.StartsWith("POST /v1/chat/completions ") && h.Contains("Authorization: Bearer secret-key")), true, "path and key");
                Eq(server.Bodies[3].Contains("[[1:sữa]] [[2:trã]]"), true, "marked words");
            }
            using (var server = new Server("401 Unauthorized\n{\"error\":{\"message\":\"bad key secret-key\"}}", "429 Too Many Requests|Retry-After: 71.5\n{}", "302 Found|Location: http://127.0.0.1:1/\n", "404 Not Found\n{}", "500 Oops\n<html>", "200 OK\nnot json"))
            {
                var agent = new Agent(new Provider(), server.Url, "small", Secret.Lock("secret-key", server.Url));
                string first = Trouble(() => agent.Ask("sữa trã", Asked));
                Eq(first.StartsWith("final Khóa API") && !first.Contains("secret-key") && first.Contains("***"), true, "a refused key " + first);
                try { agent.Ask("sữa trã", Asked); }
                catch (AgentException e) { Eq(e.Final + " " + e.Wait, "False 72", "waits as long as it is told"); }
                foreach (string kind in "final final passing none".Split(' '))
                    Eq(Trouble(() => agent.Ask("sữa trã", Asked)).Split(' ')[0], kind, "trouble " + kind);
                Eq(server.Bodies.Count, 6, "a redirect is not followed");
            }
            using (var server = new Server("200 OK\n{\"stop_reason\":\"end_turn\",\"content\":[{\"type\":\"thinking\",\"thinking\":\"\"},{\"type\":\"text\",\"text\":" + Agent.Json.Serialize(right) + "}],\"usage\":{\"input_tokens\":7,\"output_tokens\":2}}",
                "200 OK\n{\"stop_reason\":\"refusal\",\"content\":[]}", "200 OK\n{\"stop_reason\":\"max_tokens\",\"content\":[{\"type\":\"text\",\"text\":" + Agent.Json.Serialize(right) + "}]}", "200 OK\n{\"data\":[{\"id\":\"b\"},{\"id\":\"models/a\"}]}"))
            {
                var agent = new Agent(new Provider { Claude = true }, server.Url + "/v1", "claude-opus-5-6", Secret.Lock("k", server.Url));
                Eq(Shown(agent.Ask("sữa trã", Asked)) + " " + agent.Used, "0=sửa 1=trả 9", "Claude");
                Eq(Shown(agent.Ask("sữa trã", Asked)) + Shown(agent.Ask("sữa trã", Asked)), "", "nothing from a refusal or a cut answer");
                Eq(string.Join(" ", agent.Models()), "a b", "models");
                Eq(server.Heads[0].StartsWith("POST /v1/messages ") && server.Heads[0].Contains("x-api-key: k") && server.Heads[0].Contains("anthropic-version: ") && server.Heads[3].StartsWith("GET /v1/models "), true, "Claude headers");
            }
            Eq(Agent.Allowed("https://a.vn?key=sk-1") || Agent.Allowed("https://a.vn/#x"), false, "no key inside an address");
            foreach (string pair in "http://localhost:11434/v1 gpt-oss:120b-cloud True;http://localhost:11434/v1 glm-5:cloud True;http://localhost:11434/v1 qwen3:8b False;https://a.vn x True".Split(';'))
                Eq(Agent.Remote(pair.Split(' ')[0], pair.Split(' ')[1]).ToString(), pair.Split(' ')[2], "leaves this computer: " + pair);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Agent.Pick(string.Concat(Enumerable.Repeat("<think>", 30000)), Asked);
            Eq(clock.ElapsedMilliseconds < 1000, true, "an endless thought is read quickly");
            using (var drip = new Silent(100))
            {
                clock.Restart();
                Eq(Trouble(() => new Agent(new Provider(), drip.Url, "m", "") { Timeout = 1000 }.Ask("sữa trã", Asked)).StartsWith("passing"), true, "a server that drips");
                Eq(clock.ElapsedMilliseconds < 4000, true, "is given up in time");
            }
            Eq(Trouble(() => new Agent(new Provider(), "http://example.com/v1", "m", Secret.Lock("k", "http://example.com")).Ask("sữa trã", Asked)).StartsWith("final Địa chỉ"), true, "no key over plain http");

            foreach (string tool in new[] { "claude", "codex" })
            {
                foreach (string bad in new[] { "", "a b", "a\" & calc", "--help", "a|b", "%PATH%" })
                    Eq(Trouble(() => Cli.Arguments(tool, bad, true)).StartsWith("final Tên mô hình"), true, "model name " + bad);
                string arguments = Cli.Arguments(tool, Provider.All.Single(p => p.Tool == tool).Model, false);
                Eq(arguments.Contains("medium"), true, tool + " thinks at a medium level");
                Eq(tool == "codex" || arguments.Contains("--strict-mcp-config"), true, "no servers of the user are started");
                Eq(new[] { "danger", "bypass", "--setting-sources", "--safe-mode", "--bare", "yolo" }.Any(arguments.Contains), false, tool + " keeps the hooks and limits of the user");
            }
            Eq(Cli.Arguments("claude", "claude-haiku-5-5", false).Contains("--tools \"\""), true, "Claude Code gets no tools");
            Eq(Cli.Arguments("codex", "gpt-6-luna", true).Contains("--sandbox read-only") && Cli.Arguments("codex", "gpt-6-luna", true).Contains("--disable shell_tool"), true, "Codex gets no shell");
            Cli.Reply Heard(string text) => Cli.Follow(new StringReader(text));
            Cli.Reply reply = Heard("Đã chọn: account2\n{\"type\":\"thread.started\"}\n{\"type\":\"item.completed\",\"item\":{\"type\":\"agent_message\",\"text\":" + Agent.Json.Serialize(right) + "}}\n{\"type\":\"turn.completed\",\"usage\":{\"input_tokens\":3,\"output_tokens\":4}}\nmore");
            Eq(Shown(Agent.Pick(reply.Answer, Asked)) + " " + reply.Used, "0=sửa 1=trả 7", "Codex answers");
            reply = Heard("{\"type\":\"result\",\"is_error\":false,\"result\":\"x\",\"structured_output\":" + right + ",\"usage\":{\"input_tokens\":3,\"output_tokens\":4}}");
            Eq(Shown(Agent.Pick(reply.Answer, Asked)) + " " + reply.Used, "0=sửa 1=trả 7", "Claude Code answers");
            Eq(Heard("{\"type\":\"result\",\"is_error\":true,\"result\":\"Please run /login\"}").Error, "Please run /login", "Claude Code complains");
            Eq(Heard("{\"type\":\"turn.failed\",\"error\":{\"message\":\"usage limit\"}}").Error, "usage limit", "Codex complains");
            Eq(Heard("").Answer, null, "no answer at all");
            foreach (string pair in "Invalid API key · Please run /login→True|You've hit your usage limit→False|error: unknown option '--effort'→True|model gpt-9 not found→True|someone@example.com broke→False".Split('|'))
            {
                AgentException told = Cli.Explain("codex", pair.Split('→')[0]);
                Eq(told.Final.ToString(), pair.Split('→')[1], "explains " + pair);
                Eq(told.Message.Contains("@"), false, "no account in a message");
            }
            Eq(Trouble(() => new Cli("claude", @"C:\nowhere\claude.exe", "m").Ask("sữa trã", Asked)).StartsWith("final Không tìm thấy"), true, "not installed");
        }

        static IEnumerable<Control> Everything(Control parent) => parent.Controls.Cast<Control>().SelectMany(c => new[] { c }.Concat(Everything(c)));
        static bool Until(Func<bool> done)
        {
            for (int i = 0; i < 400 && !done(); i++) { Application.DoEvents(); Thread.Sleep(20); }
            return done();
        }
        // The page as the user sees it: choose a server, save, type a mistake.
        static void AssistantPage(string testKey)
        {
            const string mend = "{\"answers\":[{\"id\":1,\"word\":\"sửa\"},{\"id\":2,\"word\":\"trả\"}]}";
            try
            {
                using (var server = new Server(Chat(mend), Chat(mend)))
                using (var ui = new MainWindow(true, false, testKey))
                {
                    ui.ShowInTaskbar = false;
                    ui.Opacity = 0;
                    ui.Show();
                    ui.Navigate(3);
                    Control Named(string name) => Everything(ui).First(c => c.AccessibleName == name || c is Button && c.Text == name);
                    var page = Named("Nhà cung cấp").Parent;
                    var parts = page.Controls.Cast<Control>().Where(c => c.Visible && c.Width > 0).ToArray();
                    foreach (Control a in parts)
                    {
                        Eq(page.ClientRectangle.Contains(a.Bounds), true, "inside the page: " + a.AccessibleName + a.Text);
                        foreach (Control z in parts.TakeWhile(z => z != a))
                            Eq(a.Bounds.IntersectsWith(z.Bounds), false, "apart: " + a.AccessibleName + a.Text + " / " + z.AccessibleName + z.Text);
                    }
                    Eq(((ComboBox)Named("Cách soát")).SelectedIndex, 0, "off until switched on");
                    ui.Pad.Text = "";
                    Eq(((ComboBox)Named("Nhà cung cấp")).Text, "Groq (có gói miễn phí)", "a free service is suggested first");
                    Eq(Named("Địa chỉ").Text + " " + Named("Mô hình").Text, "https://api.groq.com/openai/v1 openai/gpt-oss-20b", "ready but for the key");
                    Eq(page.Controls.OfType<Label>().Any(l => l.Text.Contains("100 lần mỗi ngày") && l.Text.Contains("18 tuổi")), true, "with what it allows");
                    foreach (Provider p in Provider.All)
                    {
                        ((ComboBox)Named("Nhà cung cấp")).Text = p.Name;
                        Eq(p.Url.Length == 0 || Agent.Allowed(p.Url), true, "address of " + p.Name);
                    }
                    ((ComboBox)Named("Nhà cung cấp")).Text = Provider.All[Provider.All.Length - 1].Name;
                    Named("Địa chỉ").Text = server.Url + "/v1";
                    Named("Mô hình").Text = "small";
                    var questions = new List<string>();
                    ui.Agree = question => { questions.Add(question); return questions.Count > 1; };
                    Named("Khóa API").Text = "sk-visible";
                    ((ComboBox)Named("Cách soát")).SelectedIndex = 2;
                    ((Button)Named("Lưu và thử")).PerformClick();
                    Eq(questions.Count == 1 && questions[0].Contains("không lưu khóa gốc") && questions[0].Contains("DPAPI") && questions[0].Contains("mã độc"), true, "warned before a key is saved");
                    using (var saved = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(testKey))
                        Eq(saved == null || !saved.GetValueNames().Any(n => n.StartsWith("Key ") || n == "Proofing"), true, "refused, so nothing is saved");
                    ((Button)Named("Lưu và thử")).PerformClick();
                    Eq(Named("Khóa API").Text, "", "the key leaves the screen");
                    Eq(Until(() => page.Controls.OfType<Label>().Any(l => l.Text.StartsWith("Hoạt động tốt"))), true, "the trial works");
                    Eq(server.Heads[0].Contains("Bearer sk-visible"), true, "the server gets the key");
                    Named("Địa chỉ máy chủ nhận").Text = server.Url + "/report";
                    Named("Mật khẩu").Text = "mật-khẩu-dài-16-ký-tự";
                    ((Button)Named("Lưu và gửi")).PerformClick();
                    Eq(page.Controls.OfType<Label>().Any(l => l.Text.Contains("chữ không dấu")), true, "a password that would not arrive");
                    using (var saved = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(testKey))
                    {
                        string all = string.Join(" ", saved.GetValueNames().Select(n => n + "=" + saved.GetValue(n)));
                        Eq(all.Contains("sk-visible"), false, "the key is not readable in the registry");
                        Eq(all.Contains("Report"), false, "no report was switched on");
                        Eq(all.Contains("Proofing=2") && all.Contains("ProviderModel=small"), true, "saved: " + all);
                    }
                    ui.Navigate(0);
                    foreach (char c in "Tooi ddang suwax nhaf ")
                        if (!ui.Pad.Feed(c)) ui.Pad.SelectedText = c.ToString();
                    Eq(Until(() => ui.Pad.Text == "Tôi đang sửa nhà "), true, "corrected while typing: " + ui.Pad.Text);
                    Eq(ui.Pad.SelectionStart, ui.Pad.TextLength, "the caret stays at the end");
                    Eq(ui.Pad.Feed('\b'), true, "Backspace");
                    Eq(ui.Pad.Text, "Tôi đang sữa nhà ", "takes it back");
                    Eq(server.Bodies.Count, 2, "asked twice in all");
                }
                using (var again = new MainWindow(true, false, testKey) { ShowInTaskbar = false, Opacity = 0 })
                {
                    Eq(((ComboBox)Everything(again).First(c => c.AccessibleName == "Cách soát")).SelectedIndex, 2, "still on after a restart");
                    Control Named(string name) => Everything(again).First(c => c.AccessibleName == name || c is Button && c.Text == name);
                    bool Says(string text) => Everything(again).OfType<Label>().Any(l => l.Text.Contains(text));
                    Eq(Named("Khóa API").Text, "", "a saved key is never shown");
                    Eq(Says("Khóa API: đã lưu"), true, "only that there is one");
                    string own = Named("Địa chỉ").Text;
                    Named("Địa chỉ").Text = "https://example.com/v1";
                    Eq(Says("là của địa chỉ khác"), true, "a key is not used for another server");
                    Named("Địa chỉ").Text = own;
                    again.Show();
                    again.Navigate(3);
                    ((Button)Named("Xóa khóa")).PerformClick();
                    using (var saved = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(testKey))
                        Eq(saved.GetValueNames().Any(n => n.StartsWith("Key ")), false, "the key is deleted");
                    Eq(Says("Khóa API: đã lưu"), false, "and gone from the page");
                }
            }
            finally { Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(testKey, false); }
        }

        // A field that records what is changed in it.
        sealed class Paper : IProofed
        {
            public readonly Session Session;
            public string Text = "";
            public int Tries, Busy;
            public Paper(Bilingual engine) { Session = new Session(engine); }
            public void Type(string keys) => Text = Tests.Type(Session, Text, keys);
            public bool? Amend(IDictionary<long, string> words, int stamp)
            {
                Tries++;
                if (Busy-- > 0) return null;
                Edit edit = Session.Amend(words);
                if (edit == null) return false;
                Text = Apply(Text, edit);
                return true;
            }
        }
        sealed class Oracle : IJudge
        {
            public Func<string, IList<Question>, Dictionary<int, string>> Answer;
            public readonly List<string> Texts = new List<string>();
            public int Used => 0;
            public bool Slow { get; set; }
            public int Daily { get; set; } = 1000;
            public Dictionary<int, string> Ask(string text, IList<Question> questions) { Texts.Add(text); return Answer(text, questions); }
        }

        // Keys as the hook hands them out: what is not a letter ends or suspends the word.
        static void TypeAll(Session session, string keys)
        {
            foreach (char c in keys)
                if (Bilingual.IsLatin(c)) session.Letter(c, Alphabet.Unicode);
                else if (char.IsDigit(c) || c == '@' || c == '_') session.Literal();
                else if (" ,.;:!?".IndexOf(c) >= 0) session.Commit(c);
                else session.Settle(c, true);
        }
        static void Put(Journal journal, string from, string to, string before = "", long word = 0) =>
            journal.Fixed(new[] { new Slip { By = Journal.Typing, From = from, To = to, Before = before, Word = word } });
        static void Proof()
        {
            // Words that are finished can still be exchanged, and one Backspace takes it back.
            var b = new Bilingual();
            var paper = new Paper(b);
            paper.Type("tooi ddang suwax nhaf vaf vie");
            Passage passage = paper.Session.Review();
            Eq(passage.Text, "tôi đang sữa nhà và ", "a passage");
            var fix = new Dictionary<long, string> { [passage.Ids[2]] = "sửa" };
            Eq(paper.Session.Reach(fix), "sữa nhà và vie".Length, "how far back");
            Eq(paper.Session.Trail, "tôi đang sữa nhà và vie", "what is on screen");
            Eq(paper.Amend(fix, 0), true, "amend");
            Eq(paper.Text, "tôi đang sửa nhà và vie", "changed behind the word being typed");
            paper.Type("ecj ");
            Eq(paper.Text, "tôi đang sửa nhà và việc ", "the word goes on");
            Eq(paper.Amend(new Dictionary<long, string> { [paper.Session.Review().Ids[3]] = "nhá" }, 0), true, "amend again");
            string taken = "";
            b.Declined = (from, to) => taken += from + ">" + to;
            paper.Type("\b");
            Eq(paper.Text + "|" + taken, "tôi đang sửa nhà và việc |nhà>nhá", "Backspace takes it back");
            paper.Type("\b");
            Eq(paper.Text, "tôi đang sửa nhà và việc", "and then deletes as usual");
            Eq(paper.Session.Amend(new Dictionary<long, string> { [passage.Ids[2]] = "sửa", [-5] = "x" }), null, "nothing left to change");
            paper.Session.Reset();
            Eq(paper.Session.Reach(fix), 0, "forgotten after a click");
            var old = new Session(b);
            string vni = "";
            foreach (char c in "suwax nhaf ") { Edit e = c == ' ' ? old.Commit(c) : old.Letter(c, Alphabet.Vni); vni = Apply(vni, e ?? new Edit { Insert = c.ToString() }); }
            Eq(Legacy.Decode(Apply(vni, old.Amend(new Dictionary<long, string> { [old.Review().Ids[0]] = "sửa" })), Alphabet.Vni), "sửa nhà ", "in VNI");

            // What leaves the computer.
            b.Suspects("gọi 0912345678 hoặc an.b@mail.com để sữa nhà http://x.vn/a?b=1", out string masked);
            Eq(Regex.IsMatch(masked, "[0-9]{2}|mail|x\\.vn"), false, "numbers and addresses are hidden: " + masked);
            Eq(masked.Length, "gọi 0912345678 hoặc an.b@mail.com để sữa nhà http://x.vn/a?b=1".Length, "letter by letter");
            foreach (string pair in (@"tệp C:\Users\Hùng\án đang|tệp ################ đang;mở /home/hung/luong để|mở ################ để;mở @~/.aws/credentials, để|mở ###################, để;" +
                "gọi 0912\u200D345 để|gọi ######## để;vào congty.vn. Xong!|vào #########. Xong!;gọi 0912 345 678 nhé|gọi #### ### ### nhé;(xem a_b)|(xem ###);Chào anh. Tôi (đang) đi... nhé|Chào anh. Tôi (đang) đi... nhé").Split(';'))
                Eq(Bilingual.Mask(pair.Split('|')[0]), pair.Split('|')[1], "hidden: " + pair);
            Eq(Regex.IsMatch(Bilingual.Mask("mail an.b@mail.com đang số1đẹp".Normalize(NormalizationForm.FormD)), "b|com|1"), false, "hidden in other forms of Unicode");
            foreach (string pair in (@"https://congty.vn/hopdong/nguyen-van-hung ddang suwax nhaf |đang sữa nhà ;C:\Users\Hung ddang suwax nhaf |đang sữa nhà ;hung.tran@gmail.com ddang suwax nhaf |đang sữa nhà ;" +
                "0912 345 678 ddang suwax nhaf |đang sữa nhà ;0912.nguyenhung ddang nhaf |đang nhà ;xem (hung) ddang nhaf |đang nhà ;chaof banj, tooi ddang |chào bạn, tôi đang ").Split(';'))
            {
                var typing = new Session(b);
                TypeAll(typing, pair.Split('|')[0]);
                string sent = Bilingual.Mask(typing.Review().Text);
                Eq(sent.EndsWith(pair.Split('|')[1]) && !Regex.IsMatch(sent.Substring(0, sent.Length - pair.Split('|')[1].Length), @"\p{L}"), true, "typed: " + pair + ": " + sent);
            }
            var clicked = new Session(b);
            clicked.Join("xem https://congty.vn/");
            TypeAll(clicked, "nguyenhung nhaf ");
            Eq(clicked.Review().Text, "########## nhà ", "typed on after an address");
            // After a click where the text cannot be read: maybe in the middle of an address.
            clicked.Reset();
            clicked.Join(null);
            TypeAll(clicked, "nguyenhung nhaf ");
            passage = clicked.Review();
            Eq(passage.Veil(Bilingual.Mask(passage.Text)) + passage.Cut, "########## nhà True", "typed on after something unknown");
            foreach (string pair in "|False;xem |True;xem. |False;x\n|False;(|False;5 |False;ng|True".Split(';'))
            {
                clicked.Reset();
                clicked.Join(pair.Split('|')[0]);
                Eq(clicked.Review().Cut.ToString(), pair.Split('|')[1], "whether the word before is unknown: " + pair);
            }
            Eq(AmendFuzz(800, 1), 0, "random corrections");

            foreach (string clean in new[] { "Hôm nay trời đẹp, chúng tôi đi học về.", "anh Dung ở sông Đuống", "khong co dau gi ca", "zậy hả, gòi nha", "Tôi dùng Excel và AutoCAD mỗi ngày." })
                Eq(b.Suspects(clean, out _).Count, 0, "not suspect: " + clean);

            foreach (string wrong in "tôi đang sữa nhà rồi|sữa|sửa;anh ấy trã tiền rồi|trã|trả;tôi sử dung máy này|dung|dụng;Tôi đang sữa.|sữa|sửa".Split(';'))
            {
                string[] w = wrong.Split('|');
                Suspect s = b.Suspects(w[0], out _).Single();
                Eq(s.Word + " " + s.Options.Take(2).Contains(w[2]) + " " + w[0].Substring(s.Start, s.Length), w[1] + " True " + w[1], "suspect: " + w[0]);
            }

            // The best word comes before the twin with the other tone.
            foreach (string wrong in "Vấn đẽ này khó lắm|đề;Tôi xem hoạt đổng của lớp|động;Tôi yêu cẩu anh|cầu".Split(';'))
                Eq(b.Suspects(wrong.Split('|')[0], out _).Any(s => s.Options[0] == wrong.Split('|')[1]), true, "best first: " + wrong);
            var ruled = new Bilingual();
            ruled.SetRules("ray=đay");
            Eq(b.Suspects("canh rau đay là", out _).Any(s => s.Word == "đay") + "|" + ruled.Suspects("canh rau đay là", out _).Any(s => s.Word == "đay"), "True|False", "a word of the user's own");
            // A right word whose neighbour is no longer remembered.
            using (var reader = new Proofreader(b))
            {
                reader.Use(Proofing.Statistics, null, false, "");
                foreach (string line in new[] {
                    "Dịp lễ xe cộ nhiều quá nên mọi người phải đi thật chậm để tránh va chạm không đáng có trên đường về quê.",
                    "Nhà khoa học trẻ tìm tòi không ngừng suốt nhiều năm để tạo ra giống lúa mới chịu được hạn và mặn rất tốt.",
                    "Đôi mắt em sáng ngời khác hẳn vẻ mệt mỏi thường ngày khi nghe tin mình đã đỗ vào trường đại học mơ ước.",
                    "Vườn quốc gia này có vô vàn hóa thạch quý mà các nhà khoa học đã tìm thấy trong nhiều năm qua ở vùng núi.",
                    "Vũ hội tối nay rất đỗi tên tuổi vì có nhiều nghệ sĩ lớn cùng về dự với đông đảo khán giả ở khắp nơi." })
                {
                    paper = new Paper(b);
                    foreach (string word in line.Split(' '))
                    {
                        paper.Type(KeysFor(word.TrimEnd('.')) + (word.EndsWith(".") ? ". " : " "));
                        reader.Consider(paper.Session.Review(), paper, 0, true);
                    }
                    Eq(paper.Text, line + " ", "a right sentence stays");
                }
                paper = new Paper(b);
                paper.Type("timf ");
                paper.Session.Reset();
                paper.Type("tofi raats say mee ");
                reader.Consider(paper.Session.Review(), paper, 0, true);
                Eq(paper.Text, "tìm tòi rất say mê ", "after a click between the two");
            }

            // The proofreader itself, one step at a time.
            var asked = new Oracle { Answer = (text, questions) => questions.Select((q, i) => new { q, i }).Where(x => x.q.Options.Contains("sửa")).ToDictionary(x => x.i, x => "sửa") };
            string folder = Path.Combine(Path.GetTempPath(), "XTypingTest-" + Guid.NewGuid().ToString("N"));
            using (var reader = new Proofreader(b))
            using (b.Journal = new Journal(folder, false))
            {
                b.Journal.Use(true, false, "", "");
                bool Step(string keys, bool patient = false)
                {
                    paper = new Paper(b);
                    paper.Type(keys);
                    return reader.Consider(paper.Session.Review(), paper, 0, patient);
                }
                reader.Use(Proofing.Model, asked, true, "test");
                Eq(Step("hoom nay trowif ddepj quas. "), true, "a clean sentence");
                Eq(asked.Texts.Count, 0, "asks nobody");
                Eq(Step("tooi ddang suwax "), false, "the last word waits for the next one");
                Eq(asked.Texts.Count, 0, "still nobody");
                Eq(Step("tooi ddang suwax nhaf "), true, "a suspect");
                Eq(asked.Texts.Count + paper.Text, "1tôi đang sửa nhà ", "asked once and changed");
                reader.Consider(paper.Session.Review(), paper, 0, true);
                Eq(asked.Texts.Count, 1, "every word once");
                paper.Busy = 2;
                paper.Type("\b");
                Eq(paper.Text, "tôi đang sữa nhà ", "taken back");
                Eq(Step("tooi ddang suwax nhaf "), true, "the same words later");
                Eq(paper.Text, "tôi đang sữa nhà ", "are not changed against the user's will");
                // Typed again the way it was, letter by letter: that is a refusal too.
                var stubborn = new Bilingual();
                string refused = "";
                stubborn.Declined = (from, to) => refused += from + ">" + to;
                paper = new Paper(stubborn);
                paper.Type("tooi ddang suwax ");
                paper.Amend(new Dictionary<long, string> { [paper.Session.Review().Ids[2]] = "sửa" }, 0);
                paper.Type("n\b\b\b\b\bsuwax ");
                Eq(paper.Text + refused, "tôi đang sữa sữa>sửa", "typed again");
                // No quiet moment: the answer is kept for the next word, and nobody is asked twice.
                Proofreader.Tries = 1;
                asked.Texts.Clear();
                paper = new Paper(b) { Busy = 1 };
                paper.Type("chuws ddang suwar nhaf suwax xe ");
                paper.Type("cux ");
                asked.Answer = (text, questions) => questions.Select((q, i) => i).ToDictionary(i => i, i => questions[i].Options[0] == "sữa" ? "sửa" : questions[i].Options[0]);
                string stood = paper.Text;
                reader.Consider(paper.Session.Review(), paper, 0, true);
                Eq(paper.Text, stood, "no quiet moment");
                Proofreader.Tries = 60;
                int put = asked.Texts.Count;
                reader.Consider(paper.Session.Review(), paper, 0, true);
                Eq(asked.Texts.Count, put, "not asked again");
                asked.Slow = true;
                int before = asked.Texts.Count;
                Eq(Step("hoj ddang suwax cuwar "), false, "a slow judge waits");
                Eq(asked.Texts.Count, before, "for the end of the sentence");
                Eq(Step("hoj ddang suwax cuwar. "), true, "and is then asked");
                Eq(asked.Texts.Count, before + 1, "once");
                asked.Slow = false;
                // Switched off while the question was on its way.
                asked.Answer = (text, questions) => { reader.Use(Proofing.Off, null, false, ""); return new Dictionary<int, string> { [0] = "sửa" }; };
                Step("bacs ddang suwax xe ");
                Eq(paper.Text, "bác đang sữa xe ", "a late answer changes nothing");
                reader.Use(Proofing.Model, asked, true, "test");
                asked.Answer = (text, questions) => throw new AgentException("hỏng", false);
                Step("em ddang suwax xe ");
                before = asked.Texts.Count;
                Step("bas ddang suwax xe ");
                Eq(asked.Texts.Count, before, "no second request right after a failure");
                asked.Answer = (text, questions) => new Dictionary<int, string>();
                asked.Daily = 0;
                reader.Use(Proofing.Model, asked, true, "test");
                Step("chij ddang suwax xe ");
                Eq(asked.Texts.Count, before, "no more than allowed in a day");
                asked.Daily = 1;
                reader.Use(Proofing.Model, asked, true, "another");
                Step("chij ddang suwax xe ");
                Eq(asked.Texts.Count, before + 1, "another service has its own count");
                asked.Daily = 1000;
                // Anything thrown is a failure, and is followed by a rest.
                asked.Answer = (text, questions) => throw new IOException();
                Step("coo ddang suwax nhaf ");
                Step("chus ddang suwax cuwar ");
                Eq(asked.Texts.Count, before + 2, "a rest after any failure");
                asked.Answer = (text, questions) => new Dictionary<int, string>();
                reader.Use(Proofing.Model, asked, true, "test");
                reader.Use(Proofing.Off, asked, true, "test");
                reader.Note(paper, paper.Session.Review(), 0);
                Eq(reader.On, false, "off");
                b.Journal.Flush(true);
                string log = File.ReadAllText(b.Journal.File);
                Eq(log.Contains("\"From\":\"sữa\",\"To\":\"sửa\",\"Before\":\"đang\",\"Undone\":true"), true, "the log " + log);
                Eq(Regex.IsMatch(log, "nhà|tôi"), false, "no sentences in the log");
            }

            // The log, and what a server gets.
            string words = Path.Combine(folder, "unsent.jsonl");
            using (var journal = new Journal(folder, false))
            {
                File.Delete(journal.File);
                Put(journal, "nghành", "ngành");
                journal.Flush(true);
                Eq(File.Exists(journal.File), false, "nothing is written unless asked for");
                using (var server = new Server("200 OK\n{}", "500 Oops\n", "200 OK\n{}"))
                {
                    journal.Use(false, true, server.Url + "/report", Secret.Lock("a-token", server.Url));
                    foreach (string line in "nghành ngành các|nghành ngành các|Nghĩa Nghỉa anh|abc1 x y|đườg đường ".Split('|'))
                        Put(journal, line.Split(' ')[0], line.Split(' ')[1], line.Split(' ')[2], line.Length);
                    journal.Undone("đườg đường ".Length, true);
                    journal.Flush(true);
                    Eq(File.Exists(journal.File), false, "reports do not switch the log on");
                    Eq(journal.Send(), 3, "three corrections sent");
                    string body = server.Bodies[0];
                    Eq(Regex.Matches(body, "\"by\"").Count, 2, "two kinds " + body);
                    Eq(body.Contains("\"from\":\"nghành\",\"to\":\"ngành\",\"before\":\"các\",\"count\":2,\"undone\":0") && body.Contains("\"from\":\"đườg\",\"to\":\"đường\",\"before\":\"\",\"count\":1,\"undone\":1"), true, "counted " + body);
                    Eq(body.Contains(Environment.MachineName) || body.Contains(Environment.UserName) || body.Contains(DateTime.Today.ToString("yyyy")), false, "nothing about the computer");
                    Eq(server.Heads[0].StartsWith("POST /report ") && server.Heads[0].Contains("Authorization: Bearer a-token"), true, "token");
                    Eq(File.Exists(words), false, "sent words are deleted");
                    // Nothing from an address bar or a code editor, and no names.
                    b.Journal = journal;
                    var hushed = new Session(b) { Quiet = true };
                    TypeAll(hushed, "beenhj vieenj nghanhf \b");
                    TypeAll(new Session(b), "congty/nghanhf ");
                    var bar = new Session(b);
                    foreach (char c in "nghanhf") bar.Letter(c, Alphabet.Unicode);
                    bar.Commit(' ', true);
                    journal.Flush(true);
                    Eq(File.Exists(words), false, "nothing is written down there");
                    TypeAll(new Session(b), "chij Nguyeetj nghanhf ");
                    journal.Flush(true);
                    Eq(File.ReadAllText(words).Contains("nguy") || !File.ReadAllText(words).Contains("\"Before\":\"\""), false, "a name before it is left out");
                    journal.Use(false, false, server.Url + "/report", "");
                    journal.Flush(true);
                    Eq(File.Exists(words), false, "switching off throws away what waited");
                    journal.Use(false, true, server.Url + "/report", Secret.Lock("a-token", server.Url));
                    b.Journal = null;
                    Put(journal, "bieets", "biết");
                    journal.Flush(true);
                    try { journal.Send(); Eq("sent", "refused", "a broken server"); } catch (WebException) { }
                    Eq(File.ReadAllLines(words).Length, 1, "kept until the server takes them");
                    Eq(journal.Send(), 1, "sent the next time");
                }
            }
            // A server that never answers does not keep the window from closing.
            using (var silent = new Silent(0))
            {
                var journal = new Journal(folder, false);
                journal.Use(true, true, silent.Url, "");
                Put(journal, "bieets", "biết");
                journal.Flush(true);
                var sending = new Thread(() => { try { journal.Send(); } catch (Exception e) when (e is WebException || e is AgentException || e is IOException) { } }) { IsBackground = true };
                sending.Start();
                Thread.Sleep(200);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Put(journal, "bieets", "biết");
                journal.Dispose();
                Eq(watch.ElapsedMilliseconds < 1000, true, "closing does not wait for the server");
            }
            b.Journal = null;
            Directory.Delete(folder, true);

            string locked = Secret.Lock(" sk-khóa ", "https://API.example.com/v1");
            Eq(Secret.Open(locked, "https://api.example.com/v2/chat"), "sk-khóa", "the key comes back for its own server");
            foreach (string other in new[] { "https://api.example.com:444/v1", "http://api.example.com/v1", "https://example.com/v1", "https://api.example.com.evil.vn/v1", "", null })
                Eq(Secret.Open(locked, other), "", "and for no other: " + other);
            byte[] kept = Convert.FromBase64String(locked);
            Eq(new[] { Encoding.UTF8, Encoding.Unicode }.Any(e => e.GetString(kept).Contains("sk-") || e.GetString(kept).Contains("example")), false, "nothing readable is kept");
            Eq(Secret.Open("rác", "https://a.vn") + Secret.Open("AAAA", "https://a.vn") + Secret.Open("", "https://a.vn") + Secret.Lock("  ", "https://a.vn"), "", "nothing from nothing");
            foreach (string pair in "abc sữa nhà |sữa nhà |True;abc sữa nhà\u00A0|sữa nhà |True;abc sửa nhà |sữa nhà |False;nhà |sữa nhà |False".Split(';'))
                Eq(WindowsInput.Ends(pair.Split('|')[0], pair.Split('|')[1]).ToString(), pair.Split('|')[2], "text on screen " + pair);
            Eq(WindowsInput.Ends(null, "x") + "|" + WindowsInput.Ends("", "x"), "|False", "an application that does not tell, and one that emptied the field");

            using (var reader = new Proofreader(b))
            {
                asked.Answer = (text, questions) => questions.Select((q, i) => new { q, i }).Where(x => x.q.Options.Contains("sửa")).ToDictionary(x => x.i, x => "sửa");
                reader.Use(Proofing.Model, asked, false, "test");
                asked.Texts.Clear();
                reader.Improve("Em đang sữa nhà gửi về tran.thi.hue@gmail.com nhé. Xem https://a.vn/hop/dong?x=nguyen đang sữa nhà! Ừ");
                Eq(asked.Texts.Count, 2, "two sentences with a suspect");
                Eq(Regex.IsMatch(string.Join(" ", asked.Texts), "tran|hue|gmail|nguyen|dong"), false, "no address is cut open: " + string.Join("|", asked.Texts));
                Eq(reader.Improve("Tôi đang sữa nhà. Gọi 0912.\r\nTrời đẹp!  "), "Tôi đang sửa nhà. Gọi 0912.\r\nTrời đẹp!  ", "a pasted text");
            }
        }
    }
}
