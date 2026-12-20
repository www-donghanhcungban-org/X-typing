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
    // An opt-in, session-only input method. No network, clipboard or file access.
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
                if (c == null) return "Đang chờ ô soạn thảo phù hợp";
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
        Field Inspect()
        {
            int version = Volatile.Read(ref epoch);
            IntPtr hwnd = GetForegroundWindow();
            uint thread = GetWindowThreadProcessId(hwnd, out int pid);
            if (hwnd == IntPtr.Zero || pid == ownId || thread == 0) return null;
            IntPtr focus = Focus(thread);
            if (focus == IntPtr.Zero) return null;
            var element = AutomationElement.FocusedElement;
            if (element == null || !element.Current.HasKeyboardFocus ||
                !Equals(element.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty, true), false))
                return null;
            var type = element.Current.ControlType;
            bool editor = type == ControlType.Edit || type == ControlType.Document;
            bool readOnly = element.TryGetCurrentPattern(ValuePattern.Pattern, out object value) &&
                            ((ValuePattern)value).Current.IsReadOnly;
            if (!Accept(element.Current.IsPassword, readOnly, editor)) return null;
            string font = null;
            if (element.TryGetCurrentPattern(TextPattern.Pattern, out object pattern))
            {
                var ranges = ((TextPattern)pattern).GetSelection();
                if (ranges.Length > 1) return null;
                if (ranges.Length == 1) font = ranges[0].GetAttributeValue(TextPattern.FontNameAttribute) as string;
            }
            if (hwnd != GetForegroundWindow() || focus != Focus(thread) || !element.Current.HasKeyboardFocus) return null;
            return new Field { Window = hwnd, Focus = focus, Font = font,
                Encoding = Legacy.FontCode(font), Timestamp = Environment.TickCount, Epoch = version };
        }
        void Watch(int id)
        {
            while (Volatile.Read(ref generation) == id)
            {
                Field next = null;
                try { next = Inspect(); }
                catch (Exception) { /* Provider closed, unsupported, or denied. Pass through. */ }
                if (Volatile.Read(ref generation) != id) return;
                Field old = current;
                if (old != null && (next == null || old.Window != next.Window || old.Focus != next.Focus))
                {
                    int nextEpoch = Interlocked.Increment(ref epoch);
                    if (next != null) next.Epoch = nextEpoch;
                }
                current = next;
                Thread.Sleep(120);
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
            if (c.Window != GetForegroundWindow() || c.Epoch != Volatile.Read(ref epoch)) { Reset(); return false; }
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
            Field c = current;
            if (c == null || Paused || engine.Mode == Mode.Literal || c.Epoch != Volatile.Read(ref epoch)
                || unchecked((uint)(Environment.TickCount - c.Timestamp)) > 600 ||
                c.Window != GetForegroundWindow())
            { session.Reset(); return false; }
            if (c.Epoch != composingEpoch) { session.Reset(); composingEpoch = c.Epoch; }
            uint thread = GetWindowThreadProcessId(c.Window, out _);
            if (Focus(thread) != c.Focus || (GetKeyboardLayout(thread).ToInt64() & 0xffff) != 0x0409)
            { session.Reset(); return false; }
            if (Down(17) || Down(18) || Down(91) || Down(92) || vk == 9 || vk == 13 || vk == 27)
            { Reset(); return false; }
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
