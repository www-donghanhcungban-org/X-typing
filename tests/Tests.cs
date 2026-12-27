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
            cuuws=cứu cuusw=cứu huuwx=hữu guiwr=gửi nguirw=ngửi muuw=mưu uuw=ưu cuuwf=cừu luuwj=lựu tuuwr=tửu uiw=ưi
            nguwoif=người dduwocj=được thuwong=thương truwocs=trước nuwocs=nước ruwouj=rượu
            var=vả vaats=vất trans=trán quest=quét hasn=hán mono=môn ups=úp VAR=VAR UPS=UPS giee=giê loengr=loẻng oecs=oéc
            two=two Two=Two TWO=TWO tooi=tôi toio=tôi Tooi=Tôi TOOI=TÔI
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
                    if (typed.Length > 0) typed = Apply(typed, erase ?? new Edit { Remove = 1, Insert = "" });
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
            foreach (string word in "tooi as ban quyts ddawks lawks ko vs CAD dduocwCj xyzzy ass".Split(' '))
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
            Eq(es.Backspace(), null, "one letter is left to the application");
            Eq(Apply("a", es.Letter('n', Alphabet.Unicode)), "an", "erase keeps the mark cancelled");
            foreach (string word in "fuy zan".Split(' ')) Eq(b.Correct(word), null, "keep " + word);
            Marks(b);
            Agents();
            Proof();
            Privacy();
            Eq(b.Repair("xoong boong cos"), "xoong boong có", "repair keeps syllables");
            var cs = new Session(b);
            string text = "";
            foreach (char c in "tooii") text = Apply(text, cs.Letter(c, Alphabet.Unicode));
            text = Apply(text, cs.Commit(' '));
            Eq(text, "tôi ", "commit");
            Eq(text = Apply(text, cs.Backspace()), "tôii", "undo correction");
            Eq(cs.Backspace(), null, "undo only once");
            // Backspace takes the last letter on screen, with its marks.
            foreach (string[] c in new[] {
                new[] { "tieengs\b", "tiến" }, new[] { "tieengs\b\b\bem", "tiem" }, new[] { "hoaf\b", "hò" }, new[] { "as\bo", "o" },
                new[] { "nguwowif\b", "ngườ" }, new[] { "nguwowif\bis", "ngưới" }, new[] { "dduwowngf\b\bcj", "được" },
                new[] { "google\b\ble ", "google " }, new[] { "boxes\b\b\bys ", "boys " }, new[] { "provisioning\b\b\b", "provision" },
                new[] { "resets\b\b", "rese" }, new[] { "schoox\bool ", "school " } })
                Eq(Type(new Session(b), "", c[0]), c[1], "erase " + c[0].Replace("\b", "<"));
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
            foreach (char c in "huow") shown = Apply(shown, s.Letter(c, Alphabet.Unicode));
            Eq(shown, "huơ", "Vietnamese by default");
            Eq(shown = Apply(shown, s.Toggle()), "huow", "raw keys");
            Eq(shown = Apply(shown, s.Toggle()), "huơ", "back to Vietnamese");
            s.Reset();
            Eq(s.Toggle(), null, "no last word");
            b.SetRules("tooi\nas=á\n");
            Eq(b.Choose("As"), "Á", "rule");
            Eq(b.Choose("tooi"), "tooi", "raw rule");
            try { b.SetRules("ok\nbad?\n"); Eq(true, false, "bad config"); }
            catch (FormatException) { Eq(b.Choose("as"), "á", "atomic rules"); }
        }

        // Not Vietnamese and not a repairable slip: back to what was typed.
        static void English(Bilingual b)
        {
            foreach (string word in new[] { "web", "Web", "WEB", "webchat", "website", "webapp", "webmail", "webhook", "zalo", "Zalo" })
            {
                Eq(Type(new Session(b), "", word),word,"live " + word);
                Eq(Type(new Session(b), "", word + " "),word + " ","commit " + word);
            }
            foreach (string word in ("google facebook school book good look tool available many music back time mail " +
                "technology business process lesson boss coffee committee tomorrow different effort office issue " +
                "ghana boston asus meters charts days best bates tanya mafia rolex Google GOOGLE JavaScript USB ISO DVD HTML JQuery zoom www doesn kool tweeting").Split(' '))
                Eq(Type(new Session(b), "", word + " "), word + " ", "English " + word);
            // Deliberate cancelling still gives the word it was meant to give.
            foreach (string pair in "tesst=test fasst=fast lessson=lesson hass=has thiss=this forr=for boxx=box neww=new ass=as".Split(' '))
                Eq(Type(new Session(b), "", pair.Split('=')[0] + " "), pair.Split('=')[1] + " ", "cancelled " + pair);
            // Vietnamese that is not a plain syllable is not English either.
            foreach (string pair in ("rooti=rôti aloo=alô bets=bét baloo=balô ootoo=ôtô kroong=krông HDDQT=HĐQT QDD=QĐ hdd=hđ hddd=hdd aa=â aw=ă bieet=biết " +
                "dduowc=được leeen=lên dddang=đang dddeens=đến thuwwong=thương hocjj=học thuwwowng=thương chaoff=chào tieengss=tiếng dduowfg=đường DDUWOWFG=ĐƯỜNG ngieepj=nghiệp nghanhf=ngành cees=kế trieenx=triển chooir=chổi nhuwngr=những khoong=không zaajy=zậy kuwng=kưng kiloomets=kilômét Gieesu=Giêsu Rooma=Rôma howng=hơng ahf=àh uwhf=ừh dzoo=dzô eengx=ễng").Split(' '))
                Eq(Type(new Session(b), "", pair.Split('=')[0] + " "), pair.Split('=')[1] + " ", "Vietnamese " + pair);
            foreach (string word in "píc thíng lơng kíng bêc cong".Normalize().Split(' '))
                Eq(Telex.Valid(word), word == "cong", "rhyme " + word);
            Eq(Type(new Session(b), "", "thees kyr XIX, phaanf IX. moot hoop toot "), "thế kỷ XIX, phần IX. một hộp tốt ", "numerals and hidden words");
            // Names are left alone; the same letters in small ones are a misspelling.
            Eq(Type(new Session(b), "", "anh Hieeur "), "anh Hiểu ", "a name");
            // A word that means something is never replaced, however rare it is.
            foreach (string word in Bilingual.Known)
            {
                string fix = b.Correct(KeysFor(word));
                if (fix != null && fix != KeysFor(word)) Eq(fix, word, "a real word");
            }
            // The keyboard hook waits for this.
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 40; i++) b.Correct("nghhieenngqwrtpsdghkl".Substring(0, 8 + i % 13), "công");
            Eq(watch.ElapsedMilliseconds < 2000, true, "correction is quick " + watch.ElapsedMilliseconds / 40.0 + " ms");
            // A Terminal: only the typed keys come back, never a guess.
            foreach (string pair in "kool=kool worldwide=worldwide tooii=tôii tieengs=tiếng for=for reets=rết masjid=masjid firenze=firenze turfan=turfan miesje=miesje nwfp=nwfp".Split(' '))
            {
                var session = new Session(b);
                string screen = Type(session, "", pair.Split('=')[0]);
                Edit settled = session.Settle();
                Eq(settled == null ? screen : Apply(screen, settled), pair.Split('=')[1], "settle " + pair);
                Eq(session.Settle(), null, "settle once");
            }
            foreach (string pair in "hasn=hasn here=here let=let cuar=của doesn=doesn bans=bán chaos=cháo songs=sóng teen=tên".Split(' '))
            {
                var session = new Session(b);
                string screen = Type(session, "", pair.Split('=')[0]);
                Edit settled = session.Settle('\'');
                Eq(settled == null ? screen : Apply(screen, settled), pair.Split('=')[1], "before an apostrophe " + pair);
            }
            Eq(Type(new Session(b), "", "kool."), "kool.", "restore before a full stop");
            Eq(Type(new Session(b), "", "tooii. dduowfg. nghanhf."), "tôi. đường. ngành.", "a sure guess before a full stop");
            // Enter and brackets cannot be taken back, so only a sure guess is made.
            foreach (string pair in "dduowfg=đường ngieepj=nghiệp kool=kool kuwng=kưng".Split(' '))
            {
                var session = new Session(b);
                string screen = Type(session, "", pair.Split('=')[0]);
                Edit settled = session.Settle('\0', true);
                Eq(settled == null ? screen : Apply(screen, settled), pair.Split('=')[1], "sure guess " + pair);
            }
            Eq(Type(new Session(b), "", "form \bs "), "forms ", "a reopened English word stays English");
            Eq(Type(new Session(b), "", "world \bs "), "worlds ", "a reopened English word can grow");
            foreach (string word in "masjid firenze turfan nwfp main.py".Split(' '))
            {
                var bar = new Session(b);
                string screen = Type(bar, "", word);
                Edit dot = bar.Commit('.', true);
                Eq(dot == null ? screen + "." : Apply(screen, dot), word + ".", "an address " + word);
            }
            // After Backspace took a correction back, the word can be typed on, and stays as it is.
            foreach (string pair in "bieet \bs =biết |trieenx \b\bs =triế |nghanhf \b =nghành |nghanhf \b\b\bg =nghàg |khyoor \b\b\bs =khs ".Split('|'))
                Eq(Type(new Session(b), "", pair.Split('=')[0]), pair.Split('=')[1], "after taking back " + pair);
            foreach (string pair in ("Sapa=Sapa sapa=sapa SAPA=SAPA WC=WC wc=wc SATA=SATA GAAP=GAAP Coco=Coco topo=topo Janssen=Janssen Gerrard=Gerrard Hmoong=Hmông Niee=Niê " +
                "foo=foo fifa=fifa fas=fas fari=fải oxi=oxi ooxi=ôxi ddioots=điốt gofi=gòi cuaj=cụa layf=lày howm=hơm nguwif=ngừi").Split(' '))
                Eq(Type(new Session(b), "", "nhaf " + pair.Split('=')[0] + " "), "nhà " + pair.Split('=')[1] + " ", "names, terms and chat " + pair);
            // A list of its own: the dictionary of the program cannot judge itself.
            foreach (string phrase in Phrases.Split('|'))
            {
                string text = phrase.Trim().Normalize();
                Eq(Type(new Session(b), "", string.Join(" ", text.Split(' ').Select(KeysFor)) + " "), text + " ", "a phrase");
            }
            // The tone typed right after the vowel, where the keys spell an English word.
            foreach (string pair in "banhs test=bánh tét|bai test=bai test|chayj test=chạy test|dow days=dơ dáy|phaans room=phấn rôm|cais room=cái room|7 days=7 days".Split('|'))
                Eq(Type(new Session(b), "", pair.Split('=')[0] + " "), pair.Split('=')[1] + " ", "the word before decides " + pair);
            b.AutoCorrect = false;
            Eq(Type(new Session(b), "", "kool "), "kôl ", "correction off keeps the reading");
            b.AutoCorrect = true;
        }

        const string Phrases = @"nói khẽ khàng|đậu phọng|dầu phọng rang|bụi bậm|một cuộng rau|tròn vành vạnh|đỏ hây hây|nhìn dáo dác|ăn rở|thèm rở|sưng vều|da trắng ởn|cứng họng đớ lưỡi|chất nhày
            |cự nự với khách|đi nờm nợp|ăn no bứ bụng|chạy vòn vọt|tiếng xủng xoảng|rồm rộp|lẻo khẻo|hắng dặng|đi khệnh khoạng|gập ghình|cá vền|lá nhội|nhí nháu|chổi sể|xe cút kít|vòng pít tông
            |cốn thang|em mừng húm|rau dớn|buồn ngủ díp mắt|đi zô|xe đầu kéo rơ moọc|cong tớn lên|nằm chò hỏ|dối dá|dòm dỏ|cồn cộn|ngúng nguẩy|vàng khè|lảng vảng|chảng vảng|người hừ bừ
            |da phay pháy|béo phệnh phạo|bệu rệch|láu xáu|xỏng xảnh|xí xố|lóng xóng|lơn xơn|sưng vều môi|trủng trẳng|thùn thụt|đầy ặp|bún thang|bọ chét|mẻ cá đé
            |con hỏn đỏ|cười nhởn nhơ|xéc măng|bạc lót cổ dê|vuốt thu gót giày|lợn cắp nách|chẩm chéo|nậm pịa|khâu nhục|củ niễng|rau tầm bóp|tẩm quất|nẹt pô|phuộc xe";
        static string Type(Session session, string screen, string keys)
        {
            foreach (char c in keys)
            {
                Edit edit;
                if (c == '\b') edit = session.Backspace() ?? new Edit { Remove = 1, Insert = "" };
                else if (Bilingual.IsLatin(c)) edit = session.Letter(c, Alphabet.Unicode) ?? new Edit { Insert = c.ToString() };
                else edit = session.Commit(c) ?? new Edit { Remove = 0, Insert = c.ToString() };
                screen = Apply(screen, edit);
            }
            return screen;
        }
        static void Marks(Bilingual b)
        {
            // The English list never takes the usual keys of a common Vietnamese word.
            var foreign = new System.Collections.Generic.HashSet<string>(Bilingual.Known.Select(KeysFor));
            foreign.IntersectWith(Bilingual.Foreign);
            // In Vietnamese text the English word is the usual one: gas, not gá.
            foreign.ExceptWith("or days sons gas room down gown town pos dawn tens er boom choir loans per queens ops ex".Split(' '));
            Eq(string.Join(" ", foreign),"","listed Vietnamese words");
            Eq(Bilingual.Foreign.Count > 20000 && Bilingual.Shared.Count > 200,true,"English list is embedded");
            English(b);
            foreach (string pair in "how=hơ there=thể these=thế heer=hể box=bõ loes=lóe".Split(' '))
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
            // A word of both languages follows the words around it.
            foreach (string pair in ("Internet of Things|the list of these cars|we have been there and this is how you see it|Pro Max|New York is|" +
                "I think that there are|where did you get this").Split('|'))
                Eq(Type(new Session(b), "", pair + " "), pair + " ", "English sentence " + pair);
            foreach (string[] c in new[] {
                new[] { "Google cos ", "Google có " }, new[] { "The Coffee House cos ", "The Coffee House có " },
                new[] { "Windows Cos Bản ".Replace("ả", "a"), "Windows Có Ban " }, new[] { "file cuar tooi laf this nghieemj ", "file của tôi là thí nghiệm " },
                new[] { "Google coos ", "Google cố " }, new[] { "The Economist moo ", "The Economist mô " }, new[] { "ddi xe bus ", "đi xe bus " }, new[] { "con bus ", "con bú " }, new[] { "5 kW MW ", "5 kW MW " }, new[] { "of the ", "ò the " }, new[] { "Facebook sex ddi ", "Facebook sẽ đi " }, new[] { "xin chaof of ", "xin chào ò " } })
                Eq(Type(new Session(b), "", c[0]), c[1], "Vietnamese sentence " + c[0]);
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
                new[] { "zaajy ", "zậy " }, new[] { "kuwng ", "kưng " }, new[] { "dduowfg ", "đường " },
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

        static void Capitals()
        {
            foreach (string yes in new[] { "", " ", "Xin chào. ", "Xin chào! ", "Sao? ", "Hả?! ", "năm 2026. ", "3. ", "“", "(", "Xong. “", "Xong.” ", "(Hết.) ",
                "- ", "• ", "dòng\n", "dòng\n\n", "dòng\n- ", "dòng\v", "\uFFFFchào. ", "Xong.  ", "Xong.\u00A0" })
                Eq(Sentence.Starts(yes), true, "starts a sentence [" + yes + "]");
            foreach (string no in new[] { "Xin", "Xin ", "Xin chào.", "Chờ… ", "Chờ... ", "a, ", "a: ", "a; ", "v.v. ", "vd. ", "Mr. ", "e.g. ", "Q. ",
                "gas.vn ", "Anh nói: “", "“Đi!” ", "một - ", "\uFFFF", "\uFFFF ", "\uFFFF. ", "1.5 ", "don'" })
                Eq(Sentence.Starts(no), false, "does not start a sentence [" + no + "]");
            Eq(Page("xin chaof. tooi ddi hocj! vaang? uwf"), "Xin chào. Tôi đi học! Vâng? Ừ", "capitals");
            Eq(Page("xin chaof\ntooi teen lan"), "Xin chào\nTôi tên lan", "a new line");
            Eq(Page("ddaay laf iphone. www.gas.vn an@gas.vn"), "Đây là iphone. www.gas.vn an@gas.vn", "addresses");
            Eq(Page("an@gas.vn"), "an@gas.vn", "an address on its own");
            Eq(Page("https://gas.vn"), "https://gas.vn", "a link on its own");
            Eq(Page("ddi\b\bddi laf"), "đi là", "erasing the capital refuses it");
            Eq(Page("Chaof. chaof \b\b\b\b\bem"), "Chào. Em", "a sentence typed again");
            Eq(Page("TOOI. DDI"), "TÔI. ĐI", "already capitals");
            Eq(Page("gias 1.5 trieeuj. xong"), "Giá 1.5 triệu. Xong", "a decimal point");
            Eq(Page("xong. iOS vaf iPhone. eSIM"), "Xong. iOS và iPhone. eSIM", "names that start small");
            foreach (string line in new[] { "admin", "chào em", "" })
            {
                var typed = new Sentence();
                typed.Seed(line == "" ? null : "");
                foreach (char c in line) if (c == ' ') typed.Other(c); else typed.Letter(c, false);
                Eq(typed.Prose, line == "chào em", "a line of text [" + line + "]");
            }
            foreach (string[] c in new[] {
                new[] { "ship chaos. ko beer, dc chaos", "Ship cháo. Ko bể, dc cháo" }, new[] { "iphone beer kinhs", "Iphone bể kính" },
                new[] { "order chaos longf", "Order cháo lòng" }, new[] { "container cans qua", "Container cán qua" }, new[] { "ko rest", "Ko rét" },
                new[] { "photo nest chuwx", "Photo nét chữ" }, new[] { "cafe beer cas", "Cafe bể cá" }, new[] { "'chaos' 'teen'", "'Cháo' 'tên'" },
                new[] { "of ddi dduwowcj roofi", "Ò đi được rồi" }, new[] { "is owis", "Í ới" }, new[] { "the best of all things", "The best of all things" }, new[] { "google bieet dduowfg ddi", "Google biết đường đi" },
                new[] { "Songs\bg", "Sóng" }, new[] { "Soong\bng", "Sônng" }, new[] { "Gaps\bn", "Gán" }, new[] { "songs\bg", "Sóng" },
                new[] { "nam123@gmail.com", "nam123@gmail.com" }, new[] { "ok \b\b\bchaos", "Cháo" }, new[] { "the \b hangs", "The háng" },
                new[] { "gawpj bs. nam", "Gặp bs. nam" }, new[] { "dDEPJ", "đẸP" } })
                Eq(Page(c[0]), c[1], "review " + c[0].Replace("\b", "<"));
            Eq(Page("ddawng ), roof"), "Đăng ), rồ", "brackets");
        }
        // What the editor and the keyboard hook do with each key, on a plain string.
        sealed class Keyboard
        {
            readonly Bilingual engine;
            readonly Session session;
            readonly Sentence sentence = new Sentence();
            readonly Alphabet code;
            public string Screen = "";
            public Keyboard(Bilingual engine, Alphabet code = Alphabet.Unicode)
            {
                this.engine = engine;
                this.code = code;
                session = new Session(engine);
                sentence.Seed("");
            }
            public void Press(char typed)
            {
                char c = typed;
                bool active = session.Active;
                Edit edit = null;
                if (c == '\b')
                {
                    edit = session.Backspace() ?? new Edit { Remove = Math.Min(1, Screen.Length), Insert = "" };
                    sentence.Erase(active, session.Active || session.Stranded);
                }
                else if (c == '\t') edit = session.Toggle() ?? new Edit { Insert = "" }; // stands for F9
                else if (Bilingual.IsLatin(c))
                {
                    if (sentence.Letter(c, !active) && engine.Capitals && !session.Literally) c = char.ToUpperInvariant(c);
                    if (sentence.Raised && session.Camel(typed)) session.Lower();
                    edit = session.Letter(c, code, sentence.Raised);
                }
                else if (char.IsLetter(c)) { sentence.Letter(c, !active); session.End(); }
                else
                {
                    if (sentence.Unwanted(c, session.IsAddress)) session.Lower();
                    sentence.Other(c);
                    if (char.IsDigit(c) || c == '@' || c == '_') { edit = session.Literal(); edit.Insert += c; }
                    else if (" ,.;:!?".IndexOf(c) >= 0) edit = session.Commit(c);
                    else { edit = session.Settle(c); if (edit != null) edit.Insert += c; }
                }
                Screen = Apply(Screen, edit ?? new Edit { Insert = c.ToString() });
            }
        }
        static string Page(string keys)
        {
            var keyboard = new Keyboard(new Bilingual());
            foreach (char c in keys) keyboard.Press(c);
            return keyboard.Screen;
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
            // The same characters on a US and on a British keyboard, where @ has another key.
            short Us(char c) => (short)(c >= '0' && c <= '9' ? c : c == ' ' ? 32 : c == ',' ? 188 : c == '.' ? 190 :
                c == ';' ? 186 : c == ':' ? 0x1BA : c == '!' ? 0x131 : c == '?' ? 0x1BF : c == '@' ? 0x132 : c == '_' ? 0x1BD : -1);
            short Uk(char c) => c == '@' ? (short)0x1C0 : Us(c);
            Eq(WindowsInput.Typed(32,false,Us),' ',"space");
            Eq(WindowsInput.Typed(32,true,Us),' ',"space with Shift held");
            Eq(WindowsInput.Typed(188,true,Us),'\0',"less-than");
            Eq(WindowsInput.Typed(49,false,Us),'1',"digit one");
            Eq(WindowsInput.Typed(0x61,false,Us),'1',"numeric keypad");
            Eq(WindowsInput.Typed(49,true,Us),'!',"exclamation");
            Eq(WindowsInput.Typed(50,true,Us),'@',"US at sign");
            Eq(WindowsInput.Typed(50,true,Uk),'\0',"British quotes");
            Eq(WindowsInput.Typed(0xC0,true,Uk),'@',"British at sign");
            foreach (int vk in new[] { 9, 13, 32, 57, 0xBD, 0xDE, 0xE2 }) Eq(WindowsInput.EndsWord(vk),true,"ends a word " + vk);
            foreach (int vk in new[] { 8, 27, 37, 46, 65, 0x70 }) Eq(WindowsInput.EndsWord(vk),false,"does not end a word " + vk);
            Eq(WindowsInput.GoodFor(10000,2000,1000),500,"idle computer");
            using (var adapter = new WindowsInput())
                Eq(adapter.PendingInspection(),true,"focus changes during UIA inspection wake the next pass");
            Eq(WindowsInput.GoodFor(10000,9900,1000),250,"typing");
            Eq(WindowsInput.GoodFor(10000,9900,9860),0,"right after a click or Tab");
            Eq(WindowsInput.GoodFor(10000,10001,1000),250,"a key in between");
            Eq(WindowsInput.GoodFor(10000,2000,10001),0,"the focus moved in between");
            Eq(WindowsInput.GoodFor(100,unchecked((uint)-3000),unchecked((uint)-3000)),500,"clock wrap");
            Eq(WindowsInput.GoodFor(100,50,unchecked((uint)-20)),0,"clock wrap, focus moved");
            Eq(WindowsInput.GoodFor(10000,9900,9500),60,"half a second after a click");
            Eq(WindowsInput.Settled(10200,10130,10000),true,"inspected after the click");
            Eq(WindowsInput.Settled(10200,10065,10000),false,"inspected too early");
            Eq(WindowsInput.Settled(10310,10130,10000),false,"the caret may have moved since");
            Eq(WindowsInput.Settled(10900,10310,10000),true,"looked again");
            Eq(WindowsInput.Settled(11005,10310,10000),false,"and once more for slow applications");
            Eq(WindowsInput.Settled(99000,11005,10000),true,"known until something moves");
            Eq(WindowsInput.Settled(99000,11005,98990),false,"something moved");
            foreach (int vk in new[] { 65, 90, 48, 32, 8, 0xBE, 0x6F, 16, 0xA1, 20 }) Eq(WindowsInput.OnlyTypes(vk,false),true,"stays in the field " + vk);
            foreach (int vk in new[] { 9, 13, 27, 37, 40, 33, 0x71, 46, 17, 0x5B }) Eq(WindowsInput.OnlyTypes(vk,false),false,"may leave the field " + vk);
            Eq(WindowsInput.OnlyTypes(76,true),false,"Ctrl+L may leave the field");
            object[] Look(int[] id,bool password = false,object readOnly = null) => new[] { id, password, readOnly };
            Eq(WindowsInput.Alike(Look(new[] { 42, 1 }),Look(new[] { 42, 1 })),true,"the same field");
            Eq(WindowsInput.Alike(Look(new[] { 42, 1 }),Look(new[] { 42, 2 })),false,"another field");
            Eq(WindowsInput.Alike(Look(new[] { 42, 1 }),Look(new[] { 42, 1 },true)),false,"became a password box");
            Eq(WindowsInput.Alike(Look(new[] { 42, 1 },false,false),Look(new[] { 42, 1 },false,true)),false,"became read-only");
            Eq(WindowsInput.Alike(Look(null),Look(null)),false,"no identity");
            Eq(WindowsInput.Alike(Look(new int[0]),Look(new int[0])),false,"empty identity");
            Eq(WindowsInput.Alike(Look(new[] { 42 }),Look(null)),false,"lost its identity");
            Eq(WindowsInput.Alike(null,null),false,"nothing known");
            Eq(WindowsInput.IsTerminal("CASCADIA_HOSTING_WINDOW_CLASS"),true,"Windows Terminal");
            Eq(WindowsInput.IsTerminal("ConsoleWindowClass"),true,"cmd");
            Eq(WindowsInput.IsTerminal("Chrome_WidgetWin_1"),false,"Electron");
            Eq(WindowsInput.CanType(false,false,true,false,false,true,false,false),true,"custom writable chat");
            Eq(WindowsInput.CanType(false,false,true,false,false,false,false,false),false,"non editor");
            Eq(WindowsInput.CanType(false,false,false,false,false,false,false,true),true,"explicit custom field");
            Eq(WindowsInput.CanType(false,true,true,false,true,false,true,false),true,"terminal automatic");
            Eq(WindowsInput.CanType(false,true,false,false,false,false,true,false),true,"terminal without edit control");
            Eq(WindowsInput.IsChatHost("Zalo","Chrome_WidgetWin_1"),true,"Zalo desktop");
            Eq(WindowsInput.IsChatHost("ZaloHelper","Chrome_WidgetWin_1"),false,"no helper exemption");
            foreach (string process in new[] { "Zalo", "ZALO", "ZaloHelper", "ZaloExecutable", "chrome" })
            {
                bool chat = WindowsInput.IsChatHost(process,"Chrome_WidgetWin_1");
                bool chatExpected = process.Equals("Zalo",StringComparison.OrdinalIgnoreCase);
                Eq(WindowsInput.CanType(false,false,false,false,false,false,false,chat),chatExpected,process + " unclassified chat");
                Eq(WindowsInput.CanType(true,false,true,true,false,true,false,chat),false,process + " password");
                Eq(WindowsInput.CanType(false,true,true,true,false,true,false,chat),false,process + " read only");
                Eq(WindowsInput.CanType(false,false,true,true,false,true,false,chat),true,process + " text editor");
            }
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
        static System.Collections.Generic.IEnumerable<CheckBox> Boxes(Control parent) =>
            parent.Controls.Cast<Control>().SelectMany(c => c is CheckBox box ? new[] { box } : Boxes(c));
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
                    foreach (var box in Boxes(first).Where(b => b.Text.StartsWith("Đặt dấu") || b.Text.StartsWith("Tự sửa")))
                        box.Checked = !box.Checked;
                }
                using (var restored = new MainWindow(true,true,testKey))
                {
                    Eq(restored.Pad.Feed('a'),false,"restore off before hidden startup");
                    restored.ToggleVietnamese();
                    Eq(string.Join(" ",Boxes(restored).Where(b => b.Text.StartsWith("Đặt dấu") || b.Text.StartsWith("Tự sửa"))
                        .OrderBy(b => b.Left).Select(b => b.Checked)),"True False","restore typing options");
                }
                using (var reopened = new MainWindow(true,false,testKey))
                    Eq(reopened.Pad.Feed('a'),true,"restore on");
            }
            finally { Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(testKey,false); }
            AssistantPage(testKey);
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
                // Typed on after an address that is longer than what is read of it.
                Proofreader usual = box.Proof;
                var judge = new Oracle { Answer = (text,questions) => new System.Collections.Generic.Dictionary<int,string>() };
                using (var reader = box.Proof = new Proofreader(new Bilingual()))
                {
                    reader.Use(Proofing.Model,judge,false,"m");
                    box.Text = "https://congty.vn/bao-cao-tai-chinh-quy-ba-nam-nay-cua-anh-";
                    box.Select(box.TextLength,0);
                    foreach (char key in "nguyenhung ddang suwax nhaf ")
                        if (!box.Feed(key)) box.SelectedText = key.ToString();
                    Eq(Until(() => judge.Texts.Count > 0),true,"the rest is read");
                    Eq(judge.Texts[0],"########## đang sữa nhà ","but not the end of the address");
                }
                box.Proof = usual;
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
                for (int p = 0; p < 4; p++)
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
            if (args.Length == 3 && args[0] == "Watch") { WindowsInput.Observe(int.Parse(args[1]),int.Parse(args[2])); return 0; }
            if (args.Length == 3 && args[0] == "Soak") { WindowsInput.Soak(int.Parse(args[1]),int.Parse(args[2])); return 0; }
            if (args.Length == 3 && args[0] == "Fuzz") return Fuzz(int.Parse(args[1]),int.Parse(args[2])) == 0 ? 0 : 1;
            if (args.Length == 2 && args[0] == "Text") { Text(args[1]); return 0; }
            if (args.Length == 5 && args[0] == "Syllables") { Syllables(args[1],args[2],args[3],int.Parse(args[4])); return 0; }
            if (args.Length > 4 && args[0] == "Tune") { Tune(args[1],args[2],args[3],args.Skip(4)); return 0; }
            if (args.Length == 2 && args[0] == "Speed") { Speed(args[1]); return 0; }
            if (args.Length == 2 && args[0] == "Suspects") { Suspects(args[1]); return 0; }
            if (args.Length > 1 && args[0] == "Gate") { Gate(args); return 0; }
            if (args.Length > 1 && args[0] == "Mend") { Mend(args); return 0; }
            if (args.Length == 3 && args[0] == "LeakFuzz") return LeakFuzz(int.Parse(args[1]), int.Parse(args[2])) == 0 ? 0 : 1;
            if (args.Length == 3 && args[0] == "AmendFuzz") return AmendFuzz(int.Parse(args[1]), int.Parse(args[2])) == 0 ? 0 : 1;
            if (args.Length > 4 && args[0] == "Judge") { Judge(args); return 0; }
            if (args.Length > 2 && args[0] == "Spelling") { Spelling(args[1],args.Skip(2)); return 0; }
            if (args.Length == 3 && args[0] == "Exhaustive") { Exhaustive(args[1],args[2]); return 0; }
            if (args.Length == 2 && args[0] == "Lexicon") { EnglishList(args[1]); return 0; }
            if (args.Length > 1 && args[0] == "Corpus") { Corpus(args[1],args.Length > 2 ? args[2] : null); return 0; }
            Eq(MainWindow.ShouldHide(CloseReason.WindowsShutDown,true,false),false,"allow Windows shutdown");
            Eq(MainWindow.ShouldHide(CloseReason.ApplicationExitCall,true,false),false,"allow application exit");
            Eq(MainWindow.ShouldHide(CloseReason.UserClosing,false,false),false,"background disabled");
            if (args.Length == 3 && args[0] == "LiveEnter") return LiveEnter(int.Parse(args[1]),int.Parse(args[2]));
            if (args.Length == 2 && args[0] == "LiveReady") return LiveReady(int.Parse(args[1]));
            if (args.Length == 1 && args[0] == "LiveHook") return LiveHook();
            if (args.Length == 3 && args[0] == "LiveText") return LiveText(args[1],int.Parse(args[2]));
            if (args.Length == 2 && args[0] == "LiveOmnibox") return LiveOmnibox(args[1]);
            if (args.Length == 1 && args[0] == "BrowserFields") return BrowserFields();
            if (args.Length == 2 && args[0] == "LiveWeb") return LiveWeb(args[1]);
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
            Capitals();
            Eq(Fuzz(4000,1),0,"random typing");
            Suggestions();
            Compatibility();
            UpdateTests.Run((value,label) => Eq(value,true,label));
            if (args.Length > 0 && (args[0] == "All" || args[0] == "UI")) Interface();
            Console.WriteLine($"{count - failures}/{count} passed");
            return failures == 0 ? 0 : 1;
        }
    }
}
