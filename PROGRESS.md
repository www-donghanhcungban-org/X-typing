# X-Typing

Cập nhật ngày 22/12/2026. Nhánh feat/free-marking (đích: claude/phone-shop-mvp).

## Đang làm

Phiên bản 1.3.0: chỉ cài cập nhật có chữ ký. Nhánh `feat/free-marking`: giữ từ tiếng Anh (D-010) và thêm dấu sau khi gõ xong, `python3 build.py All` đạt 1621/1621, chưa thử trên ứng dụng thật.

## Tiếp theo

1. Chủ dự án chạy `python3 build.py Keygen`, commit `src/UpdateKey.cs`, rồi phát hành theo README (mục Phát hành).
2. Thử gõ trên Word, Excel, Zalo, AutoCAD, trình duyệt theo docs/ENGINE.md trước khi phát hành.
3. Lỗi mức Vừa còn mở, đều chưa tái hiện: xem docs/AUDIT-2026-12-22.md.

## Quyết định

- D-001 đến D-009 trong docs/autopilot/DECISIONS.md. Bộ gõ Windows WinForms trên .NET Framework 4.8, chỉ tiếng Việt Telex.
- Cập nhật OTA chỉ cài khi chữ ký khớp khóa nhúng. Khóa riêng do chủ dự án giữ, không nằm trong kho.

## Bàn giao phiên

- Latest trên GitHub vẫn là v1.2.1. Chưa phát hành 1.3.0. release-check còn thiếu BLUEPRINT.md, sổ audit và GO-NO-GO (docs/INPUT-RC1.md).
- Thư mục `X-typing/` trong gốc kho là bản sao cũ chưa theo dõi, chỉ khác hai tệp tài liệu. Trong `X-typing/dist` có bản sao lưu nguồn. Chưa xóa.
- Kiểm tra bằng `python3 build.py All` hoặc `pwsh -File ./build.ps1`, và `python3 .xtemplates/scripts/xt.py ci-check`.
- Mốc gốc trước khi thay ứng dụng web là `8a4fe99`.
