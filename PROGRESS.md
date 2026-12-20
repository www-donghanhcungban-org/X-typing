# X-Typing

Cập nhật ngày 20/12/2026. Nhánh feat/windows-telex.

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
