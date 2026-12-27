using System.Linq;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

namespace XTyping
{
    internal sealed partial class WindowsInput
    {
        // Test assembly only. No system hooks: inspect our own disposable form.
        internal WindowsInput() : this(new Bilingual(),true) { }
        // X-Typing leaves its own windows alone, but the live tests type into one of theirs.
        internal WindowsInput(Bilingual engine,bool ownWindows) : this(engine)
        {
            if (ownWindows) ownId = -1;
        }
        internal IntPtr BrowserFixture()
        {
            IntPtr window = GetForegroundWindow();
            var title = new System.Text.StringBuilder(256);
            GetWindowText(window,title,title.Capacity);
            return title.ToString().StartsWith("X-Typing field tests",StringComparison.Ordinal) ? window : IntPtr.Zero;
        }
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int GetWindowText(IntPtr window,System.Text.StringBuilder title,int size);
        internal static bool ExcelTransition(bool sameWindow,bool sameEpoch,bool direct,bool editor)
        {
            var a = new Field { Window = new IntPtr(1), Epoch = 4, ExcelCell = true };
            var b = new Field { Window = new IntPtr(sameWindow ? 1 : 2), Epoch = sameEpoch ? 4 : 5,
                ExcelEditor = editor, Direct = direct };
            return EntersExcelEditor(a,b);
        }
        // One key press as another program would send it. False when the window lost focus.
        internal static bool Tap(IntPtr form,int vk,bool shift)
        {
            if (GetForegroundWindow() != form) return false;
            var keys = new System.Collections.Generic.List<Input>();
            Input Plain(int key,uint flags) => new Input { Type = 1, Data = new Body { Key = new KeyInput { Key = (ushort)key, Flags = flags } } };
            if (shift) keys.Add(Plain(16,0));
            keys.Add(Plain(vk,0));
            keys.Add(Plain(vk,2));
            if (shift) keys.Add(Plain(16,2));
            return SendInput((uint)keys.Count,keys.ToArray(),StructureSize) == keys.Count;
        }
        // Why a live test stopped: the program that took the focus.
        internal static string Intruder()
        {
            IntPtr window = GetForegroundWindow();
            GetWindowThreadProcessId(window,out int pid);
            try { using (var app = System.Diagnostics.Process.GetProcessById(pid)) return app.ProcessName + " / " + ClassOf(window); }
            catch (ArgumentException) { return "none / " + ClassOf(window); }
        }
        internal IntPtr Foreground(int process)
        {
            IntPtr window = GetForegroundWindow();
            GetWindowThreadProcessId(window,out int pid);
            return pid == process ? window : IntPtr.Zero;
        }
        internal static bool CapsLock() => (GetKeyState(20) & 1) != 0;
        internal bool Ready => current != null;
        internal int Inspections => inspections;
        internal bool ProbeBrowser() => Inspect(true) != null;
        internal bool PendingInspection()
        {
            // The UIA worker is still inspecting the previous field when a Tab
            // changes focus. The notification must survive until the next wait.
            RequestInspection();
            RequestInspection();
            return WaitForInspection(0) && !WaitForInspection(0);
        }
        // Follows the focus for so many seconds as the application does, but without any keyboard hook, and
        // counts how often UI Automation was asked. Something pretends to be a click every so many seconds, or never.
        internal static void Observe(int seconds,int click)
        {
            var adapter = new WindowsInput(new Bilingual());
            int events = 0;
            WindowEvent count = (hook,what,window,item,child,thread,time) => { events++; adapter.RequestInspection(); };
            IntPtr focus = SetWinEventHook(0x8005,0x8005,IntPtr.Zero,count,0,0,2);
            int id = Interlocked.Increment(ref adapter.generation);
            var watch = new Thread(() => adapter.Watch(id)) { IsBackground = true };
            watch.SetApartmentState(ApartmentState.MTA);
            watch.Start();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int last = 0, lastGlances = 0;
            for (int part = 1; part <= 6; part++)
            {
                bool clicked = false;
                while (clock.Elapsed.TotalSeconds < seconds * part / 6.0)
                {
                    System.Windows.Forms.Application.DoEvents();
                    if (click == 0 || (int)clock.Elapsed.TotalSeconds % click != 0) clicked = false;
                    else if (!clicked) { clicked = true; adapter.RequestInspection(); }
                    Thread.Sleep(10);
                }
                using (var self = System.Diagnostics.Process.GetCurrentProcess())
                    Console.WriteLine("{0,4:0} s  {1:0.0} inspections and {6:0.0} glances a second  private {2:0.0} MB  focus events {3}  field {4}  idle {5} ms",clock.Elapsed.TotalSeconds,
                        (adapter.inspections - last) * 6.0 / seconds,self.PrivateMemorySize64 / 1048576.0,events,adapter.current != null,(uint)Environment.TickCount - LastInputTime(),
                        (adapter.glances - lastGlances) * 6.0 / seconds);
                last = adapter.inspections;
                lastGlances = adapter.glances;
            }
            Interlocked.Increment(ref adapter.generation);
            if (focus != IntPtr.Zero) UnhookWinEvent(focus);
            GC.KeepAlive(count);
        }
        // Repeats the focus inspection on whatever has the focus. Reads only, sends nothing.
        internal static void Soak(int rounds,int part)
        {
            var thread = new System.Threading.Thread(() =>
            {
                var adapter = new WindowsInput();
                var timer = System.Diagnostics.Stopwatch.StartNew();
                int found = 0;
                for (int i = 0; i <= rounds; i++)
                {
                    try
                    {
                        if (part == 0) { if (adapter.Inspect(true) != null) found++; }
                        else if (part == 1) { if (AutomationElement.FocusedElement != null) found++; }
                        else if (part == 2) { Focus(GetWindowThreadProcessId(GetForegroundWindow(),out _)); found++; }
                        else { var e = AutomationElement.FocusedElement; e.GetRuntimeId(); if (e.Current.IsEnabled && e.Current.HasKeyboardFocus) found++; }
                    }
                    catch (Exception) { /* As in Watch. */ }
                    if (i % (rounds / 6) != 0) continue;
                    using (var self = System.Diagnostics.Process.GetCurrentProcess())
                        Console.WriteLine("{0,6} rounds {1,5} ms  private {2} MB  managed {3} KB  handles {4}  fields {5}",i,
                            timer.ElapsedMilliseconds,self.PrivateMemorySize64 >> 20,GC.GetTotalMemory(false) >> 10,self.HandleCount,found);
                }
            });
            thread.SetApartmentState(System.Threading.ApartmentState.MTA);
            thread.Start();
            thread.Join();
        }
        internal bool Probe(IntPtr form)
        {
            if (GetForegroundWindow() != form) throw new InvalidOperationException("Test form lost focus");
            var field = Inspect(true);
            if (GetForegroundWindow() != form) throw new InvalidOperationException("Focus changed during inspection");
            return field != null && field.Window == form;
        }
        internal async Task<bool> ProbeOutput(IntPtr form,string fixture = null)
        {
            var field = await Task.Run(() => Inspect(true));
            if (field == null || field.Window != form || GetForegroundWindow() != form) return false;
            current = field;
            session.Reset();
            foreach (char key in "tieengs vieetj")
            {
                if (fixture != null && (BrowserFixture() != form || AutomationElement.FocusedElement?.Current.Name != fixture))
                    return false;
                if (GetForegroundWindow() != form) return false;
                IntPtr focus = Focus(GetWindowThreadProcessId(form,out _));
                if (focus != field.Focus)
                {
                    var next = await Task.Run(() => Inspect(true));
                    if (next == null || !EntersExcelEditor(field,next)) return false;
                    current = field = next;
                }
                if (!ProcessKey(char.ToUpperInvariant(key)) && !Emit(new Edit { Insert = key.ToString() },field))
                    return false;
                await Task.Delay(12);
            }
            return true;
        }
    }

    static partial class Tests
    {
        static void FieldRules()
        {
            var range = Tuple.Create(1,1);
            string sample = "a";
            bool Select(int a,int b) { range = Tuple.Create(a,b); return true; }
            Eq(WindowsInput.ReplaceSuffix(1,() => range,Select,() => false),false,"replacement failed");
            Eq(range,Tuple.Create(1,1),"failed replacement restores caret");
            int reads = 0;
            Eq(WindowsInput.ReplaceSuffix(1,() => ++reads == 2 ? null : range,Select,() => true),false,
                "timeout after selecting suffix");
            Eq(range,Tuple.Create(1,1),"restore selection after read timeout");
            Eq(WindowsInput.ReplaceSuffix(1,() => range,(a,b) => { Select(a,b); return false; },() => true),
                false,"timeout after applied select");
            Eq(range,Tuple.Create(1,1),"restore selection after select timeout");
            Eq(WindowsInput.ReplaceSuffix(1,() => range,Select,() => { Select(2,3); return false; }),false,
                "externally changed selection");
            Eq(range,Tuple.Create(2,3),"never change unrelated selection");
            Select(1,1);
            Eq(WindowsInput.ReplaceSuffix(2,() => range,Select,() => true),false,"insufficient text");
            Eq(WindowsInput.ReplaceSuffix(1,() => Tuple.Create(0,1),Select,() => true),false,"existing selection");
            Eq(WindowsInput.ReplaceSuffix(1,() => range,Select,() =>
            {
                sample = sample.Remove(range.Item1,range.Item2-range.Item1).Insert(range.Item1,"á");
                return true;
            }),true,"replace one suffix");
            Eq(sample,"á","complete replacement");
            Eq(WindowsInput.ExcelTransition(true,true,false,true),true,"first key starts Excel editor");
            Eq(WindowsInput.ExcelTransition(false,true,false,true),false,"different workbook");
            Eq(WindowsInput.ExcelTransition(true,false,false,true),false,"cell changed by click");
            Eq(WindowsInput.ExcelTransition(true,true,true,true),false,"manual input mode changed");
            Eq(WindowsInput.ExcelTransition(true,true,false,false),false,"not editing");
            const string mtext = "ACAD.ID_MText_Tab_PanelBarScrollViewer";
            Eq(WindowsInput.MTextTab(mtext,false,1,1),true,"MTEXT panel");
            Eq(WindowsInput.MTextTab(mtext,true,1,1),false,"hidden panel");
            Eq(WindowsInput.MTextTab(mtext,false,1,2),false,"overlapping application");
            Eq(WindowsInput.MTextTab("ACAD.ID_TabHome_PanelBarScrollViewer",false,1,1),false,"CAD drawing");
            Eq(WindowsInput.OrderedNotepad("Notepad","RichEditD2DPT"),true,"Windows 11 Notepad");
            Eq(WindowsInput.OrderedNotepad("Other","RichEditD2DPT"),false,"unrelated rich editor");
            Eq(WindowsInput.OrderedNotepad("Notepad","Edit"),false,"classic Notepad");
            Eq(WindowsInput.SlideText("PPTFrameClass","mdiClass",ControlType.Image,true),true,"slide text caret");
            Eq(WindowsInput.SlideText("PPTFrameClass","mdiClass",ControlType.Image,false),false,"slide picture");
            Eq(WindowsInput.SlideText("Other","mdiClass",ControlType.Image,true),false,"non PowerPoint");
            Eq(WindowsInput.IsExcelEditor("XLMAIN","EXCEL6"),true,"in-cell editing");
            Eq(WindowsInput.IsExcelEditor("XLMAIN","EXCEL7"),false,"grid is not editor");
            Eq(WindowsInput.IsExcelEditor("Other","EXCEL6"),false,"non Excel container");
            foreach (var cls in new[]{"Edit","RichEdit20W","RICHEDIT50W","RichEditD2DPT",
                "WindowsForms10.EDIT.app.0","WindowsForms10.RichEdit50W.app.0"})
            {
                Eq(WindowsInput.BlockedStyle(cls,0),false,cls);
                foreach (int style in new[]{0x20,0x800,0x08000000})
                    Eq(WindowsInput.BlockedStyle(cls,style),true,cls + " blocked");
            }
            Eq(WindowsInput.BlockedStyle("Chrome_WidgetWin_1",0x800),false,"unrelated style");
            foreach (var type in new[]{ControlType.Custom,ControlType.DataItem,ControlType.Pane,
                ControlType.Text})
            {
                Eq(WindowsInput.WritableControl(type,true,false),true,type.ProgrammaticName + " value");
                Eq(WindowsInput.WritableControl(type,false,true),true,type.ProgrammaticName + " text range");
                Eq(WindowsInput.WritableControl(type,false,false),false,type.ProgrammaticName + " no evidence");
            }
            foreach (var type in new[]{ControlType.Button,ControlType.Slider,ControlType.CheckBox,ControlType.MenuItem})
                Eq(WindowsInput.WritableControl(type,true,true),false,type.ProgrammaticName);
            Eq(WindowsInput.WritableControl(ControlType.ComboBox,true,false),false,"HTML select");
            Eq(WindowsInput.WritableControl(ControlType.ComboBox,true,true),true,"editable combo");
            Eq(WindowsInput.WritableControl(ControlType.Group,true,false),false,"group no caret");
            Eq(WindowsInput.WritableControl(ControlType.Group,false,true),true,"editable group");
            Eq(WindowsInput.SameIdentity(new[]{1,2},new[]{1,2}),true,"same logical input");
            Eq(WindowsInput.SameIdentity(new[]{1,2},new[]{1,3}),false,"two inputs sharing HWND");
            Eq(WindowsInput.SameIdentity(null,new[]{1}),false,"provider change");
        }

        // The fixture moves focus and confirms the exact composed text via its accessible label.
        static int BrowserFields()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            var confirmed = new System.Collections.Generic.HashSet<string>();
            using (var adapter = new WindowsInput(new Bilingual()))
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                while (timer.ElapsedMilliseconds < 16000 && seen.Count < 9)
                {
                    System.Threading.Thread.Sleep(65);
                    try
                    {
                        IntPtr form = adapter.BrowserFixture();
                        if (form == IntPtr.Zero) continue;
                        var element = AutomationElement.FocusedElement;
                        string name = element?.Current.Name;
                        if (name == null || name == "XT verified" || !name.StartsWith("XT ",StringComparison.Ordinal) || seen.Contains(name)) continue;
                        bool allowed = new[]{"XT plain","XT search","XT multiline","XT editor","XT rich"}.Contains(name);
                        bool actual = adapter.ProbeBrowser();
                        if (AutomationElement.FocusedElement?.Current.Name != name) continue;
                        Console.WriteLine("{0} {1} recognized={2}",name,element.Current.ControlType.ProgrammaticName,actual);
                        Eq(actual,allowed,name);
                        if (allowed && actual)
                        {
                            bool sent = adapter.ProbeOutput(form,name).GetAwaiter().GetResult();
                            System.Threading.Thread.Sleep(100);
                            bool verified = sent && adapter.BrowserFixture() == form &&
                                AutomationElement.FocusedElement?.Current.Name == "XT verified";
                            Eq(verified,true,name + " Telex output");
                            Console.WriteLine("Telex verified={0}",verified);
                            if (verified) confirmed.Add(name);
                        }
                        seen.Add(name);
                    }
                    catch (ElementNotAvailableException) { }
                }
            }
            Eq(seen.Count,9,"browser fixture coverage");
            Eq(confirmed.Count,5,"five confirmed text outputs");
            return failures == 0 ? 0 : 1;
        }

        // The whole path: key press, hook thread, composition, SendInput, text box. Types
        // only into its own window and stops as soon as that window loses the focus.
        // LiveText <file> <seed>: about a minute of running text and random corrections through
        // the real hook. The box must end up like the simulated keyboard, key for key.
        static int LiveText(string path,int seed)
        {
            var random = new Random(seed);
            const string plain = " ,.()!?:-/";
            string[] lines = System.IO.File.ReadLines(path).Select(l => l.Normalize().Trim()).Where(l => l.Length > 60).ToArray();
            var script = new System.Collections.Generic.List<string>();
            for (int length = 0; length < 1500; length += script.Last().Length)
            {
                string line = lines[random.Next(lines.Length)];
                line = line.Substring(0,line.IndexOf(' ',Math.Min(line.Length,180) / 2));
                var keys = new System.Text.StringBuilder();
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(line,@"\p{L}+|\P{L}"))
                {
                    string typed = char.IsLetter(m.Value[0]) ? m.Value.Any(c => c > 127) ? AnyOrder(Classic(m.Value),random) : m.Value : m.Value;
                    keys.Append(typed.Where(c => Bilingual.IsLatin(c) || char.IsDigit(c) || plain.IndexOf(c) >= 0).ToArray());
                    if (random.Next(12) == 0) keys.Append('\b',random.Next(1,4));
                }
                script.Add(keys.ToString());
            }
            Application.EnableVisualStyles();
            using (var form = new Form { Text = "X-Typing • Gõ văn bản qua móc bàn phím", Width = 700, Height = 420, TopMost = true })
            using (var adapter = new WindowsInput { AcceptSimulated = true })
            {
                form.Shown += async (s,e) =>
                {
                    try
                    {
                        form.Activate();
                        for (int i = 0; i < 50 && !adapter.IsForeground(form.Handle); i++) await Task.Delay(100);
                        adapter.Start();
                        bool caps = WindowsInput.CapsLock();
                        foreach (string keys in script)
                            using (var box = new RichTextBox { Dock = DockStyle.Fill, DetectUrls = false })
                            {
                                form.Controls.Add(box);
                                box.Focus();
                                adapter.Reset();
                                await Task.Delay(150);
                                for (int i = 0; i < 20 && !adapter.Ready; i++) await Task.Delay(50);
                                var model = new Keyboard(new Bilingual());
                                bool sent = true;
                                foreach (char c in keys)
                                {
                                    if (c == '\b' && model.Screen.Length == 0) continue;
                                    bool upper = char.IsUpper(c), shift = (upper != (caps && char.IsLetter(c))) || "()!?:".IndexOf(c) >= 0;
                                    int vk = c == '\b' ? 8 : c == '(' ? 57 : c == ')' ? 48 : c == '!' ? 49 : c == '?' || c == '/' ? 191 : c == '.' ? 190 :
                                        c == ',' ? 188 : c == ':' ? 186 : c == '-' ? 189 : char.ToUpperInvariant(c);
                                    if (!(sent = WindowsInput.Tap(form.Handle,vk,shift))) break;
                                    model.Press(c);
                                    await Task.Delay(random.Next(4,22));
                                }
                                await Task.Delay(100);
                                Eq(sent ? "" : WindowsInput.Intruder() + " after " + model.Screen.Length,"","focus taken by");
                                if (!sent) break;
                                Eq(box.Text,model.Screen,"typed " + keys.Replace("\b","<"));
                            }
                    }
                    catch (Exception ex) { Console.WriteLine(ex); failures++; }
                    finally { form.Close(); }
                };
                Application.Run(form);
            }
            Console.WriteLine($"{script.Sum(k => k.Length)} keys, {count} checks, {failures} failures");
            return failures == 0 ? 0 : 1;
        }
        // Types short lines and counts the ones that do not begin with a capital.
        static int LiveEnter(int rounds,int pause)
        {
            Application.EnableVisualStyles();
            int wrong = 0, done = 0;
            using (var form = new Form { Text = "X-Typing • Đo chữ đầu dòng sau Enter", Width = 460, Height = 200, TopMost = true })
            using (var adapter = new WindowsInput(new Bilingual(),true) { AcceptSimulated = true })
            {
                form.Shown += async (s,e) =>
                {
                    form.Activate();
                    for (int i = 0; i < 50 && !adapter.IsForeground(form.Handle); i++) await Task.Delay(100);
                    adapter.Start();
                    foreach (bool rich in new[] { false, true })
                        using (TextBoxBase box = rich ? (TextBoxBase)new RichTextBox { Dock = DockStyle.Fill } : new TextBox { Multiline = true, AcceptsReturn = true, Dock = DockStyle.Fill })
                        {
                            form.Controls.Add(box);
                            box.Focus();
                            adapter.Reset();
                            await Task.Delay(400);
                            for (int i = 0; i < rounds; i++)
                                foreach (char c in "tooi ddi\n")
                                {
                                    if (!WindowsInput.Tap(form.Handle,c == '\n' ? 13 : char.ToUpperInvariant(c),false)) { form.Close(); return; }
                                    await Task.Delay(c == '\n' ? pause : 15);
                                }
                            await Task.Delay(150);
                            string[] lines = box.Text.Replace("\r","").Split(new[] { '\n' },StringSplitOptions.RemoveEmptyEntries);
                            done += lines.Length;
                            wrong += lines.Count(l => l != "Tôi đi");
                            foreach (var g in lines.GroupBy(l => l)) Console.WriteLine((rich ? "RichTextBox " : "TextBox ") + g.Key + " x " + g.Count());
                        }
                    form.Close();
                };
                Application.Run(form);
            }
            Console.WriteLine($"{done} lines, {wrong} wrong, {pause} ms after Enter");
            return 0;
        }
        // How long after Enter the field is known again. Keys that come sooner are passed on as they are.
        static int LiveReady(int rounds)
        {
            Application.EnableVisualStyles();
            using (var form = new Form { Text = "X-Typing • Đo độ trễ nhận ô nhập", Width = 460, Height = 200, TopMost = true })
            using (var box = new TextBox { Multiline = true, Dock = DockStyle.Fill })
            using (var adapter = new WindowsInput())
            {
                form.Controls.Add(box);
                form.Shown += async (s,e) =>
                {
                    form.Activate();
                    for (int i = 0; i < 50 && !adapter.IsForeground(form.Handle); i++) await Task.Delay(100);
                    box.Focus();
                    adapter.Start();
                    await Task.Run(() =>
                    {
                        var random = new Random(7);
                        var times = new System.Collections.Generic.List<double>();
                        for (int i = 0; i < rounds; i++)
                        {
                            Thread.Sleep(random.Next(60,1700));
                            if (!adapter.IsForeground(form.Handle)) break;
                            var clock = System.Diagnostics.Stopwatch.StartNew();
                            adapter.Reset();
                            while (!adapter.Ready && clock.ElapsedMilliseconds < 1000) Thread.SpinWait(200);
                            times.Add(clock.Elapsed.TotalMilliseconds);
                        }
                        times.Sort();
                        double At(double part) => times.Count == 0 ? -1 : times[(int)Math.Min(times.Count - 1,times.Count * part)];
                        Console.WriteLine($"{times.Count} rounds: known again after {At(0.5):0.0} ms (median), {At(0.9):0.0} (90%), {At(1):0.0} (longest), {times.Count(t => t > 15)} over 15 ms, {times.Count(t => t > 50)} over 50 ms");
                    });
                    form.Close();
                };
                Application.Run(form);
            }
            return 0;
        }
        static int LiveHook()
        {
            Application.EnableVisualStyles();
            var shared = new Bilingual();
            using (var form = new Form { Text = "X-Typing • Kiểm tra móc bàn phím", Width = 460, Height = 200, TopMost = true })
            using (var reader = new Proofreader(shared))
            using (var adapter = new WindowsInput(shared,true) { AcceptSimulated = true, Proof = reader })
            {
                async Task<bool> Keys(string text)
                {
                    foreach (char c in text)
                    {
                        // A pause, long enough for a correction to arrive.
                        if (c == '…') { await Task.Delay(1500); continue; }
                        bool upper = char.IsUpper(c), shift = upper || "()!?:@".IndexOf(c) >= 0;
                        int vk = c == '\n' ? 13 : c == '\b' ? 8 : c == '\f' ? 20 : c == '(' ? 57 : c == ')' ? 48 : c == '!' ? 49 : c == '?' ? 191 :
                            c == '@' ? 50 : c == '.' ? 190 : c == ',' ? 188 : c == ':' ? 186 : c == '/' ? 191 : c == '-' ? 189 : char.ToUpperInvariant(c);
                        if (!WindowsInput.Tap(form.Handle,vk,shift)) return false;
                        await Task.Delay(15);
                    }
                    await Task.Delay(60);
                    return true;
                }
                form.Shown += async (s,e) =>
                {
                    try
                    {
                        form.Activate();
                        for (int i = 0; i < 50 && !adapter.IsForeground(form.Handle); i++) await Task.Delay(100);
                        adapter.Start();
                        adapter.Dispose();
                        Eq(adapter.Enabled,false,"hooks off");
                        adapter.Start();
                        Eq(adapter.Enabled,true,"hooks on again");
                        async Task Check(TextBoxBase box,string keys,string expected)
                        {
                            using (box)
                            {
                                box.Dock = DockStyle.Fill;
                                form.Controls.Add(box);
                                box.Focus();
                                adapter.Reset();
                                await Task.Delay(150);
                                for (int i = 0; i < 20 && !adapter.Ready; i++) await Task.Delay(50);
                                string label = box.GetType().Name + " " + keys.Replace("\n","⏎").Replace("\b","<").Replace("\f","^");
                                Eq(adapter.Ready || !adapter.IsForeground(form.Handle),true,label + " recognized the field");
                                bool sent = await Keys(keys);
                                Eq(sent,true,label + " kept the focus");
                                if (sent) Eq(box.Text.Replace("\r",""),expected,label);
                            }
                        }
                        TextBoxBase Lines() => new TextBox { Multiline = true, AcceptsReturn = true };
                        string caps = WindowsInput.CapsLock() ? "\f" : "";
                        foreach (string[] c in new[] {
                            new[] { "Tieengs Vieetj tooii ","Tiếng Việt tôi " }, new[] { "kool\n","Kool\n" },
                            new[] { "tieengs\n","Tiếng\n" }, new[] { "(kool)","(Kool)" }, new[] { "kool/worldwide-","Kool/worldwide-" },
                            new[] { "good music, school!","Good music, school!" }, new[] { "tooi2","tooi2" }, new[] { "an@gas.vn","an@gas.vn" },
                            new[] { "chao \bf ","Chào " }, new[] { "chaof em. tooi ddi\nanh owr laij! uwf","Chào em. Tôi đi\nAnh ở lại! Ừ" },
                            new[] { "tieengs\b\bm google\b\ble ","Tiếm google " }, new[] { "a\ba ","a " }, new[] { "cuuws guiwr veef vaats var. ","Cứu gửi về vất vả. " }, new[] { "\ftieengs\f vieetj ","TIẾNG việt " } })
                        {
                            await Check(Lines(),caps + c[0],c[1]);
                            if (c[0].IndexOf('@') < 0) await Check(new RichTextBox(),caps + c[0],c[1]);
                        }
                        // A word corrected after it was finished: while nothing else is typed, behind a word that
                        // is still being typed, taken back, and not at all once Enter has been pressed.
                        var judge = new Oracle { Answer = (text,questions) => questions.Select((q,i) => new { q,i }).Where(x => x.q.Options.Contains("sửa")).ToDictionary(x => x.i,x => "sửa") };
                        reader.Use(Proofing.Model,judge,false,"test");
                        foreach (string[] c in new[] {
                            new[] { "tooi ddang suwax nhaf …","Tôi đang sửa nhà " }, new[] { "tooi ddang suwax nhaf ddeer…","Tôi đang sửa nhà để" },
                            new[] { "tooi ddang suwax nhaf ddeer… owr ","Tôi đang sửa nhà để ở " }, new[] { "tooi ddang suwax nhaf\n…","Tôi đang sữa nhà\n" } })
                        {
                            await Check(Lines(),caps + c[0],c[1]);
                            await Check(new RichTextBox(),caps + c[0],c[1]);
                        }
                        // Taken back with Backspace, and then left alone for as long as X-Typing runs.
                        foreach (bool rich in new[] { false, true })
                            using (var fresh = new Proofreader(shared))
                            {
                                adapter.Proof = fresh;
                                fresh.Use(Proofing.Model,judge,false,"test");
                                foreach (string keys in new[] { "ho ddang suwax cuwar …\b", "ho ddang suwax cuwar …" })
                                    await Check(rich ? new RichTextBox() : Lines(),caps + keys,"Ho đang sữa cửa ");
                                adapter.Proof = reader;
                            }
                        reader.Use(Proofing.Off,null,false,"");
                        // Nothing tells that a box became read-only: a glance has to notice, long after the last key.
                        using (var box = new TextBox { Dock = DockStyle.Fill })
                        {
                            form.Controls.Add(box);
                            box.Focus();
                            adapter.Reset();
                            await Task.Delay(2500);
                            int full = adapter.Inspections;
                            await Task.Delay(1500);
                            bool front = adapter.IsForeground(form.Handle);
                            Eq(adapter.Ready || !front,true,"field known while idle");
                            Eq(adapter.Inspections - full <= 1 || !front,true,"glances instead of inspections: " + (adapter.Inspections - full));
                            box.ReadOnly = true;
                            await Task.Delay(1200);
                            Eq(adapter.Ready && front,false,"read-only noticed");
                            box.ReadOnly = false;
                            await Task.Delay(1200);
                            Eq(adapter.Ready || !front,true,"writable again noticed");
                        }
                        // A box that completes what is typed: "tie" shows "tie dài" with " dài" selected.
                        var source = new AutoCompleteStringCollection();
                        source.AddRange(new[] { "tie dài","vie xa" });
                        await Check(new TextBox { AutoCompleteMode = AutoCompleteMode.Append, AutoCompleteSource = AutoCompleteSource.CustomSource,
                            AutoCompleteCustomSource = source },caps + "tieengs vieetj ","tiếng việt ");
                        if (caps != "") await Keys("\f");
                    }
                    catch (Exception ex) { Console.WriteLine(ex); failures++; }
                    finally { form.Close(); }
                };
                Application.Run(form);
            }
            Console.WriteLine($"{count} checks, {failures} failures");
            return failures == 0 ? 0 : 1;
        }

        // Starts its own browser with an empty profile and types into that address bar only.
        // "fa" completes to facebook.com, which used to swallow the Backspace of "fá".
        static int LiveOmnibox(string browser)
        {
            string profile = System.IO.Path.GetFullPath("dist/browser-" + Guid.NewGuid().ToString("N"));
            var app = System.Diagnostics.Process.Start(browser,"--user-data-dir=\"" + profile +
                "\" --no-first-run --no-default-browser-check --disable-sync --new-window about:blank");
            try
            {
                using (var adapter = new WindowsInput { AcceptSimulated = true })
                {
                    IntPtr window = IntPtr.Zero;
                    for (int i = 0; i < 100 && window == IntPtr.Zero; i++)
                    {
                        System.Threading.Thread.Sleep(100);
                        window = adapter.Foreground(app.Id);
                    }
                    Eq(window != IntPtr.Zero,true,"browser window in front");
                    if (window == IntPtr.Zero) return 1;
                    System.Threading.Thread.Sleep(1500);
                    string Bar()
                    {
                        var bar = AutomationElement.FocusedElement;
                        return bar.Current.ClassName != "OmniboxViewViews" ? "(" + bar.Current.ClassName + ")" :
                            ((ValuePattern)bar.GetCurrentPattern(ValuePattern.Pattern)).Current.Value;
                    }
                    Eq(Bar().StartsWith("("),false,"address bar has the focus");
                    adapter.Start();
                    foreach (string[] c in new[] { new[] { "fas","fá" }, new[] { "youf","yòu" }, new[] { "tieengs vieetj","tiếng việt" } })
                    {
                        System.Threading.Thread.Sleep(400);
                        bool sent = true;
                        foreach (char key in c[0])
                        {
                            sent &= WindowsInput.Tap(window,char.ToUpperInvariant(key),false);
                            System.Threading.Thread.Sleep(120);
                        }
                        Eq(sent,true,"browser kept the focus");
                        if (!sent) return 1;
                        System.Threading.Thread.Sleep(250);
                        string value = Bar();
                        Console.WriteLine("{0} -> {1}",c[0],value);
                        Eq(value.StartsWith(c[1],StringComparison.Ordinal),true,"address bar " + c[1]);
                        for (int i = 0; i < 24; i++) WindowsInput.Tap(window,8,false);
                    }
                }
            }
            finally
            {
                if (!app.HasExited) { app.CloseMainWindow(); if (!app.WaitForExit(4000)) app.Kill(); }
                System.Threading.Thread.Sleep(800);
                try { System.IO.Directory.Delete(profile,true); } catch (Exception) { Console.WriteLine("Left " + profile); }
            }
            Console.WriteLine($"{count} checks, {failures} failures");
            return failures == 0 ? 0 : 1;
        }

        static int LiveFields()
        {
            Application.EnableVisualStyles();
            using (var form = new Form { Text = "X-Typing • Kiểm tra ô nhập", Width = 390, Height = 190 })
            using (var adapter = new WindowsInput())
            {
                form.Shown += async (s,e) =>
                {
                    try
                    {
                        form.Activate();
                        for (int i = 0; i < 80 && !adapter.IsForeground(form.Handle); i++) await Task.Delay(100);
                        async Task Check(Control input,string name,bool allowed)
                        {
                            using (input)
                            {
                                input.Dock = DockStyle.Fill;
                                form.Controls.Add(input);
                                input.Focus();
                                await Task.Delay(120);
                                Eq(input.ContainsFocus,true,name + " focus");
                                IntPtr handle = form.Handle;
                                bool recognized = await Task.Run(() => adapter.Probe(handle));
                                Eq(recognized,allowed,name + " recognition");
                                if (recognized && allowed)
                                {
                                    Eq(await adapter.ProbeOutput(handle),true,name + " send");
                                    await Task.Delay(80);
                                    Eq(input.Text,"tiếng việt",name + " Unicode");
                                }
                                Console.WriteLine("{0} recognized={1}",name,recognized);
                            }
                        }
                        await Check(new TextBox(),"TextBox",true);
                        await Check(new TextBox { Multiline = true },"Multiline",true);
                        await Check(new RichTextBox(),"RichTextBox",true);
                        await Check(new ComboBox { DropDownStyle = ComboBoxStyle.DropDown },"Editable combo",true);
                        await Check(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList },"List only",false);
                        await Check(new TextBox { UseSystemPasswordChar = true },"Password",false);
                        await Check(new TextBox { ReadOnly = true },"Read-only",false);
                        await Check(new RichTextBox { ReadOnly = true },"Read-only rich text",false);
                        await Check(new Button(),"Button",false);
                    }
                    catch (Exception ex) { Console.WriteLine(ex); failures++; }
                    finally { form.Close(); }
                };
                Application.Run(form);
            }
            Console.WriteLine($"{count} checks, {failures} failures");
            return failures == 0 ? 0 : 1;
        }
    }
}
