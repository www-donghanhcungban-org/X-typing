using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

namespace XTyping
{
    // A session-only input method. No network, clipboard or file access: a sentence with a suspect
    // word is only handed to Proofreader, and only when the user turned that on.
    // Never call slow accessibility providers on the low-level input callback.
    internal sealed partial class WindowsInput : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct GuiInfo
        {
            public int Size, Flags;
            public IntPtr Active, Focus, Capture, Menu, MoveSize, Caret;
            public int Left, Top, Right, Bottom;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct KeyInput
        {
            public ushort Key, Scan;
            public uint Flags, Time;
            public UIntPtr Extra;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct MouseInput
        {
            public int X, Y;
            public uint Data, Flags, Time;
            public UIntPtr Extra;
        }
        [StructLayout(LayoutKind.Explicit)]
        struct Body
        {
            [FieldOffset(0)] public KeyInput Key;
            [FieldOffset(0)] public MouseInput Mouse;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Input { public uint Type; public Body Data; }

        delegate IntPtr Callback(int n, IntPtr message, IntPtr data);
        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetWindowsHookEx(int id, Callback callback, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int n, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern short GetKeyState(int key);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo info);
        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll")] static extern uint SendInput(uint count, Input[] inputs, int size);
        [StructLayout(LayoutKind.Sequential)]
        struct Message { public IntPtr Window; public uint Id; public IntPtr Key, Data; public uint Time; public int X, Y; }
        [DllImport("user32.dll", EntryPoint = "GetMessageW")]
        static extern int GetMessage(out Message message, IntPtr window, uint first, uint last);
        [DllImport("user32.dll", EntryPoint = "PeekMessageW")]
        static extern bool PeekMessage(out Message message, IntPtr window, uint first, uint last, uint remove);
        [DllImport("user32.dll", EntryPoint = "PostThreadMessageW")]
        static extern bool PostThreadMessage(uint thread, uint message, IntPtr key, IntPtr data);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [StructLayout(LayoutKind.Sequential)]
        struct LastInput { public uint Size, Time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
        delegate void WindowEvent(IntPtr hook, uint what, IntPtr window, int item, int child, uint thread, uint time);
        [DllImport("user32.dll")]
        static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WindowEvent callback, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern short VkKeyScanEx(char key, IntPtr layout);

        sealed class Field
        {
            public IntPtr Window, Focus;
            public Alphabet Encoding;
            public string Font;
            public int Timestamp, Epoch;
            public bool Direct, Terminal, ExcelCell, ExcelEditor;
            public bool Suggests; // completes what is typed with selected text
            public bool Plain; // no capitals here: a terminal, an address bar or a code editor
            public string Before; // text in front of the caret, null when unknown
            public int[] Identity;
        }
        readonly Callback keyboard, mouse;
        readonly WindowEvent focusMoved;
        IntPtr keyboardHandle, mouseHandle;
        Thread hooks;
        uint hooksId;
        readonly int ownId = Process.GetCurrentProcess().Id;
        readonly Session session; // touched only by the thread that receives keys
        readonly Bilingual engine;
        volatile Field current;
        int epoch, generation;
        // Focus can move during a UIA call. Keep one pending wake until Watch
        // consumes it, even if the worker was not waiting at the time.
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        // When something last happened that may have moved the focus or the caret.
        int moved = Environment.TickCount;
        void RequestInspection()
        {
            Volatile.Write(ref moved,Environment.TickCount);
            wake.Set();
        }
        bool WaitForInspection(int timeout = 65) => wake.WaitOne(timeout);
        public Alphabet Target { get; set; }
        // Keys sent by other programs are never composed. Only the hook test turns this on.
        internal bool AcceptSimulated { get; set; }
        public bool Enabled => keyboardHandle != IntPtr.Zero;
        public string Status
        {
            get
            {
                Field c = current;
                if (!Enabled) return "Chỉ gõ trong X-Typing";
                if (!engine.Vietnamese) return "Tiếng Việt đang tắt • Ctrl+Space để bật";
                if (c == null) return "Chờ ô nhập • Ctrl+Alt+F8 để bật gõ trực tiếp";
                if (c.Terminal) return "Terminal • Việt Telex";
                if (c.Direct) return "Đang gõ trực tiếp • F8 cùng Ctrl+Alt để tắt";
                return (c.Font ?? "Font mặc định") + "  ·  " + Legacy.Names[(int)(Target == Alphabet.Auto ? c.Encoding : Target)];
            }
        }
        public WindowsInput(Bilingual engine)
        {
            this.engine = engine;
            session = new Session(engine);
            keyboard = HandleKey;
            mouse = HandleMouse;
            focusMoved = (hook,what,window,item,child,thread,time) => RequestInspection();
        }
        // Applications tell when the focus moves inside them, also when nobody pressed a key. This arrives
        // as a message on the calling thread. Without it Watch only notices a little later.
        IntPtr ListenForFocus() => SetWinEventHook(0x8005,0x8005,IntPtr.Zero,focusMoved,0,0,2);

        public void Start()
        {
            if (Enabled) return;
            Win32Exception error = null;
            using (var ready = new ManualResetEvent(false))
            {
                // Windows drops a hook whose thread stops answering, so the hooks never
                // share a thread with the interface.
                hooks = new Thread(() => Listen(ready,ref error)) { IsBackground = true, Name = "X-Typing hooks",
                    Priority = ThreadPriority.Highest };
                hooks.SetApartmentState(ApartmentState.STA);
                hooks.Start();
                ready.WaitOne();
            }
            if (error != null) { hooks = null; throw error; }
            int id = Interlocked.Increment(ref generation);
            var thread = new Thread(() => Watch(id)) { IsBackground = true, Name = "X-Typing focus" };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }
        void Listen(ManualResetEvent ready,ref Win32Exception error)
        {
            hooksId = GetCurrentThreadId();
            PeekMessage(out _,IntPtr.Zero,0,0,0); // creates the queue that Dispose posts to
            IntPtr module = GetModuleHandle(null), pointer = IntPtr.Zero;
            IntPtr keys = SetWindowsHookEx(13,keyboard,module,0);
            if (keys != IntPtr.Zero) pointer = SetWindowsHookEx(14,mouse,module,0);
            if (pointer == IntPtr.Zero)
            {
                error = new Win32Exception(Marshal.GetLastWin32Error());
                if (keys != IntPtr.Zero) UnhookWindowsHookEx(keys);
                ready.Set();
                return;
            }
            mouseHandle = pointer;
            keyboardHandle = keys;
            IntPtr focus = ListenForFocus();
            ready.Set();
            while (GetMessage(out Message message,IntPtr.Zero,0,0) > 0)
                if (message.Id == Job) RunJobs();
            UnhookWindowsHookEx(keys);
            UnhookWindowsHookEx(pointer);
            if (focus != IntPtr.Zero) UnhookWinEvent(focus);
        }
        // Safe from any thread: the next key sees a new epoch and forgets the word.
        public void Reset()
        {
            Interlocked.Increment(ref epoch);
            current = null;
            RequestInspection();
        }
        public void Dispose()
        {
            Interlocked.Exchange(ref manual,null);
            Interlocked.Increment(ref generation);
            Thread listener = hooks;
            hooks = null;
            if (listener != null && PostThreadMessage(hooksId,0x12,IntPtr.Zero,IntPtr.Zero)) listener.Join(1000);
            keyboardHandle = mouseHandle = IntPtr.Zero;
            Reset();
        }
        static IntPtr Focus(uint thread)
        {
            var info = new GuiInfo { Size = Marshal.SizeOf(typeof(GuiInfo)) };
            return GetGUIThreadInfo(thread, ref info) ? info.Focus : IntPtr.Zero;
        }
        internal static bool Accept(bool password, bool readOnly, bool editor) =>
            !password && !readOnly && editor;
        sealed class TargetWindow
        {
            public IntPtr Window, Focus;
            public int Pid;
        }
        TargetWindow manual;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder name, int count);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern uint MapVirtualKeyEx(uint key, uint mapping, IntPtr layout);
        static string ClassOf(IntPtr hwnd)
        {
            var name = new System.Text.StringBuilder(160);
            GetClassName(hwnd,name,name.Capacity);
            return name.ToString();
        }
        internal static bool NativeEditor(string cls) =>
            cls.Equals("Edit",StringComparison.OrdinalIgnoreCase) ||
            cls.StartsWith("RichEdit",StringComparison.OrdinalIgnoreCase) ||
            cls.StartsWith("WindowsForms10.EDIT.",StringComparison.OrdinalIgnoreCase) ||
            cls.StartsWith("WindowsForms10.RichEdit",StringComparison.OrdinalIgnoreCase);
        internal static bool BlockedStyle(string cls,int style) =>
            NativeEditor(cls) && (style & (0x20 | 0x800 | 0x08000000)) != 0;
        static bool ProtectedEdit(IntPtr focus) =>
            focus != IntPtr.Zero && BlockedStyle(ClassOf(focus),GetWindowLong(focus,-16));

        internal static bool WritableControl(ControlType type,bool writableValue,bool writableText)
        {
            if (type == ControlType.Custom || type == ControlType.Pane || type == ControlType.Text ||
                type == ControlType.DataItem)
                return writableValue || writableText;
            // A writable selection is required for a generic container.
            return writableText && (type == ControlType.Group || type == ControlType.Window || type == ControlType.ComboBox);
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);

        // The drawing canvas and MTEXT share a focus HWND. Only inspect the
        // active ribbon panel, never traverse an entire drawing's UIA tree.
        internal static bool MTextTab(string id,bool hidden,int tabPid,int hostPid) =>
            id == "ACAD.ID_MText_Tab_PanelBarScrollViewer" && !hidden && tabPid == hostPid;

        static bool HasMTextPanel(IntPtr window)
        {
            IntPtr bar = FindWindowEx(window,IntPtr.Zero,"AfxControlBar140u",null);
            while (bar != IntPtr.Zero)
            {
                IntPtr host = FindWindowEx(bar,IntPtr.Zero,"AfxWnd140u",null);
                if (host != IntPtr.Zero) host = FindWindowEx(host,IntPtr.Zero,"AfxWnd140u",null);
                if (host != IntPtr.Zero)
                {
                    IntPtr panel = FindWindowEx(host,IntPtr.Zero,null,null);
                    if (panel != IntPtr.Zero && ClassOf(panel).StartsWith("HwndWrapper[",StringComparison.Ordinal))
                    {
                        var ribbon = AutomationElement.FromHandle(panel);
                        var bounds = ribbon.Current.BoundingRectangle;
                        if (bounds.IsEmpty || bounds.Width < 40 || bounds.Height < 40) return false;
                        var tab = AutomationElement.FromPoint(new System.Windows.Point(
                            bounds.Left + bounds.Width / 3, bounds.Top + bounds.Height * 0.65));
                        for (int i = 0; i < 10 && tab != null; i++,tab = TreeWalker.RawViewWalker.GetParent(tab))
                        {
                            string id = tab.Current.AutomationId;
                            if (id == "ACAD.ID_MText_Tab_PanelBarScrollViewer")
                                return MTextTab(id,tab.Current.IsOffscreen,tab.Current.ProcessId,ribbon.Current.ProcessId);
                            if (tab.Current.NativeWindowHandle != 0) break;
                        }
                    }
                }
                bar = FindWindowEx(window,bar,"AfxControlBar140u",null);
            }
            return false;
        }

        internal static bool SlideText(string windowClass,string focusClass,ControlType type,bool writableText) =>
            writableText && windowClass == "PPTFrameClass" && focusClass == "mdiClass" && type == ControlType.Image;

        internal static bool IsExcelEditor(string windowClass,string focusClass) =>
            windowClass == "XLMAIN" && focusClass == "EXCEL6";

        // Excel creates a child editor on the first printable key in a cell.
        // No other change of focus is allowed to inherit the composition.
        static bool EntersExcelEditor(Field from,Field to) =>
            from.ExcelCell && to.ExcelEditor && from.Window == to.Window &&
            from.Epoch == to.Epoch && !from.Direct && !to.Direct;

        internal static bool SameIdentity(int[] first,int[] second)
        {
            if (ReferenceEquals(first,second)) return true;
            if (first == null || second == null || first.Length != second.Length) return false;
            for (int i = 0; i < first.Length; i++) if (first[i] != second[i]) return false;
            return true;
        }
        static bool FocusedEditor(AutomationElement element,IntPtr focus,int pid)
        {
            if (element == null || !element.Current.IsEnabled) return false;
            if (element.Current.HasKeyboardFocus)
                return focus != IntPtr.Zero || element.Current.ProcessId == pid;
            return focus != IntPtr.Zero && element.Current.NativeWindowHandle == unchecked((int)focus.ToInt64()) &&
                NativeEditor(ClassOf(focus));
        }
        internal static bool IsTerminal(string name) =>
            name.Equals("CASCADIA_HOSTING_WINDOW_CLASS",StringComparison.OrdinalIgnoreCase) ||
            name.Equals("ConsoleWindowClass",StringComparison.OrdinalIgnoreCase);
        internal static bool CanType(bool password, bool readOnly, bool focused, bool edit,
            bool document, bool writable, bool terminal, bool direct)
        {
            if (password || (readOnly && !terminal)) return false;
            if (terminal || direct) return true;
            return focused && (edit || document || writable);
        }
        internal static bool MatchesLayout(int key, uint mapped) =>
            key >= 65 && key <= 90 && mapped == (uint)key;

        internal static bool IsChatHost(string process, string windowClass) =>
            string.Equals(process,"Zalo",StringComparison.OrdinalIgnoreCase) &&
            windowClass.StartsWith("Chrome_WidgetWin_",StringComparison.OrdinalIgnoreCase);
        int lastPid;
        string lastProcess;
        // Only the focus thread asks, so the last answer needs no lock.
        string ProcessOf(int pid)
        {
            if (pid != lastPid)
            {
                using (var app = Process.GetProcessById(pid)) lastProcess = app.ProcessName;
                lastPid = pid;
            }
            return lastProcess;
        }
        bool IsChat(int pid,string cls) =>
            cls.StartsWith("Chrome_WidgetWin_",StringComparison.OrdinalIgnoreCase) && IsChatHost(ProcessOf(pid),cls);
        // Up to 24 characters in front of the caret. A shorter answer means that the text starts there.
        static string TextBefore(System.Windows.Automation.Text.TextPatternRange caret)
        {
            var range = caret.Clone();
            range.MoveEndpointByRange(System.Windows.Automation.Text.TextPatternRangeEndpoint.End,caret,
                System.Windows.Automation.Text.TextPatternRangeEndpoint.Start);
            int moved = range.MoveEndpointByUnit(System.Windows.Automation.Text.TextPatternRangeEndpoint.Start,
                System.Windows.Automation.Text.TextUnit.Character,-24);
            string text = range.GetText(64);
            return moved > -24 ? text : "\uFFFF" + text;
        }
        public bool ToggleDirect()
        {
            if (!engine.Vietnamese) return false;
            Reset();
            var hwnd = GetForegroundWindow();
            uint thread = GetWindowThreadProcessId(hwnd,out int pid);
            var old = Interlocked.Exchange(ref manual,null);
            if (hwnd == IntPtr.Zero || thread == 0 || pid == ownId || old?.Window == hwnd) return false;
            var focus = Focus(thread);
            if (ProtectedEdit(focus)) return false;
            Interlocked.Exchange(ref manual,new TargetWindow { Window = hwnd, Focus = focus, Pid = pid });
            return true;
        }
        void CancelDirect()
        {
            Interlocked.Exchange(ref manual,null);
            Reset();
        }
        Field Inspect(bool allowDirect = false)
        {
            int version = Volatile.Read(ref epoch);
            IntPtr hwnd = GetForegroundWindow();
            uint thread = GetWindowThreadProcessId(hwnd, out int pid);
            var request = Volatile.Read(ref manual);
            IntPtr focus = thread == 0 ? IntPtr.Zero : Focus(thread);
            bool direct = request != null && request.Window == hwnd && request.Pid == pid && request.Focus == focus;
            if (allowDirect && request != null && !direct) Interlocked.CompareExchange(ref manual,null,request);
            if (hwnd == IntPtr.Zero || pid == ownId || thread == 0 || ProtectedEdit(focus)) return null;
            if (!allowDirect && direct) return null;
            string cls = ClassOf(hwnd);
            bool terminal = IsTerminal(cls);
            if (terminal && !allowDirect) return null;
            bool chat = allowDirect && IsChat(pid,cls);
            var element = AutomationElement.FocusedElement;
            if (element != null && (element.Current.IsPassword || !element.Current.IsEnabled)) return null;
            bool focused = FocusedEditor(element,focus,pid);
            if (!focused && !direct && !terminal && !chat) return null;
            var type = element?.Current.ControlType;
            object value = null;
            bool hasValue = element != null && element.TryGetCurrentPattern(ValuePattern.Pattern,out value);
            bool readOnly = hasValue && ((ValuePattern)value).Current.IsReadOnly;
            bool writableText = false;
            string font = null, before = null;
            if (!terminal && element != null)
            {
                try
                {
                    if (element.TryGetCurrentPattern(TextPattern.Pattern,out object pattern))
                    {
                        var ranges = ((TextPattern)pattern).GetSelection();
                        if (ranges.Length > 1) return null;
                        if (ranges.Length == 1)
                        {
                            object locked = ranges[0].GetAttributeValue(TextPattern.IsReadOnlyAttribute);
                            readOnly |= true.Equals(locked);
                            writableText = false.Equals(locked);
                            // An empty one-line box may want a name or a code, so only documents
                            // and multi-line boxes are read, and only before typing starts.
                            // In Explorer they rename a file.
                            if (allowDirect && Volatile.Read(ref composingEpoch) != version && cls != "CabinetWClass" && cls != "Progman" && cls != "WorkerW" && (type == ControlType.Document || chat ||
                                (NativeEditor(ClassOf(focus)) && (GetWindowLong(focus,-16) & 4) != 0))) before = TextBefore(ranges[0]);
                            if (!direct) font = ranges[0].GetAttributeValue(TextPattern.FontNameAttribute) as string;
                        }
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException || ex is COMException || ex is NotSupportedException)
                { font = null; }
            }
            string focusClass = ClassOf(focus);
            bool nativeCombo = type == ControlType.ComboBox && NativeEditor(focusClass);
            bool cell = cls == "XLMAIN" && focusClass == "EXCEL7" && type == ControlType.DataItem &&
                element.Current.ClassName == "XLSpreadsheetCell" && element.Current.ProcessId == pid;
            bool editor = IsExcelEditor(cls,focusClass) && type == ControlType.Pane &&
                element.Current.ClassName == "EXCEL6" && element.Current.ProcessId == pid;
            bool mtext = focused && !readOnly && !direct && type == ControlType.Pane &&
                cls == "AfxMDIFrame140u" && focusClass.StartsWith("Afx:",StringComparison.Ordinal) &&
                element.Current.ProcessId == pid && HasMTextPanel(hwnd);
            bool writable = mtext || editor || nativeCombo || SlideText(cls,focusClass,type,writableText) ||
                WritableControl(type,hasValue,writableText);
            if (!CanType(false,readOnly,focused,type == ControlType.Edit,
                type == ControlType.Document,writable,terminal,direct || chat)) return null;
            int[] identity = null;
            if (element != null && !terminal)
            {
                try { identity = element.GetRuntimeId(); }
                catch (NotSupportedException) { /* Native focus is still available. */ }
            }
            if (hwnd != GetForegroundWindow() || focus != Focus(thread) || ProtectedEdit(focus) ||
                (element != null && element.Current.IsPassword) ||
                (!direct && !terminal && !chat && !FocusedEditor(element,focus,pid))) return null;
            // The address bars of Chromium and Firefox.
            bool suggests = element != null &&
                (cls.StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal) && element.Current.ClassName == "OmniboxViewViews" ||
                 cls == "MozillaWindowClass" && element.Current.AutomationId == "urlbar-input");
            bool plain = terminal || suggests || (allowDirect && IsCodeEditor(ProcessOf(pid)));
            return new Field { Suggests = suggests, Plain = plain, Before = before, ExcelCell = cell, ExcelEditor = editor, Identity = identity, Window = hwnd, Focus = focus, Font = font, Direct = direct, Terminal = terminal,
                Encoding = Legacy.FontCode(font), Timestamp = Environment.TickCount, Epoch = version };
        }
        static uint LastInputTime()
        {
            var info = new LastInput { Size = (uint)Marshal.SizeOf(typeof(LastInput)) };
            return GetLastInputInfo(ref info) ? info.Time : (uint)Environment.TickCount;
        }
        // An inspection holds the focused element, and that leaves about 2 KB of native memory behind for good.
        // So the field is only inspected at once after something that may have moved the focus or the caret.
        // Then a glance shows whether it is still the same field. An answer stays good for so many
        // milliseconds; keys are refused when it is older than 600.
        internal static int GoodFor(uint now,uint input,uint moved)
        {
            int since = unchecked((int)(now - moved));
            return since < 150 ? 0 : since < 1000 ? 60 : unchecked((int)(now - input)) < 1500 ? 250 : 500;
        }
        // An application may take a while to move its caret, and a glance does not show that. So it is
        // inspected again some 0.3 and 1 seconds after a click or a key that may have moved it.
        internal static bool Settled(uint now,uint inspected,uint moved)
        {
            int since = unchecked((int)(now - moved));
            return unchecked((int)(inspected - moved)) >= (since < 300 ? 100 : since < 1000 ? 300 : 1000);
        }
        // Keys that only add to the text where the caret is, or erase there.
        internal static bool OnlyTypes(int vk,bool combined) =>
            !combined && (vk == 8 || vk == 32 || (vk >= 48 && vk <= 57) || (vk >= 65 && vk <= 90) || (vk >= 0x60 && vk <= 0x6F) ||
            (vk >= 0xBA && vk <= 0xC0) || (vk >= 0xDB && vk <= 0xDF) || vk == 0xE2 || vk == 16 || vk == 20 || vk == 0xA0 || vk == 0xA1);
        // What tells one field from another. Only these values are fetched and no element is held, which
        // leaves next to nothing in memory.
        static readonly AutomationProperty[] Told = { AutomationElement.RuntimeIdProperty, AutomationElement.IsPasswordProperty,
            ValuePattern.IsReadOnlyProperty };
        static readonly CacheRequest Values = OnlyValues();
        static CacheRequest OnlyValues()
        {
            // Without a filter the answer takes a third of the time, and a key may be waiting for it.
            var request = new CacheRequest { AutomationElementMode = AutomationElementMode.None, TreeScope = TreeScope.Element,
                TreeFilter = Condition.TrueCondition };
            foreach (var property in Told) request.Add(property);
            return request;
        }
        internal static object[] Glance()
        {
            try
            {
                using (Values.Activate())
                {
                    var element = AutomationElement.FocusedElement;
                    return element == null ? null : Array.ConvertAll(Told,p => element.GetCachedPropertyValue(p));
                }
            }
            catch (Exception) { return null; /* Closed, unsupported or denied: ask in full. */ }
        }
        // An element without an identity cannot be told from another one.
        internal static bool Alike(object[] first,object[] second)
        {
            if (first == null || second == null || first.Length != second.Length || !(first[0] is int[] id) || id.Length == 0) return false;
            for (int i = 0; i < first.Length; i++)
                if (first[i] is int[] a ? !SameIdentity(a,second[i] as int[]) : !Equals(first[i],second[i])) return false;
            return true;
        }
        int inspections, glances; // for the soak test
        void Watch(int id)
        {
            uint inspected = 0, checkedAt = 0;
            object[] seen = null; // at the last inspection, unless something was moving
            int inspectedEpoch = -1;
            IntPtr inspectedWindow = IntPtr.Zero, inspectedFocus = IntPtr.Zero;
            while (Volatile.Read(ref generation) == id)
            {
                int before = Volatile.Read(ref epoch);
                IntPtr window = GetForegroundWindow(), focus = Focus(GetWindowThreadProcessId(window,out _));
                uint now = (uint)Environment.TickCount;
                bool still = before == inspectedEpoch && window == inspectedWindow && focus == inspectedFocus;
                if (!still) Volatile.Write(ref moved,(int)now);
                uint change = (uint)Volatile.Read(ref moved);
                int good = still ? GoodFor(now,LastInputTime(),change) : 0;
                object[] glance = null;
                if (good > 0)
                {
                    bool same = unchecked(now - checkedAt) < good;
                    if (!same && engine.Vietnamese)
                    {
                        glances++;
                        glance = Glance();
                        // The font or what kind of field it is may change unseen, so now and then it is inspected anyway.
                        same = Settled(now,inspected,change) && Alike(seen,glance) &&
                            unchecked(now - inspected) < (current == null ? 2000 : 10000);
                        if (same) checkedAt = now;
                        if (before != Volatile.Read(ref epoch)) continue;
                    }
                    if (same)
                    {
                        Field field = current;
                        if (field != null) field.Timestamp = (int)now;
                        WaitForInspection();
                        continue;
                    }
                }
                seen = null;
                inspected = checkedAt = now;
                inspectedEpoch = before;
                inspectedWindow = window;
                inspectedFocus = focus;
                Field next = null;
                inspections++;
                try { next = engine.Vietnamese ? Inspect(true) : null; seen = glance; }
                catch (Exception) { /* Provider closed, unsupported, or denied. Pass through. */ }
                if (Volatile.Read(ref generation) != id) return;
                // Never re-stamp a stale inspection after a mouse click or mode change.
                if (before != Volatile.Read(ref epoch)) continue;
                Field old = current;
                if (old != null && (next == null || (!EntersExcelEditor(old,next) &&
                    (old.Window != next.Window || old.Focus != next.Focus || !SameIdentity(old.Identity,next.Identity)))))
                {
                    int nextEpoch = unchecked(before + 1);
                    if (Interlocked.CompareExchange(ref epoch,nextEpoch,before) != before) continue;
                    if (next != null) next.Epoch = nextEpoch;
                }
                current = next;
                WaitForInspection();
            }
        }

        // Marks the keystrokes this process sends.
        static readonly UIntPtr Own = new UIntPtr(0x58545950);
        static bool Down(int key) => GetAsyncKeyState(key) < 0;
        static Input Key(ushort vk, ushort scan, uint flags) => new Input
        {
            Type = 1, Data = new Body { Key = new KeyInput { Key = vk, Scan = scan, Flags = flags, Extra = Own } }
        };
        internal static int StructureSize => Marshal.SizeOf(typeof(Input));
        [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW",SetLastError=true)]
        static extern IntPtr SendMessageTimeout(IntPtr window,uint msg,IntPtr key,IntPtr flags,
            uint options,uint timeout,out IntPtr result);

        [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW",SetLastError=true)]
        static extern IntPtr ReadSelection(IntPtr window,uint msg,out int start,out int end,
            uint options,uint timeout,out IntPtr result);
        [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern IntPtr ReplaceSelection(IntPtr window,uint msg,IntPtr undo,string text,
            uint options,uint timeout,out IntPtr result);

        internal static bool OrderedNotepad(string windowClass,string focusClass) =>
            windowClass == "Notepad" && focusClass == "RichEditD2DPT";

        // Select the suffix before replacing it in one undoable edit. Do not delete
        // any text if focus changes or the selection cannot be confirmed.
        internal static bool ReplaceSuffix(int remove,Func<Tuple<int,int>> read,
            Func<int,int,bool> select,Func<bool> replace)
        {
            if (remove == 0) return replace();
            var old = read();
            if (old == null || old.Item1 != old.Item2 || old.Item1 < remove) return false;
            int end = old.Item1, start = end - remove;
            var target = Tuple.Create(start,end);
            bool confirmed = select(start,end);
            var selected = read();
            if (confirmed && target.Equals(selected) && replace()) return true;
            // SendMessageTimeout can report a timeout even after the selection
            // has been applied. Recheck before restoring, including failed reads.
            if (selected != null && !target.Equals(selected)) return false;
            var remaining = read() ?? read();
            if (target.Equals(remaining)) select(end,end);
            return false;
        }

        bool EmitNotepad(Edit edit,Field c)
        {
            const uint flags = 0x23, timeout = 25;
            var timer = Stopwatch.StartNew();
            bool Ready() => timer.ElapsedMilliseconds < 175 && GetForegroundWindow() == c.Window &&
                c.Epoch == Volatile.Read(ref epoch) && Focus(GetWindowThreadProcessId(c.Window,out _)) == c.Focus &&
                !ProtectedEdit(c.Focus);
            Tuple<int,int> Read()
            {
                if (!Ready() || ReadSelection(c.Focus,0xB0,out int start,out int end,flags,timeout,out _) == IntPtr.Zero)
                    return null;
                return Tuple.Create(start,end);
            }
            bool attempted = false;
            bool Select(int start,int end)
            {
                if (!Ready() || (start != end && timer.ElapsedMilliseconds > 35)) return false;
                // After a timeout, forwarding the original key might overwrite the selection.
                attempted = true;
                return SendMessageTimeout(c.Focus,0xB1,new IntPtr(start),new IntPtr(end),
                    flags,timeout,out _) != IntPtr.Zero;
            }
            bool Replace()
            {
                if (!Ready() || timer.ElapsedMilliseconds > 85) return false;
                attempted = true;
                return ReplaceSelection(c.Focus,0xC2,new IntPtr(1),edit.Insert,flags,timeout,out _) != IntPtr.Zero;
            }
            if (ReplaceSuffix(edit.Remove,Read,Select,Replace)) return true;
            Reset();
            return attempted;
        }
        bool Emit(Edit edit, Field c)
        {
            if (edit == null) return false;
            if (c.Window != GetForegroundWindow() || c.Epoch != Volatile.Read(ref epoch) ||
                Focus(GetWindowThreadProcessId(c.Window,out _)) != c.Focus || ProtectedEdit(c.Focus)) { Reset(); return false; }
            if (edit.Remove == 0 && edit.Insert.Length == 0) return true;
            if (OrderedNotepad(ClassOf(c.Window),ClassOf(c.Focus)))
                return EmitNotepad(edit,c);
            var input = new List<Input>();
            int remove = edit.Remove;
            if (remove > 0 && Suggesting(c))
            {
                // The first Backspace would only clear the suggested text. A narrow space
                // replaces it, so that every Backspace deletes a typed letter.
                input.Add(Key(0, 0x202F, 4)); input.Add(Key(0, 0x202F, 6));
                remove++;
            }
            for (int i = 0; i < remove; ++i)
            {
                input.Add(Key(8, 0, 0)); input.Add(Key(8, 0, 2));
            }
            foreach (char ch in edit.Insert)
            {
                input.Add(Key(0, ch, 4)); input.Add(Key(0, ch, 6));
            }
            uint sent = SendInput((uint)input.Count, input.ToArray(), StructureSize);
            if (sent != input.Count) Reset();
            return sent != 0;
        }
        static bool Suggesting(Field c) => c.Suggests || c.ExcelEditor || Completing(c.Focus);
        // Selected text in a plain edit box while a word is being typed is a suggestion.
        static bool Completing(IntPtr focus)
        {
            string cls = ClassOf(focus);
            return (cls.Equals("Edit",StringComparison.OrdinalIgnoreCase) ||
                cls.StartsWith("WindowsForms10.EDIT.",StringComparison.OrdinalIgnoreCase)) &&
                ReadSelection(focus,0xB0,out int start,out int end,0x23,25,out _) != IntPtr.Zero && start != end;
        }
        // Sends the key that finished a word after the text it must follow.
        static bool Press(int vk,int scan,bool extended)
        {
            uint flags = extended ? 1u : 0u;
            var keys = new[] { Key((ushort)vk,(ushort)scan,flags), Key((ushort)vk,(ushort)scan,flags | 2) };
            return SendInput(2,keys,StructureSize) != 0;
        }
        IntPtr HandleMouse(int n, IntPtr message, IntPtr data)
        {
            if (n >= 0 && (message.ToInt32() == 0x201 || message.ToInt32() == 0x204 || message.ToInt32() == 0x207)) Reset();
            if (n >= 0 && message.ToInt32() == 0x202) RequestInspection();
            return CallNextHookEx(IntPtr.Zero, n, message, data);
        }
        int composingEpoch = -1;
        readonly Sentence sentence = new Sentence();
        bool placed; // sentence knows where the caret is in this epoch
        Field line; // where Enter was pressed
        int lineEpoch;
        bool breaks; // Enter there can only have started a new line
        int broken; // and when that was
        // The boxes of Windows itself with more than one line. Each is a window of its own, so as long as the
        // focus is on that window the keys go to the same box. Pages and documents have many fields in one window.
        static bool ManyLines(Field field) => field != null && !field.Terminal && !field.Direct &&
            NativeEditor(ClassOf(field.Focus)) && (GetWindowLong(field.Focus,-16) & 4) != 0;
        // The next letter may come before the box has been inspected again.
        void Stay(Field field)
        {
            Interlocked.CompareExchange(ref current,new Field { Window = field.Window, Focus = field.Focus, Font = field.Font,
                Encoding = field.Encoding, Identity = field.Identity, Plain = field.Plain, Suggests = field.Suggests,
                Timestamp = Environment.TickCount, Epoch = Volatile.Read(ref epoch) },null);
        }
        // Programs in which a capital after a new line would damage the text.
        static readonly HashSet<string> CodeEditors = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "Code", "Code - Insiders", "VSCodium", "Cursor", "Windsurf", "Trae", "Kiro", "Antigravity", "devenv", "idea64", "pycharm64",
            "webstorm64", "phpstorm64", "rider64", "clion64", "goland64", "rubymine64", "datagrip64", "studio64", "fleet", "zed",
            "sublime_text", "notepad++", "atom", "eclipse", "netbeans64", "gvim", "emacs", "Ssms", "azuredatastudio", "dbeaver",
            "pgAdmin4", "powershell_ise", "VBE7", "putty", "mintty", "WezTerm-gui", "alacritty", "Hyper", "Tabby", "Termius", "Warp", "MobaXterm", "ConEmu", "ConEmu64", "SecureCRT", "kitty", "Xshell", "acad", "SQLyog", "Postman" };
        internal static bool IsCodeEditor(string process) => CodeEditors.Contains(process ?? "");
        // The character a key types, among those that matter after a word. The layout
        // decides, not the position of the key on a US keyboard.
        internal static char Typed(int vk,bool shift,Func<char,short> scan)
        {
            if (vk == 32) return ' '; // with Shift held too
            if (vk >= 0x60 && vk <= 0x69) return (char)('0' + vk - 0x60);
            // The numeric keypad. Its decimal key depends on the layout and stays unknown.
            if (vk == 0x6A) return '*';
            if (vk == 0x6B) return '+';
            if (vk == 0x6D) return '-';
            if (vk == 0x6F) return '/';
            foreach (char c in " ,.;:!?@_0123456789\"'()[]{}<>/\\|-+=*&^%$#~`")
            {
                short key = scan(c);
                if (key != -1 && (key & 0xFF) == vk && key >> 8 == (shift ? 1 : 0)) return c;
            }
            return '\0';
        }
        // Enter, Tab, Space, digits, operators and punctuation; not the keys that move the caret.
        internal static bool EndsWord(int vk) => vk == 9 || vk == 13 || vk == 32 || (vk >= 48 && vk <= 57) ||
            (vk >= 0x6A && vk <= 0x6F) || (vk >= 0xBA && vk <= 0xC0) || (vk >= 0xDB && vk <= 0xDF) || vk == 0xE2;

        bool ProcessKey(int vk,int scan = 0,bool extended = false)
        {
            // Shift and Caps Lock neither type nor move the caret.
            if (vk == 0x10 || vk == 0xa0 || vk == 0xa1 || vk == 0x14) return false;
            int now = Volatile.Read(ref epoch);
            if (now != composingEpoch) { session.Reset(); composingEpoch = now; placed = false; }
            var requested = Volatile.Read(ref manual);
            if (requested != null && GetForegroundWindow() != requested.Window) { CancelDirect(); return false; }
            // Enter again on an empty line is still the end of a line of text.
            Field left = current;
            bool stays = vk == 13 && requested == null && !Down(17) && !Down(18) && !Down(91) && !Down(92) && ManyLines(left);
            Field from = stays || vk == 13 && (sentence.Prose || (line != null && lineEpoch == now)) ? left : null;
            bool handled = Compose(vk,scan,extended,requested != null);
            if (vk == 9 || vk == 13 || vk == 27)
            {
                // The next key may belong to another field.
                if (requested != null) CancelDirect();
                else if (current?.Terminal != true) Reset();
                session.Reset();
                line = from;
                lineEpoch = Volatile.Read(ref epoch);
                breaks = stays;
                broken = Environment.TickCount;
                if (stays) Stay(left);
            }
            return handled;
        }
        // A key goes to the application unseen: whatever was known about the text is stale.
        void Lose()
        {
            session.Reset();
            sentence.Forget();
            line = null;
            // This key may have moved the caret or typed a letter: what was read before it is stale.
            placed = true;
        }
        bool Compose(int vk,int scan,bool extended,bool direct)
        {
            Field c = current;
            if (c == null || c.Window != GetForegroundWindow()) RequestInspection();
            if (c == null || c.Direct != direct || !engine.Vietnamese || c.Epoch != Volatile.Read(ref epoch)
                || unchecked((uint)(Environment.TickCount - c.Timestamp)) > 600 ||
                c.Window != GetForegroundWindow())
            { Lose(); return false; }
            uint thread = GetWindowThreadProcessId(c.Window, out _);
            IntPtr focus = Focus(thread), layout = GetKeyboardLayout(thread);
            if (focus != c.Focus && c.ExcelCell && !c.Direct && session.Active &&
                IsExcelEditor(ClassOf(c.Window),ClassOf(focus)))
            {
                // UIA may still be polling the grid. Keep only this key's target local.
                RequestInspection();
                c = new Field { Window = c.Window, Focus = focus, Epoch = c.Epoch,
                    Encoding = c.Encoding, Timestamp = c.Timestamp, ExcelEditor = true };
            }
            if (focus != c.Focus || ProtectedEdit(c.Focus)) { Reset(); return false; }
            if (vk >= 65 && vk <= 90 && !MatchesLayout(vk,MapVirtualKeyEx((uint)vk,2,layout)))
            { Lose(); return false; }
            if (vk == 27 || Down(17) || Down(18) || Down(91) || Down(92)) { Lose(); return false; }
            if (!placed)
            {
                placed = true;
                bool newLine = line != null && lineEpoch == c.Epoch && line.Window == c.Window && line.Focus == c.Focus &&
                    SameIdentity(line.Identity,c.Identity);
                // Enter may also have picked a suggestion or started a search. Then the text
                // goes on, usually with a space.
                bool starts = newLine && vk >= 65 && vk <= 90;
                // What was read right after Enter may still be the text before it.
                string before = starts && breaks && unchecked(Environment.TickCount - broken) < 400 ? "" : c.Before ?? (starts ? "" : null);
                sentence.Seed(before);
                session.Join(before,Target == Alphabet.Auto ? c.Encoding : Target);
                line = null;
            }
            bool shift = Down(16), active = session.Active;
            session.Quiet = c.Plain || c.Direct;
            if (vk == 0x78 && active && !shift) return Emit(session.Toggle(), c);
            if (vk == 8 && !shift)
            {
                bool known = active || session.Remembers;
                Edit erase = session.Backspace();
                // Left to the application, the key would only clear the suggested text.
                if (erase == null && known && Suggesting(c)) erase = new Edit { Remove = 1, Insert = "" };
                if (!session.Restored) sentence.Erase(active,session.Active || session.Stranded);
                return Emit(erase, c);
            }
            if (vk >= 65 && vk <= 90)
            {
                bool upper = shift ^ ((GetKeyState(20) & 1) != 0);
                char pressed = (char)(upper ? vk : vk + 32), key = pressed;
                if (sentence.Letter(pressed,!active) && engine.Capitals && !c.Plain && !session.Literally) key = char.ToUpperInvariant(key);
                if (sentence.Raised && session.Camel(pressed)) session.Lower();
                var delta = session.Letter(key, Target == Alphabet.Auto ? c.Encoding : Target, sentence.Raised);
                if (delta == null || (delta.Remove == 0 && delta.Insert == pressed.ToString())) return false;
                return Emit(delta, c);
            }
            char typed = Typed(vk,shift,ch => VkKeyScanEx(ch,layout));
            if (sentence.Unwanted(typed,session.IsAddress)) session.Lower();
            if (typed != '\0') sentence.Other(typed); else sentence.Forget();
            Edit edit;
            if (typed == '@' || typed == '_' || (typed >= '0' && typed <= '9')) edit = session.Literal();
            else if (typed != '\0' && !c.Terminal && " ,.;:!?".IndexOf(typed) >= 0)
            {
                // The edit already ends with the separator.
                edit = session.Commit(typed, c.Plain);
                bool sent = edit != null && Emit(edit, c);
                if (!c.Plain && !c.Direct && c.Epoch == Volatile.Read(ref epoch)) Proof?.Note(this,session.Review(),c.Epoch);
                return sent;
            }
            else if (EndsWord(vk)) edit = session.Settle(vk == 13 ? '\n' : vk == 9 ? '\t' : typed, !c.Terminal && !c.Plain);
            else { session.End(); return false; }
            // Send the key again after the text, so that it cannot arrive first.
            return edit != null && (edit.Remove > 0 || edit.Insert.Length > 0) && Emit(edit, c) && Press(vk,scan,extended);
        }
        IntPtr HandleKey(int n, IntPtr message, IntPtr data)
        {
            try
            {
                // On key-down Tab/Enter may still belong to the previous editor.
                if (n >= 0 && message.ToInt32() == 0x101)
                {
                    int key = Marshal.ReadInt32(data);
                    if (key == 9 || key == 13 || key == 27) RequestInspection();
                }
                if (n >= 0 && (message.ToInt32() == 0x100 || message.ToInt32() == 0x104))
                {
                    bool own = Marshal.ReadIntPtr(data, 16).ToInt64() == (long)Own.ToUInt64();
                    if (!own && !OnlyTypes(Marshal.ReadInt32(data),Down(17) || Down(18) || Down(91) || Down(92))) RequestInspection();
                    if ((Marshal.ReadInt32(data, 8) & 0x10) == 0 || (AcceptSimulated && !own))
                    {
                        if (ProcessKey(Marshal.ReadInt32(data),Marshal.ReadInt32(data,4),(Marshal.ReadInt32(data,8) & 1) != 0))
                            return new IntPtr(1);
                    }
                    else if (!own) Lose();
                }
            }
            catch (Exception) { session.Reset(); Reset(); }
            return CallNextHookEx(IntPtr.Zero, n, message, data);
        }
    }
}
