using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace XTyping
{
    internal static partial class Tests
    {
        // One sentence as the gate sees it. Anything but a comma-free run of words breaks it.
        internal static List<string> InWords(string text)
        {
            var words = new List<string>();
            foreach (Match m in Regex.Matches(text.Normalize(), @"\p{L}+|[^\p{L}\s]+"))
                words.Add(char.IsLetter(m.Value[0]) ? m.Value : null);
            return words;
        }
        // Gate <sentences.tsv> [clean text]: how often the local gate asks about a real mistake,
        // and how often about a sentence that has none. Each line: wrong, tab, right.
        static void Gate(string[] args)
        {
            var engine = new Bilingual();
            Bilingual.Doubtful = -20;
            var hits = new List<Tuple<double, bool, bool, bool>>(); // margin, a mistake, the right word is offered, and offered first
            var alone = new List<Tuple<double, bool, bool>>();
            int mistakes = 0, words = 0;
            foreach (var item in File.ReadLines(args[1]).AsParallel().AsOrdered().Select(line =>
            {
                string[] pair = line.Split('\t');
                List<string> before = InWords(pair[0]), after = InWords(pair[1]);
                return Tuple.Create(before, after, before.Count == after.Count ? engine.Suspects(before) : null);
            }))
            {
                List<string> wrong = item.Item1, right = item.Item2;
                if (item.Item3 == null) continue;
                words += wrong.Count(w => w != null);
                mistakes += Enumerable.Range(0, wrong.Count).Count(i => !string.Equals(wrong[i], right[i], StringComparison.OrdinalIgnoreCase));
                foreach (Suspect s in item.Item3)
                    {
                    string meant = Bilingual.Older((right[s.Index] ?? "").ToLowerInvariant());
                    if (s.Lonely) alone.Add(Tuple.Create(s.Margin, s.Word != meant, s.Options.Contains(meant)));
                    hits.Add(Tuple.Create(s.Margin, s.Word != meant, s.Options.Contains(meant), s.Options[0] == meant));
                }
            }
            var clean = new List<double>();
            int cleanWords = 0, sentences = 0;
            foreach (string path in args.Skip(2))
                foreach (var item in File.ReadLines(path).SelectMany(l => Regex.Split(l, @"(?<=[.!?])\s")).Select(InWords)
                    .Where(l => l.Count(w => w != null) >= 3).AsParallel().Select(l => Tuple.Create(l, engine.Suspects(l))))
                {
                    sentences++;
                    cleanWords += item.Item1.Count(w => w != null);
                    if (item.Item2.Count > 0) clean.Add(item.Item2.Max(s => s.Margin));
                }
            Console.WriteLine($"{mistakes} mistakes in {words} words; clean: {sentences} sentences, {cleanWords} words");
            foreach (double limit in new double[] { 0, 4, 8, 10, 12, 14, 16, 20, 24, 30 })
            {
                var asked = hits.Where(h => h.Item1 >= limit).ToArray();
                int real = asked.Count(h => h.Item2);
                Console.WriteLine($"  limit {limit,3}: asks about {100.0 * real / mistakes:0.0}% of the mistakes, right word offered {100.0 * asked.Count(h => h.Item2 && h.Item3) / Math.Max(1, real):0.0}%, " +
                    $"offered first {100.0 * asked.Count(h => h.Item2 && h.Item4) / Math.Max(1, real):0.0}%, " +
                    $"other words {100.0 * (asked.Length - real) / words:0.00}%; clean sentences asked about {100.0 * clean.Count(c => c >= limit) / Math.Max(1, sentences):0.0}%");
            }
            foreach (double floor in new double[] { -10, -5, 0, 5 })
            {
                var more = alone.Where(a => a.Item1 >= floor && a.Item1 < 10).ToArray();
                int cleaner = args.Skip(2).SelectMany(File.ReadLines).SelectMany(l => Regex.Split(l, @"(?<=[.!?])\s")).Select(InWords).Where(l => l.Count(w => w != null) >= 3)
                    .Count(l => engine.Suspects(l).Any(s => s.Lonely && s.Margin >= floor && s.Margin < 10));
                Console.WriteLine($"  lonely from {floor}: {more.Length} more, {more.Count(a => a.Item2)} mistakes, {more.Count(a => a.Item2 && a.Item3)} with the right word offered; clean sentences {100.0 * cleaner / Math.Max(1, sentences):0.0}%");
            }
            Console.WriteLine("Real words only, the first option taken without asking anybody:");
            foreach (double limit in new double[] { 8, 12, 16, 20, 24, 28, 32, 36, 40 })
            {
                var taken = hits.Where(h => h.Item1 >= limit && !double.IsInfinity(h.Item1)).ToArray();
                Console.WriteLine($"  limit {limit,3}: {taken.Length} changed, {100.0 * taken.Count(h => h.Item2 && h.Item4) / Math.Max(1, taken.Length):0.0}% right, " +
                    $"{100.0 * taken.Count(h => !h.Item2) / Math.Max(1, taken.Length):0.0}% were right before; clean sentences changed {100.0 * clean.Count(c => c >= limit && !double.IsInfinity(c)) / Math.Max(1, sentences):0.0}%");
            }
        }
        // Suspects <text>: every word that is rather another one, with how much rather.
        static void Suspects(string path)
        {
            var engine = new Bilingual();
            Bilingual.Doubtful = 0;
            foreach (string line in File.ReadLines(path))
                Console.WriteLine(line.Split('\t')[0] + "  →  " + string.Join("; ", engine.Suspects(line.Split('\t')[0], out _).Select(s => $"{s.Word} {s.Margin:0.0}{(s.Lonely ? " lonely" : "")} ({string.Join(" ", s.Options)})")));
        }
        // Judge <sentences.tsv> <address, claude or codex> <model> <seconds> [least margin] [most margin] [sentences]: what a model
        // makes of the questions the gate asks. Real sentences with real mistakes, always in the same mixed order.
        static void Judge(string[] args)
        {
            var engine = new Bilingual();
            double least = args.Length > 5 ? double.Parse(args[5]) : Bilingual.Doubtful, most = args.Length > 6 ? double.Parse(args[6]) : double.PositiveInfinity;
            Bilingual.Doubtful = least;
            int count = args.Length > 7 ? int.Parse(args[7]) : int.MaxValue;
            IJudge agent = args[2] == "claude" || args[2] == "codex" ? new Cli(args[2], Cli.Find(args[2]), args[3]) : (IJudge)new Agent(new Provider { Name = "test", Url = args[2], Claude = args[2].Contains("anthropic") }, args[2], args[3], Secret.Lock(Environment.GetEnvironmentVariable("XT_KEY"), args[2])) { Timeout = 60000 };
            var random = new Random(7);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int wrong = 0, mended = 0, spoiled = 0, kept = 0, fine = 0, broken = 0, first = 0, asked = 0, tokens = 0;
            var times = new List<double>();
            var report = new List<string>();
            foreach (string line in File.ReadLines(args[1]).OrderBy(_ => random.Next()))
            {
                if (clock.Elapsed.TotalSeconds > double.Parse(args[4]) || asked >= count) break;
                string text = line.Split('\t')[0], right = line.Split('\t')[1];
                List<string> before = InWords(text), after = InWords(right);
                var suspects = engine.Suspects(text, out string masked).Where(s => s.Margin <= most).ToList();
                if (before.Count != after.Count || suspects.Count == 0 || text.Length > 400) continue;
                var questions = suspects.Select(s => engine.Ask(text, s)).ToList();
                double start = clock.Elapsed.TotalSeconds;
                Dictionary<int, string> chosen;
                try { chosen = agent.Ask(masked, questions); }
                catch (AgentException e) { Console.WriteLine(e.Message); if (e.Final) return; continue; }
                times.Add(clock.Elapsed.TotalSeconds - start);
                tokens += agent.Used;
                asked++;
                // The same words, found by position among the letters-only words.
                var spots = Regex.Matches(text, @"\p{L}+|[^\p{L}\s]+").Cast<Match>().ToList();
                for (int i = 0; i < questions.Count; i++)
                {
                    int at = spots.FindIndex(m => m.Index == questions[i].Start);
                    if (at < 0 || after[at] == null) continue;
                    string was = before[at].ToLowerInvariant(), meant = Bilingual.Older(after[at].ToLowerInvariant());
                    string now = Bilingual.Older((chosen.TryGetValue(i, out string pick) ? pick : was).ToLowerInvariant());
                    was = Bilingual.Older(was);
                    if (was == meant) { if (now == meant) fine++; else broken++; }
                    else
                    {
                        wrong++;
                        if (Bilingual.Older(questions[i].Options[1].ToLowerInvariant()) == meant) first++;
                        if (now == meant) mended++; else if (now == was) kept++; else spoiled++;
                    }
                    if (now != meant) report.Add($"{was}\t{now}\t{meant}\t{suspects[i].Margin:0}\t{string.Join(" ", questions[i].Options)}\t{text}");
                }
            }
            File.WriteAllLines("dist/judge-" + Regex.Replace(args[3], "[^A-Za-z0-9.-]", "_") + ".tsv", report, System.Text.Encoding.UTF8);
            times.Sort();
            Console.WriteLine($"{asked} sentences, {tokens / Math.Max(1, asked)} tokens each, median {times[times.Count / 2]:0.0} s, slowest {times[times.Count - 1]:0.0} s");
            Console.WriteLine($"{wrong} mistakes: {mended} corrected ({100.0 * mended / Math.Max(1, wrong):0}%), {kept} left, {spoiled} made another word; the first option alone would correct {first}");
            Console.WriteLine($"{fine + broken} words that were right: {fine} kept, {broken} spoiled");
        }
        static Edit PressOn(Session s, char c, Alphabet code)
        {
            if (c == '\b') return s.Backspace() ?? new Edit { Remove = 1, Insert = "" };
            if (Bilingual.IsLatin(c)) return s.Letter(c, code) ?? new Edit { Insert = c.ToString() };
            if (" ,.;:!?".IndexOf(c) >= 0) return s.Commit(c) ?? new Edit { Insert = c.ToString() };
            Edit e = char.IsDigit(c) || c == '@' || c == '_' ? s.Literal() : s.Settle(c, true) ?? new Edit { Insert = "" };
            e.Insert += c;
            return e;
        }
        // Random typing with random corrections of earlier words, in every alphabet. A second session
        // that never sees a correction which was taken back must stay the same.
        static int AmendFuzz(int rounds, int seed)
        {
            var random = new Random(seed);
            string[] pool = Bilingual.Known.ToArray(), foreign = Bilingual.Foreign.Concat(Bilingual.Shared).ToArray();
            var codes = new[] { Alphabet.Unicode, Alphabet.Vni, Alphabet.Tcvn, Alphabet.Decomposed };
            const string stops = " ,.;:!?";
            int broken = 0, amends = 0, undos = 0;
            for (int round = 0; round < rounds; round++)
            {
                Alphabet code = codes[round % 4];
                var engine = new Bilingual { Modern = random.Next(2) == 0, AutoCorrect = random.Next(4) > 0 };
                Session a = new Session(engine), b = new Session(engine);
                string A = "", B = "";
                bool twin = true;
                var log = new StringBuilder();
                void Must(bool fine, string what) { if (!fine) throw new InvalidOperationException(what); }
                string Put(string text, Edit e)
                {
                    Must(e.Remove <= text.Length || text.Length == 0, "removes more than there is");
                    return text.Length == 0 ? e.Insert : Apply(text, e);
                }
                try
                {
                    for (int step = 0; step < 30; step++)
                    {
                        int kind = random.Next(12), up = random.Next(8);
                        string keys = kind < 2 ? new string('\b', random.Next(1, 6)) : kind == 2 ? foreign[random.Next(foreign.Length)] : KeysFor(pool[random.Next(pool.Length)]);
                        if (kind >= 2)
                        {
                            keys = up == 0 ? keys.ToUpperInvariant() : up == 1 ? char.ToUpperInvariant(keys[0]) + keys.Substring(1) : keys;
                            if (random.Next(6) > 0) keys += " ,.!? :1("[random.Next(12) < 8 ? 0 : random.Next(9)];
                        }
                        foreach (char c in keys)
                        {
                            log.Append(c == '\b' ? '<' : c);
                            A = Put(A, PressOn(a, c, code));
                            if (twin) B = Put(B, PressOn(b, c, code));
                            Must(!twin || A == B, "differs after taking back: " + A + " / " + B);
                            Must(A.EndsWith(a.Trail, StringComparison.Ordinal), "not on screen: " + a.Trail);
                        }
                        if (random.Next(3) > 0) continue;
                        Passage p = a.Review();
                        if (p.Ids.Length == 0 || p.Text.Contains("#")) continue;
                        string Piece(int i) => p.Text.Substring(p.Starts[i], (i + 1 < p.Starts.Length ? p.Starts[i + 1] : p.Text.Length) - p.Starts[i]);
                        var fix = new Dictionary<long, string>();
                        for (int n = random.Next(1, 4); n > 0; n--)
                        {
                            int i = random.Next(p.Ids.Length);
                            string was = Piece(i).TrimEnd(stops.ToCharArray()), to = pool[random.Next(pool.Length)];
                            fix[p.Ids[i]] = was.Length > 1 && was == was.ToUpperInvariant() ? to.ToUpperInvariant() : char.IsUpper(was[0]) ? char.ToUpperInvariant(to[0]) + to.Substring(1) : to;
                        }
                        string before = A, trail = a.Trail;
                        int reach = a.Reach(fix);
                        Edit e = a.Amend(fix);
                        if (e == null) continue;
                        amends++;
                        Must(e.Remove <= reach, "reaches too far");
                        A = Put(A, e);
                        Must(A.EndsWith(a.Trail, StringComparison.Ordinal), "after a correction: " + a.Trail);
                        Must(A.Substring(0, A.Length - a.Trail.Length) == before.Substring(0, before.Length - trail.Length), "the text before changed");
                        Passage q = a.Review();
                        string want = string.Concat(p.Ids.Select((id, i) => (fix.TryGetValue(id, out string t) && engine.Spell(t) != null ? t : Piece(i).TrimEnd(stops.ToCharArray())) + Piece(i).Substring(Piece(i).TrimEnd(stops.ToCharArray()).Length)));
                        Must(q.Text == want && q.Ids.SequenceEqual(p.Ids), "other words changed: " + q.Text + " / " + want);
                        Must(a.Trail.StartsWith(Legacy.Encode(q.Text, code), StringComparison.Ordinal), "in another alphabet: " + a.Trail);
                        if (random.Next(4) == 0) { twin = false; continue; }
                        undos++;
                        A = Put(A, a.Backspace() ?? new Edit { Remove = 1, Insert = "" });
                        Must(A == before && a.Trail == trail && a.Restored, "taken back: " + A + " / " + before);
                    }
                }
                catch (InvalidOperationException e) { if (++broken <= 10) Console.WriteLine($"  {code} {e.Message}: {log}"); }
            }
            Console.WriteLine($"{amends} corrections and {undos} taken back in {rounds} random sessions with seed {seed}, {broken} broken");
            return broken;
        }
        // Mend <sentences> [patient]: types every sentence with only the statistics behind it, the way a
        // user does, and compares every word. A line is a sentence that is right, or: wrong, tab, right.
        // patient: with a pause after every word.
        static void Mend(string[] args)
        {
            bool patient = args.Length > 2 && args[2] == "patient";
            if (args.Length > 3) Proofreader.Certain = double.Parse(args[3]);
            var results = File.ReadLines(args[1]).Where(l => l.Trim().Length > 0).SelectMany(l => l.Contains("\t") ? new[] { l } : Regex.Split(l, @"(?<=[.!?])\s")).AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(line =>
            {
                string[] pair = line.Normalize().Split('\t');
                string Typed(Proofing mode)
                {
                    var engine = Shared.Value;
                    var paper = new Paper(engine);
                    var reader = Readers.Value;
                    reader.Use(mode, null, false, "");
                    foreach (Match m in Regex.Matches(pair[0].Trim() + " ", @"\p{L}+|[^\p{L}]"))
                    {
                        foreach (char k in char.IsLetter(m.Value[0]) ? KeysFor(m.Value) : m.Value) paper.Text = Apply(paper.Text, PressOn(paper.Session, k, Alphabet.Unicode));
                        if (mode != Proofing.Off && " ,.;:!?".IndexOf(m.Value[0]) >= 0) reader.Consider(paper.Session.Review(), paper, 0, patient);
                    }
                    return paper.Text;
                }
                List<string> plain = InWords(Typed(Proofing.Off)), mended = InWords(Typed(Proofing.Statistics)), meant = InWords(pair[pair.Length - 1]);
                int good = 0, bad = 0, other = 0;
                var said = new List<string>();
                if (plain.Count == mended.Count && plain.Count == meant.Count)
                    for (int i = 0; i < plain.Count; i++)
                    {
                        if (plain[i] == mended[i]) continue;
                        string Low(string w) => Bilingual.Older((w ?? "").ToLowerInvariant());
                        if (Low(mended[i]) == Low(meant[i])) good++; else if (Low(plain[i]) == Low(meant[i])) bad++; else other++;
                        if (Low(mended[i]) != Low(meant[i])) said.Add($"{plain[i]} → {mended[i]} ({meant[i]}): {pair[0]}");
                    }
                return Tuple.Create(plain.Count(w => w != null), good, bad, other, said, bad > 0);
            }).ToList();
            File.WriteAllLines("dist/mend.txt", results.SelectMany(r => r.Item5), Encoding.UTF8);
            Console.WriteLine($"{Path.GetFileName(args[1])}{(patient ? ", pauses" : "")}, limit {Proofreader.Certain}: {results.Count} sentences, {results.Sum(r => r.Item1)} words; {results.Sum(r => r.Item2)} mistakes corrected, " +
                $"{results.Sum(r => r.Item4)} made another wrong word, {results.Sum(r => r.Item3)} right words spoiled in {results.Count(r => r.Item6)} sentences");
        }
        static readonly System.Threading.ThreadLocal<Bilingual> Shared = new System.Threading.ThreadLocal<Bilingual>(() => new Bilingual());
        static readonly System.Threading.ThreadLocal<Proofreader> Readers = new System.Threading.ThreadLocal<Proofreader>(() => new Proofreader(Shared.Value));
    }
}
