# X-Typing

Cập nhật ngày 23/12/2026. Nhánh fix/focus-memory, đích: claude/phone-shop-mvp. PR #14 (1.5.0), #15 (nâng khung) và #16 (1.6.0) đã merge.

## Đang làm

LiveHook chạy lại sau sửa đạt 129/129 với cửa sổ thử ở phía trước. Một số lượt trước mất tiêu điểm, có lượt không sửa được “sữa nhà” thành “sửa nhà” khi thử soát câu. Theo dõi thêm khi chuyển ứng dụng giữa lúc chờ soát câu.

27/12/2026 · Nhánh `fix/web-chat-input`, mã `bef8f5f`. Đã sửa AUD-CODE-019 và AUD-CODE-020. Gate-fast đạt 2.319 bài và 5 bài máy chủ, UI đạt 2.781 bài, Fuzz 10000 27 không có phiên hỏng. [LiveWeb](docs/ENGINE.md#thử-nhanh-ô-web-và-chat-trên-windows) đạt trên Chrome và Edge với 7 ô nhập và 3 ô loại trừ mỗi trình duyệt. Thử bằng phím mô phỏng trên trang cục bộ. Đã kiểm tra quy tắc Zalo bằng test, chưa gõ vào Zalo Desktop thật. Bản sửa dùng cục bộ, chưa ký hoặc phát hành OTA.

Phiên bản 1.5.0: từ không phải tiếng Việt trở về phím gốc (D-011), viết hoa đầu câu, từ trùng hai tiếng theo ngữ cảnh, Backspace xóa từng chữ (D-012), bật tiếng Việt thì ưu tiên tiếng Việt (D-013), sửa chính tả theo xác suất (D-014), móc bàn phím chạy luồng riêng. Số đo ở docs/ENGINE.md, phát hiện ở docs/ops/AUDIT-STATUS.md. Không phát hành riêng, nằm trong 1.6.0.

Phiên bản 1.6.0, chủ dự án phát hành ngày 23/12/2026 từ `80dee96`: trợ lý AI soát cả câu, nhật ký, máy nhận báo cáo `server/report.py` (D-015, D-016, D-017). Đã qua ba lượt rà độc lập (bảo mật, tính đúng, bản sửa), phát hiện đã sửa. Chi tiết ở docs/AGENT.md.

Phiên bản 1.6.1 (nhánh này): chữ đầu dòng gõ nhanh sau Enter không còn mất viết hoa (AUD-CODE-018), theo dõi ô nhập ít tốn bộ nhớ hơn (AUD-PERF-001, D-018, D-019).

## Tiếp theo

1. Chủ dự án merge PR của fix/focus-memory (guard chặn agent merge).
2. Phát hành 1.6.1 sau khi merge: trên nhánh chính đã cập nhật chạy `python3 build.py All`, rồi chủ dự án chạy `python3 build.py Sign`.
3. Thử tay trong Word, Excel, Zalo, AutoCAD, Firefox, Windows Terminal: chưa thử với 1.5.0 và 1.6.0. LiveHook của 1.6.1 đã đạt trên cửa sổ thật; LiveText cần chạy lại sau D-019.
4. Đo bộ nhớ của 1.6.1 sau một ngày dùng thật, không quá 300 MB (AUD-PERF-001).

## Quyết định

- D-001 đến D-019 trong docs/autopilot/DECISIONS.md. Bộ gõ Windows WinForms trên .NET Framework 4.8, chỉ tiếng Việt Telex.
- Cập nhật OTA chỉ cài khi chữ ký khớp khóa nhúng. Khóa riêng do chủ dự án giữ, không nằm trong kho.

## Bàn giao phiên

- Latest trên GitHub là v1.6.0; tệp tải về khớp bản đã ký. Gặp lỗi nặng thì `gh release edit v1.6.0 --prerelease` để dừng tự cập nhật. release-check còn thiếu BLUEPRINT.md và GO-NO-GO (docs/INPUT-RC1.md).
- Danh sách từ và văn bản dùng để đo không nằm trong kho vì giấy phép; nguồn ghi ở docs/ENGINE.md.
- Kiểm tra bằng `python3 build.py All` hoặc `pwsh -File ./build.ps1`, và `python3 .xtemplates/scripts/xt.py ci-check`.
- Mốc gốc trước khi thay ứng dụng web là `8a4fe99`.
