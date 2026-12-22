using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace XTyping
{
    internal sealed partial class WindowsInput
    {
        public bool IsForeground(IntPtr hwnd) => hwnd == GetForegroundWindow();
        sealed class TargetWord
        {
            public TextPattern Pattern;
            public TextPatternRange Range;
            public Rectangle Bounds;
            public string Text;
            public int[] Identity;
            public Alphabet Code;
        }
        TargetWord Locate(Field c, Point at)
        {
            var element = AutomationElement.FocusedElement;
            if (element == null || !element.Current.HasKeyboardFocus ||
                !Equals(element.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty,true),false) ||
                !element.TryGetCurrentPattern(TextPattern.Pattern,out object data)) return null;
            var type = element.Current.ControlType;
            if (type != ControlType.Edit && type != ControlType.Document) return null;
            if (element.TryGetCurrentPattern(ValuePattern.Pattern,out object value) &&
                ((ValuePattern)value).Current.IsReadOnly) return null;
            var pattern = (TextPattern)data;
            if (pattern.SupportedTextSelection == SupportedTextSelection.None) return null;
            var selection = pattern.GetSelection();
            if (selection.Length != 1 || selection[0].GetText(1).Length > 0) return null;
            var pointer = new System.Windows.Point(at.X,at.Y);
            if (!element.Current.BoundingRectangle.Contains(pointer)) return null;
            var range = pattern.RangeFromPoint(pointer);
            range.ExpandToEnclosingUnit(TextUnit.Word);
            string sample = range.GetText(36);
            if (sample.Length == 0 || sample.Length >= 36) return null;
            string font = range.GetAttributeValue(TextPattern.FontNameAttribute) as string;
            var code = Target == Alphabet.Auto ? Legacy.FontCode(font ?? c.Font) : Target;
            int end = sample.Length;
            while (end > 0 && !Hit.Part(sample[end-1],code) && !char.IsDigit(sample[end-1]) && sample[end-1] != '_') --end;
            if (end < sample.Length)
                range.MoveEndpointByUnit(TextPatternRangeEndpoint.End,TextUnit.Character,end-sample.Length);
            string raw = range.GetText(36);
            if (raw.Length == 0 || raw.Length > 32 || !raw.All(ch => Hit.Part(ch,code)) ||
                raw != sample.Substring(0,end)) return null;
            var bounds = range.GetBoundingRectangles();
            if (bounds.Length != 1 || !bounds[0].Contains(pointer)) return null;
            var box = bounds[0];
            if (!IsForeground(c.Window) || !element.Current.HasKeyboardFocus) return null;
            return new TargetWord { Pattern = pattern, Range = range, Text = raw, Code = code,
                Identity = element.GetRuntimeId(), Bounds = new Rectangle((int)box.Left,(int)box.Top,
                    (int)Math.Ceiling(box.Width),(int)Math.Ceiling(box.Height)) };
        }

        // External suggestions are separately opt-in. Re-query under the original
        // pointer on click. Require identical field, bounds, spelling and selection.
        public Hit AtPoint(Point pos)
        {
            int id = Volatile.Read(ref generation);
            Field field = Inspect();
            if (field == null) return null;
            TargetWord found = Locate(field,pos);
            if (found == null) return null;
            return new Hit
            {
                External = field.Window, Area = found.Bounds, Code = found.Code,
                Word = Legacy.Decode(found.Text,found.Code),
                Replace = choice =>
                {
                    if (!Enabled || !engine.Vietnamese || id != Volatile.Read(ref generation)) return false;
                    Field now = Inspect();
                    if (now == null || now.Window != field.Window || now.Focus != field.Focus) return false;
                    var fresh = Locate(now,pos);
                    if (fresh == null || fresh.Text != found.Text || fresh.Code != found.Code ||
                        fresh.Bounds != found.Bounds || !fresh.Identity.SequenceEqual(found.Identity)) return false;
                    if (Down(16) || Down(17) || Down(18) || !IsForeground(now.Window)) return false;
                    var caret = fresh.Pattern.GetSelection();
                    fresh.Range.Select();
                    bool replaced = false;
                    try
                    {
                    var selected = fresh.Pattern.GetSelection();
                    if (selected.Length != 1 || !selected[0].Compare(fresh.Range) ||
                        selected[0].GetText(36) != found.Text || !IsForeground(now.Window) ||
                        !Enabled || id != Volatile.Read(ref generation)) return false;
                    return replaced = Emit(new Edit { Insert = Legacy.Encode(choice,found.Code) },now);
                    }
                    finally
                    {
                        if (!replaced && caret.Length == 1 && IsForeground(now.Window)) caret[0].Select();
                    }
                }
            };
        }
    }
}
