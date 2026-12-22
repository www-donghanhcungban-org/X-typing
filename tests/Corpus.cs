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

        static void Corpus(string path)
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
        }
    }
}
