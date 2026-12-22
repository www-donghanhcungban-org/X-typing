using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace XTyping
{
    // Every syllable Vietnamese spelling allows, in every order people type marks.
    // The rules are written here a second time, on purpose: the engine is not its own judge.
    static partial class Tests
    {
        const string Tones = "sfrxj";
        static readonly string[] Combining = { "\u0301", "\u0300", "\u0309", "\u0303", "\u0323" };

        static IEnumerable<string> Syllables()
        {
            string[] heads = " b c ch d đ g gh gi h k kh l m n ng ngh nh p ph qu r s t th tr v x".Split(' ');
            string[] rhymes = ("a ac ach ai am an ang anh ao ap at au ay ăc ăm ăn ăng ăp ăt âc âm ân âng âp ât âu ây e ec em en eng eo ep et " +
                "ê êch êm ên ênh êp êt êu i ich im in inh ip it iu ia iêc iêm iên iêng iêp iêt iêu o oc oi om on ong op ot ô ôc ôi ôm ôn ông ôp ôt " +
                "ơ ơi ơm ơn ơp ơt oa oac oach oai oam oan oang oanh oap oat oay oao oăc oăm oăn oăng oăt oe oen oeo oet oong ooc u uc ui um un ung up ut " +
                "ua uôc uôi uôm uôn uông uôt uân uâng uât uây uê uêch uênh uêu uơ uy uych uynh uyt uyp uya uyên uyêt uyu ư ưc ưi ưng ưt ưu ưa " +
                "ươc ươi ươm ươn ương ươp ươt ươu y yêm yên yêng yêt yêu").Normalize().Split(' ');
            foreach (string head in heads)
                foreach (string rhyme in rhymes)
                {
                    char v = rhyme[0];
                    bool front = "eêiy".IndexOf(v) >= 0;
                    if ((head == "c" || head == "g" || head == "ng") && front && !(head == "g" && v == 'i' && !rhyme.StartsWith("iê"))) continue;
                    if ((head == "k" || head == "gh" || head == "ngh") && !front) continue;
                    if (rhyme.StartsWith("yê") && head != "") continue;
                    if (head == "" && rhyme.StartsWith("iê")) continue;
                    if (head == "g" && (rhyme == "ia" || rhyme == "iu")) continue; // the same as gi with a and u
                    if (head == "gi" && (rhyme == "êch" || rhyme == "ênh")) continue;
                    if (rhyme == "y" && !new[] { "", "h", "k", "l", "m", "qu", "s", "t", "v" }.Contains(head)) continue;
                    if (head == "qu" && ("uưo".IndexOf(v) >= 0 || rhyme.StartsWith("i") && rhyme.Length > 1 && rhyme != "it")) continue;
                    if (head == "gi" && (v == 'i' || v == 'y' || rhyme.StartsWith("oa") || rhyme.StartsWith("oe") || rhyme.StartsWith("oă") ||
                        rhyme.StartsWith("uy") || rhyme.StartsWith("uê") || rhyme.StartsWith("uâ"))) continue;
                    // g + iêng is written giêng; the plain gi is its own word.
                    string word = head + rhyme;
                    bool stop = Regex.IsMatch(rhyme, "(c|ch|p|t)$");
                    if (!stop) yield return word;
                    for (int tone = 0; tone < 5; tone++)
                        if (!stop || tone == 0 || tone == 4) yield return Mark(head, rhyme, tone, false);
                }
            foreach (string word in "gì gìn giếng giêng quốc quý quỳnh quýt quỵt quỷ quỹ quỳ gịt".Split(' ')) yield return word;
        }
        // Where the tone goes: on the marked vowel, else before a final consonant, else by the open pairs.
        static string Mark(string head, string rhyme, int tone, bool modern)
        {
            int length = 0;
            while (length < rhyme.Length && "aăâeêioôơuưy".IndexOf(rhyme[length]) >= 0) length++;
            string core = rhyme.Substring(0, length);
            int at = core.LastIndexOfAny("ăâêôơ".ToCharArray());
            if (at < 0) at = core.IndexOf('ư');
            if (at < 0)
                at = length < rhyme.Length ? length - 1 : length == 3 ? 1 : length < 2 ? 0 :
                    modern && (core == "oa" || core == "oe" || core == "uy") ? 1 : 0;
            return (head + rhyme.Insert(at + 1, Combining[tone])).Normalize();
        }

        // The ways a word is typed: marks in place or late, the tone at the end or early.
        static Dictionary<string, string> Orders(string word)
        {
            var letters = new List<string>();
            var marks = new List<string>();
            string tone = "";
            int toned = -1;
            foreach (char c in word)
            {
                string parts = c.ToString().Normalize(NormalizationForm.FormD);
                foreach (char p in parts)
                    for (int i = 0; i < 5; i++) if (Combining[i][0] == p) { tone = Tones[i].ToString(); toned = letters.Count; }
                string bare = Regex.Replace(parts, "[\u0301\u0300\u0309\u0303\u0323]", "").Normalize();
                int at = "ăâêôơưđ".IndexOf(bare[0]);
                // The second o of oong is typed twice, or it would be ô.
                bool literal = bare == "o" && letters.Count > 0 && letters[letters.Count - 1] == "o" && marks[letters.Count - 1] == "";
                letters.Add(at < 0 ? literal ? "oo" : bare : "aaeooud"[at].ToString());
                marks.Add(at < 0 ? "" : "waeowwd"[at].ToString());
            }
            int n = letters.Count, end = n;
            while (end > 0 && "aeiouy".IndexOf(letters[end - 1][0]) < 0) end--;
            string Join(Func<int, string> after) => string.Concat(Enumerable.Range(0, n).Select(i => letters[i] + after(i)));
            string late = string.Concat(marks.Where(m => m != "").Distinct());
            bool horned = word.Normalize(NormalizationForm.FormD).Contains("u\u031Bo\u031B");
            var result = new Dictionary<string, string>();
            result["tone last"] = Join(i => marks[i]) + tone;
            if (tone != "")
            {
                result["tone after vowels"] = Join(i => marks[i] + (i == end - 1 ? tone : ""));
                result["tone on its vowel"] = Join(i => marks[i] + (i == toned ? tone : ""));
                result["tone before mark"] = Join(i => (i == toned ? tone : "") + marks[i]);
            }
            if (late != "")
            {
                result["marks then tone last"] = Join(i => "") + late + tone;
                result["tone then marks last"] = Join(i => "") + tone + late;
                result["marks after vowels"] = Join(i => (i == end - 1 ? late : "")) + tone;
            }
            if (horned) result["one w"] = Join(i => letters[i] == "u" && marks[i] == "w" ? "" : marks[i]) + tone;
            return result;
        }

        static Dictionary<string, double> Frequency(string path)
        {
            var counts = new Dictionary<string, double>();
            double total = 0;
            foreach (string line in File.ReadLines(path))
            {
                string[] pair = line.Normalize().ToLowerInvariant().Split(' ');
                if (pair.Length != 2 || !double.TryParse(pair[1], out double n)) continue;
                total += n;
                counts[pair[0]] = n + (counts.ContainsKey(pair[0]) ? counts[pair[0]] : 0);
            }
            return counts.ToDictionary(kv => kv.Key, kv => kv.Value * 1e6 / total);
        }
        static string Classic(string word)
        {
            // Subtitles mix both tone placements.
            foreach (string[] p in new[] { new[] { "oá","óa" }, new[] { "oà","òa" }, new[] { "oả","ỏa" }, new[] { "oã","õa" }, new[] { "oạ","ọa" },
                new[] { "oé","óe" }, new[] { "oè","òe" }, new[] { "oẻ","ỏe" }, new[] { "oẽ","õe" }, new[] { "oẹ","ọe" } })
                if (word.EndsWith(p[0], StringComparison.Ordinal)) return word.Substring(0, word.Length - 2) + p[1];
            if (!word.StartsWith("qu", StringComparison.Ordinal))
                foreach (string[] p in new[] { new[] { "uý","úy" }, new[] { "uỳ","ùy" }, new[] { "uỷ","ủy" }, new[] { "uỹ","ũy" }, new[] { "uỵ","ụy" } })
                    if (word.EndsWith(p[0], StringComparison.Ordinal)) return word.Substring(0, word.Length - 2) + p[1];
            return word;
        }

        // Exhaustive <vietnamese frequencies> <english frequencies>
        static void Exhaustive(string vietnamese, string english)
        {
            var vi = new Dictionary<string, double>();
            foreach (var kv in Frequency(vietnamese))
            {
                string word = Classic(kv.Key);
                vi[word] = kv.Value + (vi.ContainsKey(word) ? vi[word] : 0);
            }
            var en = Frequency(english);
            double Of(Dictionary<string, double> table, string word) => table.TryGetValue(word, out double f) ? f : 0;
            var words = Syllables().Distinct().ToList();
            var engine = new Bilingual { Capitals = false };
            var report = new List<string>();
            var totals = new SortedDictionary<string, int[]>();
            int invalid = 0, typed = 0;
            foreach (string word in words)
            {
                if (!Telex.Valid(word)) { invalid++; report.Add("invalid\t" + word + "\t\t\t" + Of(vi, word).ToString("0.0")); }
                foreach (var order in Orders(word))
                {
                    typed++;
                    string result = Typed(engine, order.Value);
                    if (!totals.ContainsKey(order.Key)) totals[order.Key] = new int[3];
                    totals[order.Key][0]++;
                    if (result == word) continue;
                    totals[order.Key][1]++;
                    double f = Of(vi, word);
                    if (f > 0) totals[order.Key][2]++;
                    report.Add(order.Key + "\t" + word + "\t" + order.Value + "\t" + result + "\t" + f.ToString("0.0") + "\t" + Of(en, order.Value).ToString("0.0"));
                }
            }
            // Capitals and the other tone placement follow the same path, so one order is enough.
            int cased = 0;
            var modern = new Bilingual { Capitals = false, Modern = true };
            foreach (string word in words)
            {
                string keys = Orders(word)["tone last"];
                if (Typed(engine, keys) != word) continue;
                string title = char.ToUpperInvariant(word[0]) + word.Substring(1), titleKeys = char.ToUpperInvariant(keys[0]) + keys.Substring(1);
                if (Typed(engine, titleKeys) != title) { cased++; report.Add("title\t" + title + "\t" + titleKeys + "\t" + Typed(engine, titleKeys)); }
                string upper = word.ToUpperInvariant();
                if (Typed(engine, keys.ToUpperInvariant()) != upper) { cased++; report.Add("upper\t" + upper + "\t" + keys + "\t" + Typed(engine, keys.ToUpperInvariant())); }
                if (Classic(Typed(modern, keys)) != word) { cased++; report.Add("modern\t" + word + "\t" + keys + "\t" + Typed(modern, keys)); }
            }
            File.WriteAllLines("dist/exhaustive.tsv", report, Encoding.UTF8);
            Console.WriteLine($"{words.Count} syllables, {invalid} rejected, {typed} key sequences, {cased} wrong capitals or modern placement");
            foreach (var kv in totals) Console.WriteLine($"  {kv.Key,-22} {kv.Value[0],6} typed {kv.Value[1],5} wrong {kv.Value[2],5} of them in the frequency list");
            Real(vi);
            Fuzz(20000);
        }

        // Text <file>: types running text and compares it with the original.
        static void Text(string path)
        {
            foreach (bool capitals in new[] { false, true })
            {
                var engine = new Bilingual { Capitals = capitals };
                int words = 0, wrong = 0, raised = 0;
                var lost = new List<string>();
                foreach (string line in File.ReadLines(path))
                {
                    string text = line.Normalize().Replace('’', '\'').Trim();
                    if (text.Length == 0) continue;
                    var session = new Session(engine);
                    var sentence = new Sentence();
                    sentence.Seed("");
                    string screen = "", want = "";
                    foreach (Match m in Regex.Matches(text, @"\p{L}+|[^\p{L}]"))
                    {
                        string before = screen;
                        bool word = char.IsLetter(m.Value[0]);
                        string keys = word && m.Value.Any(c => c > 127) ? KeysFor(Classic(m.Value)) : m.Value;
                        foreach (char c in keys)
                        {
                            char key = c;
                            bool active = session.Active;
                            Edit edit = null;
                            if (Bilingual.IsLatin(c))
                            {
                                if (sentence.Letter(c, !active) && capitals && !session.Literally) key = char.ToUpperInvariant(c);
                                if (sentence.Raised && session.Camel(c)) session.Lower();
                                edit = session.Letter(key, Alphabet.Unicode);
                            }
                            else if (char.IsLetter(c)) { sentence.Letter(c, !active); session.End(); }
                            else
                            {
                                if (sentence.Raised && (key == '@' || ((key == ':' || key == '.') && session.IsAddress))) session.Lower();
                                sentence.Other(c);
                                if (char.IsDigit(c) || c == '@' || c == '_') { edit = session.Literal(); edit.Insert += c; }
                                else if (" ,.;:!?".IndexOf(c) >= 0) edit = session.Commit(c);
                                else { edit = session.Settle(c); if (edit != null) edit.Insert += c; }
                            }
                            screen = Apply(screen, edit ?? new Edit { Insert = key.ToString() });
                        }
                        want += word ? Classic(m.Value) : m.Value;
                        if (word) { words++; continue; }
                        if (screen == want) continue;
                        // Take the difference over, so that one mistake counts once.
                        int at = 0;
                        while (at < Math.Min(screen.Length, want.Length) && screen[at] == want[at]) at++;
                        int from = want.LastIndexOf(' ', Math.Max(0, Math.Min(at, want.Length) - 1)) + 1;
                        string a = want.Substring(from), b = from < screen.Length ? screen.Substring(from) : "";
                        if (a.ToLowerInvariant() == b.ToLowerInvariant()) { raised++; lost.Add("case\t" + want.Substring(Math.Max(0, from - 25)) + "\t" + b); }
                        else { wrong++; lost.Add("word\t" + want.Substring(Math.Max(0, from - 25)) + "\t" + b); }
                        screen = want;
                    }
                }
                File.WriteAllLines("dist/text-" + (capitals ? "capitals" : "plain") + ".tsv", lost, Encoding.UTF8);
                Console.WriteLine($"{Path.GetFileName(path)}, capitals {(capitals ? "on" : "off")}: {words} words, {wrong} wrong, {raised} differ in case only");
            }
        }

        // Every word with marks that people really write, single syllable or not.
        static void Real(Dictionary<string, double> vi)
        {
            var engine = new Bilingual { Capitals = false };
            var lost = new List<string>();
            int total = 0;
            foreach (var kv in vi.OrderByDescending(kv => kv.Value))
            {
                if (!Regex.IsMatch(kv.Key, @"^\p{L}+$") || kv.Key.All(c => c < 128)) continue;
                total++;
                string result = Typed(engine, KeysFor(kv.Key));
                if (Classic(result) != kv.Key) lost.Add(kv.Value.ToString("0.00") + "\t" + kv.Key + "\t" + KeysFor(kv.Key) + "\t" + result);
            }
            File.WriteAllLines("dist/real.tsv", lost, Encoding.UTF8);
            Console.WriteLine($"{total} written words with marks, {lost.Count} come out differently (dist/real.tsv)");
        }

        // Random typing with going back. The model is simple: what is on screen before the
        // current word never changes, no edit removes more than there is, Backspace shortens.
        static void Fuzz(int rounds)
        {
            var random = new Random(7);
            var pool = Bilingual.Known.Select(KeysFor).Concat(Bilingual.Foreign.Where((w, i) => i % 40 == 0)).ToArray();
            int broken = 0;
            foreach (var code in new[] { Alphabet.Unicode, Alphabet.Vni, Alphabet.Tcvn, Alphabet.Decomposed })
                for (int round = 0; round < rounds / 4; round++)
                {
                    var engine = new Bilingual { Modern = round % 2 == 0 };
                    var session = new Session(engine);
                    string screen = "", log = "";
                    try
                    {
                        for (int step = 0; step < 12; step++)
                        {
                            string keys = random.Next(3) == 0 ? new string('\b', random.Next(1, 7)) :
                                random.Next(8) == 0 ? string.Concat(Enumerable.Range(0, random.Next(1, 9)).Select(_ => (char)('a' + random.Next(26)))) :
                                pool[random.Next(pool.Length)] + " ,.!?:\0"[random.Next(7)].ToString().Trim('\0');
                            foreach (char c in keys)
                            {
                                log += c == '\b' ? '<' : c;
                                string old = screen;
                                Edit edit;
                                if (c == '\b')
                                {
                                    edit = session.Backspace() ?? new Edit { Remove = Math.Min(1, screen.Length), Insert = "" };
                                    if (edit.Remove > screen.Length) throw new Exception("removes too much");
                                    screen = Apply(screen, edit);
                                    if (old.Length > 0 && Legacy.Decode(screen, code).Normalize().Length > Legacy.Decode(old, code).Normalize().Length)
                                        throw new Exception("Backspace made the text longer");
                                    if (old.Length > 0 && screen == old) throw new Exception("Backspace did nothing");
                                    continue;
                                }
                                edit = Bilingual.IsLatin(c) ? session.Letter(c, code) : session.Commit(c) ?? new Edit { Insert = c.ToString() };
                                if (edit == null) edit = new Edit { Insert = c.ToString() };
                                if (edit.Remove > screen.Length) throw new Exception("removes too much");
                                screen = Apply(screen, edit);
                                int kept = old.Length;
                                while (kept > 0 && " ,.!?:".IndexOf(old[kept - 1]) < 0) kept--;
                                if (!screen.StartsWith(old.Substring(0, kept), StringComparison.Ordinal)) throw new Exception("changed an earlier word");
                                if (!Bilingual.IsLatin(c) && !screen.EndsWith(c.ToString(), StringComparison.Ordinal)) throw new Exception("lost the separator");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        if (++broken <= 12) Console.WriteLine($"  fuzz {code} {ex.Message}: {log} -> [{Legacy.Decode(screen, code)}]");
                    }
                }
            Console.WriteLine($"{rounds} random sessions, {broken} broken");
        }
    }
}
