using System;

namespace KurdiSpell.Core.Checking
{
    /// <summary>
    /// Orders suggestions by a weighted edit distance that knows the usual Kurmancî slips:
    /// vowel confusions are cheap, changing the first letter is expensive.
    /// </summary>
    public static class SuggestionRanking
    {
        private const double Edit = 1.0;
        private const double MappedPair = 0.3;
        private const double AE = 0.4;
        private const double Vowels = 0.6;
        private const double Swap = 0.7;
        private const double FirstLetter = 0.75;
        private const double WordBreak = 1.5;
        private const string VowelLetters = "aeêiîouû";

        // Letters that only differ by a mark; same pairs as the dictionary's MAP table.
        private static readonly string[] Pairs = { "iî", "uû", "eê", "sş", "cç" };

        // Voiced and voiceless consonants that are often mixed up, as in "kitêp" for "kitêb".
        private static readonly string[] Voicing = { "pb", "td", "kg" };

        /// <summary>Cost of turning the misspelt word into the candidate; case is ignored.</summary>
        public static double Cost(string word, string candidate)
        {
            var a = word.ToLowerInvariant();
            var b = candidate.ToLowerInvariant();
            var d = new double[a.Length + 1, b.Length + 1];
            for (var i = 1; i <= a.Length; i++)
            {
                d[i, 0] = d[i - 1, 0] + Insert(a[i - 1], i - 1);
            }
            for (var j = 1; j <= b.Length; j++)
            {
                d[0, j] = d[0, j - 1] + Insert(b[j - 1], j - 1);
            }
            for (var i = 1; i <= a.Length; i++)
            {
                for (var j = 1; j <= b.Length; j++)
                {
                    var best = Math.Min(d[i - 1, j] + Insert(a[i - 1], i - 1), d[i, j - 1] + Insert(b[j - 1], j - 1));
                    best = Math.Min(best, d[i - 1, j - 1] + Substitute(a[i - 1], b[j - 1], Math.Min(i, j) - 1));
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    {
                        best = Math.Min(best, d[i - 2, j - 2] + Swap);
                    }
                    d[i, j] = best;
                }
            }
            return d[a.Length, b.Length];
        }

        // Adding or dropping a letter; a space or hyphen splits the word in two.
        private static double Insert(char c, int position)
        {
            var cost = c == ' ' || c == '-' ? WordBreak : Edit;
            return position == 0 ? cost + FirstLetter : cost;
        }

        private static double Substitute(char x, char y, int position)
        {
            if (x == y)
            {
                return 0;
            }
            double cost;
            if (IsPair(Pairs, x, y))
            {
                // A missing mark is as likely on the first letter as elsewhere (cav: çav).
                return MappedPair;
            }
            else if (IsPair(Voicing, x, y))
            {
                cost = Vowels;
            }
            else if ((x == 'a' && y == 'e') || (x == 'e' && y == 'a'))
            {
                cost = AE;
            }
            else if (VowelLetters.IndexOf(x) >= 0 && VowelLetters.IndexOf(y) >= 0)
            {
                cost = Vowels;
            }
            else
            {
                cost = Edit;
            }
            return position == 0 ? cost + FirstLetter : cost;
        }

        private static bool IsPair(string[] pairs, char x, char y)
        {
            foreach (var pair in pairs)
            {
                if ((pair[0] == x && pair[1] == y) || (pair[0] == y && pair[1] == x))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
