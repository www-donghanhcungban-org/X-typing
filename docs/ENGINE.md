# Thiết kế và kiểm thử X-Typing

Ngày đối chiếu 20/12/2026.

## Chọn từ

1. Giữ tối đa 24 phím chữ của từ đang nhập. Mỗi phím tạo lại ứng viên Telex, tách phụ âm đầu, cụm nguyên âm và âm cuối. Chọn vị trí dấu sau khi biết cụm nguyên âm. Phím lùi bỏ một phím gốc.
2. Quy tắc người dùng được xét trước. Chế độ tự động bảo vệ từ tiếng Anh dễ nhầm. Một số từ như `sex` và `its` có thể thành “sẽ” và “ít” sau tín hiệu tiếng Việt. Ứng viên sai cấu trúc âm tiết trả về chuỗi phím ban đầu.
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
