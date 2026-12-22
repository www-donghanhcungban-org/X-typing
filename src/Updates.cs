using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace XTyping
{
    internal static class Updates
    {
        const string Repo = "www-donghanhcungban-org/X-typing";
        const string Latest = "https://api.github.com/repos/" + Repo + "/releases/latest";
        internal const string Downloads = "https://github.com/" + Repo + "/releases/download/";
        const int Limit = 16 * 1024 * 1024, SignatureLimit = 1024;
        internal static readonly Version Current = typeof(Updates).Assembly.GetName().Version;

        public sealed class Release
        {
            public bool? draft { get; set; }
            public bool? prerelease { get; set; }
            public string tag_name { get; set; }
            public Asset[] assets { get; set; }
        }
        public sealed class Asset
        {
            public string name { get; set; }
            public string state { get; set; }
            public int size { get; set; }
            public string browser_download_url { get; set; }
            public string digest { get; set; }
        }
        internal sealed class Package
        {
            public Version Version;
            public Asset File, Signature;
            public byte[] Bytes, SignatureBytes;
        }
        internal static Package Parse(string json,Version current)
        {
            var r = new JavaScriptSerializer { MaxJsonLength = 524288, RecursionLimit = 16 }.Deserialize<Release>(json);
            if (r == null || r.draft != false || r.prerelease != false ||
                !Regex.IsMatch(r.tag_name ?? "",@"\Av[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z"))
                throw new InvalidDataException("Bản phát hành không hợp lệ.");
            var next = new Version(r.tag_name.Substring(1) + ".0");
            if (next <= current) return null;
            Asset found = null, signature = null;
            foreach (var a in r.assets ?? new Asset[0])
            {
                bool exe = a?.name == "X-Typing.exe";
                if (!exe && a?.name != "X-Typing.exe.sig") continue;
                if ((exe ? found : signature) != null || a.state != "uploaded" || a.size <= 0 ||
                    a.size > (exe ? Limit : SignatureLimit) ||
                    a.browser_download_url != Downloads + r.tag_name + "/" + a.name ||
                    !Regex.IsMatch(a.digest ?? "",@"\Asha256:[0-9a-f]{64}\z"))
                    throw new InvalidDataException("Tệp cập nhật không hợp lệ.");
                if (exe) found = a; else signature = a;
            }
            if (found == null) throw new InvalidDataException("Chưa có tệp EXE.");
            return new Package { Version = next, File = found, Signature = signature };
        }
        // The release digest comes from the same place as the file. Only this signature
        // proves that the maintainer's key, which GitHub never holds, approved the EXE.
        internal static bool Signed(byte[] bytes,byte[] signature,string publicKey)
        {
            if (string.IsNullOrEmpty(publicKey) || signature == null) return false;
            using (var rsa = new RSACryptoServiceProvider { PersistKeyInCsp = false })
            {
                rsa.FromXmlString(publicKey);
                return rsa.VerifyData(bytes,"SHA256",signature);
            }
        }
        internal static bool CanInstall => UpdateKey.Public.Length != 0;
        static byte[] Read(string url,int max,bool asset)
        {
            var uri = new Uri(url);
            for (int i = 0; i < 3; i++)
            {
                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.UserAgent = "X-Typing/" + Current.ToString(3);
                request.AllowAutoRedirect = false;
                request.Timeout = request.ReadWriteTimeout = 15000;
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    if (asset && (int)response.StatusCode >= 300 && (int)response.StatusCode < 400)
                    {
                        uri = new Uri(uri,response.Headers["Location"]);
                        if (!Allowed(uri)) throw new InvalidDataException("Nguồn tải không hợp lệ.");
                        continue;
                    }
                    if (response.StatusCode != HttpStatusCode.OK || response.ContentLength > max)
                        throw new InvalidDataException("Phản hồi không hợp lệ.");
                    using (var input = response.GetResponseStream())
                    using (var output = new MemoryStream())
                    {
                        var buffer = new byte[16384];
                        int n;
                        while ((n = input.Read(buffer,0,buffer.Length)) > 0)
                        {
                            if (output.Length + n > max) throw new InvalidDataException();
                            output.Write(buffer,0,n);
                        }
                        return output.ToArray();
                    }
                }
            }
            throw new InvalidDataException("Quá nhiều chuyển hướng.");
        }
        internal static bool Allowed(Uri uri) => uri.Scheme == "https" && uri.IsDefaultPort &&
            uri.UserInfo.Length == 0 && uri.Host == "release-assets.githubusercontent.com";

        internal static Package Fetch()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.SystemDefault;
            var p = Parse(Encoding.UTF8.GetString(Read(Latest,524288,false)),Current);
            // Without a key or a signature there is nothing to install, only a version to announce.
            if (p == null || !CanInstall || p.Signature == null) return p;
            p.SignatureBytes = Read(p.Signature.browser_download_url,p.Signature.size,true);
            p.Bytes = Read(p.File.browser_download_url,p.File.size,true);
            return p;
        }
        internal static string Digest(byte[] bytes)
        {
            using (var hash = SHA256.Create())
                return "sha256:" + BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        }
        internal static void Install(Package p,string path,string publicKey = null)
        {
            if (!Signed(p.Bytes,p.SignatureBytes,publicKey ?? UpdateKey.Public))
                throw new InvalidDataException("Chữ ký bản cập nhật không hợp lệ.");
            if (p.Bytes.Length != p.File.size || Digest(p.Bytes) != p.File.digest || p.Version <= Current)
                throw new InvalidDataException("Sai kích thước, phiên bản hoặc SHA-256.");
            var current = typeof(Updates).Assembly.GetName();
            var old = AssemblyName.GetAssemblyName(path);
            if (old.Name != current.Name || old.Version != Current)
                throw new InvalidDataException("Tệp hiện tại đã thay đổi.");
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var stream = new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            try
            {
                using (stream) stream.Write(p.Bytes,0,p.Bytes.Length);
                var next = AssemblyName.GetAssemblyName(temp);
                if (next.Name != "X-Typing" || next.Version != p.Version ||
                    Digest(File.ReadAllBytes(temp)) != p.File.digest)
                    throw new InvalidDataException("Sai ứng dụng hoặc phiên bản.");
                System.IO.File.Replace(temp,path,path + ".ota.bak");
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    internal sealed partial class MainWindow
    {
        void AddUpdates(ContextMenuStrip menu)
        {
            var folder = Path.GetDirectoryName(RulesPath);
            var disabled = Path.Combine(folder,"ota.disabled");
            var auto = new ToolStripMenuItem("Tự động cập nhật") { Checked = !File.Exists(disabled) };
            var check = new ToolStripMenuItem("Kiểm tra cập nhật…");
            menu.Items.Add(auto);
            menu.Items.Add(check);
            var timer = new Timer { Interval = 12 * 60 * 60 * 1000 };
            bool busy = false, installed = false;
            async Task Check(bool manual)
            {
                if (busy || installed || (!manual && !auto.Checked)) return;
                busy = true;
                check.Enabled = false;
                check.Text = "Đang kiểm tra…";
                updateButton.Enabled = false;
                updateButton.Text = "Đang kiểm tra…";
                try
                {
                    using (var id = WindowsIdentity.GetCurrent())
                        if (new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator))
                            throw new InvalidOperationException("Hãy chạy X-Typing với quyền người dùng thường.");
                    var package = await Task.Run(() => Updates.Fetch());
                    if (Disposing || IsDisposed || (!manual && !auto.Checked)) return;
                    if (package == null)
                    {
                        if (manual) MessageBox.Show("Bạn đang dùng bản mới nhất.","X-Typing");
                        return;
                    }
                    if (package.Bytes == null)
                    {
                        string found = "Có bản " + package.Version.ToString(3) +
                            ". Tải tại github.com/www-donghanhcungban-org/X-typing/releases.";
                        notice.Text = found;
                        if (manual) MessageBox.Show(found,"X-Typing");
                        else tray.ShowBalloonTip(5000,"X-Typing",found,ToolTipIcon.Info);
                        return;
                    }
                    Updates.Install(package,Application.ExecutablePath);
                    installed = true;
                    timer.Stop();
                    string note = "Đã cập nhật lên " + package.Version.ToString(3) + ". Bản mới chạy ở lần mở tiếp theo.";
                    notice.Text = note;
                    if (manual) MessageBox.Show(note,"X-Typing");
                    else tray.ShowBalloonTip(5000,"X-Typing",note,ToolTipIcon.Info);
                }
                catch (Exception ex)
                {
                    if (manual && !IsDisposed) MessageBox.Show("Không thể cập nhật. " + ex.Message,"X-Typing");
                }
                finally
                {
                    busy = false;
                    if (!IsDisposed)
                    {
                        check.Text = installed ? "Đã cập nhật · Mở lại để áp dụng" : "Kiểm tra cập nhật…";
                        check.Enabled = !installed;
                        updateButton.Enabled = !installed;
                        updateButton.Text = installed ? "Mở lại để áp dụng" : "Cập nhật";
                    }
                }
            }
            auto.Click += async (s,e) =>
            {
                try
                {
                    Directory.CreateDirectory(folder);
                    if (auto.Checked) File.WriteAllText(disabled,"");
                    else File.Delete(disabled);
                    auto.Checked = !auto.Checked;
                    await Check(false);
                }
                catch (Exception ex) { MessageBox.Show(ex.Message,"X-Typing"); }
            };
            checkUpdates = async () => await Check(true);
            check.Click += async (s,e) => await Check(true);
            timer.Tick += async (s,e) => await Check(false);
            Started += async () => { timer.Start(); await Check(false); };
            Disposed += (s,e) => timer.Dispose();
        }
    }
}
