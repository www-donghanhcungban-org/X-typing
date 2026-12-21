using System;
using System.IO;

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
                for (int i = 0; i < 2; i++)
                {
                    try { Updates.Install(p,path); test(false,"invalid install accepted"); }
                    catch (InvalidDataException) { test(true,"invalid install refused"); }
                    p.File.digest = Updates.Digest(bytes);
                }
                test(Updates.Digest(File.ReadAllBytes(path)) == p.File.digest && !File.Exists(path+".ota.bak"),
                    "existing copy unchanged");
            }
            finally { File.Delete(path); }
        }
    }
}
