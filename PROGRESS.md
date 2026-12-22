# X-Typing

Cập nhật ngày 23/12/2026. Nhánh fix/focus-memory, đích: claude/phone-shop-mvp. PR #14 (1.5.0), #15 (nâng khung) và #16 (1.6.0) đã merge.

## Đang làm

Phiên bản 1.5.0: từ không phải tiếng Việt trở về phím gốc (D-011), viết hoa đầu câu, từ trùng hai tiếng theo ngữ cảnh, Backspace xóa từng chữ (D-012), bật tiếng Việt thì ưu tiên tiếng Việt (D-013), sửa chính tả theo xác suất (D-014), móc bàn phím chạy luồng riêng. Số đo ở docs/ENGINE.md, phát hiện ở docs/ops/AUDIT-STATUS.md. Đã merge, chưa phát hành.

Phiên bản 1.6.0, chưa phát hành: trợ lý AI soát cả câu, nhật ký, máy nhận báo cáo `server/report.py` (D-015, D-016, D-017). Đã qua ba lượt rà độc lập (bảo mật, tính đúng, bản sửa), phát hiện đã sửa. Chi tiết ở docs/AGENT.md. Nhánh này bớt số lần hỏi UI Automation vì nó để lại bộ nhớ (AUD-PERF-001, D-018).

## Tiếp theo

1. Chủ dự án merge PR của fix/focus-memory (guard chặn agent merge).
2. Ký và đăng v1.6.0 (gồm cả 1.5.0): `python3 build.py Sign` cần khóa riêng của chủ dự án. EXE dựng trên máy này chưa ký.
3. Thử tay trong Word, Excel, Zalo, AutoCAD, Firefox, Windows Terminal: chưa thử với 1.5.0. Với 1.6.0, chạy `dist/Tests.exe LiveHook` từ một cửa sổ PowerShell: chưa chạy được.
4. Đo bộ nhớ của 1.6.0 sau một ngày dùng thật, không quá 300 MB (AUD-PERF-001).

## Quyết định

- D-001 đến D-018 trong docs/autopilot/DECISIONS.md. Bộ gõ Windows WinForms trên .NET Framework 4.8, chỉ tiếng Việt Telex.
- Cập nhật OTA chỉ cài khi chữ ký khớp khóa nhúng. Khóa riêng do chủ dự án giữ, không nằm trong kho.

## Bàn giao phiên

- Latest trên GitHub là v1.4.0. release-check còn thiếu BLUEPRINT.md và GO-NO-GO (docs/INPUT-RC1.md).
- Danh sách từ và văn bản dùng để đo không nằm trong kho vì giấy phép; nguồn ghi ở docs/ENGINE.md.
- Kiểm tra bằng `python3 build.py All` hoặc `pwsh -File ./build.ps1`, và `python3 .xtemplates/scripts/xt.py ci-check`.
- Mốc gốc trước khi thay ứng dụng web là `8a4fe99`.
