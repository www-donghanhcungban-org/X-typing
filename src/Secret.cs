using System;
using System.Security.Cryptography;
using System.Text;

namespace XTyping
{
    // A key as X-Typing keeps it: encrypted by Windows (DPAPI) for this account, and tied to the one
    // server it was entered for. The key itself is never stored, and only exists while a request is made.
    internal static class Secret
    {
        static readonly byte[] Purpose = Encoding.ASCII.GetBytes("X-Typing key 1");

        static string Place(string address) =>
            Uri.TryCreate((address ?? "").Trim(), UriKind.Absolute, out Uri uri) ? uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant() : "";
        public static string Lock(string key, string address)
        {
            key = (key ?? "").Trim();
            if (key.Length == 0) return "";
            byte[] open = Encoding.UTF8.GetBytes(Place(address) + "\n" + key);
            try { return Convert.ToBase64String(ProtectedData.Protect(open, Purpose, DataProtectionScope.CurrentUser)); }
            finally { Array.Clear(open, 0, open.Length); }
        }
        // Empty when there is none, when it belongs to another server or when another account encrypted it.
        public static string Open(string locked, string address)
        {
            if (string.IsNullOrEmpty(locked)) return "";
            byte[] open = null;
            try
            {
                open = ProtectedData.Unprotect(Convert.FromBase64String(locked), Purpose, DataProtectionScope.CurrentUser);
                string text = Encoding.UTF8.GetString(open), place = Place(address);
                return place.Length > 0 && text.StartsWith(place + "\n", StringComparison.Ordinal) ? text.Substring(place.Length + 1) : "";
            }
            catch (Exception e) when (e is FormatException || e is CryptographicException) { return ""; }
            finally { if (open != null) Array.Clear(open, 0, open.Length); }
        }
        public static bool Fits(string locked, string address) => Open(locked, address).Length > 0;

        // What the user is told before a key is saved.
        public static string Warning(string address) =>
            "X-Typing không lưu khóa gốc. Khóa được Windows mã hóa (DPAPI) cho tài khoản Windows này, chỉ được giải mã lúc gọi " + Place(address) + " và không bao giờ hiện lại.\n\n" +
            "Bạn cần biết:\n" +
            "•  Phần mềm khác chạy bằng chính tài khoản Windows này vẫn có thể giải mã khóa. Nếu máy có mã độc thì khóa không an toàn.\n" +
            "•  Mang sang máy khác hoặc tài khoản khác thì khóa không dùng được, bạn phải nhập lại.\n" +
            "•  Nên tạo khóa riêng cho X-Typing và đặt giới hạn chi tiêu ở nhà cung cấp. Nghi bị lộ thì thu hồi khóa ở đó.\n\n" +
            "Lưu khóa này?";
    }
}
