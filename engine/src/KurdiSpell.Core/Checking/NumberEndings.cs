using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace KurdiSpell.Core.Checking
{
    /// <summary>
    /// Endings written on numbers in digits, by the Weqf's rules (Rêbera Rastnivîsînê, Tewanga hejmarnavan):
    /// the last number word read decides the ending, -ê after yek (21ê), -an after du to nozdeh (17an, 2yan),
    /// -î after the tens, sed, hezar and mîlyon (60î, 1990î, 1000î); -ê (ezafe) and the ordinal -em, -emîn
    /// fit every number; -y- comes after a number read with a final vowel (2yan, 1870yî); no apostrophe.
    /// In the feminine system, which the guide also accepts, every number takes -ê (1990ê, 2yê).
    /// </summary>
    public static class NumberEndings
    {
        // Digits, an optional apostrophe, then letters (1990an, 21'ê).
        private static readonly Regex NumberWithEnding = new Regex(@"^(?<n>[1-9][0-9]{0,17}|0)(?<a>')?(?<e>\p{Ll}+)$",
            RegexOptions.CultureInvariant);

        // The endings this rule decides on; other letters after digits (5km, 224V) are left to the other checks.
        private static readonly HashSet<string> Judged = new HashSet<string>
            { "ê", "yê", "an", "yan", "î", "yî", "em", "yem", "emîn", "yemîn" };

        private enum Case { Yek, An, I }

        /// <summary>True if the word is a number with an ending this rule decides on (1990an, 21'ê).</summary>
        public static bool IsJudged(string word) => Parse(word) != null;

        /// <summary>True if the number's ending is right; null if the word is not a number with such an ending.</summary>
        public static bool? Check(string word, bool feminine = false)
        {
            var parsed = Parse(word);
            if (parsed == null)
            {
                return null;
            }
            var (number, apostrophe, ending) = parsed.Value;
            return !apostrophe && Allowed(number, feminine).Contains(ending);
        }

        /// <summary>Right forms for a number with a wrong ending: the written ending without the apostrophe if it fits, else the case ending, then -ê.</summary>
        public static IReadOnlyList<string> Suggest(string word, bool feminine = false)
        {
            var parsed = Parse(word);
            if (parsed == null)
            {
                return new string[0];
            }
            var (number, _, ending) = parsed.Value;
            var (kind, vowel) = LastWord(long.Parse(number));
            var y = vowel ? "y" : "";
            var bare = ending.StartsWith("y") ? ending.Substring(1) : ending;
            var main = Main(kind, y, feminine);
            var forms = new List<string>();
            if (Allowed(number, feminine).Contains(ending))
            {
                forms.Add(number + ending);
            }
            else if (bare == "em" || bare == "emîn")
            {
                forms.Add(number + y + bare);
            }
            else if (bare == "ê" || feminine)
            {
                forms.Add(number + y + "ê");
                if (main != y + "ê")
                {
                    forms.Add(number + main);
                }
            }
            else
            {
                forms.Add(number + main);
                forms.Add(number + y + "ê");
            }
            return forms;
        }

        private static (string Number, bool Apostrophe, string Ending)? Parse(string word)
        {
            var m = NumberWithEnding.Match(word);
            if (!m.Success || !Judged.Contains(m.Groups["e"].Value))
            {
                return null;
            }
            return (m.Groups["n"].Value, m.Groups["a"].Success, m.Groups["e"].Value);
        }

        private static string Main(Case kind, string y, bool feminine) =>
            feminine || kind == Case.Yek ? y + "ê" : kind == Case.An ? y + "an" : y + "î";

        private static HashSet<string> Allowed(string number, bool feminine)
        {
            var (kind, vowel) = LastWord(long.Parse(number));
            var y = vowel ? "y" : "";
            return new HashSet<string> { Main(kind, y, feminine), y + "ê", y + "em", y + "emîn" };
        }

        // The case of the last number word read, and whether that word ends in a vowel (du, sê, pêncî, heftê, heştê).
        private static (Case Kind, bool Vowel) LastWord(long n)
        {
            var r = n % 100;
            if (r != 0)
            {
                var unit = r < 20 ? r : r % 10;
                if (unit == 0)
                {
                    // bîst, sih, çil, pêncî, şêst, heftê, heştê, nod
                    var tens = r / 10;
                    return (Case.I, tens == 5 || tens == 7 || tens == 8);
                }
                return unit == 1 ? (Case.Yek, false) : (Case.An, unit == 2 || unit == 3);
            }
            if (n == 0 || n % 1000 != 0)
            {
                // sifir, sed
                return (Case.I, false);
            }
            // hezar, mîlyon, mîlyar: -an after du to nozdeh (sê hezaran), else -î (hezarî, bîst hezarî).
            var group = n / 1000;
            while (group % 1000 == 0)
            {
                group /= 1000;
            }
            var g = group % 100;
            var gUnit = g < 20 ? g : g % 10;
            return (gUnit >= 2 ? Case.An : Case.I, false);
        }
    }
}
