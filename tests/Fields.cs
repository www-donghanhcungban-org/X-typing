using System.Linq;
using System;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

namespace XTyping
{
    internal sealed partial class WindowsInput
    {
        // Test assembly only. No system hooks: inspect our own disposable form.
        internal WindowsInput() : this(new Bilingual { Mode = Mode.Vietnamese })
        {
            ownId = -1;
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
        internal bool ProbeBrowser() => Inspect(true) != null;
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
            var language = new Bilingual { Mode = Mode.Literal };
            using (var input = new WindowsInput(language))
            {
                Eq(input.CanRequestDirect,false,"English cannot request direct input");
                Eq(input.ToggleDirect(),false,"English ignores direct input hotkey");
                input.Paused = true;
                language.Mode = Mode.Vietnamese;
                Eq(input.CanRequestDirect,false,"paused input cannot request direct typing");
                input.Paused = false;
                Eq(input.CanRequestDirect,true,"Vietnamese accepts direct shortcut");
            }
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
