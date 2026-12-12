using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using KurdiSpell.Core.Text;

namespace KurdiSpell.Core.Checking
{
    /// <summary>Writing rules of the Weqf's spelling guide (Rêbera Rastnivîsînê) that the add-in checks.</summary>
    public enum StyleRule
    {
        /// <summary>No space before , . ; : ! ?</summary>
        SpaceBefore,

        /// <summary>A space after , ; : and after . ! ? that end a sentence.</summary>
        SpaceAfter,

        /// <summary>No space inside brackets and quotation marks.</summary>
        SpaceInside,

        /// <summary>One space between words.</summary>
        DoubleSpace,

        /// <summary>“ ” instead of straight quotation marks.</summary>
        Quotes,

        /// <summary>No apostrophe before an ending (Kurdistanê, 1979an).</summary>
        Apostrophe,

        /// <summary>No comma before jî and ku.</summary>
        CommaBefore,

        /// <summary>Decimal comma (4,25).</summary>
        Decimal,

        /// <summary>Thousands separated by spaces (1 212 245).</summary>
        Thousands,

        /// <summary>Percent sign before the number with a space (% 25).</summary>
        Percent,

        /// <summary>Dates as 21.03.2011.</summary>
        Date,

        /// <summary>The copula written apart (kurd im, swêdî ye).</summary>
        Copula,

        /// <summary>Peoples, languages, religions, days, months and seasons in lowercase.</summary>
        Lowercase,

        /// <summary>A masculine noun after a preposition in the oblique (ji bajarî).</summary>
        Oblique,

        /// <summary>A word the Weqf lists as a variant that Wîkîferheng defines as a word of its own (şênî, şînahî).</summary>
        Disputed,

        /// <summary>The ending of a number written in digits (1990î, 21ê, 2yan).</summary>
        NumberEnding,

        /// <summary>The standard second part of a circumposition: da, ra, ve (di malê da, ji te ra, ji alîyekî ve).</summary>
        Circumposition,

        /// <summary>A two-word circumposition left without its second part (ber bi jor → ber bi jor ve, di nav xelkê → di nav xelkê da).</summary>
        CircumpositionOpen,
    }

    /// <summary>A rule breach at [Start, Start + Length) of a paragraph text; Fix is null when none can be offered.</summary>
    public sealed class StyleFinding
    {
        public StyleFinding(StyleRule rule, int start, int length, string? fix)
        {
            Rule = rule;
            Start = start;
            Length = length;
            Fix = fix;
        }

        public StyleRule Rule { get; }
        public int Start { get; }
        public int Length { get; }
        public int End => Start + Length;
        public string? Fix { get; }

        public override string ToString() => $"{Rule}@{Start}+{Length}:{Fix}";
    }

    /// <summary>Finds breaches of the guide's punctuation, number and spelling-in-context rules in one paragraph.</summary>
    public sealed class StyleChecker
    {
        private const RegexOptions Options = RegexOptions.CultureInvariant;

        private static readonly Regex SpaceBefore = new Regex(
            @"(?<=[\p{L}\p{N})\]”""])[  ]+(?<mark>[,;:!?]|\.(?![.\p{L}\p{N}]))", Options);
        private static readonly Regex SpaceAfterComma = new Regex(@"(?<=\p{L})(?<mark>[,;:])(?=\p{L})", Options);
        private static readonly Regex SpaceAfterSentence = new Regex(@"(?<=\p{Ll}\p{Ll})(?<mark>[.!?])(?=\p{Lu}\p{Ll})", Options);
        private static readonly Regex SpaceAfterOpen = new Regex(@"(?<mark>[(\[“‘])[  ]+(?=[^\s…])", Options);
        private static readonly Regex SpaceBeforeClose = new Regex(@"(?<=[^\s…])[  ]+(?<mark>[)\]”])", Options);
        private static readonly Regex DoubleSpace = new Regex(@"(?<=\S)[  ]{2,}(?=\S)", Options);
        private static readonly Regex Apostrophe = new Regex(
            @"(?<![\p{L}\p{N}])(?<stem>\p{Lu}\p{L}*|\p{N}+)['’](?<end>yê|ya|yî|yan|yên|ê|a|î|an|ên|em|ek|ekê|ekî|eka|eke|e)(?![\p{L}\p{N}])",
            Options);
        private static readonly Regex CommaBefore = new Regex(@"(?<=[\p{L}\p{N}]),(?<next>[  ]+(?:jî|ku))(?!\p{L})", Options);
        private static readonly Regex Decimal = new Regex(@"(?<![\d.,])(?<int>\d+)\.(?<frac>\d{1,2})(?![\d.,])", Options);
        private static readonly Regex Thousands = new Regex(@"(?<![\d.,])\d{1,3}(?:\.\d{3})+(?![\d,]|\.\d)", Options);
        private static readonly Regex PercentAfter = new Regex(@"(?<![\d.,])(?<num>\d+(?:,\d+)?)[  ]?(?<sign>[%‰])", Options);
        private static readonly Regex PercentBefore = new Regex(
            @"(?<![\p{L}\p{N}])(?<ji>ji[  ]+)?(?<sign>[%‰])(?<space>[  ]*)(?<num>\d+(?:,\d+)?)", Options);
        private static readonly Regex Date = new Regex(@"(?<![\d.])(?<d>\d{1,2})\.(?<m>\d{1,2})\.(?<y>\d{4}|\d{2})(?![\d.])", Options);
        private static readonly Regex IsoDate = new Regex(@"(?<![\d-])(?<y>\d{4})-(?<m>\d{2})-(?<d>\d{2})(?![\d-])", Options);

        // Copula endings after a consonant and after a vowel (Ez kurd im, Ez swêdî me); -î is left out, as it is also the oblique ending.
        private static readonly string[] CopulaAfterConsonant = { "im", "in", "e" };
        private static readonly string[] CopulaAfterVowel = { "me", "yî", "ye", "ne" };
        private const string Vowels = "aeêiîouû";

        private readonly Func<string, bool, bool> _isWord;
        private readonly ICollection<string> _lowercase;
        private readonly ICollection<string> _nominal;
        private readonly ICollection<string> _masculine;
        private readonly ICollection<string> _lightVerbs;
        private readonly ICollection<string> _compoundStarts;
        private readonly ICollection<string> _phrases;

        // Prepositions after which the guide shows the oblique (ji bajarî, li malê, di çemî ra).
        private static readonly HashSet<string> Prepositions = new HashSet<string>(StringComparer.Ordinal) { "ji", "li", "di" };

        // Fixed expressions that keep the bare noun: di cih de "at once", di serî de "first of all".
        private static readonly HashSet<string> BareNounIdioms = new HashSet<string>(StringComparer.Ordinal)
            { "di cih de", "di serî de" };

        /// <param name="isWord">True if a word is correct; the second argument says whether it starts a sentence.</param>
        /// <param name="lowercaseNames">Forms of names written in lowercase (kurd, kurdî, gulanê).</param>
        /// <param name="nominal">Nouns and adjectives, the only words a copula is split from (kurdim: kurd im).</param>
        /// <param name="masculine">Words that are only masculine nouns (bajar, gund).</param>
        /// <param name="lightVerbs">Forms of light verbs; a noun before one is part of a compound verb (bi dest xistin).</param>
        public StyleChecker(Func<string, bool, bool> isWord, ICollection<string> lowercaseNames, ICollection<string> nominal,
                            ICollection<string>? masculine = null, ICollection<string>? lightVerbs = null,
                            ICollection<string>? compoundStarts = null, ICollection<string>? separatePhrases = null)
        {
            _phrases = separatePhrases ?? new HashSet<string>();
            _compoundStarts = compoundStarts ?? new HashSet<string>();
            _isWord = isWord;
            _lowercase = lowercaseNames;
            _nominal = nominal;
            _masculine = masculine ?? new HashSet<string>();
            _lightVerbs = lightVerbs ?? new HashSet<string>();
        }

        /// <summary>Breaches in the text, in order, without overlaps.</summary>
        /// <param name="isMasked">True for characters that stand for field codes or hidden text.</param>
        public IReadOnlyList<StyleFinding> Check(string text, Func<int, bool>? isMasked = null)
        {
            var blocked = new bool[text.Length];
            foreach (Match m in Tokenizer.Skipped.Matches(text))
            {
                for (var k = m.Index; k < m.Index + m.Length; k++)
                {
                    blocked[k] = true;
                }
            }
            if (isMasked != null)
            {
                for (var k = 0; k < text.Length; k++)
                {
                    blocked[k] |= isMasked(k);
                }
            }

            var found = new List<StyleFinding>();
            void Add(StyleRule rule, int start, int length, string? fix)
            {
                for (var k = Math.Max(0, start - 1); k < Math.Min(text.Length, start + length + 1); k++)
                {
                    if (blocked[k])
                    {
                        return;
                    }
                }
                found.Add(new StyleFinding(rule, start, length, fix));
            }

            foreach (Match m in SpaceBefore.Matches(text))
            {
                Add(StyleRule.SpaceBefore, m.Index, m.Length, m.Groups["mark"].Value);
            }
            foreach (var regex in new[] { SpaceAfterComma, SpaceAfterSentence })
            {
                foreach (Match m in regex.Matches(text))
                {
                    Add(StyleRule.SpaceAfter, m.Index, m.Length, m.Value + " ");
                }
            }
            foreach (var regex in new[] { SpaceAfterOpen, SpaceBeforeClose })
            {
                foreach (Match m in regex.Matches(text))
                {
                    Add(StyleRule.SpaceInside, m.Index, m.Length, m.Groups["mark"].Value);
                }
            }
            foreach (Match m in DoubleSpace.Matches(text))
            {
                Add(StyleRule.DoubleSpace, m.Index, m.Length, " ");
            }
            CheckQuotes(text, Add);
            foreach (Match m in Apostrophe.Matches(text))
            {
                Add(StyleRule.Apostrophe, m.Index, m.Length, m.Groups["stem"].Value + m.Groups["end"].Value);
            }
            foreach (Match m in CommaBefore.Matches(text))
            {
                Add(StyleRule.CommaBefore, m.Index, m.Length, m.Groups["next"].Value);
            }
            foreach (Match m in Decimal.Matches(text))
            {
                Add(StyleRule.Decimal, m.Index, m.Length, m.Groups["int"].Value + "," + m.Groups["frac"].Value);
            }
            foreach (Match m in Thousands.Matches(text))
            {
                Add(StyleRule.Thousands, m.Index, m.Length, m.Value.Replace('.', ' '));
            }
            CheckPercent(text, Add);
            CheckDates(text, Add);
            CheckWords(text, Add);

            var result = new List<StyleFinding>();
            foreach (var f in found.OrderBy(f => f.Start).ThenByDescending(f => f.Length))
            {
                if (result.Count == 0 || f.Start >= result[result.Count - 1].End)
                {
                    result.Add(f);
                }
            }
            return result;
        }

        // Straight quotes become “ ” when they pair up with each other or with a curly quote (“tu" after one is fixed).
        private static void CheckQuotes(string text, Action<StyleRule, int, int, string?> add)
        {
            var quotes = new List<int>();
            for (var k = 0; k < text.Length; k++)
            {
                if (text[k] == '"' || text[k] == '“' || text[k] == '”')
                {
                    quotes.Add(k);
                }
            }
            var open = -1;
            foreach (var k in quotes)
            {
                if (open < 0)
                {
                    // A stray closing quote opens nothing.
                    open = text[k] == '”' ? -1 : k;
                }
                else if (text[k] != '“')
                {
                    if (text[open] == '"')
                    {
                        add(StyleRule.Quotes, open, 1, "“");
                    }
                    if (text[k] == '"')
                    {
                        add(StyleRule.Quotes, k, 1, "”");
                    }
                    open = -1;
                }
                else
                {
                    open = k;
                }
            }
        }

        private static void CheckPercent(string text, Action<StyleRule, int, int, string?> add)
        {
            foreach (Match m in PercentAfter.Matches(text))
            {
                add(StyleRule.Percent, m.Index, m.Length, m.Groups["sign"].Value + " " + m.Groups["num"].Value);
            }
            foreach (Match m in PercentBefore.Matches(text))
            {
                var right = !m.Groups["ji"].Success && m.Groups["space"].Value.Length == 1;
                if (!right)
                {
                    add(StyleRule.Percent, m.Index, m.Length, m.Groups["sign"].Value + " " + m.Groups["num"].Value);
                }
            }
        }

        private static void CheckDates(string text, Action<StyleRule, int, int, string?> add)
        {
            foreach (Match m in Date.Matches(text))
            {
                int d = int.Parse(m.Groups["d"].Value), mo = int.Parse(m.Groups["m"].Value);
                if (d < 1 || d > 31 || mo < 1 || mo > 12)
                {
                    continue;
                }
                var year = m.Groups["y"].Value;
                if (year.Length == 2)
                {
                    // The century cannot be guessed, so the date is only marked.
                    add(StyleRule.Date, m.Index, m.Length, null);
                }
                else if (m.Groups["d"].Length == 1 || m.Groups["m"].Length == 1)
                {
                    add(StyleRule.Date, m.Index, m.Length, $"{d:00}.{mo:00}.{year}");
                }
            }
            foreach (Match m in IsoDate.Matches(text))
            {
                int d = int.Parse(m.Groups["d"].Value), mo = int.Parse(m.Groups["m"].Value);
                if (d >= 1 && d <= 31 && mo >= 1 && mo <= 12)
                {
                    add(StyleRule.Date, m.Index, m.Length, $"{m.Groups["d"].Value}.{m.Groups["m"].Value}.{m.Groups["y"].Value}");
                }
            }
        }

        private void CheckWords(string text, Action<StyleRule, int, int, string?> add)
        {
            var tokens = Tokenizer.Tokenize(text).ToList();
            for (var i = 0; i < tokens.Count; i++)
            {
                var token = tokens[i];
                if (token.HasDigits)
                {
                    continue;
                }
                if (StandardPostposition.TryGetValue(token.Word, out var standard) && ClosesCircumposition(text, tokens, i, out var berBi))
                {
                    // ber bi … ve takes no de (ber bi Xelîfan de → ve); da after it is left alone, as it is often the verb (baz da).
                    add(StyleRule.Circumposition, token.Start, token.Length, berBi ? "ve" : standard);
                    continue;
                }
                if (IsOpenCircumposition(text, tokens, i))
                {
                    add(StyleRule.CircumpositionOpen, token.Start, tokens[i + 1].End - token.Start, null);
                    continue;
                }
                var copula = CopulaSplit(token);
                if (copula != null)
                {
                    add(StyleRule.Copula, token.Start, token.Length, copula);
                    continue;
                }
                if (IsWronglyCapitalised(tokens, i))
                {
                    add(StyleRule.Lowercase, token.Start, token.Length, WordCase.LowerFirst(token.Word));
                    continue;
                }
                if (NeedsOblique(text, tokens, i))
                {
                    var noun = token.Word;
                    add(StyleRule.Oblique, token.Start, token.Length, noun + (Vowels.IndexOf(noun[noun.Length - 1]) >= 0 ? "yî" : "î"));
                }
            }
        }

        // The guide's standard second parts of circumpositions: da, ra, ve; de, re, va are accepted variants.
        private static readonly Dictionary<string, string> StandardPostposition = new Dictionary<string, string>(StringComparer.Ordinal)
            { ["de"] = "da", ["re"] = "ra", ["va"] = "ve" };

        // First parts of circumpositions (di … da, ji … ra, bi … ve) and their contracted forms (tê da, pê ra, jê ra).
        private static readonly HashSet<string> CircumpositionStarts = new HashSet<string>(StringComparer.Ordinal)
            { "di", "ji", "bi", "tê", "pê", "jê" };

        private static readonly HashSet<string> Postpositions = new HashSet<string>(StringComparer.Ordinal)
            { "da", "de", "ra", "re", "ve", "va" };

        // True if di, ji or bi comes up to six words before, in the same clause, with no other postposition between;
        // berBi says the start was ber bi.
        private static bool ClosesCircumposition(string text, List<Token> tokens, int i, out bool berBi)
        {
            berBi = false;
            for (var k = i - 1; k >= 0 && k >= i - 6; k--)
            {
                var between = text.Substring(tokens[k].End, tokens[k + 1].Start - tokens[k].End);
                if (between.IndexOfAny(ClauseEnd) >= 0)
                {
                    return false;
                }
                var word = tokens[k].Word.ToLowerInvariant();
                if (CircumpositionStarts.Contains(word))
                {
                    berBi = word == "bi" && k > 0 && tokens[k - 1].Word.ToLowerInvariant() == "ber"
                        && OnlySpaces(text, tokens[k - 1].End, tokens[k].Start);
                    return true;
                }
                if (Postpositions.Contains(word))
                {
                    return false;
                }
            }
            return false;
        }

        // Two-word circumpositions whose first part is seldom used alone: ber bi … ve, di nav … da, ji alîyê … ve.
        // One-word starts (di, ji, bi, li) are left out, as they are prepositions on their own too.
        private static readonly HashSet<string> TwoWordStarts = new HashSet<string>(StringComparer.Ordinal)
            { "ber bi", "di nav", "di bin", "di heqê", "di dema", "ji alîyê", "ji aliyê" };

        // Adverbs written as one word that close ber bi: ber bi pêşve.
        private static readonly HashSet<string> ClosingAdverbs = new HashSet<string>(StringComparer.Ordinal)
            { "pêşve", "paşve", "jorve", "jêrve" };

        /// <summary>The second part a two-word circumposition takes: ve after ber bi and ji alîyê, da after the others.</summary>
        public static string CircumpositionEnd(string start)
        {
            var s = start.ToLowerInvariant();
            return s == "ber bi" || s == "ji alîyê" || s == "ji aliyê" ? "ve" : "da";
        }

        private static readonly char[] SentenceEnd = { '.', '!', '?', ';', ':' };

        // True if tokens i and i+1 start a two-word circumposition and no da, ra, ve (or de, re, va) follows in the
        // sentence. A shared second part closes a list: ber bi jor, ber bi asmanî ve.
        private static bool IsOpenCircumposition(string text, List<Token> tokens, int i)
        {
            if (i + 1 >= tokens.Count || !OnlySpaces(text, tokens[i].End, tokens[i + 1].Start)
                || !TwoWordStarts.Contains(tokens[i].Word.ToLowerInvariant() + " " + tokens[i + 1].Word.ToLowerInvariant()))
            {
                return false;
            }
            // A start with no word after it before the sentence ends (di nav.) is no open phrase.
            for (var k = i + 2; k < tokens.Count; k++)
            {
                if (text.Substring(tokens[k - 1].End, tokens[k].Start - tokens[k - 1].End).IndexOfAny(SentenceEnd) >= 0)
                {
                    return k > i + 2;
                }
                var word = tokens[k].Word.ToLowerInvariant();
                if (Postpositions.Contains(word) || ClosingAdverbs.Contains(word))
                {
                    return false;
                }
            }
            return tokens.Count > i + 2;
        }

        private static readonly char[] ClauseEnd = { '.', '!', '?', ';', ':', ',', '(', ')', '"', '“', '”' };

        // "kurdim" -> "kurd im" when the whole word is unknown and the part before the copula is a noun or adjective.
        private string? CopulaSplit(Token token)
        {
            var word = token.Word;
            if (word.IndexOf('\'') >= 0 || _isWord(word, token.IsSentenceStart))
            {
                return null;
            }
            foreach (var (endings, afterVowel) in new[] { (CopulaAfterVowel, true), (CopulaAfterConsonant, false) })
            {
                foreach (var ending in endings)
                {
                    var stem = word.Length - ending.Length >= 2 ? word.Substring(0, word.Length - ending.Length) : null;
                    if (stem == null || !word.EndsWith(ending, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    var last = char.ToLowerInvariant(stem[stem.Length - 1]);
                    if (Vowels.IndexOf(last) >= 0 == afterVowel
                        && (_nominal.Contains(stem) || (token.IsSentenceStart && _nominal.Contains(WordCase.LowerFirst(stem)))))
                    {
                        return stem + " " + ending;
                    }
                }
            }
            return null;
        }

        // A bare masculine noun right after ji/li/di, unless a light verb follows (ji bîr kirin, bi dest xistin).
        private bool NeedsOblique(string text, List<Token> tokens, int i)
        {
            if (i == 0 || !_masculine.Contains(tokens[i].Word))
            {
                return false;
            }
            var previous = tokens[i - 1];
            if (!Prepositions.Contains(previous.Word.ToLowerInvariant()) || !OnlySpaces(text, previous.End, tokens[i].Start))
            {
                return false;
            }
            // A phrase the word list writes apart keeps its noun bare: li gel (with), di nav (among) is no noun in a case.
            if (_phrases.Contains(previous.Word.ToLowerInvariant() + " " + tokens[i].Word))
            {
                return false;
            }
            // A compound verb keeps its noun bare (ji bîr kirin, bi dest xistin), but only after a pair that starts one:
            // ji bajar hatim is not a compound. Without the list of pairs (older data), any light verb ends the rule.
            if (i + 1 < tokens.Count && OnlySpaces(text, tokens[i].End, tokens[i + 1].Start)
                && _lightVerbs.Contains(tokens[i + 1].Word.ToLowerInvariant())
                && (_compoundStarts.Count == 0 || _compoundStarts.Contains(previous.Word.ToLowerInvariant() + " " + tokens[i].Word)))
            {
                return false;
            }
            // Of nouns joined by û only the last takes the case ending (li dest û tiliyên wî; Rêber: bi jest û mîmîkan).
            if (i + 1 < tokens.Count && tokens[i + 1].Word == "û" && OnlySpaces(text, tokens[i].End, tokens[i + 1].Start))
            {
                return false;
            }
            // A noun with the izafe -a/-ya before its modifier (li kewa kêleka rastê, ji axa nûvejiyayî), not a bare noun.
            if (i + 1 < tokens.Count && OnlySpaces(text, tokens[i].End, tokens[i + 1].Start) && IsIzafe(tokens[i].Word)
                && TakesIzafe(tokens[i + 1].Word))
            {
                return false;
            }
            if (i + 1 < tokens.Count && BareNounIdioms.Contains(
                    previous.Word.ToLowerInvariant() + " " + tokens[i].Word + " " + tokens[i + 1].Word.ToLowerInvariant()))
            {
                return false;
            }
            return true;
        }

        // "kewa" = kew + a, "deriya" = derî + ya: the word minus its izafe ending is a word.
        private bool IsIzafe(string word)
        {
            if (word.Length < 3 || !word.EndsWith("a", StringComparison.Ordinal))
            {
                return false;
            }
            var stem = word.Substring(0, word.Length - 1);
            if (stem.EndsWith("y", StringComparison.Ordinal) && stem.Length > 2 && Vowels.IndexOf(stem[stem.Length - 2]) >= 0)
            {
                stem = stem.Substring(0, stem.Length - 1);
            }
            return _nominal.Contains(stem) || _isWord(stem, false);
        }

        private static readonly HashSet<string> IzafePronouns = new HashSet<string>(StringComparer.Ordinal)
            { "min", "te", "wî", "wê", "me", "we", "wan", "xwe", "vî", "vê", "van", "yê", "ya", "yên" };

        // What can follow an izafe: a noun or adjective, another izafe form, a pronoun, or a word the dictionary lacks
        // (li kewa kêleka rastê, ji axa nûvejiyayî), but not a verb (ji axa pirsî is a bare noun).
        private bool TakesIzafe(string next)
        {
            var word = WordCase.LowerFirst(next);
            return IzafePronouns.Contains(word) || _nominal.Contains(word) || IsIzafe(word)
                || WordCase.StartsUpper(next) || !_isWord(next, false);
        }

        private static bool OnlySpaces(string text, int from, int to)
        {
            for (var k = from; k < to; k++)
            {
                if (text[k] != ' ' && text[k] != ' ')
                {
                    return false;
                }
            }
            return to > from;
        }

        // A capitalised people, language, religion, day, month or season name inside a sentence, not part of a longer name.
        private bool IsWronglyCapitalised(List<Token> tokens, int i)
        {
            var token = tokens[i];
            if (token.IsSentenceStart || !WordCase.StartsUpper(token.Word) || WordCase.IsAllCaps(token.Word)
                || !_lowercase.Contains(WordCase.LowerFirst(token.Word)))
            {
                return false;
            }
            var previous = i > 0 ? tokens[i - 1] : null;
            var next = i + 1 < tokens.Count ? tokens[i + 1] : null;
            if (previous != null && !previous.IsSentenceStart && WordCase.StartsUpper(previous.Word))
            {
                return false;
            }
            return next == null || next.IsSentenceStart || !WordCase.StartsUpper(next.Word);
        }
    }
}
