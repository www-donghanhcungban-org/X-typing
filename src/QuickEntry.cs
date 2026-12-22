using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace XTyping
{
    internal sealed partial class MainWindow
    {
        const int DirectId = 0x5421, QuickId = 0x5422, LanguageId = 0x5423;
        Editor quickEditor;
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window,int id);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        IntPtr hotkeyWindow;
        Form quick;
        void BindEditor(Editor editor)
        {
            editor.LocalToggle = () =>
            {
                // While the system hook is on, the global hotkey does the switching.
                if (windows.Enabled) return false;
                ToggleVietnamese();
                return true;
            };
        }
        void BindKeys()
        {
            hotkeyWindow = Handle;
            bool direct = RegisterHotKey(Handle,DirectId,0x4003,(uint)Keys.F8);
            bool compose = RegisterHotKey(Handle,QuickId,0x4003,(uint)Keys.F7);
            bool language = RegisterHotKey(Handle,LanguageId,0x4002,(uint)Keys.Space);
            if (!direct || !compose || !language)
                notice.Text = "Phím tắt đang bận: " + (!direct ? "Ctrl+Alt+F8 " : "") + (!compose ? "Ctrl+Alt+F7 " : "") + (!language ? "Ctrl+Space" : "");
        }
        void UnbindKeys()
        {
            if (hotkeyWindow == IntPtr.Zero) return;
            UnregisterHotKey(hotkeyWindow,LanguageId);
            UnregisterHotKey(hotkeyWindow,DirectId);
            UnregisterHotKey(hotkeyWindow,QuickId);
            hotkeyWindow = IntPtr.Zero;
            quick?.Close();
        }
        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x312 && windows != null && windows.Enabled)
            {
                if (message.WParam.ToInt32() == LanguageId) { ToggleVietnamese(); return; }
                if (message.WParam.ToInt32() == DirectId)
                {
                    if (!engine.Vietnamese)
                    {
                        tray?.ShowBalloonTip(2500,"X-Typing",
                            "Tiếng Việt đang tắt. Nhấn Ctrl+Space để bật, rồi nhấn Ctrl+Alt+F8.",ToolTipIcon.Info);
                        return;
                    }
                    bool requested = windows.ToggleDirect();
                    tray?.ShowBalloonTip(2200,"X-Typing",requested ?
                        "Đã yêu cầu gõ trực tiếp. Enter, Tab hoặc Esc để kết thúc. Không dùng khi nhập mật khẩu." :
                        "Đã tắt gõ trực tiếp. Ctrl+Alt+F7 mở ô gõ nhanh.",ToolTipIcon.Info);
                    return;
                }
                if (message.WParam.ToInt32() == QuickId) { ShowQuickEntry(); return; }
            }
            base.WndProc(ref message);
        }
        internal void ShowQuickEntry()
        {
            if (quick != null) { quick.Activate(); return; }
            var previous = GetForegroundWindow();
            windows.Reset();
            Dismiss();
            var form = new Form { Text = "X-Typing  •  Gõ nhanh", Icon = Icon,
                MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                BackColor = Fog, StartPosition = FormStartPosition.CenterScreen,
                ClientSize = new Size(590,225), TopMost = true, FormBorderStyle = FormBorderStyle.FixedDialog,
                AutoScaleDimensions = new SizeF(96,96), AutoScaleMode = AutoScaleMode.Dpi };
            quick = form;
            var hint = TextAt(form,"Nhập nội dung rồi sao chép. Dán bằng Ctrl+V hoặc Ctrl+Shift+V trong Terminal.",16,8,560,36,10,Ink);
            var edit = Card(form,new Editor(engine) { Code = Alphabet.Unicode },"Gõ nhanh Unicode",16,53,558,98);
            BindEditor(edit);
            quickEditor = edit;
            var copy = ActionAt(form,"Sao chép và quay lại",16,167,220,() =>
            {
                if (edit.TextLength == 0) { edit.Focus(); return; }
                try { Clipboard.SetText(edit.Text,TextDataFormat.UnicodeText); }
                catch (ExternalException) { hint.Text = "Clipboard đang bận. Hãy thử sao chép lại."; return; }
                form.Close();
                if (previous != IntPtr.Zero) SetForegroundWindow(previous);
            },true);
            var cancel = ActionAt(form,"Hủy",252,167,100,form.Close);
            form.CancelButton = cancel;
            form.KeyPreview = true;
            form.KeyDown += (s,e) =>
            {
                if (e.KeyData == (Keys.Control | Keys.Enter))
                { e.SuppressKeyPress = true; copy.PerformClick(); }
            };
            TextAt(form,"Ctrl+Enter để sao chép",373,168,204,39,10,Soft);
            form.FormClosed += (s,e) => { quickEditor = null; quick = null; windows.Reset(); };
            if (testing) form.Opacity = 0;
            else form.Shown += (s,e) => { form.Activate(); edit.Focus(); };
            form.Show();
        }
    }
}
