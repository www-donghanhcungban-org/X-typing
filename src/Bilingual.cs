using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace XTyping
{
    internal enum Mode { Smart, Vietnamese, Literal }

    internal sealed partial class Bilingual
    {
        // Protect collisions, including short words that look like valid marked syllables.
        // Words with impossible Vietnamese structure already pass through automatically.
        static readonly HashSet<string> English = Telex.Words(@"
            a an the it its is am are was were be been being would should could may might has had have
            do does did done he his she her hers you your yours we us our ours me my mine they their theirs
            this these that those there where here how who whom whose why what when which then than though
            as at by per on in of off or for nor if so too two to now no not yes yet all one only just ok
            and any from up go out down over into are far few more much many some each way own say says now
            new old new news try tries test tests text texts next send sent go goes see sees tree free
            so soon food good school door cool room book books look looks cook took tool tools foot feet
            too zoom pool loop noon moon wood roof green keep need meet meeting street week three between
            ice nice use user users used love like live lives give gives get gets got take time times add
            house mouse home here there buy pay paid pass password mass miss mess loss less boss class glass
            well tell hell hello hey hi bye god dear sir madam day night sorry please thanks thank mail team
            start stop open close save copy paste paste cut undo redo find replace print page size set reset
            sure come call name names car cars bus bar bars bear air gas hat hit map maps law art top big
            best west east last list cost must fast first post host red blue sun sea son run runs run fun
            right line lines left turn show slow low row rows flow now cow bow wow own saw raw draw few
            our hours hour power work works world word words write writing window windows switch download
            two twin town brown quick fox box fix six max tax mix wax ax ex sex ox os ios mac linux office
            excel access teams outlook outlook google facebook web website gmail github code coding program
            input output keyboard key keys typing type font fonts file files data drive name server cloud
            git commit push pull diff branch merge build source app apps dev log debug error debug bug bugs
            sql api css html xml json js jsx ts tsx url http https www ai id pdf zip exe doc docx xls xlsx
            design view draw drawing autocad cad revit block xref layer bim mep hvac duct fan pump pipe
            fire alarm valve shop floor plan sheet model layout dimension dim edit load export import
            order check update online off line wifi mouse desk ok ready else also join major joy enjoy
            days ways always safe sofa coffee tea beer game music play read book message chat phone english
            language change sign signed select point note help real full war far fair core us sir asia
            after sure close rain has hers his gets goes cars seas for buy gas hot five four nine ten
            base session boss toss news nurse us our pass press send project task date due system support
            hi high as or if of we you best now go am say pay fee see eyes bee feed road company easy easy
            star dog cat ice hair heat heart house sir its into it does song rose red fox gold soft hard");
        static readonly HashSet<string> VietContext = Telex.Words(
            "tôi bạn mình chúng em anh ngày tên đây là nó tôi có của và đã sẽ đang rất chào này một xin cho muốn cần người được đâu với ở trong những tiếng việt hôm");
        static readonly HashSet<string> Contextual = Telex.Words("sex its");
        // English look-alikes that become Vietnamese only after a specific Vietnamese word.
        static readonly Dictionary<string, HashSet<string>> Phrases = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase)
        {
            { "car", Telex.Words("tất hết bao") },
            { "as", Telex.Words("ái chào") },
            { "is", Telex.Words("thì") },
            { "us", Telex.Words("cũng") }
        };
        static readonly Regex Tokens = new Regex(
            @"(?:\b(?:https?://|www\.)\S+)|(?:[\w.+%-]+@[\w.-]+)|(?:\b[\w-]+(?:\.[\w-]+)+\b)|(?:\b\w*[\d_]\w*\b)|(?:\p{L}[\p{L}\p{M}]*)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Ascii = new Regex("^[a-zA-Z]+$", RegexOptions.Compiled);
        static readonly Dictionary<string, string> Broken = MakeRepairs();
        readonly Dictionary<string, string> custom = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public Mode Mode { get; set; }
        public bool Modern { get; set; }
        public static bool IsLatin(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

        static Dictionary<string, string> MakeRepairs()
        {
            var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string word in English)
            {
                string composed = Telex.Compose(word);
                if (word == composed || Telex.Valid(composed)) continue;
                string before;
                if (lookup.TryGetValue(composed, out before) && word != before) lookup[composed] = "";
                else lookup[composed] = word;
            }
            return lookup;
        }

        // Each entry is explicit; no keyboard history is written or learned.
        public void SetRules(string rules)
        {
            var pending = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string entry in rules.Split('\n'))
            {
                string line = entry.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] pair = line.Split('=');
                string key = pair[0].Trim();
                string value = pair.Length == 2 ? pair[1].Trim().Normalize() : key;
                if (pair.Length > 2 || !Ascii.IsMatch(key) || key.Length > 24 ||
                    !Regex.IsMatch(value, @"^\p{L}{1,24}$"))
                    throw new FormatException("Kiểm tra dòng “" + line + "”. Nhập một từ hoặc phím=từ.");
                pending[key] = value;
            }
            custom.Clear();
            foreach (var kv in pending) custom[kv.Key] = kv.Value;
        }
        static string MatchCase(string source, string value)
        {
            if (source == source.ToUpperInvariant()) return value.ToUpperInvariant();
            if (char.IsUpper(source[0])) return char.ToUpperInvariant(value[0]) + value.Substring(1);
            return value;
        }
        public string Choose(string raw, bool previousVi = false, string previous = "")
        {
            if (Mode == Mode.Literal || raw.Length == 0 || raw.Length > 24) return raw;
            string value;
            if (custom.TryGetValue(raw, out value))
                return value.Equals(raw, StringComparison.OrdinalIgnoreCase) ? raw : MatchCase(raw, value);
            HashSet<string> after;
            bool phrase = previous.Length > 0 && Phrases.TryGetValue(raw, out after) && after.Contains(previous);
            // After a Vietnamese word, a look-alike that forms a valid syllable is read as Vietnamese.
            if (!phrase && previousVi && Mode == Mode.Smart && English.Contains(raw))
            {
                string guess = Telex.Compose(raw, Modern);
                phrase = guess != raw && Telex.Valid(guess);
            }
            if (Mode == Mode.Smart && English.Contains(raw) && !phrase && !(previousVi && Contextual.Contains(raw))) return raw;
            string vi = Telex.Compose(raw, Modern);
            if (Mode == Mode.Vietnamese || vi == raw) return vi;
            if (raw.Length == 2 && vi.Length == 1 && "đăâêôơư".IndexOf(char.ToLowerInvariant(vi[0])) >= 0) return vi;
            if (!Telex.Valid(vi)) return raw;
            // Leave camelCase identifiers untouched. Capitalizing the first letter
            // or the entire word is normal in Vietnamese.
            for (int i = 1; i < raw.Length; i++)
                if (char.IsUpper(raw[i]) && char.IsLower(raw[i - 1])) return raw;
            return vi;
        }
        public static bool IsVi(string text) => VietContext.Contains(text) || !Ascii.IsMatch(text);
        public string Repair(string input)
        {
            bool vi = false;
            string prev = "";
            int last = 0;
            var nfc = input.Normalize();
            return Tokens.Replace(nfc, m =>
            {
                if (m.Index > last && nfc.Substring(last, m.Index - last).Trim(' ', '\t').Length != 0) { vi = false; prev = ""; }
                last = m.Index + m.Length;
                string result = m.Value, raw;
                if (Ascii.IsMatch(result)) result = Choose(result, vi, prev);
                else if (Mode == Mode.Smart && Broken.TryGetValue(result, out raw) && raw.Length > 0)
                    result = MatchCase(result, raw);
                vi = IsVi(result) && !result.Contains("@") && !result.Contains(".");
                prev = result.ToLowerInvariant();
                return result;
            });
        }
    }

    internal sealed class Edit
    {
        public int Remove;
        public string Insert;
        public static Edit Between(string previous, string next)
        {
            int keep = 0;
            while (keep < previous.Length && keep < next.Length && previous[keep] == next[keep]) keep++;
            return new Edit { Remove = previous.Length - keep, Insert = next.Substring(keep) };
        }
    }

    // Shared by the in-app editor and the Windows input adapter.
    internal sealed class Session
    {
        readonly Bilingual engine;
        string raw = "", shown = "";
        bool previousVi, alternate, passthrough;
        string previous = "";
        Alphabet alphabet;
        public Session(Bilingual engine) { this.engine = engine; }
        public bool Active => raw.Length > 0;
        public void Reset(bool literalUntilSpace = false)
        {
            raw = shown = "";
            previousVi = alternate = false;
            previous = "";
            passthrough = literalUntilSpace;
        }
        string Result()
        {
            string best = engine.Choose(raw, previousVi, previous);
            return !alternate ? best : best == raw ? Telex.Compose(raw, engine.Modern) : raw;
        }
        Edit Update()
        {
            string next = Legacy.Encode(Result(), alphabet);
            Edit changes = Edit.Between(shown, next);
            shown = next;
            return changes;
        }
        public Edit Letter(char c, Alphabet target)
        {
            if (passthrough) return null;
            if (!Active) alphabet = target;
            if (raw.Length >= 24)
            {
                Edit undo = Literal();
                undo.Insert += c;
                return undo;
            }
            raw += c;
            alternate = false;
            return Update();
        }
        public Edit Backspace()
        {
            if (!Active) { Reset(); return null; }
            raw = raw.Substring(0, raw.Length - 1);
            alternate = false;
            return Update();
        }
        public Edit Toggle()
        {
            if (!Active) return null;
            alternate = !alternate;
            return Update();
        }
        public Edit Literal()
        {
            Edit delta = Edit.Between(shown, raw);
            Reset(true);
            return delta;
        }
        public void End(bool space)
        {
            string word = space && Active ? Result() : "";
            bool vi = word.Length > 0 && Bilingual.IsVi(word);
            Reset();
            previousVi = vi;
            previous = word.ToLowerInvariant();
        }
    }
}
