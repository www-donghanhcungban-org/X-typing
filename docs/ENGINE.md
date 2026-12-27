# Thiết kế và kiểm thử X-Typing

Ngày đối chiếu 23/12/2026.

## Chọn từ

1. Giữ tối đa 24 phím chữ của từ đang nhập. Mỗi phím tạo lại ứng viên Telex, tách phụ âm đầu, cụm nguyên âm và âm cuối. Chọn vị trí dấu sau khi biết cụm nguyên âm. Phím lùi bỏ một phím gốc.
2. Quy tắc người dùng được xét trước, rồi từ tiếng Anh trong `Foreign.cs` và `english.txt` (D-010, D-011), mọi từ còn lại đọc theo Telex. Chữ mà Telex không đổi (`many`, `calo`) không bao giờ bị sửa. `Session` nhớ 16 từ đã kết thúc để Backspace qua dấu phân cách mở lại từ. Không có chế độ tiếng Anh; Ctrl+Space chỉ tắt hoặc bật tiếng Việt (D-009). Khi bật, tiếng Việt thắng nếu phím gõ ra một từ có nghĩa (D-013); từ trùng chỉ thành tiếng Anh khi các từ trước nó là tiếng Anh, hoặc khi nghĩa tiếng Anh gặp nhiều hơn trong văn bản tiếng Việt thật (danh sách trong `Foreign.cs`).

   Khi gặp dấu phân cách, `Correction.cs` và `Spelling.cs` xét từ không có trong từ điển `syllables.txt` (D-014). Mô hình kênh nhiễu: với mọi từ cách một lần trượt tay, điểm = giá của kiểu trượt + -4 ln xác suất của từ, một mình và sau từ đứng trước. Từ sai cấu trúc được thay khi điểm tốt hơn khả năng chuỗi phím là tiếng Anh (`Strangeness`, xác suất ba chữ cái liền nhau trong `english.txt`). Từ đúng cấu trúc mà không có nghĩa được thay khi điểm tốt hơn chính nó một khoảng `Sure`. Không có từ nào đạt thì trả lại phím gốc hoặc giữ chữ đang thấy.
3. So sánh tiền tố chung và chỉ ghi lại phần đuôi thay đổi. Giữ bảng mã trong suốt một từ. Đổi vùng nhập, bấm chuột, dùng phím tắt hoặc đổi chế độ sẽ xóa trạng thái ghép.
4. Gợi ý dùng cách hiểu phím Telex, đảo các lỗi có đối chiếu từ tiếng Anh, nhóm tiếng Việt cùng chữ nền, các dấu khả dĩ và một thao tác thêm, bớt, đổi hoặc đảo chữ. Tối đa sáu lựa chọn mỗi cột. Nên thêm tên riêng và thuật ngữ vào từ điển riêng. Không lưu lịch sử để xếp hạng.
5. Dữ liệu gõ giữ dưới Unicode trước khi xuất. Tên font là dấu hiệu chọn bảng mã. Khi chuyển văn bản dán, ưu tiên dấu hiệu đặc thù theo từng từ rồi xét ngữ cảnh toàn đoạn. Dùng nguồn thủ công cho các mã có hình thức trùng nhau.

## Tích hợp Windows

`Sentence.cs` giữ tối đa 80 ký tự trước con trỏ để biết chữ kế tiếp có mở đầu câu không và quên hết khi con trỏ có thể đã dời. `Context.cs` chỉ giữ số từ nối tiếng Anh vừa gặp và một từ liền trước, dùng cho các từ trùng hai tiếng (D-012).

Móc bàn phím và chuột chạy trên luồng riêng có vòng nhận thông điệp, nên giao diện bận không làm Windows gỡ móc. Phím kết thúc từ được gửi lại sau phần chữ đã sửa. Ký tự được xác định theo bố cục bàn phím đang dùng. Ở thanh địa chỉ Chromium và Firefox, ô đang sửa của Excel và ô Edit đang có gợi ý được chọn, bộ gõ gửi thêm một khoảng trắng hẹp trước Backspace để gợi ý không nuốt phím xóa. Mỗi lần hỏi UI Automation để lại một ít bộ nhớ native, nên sau 1,5 giây không có thao tác, vòng dò giảm từ 15 xuống 2 lần mỗi giây.

Ứng dụng WinForms dùng phiên ghép từ riêng cho ô nội bộ và ô ngoài. Tự bật gõ ngoài khi mở ứng dụng, có thể tắt ở khay hệ thống. Dùng UI Automation trên luồng khác để kiểm tra loại ô và tên font, tránh gọi nhà cung cấp giao diện trong hàm nhận phím. Bỏ qua phím tổng hợp, ô chỉ đọc, trường mật khẩu và giao diện không xác nhận được trong chế độ tự động. Windows Terminal, console và cửa sổ Chromium của Zalo tự nhận phím kể cả khi không thấy ô Edit. Ctrl+Alt+F8 dành cho cửa sổ đặc biệt khác. Không dùng cho lời nhắc bí mật. Thời gian chờ xác định ô đích sau thao tác đổi cửa sổ có thể khiến những phím đầu giữ nguyên. Bộ gõ ngoài hoạt động với phím A–Z có ánh xạ Latin tương ứng. Cửa sổ có quyền cao hơn hoặc tự vẽ có thể không nhận đầu vào.

Gợi ý bên ngoài yêu cầu bật thêm tùy chọn trong giao diện. Khi chọn, kiểm tra lại cửa sổ, trường, vị trí, nguyên văn và vùng vừa chọn. Không đọc toàn tài liệu và không dùng clipboard để thay từ. Tính năng phụ thuộc độ chính xác của UI Automation từng ứng dụng.

Trợ lý soát cả câu (`Doubt.cs`, `Proofreader.cs`, `Agent.cs`, `Cli.cs`, `Errands.cs`, `Journal.cs`, `Secret.cs`) được mô tả ở [AGENT.md](AGENT.md).

## Kiểm thử

Chạy `pwsh -File ./build.ps1` để kiểm tra biên dịch, kết quả từng phím, lùi phím, ưu tiên ngôn ngữ, mã hóa hai chiều, từ trộn mã, giới hạn kiểu ô và Windows Forms. Kiểm thử UI dùng cửa sổ thử ẩn, chọn nút trong bảng gợi ý, xác nhận chỉ một từ thay đổi, hoàn tác, kiểm tra khi văn bản gốc đã đổi.

Trước khi phát hành rộng, thử thủ công trên từng phiên bản ứng dụng đích với văn bản mẫu.

| Thao tác | Kết quả mong đợi |
| --- | --- |
| Bật gõ hệ thống, vào Notepad với ENG US, nhập `Tooi cos two files` | Tôi có two files |
| Ô chat hoặc Word, gõ `google` rồi Enter | google, một lần xuống dòng hoặc gửi |
| Ô Excel có gợi ý từ dòng trên, gõ `tieengs` | tiếng, không thừa chữ |
| Bật gợi ý ngoài, rê vào chữ thứ hai trong “tưo, tưo.” rồi chọn two | tưo, two. |
| Chuyển cửa sổ trong khi gợi ý mở | Không ghi vào cửa sổ khác |
| Word dùng .VnTime rồi VNI-Times | So sánh với bảng mã thủ công, kiểm tra tên font do Windows báo |
| Thử trường mật khẩu giả và ô chỉ đọc | Không xuất gợi ý hoặc ghép phím |
| Nhập nhanh, bấm Ctrl+Z, Alt+Tab, đổi ô và bấm chuột giữa dòng | Không sửa nhầm từ đứng trước |
| Zalo, gõ ngay trong ô chat | `Tooi` thành Tôi, không tự gửi |
| Windows Terminal, gõ `Tooi` trên hai dòng, dùng Ctrl+C để bỏ dòng thử | Tôi, không cần bật lại |
| Ctrl+Alt+F7, soạn rồi Ctrl+Enter | Sao chép Unicode, không tự dán hay chạy lệnh |
| Tắt toàn hệ thống hoặc thoát | Trả phím cho ứng dụng đang dùng |

## Tham khảo

- [UniKey, quy tắc gõ Telex và giới hạn chữ hoa](https://www.unikey.org/support/ukmanual.html)
- [Vikey, so sánh chuỗi gốc và tiếng Việt](https://vikey.app/faq)
- [VietUnicode, bảng đối chiếu các mã tiếng Việt](https://vietunicode.sourceforge.net/charset/)
- [Microsoft, LowLevelKeyboardProc](https://learn.microsoft.com/windows/win32/winmsg/lowlevelkeyboardproc) và [SendInput](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-sendinput)
- [Microsoft, thuộc tính văn bản](https://learn.microsoft.com/dotnet/framework/ui-automation/obtain-text-attributes-using-ui-automation) và [phạm vi từ](https://learn.microsoft.com/windows/win32/winauto/uiauto-usingtextrangeobjects)

## Kiểm thử từ vựng ngày 21/12/2026

Dùng [Viet74K](https://github.com/duyet/vietnamese-wordlist) để thử gõ Telex. Chạy từ thư mục dự án bằng PowerShell.

```powershell
pwsh -File build.ps1
Invoke-WebRequest https://raw.githubusercontent.com/duyet/vietnamese-wordlist/master/Viet74K.txt -OutFile dist/Viet74K.txt
dist/Tests.exe Corpus dist/Viet74K.txt
```

SHA-256 của tệp đã thử là B83D49308336F12CA46D06287D8DB6E2CDC7A725D9A9DAC56930051775FAFB90. Phép thử tách 73.901 dòng thành 9.065 chuỗi chữ khác nhau, chuyển chữ thường, tạo phím Telex rồi so với kết quả ghép ở cả hai kiểu đặt dấu. Có 553 chuỗi khác nguồn, trong đó 11 chuỗi qua bộ lọc cấu trúc âm tiết Telex.Valid. Báo cáo dist/unmatched.tsv lần lượt ghi chữ nguồn, phím gõ, kết quả mặc định và nhãn valid nếu qua bộ lọc. Lệnh Corpus chỉ xuất báo cáo. Đây không phải kiểm định chính tả toàn bộ tiếng Việt.

## Đo từ tiếng Anh ngày 23/12/2026

`dist/Tests.exe Corpus <Viet74K.txt> <danh sách tiếng Anh>` gõ từng từ rồi dấu cách. Hai danh sách đối chiếu không dùng để tạo từ vựng: google-10000-english (bản no-swears) và FrequencyWords en_50k. "Hỏng" là kết quả khác phím gõ và không phải một từ có trong Viet74K. Báo cáo ở dist/english.tsv và dist/typos.tsv.

| Phép đo | 1.4.0 | 1.5.0 |
| --- | --- | --- |
| 9.868 từ thông dụng, số từ hỏng | 1.539 | 21 |
| 46.691 từ, số từ hỏng | 8.151 | 179 |
| 9.868 từ, ra một từ tiếng Việt có thật | 540 | 207 |

`dist/Tests.exe Lexicon <scowl/final>` tạo lại `src/english.txt` từ SCOWL 2020.12.07, từ và tên riêng tới cỡ 50.

## Sửa chính tả, đo bằng lỗi người thật gõ, ngày 23/12/2026

`dist/Tests.exe Spelling <Viet74K.txt> <cặp.tsv>` gõ lại từng từ sai (kèm từ đứng trước) rồi dấu cách. Mỗi dòng của tệp cặp gồm từ sai, từ đúng, số lần, từ đứng trước. Hai bộ lỗi chỉ dùng để đo, không nằm trong kho:

- [VSEC](https://arxiv.org/abs/2111.00640), 8.967 câu có lỗi do người viết thật, lấy từ [bản đã căn cặp](https://github.com/hongphat13/Vietnamese_Spelling_Correction).
- [6.000 câu báo chí](https://github.com/tranhamduong/Vietnamese-Spelling-Correction-testset) có lỗi chèn tự động, gồm nhiều teencode (`nkà`, `tkành`) mà bộ gõ cố ý giữ.

| 2.494 lỗi VSEC mà chữ sai không phải là từ | Trước D-014 | Sau D-014 |
| --- | --- | --- |
| Ra đúng từ | 26% | 72,1% |
| Trả lại phím gốc | 10% | 2,2% |
| Để nguyên chữ sai | 59% | 17,5% |
| Ra một từ khác, cũng sai | 4% | 8,3% |

Phần để nguyên chủ yếu là từ gõ không dấu. Ngoài ra VSEC có 7.327 lỗi mà chữ sai lại là một từ có thật (`dung` thay cho `dùng`): bộ gõ không sửa loại này vì phải hiểu cả câu.

Hệ số trong `Spelling.cs` khớp bằng `dist/Tests.exe Tune <Viet74K> <en_50k> <văn bản> <cặp...>` với biến môi trường `XT_FIT=1`, trên một nửa dữ liệu. Ở nửa còn lại, 75% lỗi VSEC ra đúng; 1,4% từ nước ngoài không có trong danh sách bị đổi; 3,2% âm tiết của Viet74K bị đổi, phần lớn là lỗi gõ nằm sẵn trong Viet74K (`đườn`, `nược`).

`dist/Tests.exe Syllables <văn bản Wikipedia> <vi_50k.txt> <mục từ Wiktionary> 4` tạo lại `src/syllables.txt`: 7.735 âm tiết, 75.219 cặp. Sau đó chạy lại `Tests.exe Lexicon`, vì dấu `=` trong `src/english.txt` dựa vào bảng này. `dist/Tests.exe Speed <cặp.tsv>`: từ thường mất 0,01 ms, từ thật chậm nhất 2,4 ms, chuỗi rác 24 phím 12 ms trong móc bàn phím, danh sách chiếm 6,2 MB bộ nhớ.

Từ láy hiếm có mặt trong từ điển (`khẽ khàng`, `vành vạnh`). Vì vậy một âm tiết lạ có cùng phụ âm đầu hoặc cùng vần với từ đứng trước chỉ bị đổi khi chắc hơn hẳn. Các từ có thật mà Wiktionary thiếu nằm ở `Unlisted` trong `tests/Lexicon.cs`; các cụm trong `Phrases` ở `tests/Tests.cs` giữ cho chúng không bị đổi.

## Gõ mọi âm tiết và văn bản thật ngày 23/12/2026

- `Tests.exe Exhaustive <tần suất tiếng Việt> <tần suất tiếng Anh>` sinh 16.799 âm tiết theo quy tắc chính tả (viết lại độc lập với bộ gõ), mỗi âm tiết gõ theo tối đa 9 thứ tự đặt dấu, tổng 89.177 chuỗi phím. Với âm tiết có nghĩa, chuỗi không ra đúng chỉ là từ tiếng Anh cố ý giữ (`days`, `room`, `test`). Âm tiết đúng cấu trúc nhưng không có trong từ điển được sửa về từ gần nhất.
- `Tests.exe Text <tệp>` gõ lại nguyên văn bản ba lượt: thường, viết hoa đầu câu, đổi ngẫu nhiên thứ tự đặt dấu. Kết quả ở dist/text-*.tsv.
- `Tests.exe Fuzz <số phiên> <hạt giống>` gõ ngẫu nhiên có Backspace, F9, ngoặc, chữ số, bốn bảng mã. Điều kiện: chữ đứng trước từ đang gõ không đổi, Backspace bớt đúng một chữ. 240.000 phiên không vi phạm. Với VNI và Unicode tổ hợp, một chữ gồm hai ký tự nên sau ngoặc hoặc Enter, Backspace của ứng dụng có thể chỉ xóa dấu.

| Văn bản | Số từ | Khác bản gốc | Khác chữ hoa thường |
| --- | --- | --- | --- |
| 6 bài Wikipedia tiếng Việt | 44.584 | 40, là tên nước ngoài, lỗi chính tả có sẵn trong bài và từ trùng tiếng Anh | 3 |
| 4 bài Wikipedia tiếng Anh | 28.016 | 174 | 14 |
| Alice in Wonderland | 30.482 | 244 | 28 |
| 58.843 cụm từ nhiều âm tiết của Viet74K | 145.302 | 100, phần lớn là lỗi gõ có sẵn (`cưỡì`, `ngườ`) và `gá`, `dăn` trùng tiếng Anh | không đo |

## Kiểm tra móc bàn phím ngày 23/12/2026

Các lệnh sau bật móc thật, gõ vào cửa sổ do chính chúng mở và dừng khi cửa sổ mất tiêu điểm. Không dùng máy trong lúc chạy.

- `dist/Tests.exe LiveHook` đạt 129/129 trên mã của 1.6.1 ngày 23/12/2026. `dist/Tests.exe LiveText <tệp văn bản> <hạt giống>` đạt 66/66 với 3.118 phím (văn bản tiếng Việt, hạt giống 17, và tiếng Anh, hạt giống 18) trước khi đổi cách theo dõi ô nhập ở D-019, chưa chạy lại. Cửa sổ thử phải ở phía trước. Nếu Windows không cho nó tự lên thì nhấp nút của nó trên thanh tác vụ trong 5 giây đầu. LiveHook gõ vào TextBox và RichTextBox với dấu cách, Enter, ngoặc, chữ số, địa chỉ email, Backspace, Caps Lock, cùng một TextBox tự hoàn thành và một ô chuyển thành chỉ đọc khi đang để yên. Tắt phần xử lý gợi ý thì phép thử tự hoàn thành ra "tieếng", đúng lỗi cũ.
- `dist/Tests.exe LiveEnter 40 15` gõ các dòng ngắn, chữ đầu dòng đến 15 ms sau Enter: 0/80 dòng sai. Bản 1.6.0 sai 76/80 ở 15 ms và 5/80 ở 45 ms. `dist/Tests.exe LiveReady 60` đo sau bao lâu ô nhập được nhận lại: trung vị 10 ms, lâu nhất 31 ms.
- `dist/Tests.exe LiveOmnibox <chrome.exe hoặc msedge.exe>` đạt 11/11 trên Chrome và Edge với hồ sơ tạm.
- `dist/Tests.exe Soak 9000 1` lặp riêng lời gọi lấy ô đang có tiêu điểm. Giữ phần tử đó để lại khoảng 2 KB bộ nhớ native mỗi lần ở nhịp của ứng dụng, dọn rác không lấy lại được. Các bước khác của một lần dò không tốn thêm. Đọc thuộc tính mà không giữ phần tử (`CacheRequest`, `AutomationElementMode.None`) để lại 420 KB trong khi cách cũ để lại 3.652 KB, còn không hỏi gì thì 276 KB.
- `dist/Tests.exe Watch 60 0` theo dõi tiêu điểm như ứng dụng nhưng không cài móc bàn phím, đếm số lần dò. Số cuối là khoảng cách giữa các cú nhấp chuột giả, 0 là không nhấp. X-Typing nghe sự kiện đổi tiêu điểm, dò đầy đủ khoảng sáu lần trong giây đầu sau khi có gì đó đổi, rồi chỉ liếc ba thuộc tính (định danh, ô mật khẩu, chỉ đọc) 2 đến 4 lần mỗi giây (D-018, D-019). Đo cạnh nhau 30 phút trong lúc dùng máy bình thường, từ phút 10 đến phút 30: không dò tăng 0 MB, bản này 0,6 MB, 1.6.0 tăng 4,6 MB, dò liên tục như 1.4.0 tăng 4,7 MB. Mười phút đầu cả ba cách có dò đều tăng nhanh hơn, khoảng 5 MB trong năm phút.

## Kiểm tra ô nhập ngày 21/12/2026

D-005 mở rộng UI Automation cho vùng soạn có TextPattern xác nhận được phép sửa, kiểm tra trạng thái chỉ đọc và phân biệt các ô dùng chung HWND bằng RuntimeId. Khi nhấp chuột hoặc chuyển ô bằng Tab, bộ gõ yêu cầu nhận diện lại mà không đợi hết chu kỳ 65 ms. Nếu mất tiêu điểm trong lúc kiểm tra, phím có thể đi thẳng đến ứng dụng mà chưa được ghép dấu.

- Windows Forms đạt 29 kiểm tra trên 9 loại điều khiển. TextBox, nhiều dòng, RichTextBox và ComboBox có ô nhập nhận đúng “tiếng việt”. Danh sách chỉ chọn, mật khẩu, hai ô chỉ đọc và nút không nhận xử lý.
- Chrome và Edge mỗi trình duyệt đạt 9/9 trường hợp. Văn bản, tìm kiếm, textarea, contenteditable có và không có role textbox nhận đúng “tiếng việt”. Password, readonly, select và button bị loại.
- Chạy lại trên máy Windows tương tác bằng `pwsh -File build.ps1`, rồi `dist/Tests.exe LiveFields` và giữ cửa sổ thử ở trước. Xem dist/fields.log. Với trình duyệt, chạy `dist/Tests.exe BrowserFields` rồi mở ngay tests/fields.html ở cửa sổ riêng và giữ tiêu điểm trong trang. Chỉ chạy trên trang thử cục bộ. Các phép thử gọi trực tiếp bộ xử lý từng phím tieengs vieetj và gửi kết quả qua SendInput. Không kiểm tra đường đi từ bàn phím vật lý tới hook.
- Chưa xác nhận Word, Excel, Zalo, AutoCAD, Revit, Remote Desktop, Terminal và các ứng dụng chạy quyền cao bằng bộ thử này. Không dùng gõ trực tiếp trên trường bí mật.

## Thử nhanh ô web và chat trên Windows

Sau khi chạy `.\build.ps1 Test`, chạy `dist\Tests.exe LiveWeb "C:\Program Files\Google\Chrome\Application\chrome.exe"` hoặc thay đường dẫn bằng tệp msedge.exe. Chạy riêng từng lượt khi không dùng bàn phím, chuột. Cửa sổ phải ở phía trước. Nếu mất tiêu điểm thì lượt thử chưa hợp lệ.

Bài thử dùng hồ sơ mới và trang cục bộ `tests/web-chat.html`. Mỗi phím mô phỏng đều được kiểm tra đích theo tiến trình, cửa sổ và tiêu đề. Câu thử là `tooi gox tieengs vieetj webchat zalo`. Bảy ô nhận chữ gồm input, search, combobox, textarea và ba dạng contenteditable. Kiểm tra thêm trạng thái bộ gõ tại ô mật khẩu, ô chỉ đọc và danh sách chọn. Không gõ vào ba ô này.

Các bài trong `tests/Tests.cs` kiểm riêng quyết định cho phép gõ với tên tiến trình Zalo, ZaloHelper, ZaloExecutable và chrome. Chỉ Zalo với lớp Chrome_WidgetWin_ được dùng ngoại lệ khi thiếu loại ô. Ô mật khẩu và chỉ đọc vẫn bị loại. Các bài này chưa xác minh được giao diện Zalo Desktop thật.
