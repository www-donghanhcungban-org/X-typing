# X-Typing

Bộ gõ tiếng Việt cho Windows 10/11 x64. Gõ ngoại tuyến, trợ lý AI soát chính tả là tùy chọn và tắt sẵn, có ô soạn thảo, gợi ý dưới chuột, từ điển riêng và bộ chuyển mã. Chưa ký số.

## Bắt đầu

1. Mở **X-Typing.exe** với quyền người dùng thường. Máy cần .NET Framework 4.8.
2. Đặt bàn phím Windows thành **ENG (US)** hoặc bố cục Latin khác có đủ phím A–Z. Tạm tắt UniKey, EVKey hoặc bộ gõ khác nếu đang chạy.
3. X-Typing chỉ có **tiếng Việt (Telex)**, đang bật hoặc đang tắt. Gõ `Tieengs Vieetj` để nhận **Tiếng Việt**. Nhấn **Ctrl+Space**, dùng menu khay hoặc ô **Tiếng Việt** để tắt và bật lại. Khi tắt, mọi phím đi thẳng đến ứng dụng. Trạng thái được lưu cho lần mở sau.
4. X-Typing tự bật gõ toàn hệ thống khi mở. Bấm **X** hoặc **Alt+F4** để ẩn cửa sổ. Bộ gõ và Ctrl+Space vẫn hoạt động nếu đang bật gõ toàn hệ thống. Nhấp đúp biểu tượng V (– khi tắt tiếng Việt) (X khi tắt gõ ngoài) ở khay hệ thống để mở lại.
5. Nhấp phải biểu tượng khay và chọn **Thoát hoàn toàn** để tắt ứng dụng. Bỏ chọn **Chạy nền khi đóng cửa sổ** nếu muốn nút X tắt hẳn ứng dụng. Tùy chọn được lưu cho lần mở sau. Chọn **Khởi động cùng Windows** để tự chạy ở khay khi đăng nhập. Windows dùng tham số `--tray` để bật bộ gõ ngay trong nền mà không hiện cửa sổ. Giữ tệp EXE tại vị trí đã chọn.

### Cập nhật OTA từ bản 1.2.0

Bản 1.1.0 trở về trước cần thay EXE thủ công một lần. Đặt ứng dụng trong thư mục cá nhân có quyền ghi. Khi mở và mỗi 12 giờ, X-Typing kiểm tra bản ổn định trên GitHub Releases, tải bản mới hơn, kiểm chữ ký của người phát hành rồi thay EXE. Bản đang chạy tiếp tục gõ cho đến khi bạn thoát. Mở lại để dùng phiên bản mới. Bản dựng chưa nhúng khóa công khai chỉ báo có bản mới, không tự cài.

- Nhấp phải biểu tượng V (X khi tắt gõ ngoài) để bỏ chọn **Tự động cập nhật** hoặc chọn **Kiểm tra cập nhật…** để kiểm tra và cài ngay nếu có bản mới. Khi mất mạng, bộ gõ vẫn hoạt động. Không chạy cập nhật với quyền quản trị.
- OTA gửi yêu cầu HTTPS tới GitHub kèm phiên bản ứng dụng, không gửi nội dung gõ hay từ điển. Bản tải được kiểm tra theo URL, kích thước, SHA-256, chữ ký RSA trong `X-Typing.exe.sig` với khóa công khai nhúng sẵn, tên và phiên bản .NET. Chỉ có quyền phát hành trên GitHub thì chưa đủ để cài lên máy người dùng. Chữ ký này không phải Authenticode, Windows vẫn coi EXE là chưa ký. Từ bản 1.2.x trở về trước, lần cập nhật kế tiếp chưa được kiểm chữ ký.
- Để khôi phục, thoát ứng dụng, đổi tên EXE mới rồi đổi tên `X-Typing.exe.ota.bak` về `X-Typing.exe`. Nếu cần giữ bản cũ, tắt cập nhật trước khi khôi phục hoặc tạo tệp trống `%LOCALAPPDATA%\X-Typing\ota.disabled`.

### Phát hành bản mới (dành cho chủ dự án)

1. Một lần duy nhất: `python3 build.py Keygen`, rồi commit `src/UpdateKey.cs`. Khóa riêng nằm ở `%LOCALAPPDATA%\X-Typing-signing\release.key`, mã hóa theo tài khoản Windows đang dùng. Hãy sao lưu cả máy hoặc hồ sơ Windows: mất khóa hay mất tài khoản thì các bản đã cài không nhận cập nhật nữa và người dùng phải tải tay.
2. Mỗi lần phát hành: tăng phiên bản trong `src/MainWindow.cs`, chạy `python3 build.py All` rồi `python3 build.py Sign`.
3. Đăng `dist/X-Typing.exe` và `dist/X-Typing.exe.sig` cùng một bản phát hành, thẻ dạng `v1.3.0`.

### Zalo, Terminal và các ô nhập đặc biệt

Thoát bản cũ từ khay hệ thống trước khi mở bản mới. Chọn Unicode hoặc tự nhận font.

- **Zalo** — nhấp ô tin nhắn và thử `Tooi cos two files`. Nếu chưa có dấu, nhấn **Ctrl+Alt+F8** ngay trong ô rồi gõ lại.
- **Windows Terminal, PowerShell, CMD** — gõ trực tiếp, kể cả sau Enter. Kiểm tra lệnh trước khi chạy. Tắt gõ từ khay hệ thống trước khi nhập mật khẩu vì console có thể không đánh dấu trường bí mật.
- **Ô đặc biệt khác** — Ctrl+Alt+F8 bật gõ trực tiếp đến khi nhấn lại, Enter, Tab, Esc hoặc đổi cửa sổ.
- **Gõ nhanh** — nhấn **Ctrl+Alt+F7**, soạn Unicode rồi nhấn **Ctrl+Enter** để thay nội dung clipboard và quay lại. Tự dán bằng **Ctrl+V** trong Zalo hoặc **Ctrl+Shift+V** trong Windows Terminal. Esc để hủy.
- Không dùng chế độ trực tiếp hoặc clipboard cho mật khẩu và khóa bí mật. Terminal có thể không báo đang nhập mật khẩu. Cửa sổ quyền cao hơn hoặc ứng dụng chặn phím mô phỏng có thể không nhận dấu.

| Phím / thao tác | Kết quả |
| --- | --- |
| Từ gõ sai rồi dấu cách: `dduowfg`, `bieet`, `nghanhf`, `trieenx` | đường, biết, ngành, triển |
| Backspace ngay sau khi từ được tự sửa | Trả lại chữ đã gõ, bỏ dấu cách |
| `tieengs`, `tieesng`, `tienges` | tiếng |
| `dduwowngf`, `dduowngf`, `dduwongf`, `duongwwfd` | đường |
| `cuuws` hoặc `cuwus`, `guiwr` hoặc `guwir` | cứu, gửi |
| `nguyeenx`, `luyeenj` | nguyễn, luyện |
| `aa aw ee oo ow uw dd` | â ă ê ô ơ ư đ |
| `s f r x j`, `z` | Sắc, huyền, hỏi, ngã, nặng, bỏ thanh |
| Ctrl+Space | Tắt / bật tiếng Việt |
| Gõ lặp phím dấu: `ass`, `aaa`, `eee`, `ddd`, `ww` | as, aa, ee, dd, w |
| F9 khi đang gõ một từ | Đổi giữa phím gốc và cách hiểu Telex |
| Backspace | Xóa một chữ đang thấy, kèm dấu của nó: `tieengs` rồi Backspace ra tiến |
| Gõ `chao`, dấu cách, Backspace, `f` | chào |
| `google`, `school`, `reset`, `windows` | Giữ nguyên tiếng Anh |
| `HDDQT`, `QDD` | HĐQT, QĐ |
| Dán `tooi cos` rồi bấm **Sửa đoạn đã dán** | tôi có |

### Thêm dấu sau khi đã gõ xong

Xóa lùi qua dấu cách (hoặc `, . ; : ! ?`) về cuối từ vừa gõ rồi bấm phím dấu: `s f r x j z`, `w`, `aa`, `ee`, `oo`, `dd`. Từ đó được ghép tiếp, Backspace tiếp theo xóa từng chữ. X-Typing nhớ tối đa 16 từ gần nhất. Bấm chuột, phím mũi tên, `:`, `;`, Enter, Tab, chữ số, phím tắt hoặc đổi cửa sổ sẽ quên các từ này. Riêng trong ô soạn và ô Gõ nhanh (bảng mã Unicode), chỉ cần đặt con trỏ sau một từ bất kỳ rồi bấm phím dấu.

### Từ tiếng Anh

Khoảng 57.000 từ và tên riêng tiếng Anh mà Telex sẽ làm biến dạng (`google`, `school`, `book`, `reset`, `Oxford`…) được giữ nguyên ngay khi gõ. F9 đổi sang cách đọc tiếng Việt, ví dụ `reset` thành rết (hoặc gõ `reets`).

Từ khác, khi gõ xong mà không phải âm tiết tiếng Việt và cũng không phải lỗi gõ nhận ra được, sẽ trở lại đúng các phím đã gõ. Việc này xảy ra ở dấu cách, dấu câu, ngoặc, Enter, Tab và cả trong Terminal, khi bật **Tự sửa từ sai**.

Khi bật tiếng Việt, tiếng Việt được ưu tiên: phím gõ ra một từ tiếng Việt có nghĩa thì ra từ đó (`this` = thí, `last` = lát, `been` = bên, `see` = sê). Khi tắt bằng Ctrl+Space, mọi phím giữ nguyên. Có hai ngoại lệ. Thứ nhất, các từ mà trong văn bản tiếng Việt nghĩa tiếng Anh gặp nhiều hơn hẳn thì giữ tiếng Anh: `gas`, `room`, `town`, `test`, `days`. Thứ hai, khi các từ vừa gõ trước đó là tiếng Anh: `Internet of Things`, `Pro Max`, `the list of these`. Muốn đổi một từ thì bấm F9 ngay trong từ, hoặc thêm vào **Từ điển riêng** (`gas=gá`). Gõ lặp phím để hủy dấu vẫn dùng được: `tesst` ra test, `thiss` ra this.

Viết tắt có Đ gõ `dd` ở bất kỳ đâu trước nguyên âm: `HDDQT` = HĐQT, `QDD` = QĐ. Vì vậy ổ cứng HDD gõ là `HDDD`.

### Viết hoa đầu câu

Bật sẵn; tắt bằng ô **Viết hoa đầu câu**, lựa chọn được nhớ. Chữ đầu dòng và chữ đầu sau `.`, `!`, `?` cùng dấu cách được viết hoa. Không viết hoa sau dấu ba chấm, từ viết tắt (`v.v.`, `vd.`, `Mr.`), số thập phân, địa chỉ web, email dạng `ten@` và tên có chữ số (`nam123`); `iOS`, `iPhone`, `eSIM` giữ nguyên. Email có dấu chấm ở đầu dòng (`ten.ho@`) vẫn bị viết hoa chữ đầu. Không muốn viết hoa thì xóa chữ đó rồi gõ lại, lần thứ hai được giữ chữ thường.

Đầu dòng chỉ được nhận ra trong ô nhiều dòng, tài liệu và ô chat đọc được qua UI Automation, hoặc sau khi nhấn Enter ở một dòng có từ hai từ trở lên. Ô một dòng để trống (tên đăng nhập, mã) không bị viết hoa. Tính năng không chạy trong Terminal, thanh địa chỉ và các trình soạn mã thông dụng.

### Tự sửa từ sai

Bật sẵn; tắt bằng ô **Tự sửa từ sai** hoặc menu khay, lựa chọn được nhớ cho lần mở sau. Khi gõ xong một từ không có nghĩa trong tiếng Việt, X-Typing tìm từ có khả năng nhất là từ bạn định gõ, dựa vào kiểu trượt tay, mức thông dụng của từ và từ đứng trước nó.

- Sửa: thiếu, thừa, đảo hoặc nhầm một phím (`dduowfg` đường, `khoonggg` không), quên dấu thanh (`bieet` biết), nhầm hỏi ngã (`trieenx` triển), sai quy tắc c/k, g/gh, ng/ngh (`nghanhf` ngành).
- Không sửa: từ có nghĩa dù hiếm (kể cả khi dùng nhầm chỗ, như `cảm ơm`), từ trong từ điển riêng, tên riêng tự viết hoa, từ gõ không dấu (`khong`), tiếng lóng cố ý như `zậy`, `kưng`, `dzô`, `fòng`.
- Trước dấu chấm, Enter và ngoặc chỉ sửa khi rất chắc. Không đoán trong Terminal; ở thanh địa chỉ và trình soạn mã không đoán trước dấu chấm.
- Đoán sai thì nhấn Backspace ngay để lấy lại chữ đã gõ. Không chắc thì trả lại phím gốc.

**Rê chuột để gợi ý** được bật sẵn trong ô soạn. Dừng khoảng 0,4 giây trên từ, di chuột xuống danh sách gợi ý rồi bấm chọn. Chỉ lần xuất hiện dưới chuột được thay. Ctrl+Z hoàn tác trong ô soạn. Di chuột ra ngoài để đóng. Khi có vùng văn bản đang chọn, bỏ chọn trước.

Muốn dùng bên ngoài, giữ gõ toàn hệ thống và chọn **Cả ứng dụng khác**. Ứng dụng đích phải có tiêu điểm, hỗ trợ Windows UI Automation và cho phép chọn từ. Nếu không xác minh được chính xác vị trí, nội dung hoặc quyền sửa, X-Typing bỏ qua. Một số trình duyệt, vùng vẽ CAD, terminal hoặc cửa sổ chạy quyền cao có thể không hỗ trợ. Dùng ô soạn và sao chép khi cần.

### Trợ lý AI soát cả câu

Tắt sẵn. Mở trang **Trợ lý AI**, chọn cách soát rồi bấm **Lưu và thử**. Sau mỗi từ, X-Typing kiểm tra ngay trong máy xem câu có từ nghi sai không (`sử dung`, `đang sữa nhà`). Không nghi thì không hỏi ai.

- **Trong máy, không dùng AI**: chỉ sửa khi thống kê rất chắc. Không gửi gì ra ngoài.
- **Hỏi AI khi lưỡng lự**: từ chắc thì sửa ngay trong máy, từ lưỡng lự mới hỏi AI. AI chỉ được chọn trong tối đa sáu từ do máy đưa ra, không tự viết thêm.

Chưa có gì thì dùng **Groq**, có gói miễn phí:

1. Trong trang **Trợ lý AI**, bấm **Lấy khóa miễn phí**, đăng nhập Groq rồi tạo khóa. Groq yêu cầu từ 18 tuổi và ghi dịch vụ không dành cho mục đích tiêu dùng.
2. Dán khóa vào ô **Khóa API**, chọn **Hỏi AI khi lưỡng lự**, bấm **Lưu và thử** và đọc cảnh báo trước khi đồng ý.
3. Gói miễn phí cho khoảng 100 lần hỏi mỗi ngày. Hết lượt thì phần soát trong máy vẫn chạy.

AI cũng có thể là mô hình trong máy (Ollama, LM Studio, llama.cpp, vLLM), dịch vụ có khóa API (Claude, OpenAI, Gemini, DeepSeek, Mistral, Grok, OpenRouter và các bên khác), hoặc **Claude Code** và **Codex** đã đăng nhập trên máy. Hai công cụ này dùng mô hình thấp nhất, mức suy nghĩ medium. Mỗi lần hỏi tính vào gói hoặc tài khoản của bạn.

Từ được sửa ngay cả khi bạn đã gõ sang từ sau. Nhấn Backspace ngay sau đó để lấy lại, X-Typing sẽ không đề nghị cặp từ ấy nữa cho tới khi mở lại. Không chạy ở Terminal, thanh địa chỉ, trình soạn mã và ô mật khẩu. **Sửa đoạn đã dán** cũng soát từng câu khi trợ lý đang bật. Chi tiết và số đo: [docs/AGENT.md](docs/AGENT.md).

## Từ có nhiều cách hiểu

Bộ gõ xét phím gốc và quy tắc âm tiết. Đây là cách đoán theo từ, có thể sai với tên riêng, từ hiếm hoặc từ hợp lệ ở cả hai ngôn ngữ. Gợi ý gồm các từ tiếng Việt gần giống và biến thể dấu, không phải từ điển đầy đủ.

- **Từ điển riêng** nhận một từ mỗi dòng để giữ nguyên, hoặc quy tắc như `as=á`. Nút Lưu ghi vào `%LOCALAPPDATA%\X-Typing\words.txt`.
- Cũng trong **Từ điển riêng**, có thể bật gợi ý bổ sung từ dịch vụ chính tả của Windows. Mặc định tắt. Nếu bật, chỉ từ dưới chuột được chuyển cho nhà cung cấp chính tả đã cài. Kết quả phụ thuộc gói ngôn ngữ Việt trên máy. Danh sách tích hợp vẫn dùng được khi dịch vụ thiếu hoặc trả lời chậm.
- Gõ `xooong` → xoong, `khuawngs` → khuắng.
- **Sửa đoạn đã dán** áp dụng cho vùng chọn hoặc cả ô nếu chưa chọn. Công cụ giữ các URL, email và tên có chữ số thông dụng. Với tài liệu kỹ thuật, nên chọn đoạn cần sửa trước.

## Font và bảng mã

| Font hoặc mục đích | Bảng mã |
| --- | --- |
| Arial, Calibri, Times New Roman, Segoe UI và font Unicode khác | Unicode dựng sẵn |
| VNI-Times, VNI-Helve và font có tiền tố VNI- | VNI Windows |
| .VnTime, .VnArial và họ .Vn | TCVN3 (ABC) |
| Tách dấu thành ký tự tổ hợp khi xuất | Unicode NFD |

Trong **Soạn thảo**, đổi font sẽ đổi bảng mã khi chọn tự nhận diện. Ngoài ứng dụng, X-Typing đọc tên font tại con trỏ khi Windows cung cấp được, mặc định Unicode nếu thiếu. Có thể chọn bảng mã thủ công. X-Typing không cài font hoặc đổi thiết lập tài liệu bên ngoài.

Trong **Chuyển mã**, dán văn bản, kiểm tra nguồn được nhận diện, chọn đích hoặc font, xem trước và bấm **Sao chép kết quả**. Có thể thử `Tieáng Vieät` và `TiÕng ViÖt`. Khi văn bản ngắn, bị trộn bảng mã hoặc dùng ký tự trùng nhau, chọn nguồn thủ công. TCVN3 dùng font hoa riêng, thông tin hoa thường của chữ có dấu có thể mất. Chỉ chọn ô chữ hoa cho đoạn tương ứng. Chuyển mã là thao tác văn bản, không giữ nguyên mọi định dạng tài liệu.

## Quyền riêng tư

Không lưu lịch sử gõ, không huấn luyện từ nội dung. Mặc định không gửi văn bản qua mạng. Ba việc sau tắt sẵn, mỗi việc bật riêng:

- **Hỏi AI bên ngoài**: câu có từ nghi sai, tối đa 16 từ vừa gõ, được gửi tới bên bạn chọn. Nút **Sửa đoạn đã dán** gửi từng câu có từ nghi sai trong đoạn bạn chọn, tối đa 40 câu mỗi lần bấm. Số, email, địa chỉ và đường dẫn được che bằng `#`. Tên người viết bằng chữ vẫn nằm trong câu. Bên nhận xử lý theo điều khoản của họ. Chọn mô hình trong máy thì không gửi gì.
- **Nhật ký**: `%LOCALAPPDATA%\X-Typing\corrections.jsonl`, chỉ có từ sai, từ đúng, từ đứng trước, cách sửa, ngày và việc bạn có lấy lại không. Từ viết hoa không được ghi vì có thể là tên riêng, từ nằm trong địa chỉ cũng không. Từ gõ ở Terminal, thanh địa chỉ, trình soạn mã và chế độ gõ trực tiếp không được ghi.
- **Gửi về máy chủ**: các cặp từ như trên kèm số lần và phiên bản, tới địa chỉ bạn nhập. Từ chờ gửi nằm ở `unsent.jsonl` cùng thư mục, bị xóa khi gửi xong, khi tắt hoặc khi đổi máy chủ. Không có tên người dùng, tên máy hay câu văn.

**Khóa API**: X-Typing không lưu khóa gốc. Khóa được Windows mã hóa bằng DPAPI cho tài khoản Windows hiện tại, gắn với đúng máy chủ đã nhập, chỉ giải mã lúc gọi và không hiện lại. DPAPI không chống được phần mềm chạy bằng chính tài khoản đó: máy có mã độc thì khóa không an toàn. Nên tạo khóa riêng, đặt giới hạn chi tiêu và thu hồi khi nghi bị lộ.

Chỉ cài móc bàn phím và chuột trong phiên khi bật gõ toàn hệ thống. Bỏ qua ô được Windows đánh dấu là mật khẩu. Terminal và cửa sổ Zalo có thể nhận phím khi không xác định được loại ô. Nhận diện phụ thuộc ứng dụng đích. Tắt gõ toàn hệ thống trước khi nhập dữ liệu nhạy cảm. Tùy chọn gợi ý bên ngoài đọc từ ngắn dưới chuột sau khi dừng. Khởi động cùng Windows là tùy chọn.

## Dựng và kiểm tra

Trên Windows x64 cần .NET Framework 4.8, PowerShell 7 và .NET SDK 8 trở lên. Không cần NuGet hoặc máy chủ. Kiểm thử `server/report.py` cần thêm Python 3.13 trở lên.

```powershell
pwsh -File ./build.ps1
pwsh -File ./build.ps1 -Task Run
```

Lệnh đầu kiểm tra mã, biên dịch `dist/X-Typing.exe`, chạy kiểm thử lõi và WinForms. Các tác vụ riêng gồm Lint, Check, Test, UI và Build. Bộ kiểm thử không bật móc gõ trên desktop. Xem [thiết kế và kiểm thử](docs/ENGINE.md) để thử với ứng dụng ngoài.

### Kiểm định trên Windows

Chạy `python3 build.py All` để kiểm tra nguồn, biên dịch và chạy bộ kiểm thử gồm WinForms. Cần Windows x64, .NET Framework 4.8, .NET SDK 8 trở lên và Python 3.13 trở lên. Lệnh `./release-check.ps1` dùng Bash của Git for Windows để kiểm định trên Windows kể cả khi máy có WSL. Lệnh trả lại mã thoát của cổng phát hành và phục hồi PATH sau khi chạy.

## Giấy phép dữ liệu

`src/syllables.txt` (nhúng trong EXE) chỉ gồm số đếm và danh sách từ, theo giấy phép [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). Nguồn: Wikipedia tiếng Việt và Wiktionary tiếng Việt (những người đóng góp), [FrequencyWords](https://github.com/hermitdave/FrequencyWords) của Hermit Dave, đếm từ OpenSubtitles.org.

`src/english.txt` (nhúng trong EXE) lấy từ SCOWL 2020.12.07, http://wordlist.aspell.net, đã lọc còn các từ bị Telex thay đổi.

> Copyright 2000-2018 by Kevin Atkinson. Permission to use, copy, modify, distribute and sell these word lists, the associated scripts, the output created from the scripts, and its documentation for any purpose is hereby granted without fee, provided that the above copyright notice appears in all copies and that both that copyright notice and this permission notice appear in supporting documentation. Kevin Atkinson makes no representations about the suitability of this array for any purpose. It is provided "as is" without express or implied warranty.
