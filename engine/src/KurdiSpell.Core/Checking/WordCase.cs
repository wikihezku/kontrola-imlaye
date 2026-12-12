using System.Linq;

namespace KurdiSpell.Core.Checking
{
    /// <summary>Case helpers. Kurmancî pairs I/i and İ is not used, so invariant casing is correct.</summary>
    public static class WordCase
    {
        /// <summary>True if the word has at least two letters and none of them is lowercase.</summary>
        public static bool IsAllCaps(string word) =>
            word.Count(char.IsLetter) >= 2 && !word.Any(char.IsLower);

        /// <summary>True if the first letter is uppercase.</summary>
        public static bool StartsUpper(string word) => word.Length > 0 && char.IsUpper(word[0]);

        public static string LowerFirst(string word) =>
            word.Length == 0 ? word : char.ToLowerInvariant(word[0]) + word.Substring(1);

        public static string UpperFirst(string word) =>
            word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word.Substring(1);

        /// <summary>First letter upper, the rest lower.</summary>
        public static string Title(string word) => UpperFirst(word.ToLowerInvariant());
    }
}
