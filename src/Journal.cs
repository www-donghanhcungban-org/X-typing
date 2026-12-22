using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace XTyping
{
    // Remembers which words were corrected, by what, and whether the user took it back. Only pairs of
    // words with the word in front of them: no sentences, no names of programs, no time of day.
    // Off until the user turns it on. Sending the same lines to a server is a second, separate choice.
    internal sealed class Journal : IDisposable
    {
        internal sealed class Entry
        {
            public string Day, By, From, To, Before;
            public bool Undone;
        }
        internal const int LogLimit = 1 << 20, UnsentLimit = 1 << 18, Batch = 2000;
        readonly string log, unsent;
        readonly object door = new object(), files = new object();
        readonly List<Entry> waiting = new List<Entry>();
        // The latest corrections: Backspace may still take them back.
        Entry[] latest = new Entry[0];
        readonly Timer clock;
        bool keeps, reports;
        string address = "", token = "";
        DateTime due = DateTime.UtcNow.AddMinutes(1);

        public Journal(string folder, bool timed = true)
        {
            log = Path.Combine(folder, "corrections.jsonl");
            unsent = Path.Combine(folder, "unsent.jsonl");
            if (timed) clock = new Timer(_ => Tick(), null, 5000, 5000);
        }
        public string File => log;
        public void Use(bool keeps, bool reports, string address, string token)
        {
            lock (door)
            {
                this.keeps = keeps;
                this.reports = reports && Agent.Allowed(address);
                this.address = address ?? "";
                // Encrypted, as Secret keeps it.
                this.token = token ?? "";
                due = DateTime.UtcNow.AddMinutes(1);
            }
        }

        // Called on the thread of the keyboard hook too, so nothing here waits for a file.
        public void Fixed(string by, string from, string to, string before) => Fixed(new[] { Tuple.Create(by, from, to, before) });
        public void Fixed(IEnumerable<Tuple<string, string, string, string>> corrections)
        {
            lock (door)
            {
                if (!keeps && !reports) return;
                waiting.AddRange(latest);
                string day = DateTime.Today.ToString("yyyy-MM-dd");
                latest = corrections.Where(c => Plain(c.Item2) && Plain(c.Item3) && (c.Item4.Length == 0 || Plain(c.Item4)) &&
                        // A capital in the middle of a sentence is a name.
                        !(char.IsUpper(c.Item2[0]) && c.Item4.Length > 0))
                    .Select(c => new Entry { Day = day, By = c.Item1, From = Low(c.Item2), To = Low(c.Item3), Before = Low(c.Item4) }).ToArray();
            }
        }
        public void Undone()
        {
            lock (door) foreach (Entry e in latest) e.Undone = true;
        }
        static string Low(string word) => word.Normalize().ToLowerInvariant();
        static bool Plain(string word) => Regex.IsMatch(word.Normalize(), @"\A\p{L}{1,24}\z");

        void Tick()
        {
            if (!Monitor.TryEnter(files)) return;
            try
            {
                Flush(false);
                bool now;
                lock (door) now = reports && DateTime.UtcNow >= due;
                if (now) Send();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is WebException || e is AgentException)
            { /* The words stay in the file for the next time. */ }
            finally { Monitor.Exit(files); }
        }
        internal void Flush(bool all)
        {
            Entry[] ready;
            bool toLog, toServer;
            lock (door)
            {
                if (all) { waiting.AddRange(latest); latest = new Entry[0]; }
                ready = waiting.ToArray();
                waiting.Clear();
                toLog = keeps;
                toServer = reports;
            }
            if (ready.Length == 0) return;
            string lines = string.Concat(ready.Select(e => Agent.Json.Serialize(e) + "\n"));
            lock (files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(log));
                if (toLog)
                {
                    if (new FileInfo(log) is FileInfo old && old.Exists && old.Length > LogLimit)
                    {
                        System.IO.File.Delete(log + ".old");
                        System.IO.File.Move(log, log + ".old");
                    }
                    System.IO.File.AppendAllText(log, lines);
                }
                if (toServer && !(new FileInfo(unsent) is FileInfo full && full.Exists && full.Length > UnsentLimit)) System.IO.File.AppendAllText(unsent, lines);
            }
        }

        // What a server receives: how often each pair occurred, and nothing about who typed it.
        internal static string Body(IEnumerable<Entry> entries) => Agent.Json.Serialize(new Dictionary<string, object>
        {
            ["app"] = Updates.Current.ToString(3),
            ["items"] = entries.GroupBy(e => new { e.By, e.From, e.To, e.Before }).Select(g => new Dictionary<string, object>
            {
                ["by"] = g.Key.By, ["from"] = g.Key.From, ["to"] = g.Key.To, ["before"] = g.Key.Before, ["count"] = g.Count(), ["undone"] = g.Count(e => e.Undone)
            }).ToArray()
        });
        // How many corrections were sent.
        public int Send()
        {
            lock (files)
            {
                Flush(false);
                string where, secret;
                lock (door)
                {
                    due = DateTime.UtcNow.AddHours(1);
                    where = address;
                    secret = Secret.Open(token, address);
                }
                if (!Agent.Allowed(where)) throw new AgentException("Địa chỉ nhận báo cáo phải là https, hoặc http trong máy và mạng nội bộ.", true);
                string[] lines = System.IO.File.Exists(unsent) ? System.IO.File.ReadAllLines(unsent) : new string[0];
                var entries = new List<Entry>();
                foreach (string line in lines.Take(Batch))
                    try { if (Agent.Json.Deserialize<Entry>(line) is Entry e && e.From != null) entries.Add(e); }
                    catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { /* A line cut short. */ }
                // An empty report still tells whether the address and the password are right.
                byte[] body = Encoding.UTF8.GetBytes(Body(entries));
                ServicePointManager.SecurityProtocol = SecurityProtocolType.SystemDefault;
                var request = (HttpWebRequest)WebRequest.Create(where);
                request.Method = "POST";
                request.UserAgent = "X-Typing/" + Updates.Current.ToString(3);
                request.ContentType = "application/json";
                request.AllowAutoRedirect = false;
                request.Timeout = request.ReadWriteTimeout = 15000;
                request.ServicePoint.Expect100Continue = false;
                if (Agent.IsHere(where)) request.Proxy = null;
                if (secret.Length > 0) request.Headers[HttpRequestHeader.Authorization] = "Bearer " + secret;
                request.ContentLength = body.Length;
                using (Stream output = request.GetRequestStream()) output.Write(body, 0, body.Length);
                using (var response = (HttpWebResponse)request.GetResponse())
                    if ((int)response.StatusCode >= 300) throw new AgentException("Máy chủ nhận báo cáo trả lời " + (int)response.StatusCode + ".", true);
                if (lines.Length > Batch) System.IO.File.WriteAllLines(unsent, lines.Skip(Batch)); else System.IO.File.Delete(unsent);
                return entries.Count;
            }
        }
        public void Dispose()
        {
            clock?.Dispose();
            try { Flush(true); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { /* Nothing more can be done while closing. */ }
        }
    }
}
