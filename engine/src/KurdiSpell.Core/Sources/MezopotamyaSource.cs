using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace KurdiSpell.Core.Sources
{
    /// <summary>Dictionary built from the Weqfa Mezopotamyayê word list, used with the foundation's permission.</summary>
    /// <remarks>The files are made by tools/mezopotamya/convert.py and are not part of the repository.</remarks>
    public sealed class MezopotamyaSource : HunspellSource
    {
        public const string SourceId = "mezopotamya";
        public const string BaseName = "ku_mezopotamya";
        public const string Name = "Weqfa Mezopotamyayê";

        private MezopotamyaSource(WeCantSpell.Hunspell.WordList words, ICollection<string>? lowercaseNames = null,
                                  ICollection<string>? nominal = null, ICollection<string>? masculine = null,
                                  ICollection<string>? lightVerbs = null, ICollection<string>? fromWikiferheng = null,
                                  IDictionary<string, string>? aliases = null) : base(words)
        {
            LowercaseNames = lowercaseNames ?? new HashSet<string>(StringComparer.Ordinal);
            Nominal = nominal ?? new HashSet<string>(StringComparer.Ordinal);
            Masculine = masculine ?? new HashSet<string>(StringComparer.Ordinal);
            LightVerbs = lightVerbs ?? new HashSet<string>(StringComparer.Ordinal);
            FromWikiferheng = fromWikiferheng ?? new HashSet<string>(StringComparer.Ordinal);
            Aliases = aliases ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }

        /// <summary>Non-standard word -> (standard word, "weqf" | "oblique" | "wiki"), from the .reasons file.</summary>
        public IDictionary<string, List<KeyValuePair<string, string>>> Reasons { get; private set; } =
            new Dictionary<string, List<KeyValuePair<string, string>>>(StringComparer.Ordinal);

        // Letters of other alphabets that the dictionary replaces.
        private static readonly string[] ForeignLetters = { "ı", "İ", "ü", "Ü", "ö", "Ö", "ğ" };

        /// <summary>The spelling rules that turn the word into the suggestion (tevkariyê → hevkarîyê: a Wîkîferheng variant and -îy-).</summary>
        public IList<CorrectionReason> ReasonsFor(string word, string suggestion)
        {
            var reasons = new List<CorrectionReason>();
            var w = word.ToLowerInvariant();
            var s = suggestion.ToLowerInvariant();
            // Names keep their capital in the word list (Abdulla → Evdila).
            var pair = PairFor(word, suggestion) ?? PairFor(w, s);
            if (pair != null)
            {
                reasons.Add(pair);
            }
            // partiyeke → partîyeka: the -îy- fix with the preferred -eka.
            var sEke = s.EndsWith("eka", StringComparison.Ordinal) ? s.Substring(0, s.Length - 1) + "e" : s;
            if (w.Contains("iy") && (w.Replace("iy", "îy") == s || w.Replace("iy", "îy") == sEke || (pair != null && s.Contains("îy"))))
            {
                reasons.Add(new CorrectionReason(CorrectionRule.Iy, ""));
            }
            if (pair == null && w.StartsWith("mu", StringComparison.Ordinal) &&
                ("mi" + w.Substring(2) == s || (w.StartsWith("mua", StringComparison.Ordinal) && "mie" + w.Substring(3) == s)))
            {
                reasons.Add(new CorrectionReason(CorrectionRule.Mu, ""));
            }
            foreach (var letter in ForeignLetters)
            {
                if (word.Contains(letter) && !suggestion.Contains(letter))
                {
                    reasons.Add(new CorrectionReason(CorrectionRule.Letter, letter));
                }
            }
            // Together with the -îy- fix (deriyekê → derîyekî) the stems match once -iy- is written -îy-.
            var gender = GenderReason(w, s) ?? GenderReason(w.Replace("iy", "îy"), s);
            if (gender != null)
            {
                reasons.Add(gender);
            }
            return reasons;
        }

        /// <summary>Endings that differ by gender: masculine first, feminine second (indefinite, oblique, izafe).</summary>
        private static readonly (string Masculine, string Feminine)[] GenderEndings =
        {
            ("ekî", "ekê"), ("ekî", "eke"), ("ekî", "eka"), ("î", "ê"), ("î", "a"),
        };

        /// <summary>Masculine endings of the table above, for telling which way a gender reason goes.</summary>
        public static bool IsMasculineEnding(string ending) => ending == "ekî" || ending == "î";

        // deverekî → devereka: the suggestion keeps the stem and swaps an ending of one gender for the other's,
        // and the Weqf gives the stem that other gender only. Works for any noun in the list, by its gender.
        private CorrectionReason? GenderReason(string w, string s)
        {
            foreach (var (masculine, feminine) in GenderEndings)
            {
                foreach (var (wrong, right, gender) in new[] { (masculine, feminine, "mê"), (feminine, masculine, "nêr") })
                {
                    if (!w.EndsWith(wrong, StringComparison.Ordinal) || !s.EndsWith(right, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    var stem = w.Substring(0, w.Length - wrong.Length);
                    if (stem.Length < 2 || s != stem + right)
                    {
                        continue;
                    }
                    // After a vowel the ending takes a y (xaniyekî: xanî); the gender is the stem's without it.
                    foreach (var noun in new[] { stem, stem.EndsWith("y", StringComparison.Ordinal) ? stem.Substring(0, stem.Length - 1) : null })
                    {
                        if (noun != null && noun.Length >= 2 && GenderOf(noun) == gender)
                        {
                            return new CorrectionReason(CorrectionRule.Gender, noun, wrong);
                        }
                    }
                }
            }
            return null;
        }

        // The word-list pair behind the suggestion: the whole word, or the start of an inflected form (şiklekî: şikl → şekil).
        private CorrectionReason? PairFor(string w, string s)
        {
            // The whole word matches at any length (fêm → fam, cî → cih); a start of an inflected form needs 4 letters.
            for (var length = w.Length; length >= Math.Min(4, w.Length); length--)
            {
                var start = w.Substring(0, length);
                var keys = new List<string> { start, start.Replace("iy", "îy") };
                if (start.EndsWith("i", StringComparison.Ordinal))
                {
                    keys.Add(start.Substring(0, start.Length - 1) + "î");
                }
                // A listed word in -e whose e dropped before a vowel ending (bexçê: bexçe → baxçe, baxçeyê).
                var dropped = DroppedE(start, w.Substring(length));
                if (dropped != null)
                {
                    keys.Add(dropped);
                }
                foreach (var key in keys)
                {
                    if (!Reasons.TryGetValue(key, out var rights))
                    {
                        continue;
                    }
                    foreach (var right in rights)
                    {
                        var standard = right.Key.Replace('_', ' ');
                        // xaniyê → xanîyê only differs in i/î before y: the -îy- rule explains that, not a variant.
                        // Without -iy- in the word (girîng → giring) the list pair is the only explanation.
                        if (w.Contains("iy") && key.Replace('i', 'î') == standard.Replace('i', 'î'))
                        {
                            continue;
                        }
                        var rest = key == dropped ? EndingAfter(standard, w.Substring(length)) : Glide(key, standard, w.Substring(length));
                        if (length == w.Length ? standard == s
                            : s.StartsWith(standard, StringComparison.Ordinal) && SameEnding(rest, s.Substring(standard.Length)))
                        {
                            var rule = right.Value == "oblique" ? CorrectionRule.Oblique
                                : right.Value == "wiki" ? CorrectionRule.Variant : CorrectionRule.Weqf;
                            return new CorrectionReason(rule, standard, key);
                        }
                    }
                }
            }
            return null;
        }

        /// <summary>The ending without the -y- that only a vowel-final wrong word needs (xetere-yan → xeter-an).</summary>
        public static string Glide(string wrong, string standard, string rest) =>
            rest.StartsWith("y", StringComparison.Ordinal) && wrong.Length > 0 && standard.Length > 0
            && Vowels.IndexOf(wrong[wrong.Length - 1]) >= 0 && Vowels.IndexOf(standard[standard.Length - 1]) < 0
                ? rest.Substring(1) : rest;

        private const string Vowels = "aeêiîouû";

        /// <summary>The listed word in -e that a form lost its e from before a vowel ending (bexçê → bexçe), or null.</summary>
        public static string? DroppedE(string start, string rest) =>
            (rest == "ê" || rest == "a" || rest == "î" || rest == "ên") && start.Length >= 4
            && Vowels.IndexOf(start[start.Length - 1]) < 0 ? start + "e" : null;

        /// <summary>The ending as the standard word takes it: -y- after a vowel (baxçe + ê → baxçeyê).</summary>
        public static string EndingAfter(string standard, string rest) =>
            standard.Length > 0 && Vowels.IndexOf(standard[standard.Length - 1]) >= 0 ? "y" + rest : rest;

        // The rest of an inflected form is kept, up to -îy- and -eka (şiklekî → şekilekî, not part → partîyeka).
        private static bool SameEnding(string wrongRest, string rightRest)
        {
            var rest = wrongRest.Replace("iy", "îy");
            return rest == rightRest || (rightRest.EndsWith("eka", StringComparison.Ordinal) && rest == rightRest.Substring(0, rightRest.Length - 1) + "e")
                || IsGenderSwap(rest, rightRest);
        }

        // The indefinite ending of the other gender, which the suggestion takes to fit the standard word (eke → ekî).
        private static bool IsGenderSwap(string wrongRest, string rightRest) =>
            wrongRest.Length == 3 && rightRest.Length == 3 && wrongRest.StartsWith("ek", StringComparison.Ordinal)
            && rightRest.StartsWith("ek", StringComparison.Ordinal) && "eaîê".IndexOf(wrongRest[2]) >= 0 && "eaîê".IndexOf(rightRest[2]) >= 0;

        /// <summary>Standard words without a Wîkîferheng page -> a non-standard spelling that has one (şêir: şiîr).</summary>
        public IDictionary<string, string> Aliases { get; }

        /// <summary>The spelling whose Wîkîferheng page defines the word or its stem, or null.</summary>
        public string? AliasOf(string word)
        {
            foreach (var form in new[] { word, word.ToLowerInvariant() })
            {
                var stem = RootOf(form);
                if (stem != null && Aliases.TryGetValue(stem.Length == 0 ? form : stem, out var alias))
                {
                    return alias;
                }
            }
            return null;
        }

        protected override bool WritesIyWithCircumflex => true;

        /// <summary>Dictionary stems the Weqf list lacks, taken from Wîkîferheng (miesir).</summary>
        public ICollection<string> FromWikiferheng { get; }

        /// <summary>True if the word, or the stem it is a form of, comes from Wîkîferheng, not the Weqf list.</summary>
        public bool IsFromWikiferheng(string word) => WikiferhengStemOf(word) != null;

        /// <summary>True if the Weqf itself lists the word as a noun with a gender; cot is a Weqf adjective, so its
        /// gender as a noun comes from Wîkîferheng.</summary>
        public bool WeqfGivesGender(string noun) =>
            Translations.TryGetValue(noun, out var list) && list.Any(t => t.PartOfSpeech == "noun" && t.Gender.Length > 0);

        /// <summary>The Wîkîferheng stem the word is or is a form of (agihînên: agihîn), or null when it is not from
        /// Wîkîferheng. Wîkîferheng has a page for the stem, not always for the form.</summary>
        public string? WikiferhengStemOf(string word)
        {
            var lower = word.ToLowerInvariant();
            foreach (var form in new[] { word, lower })
            {
                var stem = RootOf(form);
                // An accepted stem itself has an empty root.
                var entry = stem == null ? null : stem.Length == 0 ? form : stem;
                if (entry != null && FromWikiferheng.Contains(entry))
                {
                    return entry;
                }
            }
            return null;
        }

        /// <summary>Words that are only masculine nouns, for the after-preposition rule.</summary>
        public ICollection<string> Masculine { get; }

        /// <summary>Forms of light verbs (kirin, xistin…), which end the after-preposition rule.</summary>
        public ICollection<string> LightVerbs { get; }

        /// <summary>"Preposition noun" pairs that start compound verbs (bi dest, ji bîr), from the .compound file.</summary>
        public ICollection<string> CompoundStarts { get; private set; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Two-word forms the word list writes apart (ligel → li gel, biasanî → bi asanî), as "li gel".
        /// Their noun is part of a fixed phrase, not a noun taking a case ending.</summary>
        public ICollection<string> SeparatePhrases =>
            _separatePhrases ??= new HashSet<string>(
                Reasons.Values.SelectMany(l => l).Select(r => r.Key).Where(k => k.Count(c => c == '_') == 1)
                    .Select(k => k.Replace('_', ' ')), StringComparer.Ordinal);

        private ICollection<string>? _separatePhrases;

        /// <summary>Nouns and adjectives of the word list, for the copula rule.</summary>
        public ICollection<string> Nominal { get; }

        /// <summary>Forms of peoples, languages, religions, days, months and seasons, which the guide writes in lowercase.</summary>
        public ICollection<string> LowercaseNames { get; }

        public override string Id => SourceId;
        public override string DisplayName => Name;

        public override string Attribution => "Ferheng: Weqfa Mezopotamyayê (https://wmezopotamyaye.org/), bi destûra weqfê.";

        /// <summary>True if ku_mezopotamya.aff/.dic are in the directory.</summary>
        public static bool FilesExist(string directory) =>
            File.Exists(Path.Combine(directory, BaseName + ".aff")) && File.Exists(Path.Combine(directory, BaseName + ".dic"));

        /// <summary>Loads ku_mezopotamya.aff/.dic, and the word lists .lower, .nominal, .masculine, .light, .compound, .trans, .wiki and .alias if present.</summary>
        public static MezopotamyaSource FromDirectory(string directory) =>
            new MezopotamyaSource(Load(directory, BaseName), ReadList(directory, ".lower"), ReadList(directory, ".nominal"),
                ReadList(directory, ".masculine"), ReadList(directory, ".light"), ReadList(directory, ".wiki"),
                ReadAliases(directory)) { Reasons = ReadReasons(directory), Genders = ReadGenders(directory, out var noSuggest), NoSuggest = noSuggest,
                  Disputed = ReadDisputed(directory), CompoundStarts = ReadList(directory, ".compound") ?? new HashSet<string>(StringComparer.Ordinal),
                  Translations = ReadTranslations(directory) };

        /// <summary>Weqf non-standard words that Wîkîferheng defines as words of their own -> their Weqf forms.</summary>
        public IDictionary<string, List<string>> Disputed { get; private set; } =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);

        private static Dictionary<string, List<string>> ReadDisputed(string directory)
        {
            var disputed = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var path = Path.Combine(directory, BaseName + ".disputed");
            if (File.Exists(path))
            {
                foreach (var parts in File.ReadAllLines(path).Select(l => l.Split('\t')).Where(p => p.Length == 2))
                {
                    if (!disputed.TryGetValue(parts[0], out var list))
                    {
                        disputed[parts[0]] = list = new List<string>();
                    }
                    list.Add(parts[1].Replace('_', ' '));
                }
            }
            return disputed;
        }

        /// <summary>Noun gender in the Weqf dictionary: "mê", "nêr", "nêr û mê", or null.</summary>
        public string? GenderOf(string word) => Genders.TryGetValue(word, out var gender) ? gender : null;

        public IDictionary<string, string> Genders { get; private set; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Stems accepted but never suggested (Wikipedia names), from the .dic's NOSUGGEST flag.</summary>
        public ICollection<string> NoSuggest { get; private set; } = new HashSet<string>(StringComparer.Ordinal);

        // Two-letter noun flags of the .dic: Nf, Ng, Sf, Sg feminine; Nm, Nn, Sm, Sn masculine.
        private static Dictionary<string, string> ReadGenders(string directory, out HashSet<string> noSuggest)
        {
            var genders = new Dictionary<string, string>(StringComparer.Ordinal);
            noSuggest = new HashSet<string>(StringComparer.Ordinal);
            var path = Path.Combine(directory, BaseName + ".dic");
            if (!File.Exists(path))
            {
                return genders;
            }
            foreach (var line in File.ReadLines(path))
            {
                var slash = line.IndexOf('/');
                if (slash <= 0)
                {
                    continue;
                }
                bool feminine = false, masculine = false;
                for (var i = slash + 1; i + 1 < line.Length; i += 2)
                {
                    if (line[i] == 'N' && line[i + 1] == 's')
                    {
                        noSuggest.Add(line.Substring(0, slash));
                        continue;
                    }
                    if (line[i] != 'N' && line[i] != 'S')
                    {
                        continue;
                    }
                    feminine |= line[i + 1] == 'f' || line[i + 1] == 'g';
                    masculine |= line[i + 1] == 'm' || line[i + 1] == 'n';
                }
                if (feminine || masculine)
                {
                    genders[line.Substring(0, slash)] = feminine && masculine ? "nêr û mê" : feminine ? "mê" : "nêr";
                }
            }
            return genders;
        }

        /// <summary>The Weqf's Turkish, English and Persian translations per word, from the .trans file.</summary>
        public IDictionary<string, List<Translation>> Translations { get; private set; } =
            new Dictionary<string, List<Translation>>(StringComparer.Ordinal);

        /// <summary>The Weqf entry that explains the word, and its translations: the word itself, the stem it is a
        /// form of (bajarî: bajar), or for a non-standard spelling the Weqf word it is listed under (pejn: pêjn).</summary>
        public KeyValuePair<string, List<Translation>>? TranslationsFor(string word)
        {
            var lower = word.ToLowerInvariant();
            var candidates = new List<string> { word, lower };
            foreach (var form in new[] { word, lower })
            {
                var root = RootOf(form);
                if (!string.IsNullOrEmpty(root))
                {
                    candidates.Add(root!);
                }
            }
            if (Disputed.TryGetValue(lower, out var disputed))
            {
                candidates.AddRange(disputed);
            }
            if (Reasons.TryGetValue(lower, out var pairs))
            {
                candidates.AddRange(pairs.Where(p => p.Value == "weqf").Select(p => p.Key));
            }
            foreach (var candidate in candidates)
            {
                if (Translations.TryGetValue(candidate, out var found))
                {
                    return new KeyValuePair<string, List<Translation>>(candidate, found);
                }
            }
            return null;
        }

        private static Dictionary<string, List<Translation>> ReadTranslations(string directory)
        {
            var translations = new Dictionary<string, List<Translation>>(StringComparer.Ordinal);
            var path = Path.Combine(directory, BaseName + ".trans");
            if (File.Exists(path))
            {
                // word, Turkish, English and, in newer data, Persian and the word type ("noun:fm").
                foreach (var parts in File.ReadAllLines(path).Select(l => l.Split('\t')).Where(p => p.Length >= 3 && p.Length <= 5))
                {
                    if (!translations.TryGetValue(parts[0], out var list))
                    {
                        translations[parts[0]] = list = new List<Translation>();
                    }
                    list.Add(new Translation(parts[1], parts[2], parts.Length >= 4 ? parts[3] : "", parts.Length == 5 ? parts[4] : ""));
                }
            }
            return translations;
        }

        private static Dictionary<string, List<KeyValuePair<string, string>>> ReadReasons(string directory)
        {
            var reasons = new Dictionary<string, List<KeyValuePair<string, string>>>(StringComparer.Ordinal);
            var path = Path.Combine(directory, BaseName + ".reasons");
            if (File.Exists(path))
            {
                foreach (var parts in File.ReadAllLines(path).Select(l => l.Split('\t')).Where(p => p.Length == 3))
                {
                    if (!reasons.TryGetValue(parts[0], out var list))
                    {
                        reasons[parts[0]] = list = new List<KeyValuePair<string, string>>();
                    }
                    list.Add(new KeyValuePair<string, string>(parts[1], parts[2]));
                }
            }
            return reasons;
        }

        private static Dictionary<string, string>? ReadAliases(string directory)
        {
            var path = Path.Combine(directory, BaseName + ".alias");
            if (!File.Exists(path))
            {
                return null;
            }
            var aliases = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var parts in File.ReadAllLines(path).Select(l => l.Split('\t')).Where(p => p.Length == 2))
            {
                aliases[parts[0]] = parts[1];
            }
            return aliases;
        }

        public static MezopotamyaSource FromStreams(Stream dic, Stream aff) => new MezopotamyaSource(Load(dic, aff));

        private static HashSet<string>? ReadList(string directory, string extension)
        {
            var path = Path.Combine(directory, BaseName + extension);
            return File.Exists(path)
                ? new HashSet<string>(File.ReadAllLines(path).Select(l => l.Trim()).Where(l => l.Length > 0), StringComparer.Ordinal)
                : null;
        }
    }
}
