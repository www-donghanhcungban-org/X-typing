# AUDIT-STATUS — X-Typing

> Cập nhật: 2026-12-23 · Báo cáo gần nhất: `docs/ops/AUDIT-REPORT-2026-12-23.md`

> SHA là gốc trên nhánh chính (máy kiểm yêu cầu); mã thật sự được rà là `c3a5053` trên nhánh feat/perfect-typing.

## Nhóm

| # | Mã | Nhóm | Trạng thái | SHA | Ngày | Ghi chú |
|---|---|---|---|---|---|---|
| 1 | ARCH | Kiến trúc & ranh giới | rút gọn | 836b1cf | 2026-12-23 | đọc mã src; thiếu lint-imports |
| 2 | SEC | Bảo mật | rút gọn | 836b1cf | 2026-12-23 | khóa trong lịch sử git bằng grep; thiếu gitleaks, semgrep nên chưa quét đầy đủ |
| 3 | CODE | Chất lượng mã | đã quét | 836b1cf | 2026-12-23 | ba lượt review độc lập và mọi phép thử ở docs/ENGINE.md |
| 4 | TEST | Kiểm thử | đã quét | 836b1cf | 2026-12-23 | chưa đo độ phủ dòng |
| 5 | PERF | Hiệu năng | rút gọn | 836b1cf | 2026-12-23 | chỉ bộ nhớ và luồng móc phím |
| 6 | A11Y | A11y & UX | rút gọn | 836b1cf | 2026-12-23 | xem ảnh chụp cửa sổ chính; chưa thử trình đọc màn hình |
| 7 | DEP | Phụ thuộc | rút gọn | 836b1cf | 2026-12-23 | không có gói ngoài; thiếu osv-scanner |
| 8 | CI | CI/CD | rút gọn | 836b1cf | 2026-12-23 | xt.py ci-check; thiếu actionlint, zizmor |
| 9 | DOC | Tài liệu | rút gọn | 836b1cf | 2026-12-23 | README, ENGINE, PROGRESS đối chiếu với mã; chưa kiểm liên kết |
| 10 | DATA | Dữ liệu | N/A |  |  | không có CSDL, migration hay schema (xt.py audit plan) |
| 11 | CFG | Cấu hình & bí mật | rút gọn | 836b1cf | 2026-12-23 | registry và words.txt; thiếu gitleaks |
| 12 | XFEAT | Thống nhất chéo tính năng | đã quét | 836b1cf | 2026-12-23 | ô soạn và móc phím dùng chung Session, Sentence |
| 13 | HAR | Harness & quy trình agent | rút gọn | 836b1cf | 2026-12-23 | xt.py doctor, progress-check; thiếu BLUEPRINT.md |

## Phát hiện

| ID | Mức | Trạng thái | Tóm tắt | Bằng chứng | Gate | Ghi chú |
|---|---|---|---|---|---|---|
| AUD-CODE-001 | 🔴 | đã sửa | Từ tiếng Anh bị biến dạng khi gõ xong | đo được: `Tests.exe Corpus` 1.4.0 hỏng 1.539/9.868 từ thông dụng; nay 21 | `python3 build.py All` | ed810a5 |
| AUD-CODE-002 | 🔴 | đã sửa | Gõ w sau uu, ui ra từ khác: cuuws ra cứ, guiwr và nguiwr không ra gửi, ngửi | đo được: `Tests.exe Exhaustive` | `python3 build.py All` | 4401437 |
| AUD-CODE-003 | 🔴 | đã sửa | vả, trán, quét, hán, môn, úp bị giữ thành tiếng Anh | đo được: review độc lập gõ `vaats var` ra vất var | `python3 build.py All` | 4401437 |
| AUD-CODE-004 | 🟠 | đã sửa | Enter trong ô soạn và ô Gõ nhanh không trả lại phím gốc | đo được: gửi WM_KEYDOWN, `kool` ra kôl | tay: `dist/Tests.exe LiveHook` | 4401437 |
| AUD-CODE-005 | 🟠 | đã sửa | Ô có gợi ý (thanh địa chỉ, Excel, Edit): phím xóa giả xóa gợi ý thay vì chữ | đo được: `Tests.exe LiveHook` với phần sửa tắt ra tieếng; Excel và Firefox chưa thử thật | tay: `dist/Tests.exe LiveOmnibox <chrome.exe>` | ed810a5 |
| AUD-CODE-006 | 🟠 | đã sửa | Khẩu ngữ howng, dzoo, ahf bị đổi hoặc trả về phím gốc | đo được: review độc lập, bản trước đó giữ hơng, dzô | `python3 build.py All` | 4401437 |
| AUD-CODE-007 | 🟢 | đã sửa | Shift+Space không kết thúc từ | suy luận: VkKeyScanEx trả trạng thái shift 0 cho dấu cách | `python3 build.py All` | 4401437 |
| AUD-CODE-008 | 🟢 | chấp nhận | Từ mở đầu một câu tiếng Anh có thể đọc theo Telex: This ra Thí | đo được: `Tests.exe Text` 173/30.482 từ khác bản gốc trong Alice in Wonderland |  | chủ: chủ dự án; hạn: 2027-06-30; F9 hoặc Ctrl+Space |
| AUD-CODE-009 | 🔴 | đã sửa | Bản nháp 1.5.0: từ trong nháy đơn bị đổi, 'cháo' thành 'chaos'; ko bể thành ko beer | đo được: review độc lập lần hai chạy trên `beac575` | `python3 build.py All` | 5bf244c |
| AUD-CODE-010 | 🟠 | đã sửa | Bản nháp 1.5.0: viết hoa nhầm giữa từ sau Backspace, sau Enter chọn gợi ý và khi con trỏ đã dời | đo được: `Songs`, Backspace, `g` ra SónG; phần sau Enter chỉ suy từ mã | `python3 build.py All` | 5bf244c |
| AUD-CODE-011 | 🟢 | chấp nhận | Email có dấu chấm ở đầu dòng bị viết hoa: John.doe@ | đo được: review độc lập lần hai |  | chủ: chủ dự án; hạn: 2027-06-30; đã ghi trong README |
| AUD-CODE-012 | 🔴 | đã sửa | Từ tiếng Việt thật mà từ điển thiếu bị đổi thành từ khác: khẽ khàng ra khẽ kháng, đậu phọng ra đậu phộng | đo được: review độc lập lần ba trên `1a62a07` gõ lại 58.843 cụm từ, 381 cụm bị đổi; nay 100 từ | `python3 build.py All` (danh sách Phrases) | c3a5053 |
| AUD-CODE-013 | 🔴 | đã sửa | 47 từ tiếng Anh hiếm che từ tiếng Việt trùng phím: pits tông, xe cút kits | đo được: review độc lập lần ba | `python3 build.py All` (danh sách Phrases) | c3a5053 |
| AUD-CODE-014 | 🔴 | đã sửa | Sapa ra Sâp, WC ra ƯC, SATA ra SÂT | đo được: review độc lập lần ba | `python3 build.py All` | c3a5053 |
| AUD-CODE-015 | 🟠 | đã sửa | Tên riêng, tiếng lóng, foo và oxi bị đoán thành từ khác; Terminal giữ chữ hỏng maịd thay vì masjid | đo được: review độc lập lần ba | `python3 build.py All` | c3a5053 |
| AUD-CODE-016 | 🟢 | đã sửa | Sau khi Backspace trả lại chữ cũ thì từ đó không gõ tiếp được | đo được: review độc lập lần ba, bieet, Backspace, s ra biêts | `python3 build.py All` | c3a5053 |
| AUD-CODE-017 | 🟢 | chấp nhận | gas, room, dawn vẫn thắng gá, rôm, dăn khi từ đứng trước không giúp phân biệt | đo được: `Tests.exe Text` trên 58.843 cụm từ |  | chủ: chủ dự án; hạn: 2027-06-30; F9 hoặc từ điển cá nhân |
| AUD-CODE-018 | 🟠 | đã sửa | Gõ nhanh ngay sau Enter trong ô nhiều dòng: chữ đầu dòng không viết hoa, có khi cả từ ra tooi | đo được: `Tests.exe LiveEnter 40 15` sai 76/80 dòng ở 1.6.0, 0/80 sau khi sửa. Trang web, Word và Zalo vẫn phải chờ dò lại, chưa đo | tay: `dist/Tests.exe LiveEnter 40 15` | #17 |
| AUD-PERF-001 | 🟠 | mở | UI Automation để lại bộ nhớ native mỗi lần hỏi ô đang nhập | đo được: 1.4.0 chạy 10,5 giờ dùng 295 MB; mỗi lần giữ phần tử có tiêu điểm để lại khoảng 2 KB. Từ 1.6.1 chủ yếu chỉ đọc thuộc tính (D-019), từ phút 10 đến phút 30 khi dùng máy tăng 0,6 MB, 1.6.0 tăng 4,6 MB. Chưa đo dài ngày | tay: đo Private Bytes sau 24 giờ dùng, không quá 300 MB |  |
| AUD-PERF-002 | 🟠 | đã sửa | Móc bàn phím chạy trên luồng giao diện, giao diện treo thì Windows có thể gỡ móc | suy luận: đọc mã; móc nay ở luồng riêng | tay: `dist/Tests.exe LiveHook` | ed810a5 |
| AUD-SEC-001 | 🟢 | chấp nhận | Trang web tự chuyển tiêu điểm sang ô mật khẩu trong lúc máy để yên: phím w đầu tiên có thể thành ư | suy luận: khi để yên, ô nhập được dò mỗi nửa giây; ô mật khẩu gốc của Windows được chặn riêng |  | chủ: chủ dự án; hạn: 2027-06-30; dò dày hơn làm nặng AUD-PERF-001 |
| AUD-SEC-002 | 🟢 | mở | Chưa quét bí mật và lỗ hổng bằng công cụ chuyên dụng | chưa biết: máy thiếu gitleaks, semgrep, osv-scanner; grep mẫu khóa trên 50 commit không thấy gì |  |  |
| AUD-TEST-001 | 🟢 | mở | Chưa thử 1.5.0 trong Word, Excel, Zalo, AutoCAD, Firefox, Windows Terminal | chưa biết: cần người dùng máy thật theo ma trận ở docs/ENGINE.md |  |  |
| AUD-TEST-002 | 🟢 | đã sửa | Mã cuối chưa được gõ lại qua móc bàn phím thật; LiveHook của 1.6.0 còn bỏ qua chính cửa sổ thử | đo được: `Tests.exe LiveHook` 129/129; `Tests.exe LiveText` 66/66 với 3.118 phím trước D-019 | tay: `dist/Tests.exe LiveHook` | #17 |
| AUD-HAR-001 | 🟢 | mở | Thiếu BLUEPRINT.md và GO-NO-GO.md nên release-check chưa thể GO | đo được: `xt.py blueprint-status BLUEPRINT.md` báo không có tệp |  |  |
| AUD-CODE-019 | 🟠 | đã sửa | Từ ghép web đổi thành ưeb trước khi nhấn cách | đo được: webchat, webapp, webmail, webhook đều sai trước sửa | `python build.py Test` | bef8f5f |
| AUD-CODE-020 | 🟠 | đã sửa | Thông báo đổi ô đến trong lúc kiểm tra UIA không đánh thức lượt sau | đo được: PendingInspection trả false trước sửa, true sau sửa | `python build.py Test` | bef8f5f |
