using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace XTyping
{
    internal sealed partial class Bilingual
    {
        static readonly Regex Tokens = new Regex(
            @"(?:\b(?:https?://|www\.)\S+)|(?:[\w.+%-]+@[\w.-]+)|(?:\b[\w-]+(?:\.[\w-]+)+\b)|(?:\b\w*[\d_]\w*\b)|(?:\p{L}[\p{L}\p{M}]*)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Ascii = new Regex("^[a-zA-Z]+$", RegexOptions.Compiled);
        readonly Dictionary<string, string> custom = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Off means every key passes through untouched.
        public bool Vietnamese { get; set; } = true;
        public bool AutoCorrect { get; set; } = true;
        public bool Modern { get; set; }
        public static bool IsLatin(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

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
        public string Choose(string raw)
        {
            if (raw.Length == 0 || raw.Length > 24) return raw;
            string value;
            if (custom.TryGetValue(raw, out value))
                return value.Equals(raw, StringComparison.OrdinalIgnoreCase) ? raw : MatchCase(raw, value);
            return Telex.Compose(raw, Modern);
        }
        // Pasted text is read as Telex, word by word.
        public string Repair(string input) => Tokens.Replace(input.Normalize(), m =>
            Ascii.IsMatch(m.Value) && (custom.ContainsKey(m.Value) || !Telex.Valid(m.Value))
                ? Correct(m.Value) ?? Choose(m.Value) : m.Value);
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
        bool alternate, passthrough;
        // The last automatic correction, so one Backspace can take it back.
        string typed, corrected;
        Alphabet alphabet;
        public Session(Bilingual engine) { this.engine = engine; }
        public bool Active => raw.Length > 0;
        public void Reset(bool literalUntilSpace = false)
        {
            raw = shown = "";
            alternate = false;
            typed = corrected = null;
            passthrough = literalUntilSpace;
        }
        string Result()
        {
            string best = engine.Choose(raw);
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
            typed = corrected = null;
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
            if (!Active)
            {
                Edit undo = corrected == null ? null : Edit.Between(corrected, typed);
                Reset();
                return undo;
            }
            string tail = raw.Substring(Math.Max(0, raw.Length - 3)).ToLowerInvariant();
            // Only when the doubled key really cancelled: it then shows up as itself.
            if (!alternate && tail.Length > 1 && tail[tail.Length - 1] == tail[tail.Length - 2] &&
                Bilingual.Escaped(tail) && Result().EndsWith(raw.Substring(raw.Length - 1),StringComparison.Ordinal))
                return EraseVisible();
            raw = raw.Substring(0, raw.Length - 1);
            alternate = false;
            return Update();
        }
        // After a doubled mark key, dropping one keystroke would restore the mark.
        // Keep the screen text minus its last letter and find keys that spell it.
        Edit EraseVisible()
        {
            string visible = Result();
            string target = visible.Substring(0, visible.Length - 1);
            for (int drop = 1; drop <= 2 && drop <= raw.Length; drop++)
                for (int i = raw.Length - drop; i >= 0; i--)
                {
                    string keys = raw.Remove(i, drop);
                    if (engine.Choose(keys) != target) continue;
                    raw = keys;
                    return Update();
                }
            Edit erase = Edit.Between(shown, Legacy.Encode(target, alphabet));
            Reset();
            return erase;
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
        // A separator finished the word. A non-null edit already contains the
        // separator, so the caller must not send the original key as well.
        public Edit Commit(char separator)
        {
            string fix = Active && !alternate ? engine.Correct(raw) : null;
            if (fix == null) { Reset(); return null; }
            string before = shown, after = Legacy.Encode(fix, alphabet) + separator;
            Edit changes = Edit.Between(before, after);
            Reset();
            typed = before;
            corrected = after;
            return changes;
        }
        public void End() => Reset();
    }
}
