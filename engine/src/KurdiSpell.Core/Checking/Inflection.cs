using System;
using System.Collections.Generic;
using System.Linq;

namespace KurdiSpell.Core.Checking
{
    /// <summary>The forms of a word the user adds to their dictionary, by the rules of Wîkîferheng's declension and
    /// conjugation tables (Modul:ku-tewîn-nav, Modul:ku-tewandin), standard Kurmancî only.</summary>
    public static class Inflection
    {
        /// <summary>Preverbs that go before di-, na- and the stem and take the place of bi- (rapêçandin: radipêçîne,
        /// ranapêçîne, ez ê rapêçînim).</summary>
        public static readonly IReadOnlyList<string> Preverbs = new[] { "hil", "ra", "ve", "der", "wer", "da", "rû", "lê", "pê" };

        private const string Vowels = "aeêiîouû";

        private static bool EndsInVowel(string s) => s.Length > 0 && Vowels.IndexOf(s[s.Length - 1]) >= 0;

        /// <summary>A preverb and the simple verb after it (rapêçandin: ra, pêçandin), when the rest is a known word;
        /// else no preverb.</summary>
        public static (string Preverb, string Verb) SplitPreverb(string infinitive, Func<string, bool>? isWord)
        {
            if (isWord != null)
            {
                foreach (var preverb in Preverbs)
                {
                    var rest = infinitive.Length > preverb.Length ? infinitive.Substring(preverb.Length) : "";
                    // dayîn is a verb of its own, not da + yîn.
                    if (infinitive.StartsWith(preverb, StringComparison.Ordinal) && rest.Length >= 3
                        && rest.EndsWith("n", StringComparison.Ordinal) && rest[0] != 'y' && isWord(rest))
                    {
                        return (preverb, rest);
                    }
                }
            }
            return ("", infinitive);
        }

        /// <summary>The singular and plural, definite and indefinite forms of a noun in all cases, and its vocative
        /// (pîqîn, f: pîqîna, pîqînê, pîqînan, pîqînek, pîqîneke, pîqînekê, pîqînin, ...).</summary>
        /// <param name="gender">"f", "m" or "fm".</param>
        /// <remarks>Per gender, in the module's order: construct singular and plural, oblique singular and plural,
        /// indefinite, indefinite plural, indefinite construct, indefinite construct plural, indefinite oblique
        /// (feminine) or indefinite oblique plural, then the vocatives.</remarks>
        public static IReadOnlyList<string> NounForms(string noun, string gender, bool weqfSpelling = true)
        {
            var forms = new List<string>();
            if (noun.Length == 0)
            {
                return forms;
            }
            foreach (var feminine in new[] { true, false })
            {
                if (!gender.Contains(feminine ? "f" : "m"))
                {
                    continue;
                }
                string[] endings;
                var stem = noun;
                var last = noun[noun.Length - 1];
                if (!EndsInVowel(noun))
                {
                    endings = feminine
                        ? new[] { "a", "ên", "ê", "an", "ek", "in", "eke", "ine", "ekê", "inan", "ino" }
                        : new[] { "ê", "ên", "î", "an", "ek", "in", "ekî", "ine", "inan", "o", "ino" };
                }
                else if (last == 'ê')
                {
                    // dê: diya, diyê is written with -iy- in place of the final ê; the oblique of a feminine one is itself.
                    stem = noun.Substring(0, noun.Length - 1);
                    endings = feminine
                        ? new[] { "iya", "iyên", "iyan", "iyek", "iyin", "iyeke", "iyine", "iyekê", "iyinan", "iyino" }
                        : new[] { "iyê", "iyên", "iyî", "iyan", "iyek", "iyin", "iyekî", "iyine", "iyinan", "iyo", "iyino" };
                }
                else
                {
                    endings = feminine
                        ? new[] { "ya", "yên", "yê", "yan", "yek", "yin", "yeke", "yine", "yekê", "yinan", "yino" }
                        : new[] { "yê", "yên", "yî", "yan", "yek", "yin", "yekî", "yine", "yinan", "yo", "yino" };
                }
                var own = endings.Select(e => stem + e).ToList();
                // The oblique of a feminine noun in -ê (dê) and of a masculine one in -î (mêvanî) is the noun itself.
                if (last == 'ê' && feminine)
                {
                    own.Insert(2, noun);
                }
                if (last == 'î' && !feminine)
                {
                    own[2] = noun;
                }
                forms.AddRange(own);
            }
            return Spelled(forms, weqfSpelling);
        }

        /// <summary>The forms of a verb in every standard tense and mood, positive and negative
        /// (ra, pêçîn, pêçand: radipêçîne, ranapêçîne, rapêçîne, rapêçand, radipêçand, rapêçandiye, rapêçandibû, ...).</summary>
        /// <param name="transitive">False for an intransitive verb, whose past stem in -î also has a form in -iya
        /// (gerîn: gerî and geriya, the Weqf's gerîya).</param>
        public static IReadOnlyList<string> VerbForms(string preverb, string present, string past, bool weqfSpelling = true,
            bool? transitive = null)
        {
            var forms = new List<string>(PresentAndPast(preverb, present, past));
            if (transitive == false && past.EndsWith("î", StringComparison.Ordinal))
            {
                forms.AddRange(PresentAndPast(preverb, "", past.Substring(0, past.Length - 1) + "iya"));
            }
            return Spelled(forms, weqfSpelling);
        }

        private static List<string> PresentAndPast(string preverb, string present, string past)
        {
            var forms = new List<string>();
            var bi = preverb.Length > 0 ? "" : "bi";
            if (present.Length > 0)
            {
                var ends = EndsInVowel(present) ? new[] { "m", "yî", "", "n" } : new[] { "im", "î", "e", "in" };
                var na = Na(present);
                foreach (var end in ends)
                {
                    forms.Add(preverb + "di" + present + end);          // radipêçîne
                    forms.Add(preverb + na + present + end);            // ranapêçîne
                    forms.Add(preverb + bi + present + end);            // (bila) rapêçîne, ez ê rapêçînim
                    forms.Add(preverb + "ne" + present + end);          // (bila) ranepêçîne
                }
                // Imperative: rapêçîne, rapêçînin; negative: ramepêçîne.
                forms.Add(preverb + "me" + present + (EndsInVowel(present) ? "" : "e"));
                forms.Add(preverb + "me" + present + (EndsInVowel(present) ? "n" : "in"));
            }
            if (past.Length > 0)
            {
                var vowel = EndsInVowel(past);
                var ends = !vowel ? new[] { "im", "î", "", "in" }
                    : past.EndsWith("î", StringComparison.Ordinal) ? new[] { "m", "", "n" } : new[] { "m", "yî", "", "n" };
                foreach (var end in ends)
                {
                    forms.Add(preverb + past + end);                    // rapêçand
                    forms.Add(preverb + "ne" + past + end);             // ranepêçand
                    forms.Add(preverb + "di" + past + end);             // radipêçand
                    forms.Add(preverb + "nedi" + past + end);           // ranedipêçand
                }
                // -ibû, -ibe after a consonant, -bû after a vowel (rapêçandibû, pîqîbû); -iye, -ye in the perfect.
                var i = I(past);
                var compound = new List<string>();
                compound.AddRange(new[] { "bûm", "bûyî", "bû", "bûn" }.Select(e => i + e));
                compound.AddRange(new[] { "bûme", "bûyiye", "bûye", "bûne" }.Select(e => i + e));
                compound.AddRange(new[] { "bim", "bî", "be", "bin" }.Select(e => i + e));
                compound.AddRange(new[] { "bûma", "bûyayî", "bûya", "bûna" }.Select(e => i + e));
                compound.AddRange(vowel ? new[] { "me", "yî", "ye", "ne" } : new[] { "ime", "iyî", "iye", "ine" });
                foreach (var end in compound)
                {
                    forms.Add(preverb + past + end);                    // rapêçandibû, rapêçandiye
                    forms.Add(preverb + "ne" + past + end);
                }
                // Subjunctive and conditional past: (bila) bipêçanda, ez ê rapêçandama.
                var ama = past.EndsWith("ya", StringComparison.Ordinal) ? new[] { "ma", "yî", "", "na" }
                    : vowel ? new[] { "ma", "yayî", "ya", "na" } : new[] { "ama", "ayî", "a", "ana" };
                foreach (var end in ama)
                {
                    forms.Add(preverb + bi + past + end);
                    forms.Add(preverb + "ne" + past + end);
                }
                // The participle: rapêçandî, a rapêçandî.
                if (!past.EndsWith("î", StringComparison.Ordinal))
                {
                    forms.Add(preverb + past + (vowel ? "yî" : "î"));
                }
            }
            return forms;
        }

        /// <summary>Six forms to show: present, subjunctive and negative of the third person, then past, perfect and
        /// pluperfect (radipêçîne, rapêçîne, ranapêçîne; min rapêçand, min rapêçandîye, min rapêçandibû). The past shows
        /// how the verb agrees: a transitive one with min (min rapêçand), an intransitive one with ez (ez pîqîm).</summary>
        public static (IReadOnlyList<string> Present, IReadOnlyList<string> Past) VerbExamples(string preverb, string present, string past,
            bool weqfSpelling = true, bool transitive = true)
        {
            var presentForms = new List<string>();
            if (present.Length > 0)
            {
                var third = present + (EndsInVowel(present) ? "" : "e");
                presentForms.Add(preverb + "di" + third);
                presentForms.Add(preverb + (preverb.Length > 0 ? "" : "bi") + third);
                presentForms.Add(preverb + Na(present) + third);
            }
            var pastForms = new List<string>();
            if (past.Length > 0)
            {
                var vowel = EndsInVowel(past);
                if (transitive)
                {
                    pastForms.Add("min " + preverb + past);
                    pastForms.Add("min " + preverb + past + (vowel ? "ye" : "iye"));
                    pastForms.Add("min " + preverb + past + I(past) + "bû");
                }
                else
                {
                    pastForms.Add("ez " + preverb + past + (vowel ? "m" : "im"));
                    pastForms.Add("ez " + preverb + past + (vowel ? "me" : "ime"));
                    pastForms.Add("ez " + preverb + past + I(past) + "bûm");
                }
            }
            return (Spelled(presentForms, weqfSpelling), Spelled(pastForms, weqfSpelling));
        }

        // na- before a consonant (nakim), nay- before most vowels (nayêm), n- before a (nanîm → nanîn: n + anîn).
        private static string Na(string present) =>
            "eêiîouû".IndexOf(present[0]) >= 0 ? "nay" : present[0] == 'a' ? "n" : "na";

        // The i- before the forms of bûn after a past stem: kiribû, but pîqîbû, çûbû, and -yibû after other vowels.
        private static string I(string past) =>
            !EndsInVowel(past) ? "i"
            : past.EndsWith("ya", StringComparison.Ordinal) || past.EndsWith("î", StringComparison.Ordinal)
              || past.EndsWith("û", StringComparison.Ordinal) ? "" : "yi";

        // Wîkîferheng writes -iy-, the Weqf -îy- (kiriye, kirîye). Only the dictionary's own spelling is added:
        // with the Weqf, -iye then passes only where its -îy- rule is off in Tercîh, as for any other word.
        private static IReadOnlyList<string> Spelled(IEnumerable<string> forms, bool weqfSpelling) =>
            forms.Select(f => weqfSpelling ? f.Replace("iy", "îy") : f.Replace("îy", "iy"))
                .Where(f => f.Length > 0).Distinct(StringComparer.Ordinal).ToList();
    }
}
