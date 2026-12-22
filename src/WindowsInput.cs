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
    // A session-only input method. No network, clipboard or file access.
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

        sealed class Field
        {
            public IntPtr Window, Focus;
            public Alphabet Encoding;
            public string Font;
            public int Timestamp, Epoch;
            public bool Direct, Terminal, ExcelCell, ExcelEditor;
            public int[] Identity;
        }
        readonly Callback keyboard, mouse;
        IntPtr keyboardHandle, mouseHandle;
        readonly int ownId = Process.GetCurrentProcess().Id;
        readonly Session session;
        readonly Bilingual engine;
        volatile Field current;
        int epoch, generation;
        readonly object wake = new object();
        void RequestInspection()
        {
            if (!Monitor.TryEnter(wake)) return;
            try { Monitor.PulseAll(wake); }
            finally { Monitor.Exit(wake); }
        }
        public Alphabet Target { get; set; }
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
        }

        public void Start()
        {
            if (Enabled) return;
            IntPtr module = GetModuleHandle(null);
            keyboardHandle = SetWindowsHookEx(13, keyboard, module, 0);
            if (Enabled) mouseHandle = SetWindowsHookEx(14, mouse, module, 0);
            if (keyboardHandle == IntPtr.Zero || mouseHandle == IntPtr.Zero)
            {
                var error = new Win32Exception(Marshal.GetLastWin32Error());
                Dispose();
                throw error;
            }
            int id = Interlocked.Increment(ref generation);
            var thread = new Thread(() => Watch(id)) { IsBackground = true, Name = "X-Typing focus" };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }
        public void Reset()
        {
            session.Reset();
            Interlocked.Increment(ref epoch);
            current = null;
            RequestInspection();
        }
        public void Dispose()
        {
            Interlocked.Exchange(ref manual,null);
            Interlocked.Increment(ref generation);
            if (keyboardHandle != IntPtr.Zero) UnhookWindowsHookEx(keyboardHandle);
            if (mouseHandle != IntPtr.Zero) UnhookWindowsHookEx(mouseHandle);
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
        bool IsChat(int pid,string cls)
        {
            if (!cls.StartsWith("Chrome_WidgetWin_",StringComparison.OrdinalIgnoreCase)) return false;
            if (pid != lastPid)
            {
                using (var app = Process.GetProcessById(pid)) lastProcess = app.ProcessName;
                lastPid = pid;
            }
            return IsChatHost(lastProcess,cls);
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
            string font = null;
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
            return new Field { ExcelCell = cell, ExcelEditor = editor, Identity = identity, Window = hwnd, Focus = focus, Font = font, Direct = direct, Terminal = terminal,
                Encoding = Legacy.FontCode(font), Timestamp = Environment.TickCount, Epoch = version };
        }
        void Watch(int id)
        {
            while (Volatile.Read(ref generation) == id)
            {
                int before = Volatile.Read(ref epoch);
                Field next = null;
                try { next = engine.Vietnamese ? Inspect(true) : null; }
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
                lock (wake) Monitor.Wait(wake,65);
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
            for (int i = 0; i < edit.Remove; ++i)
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
        IntPtr HandleMouse(int n, IntPtr message, IntPtr data)
        {
            if (n >= 0 && (message.ToInt32() == 0x201 || message.ToInt32() == 0x204 || message.ToInt32() == 0x207)) Reset();
            if (n >= 0 && message.ToInt32() == 0x202) RequestInspection();
            return CallNextHookEx(IntPtr.Zero, n, message, data);
        }
        int composingEpoch = -1;
        internal static char Separator(int vk,bool shift)
        {
            if (vk == 32) return ' ';
            if (vk == 188 && !shift) return ',';
            if (vk == 190 && !shift) return '.';
            if (vk == 186) return shift ? ':' : ';';
            if (vk == 191 && shift) return '?';
            return vk == 49 && shift ? '!' : '\0';
        }
        static uint UsKey(int vk) => vk == 188 ? ',' : vk == 186 ? ';' : vk == 190 ? '.' : vk == 191 ? '/' : 0u;
        bool ProcessKey(int vk)
        {
            // Shift and Caps Lock neither type nor move the caret.
            if (vk == 0x10 || vk == 0xa0 || vk == 0xa1 || vk == 0x14) return false;
            var requested = Volatile.Read(ref manual);
            if (requested != null && (GetForegroundWindow() != requested.Window || vk == 9 || vk == 13 || vk == 27))
            { CancelDirect(); return false; }
            Field c = current;
            if (c == null || c.Window != GetForegroundWindow()) RequestInspection();
            if (c == null || c.Direct != (requested != null) || !engine.Vietnamese || c.Epoch != Volatile.Read(ref epoch)
                || unchecked((uint)(Environment.TickCount - c.Timestamp)) > 600 ||
                c.Window != GetForegroundWindow())
            { session.Reset(); return false; }
            if (c.Epoch != composingEpoch) { session.Reset(); composingEpoch = c.Epoch; }
            uint thread = GetWindowThreadProcessId(c.Window, out _);
            IntPtr focus = Focus(thread);
            if (focus != c.Focus && c.ExcelCell && !c.Direct && session.Active &&
                IsExcelEditor(ClassOf(c.Window),ClassOf(focus)))
            {
                // UIA may still be polling the grid. Keep only this key's target local.
                RequestInspection();
                c = new Field { Window = c.Window, Focus = focus, Epoch = c.Epoch,
                    Encoding = c.Encoding, Timestamp = c.Timestamp, ExcelEditor = true };
            }
            if (focus != c.Focus || ProtectedEdit(c.Focus)) { Reset(); return false; }
            if ((vk >= 65 && vk <= 90 && !MatchesLayout(vk,MapVirtualKeyEx((uint)vk,2,GetKeyboardLayout(thread)))))
            { session.Reset(); return false; }
            if (vk == 9 || vk == 13 || vk == 27) { if (c.Terminal) session.Reset(); else Reset(); return false; }
            if (Down(17) || Down(18) || Down(91) || Down(92)) { session.Reset(); return false; }
            if (vk == 0x78 && session.Active && !Down(16)) return Emit(session.Toggle(), c);
            if (vk == 8 && !Down(16)) return Emit(session.Backspace(), c);
            if (vk >= 65 && vk <= 90)
            {
                bool upper = Down(16) ^ ((GetKeyState(20) & 1) != 0);
                char key = (char)(upper ? vk : vk + 32);
                var delta = session.Letter(key, Target == Alphabet.Auto ? c.Encoding : Target);
                if (delta == null || (delta.Remove == 0 && delta.Insert == key.ToString())) return false;
                return Emit(delta, c);
            }
            if ((vk >= 48 && vk <= 57 && (!Down(16) || vk == 50)) || (vk == 189 && Down(16)))
            {
                Edit undo = session.Literal();
                // Re-emit the separator after the correction so it cannot arrive first.
                if (undo.Remove == 0 && undo.Insert.Length == 0) return false;
                undo.Insert += vk == 189 ? '_' : Down(16) ? '@' : (char)vk;
                return Emit(undo, c);
            }
            // Commands must reach a terminal exactly as composed.
            char separator = c.Terminal ? '\0' : Separator(vk,Down(16));
            if (separator != '\0' && (UsKey(vk) == 0 || MapVirtualKeyEx((uint)vk,2,GetKeyboardLayout(thread)) == UsKey(vk)))
            {
                Edit fix = session.Commit(separator);
                return fix != null && Emit(fix, c);
            }
            session.End();
            return false;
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
                    if ((Marshal.ReadInt32(data, 8) & 0x10) == 0)
                    {
                        if (ProcessKey(Marshal.ReadInt32(data))) return new IntPtr(1);
                    }
                    else if (Marshal.ReadIntPtr(data, 16).ToInt64() != (long)Own.ToUInt64()) session.Reset();
                }
            }
            catch (Exception) { Reset(); }
            return CallNextHookEx(IntPtr.Zero, n, message, data);
        }
    }
}
