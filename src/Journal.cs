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
    // A correction: of which word, by what, and the word before it.
    internal sealed class Slip
    {
        public long Word;
        public string By, From, To, Before;
        public bool Undone;
    }

    // Remembers which words were corrected, by what, and whether the user took it back. Only pairs of
    // words with the word in front of them: no sentences, no names of programs, no time of day.
    // Off until the user turns it on. Sending the same lines to a server is a second, separate choice.
    internal sealed class Journal : IDisposable
    {
        internal sealed class Entry
        {
            public string Day, By, From, To, Before;
            public bool Undone;
            // Not written to the file: which word it was, when, and where it may still go. That was
            // decided by the settings of that moment.
            internal long Word;
            internal int At;
            internal bool ToLog, ToServer;
        }
        internal const string Typing = "tu"; // corrected while it was typed
        internal const int LogLimit = 1 << 20, UnsentLimit = 1 << 18, Batch = 2000;
        // The latest corrections stay in memory for so long: Backspace may still take them back.
        const int Latest = 20, Settled = 300000;
        readonly string log, unsent;
        // Whoever holds files may take door, never the other way round.
        readonly object door = new object(), files = new object();
        readonly List<Entry> waiting = new List<Entry>();
        // Taken back before they were written down here.
        readonly HashSet<long> early = new HashSet<long>();
        readonly Timer clock;
        bool keeps, reports;
        string address = "", token = "";
        DateTime due = DateTime.UtcNow.AddMinutes(1);
        // Words that wait for one server are not for another, nor for the day this is switched on again:
        // how often they had to be thrown away, and how often their file was.
        int wipes, wiped;
        int sending;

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
                bool stays = this.reports && (this.address.Length == 0 || this.address == address);
                if (!stays) wipes++;
                foreach (Entry e in waiting) { e.ToLog &= keeps; e.ToServer &= stays; }
                this.address = address ?? "";
                // Encrypted, as Secret keeps it.
                this.token = token ?? "";
                due = DateTime.UtcNow.AddMinutes(1);
            }
        }

        // Called on the thread of the keyboard hook too, so nothing here waits for a file.
        public void Fixed(IEnumerable<Slip> corrections)
        {
            lock (door)
            {
                if (!keeps && !reports) return;
                string day = DateTime.Today.ToString("yyyy-MM-dd");
                // A word with a capital may be a name, so it is not written down, not even as the word before.
                foreach (Slip s in corrections)
                    if (Plain(s.From) && Plain(s.To) && Small(s.From))
                        waiting.Add(new Entry { Day = day, By = s.By, From = s.From.Normalize(), To = Low(s.To), Before = Plain(s.Before) && Small(s.Before) ? s.Before.Normalize() : "",
                            Undone = s.Undone || s.By != Typing && early.Remove(s.Word), Word = s.Word, At = Environment.TickCount, ToLog = keeps, ToServer = reports });
                // Only when nothing could be written for a long time.
                if (waiting.Count > 5000) waiting.RemoveRange(0, 1000);
            }
        }
        // typing: the correction made while the word was typed, not a later one of the same word.
        public void Undone(long word, bool typing)
        {
            lock (door)
            {
                Entry e = waiting.FindLast(x => x.Word == word && !x.Undone && x.By == Typing == typing);
                if (e != null) { e.Undone = true; return; }
                if (typing || !keeps && !reports) return;
                if (early.Count > 100) early.Clear();
                early.Add(word);
            }
        }
        internal string[] Waiting { get { lock (door) return waiting.Select(e => (e.Before + " " + e.From + ">" + e.To + (e.Undone ? " undone" : "")).TrimStart()).ToArray(); } }
        static bool Small(string word) => !word.Any(char.IsUpper);
        static string Low(string word) => word.Normalize().ToLowerInvariant();
        static bool Plain(string word) => Regex.IsMatch(word.Normalize(), @"\A\p{L}{1,24}\z");

        void Tick()
        {
            try
            {
                bool now;
                lock (door) now = reports && DateTime.UtcNow >= due;
                if (now) Send(); else Flush(false);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is WebException || e is AgentException)
            { /* The words stay in the file for the next time. */ }
        }
        internal void Flush(bool all)
        {
            lock (files)
            {
                Entry[] toLog, toServer;
                int wanted, now = Environment.TickCount;
                lock (door)
                {
                    var ready = waiting.Where((e, i) => all || i < waiting.Count - Latest || unchecked(now - e.At) > Settled).ToList();
                    toLog = ready.Where(e => e.ToLog).ToArray();
                    toServer = ready.Where(e => e.ToServer).ToArray();
                    wanted = wipes;
                }
                // A file that another program holds is tried again later, and does not stop the other one.
                IOException trouble = null;
                bool Done(Action work)
                {
                    try { work(); return true; }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { trouble = new IOException(e.Message, e); return false; }
                }
                string Lines(Entry[] entries) => string.Concat(entries.Select(e => Agent.Json.Serialize(e) + "\n"));
                if (toLog.Length + toServer.Length > 0) Done(() => Directory.CreateDirectory(Path.GetDirectoryName(log)));
                if (toLog.Length > 0 && !Done(() =>
                {
                    if (new FileInfo(log) is FileInfo old && old.Exists && old.Length > LogLimit)
                    {
                        System.IO.File.Delete(log + ".old");
                        System.IO.File.Move(log, log + ".old");
                    }
                    System.IO.File.AppendAllText(log, Lines(toLog));
                })) toLog = new Entry[0];
                if (wiped != wanted && Done(() => { if (System.IO.File.Exists(unsent)) System.IO.File.Delete(unsent); })) wiped = wanted;
                if (toServer.Length > 0 && (wiped != wanted || !Done(() =>
                {
                    if (!(new FileInfo(unsent) is FileInfo full && full.Exists && full.Length > UnsentLimit)) System.IO.File.AppendAllText(unsent, Lines(toServer));
                }))) toServer = new Entry[0];
                lock (door)
                {
                    foreach (Entry e in toLog) e.ToLog = false;
                    foreach (Entry e in toServer) e.ToServer = false;
                    waiting.RemoveAll(e => !e.ToLog && !e.ToServer);
                }
                if (trouble != null) throw trouble;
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
        // How many corrections were sent. No lock is held while the server is talking.
        public int Send()
        {
            if (Interlocked.Exchange(ref sending, 1) != 0) throw new AgentException("Đang gửi báo cáo, hãy đợi một chút.", false);
            try
            {
                string where, secret;
                string[] lines;
                int mine;
                lock (door)
                {
                    due = DateTime.UtcNow.AddHours(1);
                    if (!Agent.Allowed(address)) throw new AgentException("Địa chỉ nhận báo cáo phải là https, hoặc http trong máy và mạng nội bộ.", true);
                }
                lock (files)
                {
                    try { Flush(false); } catch (IOException) { /* The words that could not be written wait in memory. */ }
                    lock (door)
                    {
                        // The file still has words for another server.
                        if (wiped != wipes) throw new AgentException("Tệp từ chờ gửi đang bận, hãy thử lại sau ít phút.", false);
                        mine = wiped;
                        where = address;
                        secret = Secret.Open(token, address);
                    }
                    lines = System.IO.File.Exists(unsent) ? System.IO.File.ReadLines(unsent).Take(Batch).ToArray() : new string[0];
                }
                var entries = new List<Entry>();
                foreach (string line in lines)
                    try { if (Agent.Json.Deserialize<Entry>(line) is Entry e && e.From != null) entries.Add(e); }
                    catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { /* A line cut short. */ }
                // An empty report still tells whether the address and the password are right.
                Post(where, secret, Encoding.UTF8.GetBytes(Body(entries)));
                lock (files)
                    if (wiped == mine && System.IO.File.Exists(unsent))
                    {
                        // Unless they were thrown away meanwhile, the same lines still come first.
                        string[] now = System.IO.File.ReadAllLines(unsent);
                        if (now.Take(lines.Length).SequenceEqual(lines))
                            if (now.Length > lines.Length) System.IO.File.WriteAllLines(unsent, now.Skip(lines.Length)); else System.IO.File.Delete(unsent);
                    }
                return entries.Count;
            }
            finally { Interlocked.Exchange(ref sending, 0); }
        }
        static void Post(string where, string secret, byte[] body)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.SystemDefault;
            var request = (HttpWebRequest)WebRequest.Create(where);
            request.Method = "POST";
            request.UserAgent = "X-Typing/" + Updates.Current.ToString(3);
            request.ContentType = "application/json";
            request.AllowAutoRedirect = false;
            request.Timeout = request.ReadWriteTimeout = 15000;
            request.ServicePoint.Expect100Continue = false;
            if (request.RequestUri.Scheme == "http") request.Proxy = null;
            if (secret.Length > 0) request.Headers[HttpRequestHeader.Authorization] = "Bearer " + secret;
            request.ContentLength = body.Length;
            try
            {
                using (Agent.Deadline(request, 20000))
                {
                    using (Stream output = request.GetRequestStream()) output.Write(body, 0, body.Length);
                    using (var response = (HttpWebResponse)request.GetResponse())
                        if ((int)response.StatusCode >= 300) throw new AgentException("Máy chủ nhận báo cáo trả lời " + (int)response.StatusCode + ".", true);
                }
            }
            catch (ObjectDisposedException) { throw new AgentException("Máy chủ nhận báo cáo trả lời quá chậm.", false); }
        }
        public void Dispose()
        {
            clock?.Dispose();
            try { Flush(true); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { /* Nothing more can be done while closing. */ }
        }
    }
}
