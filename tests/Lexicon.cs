using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace XTyping
{
    static partial class Tests
    {
        // The syllable with its tone where Telex puts it, or null when it is not one.
        static readonly Dictionary<string, string> usual = new Dictionary<string, string>();
        static string Usual(string word)
        {
            if (usual.TryGetValue(word, out string known)) return known;
            return usual[word] = Telex.Valid(word) ? Telex.Compose(KeysFor(word)) : null;
        }
        // Syllables <prose.txt> <FrequencyWords vi_50k.txt> <Wiktionary titles> <least count of a pair>
        // Writes src/syllables.txt: how often each syllable is used, and after which one.
        // Words that mean something but have no page in Wiktionary.
        const string Unlisted = @"ầy bứa bợp chạt chẹp chệt chĩn chỏn chỗi chộn chưn chựng châng cậm cắng cảy dáo dảnh dẩu dệch dịt diếc dóa dóm dóng dọng dôn dộc
            dợ duộc dùn dủi dừ đoàng đềnh đẹn đía đôm đước gách giạp giắc gìm hập hiếc hỗng hởn lếp loạch lũi lủa lứt náng nậy nẹ ngàu ngẳn nghía nghịu ngỏn ngưa nghệu
            nhính nhoàng nhúi niền nùn òn phảy phụp phừng phực quáu rãy riễu rõi rồn rựng sẹ tặn tớt thẩy thẽ trằm trày trít trụn trụp ùng vấu vẻo vếch vọi vưng xạch
            xàng xáy xệp xọ mòm hẻn soàn trạt gụt phồ mám đỏi vịm
            bặng bứ bừ bậm chảng choẹ chộ cuộng cóm cạu cộn cờn cốn dác dím díp dón dót dún dúng dắm dắng dặng dếch dệ dỏ dồ dồng dớn dờ dức dứng dựt đé đém đọn đóp đún đớ đềnh
            ghình giắm giắn giẳn giàm hánh hỏ húm hẫu hị hoáng hủng hây kếu khàng khành khằng khẻo khiểng khoạng khới khụng khiệng kít kẻm lết liệc loắn mết moọc mự nháu nhảo nhày nhội nhù
            nhấy nhướng nợp nự nuốc nênh ngoéo oăn pháy phạo phọng pít pông péc quéc roòng rệch rồm rột rở séo sể sệp thìu thùn trảnh trất trẳng tớn vòn vóng vũm vạnh vều vền vồi
            xáu xóng xòng xơn xảnh xầu xỏng xố xụng xủng ẩng ậu ặp ệnh ệch ởn ờn nguẩy rợm khè nhởn vống hếch hãnh choạng nhẫy khểnh hỏn nẩy quẩy choẹt xoẹt nhoẻn nhoét chẫu ễnh rứa hỉ";
        static void Syllables(string prose, string subtitles, string titles, int least)
        {
            var dictionary = new HashSet<string>(File.ReadLines(titles).SelectMany(line => Regex.Matches(line.ToLowerInvariant(), @"\p{L}+")
                .Cast<Match>().Select(m => Usual(m.Value))).Where(w => w != null));
            dictionary.UnionWith(Telex.Words(Unlisted).Select(w => Usual(w) ?? throw new Exception(w + " is not a syllable")));
            var count = new Dictionary<string, double>();
            var pairs = new Dictionary<string, Dictionary<string, int>>();
            double total = 0;
            foreach (string line in File.ReadLines(prose))
            {
                string previous = null;
                int end = -1;
                foreach (Match m in Regex.Matches(line.ToLowerInvariant(), @"\p{L}+"))
                {
                    string word = Usual(m.Value);
                    if (word == null) { previous = null; continue; }
                    total++;
                    count[word] = 1 + (count.TryGetValue(word, out double n) ? n : 0);
                    // Only words with nothing but a space between them say something about each other.
                    if (previous != null && m.Index == end + 1 && line[end] == ' ')
                    {
                        if (!pairs.TryGetValue(previous, out var next)) pairs[previous] = next = new Dictionary<string, int>();
                        next[word] = 1 + (next.TryGetValue(word, out int k) ? k : 0);
                    }
                    previous = word;
                    end = m.Index + m.Length;
                }
            }
            var spoken = new Dictionary<string, double>();
            foreach (var kv in Frequency(subtitles))
            {
                string word = Usual(kv.Key);
                if (word != null) spoken[word] = kv.Value + (spoken.TryGetValue(word, out double n) ? n : 0);
            }
            double all = spoken.Values.Sum();
            // Half encyclopedia, half film subtitles; parts per million.
            var mixed = count.Keys.Union(spoken.Keys).Union(dictionary).ToDictionary(w => w, w =>
                500000 * ((count.TryGetValue(w, out double a) ? a : 0) / total + (spoken.TryGetValue(w, out double b) ? b : 0) / all));
            int Score(double probability) => (int)Math.Round(-4 * Math.Log(probability));
            var lines = new List<string>();
            int kept = 0;
            foreach (var kv in mixed.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal))
            {
                if (kv.Value < 0.12 && !dictionary.Contains(kv.Key)) continue;
                string text = kv.Key + (dictionary.Contains(kv.Key) ? " " : "? ") + Score(Math.Max(0.05, kv.Value) / 1e6);
                if (pairs.TryGetValue(kv.Key, out var next))
                    foreach (var pair in next.Where(p => p.Value >= least && mixed[p.Key] >= 1 && p.Value / count[kv.Key] > 3 * mixed[p.Key] / 1e6)
                        .OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal))
                    {
                        text += " " + pair.Key + Score(pair.Value / count[kv.Key]);
                        kept++;
                    }
                lines.Add(text);
            }
            string notice = "# How often Vietnamese syllables are used, and which ones follow them. Written by: Tests.exe Syllables\n" +
                "# syllable score [next syllable + score]...   score = -4 ln(probability)   ? = not in the dictionary\n" +
                "# Counted from the Vietnamese Wikipedia (https://vi.wikipedia.org, its contributors) and from FrequencyWords 2018\n" +
                "# (https://github.com/hermitdave/FrequencyWords, made from OpenSubtitles.org); the dictionary is the Vietnamese\n" +
                "# Wiktionary (https://vi.wiktionary.org, its contributors). All are CC BY-SA 4.0, and so is this file:\n" +
                "# https://creativecommons.org/licenses/by-sa/4.0/. Changes: only counts are kept, not the texts.\n";
            File.WriteAllText("src/syllables.txt", notice + string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            Console.WriteLine($"{total} syllables read, {lines.Count} kept, {kept} pairs, {new FileInfo("src/syllables.txt").Length} bytes");
        }
    }
}
