# X-Typing

Cập nhật ngày 21/12/2026. Nhánh fix/phrase-context.

## Đang làm

Kiểm tra bản Windows và chức năng chọn lại từ dưới con trỏ.

## Tiếp theo

Thử bộ gõ và nhận diện font trong các trình soạn thảo theo docs/ENGINE.md.

## Quyết định

- D-001. Thay ứng dụng web bằng bộ gõ Windows. Giữ lịch sử và khung X-Templates. Không động tới máy chủ hoặc dữ liệu bên ngoài kho.
- D-002. Dùng WinForms trên .NET Framework 4.8 để có một tệp thực thi. Kiểm tra ứng dụng Windows trên runner Windows và kiểm tra khung trên Linux. Gỡ cấu hình nghiệm thu, xem trước và phụ thuộc riêng của gói web cũ.
- D-003. Bộ gõ ngoài và gợi ý ngoài là hai tùy chọn trong phiên. Dùng từ điển cục bộ và kiểm tra lại vị trí trước khi thay từ.

## Bàn giao phiên

- Mốc gốc trên nhánh chính trước thay đổi là `8a4fe99`. PR #3 giữ lịch sử để có thể hoàn tác.

- Kiểm tra bằng `pwsh -File ./build.ps1` và `python3 .xtemplates/scripts/xt.py ci-check`. Hướng dẫn sử dụng trong README.md.
- Kiểm thử tích hợp với các ứng dụng khác cần máy Windows tương tác. Ma trận thử và các giới hạn nằm trong docs/ENGINE.md.
- Khi cần quay lại phiên bản trước, hoàn tác thay đổi bằng Git. Không sửa lịch sử.

### Việt / Anh thủ công · 21/12/2026
- D-001 trong docs/autopilot/DECISIONS.md. Ctrl+Space chuyển V/E, tự động nhận tiếng Anh tùy chọn ở khay.
- pwsh -File build.ps1 đạt 1245/1245. Quét Viet74K còn 553 chuỗi khác nguồn, xem docs/ENGINE.md.
- Chưa thử phím tắt toàn hệ thống với ứng dụng ngoài. Thư mục dự án lồng chưa được Git theo dõi, chưa commit.

### Ô nhập · D-005 · 21/12/2026
- Build đầy đủ đạt 1311/1311, ci-check đạt 5 workflow. Thử trực tiếp Windows Forms, Chrome, Edge trên 27 trường hợp. Xem docs/ENGINE.md.
- Git vẫn coi thư mục hiện tại là chưa theo dõi, thiếu BLUEPRINT.md. Không đưa các xóa tệp ở thư mục cha vào commit.

### 1.3.0 RC1 · D-006
- Đã cài thử và chạy nền. Kết quả, giới hạn, đường lui và tình trạng NO-GO nằm trong docs/INPUT-RC1.md.
- C-001 giai đoạn 1 đang hoạt động. Chưa phát hành trên GitHub.

### Chỉ gõ tiếng Việt · D-009 · 22/12/2026
- Bỏ chế độ Anh và Ctrl+Space, thêm tự sửa từ sai (src/Correction.cs). Sửa quýt/Quỳnh, lỗi build.py không chạy được test, font popup không giải phóng.
- `python3 build.py All` đạt 1317/1317. Chưa thử gõ qua hook với ứng dụng ngoài. Chưa commit (thư mục vẫn chưa được Git theo dõi). Nguồn cũ ở dist/backup-before-vi-only.
- Còn treo: bản đang chạy chiếm khoảng 778 MB, chưa tái hiện được.

- 22/12/2026: xóa toàn bộ dữ liệu tiếng Anh, thêm lại Ctrl+Space để tắt/bật tiếng Việt (thay phần "bỏ Ctrl+Space" ở trên). Nguồn trước đó ở dist/backup-before-remove-english.
- 22/12/2026: audit, xem docs/AUDIT-2026-12-22.md. build.py All 1323/1323. Việc kế: đưa dự án về gốc kho Git.
