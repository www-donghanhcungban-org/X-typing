using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Automation;

namespace XTyping
{
    static partial class Tests
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr window);
        static int LiveWeb(string browser)
        {
            var path = Path.GetFullPath("dist/browser-" + Guid.NewGuid().ToString("N"));
            var uri = new Uri(Path.GetFullPath("tests/web-chat.html")).AbsoluteUri;
            using (var app = Process.Start(browser,"--user-data-dir=\"" + path +
                "\" --no-first-run --no-default-browser-check --disable-sync --app=\"" + uri + "\""))
            using (var adapter = new WindowsInput { AcceptSimulated = true })
            try
            {
                IntPtr window = IntPtr.Zero;
                for (int i = 0; i < 100; i++)
                {
                    Thread.Sleep(100);
                    app.Refresh();
                    if (i == 25 && app.MainWindowHandle != IntPtr.Zero &&
                        app.MainWindowTitle.StartsWith("X-Typing field tests",StringComparison.Ordinal))
                    {
                        SetForegroundWindow(app.MainWindowHandle);
                        var input = AutomationElement.FromHandle(app.MainWindowHandle).FindFirst(TreeScope.Descendants,
                            new PropertyCondition(AutomationElement.NameProperty,"XT input"));
                        if (input != null && input.Current.IsKeyboardFocusable) input.SetFocus();
                    }
                    window = adapter.Foreground(app.Id);
                    if (window != IntPtr.Zero && window == adapter.BrowserFixture()) break;
                }
                bool Safe()
                {
                    bool safe = window != IntPtr.Zero && adapter.Foreground(app.Id) == window && adapter.BrowserFixture() == window;
                    if (!safe) Console.WriteLine("Lost test window: " + WindowsInput.Intruder() + ", fixture PID " + app.Id + " handle " + app.MainWindowHandle);
                    return safe;
                }
                if (!Safe() || WindowsInput.CapsLock()) { Console.WriteLine("Fixture not focused or Caps Lock on: " + WindowsInput.Intruder()); return 2; }
                adapter.Start();
                Thread.Sleep(800);
                foreach (string name in new[] { "input","search","combo","textarea","chat","rich","plain","password","locked","select" })
                {
                    if (!Safe() || AutomationElement.FocusedElement?.Current.Name != "XT " + name)
                    { Console.WriteLine("Focus lost before " + name); return 2; }
                    bool edit = name != "password" && name != "locked" && name != "select";
                    if (!edit) Eq(adapter.Ready,false,name + " protected");
                    if (edit)
                    {
                        foreach (char key in "tooi gox tieengs vieetj webchat zalo")
                        {
                            if (!Safe() || !WindowsInput.Tap(window,char.ToUpperInvariant(key),false)) return 2;
                            Thread.Sleep(16);
                        }
                        Thread.Sleep(300);
                        if (!Safe()) return 2;
                        app.Refresh();
                        string value = app.MainWindowTitle;
                        bool ok = value.StartsWith("X-Typing field tests tôi gõ tiếng việt webchat zalo",StringComparison.OrdinalIgnoreCase);
                        Console.WriteLine("{0} verified={1}",name,ok);
                        Eq(ok,true,name);
                    }
                    if (name == "select") break;
                    if (!Safe() || !WindowsInput.Tap(window,9,false)) return 2;
                    Thread.Sleep(name == "plain" || !edit ? 450 : 60);
                }
                return failures == 0 ? 0 : 1;
            }
            finally
            {
                if (!app.HasExited && app.CloseMainWindow() && app.WaitForExit(5000) && Directory.Exists(path))
                    try { Directory.Delete(path,true); } catch (IOException) { Console.WriteLine("Left " + path); }
            }
        }
    }
}
