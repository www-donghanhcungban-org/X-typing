using System;
using System.IO;
using System.Security.Cryptography;

namespace XTyping
{
    internal static class UpdateTests
    {
        public static void Run(Action<bool,string> test)
        {
            var current = new Version("1.2.0.0");
            var hash = Updates.Digest(new byte[0]);
            var json = @"{""draft"":false,""prerelease"":false,""tag_name"":""v1.10.0"",""assets"":[
                {""name"":""X-Typing.exe"",""size"":3,""state"":""uploaded"",""digest"":""" + hash +
                @""",""browser_download_url"":""" + Updates.Downloads + @"v1.10.0/X-Typing.exe""}]}";
            var p = Updates.Parse(json,current);
            test(Updates.Parse(json.Replace("v1.10.0","v1.3.0"),new Version("1.2.99.0")) != null,"RC accepts stable release");
            test(p.Version == new Version("1.10.0.0"),"numeric OTA comparison");
            test(Updates.Parse(json,p.Version) == null,"skip same");
            test(Updates.Parse(json,new Version(2,0)) == null,"no downgrade");
            foreach (var bad in new[]{json.Replace("false","true"),json.Replace("v1.10.0","v1.10.0-beta"),
                json.Replace("github.com","github.com.evil.invalid"),json.Replace(hash,"bad"),
                json.Replace(":3,",":99999999,"),json.Replace("uploaded","open"),"{}","null"})
            {
                try { Updates.Parse(bad,current); test(false,"invalid release accepted"); }
                catch (InvalidDataException) { test(true,"invalid release rejected"); }
            }
            var payload = new byte[] { 1, 2, 3 };
            using (var rsa = new RSACryptoServiceProvider(2048) { PersistKeyInCsp = false })
            using (var other = new RSACryptoServiceProvider(2048) { PersistKeyInCsp = false })
            {
                var signature = rsa.SignData(payload,"SHA256");
                var key = rsa.ToXmlString(false);
                test(Updates.Signed(payload,signature,key),"genuine signature");
                test(!Updates.Signed(new byte[] { 1, 2, 4 },signature,key),"altered file refused");
                test(!Updates.Signed(payload,other.SignData(payload,"SHA256"),key),"foreign key refused");
                test(!Updates.Signed(payload,null,key),"missing signature refused");
                test(!Updates.Signed(payload,signature,""),"no embedded key refused");
            }
            var signed = json.Replace("]}",@",{""name"":""X-Typing.exe.sig"",""size"":384,""state"":""uploaded"",""digest"":""" +
                hash + @""",""browser_download_url"":""" + Updates.Downloads + @"v1.10.0/X-Typing.exe.sig""}]}");
            test(Updates.Parse(signed,current).Signature != null,"signature asset found");
            try { Updates.Parse(signed.Replace(":384,",":4096,"),current); test(false,"oversized signature accepted"); }
            catch (InvalidDataException) { test(true,"oversized signature rejected"); }
            test(Updates.Allowed(new Uri("https://release-assets.githubusercontent.com/file")),"release host");
            foreach (var url in new[]{"http://release-assets.githubusercontent.com/file",
                "https://release-assets.githubusercontent.com.evil.invalid/",
                "https://release-assets.githubusercontent.com:8888/"})
                test(!Updates.Allowed(new Uri(url)),"redirect rejected");
            string path = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N") + ".exe");
            var bytes = File.ReadAllBytes(typeof(Updates).Assembly.Location);
            File.WriteAllBytes(path,bytes);
            try
            {
                p.Version = new Version(65534,0,0,0);
                p.Bytes = bytes;
                p.File.size = bytes.Length;
                p.File.digest = Updates.Digest(bytes);
                // Every refusal is matched by its message so a later check cannot stand in for an earlier one.
                using (var rsa = new RSACryptoServiceProvider(2048) { PersistKeyInCsp = false })
                {
                    var key = rsa.ToXmlString(false);
                    void Refused(string reason,string label)
                    {
                        try { Updates.Install(p,path,key); test(false,label); }
                        catch (InvalidDataException ex) { test(ex.Message.StartsWith(reason),label); }
                    }
                    Refused("Chữ ký","unsigned install refused");
                    p.SignatureBytes = rsa.SignData(bytes,"SHA256");
                    p.File.digest = hash;
                    Refused("Sai kích thước","digest mismatch refused");
                    p.File.digest = Updates.Digest(bytes);
                    // The signed file is the test assembly, so it passes every check up to its name.
                    Refused("Sai ứng dụng","foreign application refused");
                }
                test(Updates.Digest(File.ReadAllBytes(path)) == p.File.digest && !File.Exists(path+".ota.bak"),
                    "existing copy unchanged");
            }
            finally { File.Delete(path); }
        }
    }
}
