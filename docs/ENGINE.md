# Thiết kế và kiểm thử X-Typing

Ngày đối chiếu 20/12/2026.

## Chọn từ

1. Giữ tối đa 24 phím chữ của từ đang nhập. Mỗi phím tạo lại ứng viên Telex, tách phụ âm đầu, cụm nguyên âm và âm cuối. Chọn vị trí dấu sau khi biết cụm nguyên âm. Phím lùi bỏ một phím gốc.
2. Quy tắc người dùng được xét trước, rồi danh sách từ tiếng Anh trong `Foreign.cs` (D-010), mọi từ còn lại đọc theo Telex. Chữ không dấu có thể thành tiếng Việt không bị tự sửa. `Session` nhớ 16 từ đã kết thúc để Backspace qua dấu phân cách mở lại từ. Không có chế độ tiếng Anh; Ctrl+Space chỉ tắt hoặc bật tiếng Việt (D-009). Khi gặp dấu phân cách, `Correction.cs` chỉ xử lý từ sai cấu trúc âm tiết: thử gộp phím lặp, bỏ, đảo hoặc đổi sang phím cạnh, chỉ nhận ứng viên có trong danh sách âm tiết thông dụng tự soạn (không nhúng Viet74K vì giấy phép GPL). Trên Viet74K, 77 trong 9.065 chuỗi gõ đúng sẽ bị sửa, phần lớn là từ mượn hoặc tên dân tộc.
3. So sánh tiền tố chung và chỉ ghi lại phần đuôi thay đổi. Giữ bảng mã trong suốt một từ. Đổi vùng nhập, bấm chuột, dùng phím tắt hoặc đổi chế độ sẽ xóa trạng thái ghép.
4. Gợi ý dùng cách hiểu phím Telex, đảo các lỗi có đối chiếu từ tiếng Anh, nhóm tiếng Việt cùng chữ nền, các dấu khả dĩ và một thao tác thêm, bớt, đổi hoặc đảo chữ. Tối đa sáu lựa chọn mỗi cột. Nên thêm tên riêng và thuật ngữ vào từ điển riêng. Không lưu lịch sử để xếp hạng.
5. Dữ liệu gõ giữ dưới Unicode trước khi xuất. Tên font là dấu hiệu chọn bảng mã. Khi chuyển văn bản dán, ưu tiên dấu hiệu đặc thù theo từng từ rồi xét ngữ cảnh toàn đoạn. Dùng nguồn thủ công cho các mã có hình thức trùng nhau.

## Tích hợp Windows

Ứng dụng WinForms dùng phiên ghép từ riêng cho ô nội bộ và ô ngoài. Tự bật gõ ngoài khi mở ứng dụng, có thể tắt ở khay hệ thống. Dùng UI Automation trên luồng khác để kiểm tra loại ô và tên font, tránh gọi nhà cung cấp giao diện trong hàm nhận phím. Bỏ qua phím tổng hợp, ô chỉ đọc, trường mật khẩu và giao diện không xác nhận được trong chế độ tự động. Windows Terminal, console và cửa sổ Chromium của Zalo tự nhận phím kể cả khi không thấy ô Edit. Ctrl+Alt+F8 dành cho cửa sổ đặc biệt khác. Không dùng cho lời nhắc bí mật. Thời gian chờ xác định ô đích sau thao tác đổi cửa sổ có thể khiến những phím đầu giữ nguyên. Bộ gõ ngoài hoạt động với phím A–Z có ánh xạ Latin tương ứng. Cửa sổ có quyền cao hơn hoặc tự vẽ có thể không nhận đầu vào.

Gợi ý bên ngoài yêu cầu bật thêm tùy chọn trong giao diện. Khi chọn, kiểm tra lại cửa sổ, trường, vị trí, nguyên văn và vùng vừa chọn. Không đọc toàn tài liệu và không dùng clipboard để thay từ. Tính năng phụ thuộc độ chính xác của UI Automation từng ứng dụng.

## Kiểm thử

Chạy `pwsh -File ./build.ps1` để kiểm tra biên dịch, kết quả từng phím, lùi phím, ưu tiên ngôn ngữ, mã hóa hai chiều, từ trộn mã, giới hạn kiểu ô và Windows Forms. Kiểm thử UI dùng cửa sổ thử ẩn, chọn nút trong bảng gợi ý, xác nhận chỉ một từ thay đổi, hoàn tác, kiểm tra khi văn bản gốc đã đổi.

Trước khi phát hành rộng, thử thủ công trên từng phiên bản ứng dụng đích với văn bản mẫu.

| Thao tác | Kết quả mong đợi |
| --- | --- |
| Bật gõ hệ thống, vào Notepad với ENG US, nhập `Tooi cos two files` | Tôi có two files |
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

## Kiểm tra ô nhập ngày 21/12/2026

D-005 mở rộng UI Automation cho vùng soạn có TextPattern xác nhận được phép sửa, kiểm tra trạng thái chỉ đọc và phân biệt các ô dùng chung HWND bằng RuntimeId. Khi nhấp chuột hoặc chuyển ô bằng Tab, bộ gõ yêu cầu nhận diện lại mà không đợi hết chu kỳ 65 ms. Nếu mất tiêu điểm trong lúc kiểm tra, phím có thể đi thẳng đến ứng dụng mà chưa được ghép dấu.

- Windows Forms đạt 29 kiểm tra trên 9 loại điều khiển. TextBox, nhiều dòng, RichTextBox và ComboBox có ô nhập nhận đúng “tiếng việt”. Danh sách chỉ chọn, mật khẩu, hai ô chỉ đọc và nút không nhận xử lý.
- Chrome và Edge mỗi trình duyệt đạt 9/9 trường hợp. Văn bản, tìm kiếm, textarea, contenteditable có và không có role textbox nhận đúng “tiếng việt”. Password, readonly, select và button bị loại.
- Chạy lại trên máy Windows tương tác bằng `pwsh -File build.ps1`, rồi `dist/Tests.exe LiveFields` và giữ cửa sổ thử ở trước. Xem dist/fields.log. Với trình duyệt, chạy `dist/Tests.exe BrowserFields` rồi mở ngay tests/fields.html ở cửa sổ riêng và giữ tiêu điểm trong trang. Chỉ chạy trên trang thử cục bộ. Các phép thử gọi trực tiếp bộ xử lý từng phím tieengs vieetj và gửi kết quả qua SendInput. Không kiểm tra đường đi từ bàn phím vật lý tới hook.
- Chưa xác nhận Word, Excel, Zalo, AutoCAD, Revit, Remote Desktop, Terminal và các ứng dụng chạy quyền cao bằng bộ thử này. Không dùng gõ trực tiếp trên trường bí mật.
