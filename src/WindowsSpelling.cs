using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text.RegularExpressions;

namespace XTyping
{
    // Optional read-only bridge to installed Windows proofing providers. Only
    // the hovered word is supplied, with no document, history or dictionary updates.
    internal static class WindowsSpelling
    {
        [ComImport, Guid("8E018A9D-2415-4677-BF08-794EA61F94BB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFactory
        {
            IEnumString Languages();
            [return: MarshalAs(UnmanagedType.Bool)]
            bool IsSupported([MarshalAs(UnmanagedType.LPWStr)] string tag);
            IChecker CreateSpellChecker([MarshalAs(UnmanagedType.LPWStr)] string tag);
        }
        [ComImport, Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IChecker
        {
            [return: MarshalAs(UnmanagedType.LPWStr)] string LanguageTag();
            IntPtr Check([MarshalAs(UnmanagedType.LPWStr)] string text);
            IEnumString Suggest([MarshalAs(UnmanagedType.LPWStr)] string word);
        }
        static void Release(object item)
        {
            if (item != null && Marshal.IsComObject(item)) Marshal.ReleaseComObject(item);
        }
        static void Read(IFactory factory, string tag, string word, List<string> list)
        {
            IChecker checker = null;
            IEnumString iterator = null;
            try
            {
                if (!factory.IsSupported(tag)) return;
                checker = factory.CreateSpellChecker(tag);
                if (checker == null) return;
                iterator = checker.Suggest(word);
                string[] one = new string[1];
                for (int i = 0; i < 10 && iterator != null && iterator.Next(1,one,IntPtr.Zero) == 0; i++)
                {
                    string item = one[0];
                    if (item == null || !Regex.IsMatch(item, @"^\p{L}{1,32}$") ||
                        word.Equals(item,StringComparison.OrdinalIgnoreCase)) continue;
                    list.Add(item);
                }
            }
            catch (COMException) { /* Language service unavailable. */ }
            finally { Release(iterator); Release(checker); }
        }
        public static Choices Candidates(string word)
        {
            var result = new Choices();
            if (string.IsNullOrEmpty(word) || !Regex.IsMatch(word, @"^\p{L}{2,32}$")) return result;
            IFactory factory = null;
            try
            {
                var cls = Type.GetTypeFromCLSID(new Guid("7AB36653-1796-484B-BDFA-E74F1DB7C1DC"));
                factory = (IFactory)Activator.CreateInstance(cls);
                Read(factory,"vi-VN",word,result.Vi);
                Read(factory,"en-US",word,result.En);
                if (result.En.Count == 0) Read(factory,"en-GB",word,result.En);
            }
            catch (Exception e) when (e is COMException || e is InvalidCastException || e is UnauthorizedAccessException)
            { /* Use the bundled lists alone. */ }
            finally { Release(factory); }
            return result;
        }
    }
}
