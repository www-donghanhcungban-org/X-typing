using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace XTyping
{
    // Where the words were typed.
    internal interface IProofed
    {
        // True: changed on screen. False: it will not be. Null: not at this moment, ask again shortly.
        bool? Amend(IDictionary<long, string> words, int stamp);
    }

    internal enum Proofing { Off, Statistics, Model }

    // Reads finished words again as a sentence, on a thread of its own. Nothing happens until the
    // gate in Doubt.cs suspects a word. A clear case is settled on this computer; only the
    // others are put to a model, and only when the user chose one.
    internal sealed class Proofreader : IDisposable
    {
        // From this margin the neighbours alone are right 99 times in 100, and one right word in many
        // thousands is changed. Measured with "Tests.exe Mend": 28 corrects half as many again, but spoils
        // three times as many right ones.
        internal static double Certain = 32;
        // A word at the end of the text waits this long for the next one to judge it by.
        internal static int Patience = 700;

        readonly Bilingual engine;
        readonly object door = new object();
        readonly HashSet<long> seen = new HashSet<long>();
        // Corrections the user took back are not offered again.
        readonly HashSet<string> declined = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Words that a judge left as they were, with their neighbours: the same question has the same answer.
        readonly HashSet<string> settled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool closing;
        IProofed target;
        Passage passage;
        int stamp, noted;
        Proofing mode;
        IJudge judge;
        bool remote;
        string label = "";
        // How often each service was asked today.
        readonly Dictionary<string, int> calls = new Dictionary<string, int>();
        int failures, resume;
        bool resting, stopped;
        DateTime day;
        // Corrections that found no quiet moment while the user typed on.
        sealed class Late
        {
            public IProofed Where;
            public int When;
            public Dictionary<long, string> Words;
            public List<Slip> Notes;
        }
        Late late;

        // What the last request did, for the settings page. Raised on the worker's thread.
        public event Action<string> Said;

        public Proofreader(Bilingual engine)
        {
            this.engine = engine;
            engine.Declined = (from, to) => { lock (door) declined.Add(from + ">" + to); };
            var worker = new Thread(Work) { IsBackground = true, Name = "X-Typing proofreader", Priority = ThreadPriority.BelowNormal };
            worker.SetApartmentState(ApartmentState.MTA);
            worker.Start();
        }
        public bool On { get { lock (door) return mode != Proofing.Off; } }
        public void Use(Proofing mode, IJudge judge, bool remote, string label)
        {
            lock (door)
            {
                this.mode = mode;
                this.judge = mode == Proofing.Model ? judge : null;
                this.remote = remote;
                this.label = Tag(label);
                resting = stopped = false;
                failures = 0;
                passage = null;
                late = null;
            }
        }

        // A model may be a file: its folder would tell who the user is.
        internal static string Tag(string model)
        {
            string name = Regex.Replace((model ?? "").Split('/', '\\').Last(), @"[^\w.: -]", "").Trim();
            return name.Length == 0 ? "ai" : name.Substring(0, Math.Min(60, name.Length));
        }

        // Called for every finished word, on the thread of the keyboard hook: it only leaves the text here.
        public void Note(IProofed target, Passage passage, int stamp)
        {
            lock (door)
            {
                if (mode == Proofing.Off || passage.Ids.Length == 0) return;
                this.target = target;
                this.passage = passage;
                this.stamp = stamp;
                noted = Environment.TickCount;
                Monitor.Pulse(door);
            }
        }
        public void Dispose()
        {
            lock (door) { closing = true; Monitor.PulseAll(door); }
        }

        void Work()
        {
            Passage done = null;
            while (true)
            {
                Passage now;
                IProofed where;
                int when, age;
                lock (door)
                {
                    while (!closing && (passage == null || passage == done)) Monitor.Wait(door);
                    if (closing) return;
                    now = passage;
                    where = target;
                    when = stamp;
                    age = unchecked(Environment.TickCount - noted);
                }
                try
                {
                    if (Consider(now, where, when, age >= Patience)) done = now;
                    else lock (door) if (passage == now && !closing) Monitor.Wait(door, Math.Max(20, Patience - age));
                }
                catch (Exception e) { done = now; Said?.Invoke("Lỗi khi soát câu: " + e.GetType().Name); }
            }
        }

        // A suspect in a passage, and the number of its word.
        struct Case { public Question Question; public int At; public long Id; public bool Last; }

        // False when something still waits: a last word for its neighbour, or a slow judge for the end of the sentence.
        internal bool Consider(Passage now, IProofed where, int when, bool patient)
        {
            Late again;
            lock (door) { again = late; late = null; }
            if (again != null && again.Where == where && again.When == when) Hand(again);
            string whole = now.Text.Substring(0, now.Text.LastIndexOf(' ') + 1);
            int latest = now.Starts.Count(s => s < whole.Length) - 1;
            bool complete = true, ended = Regex.IsMatch(whole, @"[.!?] +$") && whole.Length == now.Text.Length;
            var sure = new List<Case>();
            var open = new List<Case>();
            List<Suspect> suspects = engine.Suspects(now.Text, out string masked);
            masked = now.Veil(masked);
            foreach (Suspect s in suspects)
            {
                int at = Array.IndexOf(now.Starts, s.Start);
                // Without the word before it, "tòi" of "tìm tòi" looks like a mistake.
                if (at < 0 || at == 0 && now.Cut || now.Unsure[at]) continue;
                lock (door) if (seen.Contains(now.Ids[at])) continue;
                bool last = at == latest && Regex.IsMatch(whole, @"\p{L} +$");
                if (last && !patient) { complete = false; continue; }
                lock (door) if (settled.Contains(Around(now, at))) continue;
                var found = new Case { Question = engine.Ask(now.Text, s), At = at, Id = now.Ids[at], Last = last };
                (s.Margin >= Certain && !double.IsInfinity(s.Margin) ? sure : open).Add(found);
            }
            foreach (Case c in sure) See(c.Id);
            if (sure.Count > 0) Deliver(where, when, masked, now, sure.ToDictionary(c => c, c => 1), "cau");
            if (open.Count == 0) return complete;
            IJudge asked;
            string by;
            lock (door)
            {
                if (judge == null || Paused()) return complete;
                // A slow judge is asked once about the whole sentence, unless the first suspect is about to leave the passage.
                if (judge.Slow && !patient && !ended && !(now.Ids.Length > 13 && open[0].At < 5)) return false;
                if (!Spend()) return complete;
                asked = judge;
                by = label;
            }
            foreach (Case c in open) See(c.Id);
            int start = Environment.TickCount;
            Dictionary<int, string> chosen = Put(asked, masked, open.Select(c => c.Question).ToList());
            if (chosen == null) return complete;
            // Switched off, or another service was chosen, while it was thinking.
            lock (door) if (judge != asked) return complete;
            var fixes = new Dictionary<Case, int>();
            for (int i = 0; i < open.Count; i++)
                if (chosen.TryGetValue(i, out string word)) fixes[open[i]] = Array.IndexOf(open[i].Question.Options, word);
                else lock (door)
                {
                    if (settled.Count < 4000) settled.Add(Around(now, open[i].At));
                    // The next word may show what this one did not.
                    if (open[i].Last) seen.Remove(open[i].Id);
                }
            int changed = fixes.Count == 0 ? 0 : Deliver(where, when, masked, now, fixes, by);
            Said?.Invoke($"Lần gần nhất: hỏi về {open.Count} từ, AI đổi {fixes.Count}, đã sửa {changed}, mất {unchecked(Environment.TickCount - start) / 1000.0:0.0} giây.");
            return complete;
        }
        static string Around(Passage now, int at)
        {
            int from = now.Starts[Math.Max(0, at - 1)], to = at + 2 < now.Starts.Length ? now.Starts[at + 2] : now.Text.Length;
            return now.Text.Substring(from, to - from).Trim();
        }
        bool Paused() => stopped || resting && unchecked(Environment.TickCount - resume) < 0;
        bool Spend()
        {
            if (!remote) return true;
            if (day != DateTime.Today) { day = DateTime.Today; calls.Clear(); }
            int most = judge.Daily;
            calls.TryGetValue(label, out int used);
            calls[label] = ++used;
            if (used <= most) return true;
            if (used == most + 1) Said?.Invoke("Đã đủ " + most + " lần hỏi AI hôm nay. Mai soát tiếp, phần trong máy vẫn chạy.");
            return false;
        }
        // Null when the judge did not answer; then nothing is asked for a while.
        Dictionary<int, string> Put(IJudge asked, string masked, List<Question> questions)
        {
            try
            {
                Dictionary<int, string> chosen = asked.Ask(masked, questions);
                lock (door) if (asked == judge) { failures = 0; resting = false; }
                return chosen;
            }
            catch (Exception error)
            {
                AgentException e = error as AgentException ?? new AgentException("Lỗi khi hỏi AI: " + error.GetType().Name + ".", false);
                lock (door)
                    if (asked == judge)
                    {
                        stopped = e.Final;
                        resting = true;
                        // Half a minute, a minute, two… at most a quarter of an hour.
                        resume = unchecked(Environment.TickCount + Math.Max(e.Wait, Math.Min(900, 30 << Math.Min(failures++, 5))) * 1000);
                    }
                Said?.Invoke(e.Message + (e.Final ? " Đã tạm dừng, hãy kiểm tra cài đặt." : " Sẽ thử lại sau."));
                return null;
            }
        }
        void See(long id)
        {
            lock (door)
            {
                if (seen.Count > 4000) seen.Clear();
                seen.Add(id);
            }
        }
        // The user may be in the middle of a word: wait for a pause, but not for long. Returns how many words changed.
        int Deliver(IProofed where, int when, string masked, Passage now, Dictionary<Case, int> picks, string by)
        {
            var words = new Dictionary<long, string>();
            var notes = new List<Slip>();
            foreach (var pick in picks)
            {
                string from = pick.Key.Question.Options[0], to = pick.Key.Question.Options[pick.Value];
                lock (door) if (declined.Contains(from + ">" + to)) continue;
                words[pick.Key.Id] = to;
                notes.Add(new Slip { Word = pick.Key.Id, By = by, From = from, To = to, Before = now.Ahead(masked, pick.Key.At) });
            }
            return words.Count == 0 ? 0 : Hand(new Late { Where = where, When = when, Words = words, Notes = notes });
        }
        internal static int Tries = 60;
        int Hand(Late item)
        {
            for (int i = 0; i < Tries; i++)
            {
                lock (door) if (closing || mode == Proofing.Off) return 0;
                bool? changed = item.Where.Amend(item.Words, item.When);
                if (changed == false) return 0;
                if (changed == true)
                {
                    engine.Journal?.Fixed(item.Notes.Where(n => item.Words.ContainsKey(n.Word)));
                    return item.Words.Count;
                }
                Thread.Sleep(100);
            }
            // Once more when the next word is finished.
            lock (door) if (mode != Proofing.Off) late = item;
            return 0;
        }

        // A whole text at once, sentence by sentence, for “Sửa đoạn đã dán”.
        internal const int Sentences = 40;
        public string Improve(string text)
        {
            IJudge asked;
            string by;
            lock (door) { asked = Paused() ? null : judge; by = label; }
            var better = new StringBuilder();
            int end = 0, requests = 0;
            // Cut where no address can be cut in two.
            foreach (Match part in Regex.Matches(Bilingual.Mask(text), @"[^.!?\r\n]+[.!?]*"))
            {
                better.Append(text, end, part.Index - end);
                end = part.Index + part.Length;
                string sentence = text.Substring(part.Index, part.Length);
                var fixes = new List<KeyValuePair<Question, string>>();
                var open = new List<Question>();
                List<Suspect> suspects = engine.Suspects(sentence, out string masked);
                foreach (Suspect s in suspects)
                {
                    Question q = engine.Ask(sentence, s);
                    if (s.Margin >= Certain && !double.IsInfinity(s.Margin)) fixes.Add(new KeyValuePair<Question, string>(q, q.Options[1]));
                    else open.Add(q);
                }
                bool allowed = open.Count > 0 && asked != null && sentence.Length <= 600 && requests < Sentences;
                if (allowed) lock (door) allowed = judge == asked && Spend();
                if (allowed)
                {
                    requests++;
                    Dictionary<int, string> chosen = Put(asked, masked, open);
                    if (chosen == null) asked = null;
                    else foreach (var pick in chosen) fixes.Add(new KeyValuePair<Question, string>(open[pick.Key], pick.Value));
                }
                var mended = new StringBuilder(sentence);
                lock (door) fixes.RemoveAll(f => declined.Contains(f.Key.Options[0] + ">" + f.Value));
                engine.Journal?.Fixed(fixes.Where(f => open.Contains(f.Key)).Select(f => new Slip { By = by, From = f.Key.Options[0], To = f.Value, Before = "" }));
                foreach (var fix in fixes.OrderByDescending(f => f.Key.Start)) mended.Remove(fix.Key.Start, fix.Key.Length).Insert(fix.Key.Start, fix.Value);
                better.Append(mended);
            }
            return better.Append(text, end, text.Length - end).ToString();
        }
    }
}
