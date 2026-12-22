using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace XTyping
{
    // Corrections of earlier words, made while the user goes on typing. The words on screen are only
    // touched when it is certain that they are still the ones that were typed here.
    internal sealed partial class WindowsInput : IProofed
    {
        const uint Job = 0x8000;
        // Retyping more than this would be seen. Less when the application does not let its text be read.
        internal const int Reach = 160, BlindReach = 40;
        public Proofreader Proof;

        sealed class Errand
        {
            public Func<bool> Work;
            public bool Done;
            public int Taken; // 1: by the hooks, 2: given up
            public readonly ManualResetEvent Ready = new ManualResetEvent(false);
        }
        readonly Queue<Errand> errands = new Queue<Errand>();
        void RunJobs()
        {
            while (true)
            {
                Errand next;
                lock (errands)
                {
                    if (errands.Count == 0) return;
                    next = errands.Dequeue();
                }
                if (Interlocked.CompareExchange(ref next.Taken, 1, 0) != 0) continue;
                try { next.Done = next.Work(); }
                catch (Exception) { session.Reset(); Reset(); }
                next.Ready.Set();
            }
        }
        // The session belongs to the thread of the hooks, so this is run there, between two keys.
        bool OnHooks(Func<bool> work)
        {
            if (hooks == null) return false;
            var errand = new Errand { Work = work };
            lock (errands)
            {
                while (errands.Count > 0 && Volatile.Read(ref errands.Peek().Taken) == 2) errands.Dequeue();
                errands.Enqueue(errand);
            }
            if (PostThreadMessage(hooksId, Job, IntPtr.Zero, IntPtr.Zero) && errand.Ready.WaitOne(1000)) return errand.Done;
            return Interlocked.CompareExchange(ref errand.Taken, 2, 0) != 0 && errand.Ready.WaitOne(1000) && errand.Done;
        }
        bool Stale(int stamp) => stamp != Volatile.Read(ref epoch) || composingEpoch != stamp || !engine.Vietnamese;
        // Nobody is pressing anything right now.
        bool Calm()
        {
            // Read before the clock: a key in between must not make the difference negative.
            uint last = LastInputTime();
            return !Down(16) && !Down(17) && !Down(18) && !Down(91) && !Down(92) &&
                unchecked((uint)Environment.TickCount - last) >= (session.Active ? 500u : 120u);
        }

        // Called on the thread of the proofreader. Null: not now. False: too late, or not certain enough.
        public bool? Amend(IDictionary<long, string> words, int stamp)
        {
            string trail = null;
            int reach = 0;
            if (!OnHooks(() =>
            {
                if (Stale(stamp)) return true;
                if (!Calm()) return false;
                reach = session.Reach(words);
                trail = session.Trail;
                return true;
            })) return null;
            if (reach == 0 || reach > Reach) return false;
            // Reading the text may take long, so it is not done on the thread of the hooks.
            bool? same = Shows(trail);
            if (same == false || same == null && reach > BlindReach) return false;
            bool changed = false;
            return OnHooks(() =>
            {
                Field c = current;
                if (Stale(stamp) || c == null || c.Epoch != stamp || c.Plain || c.Direct) return true;
                if (!Calm() || session.Trail != trail) return false;
                Edit edit = session.Amend(words);
                if (edit == null) return true;
                changed = Emit(edit, c);
                // What is on screen is no longer known.
                if (!changed) session.Reset();
                return true;
            }) ? changed : (bool?)null;
        }
        // Whether the text before the caret ends with this. Null when the application does not tell.
        static bool? Shows(string trail)
        {
            try
            {
                AutomationElement element = AutomationElement.FocusedElement;
                if (element == null || !element.TryGetCurrentPattern(TextPattern.Pattern, out object pattern)) return null;
                TextPatternRange[] ranges = ((TextPattern)pattern).GetSelection();
                if (ranges.Length != 1) return null;
                TextPatternRange range = ranges[0].Clone();
                if (range.CompareEndpoints(TextPatternRangeEndpoint.Start, range, TextPatternRangeEndpoint.End) != 0) return false;
                int length = Math.Min(trail.Length, Reach);
                range.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, -length);
                return Ends(range.GetText(2 * Reach), trail);
            }
            catch (Exception e) when (e is InvalidOperationException || e is COMException || e is NotSupportedException || e is ArgumentException || e is TimeoutException)
            { return null; }
        }
        // Applications show a space at the end of a line as one that does not break.
        internal static bool? Ends(string text, string trail)
        {
            if (text == null) return null;
            // It lets its text be read and there is none: the application emptied the field.
            if (text.Length == 0) return trail.Length == 0;
            string Even(string s) => s.Replace('\u00A0', ' ').Normalize(NormalizationForm.FormC);
            return Even(text).EndsWith(Even(trail.Length > Reach ? trail.Substring(trail.Length - Reach) : trail), StringComparison.Ordinal);
        }
    }
}
