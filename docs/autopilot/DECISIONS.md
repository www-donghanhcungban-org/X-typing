# Nhật ký quyết định tự duyệt

> Ghi bởi `xt.py loop decide`. Phiên chính tự duyệt điểm quyết định theo tiêu chí chất lượng cuối (`LOOP-STOP-018`, ADR-0008 của khung). Người xem lại bất cứ lúc nào; đổi ý → quyết định mới ghi "thay D-NNN", không sửa mục cũ. Chủ dự án quyết đề xuất "Khi chạy thật" bằng `xt.py loop decide-prod` (mục mới), không đổi nhãn dòng cũ.

### D-001 · 2026-12-21T12:11:31+00:00 · Chế độ gõ

- Phương án: (1) Việt Anh thủ công, tự động tùy chọn · (2) Giữ tự động mặc định
- Chọn: Việt Anh thủ công, tự động tùy chọn
- Lý do (tiêu chí chất lượng cuối): Gõ Telex không phụ thuộc ngữ cảnh
- Đường lùi: Chọn tự động

### D-002 · 2026-12-21T12:15:15+00:00 · Khi đóng cửa sổ chính

- Phương án: (1) Mặc định chạy nền, có thể tắt trong khay · (2) Luôn chạy nền
- Chọn: Mặc định chạy nền, có thể tắt trong khay
- Lý do (tiêu chí chất lượng cuối): Giữ bộ gõ và đường thoát rõ ràng
- Đường lùi: Bỏ chọn Chạy nền khi đóng cửa sổ

### D-003 · 2026-12-21T12:30:00+00:00 · Khởi động khi đăng nhập

- Phương án: (1) Giữ đường dẫn đã đăng ký và khởi tạo ẩn · (2) Chạy bản dist rồi ẩn sau Shown
- Chọn: Giữ đường dẫn đã đăng ký và khởi tạo ẩn
- Lý do (tiêu chí chất lượng cuối): Tránh hiện cửa sổ và tránh phụ thuộc thư mục build
- Đường lùi: Phục hồi EXE đã sao lưu hoặc bỏ chọn Khởi động cùng Windows

### D-004 · 2026-12-21T12:31:20+00:00 · Lưu chế độ V/E

- Phương án: (1) Lưu ngay khi đổi theo tài khoản Windows · (2) Chờ khi thoát
- Chọn: Lưu ngay khi đổi theo tài khoản Windows
- Lý do (tiêu chí chất lượng cuối): Khôi phục kể cả khi máy tắt bất ngờ
- Đường lùi: Xóa giá trị Language trong HKCU Software X-Typing

### D-005 · 2026-12-21T12:34:14+00:00 · Mở rộng nhận diện ô nhập

- Phương án: (1) Ưu tiên Edit chuẩn, UIA có bằng chứng cho ô tùy biến · (2) Bật gõ trực tiếp mọi cửa sổ
- Chọn: Ưu tiên Edit chuẩn, UIA có bằng chứng cho ô tùy biến
- Lý do (tiêu chí chất lượng cuối): Giảm bỏ phím đầu và giữ bảo vệ ô mật khẩu, chỉ đọc
- Đường lùi: Khôi phục WindowsInput.cs và bộ kiểm thử tương ứng

### D-006 · 2026-12-21T13:06:44+00:00 · Tích hợp Excel, PowerPoint, AutoCAD, Notepad

- Phương án: (1) Giới hạn theo ứng dụng và trạng thái sửa · (2) Bật mọi pane
- Chọn: Giới hạn theo ứng dụng và trạng thái sửa
- Lý do (tiêu chí chất lượng cuối): Dựa trên thử trực tiếp, tránh gõ nhầm vào vùng vẽ và ảnh
- Đường lùi: Dùng bản sao lưu trước RC1

### D-009 · 2026-12-22T00:36:25+00:00 · Bỏ chế độ Anh và tự sửa từ sai

- Phương án: (1) Chỉ sửa âm tiết sai cấu trúc, danh sách âm tiết tự soạn · (2) Nhúng từ điển Viet74K (GPL) để kiểm mọi từ
- Chọn: Chỉ sửa âm tiết sai cấu trúc, danh sách âm tiết tự soạn
- Lý do (tiêu chí chất lượng cuối): Chủ dự án yêu cầu tắt chế độ Anh; không đổi từ đúng cấu trúc, không kéo giấy phép GPL vào bản phân phối
- Đường lùi: Phục hồi nguồn trong dist/backup-before-vi-only

### D-010 · 2026-12-22T04:34:15+00:00 · Giữ nguyên từ tiếng Anh khi gõ Telex

- Phương án: (1) Danh sách từ tiếng Anh nhỏ trong mã nguồn, cộng trả lại phím gốc khi âm tiết sai · (2) Chỉ trả lại phím gốc khi âm tiết sai
- Chọn: Danh sách từ tiếng Anh nhỏ trong mã nguồn, cộng trả lại phím gốc khi âm tiết sai
- Lý do (tiêu chí chất lượng cuối): reset ghép ra rết là âm tiết hợp lệ nên chỉ kiểm cấu trúc thì không sửa được; F9 và từ điển riêng ghi đè được; bổ sung D-009
- Đường lùi: Xóa src/Foreign.cs và hai chỗ gọi Foreign

### D-011 · 2026-12-22T18:39:13+00:00 · Khôi phục từ tiếng Anh

- Phương án: (1) Từ vựng SCOWL nhúng sẵn, bảng vần chặt, chỉ đoán khi có bằng chứng, còn lại trả phím gốc · (2) Giữ danh sách nhỏ và trả phím gốc cho mọi từ sai, bỏ tự sửa · (3) Dùng bộ kiểm tra chính tả Windows
- Chọn: Từ vựng SCOWL nhúng sẵn, bảng vần chặt, chỉ đoán khi có bằng chứng, còn lại trả phím gốc
- Lý do (tiêu chí chất lượng cuối): Đo được 1.539 từ hỏng còn 20 trên 9.868 từ, vẫn sửa lỗi gõ tiếng Việt; giấy phép cho phép phân phối; kết quả giống nhau trên mọi máy, không phụ thuộc gói ngôn ngữ
- Đường lùi: Xóa src/english.txt, tham số resource trong hai tệp build và phần đọc trong Foreign.cs

### D-012 · 2026-12-22T19:05:18+00:00 · Viết hoa đầu câu, từ trùng hai tiếng và phím Backspace

- Phương án: (1) Viết hoa bật sẵn có ngoại lệ, từ trùng xét từ đứng trước, Backspace xóa một chữ đang thấy · (2) Viết hoa tắt sẵn, từ trùng luôn đọc tiếng Việt, Backspace lùi một phím như bản 1.4
- Chọn: Viết hoa bật sẵn có ngoại lệ, từ trùng xét từ đứng trước, Backspace xóa một chữ đang thấy
- Lý do (tiêu chí chất lượng cuối): Chủ dự án yêu cầu viết hoa theo quy tắc chung; đo trên 44.584 từ tiếng Việt thật không từ nào bị ngữ cảnh đổi sai; Backspace theo chữ là hành vi quen thuộc và thống nhất với từ mở lại
- Đường lùi: Đặt mặc định Capitals = false trong MainWindow.cs, bỏ Context.cs và lời gọi Reads trong Session.Result

### D-013 · 2026-12-22T19:53:11+00:00 · Từ trùng cả tiếng Việt và tiếng Anh khi đang bật tiếng Việt

- Phương án: (1) Tiếng Việt thắng; chỉ giữ tiếng Anh khi các từ trước là tiếng Anh hoặc nghĩa tiếng Anh gặp nhiều hơn trong văn bản tiếng Việt thật · (2) Đoán câu tiếng Anh từ chữ hoa đầu câu như bản trước
- Chọn: Tiếng Việt thắng; chỉ giữ tiếng Anh khi các từ trước là tiếng Anh hoặc nghĩa tiếng Anh gặp nhiều hơn trong văn bản tiếng Việt thật
- Lý do (tiêu chí chất lượng cuối): Chủ dự án yêu cầu: tắt tiếng Việt thì ưu tiên tiếng Anh và ngược lại; tiêu chí dựa trên số đếm thay cho danh sách chọn tay
- Đường lùi: Khôi phục Openers trong Context.cs và danh sách Chosen trong Foreign.cs

### D-014 · 2026-12-22T19:53:12+00:00 · Sửa từ sai chính tả, kể cả âm tiết đúng cấu trúc nhưng không có nghĩa

- Phương án: (1) Mô hình kênh nhiễu với bảng tần suất từ Wikipedia, Wiktionary, FrequencyWords (CC BY-SA 4.0), hệ số khớp trên lỗi thật VSEC · (2) Giữ quy tắc cũ: danh sách 795 âm tiết tự soạn, chỉ sửa âm tiết sai cấu trúc · (3) Nhúng mô hình ngôn ngữ nơ-ron
- Chọn: Mô hình kênh nhiễu với bảng tần suất từ Wikipedia, Wiktionary, FrequencyWords (CC BY-SA 4.0), hệ số khớp trên lỗi thật VSEC
- Lý do (tiêu chí chất lượng cuối): Lỗi thật ra đúng tăng từ 26% lên 73%, từ có nghĩa không bị đổi, 2,4 ms mỗi từ, giấy phép cho phân phối; mô hình nơ-ron quá nặng cho móc bàn phím
- Đường lùi: Xóa Spelling.cs, Lexicon.cs, syllables.txt và tham số resource trong hai tệp build; khôi phục Correction.cs ở beac575

### D-015 · 2026-12-22T20:52:27+00:00 · Dùng AI sửa chính tả theo câu như thế nào

- Phương án: (1) Lọc nghi ngờ trong máy, thống kê tự sửa khi rất chắc, AI chỉ chọn trong danh sách khi lưỡng lự; người dùng chọn Groq miễn phí, mô hình trong máy, CLI đã đăng nhập hoặc API; tắt sẵn · (2) Gửi mọi câu cho AI viết lại · (3) Chỉ dùng thống kê, không có AI
- Chọn: Lọc nghi ngờ trong máy, thống kê tự sửa khi rất chắc, AI chỉ chọn trong danh sách khi lưỡng lự; người dùng chọn Groq miễn phí, mô hình trong máy, CLI đã đăng nhập hoặc API; tắt sẵn
- Lý do (tiêu chí chất lượng cuối): Không gửi gì khi không nghi sai, AI không thể chèn chữ lạ, mất mạng vẫn chạy; đo được 98,8% đúng ở phần tự sửa. Khóa API mã hóa DPAPI gắn với một máy chủ. CLI gọi mô hình thấp nhất mức medium theo yêu cầu chủ dự án, không tắt hook
- Đường lùi: Đặt Cách soát về Tắt; hoặc xóa Agent, Assistant, Cli, Doubt, Errands, Journal, Proofreader, Secret trong src và thư mục server

### D-016 · 2026-12-22T21:27:02+00:00 · Từ mức chênh nào thống kê được tự sửa mà không hỏi ai

- Phương án: (1) 28: sửa 1.051 lỗi, hỏng 9 từ đúng · (2) 32: sửa 698 lỗi, hỏng 4 từ đúng, văn bản thật không hỏng từ nào · (3) 36: sửa 468 lỗi, hỏng 1 từ đúng
- Chọn: 32: sửa 698 lỗi, hỏng 4 từ đúng, văn bản thật không hỏng từ nào
- Lý do (tiêu chí chất lượng cuối): Đổi một từ đúng tệ hơn để sót một từ sai; lỗi dưới mức này vẫn được hỏi AI nếu bật. Đo bằng Tests.exe Mend trên 236.220 từ có lỗi và 47.604 từ đúng
- Đường lùi: Đổi Proofreader.Certain trong src/Proofreader.cs

### D-017 · 2026-12-22T22:35:51+00:00 · Khi nào một từ vừa gõ được soát theo câu, gửi đi hoặc ghi nhật ký

- Phương án: (1) Chỉ sau dấu cách hoặc xuống dòng, vì hue. có thể thành hue.tran@…; từ sát dấu câu mà chưa có dấu cách thì chờ · (2) Ngay sau dấu câu, kiểm địa chỉ bằng phần đã gõ · (3) Ngay sau dấu câu nhưng chỉ dùng thống kê trong máy
- Chọn: Chỉ sau dấu cách hoặc xuống dòng, vì hue. có thể thành hue.tran@…; từ sát dấu câu mà chưa có dấu cách thì chờ
- Lý do (tiêu chí chất lượng cuối): Ngay sau dấu chấm chưa thể biết là hết câu hay giữa địa chỉ email; bản cũ đã gửi phần đầu email. Đổi lại sửa được 660 lỗi thay vì 698 trên 236.220 từ, không hỏng thêm từ đúng. Phần chữ từ dấu cách gần nhất được nhớ nguyên văn thay cho hai cờ, nên mọi đường xóa danh sách từ đều giữ được nó
- Đường lùi: Bỏ điều kiện starts[i] > end trong Session.Review (src/Bilingual.cs)

### D-018 · 2026-12-22T23:04:43+00:00 · Làm sao để bộ nhớ không tăng dần vì UI Automation

- Phương án: (1) Nghe sự kiện đổi tiêu điểm của Windows, hỏi dày một giây sau khi có gì đó đổi, còn lại 2 đến 4 lần mỗi giây · (2) Dò trong một tiến trình phụ và khởi động lại nó mỗi giờ · (3) Gọi thẳng giao diện COM thay cho lớp bọc của .NET
- Chọn: Nghe sự kiện đổi tiêu điểm của Windows, hỏi dày một giây sau khi có gì đó đổi, còn lại 2 đến 4 lần mỗi giây
- Lý do (tiêu chí chất lượng cuối): Mỗi lần hỏi để lại 300 đến 500 byte dù gọi cách nào (đo COM, dọn rác, đổi luồng), nên phải hỏi ít đi. Sự kiện còn báo đổi ô nhanh hơn dò định kỳ. Tiến trình phụ thêm độ trễ và một chỗ hỏng mới
- Đường lùi: Cho WindowsInput.GoodFor luôn trả 0 và bỏ ListenForFocus

### D-019 · 2026-12-23T00:31:50+00:00 · Làm sao để theo dõi ô đang nhập mà không để lại bộ nhớ

- Phương án: (1) Sau khi có gì đó đổi thì dò đầy đủ vài lần trong một giây, còn lại chỉ đọc ba thuộc tính của ô (Glance) và dò đầy đủ khi chúng khác · (2) Chỉ dò thưa hơn như D-018 · (3) Dò trong một tiến trình phụ và khởi động lại nó mỗi giờ
- Chọn: Sau khi có gì đó đổi thì dò đầy đủ vài lần trong một giây, còn lại chỉ đọc ba thuộc tính của ô (Glance) và dò đầy đủ khi chúng khác
- Lý do (tiêu chí chất lượng cuối): Đo cạnh nhau: phần để lại nằm hết ở việc giữ phần tử đang có tiêu điểm, đọc thuộc tính không giữ phần tử thì gần như không để lại gì. Độ trễ nhận lại ô không đổi. Thay cho nhịp dò của D-018, vẫn giữ sự kiện đổi tiêu điểm
- Đường lùi: Trong WindowsInput.Watch bỏ nhánh Glance, để mọi lần đến hạn đều gọi Inspect
