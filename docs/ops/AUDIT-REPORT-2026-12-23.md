# AUDIT-REPORT — X-Typing · 2026-12-23

> Commit: `c3a5053` · Phạm vi: toàn bộ, phần rút gọn ghi trong sổ · Người quét: phiên chính · Xác minh đối kháng: ba lượt review độc lập, không ghi clean vì người viết cùng bậc
> `xt.py audit check docs/ops/AUDIT-STATUS.md` → exit 0

Phần lớn lỗi được sửa ngay trong đợt quét, không tách riêng một đợt chỉ báo cáo. Lý do: chủ dự án yêu cầu sửa toàn bộ trong cùng phiên.

## 1. Tóm tắt

| Mức | Mở | Đã sửa | Chấp nhận | Bác bỏ |
|---|---|---|---|---|
| 🔴 | 0 | 7 | 0 | 0 |
| 🟠 | 1 | 6 | 0 | 0 |
| 🟢 | 4 | 2 | 4 | 0 |

Không còn 🔴 mở. AUD-PERF-001 còn mở vì cần dùng thật dài ngày mới đo được.

## 2. Phạm vi và tín hiệu

`xt.py audit plan`: 89 tệp, 24 tệp C#, 5 workflow, không có CSDL. Công cụ thiếu: gitleaks, semgrep, osv-scanner, actionlint, zizmor, lychee, axe.

## 3. Lệnh đã chạy

Số đo, cách chạy và nguồn dữ liệu ở docs/ENGINE.md.

| Nhóm | Lệnh | Exit | Kết quả chính |
|---|---|---|---|
| TEST | `python3 build.py All` | 0 | 1893/1893 |
| CODE | `Tests.exe Exhaustive` | 0 | 16.799 âm tiết, 89.177 chuỗi phím |
| CODE | `Tests.exe Fuzz 60000 <hạt giống>` bốn lần | 0 | 0 phiên vi phạm |
| CODE | `Tests.exe Text` trên bốn tệp | 0 | tiếng Việt khác 40/44.584 từ |
| TEST | `Tests.exe LiveHook` | 0 | 61/61 ở `2eb4080`; chưa chạy lại trên `c3a5053` |
| TEST | `Tests.exe LiveText` | chưa xong | bị ngắt vì máy đang có người dùng, xem AUD-TEST-002 |
| TEST | `Tests.exe LiveOmnibox` Chrome, Edge | 0 | 11/11 mỗi trình duyệt, ở `2eb4080` |
| CI | `xt.py ci-check` | 0 | 5 workflow |
| HAR | `xt.py doctor` | 0 | 2 cảnh báo: nguồn khung chưa xác minh, không có sandbox |

## 4. Phát hiện 🔴 và 🟠

### AUD-CODE-001 🔴 Từ tiếng Anh bị biến dạng khi gõ xong

- **Trạng thái:** đã sửa (ed810a5)
- **Bằng chứng:** đo được: `Tests.exe Corpus` 1.4.0 hỏng 1.539/9.868 từ thông dụng; nay 21
- **Gate:** `python3 build.py All`

### AUD-CODE-002 🔴 Gõ w sau uu, ui ra từ khác: cuuws ra cứ, guiwr và nguiwr không ra gửi, ngửi

- **Trạng thái:** đã sửa (4401437)
- **Bằng chứng:** đo được: `Tests.exe Exhaustive`
- **Gate:** `python3 build.py All`

### AUD-CODE-003 🔴 vả, trán, quét, hán, môn, úp bị giữ thành tiếng Anh

- **Trạng thái:** đã sửa (4401437)
- **Bằng chứng:** đo được: review độc lập gõ `vaats var` ra vất var
- **Gate:** `python3 build.py All`

### AUD-CODE-004 🟠 Enter trong ô soạn và ô Gõ nhanh không trả lại phím gốc

- **Trạng thái:** đã sửa (4401437)
- **Bằng chứng:** đo được: gửi WM_KEYDOWN, `kool` ra kôl
- **Gate:** tay: `dist/Tests.exe LiveHook`

### AUD-CODE-005 🟠 Ô có gợi ý (thanh địa chỉ, Excel, Edit): phím xóa giả xóa gợi ý thay vì chữ

- **Trạng thái:** đã sửa (ed810a5)
- **Bằng chứng:** đo được: `Tests.exe LiveHook` với phần sửa tắt ra tieếng; Excel và Firefox chưa thử thật
- **Gate:** tay: `dist/Tests.exe LiveOmnibox <chrome.exe>`

### AUD-CODE-006 🟠 Khẩu ngữ howng, dzoo, ahf bị đổi hoặc trả về phím gốc

- **Trạng thái:** đã sửa (4401437)
- **Bằng chứng:** đo được: review độc lập, bản trước đó giữ hơng, dzô
- **Gate:** `python3 build.py All`

### AUD-CODE-009 🔴 Bản nháp 1.5.0: từ trong nháy đơn bị đổi, 'cháo' thành 'chaos'; ko bể thành ko beer

- **Trạng thái:** đã sửa (5bf244c)
- **Bằng chứng:** đo được: review độc lập lần hai chạy trên `beac575`
- **Gate:** `python3 build.py All`

### AUD-CODE-010 🟠 Bản nháp 1.5.0: viết hoa nhầm giữa từ sau Backspace, sau Enter chọn gợi ý và khi con trỏ đã dời

- **Trạng thái:** đã sửa (5bf244c)
- **Bằng chứng:** đo được: `Songs`, Backspace, `g` ra SónG; phần sau Enter chỉ suy từ mã
- **Gate:** `python3 build.py All`

### AUD-CODE-012 🔴 Từ tiếng Việt thật mà từ điển thiếu bị đổi thành từ khác: khẽ khàng ra khẽ kháng, đậu phọng ra đậu phộng

- **Trạng thái:** đã sửa (c3a5053)
- **Bằng chứng:** đo được: review độc lập lần ba trên `1a62a07` gõ lại 58.843 cụm từ, 381 cụm bị đổi; nay 100 từ
- **Gate:** `python3 build.py All` (danh sách Phrases)

### AUD-CODE-013 🔴 47 từ tiếng Anh hiếm che từ tiếng Việt trùng phím: pits tông, xe cút kits

- **Trạng thái:** đã sửa (c3a5053)
- **Bằng chứng:** đo được: review độc lập lần ba
- **Gate:** `python3 build.py All` (danh sách Phrases)

### AUD-CODE-014 🔴 Sapa ra Sâp, WC ra ƯC, SATA ra SÂT

- **Trạng thái:** đã sửa (c3a5053)
- **Bằng chứng:** đo được: review độc lập lần ba
- **Gate:** `python3 build.py All`

### AUD-CODE-015 🟠 Tên riêng, tiếng lóng, foo và oxi bị đoán thành từ khác; Terminal giữ chữ hỏng maịd thay vì masjid

- **Trạng thái:** đã sửa (c3a5053)
- **Bằng chứng:** đo được: review độc lập lần ba
- **Gate:** `python3 build.py All`

### AUD-PERF-001 🟠 UI Automation để lại bộ nhớ native mỗi lần hỏi ô đang nhập

- **Trạng thái:** mở
- **Bằng chứng:** đo được: `Tests.exe Soak` lặp FocusedElement tăng dần; đã giảm số lần hỏi khi để yên, chưa đo 1.5.0 dùng dài ngày
- **Gate:** tay: đo Private Bytes sau 24 giờ dùng, không quá 300 MB

### AUD-PERF-002 🟠 Móc bàn phím chạy trên luồng giao diện, giao diện treo thì Windows có thể gỡ móc

- **Trạng thái:** đã sửa (ed810a5)
- **Bằng chứng:** suy luận: đọc mã; móc nay ở luồng riêng
- **Gate:** tay: `dist/Tests.exe LiveHook`

## 5. Kế hoạch sửa

Quyết định D-011 đến D-014. Các mục đã sửa nằm trong một PR. AUD-PERF-001 đo sau khi phát hành.

## 6. Nợ 🟢 giữ lại

| ID | Chủ | Hạn | Nội dung |
|---|---|---|---|
| AUD-CODE-008 | chủ dự án | 2027-06-30 | Từ mở đầu một câu tiếng Anh có thể đọc theo Telex: This ra Thí |
| AUD-CODE-011 | chủ dự án | 2027-06-30 | Email có dấu chấm ở đầu dòng bị viết hoa: John.doe@ |
| AUD-CODE-017 | chủ dự án | 2027-06-30 | gas, room, dawn vẫn thắng gá, rôm, dăn khi từ đứng trước không giúp phân biệt |
| AUD-SEC-001 | chủ dự án | 2027-06-30 | Trang web tự chuyển tiêu điểm sang ô mật khẩu trong lúc máy để yên: phím w đầu tiên có thể thành ư |
| AUD-SEC-002 | chủ dự án | chưa đặt | Chưa quét bí mật và lỗ hổng bằng công cụ chuyên dụng |
| AUD-TEST-001 | chủ dự án | chưa đặt | Chưa thử 1.5.0 trong Word, Excel, Zalo, AutoCAD, Firefox, Windows Terminal |
| AUD-TEST-002 | chủ dự án | chưa đặt | Mã cuối chưa được gõ lại qua móc bàn phím thật |
| AUD-HAR-001 | chủ dự án | chưa đặt | Thiếu BLUEPRINT.md và GO-NO-GO.md nên release-check chưa thể GO |
