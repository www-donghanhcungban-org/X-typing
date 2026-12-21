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
            public bool Direct, Terminal;
        }
        readonly Callback keyboard, mouse;
        IntPtr keyboardHandle, mouseHandle;
        readonly int ownId = Process.GetCurrentProcess().Id;
        readonly Session session;
        readonly Bilingual engine;
        volatile Field current;
        int epoch, generation;
        public Alphabet Target { get; set; }
        public bool Enabled => keyboardHandle != IntPtr.Zero;
        public bool Paused { get; set; }
        public string Status
        {
            get
            {
                Field c = current;
                if (!Enabled) return "Chỉ gõ trong X-Typing";
                if (Paused) return "Đang tạm dừng";
                if (c == null) return "Chờ ô nhập • Ctrl+Alt+F8 để bật gõ trực tiếp";
                if (c.Terminal) return "Terminal • Tự động Việt / Anh";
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
        static bool ProtectedEdit(IntPtr focus)
        {
            if (focus == IntPtr.Zero) return false;
            string cls = ClassOf(focus);
            if (!cls.Equals("Edit",StringComparison.OrdinalIgnoreCase) &&
                !cls.StartsWith("RichEdit",StringComparison.OrdinalIgnoreCase) &&
                !cls.StartsWith("WindowsForms10.EDIT",StringComparison.OrdinalIgnoreCase)) return false;
            return (GetWindowLong(focus,-16) & (0x20 | 0x800)) != 0;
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
            if (focus == IntPtr.Zero && !direct && !terminal && !chat) return null;
            var element = AutomationElement.FocusedElement;
            if (element == null && !direct && !terminal && !chat) return null;
            bool focused = element != null && element.Current.HasKeyboardFocus;
            bool password = element != null && element.Current.IsPassword;
            if (password) return null;
            var type = element?.Current.ControlType;
            object value = null;
            bool hasValue = element != null && element.TryGetCurrentPattern(ValuePattern.Pattern,out value);
            bool readOnly = hasValue && ((ValuePattern)value).Current.IsReadOnly;
            bool textValue = hasValue && !readOnly && (type == ControlType.Custom ||
                type == ControlType.Pane || type == ControlType.Text || type == ControlType.ComboBox);
            if (!CanType(password,readOnly,focused,type == ControlType.Edit,
                type == ControlType.Document,textValue,terminal,direct || chat)) return null;
            string font = null;
            // Font support is optional; a missing TextPattern must not disable input.
            if (!direct && !terminal && element != null)
            {
                try
                {
                    if (element.TryGetCurrentPattern(TextPattern.Pattern,out object pattern))
                    {
                        var ranges = ((TextPattern)pattern).GetSelection();
                        if (ranges.Length > 1) return null;
                        if (ranges.Length == 1) font = ranges[0].GetAttributeValue(TextPattern.FontNameAttribute) as string;
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException || ex is COMException || ex is NotSupportedException)
                { font = null; }
            }
            if (hwnd != GetForegroundWindow() || focus != Focus(thread) || (!direct && !terminal && !chat && !element.Current.HasKeyboardFocus)) return null;
            return new Field { Window = hwnd, Focus = focus, Font = font, Direct = direct, Terminal = terminal,
                Encoding = Legacy.FontCode(font), Timestamp = Environment.TickCount, Epoch = version };
        }
        void Watch(int id)
        {
            while (Volatile.Read(ref generation) == id)
            {
                Field next = null;
                try { next = Inspect(true); }
                catch (Exception) { /* Provider closed, unsupported, or denied. Pass through. */ }
                if (Volatile.Read(ref generation) != id) return;
                Field old = current;
                if (old != null && (next == null || old.Window != next.Window || old.Focus != next.Focus))
                {
                    int nextEpoch = Interlocked.Increment(ref epoch);
                    if (next != null) next.Epoch = nextEpoch;
                }
                current = next;
                Thread.Sleep(65);
            }
        }

        static bool Down(int key) => GetAsyncKeyState(key) < 0;
        static Input Key(ushort vk, ushort scan, uint flags) => new Input
        {
            Type = 1, Data = new Body { Key = new KeyInput { Key = vk, Scan = scan, Flags = flags } }
        };
        internal static int StructureSize => Marshal.SizeOf(typeof(Input));
        bool Emit(Edit edit, Field c)
        {
            if (edit == null) return false;
            var input = new List<Input>();
            for (int i = 0; i < edit.Remove; ++i)
            {
                input.Add(Key(8, 0, 0)); input.Add(Key(8, 0, 2));
            }
            foreach (char ch in edit.Insert)
            {
                input.Add(Key(0, ch, 4)); input.Add(Key(0, ch, 6));
            }
            if (c.Window != GetForegroundWindow() || c.Epoch != Volatile.Read(ref epoch) ||
                Focus(GetWindowThreadProcessId(c.Window,out _)) != c.Focus || ProtectedEdit(c.Focus)) { Reset(); return false; }
            if (input.Count == 0) return true;
            uint sent = SendInput((uint)input.Count, input.ToArray(), StructureSize);
            if (sent != input.Count) Reset();
            return sent != 0;
        }
        IntPtr HandleMouse(int n, IntPtr message, IntPtr data)
        {
            if (n >= 0 && (message.ToInt32() == 0x201 || message.ToInt32() == 0x204 || message.ToInt32() == 0x207)) Reset();
            return CallNextHookEx(IntPtr.Zero, n, message, data);
        }
        int composingEpoch = -1;
        bool ProcessKey(int vk)
        {
            if (vk == 0x10 || vk == 0xa0 || vk == 0xa1) return false;
            var requested = Volatile.Read(ref manual);
            if (requested != null && (GetForegroundWindow() != requested.Window || vk == 9 || vk == 13 || vk == 27))
            { CancelDirect(); return false; }
            Field c = current;
            if (c == null || c.Direct != (requested != null) || Paused || engine.Mode == Mode.Literal || c.Epoch != Volatile.Read(ref epoch)
                || unchecked((uint)(Environment.TickCount - c.Timestamp)) > 600 ||
                c.Window != GetForegroundWindow())
            { session.Reset(); return false; }
            if (c.Epoch != composingEpoch) { session.Reset(); composingEpoch = c.Epoch; }
            uint thread = GetWindowThreadProcessId(c.Window, out _);
            if (Focus(thread) != c.Focus || ProtectedEdit(c.Focus) ||
                (vk >= 65 && vk <= 90 && !MatchesLayout(vk,MapVirtualKeyEx((uint)vk,2,GetKeyboardLayout(thread)))))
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
            session.End(vk == 32);
            return false;
        }
        IntPtr HandleKey(int n, IntPtr message, IntPtr data)
        {
            try
            {
                if (n >= 0 && (message.ToInt32() == 0x100 || message.ToInt32() == 0x104)
                    && (Marshal.ReadInt32(data, 8) & 0x10) == 0 && ProcessKey(Marshal.ReadInt32(data)))
                    return new IntPtr(1);
            }
            catch (Exception) { Reset(); }
            return CallNextHookEx(IntPtr.Zero, n, message, data);
        }
    }
}
