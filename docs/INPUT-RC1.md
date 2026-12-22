# X-Typing 1.3.0 RC1 · 21/12/2026

**Đã cài thử trên máy, chưa phát hành công khai.** Tệp chạy tại `C:\X-Enterprise\X-Typing.exe`. Phiên bản sản phẩm 1.3.0-rc.1, số assembly 1.2.99.0 để trình cập nhật có thể nhận bản ổn định 1.3.0. SHA-256 `4DB750E90E911E07E6EB6DF62A50D5892E7BDEC791A7352572948DF3CDCD3946`.

## Kiểm tra

Bộ thử đưa từng phím của `tieengs vieetj` vào bộ xử lý rồi kiểm tra văn bản trong ứng dụng. Cách này kiểm tra nhận diện, ghép, xóa và xuất chữ. Chưa kiểm tra toàn bộ đường đi từ bàn phím vật lý qua hook. Các ứng dụng Office, AutoCAD, Zalo và Notepad được thử trong quá trình sửa. Windows Forms, Chrome và Edge đã thử lại sau khi đóng gói RC1.

| Ứng dụng | Kết quả |
| --- | --- |
| Word | Tài liệu trắng nhận “Tiếng việt”. Word tự viết hoa chữ đầu. |
| Excel | Trước sửa chỉ còn “t” khi chuyển từ lưới EXCEL7 sang EXCEL6. Sau sửa nhìn thấy “tiếng việt” ở chế độ gõ thẳng, F2 và thanh công thức. Không chuyển tiếp từ khi đổi cửa sổ hoặc đổi ô bằng chuột. |
| PowerPoint | Ô tiêu đề được báo là Image có vùng văn bản sửa được. Sau sửa hiển thị “Tiếng việt”. |
| AutoCAD 2026 | MTEXT và vùng vẽ cùng HWND. Nhận được bảng công cụ MTEXT trong giao diện thử, không nhận bảng Home. Có xuất chữ vào bản vẽ trắng. Không đọc lại được đầy đủ dấu qua UIA, chưa xác minh khi ẩn ribbon hoặc đổi bố cục. Không lưu bản vẽ. |
| Zalo | Ô trống sau Ctrl+F nhận đúng “tiếng việt”. Chưa xác nhận khung chat. Không gửi tin. |
| Windows 11 Notepad | Trước sửa có thể mất chữ khi gõ nhanh. Hai lượt, mỗi lượt 5 cụm liên tiếp, đọc lại đủ chữ và dấu sau sửa. Chỉ áp dụng cách gửi theo thứ tự cho RichEditD2DPT trong Notepad. |
| Windows Forms | 29 kiểm tra trên 9 loại ô, 0 lỗi. |
| Chrome, Edge | Mỗi trình duyệt nhận đúng 9/9 loại ô và ghép đúng 5/5 ô cho phép nhập. |
| Firefox | Trang thiết lập lần đầu giữ tiêu điểm. Chưa đo được các ô thử. |
| Revit | Không tìm thấy Revit.exe khi quét ổ C. Đường dẫn đăng ký Revit 2024 không có tệp thực thi. |
| LM Studio | Đang chạy --run-as-service. Mở lại không cung cấp cửa sổ có thể thử. Giữ dịch vụ đang chạy. |

## Bằng chứng và kiểm tra lại

- `pwsh -File build.ps1` đạt 1330/1330. `python3 .xtemplates/scripts/xt.py ci-check` đạt 5 workflow. Chưa có kết quả CI từ GitHub cho RC1.
- `dist/Tests.exe LiveFields` ghi dist/fields.log. Với trình duyệt xem hướng dẫn trong ENGINE.md. Các lần mất tiêu điểm phải chạy lại, không tính là đạt.
- `dist/Tests.exe Corpus dist/Viet74K.txt` còn 553/9065 chuỗi khác nguồn, gồm 11/7632 âm tiết qua bộ lọc. Không dùng kết quả này để khẳng định hỗ trợ toàn bộ tiếng Việt.
- Quyết định D-006 trong docs/autopilot/DECISIONS.md. Xem các ca kiểm tra trong tests/Fields.cs.
- Để quay lại, thoát hoàn toàn X-Typing, giữ bản RC1 ở tên khác, sao chép `C:\X-Enterprise\X-Typing.exe.before-1.3-RC1-20261221200915.bak` về tên X-Typing.exe rồi chạy lại với --tray.

## Chưa đủ điều kiện phát hành

C-001 đang ở giai đoạn 1, giai đoạn 2–3 bị khóa. release-check NO-GO do thiếu BLUEPRINT.md, sổ audit, cây Git không sạch và lệnh acceptance bị guard chặn. Không thay đổi chính sách cổng. Tệp dự án nằm trong thư mục con chưa được Git theo dõi, còn các tệp ở gốc Git báo đã xóa. Không commit hay đưa các thay đổi đó lên GitHub. Chưa có quyết định GO-NO-GO được ký.
