using System;
using System.Collections.Generic;
using System.Linq;

namespace KurdiSpell.Core.Checking
{
    /// <summary>A word of the user's dictionary with what kind of word it is, so its other forms are accepted too
    /// (pîqîn as a feminine noun and a verb: pîqîna, pîqînê, dipîqe, pîqî).</summary>
    /// <remarks>A line of ferhenga-min.txt is the word, then its types after tabs: noun:f, noun:m, noun:fm, adj, name,
    /// and verb:present/past with the verb's two stems (verb:pîq/pîqî), then its preverb if it has one
    /// (rapêçandin: verb:pêçîn/pêçand/ra), and transitive or intransitive; name:f, name:m, name:fm for a name with its
    /// gender (plain name: either gender's endings). A word without types is accepted as written.</remarks>
    public sealed class UserEntry
    {
        public UserEntry(string word)
        {
            Word = word;
        }

        public string Word { get; }

        /// <summary>"f", "m" or "fm" for a noun, else null.</summary>
        public string? NounGender { get; set; }

        public bool IsAdjective { get; set; }

        /// <summary>A name of a person or place, which takes the endings of names (Amedê).</summary>
        public bool IsName { get; set; }

        /// <summary>"f", "m" or "fm" for a name whose gender was given (Amed: f, Amedê, Amedê; Mehmûd: m, Mehmûdî),
        /// else null.</summary>
        public string? NameGender { get; set; }

        /// <summary>True for a transitive verb (min rapêçand), false for an intransitive one (ez pîqîm), null if not given.</summary>
        public bool? Transitive { get; set; }

        /// <summary>The present stem of a verb (pîq in dipîqe), or null.</summary>
        public string? PresentStem { get; set; }

        /// <summary>The past stem of a verb (pîqî in pîqî, pîqîbû), or null.</summary>
        public string? PastStem { get; set; }

        /// <summary>The preverb before di-, na- and the stem (ra in radipêçîne), or empty.</summary>
        public string Preverb { get; set; } = "";

        public bool IsVerb => !string.IsNullOrEmpty(PresentStem) || !string.IsNullOrEmpty(PastStem);

        public bool HasTypes => NounGender != null || IsAdjective || IsName || IsVerb;

        /// <summary>The types after the word, as written in the file.</summary>
        public IEnumerable<string> Tags()
        {
            if (NounGender != null)
            {
                yield return "noun:" + NounGender;
            }
            if (IsAdjective)
            {
                yield return "adj";
            }
            if (IsName)
            {
                yield return NameGender == null ? "name" : "name:" + NameGender;
            }
            if (IsVerb)
            {
                yield return "verb:" + PresentStem + "/" + PastStem + (Preverb.Length > 0 ? "/" + Preverb : "");
                if (Transitive != null)
                {
                    yield return Transitive.Value ? "transitive" : "intransitive";
                }
            }
        }

        public string ToLine() => string.Join("\t", new[] { Word }.Concat(Tags()));

        /// <summary>Reads a line of the file; types it does not know are left out.</summary>
        public static UserEntry Parse(string word, IEnumerable<string> tags)
        {
            var entry = new UserEntry(word);
            foreach (var raw in tags)
            {
                var tag = raw.Trim();
                if (tag.StartsWith("noun:", StringComparison.Ordinal))
                {
                    var gender = tag.Substring(5);
                    entry.NounGender = gender == "f" || gender == "m" || gender == "fm" ? gender : entry.NounGender;
                }
                else if (tag == "adj")
                {
                    entry.IsAdjective = true;
                }
                else if (tag == "name")
                {
                    entry.IsName = true;
                }
                else if (tag.StartsWith("name:", StringComparison.Ordinal))
                {
                    var gender = tag.Substring(5);
                    entry.IsName = true;
                    entry.NameGender = gender == "f" || gender == "m" || gender == "fm" ? gender : null;
                }
                else if (tag == "transitive" || tag == "intransitive")
                {
                    entry.Transitive = tag == "transitive";
                }
                else if (tag.StartsWith("verb:", StringComparison.Ordinal))
                {
                    var stems = tag.Substring(5).Split('/');
                    entry.PresentStem = stems[0].Trim();
                    entry.PastStem = stems.Length > 1 ? stems[1].Trim() : "";
                    entry.Preverb = stems.Length > 2 ? stems[2].Trim() : "";
                }
            }
            return entry;
        }

        /// <summary>Adds the other entry's types to this one (a word added once as a noun, later as a verb).</summary>
        public void Merge(UserEntry other)
        {
            if (other.NounGender != null)
            {
                NounGender = NounGender == null || NounGender == other.NounGender ? other.NounGender : "fm";
            }
            IsAdjective |= other.IsAdjective;
            if (other.IsName)
            {
                NameGender = !IsName || NameGender == other.NameGender ? other.NameGender
                    : NameGender == null || other.NameGender == null ? null : "fm";
                IsName = true;
            }
            if (other.IsVerb)
            {
                PresentStem = other.PresentStem;
                PastStem = other.PastStem;
                Preverb = other.Preverb;
                Transitive = other.Transitive ?? Transitive;
            }
        }

        /// <summary>The preverb and stems a verb's infinitive most likely has (rapêçandin: ra, pêçîn, pêçand); a preverb
        /// only when the verb after it is a known word.</summary>
        public static (string Preverb, string Present, string Past) GuessVerb(string infinitive, Func<string, bool>? isWord)
        {
            var (preverb, verb) = Inflection.SplitPreverb(infinitive, isWord);
            var (present, past) = GuessStems(verb);
            return (preverb, present, past);
        }

        /// <summary>Whether a verb is most likely transitive, from its infinitive: -andin verbs are (sotandin), -în, -ûn and
        /// -an verbs are not (pîqîn, çûn, man); others mostly are (kirin, gotin).</summary>
        public static bool GuessTransitive(string verb) =>
            verb.EndsWith("andin", StringComparison.Ordinal)
            || !(verb.EndsWith("în", StringComparison.Ordinal) || verb.EndsWith("ûn", StringComparison.Ordinal)
                 || verb.EndsWith("an", StringComparison.Ordinal));

        /// <summary>The stems a verb's infinitive most likely has; the user can change them.</summary>
        /// <remarks>pîqîn: pîq, pîqî. sotandin: sotîn, sotand. kirin, gotin: kir, got (the present stem is often
        /// irregular: dike, dibêje). çûn: çû.</remarks>
        public static (string Present, string Past) GuessStems(string infinitive)
        {
            if (infinitive.EndsWith("andin", StringComparison.Ordinal) && infinitive.Length > 5)
            {
                var root = infinitive.Substring(0, infinitive.Length - 5);
                return (root + "în", root + "and");
            }
            if (infinitive.EndsWith("în", StringComparison.Ordinal) && infinitive.Length > 2)
            {
                return (infinitive.Substring(0, infinitive.Length - 2), infinitive.Substring(0, infinitive.Length - 1));
            }
            if (infinitive.EndsWith("in", StringComparison.Ordinal) && infinitive.Length > 2)
            {
                var past = infinitive.Substring(0, infinitive.Length - 2);
                return (past, past);
            }
            if (infinitive.EndsWith("n", StringComparison.Ordinal) && infinitive.Length > 1)
            {
                var past = infinitive.Substring(0, infinitive.Length - 1);
                return (past, past);
            }
            return (infinitive, infinitive);
        }
    }
}
