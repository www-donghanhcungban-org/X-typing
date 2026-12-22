using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

// Maintainer tool. The private key stays outside the repository, encrypted for this Windows account.
static class Release
{
    static int Main(string[] args)
    {
        try
        {
            if (args.Length == 3 && args[0] == "Keygen") Keygen(args[1],args[2]);
            else if (args.Length == 3 && args[0] == "Sign") Sign(args[1],args[2]);
            else throw new ArgumentException("Usage: Keygen <key> <UpdateKey.cs> | Sign <key> <X-Typing.exe>");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    }
    static void Keygen(string keyFile,string source)
    {
        if (File.Exists(keyFile)) throw new IOException("A key already exists and will not be replaced: " + keyFile);
        string code = File.ReadAllText(source,Encoding.UTF8);
        const string empty = "Public = \"\";";
        if (!code.Contains(empty)) throw new InvalidDataException(source + " already holds a public key.");
        using (var rsa = new RSACryptoServiceProvider(3072) { PersistKeyInCsp = false })
        {
            var secret = ProtectedData.Protect(Encoding.UTF8.GetBytes(rsa.ToXmlString(true)),null,
                DataProtectionScope.CurrentUser);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(keyFile)));
            using (var stream = new FileStream(keyFile,FileMode.CreateNew)) stream.Write(secret,0,secret.Length);
            try
            {
                File.WriteAllText(source,code.Replace(empty,"Public = \"" + rsa.ToXmlString(false) + "\";"),
                    new UTF8Encoding(false));
            }
            catch
            {
                // A key whose public half was never recorded is useless and would block the next run.
                File.Delete(keyFile);
                throw;
            }
        }
        Console.WriteLine("Private key: " + keyFile);
        Console.WriteLine("Public key written to " + source + ". Commit it, then build.");
    }
    static void Sign(string keyFile,string exe)
    {
        var bytes = File.ReadAllBytes(exe);
        var secret = ProtectedData.Unprotect(File.ReadAllBytes(keyFile),null,DataProtectionScope.CurrentUser);
        using (var rsa = new RSACryptoServiceProvider { PersistKeyInCsp = false })
        {
            rsa.FromXmlString(Encoding.UTF8.GetString(secret));
            var embedded = Assembly.Load(bytes).GetType("XTyping.UpdateKey",true)
                .GetField("Public",BindingFlags.Public | BindingFlags.Static).GetValue(null);
            if (!rsa.ToXmlString(false).Equals(embedded))
                throw new InvalidDataException("The EXE does not embed this key. Build it again before signing.");
            File.WriteAllBytes(exe + ".sig",rsa.SignData(bytes,"SHA256"));
        }
        Console.WriteLine("Signature: " + exe + ".sig");
    }
}
