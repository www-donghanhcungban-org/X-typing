using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace XTyping
{
    // Misspellings that people really made, typed again key by key.
    static partial class Tests
    {
        // Spelling <Viet74K.txt> <pairs.tsv...>: lines of wrong, right, count, word before.
        static void Spelling(string dictionary, IEnumerable<string> files)
        {
            var known = new HashSet<string>(File.ReadLines(dictionary).SelectMany(line =>
                System.Text.RegularExpressions.Regex.Matches(line.Normalize().ToLowerInvariant(), @"\p{L}+")
                    .Cast<System.Text.RegularExpressions.Match>().Select(m => Classic(m.Value))));
            var engine = new Bilingual { Capitals = false };
            foreach (string path in files)
            {
                var totals = new SortedDictionary<string, int>();
                var report = new List<string>();
                foreach (string line in File.ReadLines(path))
                {
                    string[] f = line.Split('\t');
                    string wrong = Classic(f[0]), right = Classic(f[1]), before = Classic(f[3]);
                    int count = int.Parse(f[2]);
                    if (wrong == right || !known.Contains(right)) continue;
                    string keys = KeysFor(wrong), result = Classic(TypedAfter(engine, before, keys));
                    string kind = result == right ? (Telex.Compose(keys) == right ? "0 right while typing" : "1 corrected")
                        : known.Contains(wrong) && result == wrong ? "5 another real word" : result == wrong ? "3 left misspelled"
                        : result == keys ? "2 keys given back" : "4 corrected to something else";
                    totals[kind] = count + (totals.TryGetValue(kind, out int n) ? n : 0);
                    report.Add(kind + "\t" + count + "\t" + before + "\t" + wrong + "\t" + right + "\t" + result);
                }
                string name = Path.GetFileNameWithoutExtension(path);
                File.WriteAllLines("dist/spelling-" + name + ".tsv", report, Encoding.UTF8);
                int misspelled = totals.Where(t => t.Key[0] != '5').Sum(t => t.Value);
                Console.WriteLine($"{name}: {misspelled} misspellings that are not words");
                foreach (var t in totals) Console.WriteLine($"  {t.Value,6} {100.0 * t.Value / misspelled,5:0.0}% {t.Key}");
            }
        }
        // Speed <pairs.tsv>: how long the keyboard hook waits for a correction, and what the lists cost.
        static void Speed(string path)
        {
            long before = GC.GetTotalMemory(true);
            var start = System.Diagnostics.Stopwatch.StartNew();
            var engine = new Bilingual();
            engine.Correct("dduowfg");
            Console.WriteLine($"first correction {start.Elapsed.TotalMilliseconds:0} ms, lists {(GC.GetTotalMemory(true) - before) / 1048576.0:0.0} MB");
            var times = new List<double>();
            foreach (string line in File.ReadLines(path).Take(3000))
            {
                string keys = KeysFor(Classic(line.Split('\t')[0]));
                start.Restart();
                engine.Correct(keys, "của");
                times.Add(start.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            Console.WriteLine($"{times.Count} words: median {times[times.Count / 2]:0.00} ms, 99% {times[times.Count * 99 / 100]:0.00} ms, longest {times[times.Count - 1]:0.0} ms");
        }
        // The word before it is typed too: it helps to choose between corrections.
        static string TypedAfter(Bilingual engine, string before, string keys)
        {
            var session = new Session(engine);
            string text = before.Length == 0 ? "" : Type(session, "", KeysFor(before) + " ");
            string all = Type(session, text, keys + " ");
            return all.Substring(Math.Min(all.Length, text.Length)).Trim();
        }
    }
}
