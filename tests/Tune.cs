using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace XTyping
{
    static partial class Tests
    {
        sealed class Item { public string Keys, Shown, Right, Before; public double Weight; public bool Valid, Dev; public int Kind; public double Own, Alone, Odd; public Tuple<string, double, int>[] Options; public string Set; }
        // Tune <vi.txt> <en50k> <wiki> <pairs...>
        static void Tune(string dictionary, string english, string prose, IEnumerable<string> files)
        {
            var known = new HashSet<string>(File.ReadLines(dictionary).SelectMany(l => Regex.Matches(l.Normalize().ToLowerInvariant(), @"\p{L}+").Cast<Match>().Select(m => Classic(m.Value))));
            var items = new List<Item>();
            void Add(string set, string keys, string right, string before, double weight)
            {
                if (keys.Length < 3 || keys.Length > 24 || !Regex.IsMatch(keys, "^[a-z]+$") || Bilingual.IsForeign(keys)) return;
                string shown = Telex.Compose(keys);
                if (shown == keys || shown == right && set != "vi") return;
                items.Add(new Item { Set = set, Keys = keys, Shown = shown, Right = right, Before = before, Weight = weight });
            }
            foreach (string file in files)
                foreach (string line in File.ReadLines(file))
                {
                    string[] f = line.Split('\t');
                    if (known.Contains(Classic(f[1]))) Add(known.Contains(Classic(f[0])) ? "real" : Path.GetFileNameWithoutExtension(file), KeysFor(Classic(f[0])), Classic(f[1]), Classic(f[3]), Math.Min(4, int.Parse(f[2])));
                }
            int at = 0;
            foreach (string line in File.ReadLines(english)) if (at++ < 30000) Add("en", line.Split(' ')[0].ToLowerInvariant(), null, "", at < 10000 ? 3 : 1);
            foreach (string w in known) if (Telex.Compose(KeysFor(w)) == w) Add("vi", KeysFor(w), w, "", 1);
            // Slips of the keys in running text.
            var random = new Random(5);
            const string near = "qwertyuiopasdfghjklzxcvbnm";
            int made = 0, row = 0;
            foreach (string line in File.ReadLines(prose))
            {
                if (row++ % 40 != 0) continue;
                var words = Regex.Matches(line.ToLowerInvariant(), @"\p{L}+").Cast<Match>().Select(m => Classic(m.Value)).ToArray();
                if (words.Length < 6) continue;
                int i = random.Next(1, words.Length);
                if (!known.Contains(words[i]) || !Telex.Valid(words[i])) continue;
                string raw = AnyOrder(words[i], random);
                if (raw.Length < 3) continue;
                int k = random.Next(raw.Length - 1), kind = random.Next(4);
                string slip = kind == 0 ? raw.Insert(k, near[random.Next(26)].ToString()) : kind == 1 ? raw.Remove(k, 2).Insert(k, raw[k + 1].ToString() + raw[k]) :
                    kind == 2 ? raw.Remove(k + (random.Next(2)), 1) : raw.Remove(k, 1).Insert(k, near[random.Next(26)].ToString());
                Add("slip", slip, words[i], Telex.Valid(words[i - 1]) ? words[i - 1] : "", 1);
                if (++made == 12000) break;
            }
            var probe = new Bilingual();
            Parallel.ForEach(items, item =>
            {
                item.Dev = Math.Abs(item.Keys.Aggregate(17, (h, c) => h * 31 + c)) % 2 == 0;
                item.Valid = Telex.Valid(item.Shown);
                item.Own = Lexicon.Score(item.Shown, item.Before);
                item.Alone = Lexicon.Means(item.Shown) ? 0 : Lexicon.Score(item.Shown);
                item.Odd = Bilingual.Strangeness(item.Keys);
                item.Kind = Bilingual.Evidence(item.Keys, item.Shown);
                item.Options = probe.Open(item.Keys) ? Bilingual.Guesses(item.Keys, item.Shown).GroupBy(g => Tuple.Create(g.Text, (int)g.Kind))
                    .Select(g => Tuple.Create(g.Key.Item1, Lexicon.Score(g.Key.Item1, item.Before), g.Key.Item2)).ToArray() : new Tuple<string, double, int>[0];
            });
            Console.WriteLine(string.Join(", ", items.GroupBy(i => i.Set).Select(g => g.Key + " " + g.Count())));
            string Answer(Item item)
            {
                if (item.Valid && item.Alone < Bilingual.Rare) return null;
                double best = double.MaxValue; string found = null;
                foreach (var o in item.Options) { double t = o.Item2 + Bilingual.Cost[o.Item3]; if (t < best) { best = t; found = o.Item1; } }
                return found != null && (item.Valid ? best + Bilingual.Sure < item.Own : best < Bilingual.Limit[item.Kind] + Bilingual.Strange * item.Odd) ? found : null;
            }
            double Score(bool dev, bool print = false)
            {
                var results = new System.Collections.Concurrent.ConcurrentBag<Tuple<string, double, int>>();
                double sum = items.Where(i => i.Dev == dev).AsParallel().Select(item =>
                {
                    string answer = Answer(item);
                    int r = item.Set == "en" ? answer == null ? 0 : 2 : item.Set == "vi" ? answer == null ? 0 : 2 : answer == null ? 0 : answer == item.Right ? 1 : known.Contains(item.Shown) ? 2 : 3;
                    if (print) results.Add(Tuple.Create(item.Set, item.Weight, r));
                    double price = item.Set == "en" ? 4 : item.Set == "vi" ? 0.4 : 1;
                    double gain = item.Set == "news-pairs" ? 0.3 : 1;
                    return item.Weight * (r == 1 ? gain : r == 2 ? -price : r == 3 ? -0.6 * gain : 0);
                }).Sum();
                if (print)
                    foreach (var g in results.GroupBy(r => r.Item1).OrderBy(g => g.Key))
                        Console.WriteLine($"  {g.Key,-11} {g.Sum(x => x.Item2),7} weight: right {100 * g.Where(x => x.Item3 == 1).Sum(x => x.Item2) / g.Sum(x => x.Item2):0.0}%  damaged {100 * g.Where(x => x.Item3 == 2).Sum(x => x.Item2) / g.Sum(x => x.Item2):0.00}% ({g.Count(x => x.Item3 == 2)})  other word {100 * g.Where(x => x.Item3 == 3).Sum(x => x.Item2) / g.Sum(x => x.Item2):0.0}%");
                return sum;
            }
            Console.WriteLine("start " + Score(true, true).ToString("0"));
            Console.WriteLine("held out before " + Score(false, true).ToString("0"));
            File.WriteAllLines("dist/rare.txt", items.Where(i => i.Set == "vi" && Answer(i) != null).Select(i => i.Right + ">" + Answer(i)));
            if (Environment.GetEnvironmentVariable("XT_FIT") == null) return;
            double top = Score(true);
            foreach (double step in new[] { 6.0, 3, 1.5, 1 })
                for (bool moved = true; moved; )
                {
                    moved = false;
                    void Try(Func<double> get, Action<double> set)
                    {
                        foreach (double d in new[] { step, -step })
                        {
                            double old = get();
                            set(Math.Max(0, old + d));
                            double now = Score(true);
                            if (now > top + 0.5) { top = now; moved = true; } else set(old);
                        }
                    }
                    for (int i = 0; i < Bilingual.Cost.Length; i++) { int j = i; Try(() => Bilingual.Cost[j], v => Bilingual.Cost[j] = v); }
                    for (int i = 0; i < 3; i++) { int j = i; Try(() => Bilingual.Limit[j], v => Bilingual.Limit[j] = v); }
                    Try(() => Bilingual.Strange * 20, v => Bilingual.Strange = v / 20);
                    Try(() => Bilingual.Sure, v => Bilingual.Sure = v);
                    Try(() => Bilingual.Rare, v => Bilingual.Rare = v);
                }
            Console.WriteLine("Cost { " + string.Join(", ", Bilingual.Cost) + " } Limit { " + string.Join(", ", Bilingual.Limit) + " } Strange " + Bilingual.Strange + " Sure " + Bilingual.Sure + " Rare " + Bilingual.Rare);
            Console.WriteLine("dev " + top.ToString("0")); Score(true, true);
            Console.WriteLine("held out " + Score(false, true).ToString("0"));
            File.WriteAllLines("dist/tune.tsv", items.Where(i => !i.Dev).Select(i => { string a = Answer(i); return i.Set + "\t" + i.Before + "\t" + i.Keys + "\t" + i.Shown + "\t" + i.Right + "\t" + a + "\t" + (i.Valid ? "valid" : "k" + i.Kind); }));
        }
    }
}
