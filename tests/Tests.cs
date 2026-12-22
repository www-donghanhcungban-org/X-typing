using System;
using System.Text;
using System.Windows.Forms;
using System.Drawing;
using System.Linq;

namespace XTyping
{
    static partial class Tests
    {
        static int count, failures;
        static void Eq(object actual, object expected, string label)
        {
            count++;
            if (object.Equals(actual, expected)) return;
            Console.WriteLine("FAIL {0}  expected [{1}] got [{2}]", label, expected, actual);
            failures++;
        }

        static readonly string Samples = @"
            two=tưo Two=Tưo TWO=TƯO tooi=tôi toio=tôi Tooi=Tôi TOOI=TÔI
            chaof=chào oof=ồ xin=xin banj=bạn nguwowif=người nguowif=người nguoifw=người
            tieengs=tiếng tieesng=tiếng tiseeng=tiếng tienges=tiếng vieetj=việt Vieetj=Việt
            dduwowngf=đường duongwwfd=đường dduowngf=đường ddawng=đăng ddawtj=đặt
            coooongs=côống booocs=boóc vooocj=voọc xooong=xoong huow=huơ khuawngs=khuắng khuwaf=khừa
            gif=gì gias=giá giux=giũ giex=giẽ gieengs=giếng giuwx=giữ
            quas=quá quans=quán quocso=quốc quyeets=quyết quyeenf=quyền
            hoaf=hòa hoangf=hoàng thuys=thúy thuowr=thuở thuwowr=thuở THUWOWR=THUỞ thuowngr=thưởng thuwowngr=thưởng duwowis=dưới huowng=hương
            ngayf=ngày moois=mối luyeenj=luyện nguyeenx=nguyễn kieeur=kiểu
            yeeu=yêu thieets=thiết gn=gn chaays=chấy vaof=vào xay=xay xaay=xây
            mawsn=mắn mays=máy gox=gõ goos=gố goof=gồ doofi=dồi noois=nối khoong=không
            ngaan=ngân ddeer=để cuowif=cười cuoocs=cuốc xuaats=xuất nguowxng=ngưỡng
            luowngj=lượng ngoaif=ngoài giuwax=giữa giowf=giờ nhanh=nhanh chuowng=chương
            buoofn=buồn muoons=muốn truowngf=trường baif=bài hieeur=hiểu quyx=quỹ
            toansz=toan hoasf=hòa ddanhs=đánh cos=có hayx=hãy
            tieesp=tiếp tujc=tục hoanf=hoàn thieenj=thiện phaafn=phần meemf=mềm
            tieeng=tiêng nguwaf=ngừa vuownf=vườn w=ư awn=ăn
            hooj=hộ hoox=hỗ trowj=trợ chos=chó lafm=làm baarn=bẩn
            vaf=và caaps=cấp nguowis=ngưới nuowcs=nước thuowng=thương ddieenj=điện
            mua=mua tieenf=tiền vieets=viết truowsc=trước laays=lấy lieenf=liền machj=mạch
            beens=bến ngoaij=ngoại dduwowcj=được xuwr=xử lys=lý vowij=vợi ddooir=đổi
            hocj=học tinhs=tính troiwf=trời mowis=mới ddoif=đòi ddooif=đồi dd=đ aw=ă
            luatja=luật toans=toán thuaanj=thuận quawng=quăng thaays=thấy
            quys=quý quyts=quýt Quynhf=Quỳnh quyjch=quỵch nghieejp=nghiệp chieeuf=chiều bawts=bắt daufa=dầu";

        static string Apply(string old, Edit edit) => old.Substring(0, old.Length - edit.Remove) + edit.Insert;
        static void Engine()
        {
            var b = new Bilingual();
            foreach (string pair in Samples.Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] split = pair.Split('=');
                if (split.Length != 2 || split[1].Length == 0) throw new Exception("Bad fixture: " + pair);
                string raw = split[0];
                Eq(b.Choose(raw), split[1], raw);
                var session = new Session(b);
                string typed = "";
                foreach (char c in raw) typed = Apply(typed, session.Letter(c, Alphabet.Unicode));
                Eq(typed, split[1], "type " + raw);
                foreach (char c in raw)
                {
                    Edit erase = session.Backspace();
                    if (erase != null) typed = Apply(typed, erase);
                }
                Eq(typed, "", "erase " + raw);
            }
            // A finished word that cannot be Vietnamese is repaired.
            foreach (string pair in ("dduocwcj=được khoonggg=không tooii=tôi Tooii=Tôi vieetjt=việt " +
                "nguwowfii=người khoogn=không chaofl=chào truwowngfh=trường").Split(' '))
            {
                string[] split = pair.Split('=');
                Eq(b.Correct(split[0]) ?? b.Choose(split[0]), split[1], "correct " + split[0]);
            }
            // Valid syllables, deliberate escapes, acronyms and short words are kept.
            foreach (string word in "tooi as ban quyts ddawks lawks boss ko vs CAD dduocwCj xyzzy".Split(' '))
                Eq(b.Correct(word), null, "keep " + word);
            b.AutoCorrect = false;
            Eq(b.Correct("dduocwcj"), null, "correction off");
            b.AutoCorrect = true;
            foreach (string pair in "aaa=aa eee=ee ddd=dd ww=w uww=uw uoww=uow huwowng=hương".Split(' '))
            {
                string[] split = pair.Split('=');
                Eq(b.Choose(split[0]), split[1], "escape " + split[0]);
            }
            var es = new Session(b);
            string erased = "";
            foreach (char c in "ass") erased = Apply(erased, es.Letter(c, Alphabet.Unicode));
            Eq(erased, "as", "cancelled tone");
            Eq(erased = Apply(erased, es.Backspace()), "a", "erase keeps the mark cancelled");
            foreach (string word in "fuy zan".Split(' ')) Eq(b.Correct(word), null, "keep " + word);
            Marks(b);
            Eq(b.Repair("xoong boong cos"), "xoong boong có", "repair keeps syllables");
            var cs = new Session(b);
            string text = "";
            foreach (char c in "tooii") text = Apply(text, cs.Letter(c, Alphabet.Unicode));
            text = Apply(text, cs.Commit(' '));
            Eq(text, "tôi ", "commit");
            Eq(text = Apply(text, cs.Backspace()), "tôii", "undo correction");
            Eq(cs.Backspace(), null, "undo only once");
            foreach (char c in "tooi") cs.Letter(c, Alphabet.Unicode);
            Eq(cs.Commit(' '), null, "nothing to correct");
            var vni = new Session(b);
            text = "";
            foreach (char c in "tooii") text = Apply(text, vni.Letter(c, Alphabet.Vni));
            Eq(Apply(text, vni.Commit(',')), Legacy.Encode("tôi", Alphabet.Vni) + ",", "commit legacy");
            Eq(b.Repair("Tooi cos hai teepj, tưo. Xin chaof!"), "Tôi có hai tệp, tưo. Xin chào!", "repair");
            string literal = "tooi@example.com https://test.com/tooi?x=1 tooi.txt CAD_2026 toi123";
            Eq(b.Repair(literal), literal, "protected");
            b.Modern = true;
            Eq(b.Choose("hoaf"), "hoà", "modern");
            Eq(b.Choose("thuys"), "thuý", "modern y");
            var s = new Session(b);
            string shown = "";
            foreach (char c in "two") shown = Apply(shown, s.Letter(c, Alphabet.Unicode));
            Eq(shown, "tưo", "always Vietnamese");
            Eq(shown = Apply(shown, s.Toggle()), "two", "raw keys");
            Eq(shown = Apply(shown, s.Toggle()), "tưo", "back to Vietnamese");
            s.Reset();
            Eq(s.Toggle(), null, "no last word");
            b.SetRules("tooi\nas=á\n");
            Eq(b.Choose("As"), "Á", "rule");
            Eq(b.Choose("tooi"), "tooi", "raw rule");
            try { b.SetRules("ok\nbad?\n"); Eq(true, false, "bad config"); }
            catch (FormatException) { Eq(b.Choose("as"), "á", "atomic rules"); }
        }

        static string Type(Session session, string screen, string keys)
        {
            foreach (char c in keys)
            {
                Edit edit;
                if (c == '\b') edit = session.Backspace() ?? new Edit { Remove = 1, Insert = "" };
                else if (Bilingual.IsLatin(c)) edit = session.Letter(c, Alphabet.Unicode);
                else edit = session.Commit(c) ?? new Edit { Remove = 0, Insert = c.ToString() };
                screen = Apply(screen, edit);
            }
            return screen;
        }
        static void Marks(Bilingual b)
        {
            // A mark key typed last is ordinary Telex, never an English word.
            foreach (string word in Bilingual.Foreign)
                Eq("sfrxjw".IndexOf(word[word.Length - 1]) >= 0 && Telex.Valid(Telex.Compose(word)),false,"listed " + word);
            foreach (string pair in "how=hơ there=thể these=thế here=hể box=bõ lose=lóe".Split(' '))
                Eq(b.Choose(pair.Split('=')[0]), pair.Split('=')[1], "kept Telex " + pair);
            // Foreign words survive typing, and F9 still offers the Vietnamese reading.
            foreach (string word in ("reset Reset RESET test user windows software password case class " +
                "file new office server").Split(' '))
                Eq(Type(new Session(b), "", word + " "), word + " ", "foreign " + word);
            var toggled = new Session(b);
            string screen = Type(toggled, "", "reset");
            Eq(Apply(screen, toggled.Toggle()), "rết", "F9 on a foreign word");
            foreach (string pair in "reets=rết this=thí last=lát list=lít".Split(' '))
            {
                string[] split = pair.Split('=');
                Eq(b.Choose(split[0]), split[1], "still Vietnamese " + split[0]);
            }
            // Not in the list, not a syllable: the keys come back at the separator.
            foreach (string word in "for worldwide Jsonfix".Split(' '))
                Eq(Type(new Session(b), "", word + " "), word + " ", "restore " + word);
            Eq(b.Correct("baloo"), null, "loanword keeps its mark");
            Eq(b.Correct("DDH"), null, "abbreviation");

            foreach (string word in "tiếng Việt đường xoong quá gì khuắng ĐƯỜNG reset".Split(' '))
                Eq(b.Spell(word) == null ? null : b.Choose(b.Spell(word)), word, "spell " + word);

            // Go back over the space and add, change or remove a mark.
            foreach (string[] c in new[] {
                new[] { "chao \bf", "chào" }, new[] { "chaof \bs", "cháo" }, new[] { "chaof \bz", "chao" },
                new[] { "toi ban \b\b\b\b\bo", "tôi" }, new[] { "duong  \b\bwfd", "đường" },
                new[] { "nguoi, \b\bwf", "người" }, new[] { "chao. \b\bf", "chào" },
                new[] { "chaof \b\b", "chà" }, new[] { "tieengs \b\b", "tiến" },
                new[] { "hoaf \bn", "hoàn" }, new[] { "nhieu \b\bfu", "nhièu" },new[] { "an toan \bf", "an toàn" },
                new[] { "tooii \b", "tôii" } })
                Eq(Type(new Session(b), "", c[0]), c[1], "reopen " + c[0].Replace("\b", "<"));
            foreach (string[] c in new[] {
                new[] { "2\bddi", "đi" }, new[] { "cos 1\bddi hocj ", "có đi học " },
                new[] { "zaajy ", "zậy " }, new[] { "kuwng ", "kưng " }, new[] { "dduowfg ", "đườg " },
                new[] { "for \b", "for" }, new[] { "hoafn \b\bz", "hoa" },
                new[] { "hoafn \b\bs", "hóa" },new[] { "chao :D \b\b\b\bf", "chaof" } })
                Eq(Type(new Session(b), "", c[0]), c[1], "review " + c[0].Replace("\b", "<"));
            var rules = new Bilingual();
            rules.SetRules("vn=Việt\nko=không");
            Eq(Type(new Session(rules), "", "vn \bs"), "Viết", "reopened rule word");
            Eq(Type(new Session(rules), "", "ko \bs"), "khống", "reopened rule word ko");
            // VNI and decomposed text use two code units for one letter.
            foreach (var code in new[] { Alphabet.Vni, Alphabet.Decomposed })
            {
                var two = new Session(b);
                string page = "";
                foreach (char key in "chaof as \b\b\bs")
                {
                    Edit edit = key == '\b' ? two.Backspace() ?? new Edit { Remove = 1, Insert = "" }
                        : key == ' ' ? two.Commit(key) ?? new Edit { Insert = " " } : two.Letter(key, code);
                    page = Apply(page, edit);
                }
                Eq(page, Legacy.Encode("cháo", code), "reopen " + code);
            }
            var moved = new Session(b);
            screen = Type(moved, "", "chao ");
            moved.Reset();
            Eq(Type(moved, screen, "\bf"), "chaof", "nothing reopens after the caret moved");
        }

        static void Encodings()
        {
            const string native = "Tiếng Việt đường";
            const string abc = "TiÕng ViÖt ®\u00adêng", vni = "Tieáng Vieät ñöôøng";
            Eq(Legacy.Encode(native, Alphabet.Tcvn), abc, "tcvn encode");
            Eq(Legacy.Encode(native, Alphabet.Vni), vni, "vni encode");
            foreach (string sample in new[] { native, abc, vni, native.Normalize(NormalizationForm.FormD) })
                Eq(Legacy.AutoRead(sample, out _), native, "auto " + sample);
            Eq(Legacy.AutoRead("Tôi dùng Tieáng Vieät, TiÕng ViÖt.", out _), "Tôi dùng Tiếng Việt, Tiếng Việt.", "mixed");
            const string ambiguous = "Hoà bình, khoá cửa, ngoài trời, toán, HOÀN THÀNH.";
            Eq(Legacy.AutoRead(ambiguous, out _), ambiguous, "do not convert real Unicode to VNI");
            Eq(Legacy.AutoRead("ngoài Tieáng Vieät", out _), "ngoài Tiếng Việt", "adjacent VNI");
            Eq(Legacy.Decode("hoà",Alphabet.Vni),"hồ","explicit VNI override");
            Eq(Legacy.FontCode(".VnTimeH"), Alphabet.Tcvn, "ABC font");
            Eq(Legacy.FontCode("VNI-Times"), Alphabet.Vni, "VNI font");
            Eq(Legacy.FontCode("Arial"), Alphabet.Unicode, "Unicode font");
            foreach (char c in string.Concat(Telex.Forms) + "đ")
                foreach (var target in new[] { Alphabet.Tcvn, Alphabet.Vni, Alphabet.Decomposed, Alphabet.Unicode })
                {
                    string lower = c.ToString(), upper = lower.ToUpperInvariant();
                    Eq(Legacy.Decode(Legacy.Encode(lower,target),target),lower,"lower " + target);
                    Eq(Legacy.Decode(Legacy.Encode(upper,target),target,true),upper,"upper " + target);
                }
        }

        static void Suggestions()
        {
            var b = new Bilingual();
            Eq(b.Suggest("tu").Vi.Contains("tư"),true,"Vietnamese alternative");
            Eq(b.Suggest("ban").Vi.Contains("bạn"),true,"ban");
            Eq(b.Suggest("má").Vi.Contains("mã"),true,"ma");
            var extra = new Choices();
            extra.Vi.Add("chào");
            Eq(b.Suggest("chao",extra).Vi.Contains("chào"),true,"additional Vietnamese dictionary");
            Eq(WindowsSpelling.Candidates("abc123").Vi.Count,0,"proofing skips numbers");
            Eq(b.Suggest("tiếng").Vi.Contains("tiếng"),false,"no duplicate");
            Eq(b.Suggest("tieengs").Vi.First(),"tiếng","telex");
            Eq(b.Suggest("abc123").Vi.Count,0,"digits");
            Eq(WindowsInput.Accept(true,false,true),false,"password");
            Eq(WindowsInput.Accept(false,true,true),false,"readonly");
            Eq(WindowsInput.Accept(false,false,false),false,"non-editor");
            Eq(WindowsInput.StructureSize,IntPtr.Size == 8 ? 40 : 28,"Win32 input size");
        }
        static void Compatibility()
        {
            Eq(WindowsInput.Separator(32,false),' ',"space");
            Eq(WindowsInput.Separator(188,true),'\0',"less-than");
            Eq(WindowsInput.Separator(49,false),'\0',"digit one");
            Eq(WindowsInput.Separator(49,true),'!',"exclamation");
            Eq(WindowsInput.IsTerminal("CASCADIA_HOSTING_WINDOW_CLASS"),true,"Windows Terminal");
            Eq(WindowsInput.IsTerminal("ConsoleWindowClass"),true,"cmd");
            Eq(WindowsInput.IsTerminal("Chrome_WidgetWin_1"),false,"Electron");
            Eq(WindowsInput.CanType(false,false,true,false,false,true,false,false),true,"custom writable chat");
            Eq(WindowsInput.CanType(false,false,true,false,false,false,false,false),false,"non editor");
            Eq(WindowsInput.CanType(false,false,false,false,false,false,false,true),true,"explicit custom field");
            Eq(WindowsInput.CanType(false,true,true,false,true,false,true,false),true,"terminal automatic");
            Eq(WindowsInput.CanType(false,true,false,false,false,false,true,false),true,"terminal without edit control");
            Eq(WindowsInput.IsChatHost("Zalo","Chrome_WidgetWin_1"),true,"Zalo desktop");
            Eq(WindowsInput.IsChatHost("chrome","Chrome_WidgetWin_1"),false,"browser excluded");
            Eq(WindowsInput.IsChatHost("Zalo","Edit"),false,"native field uses normal checks");
            Eq(WindowsInput.CanType(false,true,true,false,true,false,true,true),true,"terminal explicit");
            Eq(WindowsInput.CanType(false,true,true,true,false,false,false,true),false,"readonly");
            foreach (bool direct in new[]{true,false})
                foreach (bool terminal in new[]{true,false})
                    Eq(WindowsInput.CanType(true,false,true,true,true,true,terminal,direct),false,"password");
            for (int i = 65; i <= 90; i++)
            {
                Eq(WindowsInput.MatchesLayout(i,(uint)i),true,"Latin layout");
                Eq(WindowsInput.MatchesLayout(i,0x410),false,"other script");
            }
        }
        static void Interface()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string testKey = @"Software\XTypingTest-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var first = new MainWindow(true,false,testKey))
                {
                    Eq(first.Pad.Feed('a'),true,"first run is Vietnamese");
                    first.ToggleVietnamese();
                }
                using (var restored = new MainWindow(true,true,testKey))
                {
                    Eq(restored.Pad.Feed('a'),false,"restore off before hidden startup");
                    restored.ToggleVietnamese();
                }
                using (var reopened = new MainWindow(true,false,testKey))
                    Eq(reopened.Pad.Feed('a'),true,"restore on");
            }
            finally { Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(testKey,false); }
            using (var hidden = new MainWindow(testing:true,startHidden:true))
            {
                int starts = 0, visible = 0;
                hidden.VisibleChanged += (s,e) => { if (hidden.Visible) visible++; };
                hidden.Started += () =>
                {
                    starts++;
                    Eq(visible,0,"tray startup never shows main window");
                    Eq(hidden.IsHandleCreated,true,"hidden window ready for hotkeys");
                    hidden.RestoreWindow();
                    Eq(hidden.Visible,true,"first restore from hidden startup");
                    hidden.BeginInvoke(new Action(hidden.ExitCompletely));
                };
                Application.Run(hidden);
                Eq(starts,1,"restore does not start services twice");
            }
            using (var ui = new MainWindow(true))
            {
                ui.ShowInTaskbar = false;
                ui.Opacity = 0;
                ui.Show();
                Eq(ui.Pad.Feed('a'),true,"default Vietnamese");
                ui.Pad.Clear();
                Eq(ui.Pad.LocalToggle(),true,"local Ctrl+Space handler");
                Eq(ui.Pad.Feed('s'),false,"off passes keys through");
                Eq(ui.Pad.LocalToggle(),true,"local Ctrl+Space handler");
                ui.Pad.Clear();
                ui.ShowQuickEntry();
                var quick = Application.OpenForms.Cast<Form>().Single(f => f.Text.Contains("Gõ nhanh"));
                var input = quick.Controls.OfType<Panel>().SelectMany(card => card.Controls.OfType<Editor>()).Single();
                foreach (char key in "Tieengs Vieetj tooii ")
                    if (!input.Feed(key)) input.SelectedText = key.ToString();
                Eq(input.Text,"Tiếng Việt tôi ","quick input");
                quick.Close();
                var proofing = System.Threading.Tasks.Task.Run(() => WindowsSpelling.Candidates("computor"));
                if (proofing.Wait(3000))
                    Console.WriteLine("Optional Windows proofing: {0} suggested spellings.",proofing.Result.Vi.Count);
                Editor box = ui.Pad;
                box.CreateControl();
                box.Text = "xin chao ban";
                box.Select(8, 0);
                Eq(box.Feed('f'),true,"tone on a clicked word");
                Eq(box.Text,"xin chào ban","clicked word");
                box.Select(box.TextLength, 0);
                Eq(box.Feed('j'),true,"tone on the last word");
                Eq(box.Text,"xin chào bạn","last word");
                box.Clear();
                foreach (string address in new[] { "an@gas.vn", "lan@nas.vn", "to@too" })
                {
                    box.Clear();
                    foreach (char c in address)
                        if (!box.Feed(c)) box.SelectedText = c.ToString();
                    Eq(box.Text,address,"address " + address);
                }
                box.Clear();
                foreach (char c in "Tooi cos hai teepj, xin chaof!")
                    if (!box.Feed(c)) box.SelectedText = c.ToString();
                Eq(box.Text,"Tôi có hai tệp, xin chào!","editor");
                box.Text = "tưo, tưo. ban";
                var found = Hit.InEditor(box,6);
                Eq(found.Word,"tưo","hover word");
                using (var popup = new WordPopup { Opacity = 0 })
                {
                    bool picked = false;
                    popup.Present(found,new Bilingual().Suggest(found.Word),
                        word => { picked = found.Replace(word); popup.Hide(); },popup.Hide);
                    var options = popup.Controls.OfType<Button>().ToArray();
                    Eq(options.Any(button => button.Text == "tư"),true,"vi button");
                    options.Single(button => button.Text == "tư").PerformClick();
                    Eq(picked,true,"click suggestion");
                }
                Eq(box.Text,"tưo, tư. ban","replace second only");
                Eq(box.CanUndo,true,"suggestion undo");
                box.Undo();
                Eq(box.Text,"tưo, tưo. ban","undo result");
                box.Select(0,0);
                var stale = Hit.InEditor(box,2);
                Eq(stale != null,true,"available after undo");
                box.AppendText("!");
                Eq(stale?.Replace("tư"),false,"stale");
                Eq(Hit.InEditor(box,3),null,"punctuation");
                box.Text = "Tôi có hai tệp. Xin chào!";
                ui.Navigate(1);
                ui.Source.Text = "Tieáng Vieät / TiÕng ViÖt";
                Eq(ui.Output.Text,"Tiếng Việt / Tiếng Việt","live converter");
                for (int p = 0; p < 3; p++)
                {
                    ui.Navigate(p);
                    using (var bmp = new Bitmap(ui.Width,ui.Height))
                    {
                        ui.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));
                        bmp.Save("dist/screen" + p + ".png",System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                string retained = box.Text;
                ui.Close();
                Eq(ui.Visible,false,"hide on close");
                Eq(ui.IsDisposed,false,"background remains alive");
                ui.RestoreWindow();
                Eq(ui.Visible,true,"restore from tray");
                Eq(box.Text,retained,"preserve draft");
                ui.ExitCompletely();
                Eq(ui.IsDisposed,true,"explicit exit disposes window");
            }
        }
        [STAThread]
        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            if (args.Length == 2 && args[0] == "Corpus") { Corpus(args[1]); return 0; }
            Eq(MainWindow.ShouldHide(CloseReason.WindowsShutDown,true,false),false,"allow Windows shutdown");
            Eq(MainWindow.ShouldHide(CloseReason.ApplicationExitCall,true,false),false,"allow application exit");
            Eq(MainWindow.ShouldHide(CloseReason.UserClosing,false,false),false,"background disabled");
            if (args.Length == 1 && args[0] == "BrowserFields") return BrowserFields();
            if (args.Length == 1 && args[0] == "LiveFields")
            {
                using (var log = new System.IO.StreamWriter("dist/fields.log",false) { AutoFlush = true })
                {
                    Console.SetOut(log);
                    return LiveFields();
                }
            }
            FieldRules();
            Engine();
            Encodings();
            Suggestions();
            Compatibility();
            UpdateTests.Run((value,label) => Eq(value,true,label));
            if (args.Length > 0 && (args[0] == "All" || args[0] == "UI")) Interface();
            Console.WriteLine($"{count - failures}/{count} passed");
            return failures == 0 ? 0 : 1;
        }
    }
}
