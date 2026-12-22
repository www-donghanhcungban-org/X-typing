using System;
using System.Linq;
using System.Text;
using System.IO;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace XTyping
{
    static partial class Tests
    {
        static string KeysFor(string word)
        {
            string low = word.ToLowerInvariant();
            if (low != word)
            {
                string keys = KeysFor(low);
                return word.Length > 1 && word == word.ToUpperInvariant() ? keys.ToUpperInvariant() : char.ToUpperInvariant(keys[0]) + keys.Substring(1);
            }
            string tone = "";
            string plain = Regex.Replace(word.Normalize(NormalizationForm.FormD), "[\u0301\u0300\u0309\u0303\u0323]", match =>
            {
                tone = "sfrxj"["\u0301\u0300\u0309\u0303\u0323".IndexOf(match.Value[0])].ToString();
                return "";
            }).Normalize();
            return plain.Replace("oo","ooo").Replace("ô","oo").Replace("đ","dd")
                .Replace("ă","aw").Replace("â","aa").Replace("ê","ee")
                .Replace("ư","uw").Replace("ơ","ow") + tone;
        }

        // What is on screen once the word and a space have been typed.
        static string Typed(Bilingual engine, string raw) => Type(new Session(engine), "", raw + " ").TrimEnd();

        // English words that do not survive typing. A result that Vietnamese also
        // uses (been = bên) is a real ambiguity; anything else is a defect.
        static void English(string path, HashSet<string> vietnamese)
        {
            var engine = new Bilingual();
            var lost = new List<string>();
            int total = 0, shared = 0;
            foreach (string line in File.ReadLines(path))
            {
                string word = line.Split(' ', '\t')[0].ToLowerInvariant();
                if (word.Length < 2 || word.Length > 24 || !Regex.IsMatch(word, "^[a-z]+$")) continue;
                total++;
                string result = Typed(engine, word);
                if (result == word) continue;
                bool known = vietnamese.Contains(result);
                if (known) shared++;
                lost.Add(word + "\t" + result + "\t" + Telex.Compose(word) + (known ? "\tshared" : ""));
            }
            File.WriteAllLines("dist/english.tsv", lost, Encoding.UTF8);
            Console.WriteLine($"{total} English words: {lost.Count - shared} damaged, {shared} read as real Vietnamese words");
        }

        // Four slips per word, the same ones every run, in words Vietnamese uses.
        static void Typos(IEnumerable<string> words)
        {
            var engine = new Bilingual();
            var random = new Random(1);
            const string letters = "qwertyuiopasdfghjklzxcvbnm";
            int total = 0, repaired = 0, kept = 0, wrong = 0;
            var misses = new List<string>();
            foreach (string word in words)
            {
                string raw = KeysFor(word);
                if (raw.Length < 4 || raw == word) continue;
                for (int kind = 0; kind < 4; kind++)
                {
                    int i = random.Next(1, raw.Length - 1);
                    string slip = kind == 0 ? raw.Insert(i, raw[i].ToString())
                        : kind == 1 ? raw.Remove(i, 2).Insert(i, raw[i + 1].ToString() + raw[i])
                        : kind == 2 ? raw.Insert(i, letters[random.Next(26)].ToString())
                        : raw.Remove(i, 1);
                    if (slip == raw || Telex.Valid(Telex.Compose(slip))) continue;
                    total++;
                    string result = Typed(engine, slip);
                    if (result == word) repaired++;
                    else if (result == slip) kept++;
                    else { wrong++; misses.Add(word + "\t" + slip + "\t" + result); }
                }
            }
            File.WriteAllLines("dist/typos.tsv", misses, Encoding.UTF8);
            Console.WriteLine($"{total} slips that are not syllables: {repaired} repaired, {kept} given back as typed, {wrong} other");
        }

        // Writes src/english.txt from the SCOWL "final" folder. Words that Telex leaves
        // alone are dropped; words that become a word of src/syllables.txt get "=".
        // Rare English words that would hide a very common Vietnamese one typed without its tone
        // (một, về, tốt, hộp), and "as" typed on purpose.
        static readonly HashSet<string> Hidden = Telex.Words("moot veer toot lees seep hoop hoops coot leech soot lawns ass");
        static void EnglishList(string scowl)
        {
            var vietnamese = new HashSet<string>(Bilingual.Known);
            // Real words the list lacks: đảo Síp, a pin, đi zô, bánh crêp, and loanwords (brôm).
            vietnamese.UnionWith(Bilingual.Loans);
            vietnamese.UnionWith(new[] { "síp", "pín", "hím", "zô", "crêp", "bín" });
            var words = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string file in Directory.GetFiles(scowl))
            {
                // Names (upper, proper-names) and words, up to size 50.
                Match name = Regex.Match(Path.GetFileName(file), @"^(english|american|british)-(words|upper|proper-names)\.(\d+)$");
                if (!name.Success || int.Parse(name.Groups[3].Value) > 50) continue;
                foreach (string line in File.ReadLines(file, Encoding.GetEncoding(28591)))
                {
                    string word = line.ToLowerInvariant();
                    if (!Regex.IsMatch(word, "^[a-z]{2,24}$") || Hidden.Contains(word) || line.Skip(1).Any(char.IsUpper) || Telex.Compose(word) == word) continue;
                    // Two different tones with letters between them (charts, meters): never one syllable.
                    words.Add((!Regex.IsMatch(word, "[aeiouy][a-z]*([sfrxj])[^sfrxj]+(?!\\1)[sfrxj]$") && vietnamese.Contains(Telex.Compose(word)) ? "=" : "") + word);
                }
            }
            string notice = "# English words and names that Telex changes. Written by: Tests.exe Lexicon <scowl/final>\n" +
                "# \"=\" marks a word whose Telex reading is also a real Vietnamese word.\n" +
                "# From SCOWL 2020.12.07, sizes 10 to 50, http://wordlist.aspell.net. Copyright 2000-2018 by Kevin Atkinson.\n" +
                "# Permission to use, copy, modify, distribute and sell these word lists, the associated scripts, the output\n" +
                "# created from the scripts, and its documentation for any purpose is hereby granted without fee, provided\n" +
                "# that the above copyright notice appears in all copies and that both that copyright notice and this\n" +
                "# permission notice appear in supporting documentation. Kevin Atkinson makes no representations about the\n" +
                "# suitability of this array for any purpose. It is provided \"as is\" without express or implied warranty.\n";
            File.WriteAllText("src/english.txt", notice + string.Join("\n", words) + "\n", new UTF8Encoding(false));
            Console.WriteLine($"{words.Count} words, {words.Count(w => w[0] == '=')} shared, {new FileInfo("src/english.txt").Length} bytes");
        }

        static void Corpus(string path, string english = null)
        {
            var words = new HashSet<string>();
            int entries = 0;
            foreach (string line in File.ReadLines(path))
            {
                entries++;
                foreach (Match m in Regex.Matches(line.Normalize().ToLowerInvariant(), @"\p{L}+"))
                    words.Add(m.Value);
            }
            var errors = new List<string>();
            var changed = new List<string>();
            var engine = new Bilingual();
            int valid = 0, failed = 0;
            foreach (string word in words.OrderBy(w => w, StringComparer.Ordinal))
            {
                string raw = KeysFor(word);
                string result = Telex.Compose(raw);
                bool syllable = Telex.Valid(word);
                if (syllable) valid++;
                string fix = engine.Correct(raw);
                if (fix != null && result == word) changed.Add(word + "\t" + raw + "\t" + fix);
                if (result != word && Telex.Compose(raw,true) != word)
                {
                    if (syllable) failed++;
                    errors.Add(word + "\t" + raw + "\t" + result + (syllable ? "\tvalid" : ""));
                }
            }
            File.WriteAllLines("dist/unmatched.tsv",errors,Encoding.UTF8);
            File.WriteAllLines("dist/corrected.tsv",changed,Encoding.UTF8);
            Console.WriteLine($"{changed.Count} correctly typed tokens would be auto-corrected");
            Console.WriteLine($"{entries} entries, {words.Count} tokens, {errors.Count} unmatched, {failed}/{valid} recognized syllables unmatched");
            Typos(Bilingual.Known);
            if (english != null) English(english, words);
        }
    }
}
