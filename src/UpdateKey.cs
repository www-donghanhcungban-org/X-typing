namespace XTyping
{
    // Public half of the release signing key. "python3 build.py Keygen" rewrites this file.
    // Empty means no key yet: the application announces new versions but never installs them.
    internal static class UpdateKey
    {
        public static readonly string Public = "";
    }
}
