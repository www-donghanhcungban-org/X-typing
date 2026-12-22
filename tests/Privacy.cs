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
    // What leaves this computer or is written down, whichever way the text came about.
    internal static partial class Tests
    {
        // Besides the usual keys: \t is F9, \u0001 a click where nothing can be read, \u0002 one where
        // the last 24 characters can, \n Enter, and § a key that X-Typing does not know, which types a dot.
        const char Swap = '\t', Blindly = '\u0001', Clicked = '\u0002', Unknown = '§';
        static Edit AnyKey(Session s, char c, Alphabet code, string screen)
        {
            Edit nothing = new Edit { Insert = "" };
            switch (c)
            {
                case Swap: return s.Toggle() ?? nothing;
                case Blindly: s.Reset(); s.Join(null); return nothing;
                case Clicked: s.Reset(); s.Join(screen.Length > 24 ? "\uFFFF" + screen.Substring(screen.Length - 24) : screen, code); return nothing;
                case Unknown: Edit e = s.Settle('\0', true) ?? nothing; e.Insert += "."; return e;
                default: return PressOn(s, c, code);
            }
        }
        static string Onto(string screen, Edit e) => e.Remove > screen.Length ? e.Insert : screen.Substring(0, screen.Length - e.Remove) + e.Insert;
        static string Readable(string keys) => keys.Replace("\b", "<").Replace(Swap.ToString(), "<F9>").Replace(Blindly.ToString(), "<click?>").Replace(Clicked.ToString(), "<click>").Replace("\n", "<Enter>");

        // Random keys. Whatever is hidden when the whole screen is masked must also be hidden in what the
        // session hands out, and must not be written down.
        static int LeakFuzz(int rounds, int seed)
        {
            var random = new Random(seed);
            string[] pool = Bilingual.Known.ToArray(), foreign = Bilingual.Foreign.Concat(Bilingual.Shared).ToArray();
            var codes = new[] { Alphabet.Unicode, Alphabet.Unicode, Alphabet.Unicode, Alphabet.Vni, Alphabet.Tcvn };
            var samples = new Dictionary<string, string>();
            string nowhere = Path.Combine(Path.GetTempPath(), "XTypingTest-" + Guid.NewGuid().ToString("N"));
            int looked = 0, noted = 0, broken = 0;
            for (int round = 0; round < rounds; round++)
            {
                Alphabet code = codes[random.Next(codes.Length)];
                var engine = new Bilingual { Modern = random.Next(2) == 0 };
                if (random.Next(3) == 0) engine.SetRules("ko=không\ndc=được\nvn=Việt");
                using (var journal = engine.Journal = new Journal(nowhere, false))
                {
                    journal.Use(true, false, "", "");
                    var s = new Session(engine);
                    s.Join("");
                    string screen = "", keys = "";
                    bool bad = false;
                    void Must(bool fine, string what, string detail)
                    {
                        if (fine) return;
                        bad = true;
                        string text = Readable(keys) + "  =>  " + detail;
                        if (!samples.TryGetValue(what, out string old) || text.Length < old.Length) samples[what] = text;
                    }
                    for (int step = 0; step < 14 && !bad; step++)
                    {
                        int kind = random.Next(14);
                        string word = kind == 2 ? foreign[random.Next(foreign.Length)] : kind == 5 ? "nghanhf" : KeysFor(pool[random.Next(pool.Length)]);
                        string next = kind < 2 ? new string('\b', random.Next(1, 5)) : kind == 3 ? word + Swap : kind == 4 ? (random.Next(2) == 0 ? Blindly : Clicked).ToString() : word;
                        if (kind > 1 && kind != 4) next += "       ...,,:;!?/\\@_-('1§\n"[random.Next(26)];
                        foreach (char c in next)
                        {
                            keys += c;
                            int had = journal.Waiting.Length;
                            screen = Onto(screen, AnyKey(s, c, code, screen));
                            Must(screen.EndsWith(s.Trail, StringComparison.Ordinal), "not on screen", s.Trail);
                            string all = code == Alphabet.Unicode ? screen : Legacy.Decode(screen, code), ideal = Bilingual.Mask(all);
                            string[] runs = Regex.Split(all.TrimEnd(), @"\s+");
                            foreach (string note in journal.Waiting.Skip(had))
                            {
                                noted++;
                                Must(Bilingual.Mask(runs.Last()) == runs.Last(), "written down", note);
                                Must(!note.Contains(" ") || note.EndsWith(" undone") || runs.Length > 1 && runs[runs.Length - 2] == note.Split(' ')[0], "written down as the word before", note);
                            }
                            if (" ,.;:!?".IndexOf(c) >= 0)
                            {
                                looked++;
                                Passage p = s.Review();
                                string seen = p.Veil(Bilingual.Mask(p.Text));
                                Must(seen.Length <= all.Length, "longer than the screen", seen);
                                int from = all.Length - seen.Length;
                                for (int i = 0; i < seen.Length && !bad; i++)
                                    Must(!char.IsLetter(seen[i]) || ideal[from + i] != '#' && from + i <= all.LastIndexOf(' '), "handed out", seen);
                                // Nor is anything hidden without a reason.
                                if (keys.IndexOfAny(new[] { '\b', Swap, Blindly, Clicked, Unknown }) < 0)
                                    for (int i = 0; i < seen.Length && !bad; i++)
                                        Must(seen[i] != '#' || ideal[from + i] == '#' || from + i > all.LastIndexOf(' '), "hidden for nothing", seen);
                            }
                            if (bad) break;
                        }
                    }
                    if (bad) broken++;
                    journal.Use(false, false, "", "");
                }
            }
            foreach (var sample in samples) Console.WriteLine($"  {sample.Key}: {sample.Value}");
            Console.WriteLine($"{looked} passages and {noted} notes in {rounds} random sessions with seed {seed}, {broken} leaked");
            return broken;
        }

        static void Privacy()
        {
            Eq(LeakFuzz(1000, 1), 0, "nothing of an address in random sessions");
            string folder = Path.Combine(Path.GetTempPath(), "XTypingTest-" + Guid.NewGuid().ToString("N"));
            string log = Path.Combine(folder, "corrections.jsonl"), unsent = Path.Combine(folder, "unsent.jsonl");
            Directory.CreateDirectory(folder);

            // Whole ways to an address, with a judge that would change anything it is asked about.
            foreach (string way in new[] {
                "tooi ddax guwri cho hue.tran@gmail.com |hu|tr", "tooi ddax guwri cho hue!tran@gmail.com |hu|tr", "tooi ddax guwri cho hue,tran@gmail.com |hu|tr",
                "ddaya laf nguyeenx.hungf@gmail.com |nguy|h", "xem congty/nghanhf \b ddang suwax nhaf |ngh", "xem https://congty.vn/nghanhf \b ddang suwax nhaf |ngh",
                "ddaya: congty/nghanhf \bs ddang suwax nhaf |ngh", "xem congty.vn:matkhau ddang suwax nhaf |kh", "xem tranvan.hung:tuyeets ddang suwax nhaf |tuy",
                "xem congty.vn-nguyenhung ddang suwax nhaf |hung", "xem hopdong.anh-tuyeets ddang suwax nhaf |tuy", "xem congty.vn§nguyenhung ddang suwax nhaf |hung",
                "xem this\t.nguyenhung ddang suwax nhaf |hung", "xem a_b(tuyeets) ddang suwax nhaf |tuy", "xem \"C:\\Users\\tuyeets\" ddang suwax nhaf |tuy",
                "xem \u0001nguyeenx.hungf ddang suwax nhaf |hung|hùng", "xem hopdong.nguyenhung vaf cho tooi bieets ngay khi anh veef ddeens nhaf cuar tooi ddeer suwax xe |hung",
                "https://congty.vn/bao-cao-tai-chinh-quy-ba-nam-nay\u0002nguyenhung ddang suwax nhaf |hung", "xem abc.deef.nguyeenx.hungf\b\b\b\bhung ddang suwax nhaf |hung|nguy" })
                foreach (Alphabet code in new[] { Alphabet.Unicode, Alphabet.Vni, Alphabet.Tcvn })
                {
                    var b = new Bilingual();
                    var judge = new Oracle { Answer = (t, q) => q.Select((x, i) => i).ToDictionary(i => i, i => q[i].Options[1]) };
                    using (var reader = new Proofreader(b))
                    using (b.Journal = new Journal(folder, false))
                    {
                        b.Journal.Use(true, false, "", "");
                        reader.Use(Proofing.Model, judge, true, "m");
                        var paper = new Paper(b);
                        paper.Session.Join("");
                        foreach (char c in way.Substring(0, way.IndexOf('|')))
                        {
                            paper.Text = Onto(paper.Text, AnyKey(paper.Session, c, code, paper.Text));
                            if (" ,.;:!?".IndexOf(c) >= 0) reader.Consider(paper.Session.Review(), paper, 0, true);
                        }
                        string told = string.Join("|", judge.Texts), noted = string.Join("|", b.Journal.Waiting);
                        foreach (string part in way.Split('|').Skip(1))
                            Eq(Regex.IsMatch(told + "|" + noted, @"(?<!\p{L})" + part), false, Readable(way) + " in " + code + ": " + told + " / " + noted);
                        if (way.Contains("suwax nhaf ")) Eq(judge.Texts.Count > 0, true, "the rest is still read: " + Readable(way));
                    }
                }

            // The word right before a full stop waits for the space, the others do not.
            var engine = new Bilingual();
            var asked = new Oracle { Answer = (t, q) => new Dictionary<int, string>() };
            using (var reader = new Proofreader(engine))
            {
                reader.Use(Proofing.Model, asked, false, "m");
                var paper = new Paper(engine);
                paper.Type("tooi ddang suwax nhaf.");
                Eq(reader.Consider(paper.Session.Review(), paper, 0, false), false, "its neighbour is not finished");
                Eq(asked.Texts.Count, 0, "so nobody is asked");
                reader.Consider(paper.Session.Review(), paper, 0, true);
                Eq(string.Join("|", asked.Texts), "tôi đang sữa ####", "after a pause, without the last word");
                paper = new Paper(engine);
                paper.Type("em ddang suwax. ");
                reader.Consider(paper.Session.Review(), paper, 0, false);
                Eq(asked.Texts.Last(), "em đang sữa. ", "a space ends the word");
            }

            // Windows and editors that show only the end of a long address.
            foreach (string pair in "\uFFFFchinh-quy-ba-nam-|########## nhà |True;\uFFFFcông ty |nguyenhung nhà |True;\uFFFF ty (|nguyenhung nhà |False;\uFFFFx.vn/|########## nhà |False".Split(';'))
            {
                var s = new Session(engine);
                s.Join(pair.Split('|')[0]);
                TypeAll(s, "nguyenhung nhaf ");
                Passage p = s.Review();
                Eq(p.Veil(Bilingual.Mask(p.Text)) + "|" + p.Cut, pair.Split('|')[1] + "|" + pair.Split('|')[2], "clicked after " + pair.Substring(1));
            }
            foreach (Alphabet code in new[] { Alphabet.Vni, Alphabet.Tcvn })
                foreach (string pair in "gửi chị huệ.|#### nhà ;chào chị quý|tran nhà ;tệp nhà/|#### nhà ".Split(';'))
                {
                    var s = new Session(engine);
                    s.Join(Legacy.Encode(pair.Split('|')[0], code), code);
                    TypeAll(s, "tran nhaf ");
                    Passage p = s.Review();
                    Eq(p.Veil(Bilingual.Mask(p.Text)), pair.Split('|')[1], "clicked in " + code + " after " + pair);
                }
            foreach (string pair in "6A* 6B+ 6D- 6F/ 6E\0 6C\0".Split(' '))
                Eq(WindowsInput.Typed(Convert.ToInt32(pair.Substring(0, 2), 16), false, c => (short)-1), pair[2], "numeric keypad " + pair.Substring(0, 2));

            // The word before is only written down when it stands by itself.
            foreach (string pair in "cacs nghanhf |các nghành>ngành;cacs, nghanhf |nghành>ngành;hopdong-nguyenhung nghanhf |nghành>ngành;hopdong.nguyenhung nghanhf |nghành>ngành;cacs nghanhf.|;cacs nghanhf. |các nghành>ngành;cacs nghanhf.\b |các nghành>ngành undone;cacs nghanhf.hung |;congty.vn, \bnghanhf |;cacs nghanhf\n|;cacs nghanhf,\n|các nghành>ngành;cacs nghanhf,\u0001|;cacs nghanhf \b |các nghành>ngành undone".Split(';'))
                using (var journal = engine.Journal = new Journal(folder, false))
                {
                    journal.Use(true, false, "", "");
                    var s = new Session(engine);
                    foreach (char c in pair.Split('|')[0]) AnyKey(s, c, Alphabet.Unicode, "");
                    Eq(string.Join("|", journal.Waiting), pair.Split('|')[1], "written down after " + Readable(pair));
                    journal.Use(false, false, "", "");
                }

            // Two corrections taken back one after the other are the right two.
            using (var journal = engine.Journal = new Journal(folder, false))
            using (var reader = new Proofreader(engine))
            {
                journal.Use(true, false, "", "");
                var judge = new Oracle { Answer = (t, q) => q.Select((x, i) => new { x, i }).Where(o => o.x.Options.Contains("sửa")).ToDictionary(o => o.i, o => "sửa") };
                reader.Use(Proofing.Model, judge, true, @"C:\Users\Hung\models\qwen.gguf");
                var paper = new Paper(engine);
                paper.Type("ddang suwax nghanhf ");
                reader.Consider(paper.Session.Review(), paper, 0, true);
                Eq(paper.Text + string.Join("|", journal.Waiting), "đang sửa ngành sữa nghành>ngành|đang sữa>sửa", "two corrections");
                paper.Type("\b");
                Eq(string.Join("|", journal.Waiting), "sữa nghành>ngành|đang sữa>sửa undone", "one taken back");
                paper.Type("\b");
                Eq(paper.Text + string.Join("|", journal.Waiting), "đang sữa nghànhsữa nghành>ngành undone|đang sữa>sửa undone", "and the other");
                // Taken back before it was written down.
                journal.Undone(-7, false);
                journal.Fixed(new[] { new Slip { Word = -7, By = "m", From = "trã", To = "trả", Before = "" } });
                Eq(journal.Waiting.Last(), "trã>trả undone", "in the wrong order");
                // The refused pair is neither applied to a pasted text nor written down.
                int had = journal.Waiting.Length;
                Eq(reader.Improve("Tôi đang sữa nhà."), "Tôi đang sữa nhà.", "refused before");
                Eq(journal.Waiting.Length, had, "so it is not written down");
                journal.Flush(true);
                Eq(File.ReadAllText(log).Contains("Hung") || !File.ReadAllText(log).Contains("\"By\":\"qwen.gguf\""), false, "no folder in the log: " + File.ReadAllText(log));
                foreach (string pair in "/home/hung/m.gguf>m.gguf openai/gpt-oss-20b>gpt-oss-20b qwen3:8b>qwen3:8b C:\\>ai >ai".Split(' '))
                    Eq(Proofreader.Tag(pair.Split('>')[0]), pair.Split('>')[1], "name of a model " + pair);
            }

            // Only what was changed counts.
            var some = new Paper(engine);
            some.Type("tooi ddang suwax nhaf ");
            long[] ids = some.Session.Review().Ids;
            var fixes = new Dictionary<long, string> { [ids[2]] = "sửa", [ids[1]] = "đang", [-9] = "x" };
            some.Amend(fixes, 0);
            Eq(string.Join(" ", fixes.Values), "sửa", "what could not be changed is taken out");

            // Another word than the corrected one, typed the way that one was.
            foreach (string keys in new[] { "x\b\b\b\b\b\b ", "x\b\b\b\b\b, suwax " })
            {
                var e = new Bilingual();
                string refused = "";
                e.Declined = (from, to) => refused += from + ">" + to;
                var paper = new Paper(e);
                paper.Type("suwax suwax ");
                paper.Amend(new Dictionary<long, string> { [paper.Session.Review().Ids[1]] = "sửa" }, 0);
                paper.Type(keys);
                Eq(refused, "", "no refusal: " + Readable(keys) + " " + paper.Text);
            }

            // Switched off while an answer waits for a quiet moment.
            using (var reader = new Proofreader(engine))
            {
                var paper = new Paper(engine);
                paper.Type("bacs ddang suwax xe ");
                var judge = new Oracle { Answer = (t, q) => new Dictionary<int, string> { [0] = "sửa" } };
                reader.Use(Proofing.Model, judge, false, "m");
                var busy = new Hasty { Seen = () => reader.Use(Proofing.Off, null, false, "") };
                reader.Consider(paper.Session.Review(), busy, 0, true);
                Eq(busy.Tries, 1, "nothing is changed after that");
            }
            engine.Journal = null;

            // The files, when the server changes, the switch is turned or another program holds them.
            File.Delete(log);
            using (var old = new Server("200 OK\n{}"))
            using (var fresh = new Server("200 OK\n{}", "200 OK\n{}", "200 OK\n{}", "200 OK\n{}"))
            using (var journal = new Journal(folder, false))
            {
                journal.Use(false, true, old.Url, "");
                Put(journal, "nghành", "ngành");
                journal.Use(false, true, fresh.Url, "");
                journal.Flush(true);
                Eq(journal.Send() + " " + fresh.Bodies[0].Contains("ngh"), "0 False", "words for another server");
                journal.Use(true, false, "", "");
                Put(journal, "trướckhi", "trước");
                journal.Use(false, false, "", "");
                journal.Use(true, true, fresh.Url, "");
                journal.Flush(true);
                Eq(File.Exists(log) || File.Exists(unsent), false, "words from before it was switched off");
                journal.Use(true, false, fresh.Url, "");
                Put(journal, "đườg", "đường");
                journal.Use(true, true, fresh.Url, "");
                journal.Flush(true);
                Eq(journal.Send() + " " + File.ReadAllLines(log).Length, "0 1", "words from before sending was switched on");

                Put(journal, "nghành", "ngành");
                using (new FileStream(log, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    try { journal.Flush(true); Eq("written", "refused", "a log that is held"); } catch (IOException) { }
                Eq(File.ReadAllLines(unsent).Length, 1, "does not stop the report");
                journal.Flush(true);
                Eq(File.ReadAllLines(log).Length + " " + File.ReadAllLines(unsent).Length, "2 1", "and is written later, once");
                journal.Use(true, true, old.Url, "");
                using (new FileStream(unsent, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    string said = Trouble(() => journal.Send());
                    Eq(said.Contains("đang bận") && old.Bodies.Count == 0, true, "words for another server cannot be deleted yet: " + said);
                }
                Eq(journal.Send() + " " + old.Bodies[0].Contains("ngh"), "0 False", "and are deleted before anything is sent");
            }
            // Backspace may still come, so the latest words are not in the file yet.
            using (var journal = new Journal(folder, false))
            {
                File.Delete(log);
                journal.Use(true, false, "", "");
                for (int i = 0; i < 25; i++) Put(journal, "nghành", "ngành", "", i + 1);
                journal.Flush(false);
                Eq(File.ReadAllLines(log).Length, 5, "all but the latest");
                journal.Undone(7, true);
                journal.Undone(2, true);
                journal.Flush(true);
                Eq(File.ReadAllLines(log).Count(l => l.Contains("\"Undone\":true")) + " " + File.ReadAllLines(log).Length, "1 25", "every word once");
            }
            Directory.Delete(folder, true);
        }
        // Is never ready.
        sealed class Hasty : IProofed
        {
            public int Tries;
            public Action Seen;
            public bool? Amend(IDictionary<long, string> words, int stamp)
            {
                Tries++;
                Seen();
                return null;
            }
        }
    }
}
