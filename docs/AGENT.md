# Trợ lý AI soát chính tả theo câu

Ngày đối chiếu 23/12/2026. Quyết định: D-015, D-016, D-017. Mặc định tắt.

## Cách chạy

1. Gõ xong một từ, `Doubt.cs` xét 16 từ vừa gõ ngay trên máy. Từ bị nghi khi tiếng Việt không có nó, khi một từ dễ nhầm hợp với hai từ bên cạnh hơn hẳn (điểm chênh từ 10), hoặc khi nó chưa từng đi với từ bên cạnh mà bản đổi hỏi/ngã cũng là một từ (`đang sữa nhà`). Không nghi thì dừng ở đây, không hỏi ai.
2. Điểm chênh từ 32 trở lên: sửa ngay bằng thống kê, không cần AI. Từ đầu của đoạn không được xét khi không biết chữ đứng trước nó: thiếu `tìm` thì `tòi` trông như gõ sai. Từ sát dấu câu mà chưa có dấu cách cũng phải chờ, vì `hue.` có thể thành `hue.tran@…`.
3. Còn lại mới hỏi AI, nếu người dùng đã chọn. Câu hỏi gồm đoạn văn có đánh dấu từ nghi sai và tối đa sáu từ để chọn cho mỗi chỗ. AI chỉ được chọn trong danh sách đó. Câu trả lời ngoài danh sách, trùng số hoặc không đọc được bị bỏ.
4. `Errands.cs` thay từ trên màn hình khi không có phím nào đang nhấn và đã ngưng gõ ít nhất 120 ms (500 ms nếu đang gõ dở một từ). Trước khi thay, X-Typing đọc lại chữ trước con trỏ. Khác thì bỏ. Ứng dụng không cho đọc thì chỉ sửa trong 40 ký tự gần nhất.
5. Backspace ngay sau đó trả lại chữ cũ. Cặp từ bị trả lại, hoặc bị xóa đi rồi gõ lại như cũ, không được đề nghị nữa cho tới khi mở lại X-Typing. Từ có trong từ điển riêng không bao giờ bị nghi.

Không chạy trong Terminal, thanh địa chỉ, trình soạn mã, chế độ gõ trực tiếp (Ctrl+Alt+F8) và ô mật khẩu.

Dịch vụ lỗi thì nghỉ 30 giây rồi tăng dần tới 15 phút, hoặc đúng thời gian máy chủ yêu cầu (`Retry-After`). Khóa sai thì dừng hẳn cho tới khi lưu lại. Mỗi ngày hỏi tối đa 1.000 lần, CLI 300, Groq 100, đếm riêng từng dịch vụ. Bộ đếm về 0 khi mở lại X-Typing.

## Chọn AI

| Nhóm | Ghi chú |
| --- | --- |
| Groq, gói miễn phí | Gợi ý đầu tiên. Tạo khóa ở [console.groq.com/keys](https://console.groq.com/keys). [Hạn mức](https://console.groq.com/docs/rate-limits) của `openai/gpt-oss-20b`: 10 lần mỗi phút, 100 lần và 200.000 token mỗi ngày cho cả tổ chức. Con số có thể đổi, xem trang Limits của tài khoản. |
| Trong máy | Ollama, LM Studio, llama.cpp, vLLM. Không gửi gì ra ngoài. |
| CLI đã đăng nhập | Claude Code (`claude-haiku-5-5`) và Codex (`gpt-6-luna`), mức suy nghĩ medium. Mỗi lần hỏi trừ vào gói. |
| API có khóa | Claude, OpenAI, Gemini, DeepSeek, Mistral, Grok, OpenRouter, Together, Fireworks, Qwen, Kimi, GLM, Azure, Bedrock. |
| Khác | Mọi máy chủ nhận `/chat/completions` theo kiểu OpenAI. |

Điều khoản cần biết:

- **Groq**: [Services Agreement](https://console.groq.com/docs/legal/services-agreement) yêu cầu từ 18 tuổi, ghi dịch vụ "not for consumer use" và không dùng nội dung để huấn luyện. Theo [trang dữ liệu](https://console.groq.com/docs/your-data), mặc định Groq không giữ nội dung, trừ nhật ký xử lý sự cố hoặc lạm dụng tối đa 30 ngày. Có thể tắt trong Data Controls. Mỗi người tự tạo khóa, không nhúng khóa chung vào ứng dụng.
- **Claude Code**: [tài liệu pháp lý](https://code.claude.com/docs/en/legal-and-compliance) không cho bên thứ ba dùng đăng nhập gói thuê bao thay cho người dùng của họ. X-Typing không chạm vào đăng nhập, chỉ gọi chương trình mà chính người dùng đã cài và đăng nhập. Phát hành rộng rãi thì nên dùng khóa API. Hook của Claude Code vẫn bật; công cụ và máy chủ MCP của người dùng thì không được mở cho lần hỏi này.
- **Codex**: OpenAI [khuyên dùng khóa API](https://developers.openai.com/codex/auth) khi gọi bằng chương trình, không thấy điều cấm.
- **Gemini CLI**: không hỗ trợ vì [điều khoản của Google](https://www.geminicli.com/docs/resources/tos-privacy) coi phần mềm bên thứ ba điều khiển nó là vi phạm. Dùng khóa API của Gemini. Gói miễn phí của Gemini dùng nội dung để huấn luyện.
- **Claude Opus 5.6** (mặc định khi chọn API của Claude) cần giữ dữ liệu 30 ngày. `claude-haiku-5-5` rẻ hơn 40 lần.

## Dữ liệu và khóa

Gửi đi: tối đa 16 từ vừa gõ. Cả cụm giữa hai dấu cách được thay bằng `#` nếu có chữ số, dấu chấm ở giữa hoặc một trong các ký tự `@ / \ _ = & % # ~ +`. Phần gõ tiếp sau một địa chỉ cũng vậy, và cả từ đầu tiên sau khi nhấp chuột vào một ô không cho đọc chữ hoặc vào cuối một cụm dài quá đoạn đọc được. Tên người viết bằng chữ, và phần sau dấu cách của một đường dẫn, không bị che. **Sửa đoạn đã dán** gửi từng câu có từ nghi sai, tối đa 40 câu mỗi lần bấm, câu dài quá 600 ký tự thì chỉ xét trong máy. Địa chỉ phải là https, hoặc http trong máy và mạng nội bộ. Không đi theo chuyển hướng, không qua proxy khi dùng http. Mô hình Ollama có đuôi `cloud` được coi là dịch vụ bên ngoài.

Khóa API (`Secret.cs`): không lưu khóa gốc. Khóa được mã hóa bằng DPAPI, phạm vi [CurrentUser](https://learn.microsoft.com/dotnet/api/system.security.cryptography.dataprotectionscope), kèm địa chỉ máy chủ đã nhập. Đổi địa chỉ thì khóa không dùng được. X-Typing chỉ giải mã lúc gọi, không hiện lại, và che khóa trong thông báo lỗi. Trước khi lưu có hộp cảnh báo, và có nút **Xóa khóa**.

Giới hạn của DPAPI: phần mềm chạy bằng chính tài khoản Windows đó vẫn giải mã được, và khi gọi thì khóa có trong bộ nhớ của X-Typing một lúc. Máy có mã độc thì khóa không an toàn. Nên dùng khóa riêng có giới hạn chi tiêu.

## Nhật ký và máy nhận báo cáo

Hai lựa chọn riêng, đều tắt sẵn. Nhật ký ở `%LOCALAPPDATA%\X-Typing\corrections.jsonl`, tối đa khoảng 1 MB và một tệp cũ. Mỗi dòng gồm ngày, cách sửa, từ sai, từ đúng, từ đứng trước, có bị lấy lại không. Cách sửa là `tu` (lúc gõ), `cau` (thống kê theo câu) hoặc tên mô hình, không kèm thư mục. Từ chỉ được ghi sau dấu cách, khi đã rõ nó không nằm trong địa chỉ. 20 lần sửa cuối ở trong bộ nhớ tối đa 5 phút để kịp đánh dấu bị lấy lại. Từ viết hoa không được ghi vì có thể là tên riêng, từ gõ ở Terminal, thanh địa chỉ, trình soạn mã và chế độ gõ trực tiếp cũng không.

Khi bật gửi, các cặp từ được gộp theo số lần và gửi mỗi giờ kèm phiên bản. Từ chờ gửi nằm ở `unsent.jsonl`, bị xóa khi tắt gửi hoặc đổi máy chủ, kể cả phần còn trong bộ nhớ. Máy chủ đã lưu nhưng trả lời quá 20 giây thì lô đó được gửi lại và bị đếm hai lần. Máy nhận là `server/report.py`, chỉ cần Python:

```powershell
$env:XT_REPORT_TOKEN = '<chuỗi ngẫu nhiên từ 16 ký tự, người dùng nhập>'
$env:XT_READ_TOKEN = '<chuỗi ngẫu nhiên khác, chỉ bạn giữ>'
python3 server/report.py --port 8787 --db reports.sqlite
```

Hai chuỗi chỉ gồm chữ không dấu, số và ký hiệu. Nhập `http://127.0.0.1:8787/report` và chuỗi thứ nhất vào ô **Mật khẩu** trong trang Trợ lý AI rồi bấm **Lưu và gửi**. Muốn nhận từ máy khác qua Internet thì đặt sau một proxy có https. Hai địa chỉ dưới đây đòi chuỗi thứ hai, nên người gửi không đọc được dữ liệu của người khác.

- `GET /undone.tsv`: các lần sửa bị người dùng lấy lại, tức lỗi của bộ gõ, nhiều nhất trước.
- `GET /pairs.tsv`: các lần sửa được giữ, đúng định dạng của `Tests.exe Spelling` và `Tests.exe Tune` để chỉnh lại hệ số.

## Số đo

Lỗi thật lấy từ [VSEC](https://arxiv.org/pdf/2111.00640) (9.255 lỗi trong 235.636 từ), văn bản sạch 1.520 câu.

| Đo | Kết quả |
| --- | --- |
| Bộ lọc, điểm từ 10 | Bắt 60,8% số lỗi, có từ đúng trong danh sách 99,1%; hỏi ở 9,2% câu sạch |
| Thêm nhóm hỏi/ngã | Thêm 195 lỗi (2,1%), có từ đúng 98%; hỏi thêm ở 4,5% câu sạch |
| Tự sửa bằng thống kê, điểm từ 32, câu có lỗi | Gõ lại 8.020 câu (236.220 từ): đúng 660 lỗi, 4 lỗi thành từ sai khác, 1 từ đúng bị hỏng |
| Như trên, câu đúng | Văn bản thật 44.584 từ: không hỏng từ nào. 202 câu có nhiều từ hiếm và từ địa phương (3.020 từ): hỏng 2 (`rau đay`, `O nớ`) |

Tính cả ba tập, mức 32 hỏng 3 từ đúng. Mức 28 sửa được 998 lỗi nhưng hỏng 9 từ đúng; mức 36 sửa 446 và hỏng 1.

Hỏi mô hình trong vùng lưỡng lự. Mẫu nhỏ, chỉ để so sánh tương đối:

| Mô hình | Lỗi sửa đúng | Từ đúng bị đổi | Thời gian giữa |
| --- | --- | --- | --- |
| Claude Code, haiku-5-5, medium | 22/23 | chưa đo | 2,3 giây |
| Codex, gpt-6-luna, medium | 21/23 | chưa đo | 5,9 giây (chậm nhất 29,8) |
| qwen3.5-9b trong máy (LM Studio) | 49/57 | 5/48 trên câu sạch | 1,3 giây |
| qwen3.5-9b, nhóm hỏi/ngã | 11/16 | 3/30 | 1,3 giây |

Mỗi CLI chỉ thử 21 câu mẫu, trước khi thêm `--strict-mcp-config` cho Claude Code. Groq và các API có khóa chưa gọi thật, chỉ kiểm bằng máy chủ giả trong bộ kiểm thử.

Thay chữ qua móc bàn phím (bước 4) đã chạy trong cửa sổ thật với TextBox và RichTextBox: sửa khi đã dừng gõ, sửa sau lưng từ đang gõ, trả lại bằng Backspace rồi không sửa lại nữa, và không sửa sau Enter (`Tests.exe LiveHook`, mô hình trả lời giả). Ngoài ra có phiên gõ mô phỏng: 74.000 lần sửa và 55.000 lần hoàn tác ngẫu nhiên ở bốn bảng mã. Chưa thử tay trong Word, Zalo hay trình duyệt.

Phần che địa chỉ được so với cách che trên toàn màn hình qua 12.000 phiên gõ ngẫu nhiên, có Backspace, F9, nhấp chuột và phím lạ: không lộ chữ nào (`Tests.exe LeakFuzz <số phiên> <hạt giống>`).

Đo lại: `Tests.exe Gate <câu.tsv> [văn bản sạch]`, `Tests.exe Mend <tệp câu> [patient] [mức]` (gõ từng câu như người dùng) và `Tests.exe Judge <câu.tsv> <địa chỉ|claude|codex> <mô hình> <giây>`. Khóa lấy từ biến môi trường `XT_KEY`.

## Nguồn địa chỉ và cách gọi

[Ollama](https://docs.ollama.com/api/openai-compatibility) · [LM Studio](https://lmstudio.ai/docs/developer/openai-compat) · [Groq](https://console.groq.com/docs/structured-outputs) · [DeepSeek](https://api-docs.deepseek.com) · [OpenRouter](https://openrouter.ai/docs/features/structured-outputs) · [Grok](https://docs.grok.com/docs/api-reference) · [Together](https://docs.together.ai/docs/openai-api-compatibility) · [Z.ai](https://docs.z.ai/api-reference/introduction) · [Kimi](https://platform.kimi.ai/docs/api/chat)

Mô hình ngôn ngữ hay sửa quá tay khi được viết tự do ([1](https://arxiv.org/pdf/2605.13624), [2](https://arxiv.org/pdf/2606.09334), [3](https://aclanthology.org/2026.findings-emnlp.1049/)), nên ở đây nó chỉ được chọn.
