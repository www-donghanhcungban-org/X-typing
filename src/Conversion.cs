using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace XTyping
{
    internal sealed partial class MainWindow
    {
        internal RichTextBox Source { get; private set; }
        internal RichTextBox Output { get; private set; }
        ComboBox from, to, outputFont;
        Label detection;
        CheckBox caps;
        bool switching;
        void BuildConversion(Panel p)
        {
            Heading(p,"Chuyển mã và font","Dán văn bản cũ vào ô trên. Kiểm tra kết quả trước khi sao chép.");
            from = Options(p,"Bảng mã nguồn",34,111,182,Legacy.Names);
            to = Options(p,"Chuyển sang",230,111,192,Legacy.Names.Skip(1).ToArray());
            outputFont = Options(p,"Font kết quả",436,111,261,fonts,Array.IndexOf(fonts,"Segoe UI"));
            Source = Card(p,new RichTextBox(),"Văn bản gốc",34,184,663,107);
            detection = TextAt(p,"",34,296,435,34,9.5f,Soft);
            caps = Check(p,"Chữ hoa .VnTimeH",506,298,190);
            Output = Card(p,new RichTextBox { ReadOnly = true },"Văn bản đã chuyển",34,337,663,124);
            ActionAt(p,"Dán",34,478,90,() =>
            {
                try
                {
                    if (Clipboard.ContainsText())
                    {
                        Source.SelectAll();
                        Source.Paste();
                        Source.Select(0,0);
                        ConvertPreview();
                    }
                    else notice.Text = "Clipboard chưa có văn bản.";
                }
                catch (ExternalException) { notice.Text = "Clipboard đang bận."; }
            });
            ActionAt(p,"Xem kết quả",136,478,138,ConvertPreview);
            ActionAt(p,"Sao chép kết quả",286,478,183,() => Copy(Output),true);
            ActionAt(p,"Xóa nội dung",481,478,152,() => { Source.Clear(); Source.Focus(); });
            TextAt(p,"Văn bản ngắn có thể trùng bảng mã. Chọn nguồn thủ công nếu dấu chưa đúng.",34,528,670,34,9.5f,Soft);
            from.SelectedIndexChanged += (s,e) => ConvertPreview();
            Source.TextChanged += (s,e) => ConvertPreview();
            caps.CheckedChanged += (s,e) => ConvertPreview();
            to.SelectedIndexChanged += (s,e) =>
            {
                if (switching) return;
                var dest = (Alphabet)(to.SelectedIndex + 1);
                var code = dest == Alphabet.Decomposed ? Alphabet.Unicode : dest;
                string best = code == Alphabet.Vni ? "VNI-Times" : code == Alphabet.Tcvn ? ".VnTime" : "Segoe UI";
                switching = true;
                outputFont.SelectedItem = fonts.FirstOrDefault(f => string.Equals(f,best,StringComparison.OrdinalIgnoreCase))
                    ?? fonts.FirstOrDefault(f => Legacy.FontCode(f) == code) ?? "Segoe UI";
                switching = false;
                ConvertPreview();
            };
            outputFont.SelectedIndexChanged += (s,e) =>
            {
                if (switching) return;
                var next = Legacy.FontCode(outputFont.Text);
                switching = true;
                if (next != Alphabet.Unicode || to.SelectedIndex != 3) to.SelectedIndex = (int)next - 1;
                switching = false;
                ConvertPreview();
            };
            ConvertPreview();
        }
        internal void ConvertPreview()
        {
            notice.Text = "";
            string text = Source.Text;
            if (text.Length == 0) { Output.Clear(); detection.Text = "Chưa có văn bản nguồn"; return; }
            if (text.Length > 200000)
            {
                Output.Clear();
                detection.Text = "Chia văn bản thành đoạn dưới 200.000 ký tự.";
                return;
            }
            Alphabet input = (Alphabet)from.SelectedIndex;
            Alphabet dest = (Alphabet)(to.SelectedIndex + 1);
            string detected = Legacy.Names[(int)input];
            if (input == Alphabet.Auto)
            {
                string fontName = Source.Font?.Name ?? "";
                var byFont = Legacy.FontCode(fontName);
                if (byFont != Alphabet.Unicode) { input = byFont; detected = fontName; }
            }
            string plain = input == Alphabet.Auto ? Legacy.AutoRead(text, out detected)
                : Legacy.Decode(text,input,caps.Checked);
            if (input == Alphabet.Auto && caps.Checked && detected == "TCVN3") plain = plain.ToUpperInvariant();
            detection.Text = "Nguồn  ·  " + detected;
            Output.Text = Legacy.Encode(plain,dest);
            SetFace(Output,outputFont.Text,14);
            if ((dest == Alphabet.Vni || dest == Alphabet.Tcvn) && Legacy.FontCode(outputFont.Text) != dest)
                notice.Text = "Thiếu font đích. Mã vẫn được chuyển, có thể hiển thị sai trên máy này.";
            else if (dest == Alphabet.Tcvn)
                notice.Text = "TCVN3 cần font chữ hoa riêng cho nguyên âm viết hoa có dấu.";
        }
    }
}
