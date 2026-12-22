using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace XTyping
{
    // Asks Claude Code or Codex as installed and signed in by the user on this computer. X-Typing never
    // sees the sign-in. The question goes in through standard input, never on the command line, and
    // both are started without any tool that could touch a file or the network by itself.
    internal sealed class Cli : IJudge
    {
        const int Largest = 1 << 20;
        readonly string tool, path, model;
        internal int Timeout = 90000;
        public int Used { get; private set; }
        public bool Slow => true;
        public int Daily => 300;
        // An empty folder of its own: these programs read the folder that they are started in.
        internal static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "X-Typing", "ai");

        public Cli(string tool, string path, string model)
        {
            this.tool = tool;
            this.path = path;
            this.model = (model ?? "").Trim();
        }

        // Where the program is installed, or null.
        public static string Find(string tool)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            foreach (string entry in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')
                .Concat(new[] { Path.Combine(home, ".local", "bin"), Path.Combine(roaming, "npm") }))
            {
                string folder = entry.Trim().Trim('"');
                // Never a relative folder: it would depend on where X-Typing was started.
                if (!Regex.IsMatch(folder, @"\A[A-Za-z]:\\[^""%<>|*?]*\z")) continue;
                foreach (string kind in new[] { ".exe", ".cmd" })
                {
                    string file = Path.Combine(folder, tool + kind);
                    if (File.Exists(file)) return file;
                }
            }
            return null;
        }

        static string Quoted(string text) =>
            "\"" + Regex.Replace(text, "(\\\\*)(\"|$)", m => m.Groups[1].Value + m.Groups[1].Value + (m.Groups[2].Length > 0 ? "\\\"" : "")) + "\"";
        // Everything here is fixed, apart from the name of the model.
        internal static string Arguments(string tool, string model, bool script)
        {
            if (!Regex.IsMatch(model, @"\A[A-Za-z0-9][A-Za-z0-9._:/@-]{0,99}\z")) throw new AgentException("Tên mô hình không hợp lệ.", true);
            if (tool == "codex")
                return "exec --model " + model + " -c model_reasoning_effort=medium -c approval_policy=never --sandbox read-only --skip-git-repo-check --ephemeral " +
                    "--ignore-user-config --ignore-rules --no-subagents " +
                    string.Concat(new[] { "shell_tool", "unified_exec", "apps", "plugins", "hooks", "browser_use", "computer_use", "image_generation", "daemon_auto_start" }
                        .Select(f => "--disable " + f + " ")) + "--output-schema schema.json --color never --json -";
            string common = "-p --model " + model + " --effort medium --output-format json --tools \"\" --strict-mcp-config --no-session-persistence";
            // A script passes through cmd.exe, which has its own idea of quotes. The rules then go in with the question.
            return script ? common : common + " --system-prompt " + Quoted(Agent.Rules) + " --json-schema " + Quoted(Agent.Schema);
        }

        public Dictionary<int, string> Ask(string text, IList<Question> questions)
        {
            if (path == null || !File.Exists(path)) throw new AgentException("Không tìm thấy " + tool + " trên máy này.", true);
            bool script = path.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase);
            string arguments = Arguments(tool, model, script), prompt = Agent.Prompt(text, questions);
            if (script || tool == "codex") prompt = Agent.Rules + "\n\n" + prompt;
            Directory.CreateDirectory(Folder);
            if (tool == "codex") File.WriteAllText(Path.Combine(Folder, "schema.json"), Agent.Schema);
            return Agent.Pick(Run(script ? Path.Combine(Environment.SystemDirectory, "cmd.exe") : path,
                script ? "/d /s /c \"\"" + path + "\" " + arguments + "\"" : arguments, prompt), questions);
        }
        string Run(string file, string arguments, string prompt)
        {
            var info = new ProcessStartInfo(file, arguments)
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Folder, RedirectStandardInput = true,
                RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            // cmd.exe would otherwise look in the working folder first.
            info.EnvironmentVariables["NoDefaultCurrentDirectoryInExePath"] = "1";
            using (var family = new Family())
            using (Process process = Process.Start(info))
            {
                family.Add(process);
                var complaint = new StringBuilder();
                process.ErrorDataReceived += (s, e) => { lock (complaint) if (e.Data != null && complaint.Length < 4000) complaint.AppendLine(e.Data); };
                process.BeginErrorReadLine();
                Task<Reply> reading = Task.Run(() => Follow(process.StandardOutput));
                Stream input = process.StandardInput.BaseStream;
                Task.Run(() =>
                {
                    try
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(prompt);
                        input.Write(bytes, 0, bytes.Length);
                        input.Close();
                    }
                    catch (Exception e) when (e is IOException || e is ObjectDisposedException) { /* It ended early; what it said tells why. */ }
                });
                if (!reading.Wait(Timeout)) throw new AgentException(tool + " trả lời quá chậm.", false);
                Reply reply = reading.Result;
                Used = reply.Used;
                if (reply.Answer != null && reply.Error == null) return reply.Answer;
                process.WaitForExit(500);
                string said;
                lock (complaint) said = complaint.ToString();
                throw Explain(tool, reply.Error ?? said);
            }
        }

        internal sealed class Reply { public string Answer, Error; public int Used; }
        // Reads until the answer is complete; the program itself may linger.
        internal static Reply Follow(TextReader output)
        {
            var reply = new Reply();
            int read = 0;
            for (string line; (line = output.ReadLine()) != null && (read += line.Length) < Largest; )
            {
                if (line.Length == 0 || line[0] != '{' || !(Agent.Parse(line) is Dictionary<string, object> said)) continue;
                string kind = Agent.Get(said, "type") as string;
                if (kind == "result")
                {
                    reply.Used = Agent.Tokens(said);
                    if (true.Equals(Agent.Get(said, "is_error"))) reply.Error = Agent.Get(said, "result") as string ?? Agent.Get(said, "subtype") as string ?? "";
                    else reply.Answer = Agent.Get(said, "structured_output") is Dictionary<string, object> shaped ? Agent.Json.Serialize(shaped) : Agent.Get(said, "result") as string;
                    return reply;
                }
                if (kind == "item.completed" && Agent.Get(said, "item") is Dictionary<string, object> item && "agent_message".Equals(Agent.Get(item, "type")))
                    reply.Answer = Agent.Get(item, "text") as string;
                else if (kind == "turn.completed") { reply.Used = Agent.Tokens(said); return reply; }
                else if (kind == "turn.failed" || kind == "error")
                {
                    reply.Error = (Agent.Get(said, "error") is Dictionary<string, object> detail ? Agent.Get(detail, "message") : Agent.Get(said, "message")) as string ?? "";
                    if (kind == "turn.failed") return reply;
                }
            }
            return reply;
        }
        internal static AgentException Explain(string tool, string said)
        {
            string low = said.ToLowerInvariant();
            bool Says(params string[] parts) => parts.Any(low.Contains);
            if (Says("/login", "log in", "logged in", "login", "sign in", "unauthorized", "401", "api key"))
                return new AgentException("Chưa đăng nhập " + tool + ". Mở Terminal, chạy " + tool + " và đăng nhập.", true);
            if (Says("limit", "quota", "429")) return new AgentException("Đã hết hạn mức của gói " + tool + ".", false);
            if (Says("unexpected argument", "unknown option", "unknown feature", "unrecognized")) return new AgentException("Bản " + tool + " này quá cũ. Hãy cập nhật rồi thử lại.", true);
            if (Says("model") && Says("not found", "not supported", "not exist", "invalid", "access")) return new AgentException(tool + " không có mô hình này.", true);
            // Only the last line, and without anything that looks like an account.
            string last = Regex.Replace(said.Trim().Split('\n').Last().Trim(), @"\S+@\S+", "***");
            return new AgentException(tool + " không trả lời. " + (last.Length > 160 ? last.Substring(0, 160) + "…" : last), false);
        }

        // Everything the program starts ends with it, also when X-Typing itself is closed.
        sealed class Family : IDisposable
        {
            [StructLayout(LayoutKind.Sequential)]
            struct Limits
            {
                public long ProcessTime, JobTime;
                public uint Flags;
                public UIntPtr Least, Most;
                public uint Active;
                public UIntPtr Affinity;
                public uint Priority, Scheduling;
                public ulong ReadCount, WriteCount, OtherCount, ReadBytes, WriteBytes, OtherBytes;
                public UIntPtr ProcessMemory, JobMemory, PeakProcess, PeakJob;
            }
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr security, string name);
            [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int kind, ref Limits limits, int size);
            [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
            [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
            readonly IntPtr job = CreateJobObject(IntPtr.Zero, null);
            public Family()
            {
                var limits = new Limits { Flags = 0x2000 }; // kill on close
                SetInformationJobObject(job, 9, ref limits, Marshal.SizeOf(typeof(Limits)));
            }
            public void Add(Process process)
            {
                try { AssignProcessToJobObject(job, process.Handle); }
                catch (InvalidOperationException) { /* Already over. */ }
            }
            public void Dispose() => CloseHandle(job);
        }
    }
}
