using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using KurdiSpell.Core.Sources;
using KurdiSpell.Core.Text;

namespace KurdiSpell.Core.Checking
{
    /// <summary>Decides whether words are correct and offers suggestions. Thread-safe for reads.</summary>
    public sealed class SpellingEngine
    {
        public const int MaxSuggestions = 10;

        public SpellingEngine(IDictionarySource source, SpellSettings settings, UserDictionary? userDictionary = null)
        {
            if (!source.IsConfigured)
            {
                throw new ArgumentException(source.NotConfiguredReason, nameof(source));
            }
            Source = source;
            Settings = settings;
            UserDictionary = userDictionary;
            if (source is MezopotamyaSource weqf)
            {
                Style = new StyleChecker((word, start) => IsCorrect(word, start), weqf.LowercaseNames, weqf.Nominal,
                                       weqf.Masculine, weqf.LightVerbs, weqf.CompoundStarts, weqf.SeparatePhrases);
            }
            if (userDictionary != null && source is HunspellSource hunspell)
            {
                foreach (var entry in userDictionary.Entries)
                {
                    hunspell.AddEntry(entry);
                }
                userDictionary.EntryAdded += hunspell.AddEntry;
            }
        }

        /// <summary>Reads the user dictionary file again, e.g. after the user edited it.</summary>
        public void ReloadUserDictionary()
        {
            if (UserDictionary == null)
            {
                return;
            }
            UserDictionary.Reload();
            if (Source is HunspellSource hunspell)
            {
                foreach (var entry in UserDictionary.Entries)
                {
                    hunspell.AddEntry(entry);
                }
            }
        }

        public IDictionarySource Source { get; }
        public SpellSettings Settings { get; }
        public UserDictionary? UserDictionary { get; }

        /// <summary>True if the token needs no correction.</summary>
        public bool IsCorrect(Token token, IgnoreList? ignore = null)
        {
            // Numbers with endings follow the Weqf's rules whatever the digits option says (1990î, 21ê).
            if (token.HasDigits && Settings.IgnoreWordsWithDigits && !IsNumberWithEnding(token.Word))
            {
                return true;
            }
            return IsCorrect(token.Word, token.IsSentenceStart, ignore);
        }

        /// <summary>True if the word needs no correction.</summary>
        /// <param name="sentenceStart">A capital first letter is then also checked in lowercase.</param>
        public bool IsCorrect(string word, bool sentenceStart, IgnoreList? ignore = null)
        {
            if (ignore != null && ignore.Contains(word))
            {
                return true;
            }
            if (UserDictionary != null && UserDictionary.Contains(word))
            {
                return true;
            }
            // A number's ending is a Tercîh rule (NumberEnding), reported by Check, not an unknown word.
            if (IsNumberWithEnding(word))
            {
                return true;
            }
            if (WordCase.IsAllCaps(word))
            {
                return Settings.IgnoreAllCaps
                       || Source.Check(word)
                       || Source.Check(word.ToLowerInvariant())
                       || Source.Check(WordCase.Title(word));
            }
            if (Source.Check(word) || IsAbbreviationWithEnding(word))
            {
                return true;
            }
            if (sentenceStart && WordCase.StartsUpper(word) && Source.Check(WordCase.LowerFirst(word)))
            {
                return true;
            }
            return AllowedByRulesOff(word) || (sentenceStart && WordCase.StartsUpper(word) && AllowedByRulesOff(WordCase.LowerFirst(word)));
        }

        // Letters of other alphabets and the Kurdish letters that replace them.
        private static readonly KeyValuePair<string, string>[] ForeignLetters =
        {
            new KeyValuePair<string, string>("ı", "i"), new KeyValuePair<string, string>("İ", "I"),
            new KeyValuePair<string, string>("ü", "û"), new KeyValuePair<string, string>("Ü", "Û"),
            new KeyValuePair<string, string>("ö", "o"), new KeyValuePair<string, string>("Ö", "O"),
        };

        /// <summary>True if fixing only what the turned-off Weqf rules would fix gives a correct word (kiriye: kirîye).</summary>
        private bool AllowedByRulesOff(string word)
        {
            if (Settings.RulesOff.Count == 0 || !(Source is MezopotamyaSource weqf))
            {
                return false;
            }
            var seen = new HashSet<string>(StringComparer.Ordinal) { word };
            var queue = new Queue<string>();
            queue.Enqueue(word);
            while (queue.Count > 0 && seen.Count < 64)
            {
                foreach (var candidate in RuleFixes(weqf, queue.Dequeue()))
                {
                    if (seen.Add(candidate))
                    {
                        if (Source.Check(candidate))
                        {
                            return true;
                        }
                        queue.Enqueue(candidate);
                    }
                }
            }
            return false;
        }

        // What each turned-off rule would change in the word.
        private IEnumerable<string> RuleFixes(MezopotamyaSource weqf, string word)
        {
            if (!Settings.IsOn(CorrectionRule.Iy) && word.Contains("iy"))
            {
                yield return word.Replace("iy", "îy");
            }
            var lower = word.ToLowerInvariant();
            if (!Settings.IsOn(CorrectionRule.Mu) && lower.StartsWith("mu", StringComparison.Ordinal))
            {
                var fixedWord = lower.StartsWith("mua", StringComparison.Ordinal) ? "mie" + word.Substring(3) : "mi" + word.Substring(2);
                yield return WordCase.StartsUpper(word) ? WordCase.UpperFirst(fixedWord) : fixedWord;
            }
            if (!Settings.IsOn(CorrectionRule.Letter))
            {
                var fixedWord = word;
                foreach (var letter in ForeignLetters)
                {
                    fixedWord = fixedWord.Replace(letter.Key, letter.Value);
                }
                yield return fixedWord;
            }
            // A non-standard start from the word lists, with the rest of the word kept (eşkereyê: aşkerayê).
            for (var length = word.Length; length >= 3; length--)
            {
                foreach (var key in new[] { word.Substring(0, length), lower.Substring(0, length) })
                {
                    if (!weqf.Reasons.TryGetValue(key, out var rights))
                    {
                        continue;
                    }
                    foreach (var right in rights)
                    {
                        var rule = right.Value == "oblique" ? CorrectionRule.Oblique
                            : right.Value == "wiki" ? CorrectionRule.Variant : CorrectionRule.Weqf;
                        if (!Settings.IsOn(rule) && right.Key.IndexOf('_') < 0)
                        {
                            var fixedWord = right.Key + MezopotamyaSource.Glide(key, right.Key, word.Substring(length));
                            yield return key == lower.Substring(0, length) && WordCase.StartsUpper(word) && key != word.Substring(0, length)
                                ? WordCase.UpperFirst(fixedWord) : fixedWord;
                        }
                    }
                }
            }
        }

        // Endings written straight after an abbreviation (DYAyê, NATOyê, PKKê, YNKyê).
        private static readonly Regex AbbreviationEnding = new Regex(
            "^[A-ZÇÊÎÛŞ]{2,6}y?(ê|a|î|e|an|ên|in|ekê|eke|eka|ekî|ek|da|de|ve|ra|re)$", RegexOptions.CultureInvariant);

        /// <summary>True for an abbreviation in capitals followed by a Kurdish ending (DYAyê).</summary>
        public static bool IsAbbreviationWithEnding(string word) => AbbreviationEnding.IsMatch(word);

        // The number rules are the Weqf's, so they apply with its dictionary only.
        private bool IsNumberWithEnding(string word) => Style != null && NumberEndings.IsJudged(word);

        /// <summary>The Weqf's writing rules, checked when its dictionary is the source; otherwise null.</summary>
        public StyleChecker? Style { get; }

        /// <summary>Unknown words and rule breaches in a paragraph, in order, from the given text index on,
        /// without those the ignore list skips (a word everywhere, or one place).</summary>
        public IEnumerable<SpellingIssue> Check(ParagraphText paragraph, IgnoreList? ignore = null, int fromIndex = 0)
        {
            var found = CheckAll(paragraph, ignore, fromIndex);
            return ignore == null || !ignore.HasPlaces ? found
                : found.Where(issue => !ignore.IsSkippedAt(paragraph.Text, issue.TextStart, issue.TextLength));
        }

        private IEnumerable<SpellingIssue> CheckAll(ParagraphText paragraph, IgnoreList? ignore, int fromIndex)
        {
            var text = paragraph.Text;
            var rules = new List<SpellingIssue>();
            // Writings a turned-off rule allows (Ankara'yê, mezine): accepted when their fix is made of right words.
            var allowed = new List<(int Start, int End)>();
            if (Style != null)
            {
                foreach (var f in Style.Check(text, paragraph.IsMasked))
                {
                    if (!Settings.IsOn(f.Rule))
                    {
                        if (AllowedWhenOff.Contains(f.Rule) && f.Fix != null
                            && Tokenizer.Tokenize(f.Fix).All(t => IsCorrect(t.Word, f.Start == 0 || IsSentenceStartAt(text, f.Start))))
                        {
                            allowed.Add((f.Start, f.Start + f.Length));
                        }
                        continue;
                    }
                    var covered = Tokenizer.NormalizeWord(text.Substring(f.Start, f.Length));
                    if (f.Start < fromIndex || (ignore != null && ignore.Contains(covered)))
                    {
                        continue;
                    }
                    var token = new Token(f.Start, f.Length, covered, false, false);
                    var fixes = f.Fix == null ? (IReadOnlyList<string>)Array.Empty<string>() : new[] { f.Fix };
                    rules.Add(new SpellingIssue(token, paragraph.ToDocument(f.Start, f.Length), paragraph.IsReliable, f.Rule, fixes));
                }
            }

            // Numbers with the wrong ending (1990an: 1990î); an apostrophe is the Apostrophe rule's.
            if (Style != null && Settings.IsOn(StyleRule.NumberEnding))
            {
                foreach (var token in Tokenizer.Tokenize(text))
                {
                    if (token.Start < fromIndex || !token.HasDigits || token.Word.IndexOf('\'') >= 0
                        || (ignore != null && ignore.Contains(token.Word))
                        || NumberEndings.Check(token.Word, Settings.FeminineNumbers) != false)
                    {
                        continue;
                    }
                    rules.Add(new SpellingIssue(token, paragraph.ToDocument(token.Start, token.Length), paragraph.IsReliable,
                        StyleRule.NumberEnding, NumberEndings.Suggest(token.Word, Settings.FeminineNumbers)));
                }
            }

            // Words the Weqf lists as variants but Wîkîferheng defines: both spellings are offered.
            var words = Tokenizer.Tokenize(text).ToList();
            for (var w = 0; w < words.Count; w++)
            {
                var token = words[w];
                if (token.Start < fromIndex || token.HasDigits || (ignore != null && ignore.Contains(token.Word))
                    || rules.Any(r => r.TextStart < token.End && token.Start < r.TextStart + r.TextLength))
                {
                    continue;
                }
                var both = Settings.IsOn(StyleRule.Disputed)
                    ? DisputedFixes(token.Word, w > 0 ? words[w - 1].Word : null, w + 1 < words.Count ? words[w + 1].Word : null)
                    : (IReadOnlyList<string>)Array.Empty<string>();
                if (both.Count > 0)
                {
                    rules.Add(new SpellingIssue(token, paragraph.ToDocument(token.Start, token.Length), paragraph.IsReliable,
                        StyleRule.Disputed, both));
                }
            }
            rules.Sort((a, b) => a.TextStart.CompareTo(b.TextStart));

            var next = 0;
            foreach (var token in Tokenizer.Tokenize(text))
            {
                if (token.Start < fromIndex || IsCorrect(token, ignore))
                {
                    continue;
                }
                // A rule issue on the same text replaces the unknown word (Kurdistan’ê, kurdim).
                if (rules.Any(r => r.TextStart < token.End && token.Start < r.TextStart + r.TextLength)
                    || allowed.Any(a => a.Start <= token.Start && token.End <= a.End))
                {
                    continue;
                }
                while (next < rules.Count && rules[next].TextStart < token.Start)
                {
                    yield return rules[next++];
                }
                yield return new SpellingIssue(token, paragraph.ToDocument(token.Start, token.Length), paragraph.IsReliable);
            }
            while (next < rules.Count)
            {
                yield return rules[next++];
            }
        }

        // Rules about how a right word is written (Ankara'yê for Ankarayê, mezine for mezin e): turned off, the writing is accepted.
        private static readonly HashSet<StyleRule> AllowedWhenOff = new HashSet<StyleRule> { StyleRule.Apostrophe, StyleRule.Copula };

        private static bool IsSentenceStartAt(string text, int index)
        {
            var i = index - 1;
            while (i >= 0 && (char.IsWhiteSpace(text[i]) || "«“\"'(".IndexOf(text[i]) >= 0))
            {
                i--;
            }
            return i < 0 || ".!?…".IndexOf(text[i]) >= 0;
        }

        /// <summary>Unknown words in plain text, for tests and simple callers.</summary>
        public IEnumerable<Token> CheckText(string text, IgnoreList? ignore = null) =>
            Tokenizer.Tokenize(text).Where(t => !IsCorrect(t, ignore));

        // Postpositions after which a noun is oblique (di zemînekê de), not ezafe (zemîneka kirêç).
        private static readonly HashSet<string> Postpositions = new HashSet<string>(StringComparer.Ordinal)
            { "de", "da", "re", "ra", "ve", "va" };

        /// <summary>The word right after the token in the same clause, or null at punctuation or the end.</summary>
        public static string? FollowingWord(string text, Token token)
        {
            var next = Tokenizer.Tokenize(text).FirstOrDefault(t => t.Start >= token.End);
            if (next == null)
            {
                return null;
            }
            var between = text.Substring(token.End, next.Start - token.End);
            return between.Any(c => !char.IsWhiteSpace(c)) ? null : next.Word;
        }

        /// <summary>The word with a non-standard start from the word lists replaced, the rest kept (qaraktereke: karaktereke).</summary>
        private IEnumerable<string> ListFixes(string word, bool wholeWord = false)
        {
            if (!(Source is MezopotamyaSource weqf))
            {
                yield break;
            }
            for (var length = wholeWord ? word.Length : word.Length - 1; length >= 4; length--)
            {
                var start = word.Substring(0, length);
                if (weqf.Reasons.TryGetValue(start, out var rights))
                {
                    foreach (var right in rights.Where(r => r.Key.IndexOf('_') < 0))
                    {
                        yield return right.Key + MezopotamyaSource.Glide(start, right.Key, word.Substring(length));
                    }
                }
            }
        }

        /// <summary>List fixes of a word in -e whose e dropped before the ending (bexçê: bexçe → baxçe, baxçeyê).</summary>
        private IEnumerable<string> DroppedEFixes(string word)
        {
            if (!(Source is MezopotamyaSource weqf))
            {
                yield break;
            }
            for (var length = word.Length - 1; length >= Math.Max(1, word.Length - 2); length--)
            {
                var rest = word.Substring(length);
                var dropped = MezopotamyaSource.DroppedE(word.Substring(0, length), rest);
                if (dropped == null || !weqf.Reasons.TryGetValue(dropped, out var rights))
                {
                    continue;
                }
                foreach (var right in rights.Where(r => r.Key.IndexOf('_') < 0))
                {
                    yield return right.Key + MezopotamyaSource.EndingAfter(right.Key, rest);
                }
            }
        }

        /// <summary>Setting that offers the Weqf's -eka before -eke (devereka, devereke); on unless turned off.</summary>
        public const string EkaFirstKey = "Suggest.EkaFirst";

        /// <summary>
        /// A feminine indefinite with its ezafe in both spellings: the Weqf writes -eka, most writers -eke. With the Weqf's
        /// dictionary and the setting on, -eka comes first and -eke after it; otherwise only -eke is offered.
        /// </summary>
        private IEnumerable<string> IndefiniteForms(string word)
        {
            if (word.Length > 4 && (word.EndsWith("eke", StringComparison.Ordinal) || word.EndsWith("eka", StringComparison.Ordinal)))
            {
                var stem = word.Substring(0, word.Length - 1);
                if (Source.Check(stem) && Source.Check(stem + "a") && Source.Check(stem + "e"))
                {
                    if (Source is MezopotamyaSource && Settings.IsOn(EkaFirstKey))
                    {
                        yield return stem + "a";
                    }
                    yield return stem + "e";
                    yield break;
                }
            }
            yield return word;
        }

        /// <summary>The same case with the other gender's ending (zemînekî → zemîneka before a noun, zemînekê before de).</summary>
        private IEnumerable<string> GenderSwaps(string word, string? nextWord)
        {
            if (word.Length < 5)
            {
                yield break;
            }
            var stem = word.Substring(0, word.Length - 3);
            var ending = word.Substring(word.Length - 3);
            var oblique = nextWord != null && Postpositions.Contains(nextWord.ToLowerInvariant());
            var endings = ending == "ekî" ? (oblique ? new[] { "ekê", "eka" } : new[] { "eka", "ekê" })
                : ending == "eke" || ending == "eka" ? new[] { "ekî" }
                : new string[0];
            foreach (var swapped in endings.Select(e => stem + e).Where(Source.Check))
            {
                yield return swapped;
            }
        }

        /// <summary>True for a capitalised suggestion that only names an ordinary word (Zemînekî for zemîn).</summary>
        private bool IsNameOfCommonWord(string candidate)
        {
            if (candidate.Length == 0 || !char.IsUpper(candidate[0]))
            {
                return false;
            }
            var root = (Source as HunspellSource)?.RootOf(candidate);
            return Source.Check(WordCase.LowerFirst(string.IsNullOrEmpty(root) ? candidate : root!));
        }

        private const string Alphabet = "abcçdeêfghiîjklmnopqrsştuûvwxyz";

        // Letters that differ only by a mark, as in the dictionary's MAP table.
        private static readonly Dictionary<char, char> MarkPairs = new Dictionary<char, char>
            { ['i'] = 'î', ['î'] = 'i', ['u'] = 'û', ['û'] = 'u', ['e'] = 'ê', ['ê'] = 'e', ['s'] = 'ş', ['ş'] = 's', ['c'] = 'ç', ['ç'] = 'c' };

        /// <summary>Correct words one or two marks away (germi: germî) or one letter away (bzin: bizin), not names.</summary>
        private IEnumerable<string> NearSpellings(string word)
        {
            var found = new HashSet<string>(StringComparer.Ordinal);
            var marks = Enumerable.Range(0, word.Length).Where(i => MarkPairs.ContainsKey(word[i])).Take(10).ToList();
            for (var a = 0; a < marks.Count; a++)
            {
                var one = Toggle(word, marks[a]);
                Try(one, found);
                for (var b = a + 1; b < marks.Count; b++)
                {
                    Try(Toggle(one, marks[b]), found);
                }
            }
            for (var i = 0; i <= word.Length; i++)
            {
                if (i < word.Length)
                {
                    Try(word.Remove(i, 1), found);
                    if (i + 1 < word.Length && word[i] != word[i + 1])
                    {
                        Try(word.Substring(0, i) + word[i + 1] + word[i] + word.Substring(i + 2), found);
                    }
                }
                foreach (var letter in Alphabet)
                {
                    Try(word.Insert(i, letter.ToString()), found);
                    if (i < word.Length && letter != word[i])
                    {
                        Try(word.Substring(0, i) + letter + word.Substring(i + 1), found);
                    }
                }
            }
            return found;
        }

        // A whole-word list correction (eşkere: aşkera) comes before a mark-only fix (germi: germî), other rules after it.
        private static int ListRank(HunspellSource? hunspell, string word, string lower, string candidate, bool wholeWordOnly)
        {
            var rank = hunspell == null ? int.MaxValue : Math.Min(hunspell.RuleRank(word, candidate), hunspell.RuleRank(lower, candidate));
            return wholeWordOnly && rank >= HunspellSource.StartRuleRank ? int.MaxValue : rank;
        }

        /// <summary>True if the two words differ only by marks (germi, germî), as in the MAP table.</summary>
        private static bool OnlyMarks(string word, string candidate)
        {
            if (word.Length != candidate.Length || word == candidate)
            {
                return false;
            }
            for (var i = 0; i < word.Length; i++)
            {
                if (word[i] != candidate[i] && !(MarkPairs.TryGetValue(word[i], out var other) && other == candidate[i]))
                {
                    return false;
                }
            }
            return true;
        }

        private static string Toggle(string word, int i) => word.Substring(0, i) + MarkPairs[word[i]] + word.Substring(i + 1);

        private void Try(string candidate, HashSet<string> found)
        {
            if (candidate.Length > 1 && !found.Contains(candidate) && Source.Check(candidate) && !IsNoSuggest(candidate))
            {
                found.Add(candidate);
            }
        }

        private bool IsNoSuggest(string candidate)
        {
            if (!(Source is MezopotamyaSource weqf) || weqf.NoSuggest.Count == 0)
            {
                return false;
            }
            var root = weqf.RootOf(candidate);
            return weqf.NoSuggest.Contains(string.IsNullOrEmpty(root) ? candidate : root!);
        }

        // A word list's non-standard start and the standard start it stands for, as the turned-off rules keep them
        // (mu: mi, şikl: şekil, tevkarî: hevkarî). The kept form is offered where the checker accepts it.
        private const string Vowels = "aeêiîouû";

        private List<(string Kept, string Standard)> KeptForms(string word)
        {
            var result = new List<(string, string)>();
            if (Settings.RulesOff.Count == 0 || !(Source is MezopotamyaSource weqf) || word.Length < 3)
            {
                return result;
            }
            var swaps = new List<(string From, string To)>();
            var lower = word.ToLowerInvariant();
            if (!Settings.IsOn(CorrectionRule.Mu) && lower.StartsWith("mu", StringComparison.Ordinal))
            {
                swaps.Add(lower.StartsWith("mua", StringComparison.Ordinal) ? (word.Substring(0, 3), "mie") : (word.Substring(0, 2), "mi"));
            }
            for (var length = word.Length; length >= 3 && swaps.Count < 4; length--)
            {
                var key = lower.Substring(0, length);
                if (!weqf.Reasons.TryGetValue(key, out var rights))
                {
                    continue;
                }
                foreach (var right in rights)
                {
                    var rule = right.Value == "oblique" ? CorrectionRule.Oblique
                        : right.Value == "wiki" ? CorrectionRule.Variant : CorrectionRule.Weqf;
                    // The oblique pair is a whole word (bajêr: bajarî); its start would give forms like bajêrtî.
                    if (!Settings.IsOn(rule) && right.Key.IndexOf('_') < 0 && (rule != CorrectionRule.Oblique || length == word.Length))
                    {
                        swaps.Add((word.Substring(0, length), right.Key));
                    }
                }
            }
            foreach (var (from, to) in swaps)
            {
                var standardWord = to + MezopotamyaSource.Glide(from.ToLowerInvariant(), to, word.Substring(from.Length));
                foreach (var suggestion in Source.Suggest(standardWord))
                {
                    if (!suggestion.StartsWith(to, StringComparison.OrdinalIgnoreCase) || suggestion.IndexOfAny(new[] { '-', ' ' }) >= 0)
                    {
                        continue;
                    }
                    var ending = suggestion.Substring(to.Length);
                    // The -y- the standard start dropped comes back after a vowel (eşkera + ê → eşkereyê).
                    if (ending.Length > 0 && Vowels.IndexOf(ending[0]) >= 0 && Vowels.IndexOf(char.ToLowerInvariant(from[from.Length - 1])) >= 0
                        && Vowels.IndexOf(to[to.Length - 1]) < 0)
                    {
                        ending = "y" + ending;
                    }
                    var keptForm = from + ending;
                    if (keptForm != suggestion && IsCorrect(keptForm, false) && result.All(r => r.Item1 != keptForm))
                    {
                        result.Add((keptForm, suggestion));
                    }
                }
            }
            // The nearest two; the rest of the list keeps Hunspell's own suggestions for the word.
            return result.OrderBy(r => SuggestionRanking.Cost(word, r.Item1)).Take(2).ToList();
        }

        /// <summary>The word with -iy- written -îy-, if that is correct (dawiyê → dawîyê); else empty.</summary>
        private IEnumerable<string> IyFix(string word)
        {
            var fixedWord = word.Replace("iy", "îy").Replace("IY", "ÎY");
            if (fixedWord != word && (Source.Check(fixedWord) || Source.Check(WordCase.LowerFirst(fixedWord))))
            {
                yield return fixedWord;
            }
            // A name written in lowercase: tirkiyeyê → Tirkîyeyê.
            else if (fixedWord != word && char.IsLower(word[0]) && Source.Check(WordCase.UpperFirst(fixedWord))
                && !IsNoSuggest(WordCase.UpperFirst(fixedWord)))
            {
                yield return WordCase.UpperFirst(fixedWord);
            }
        }

        /// <summary>The Weqf form first, then the word itself, for a disputed word (şênîyên: şînahîyên, şênîyên); else empty.</summary>
        /// <param name="previous">The word before, for a standard that is a phrase (ji nişkê ve).</param>
        /// <param name="next">The word after.</param>
        public IReadOnlyList<string> DisputedFixes(string word, string? previous = null, string? next = null)
        {
            var weqf = Source as MezopotamyaSource;
            if (weqf == null || weqf.Disputed.Count == 0 || WordCase.IsAllCaps(word)
                || (UserDictionary != null && UserDictionary.Contains(word)))
            {
                return Array.Empty<string>();
            }
            var capital = WordCase.StartsUpper(word);
            var lower = capital ? WordCase.LowerFirst(word) : word;
            // Only a word that starts with a disputed stem is looked up further.
            var hasStem = false;
            for (var length = Math.Min(lower.Length, 30); length >= 2 && !hasStem; length--)
            {
                hasStem = weqf.Disputed.ContainsKey(lower.Substring(0, length));
            }
            if (!hasStem || !Source.Check(lower) || (capital && Source.Check(word) && !Source.Check(lower)))
            {
                return Array.Empty<string>();
            }
            var root = weqf.RootOf(lower) ?? "";
            if (root.Length == 0)
            {
                root = lower;
            }
            if ( !lower.StartsWith(root, StringComparison.Ordinal) || !weqf.Disputed.TryGetValue(root, out var standards))
            {
                return Array.Empty<string>();
            }
            var ending = lower.Substring(root.Length);
            var fixes = standards.Select(s => PhraseFix(s, ending, previous, next, Source.Check) ?? s + ending)
                .Where(f => f.Length > 0 && f != lower && (Source.Check(f) || f.Contains(" ")))
                .Select(f => capital ? WordCase.UpperFirst(f) : f).Distinct().ToList();
            if (fixes.Count == 0)
            {
                return Array.Empty<string>();
            }
            fixes.Add(word);
            return fixes;
        }

        /// <summary>For a standard that is a phrase (ji nişkê ve): inside the same phrase (ji nişka ve) only its middle
        /// word (nişkê); elsewhere the whole phrase, with the word's ending where its last word takes it; else nothing.
        /// Null for a one-word standard.</summary>
        private static string? PhraseFix(string standard, string ending, string? previous, string? next, Func<string, bool> check)
        {
            var parts = standard.Split(' ');
            if (parts.Length == 1)
            {
                return null;
            }
            if (parts.Length >= 3 && string.Equals(previous, parts[0], StringComparison.OrdinalIgnoreCase)
                && string.Equals(next, parts[parts.Length - 1], StringComparison.OrdinalIgnoreCase))
            {
                return string.Join(" ", parts.Skip(1).Take(parts.Length - 2));
            }
            // The ending goes on the phrase's last word only where that makes a word (rêvin kirina, not ji nişkê veekê).
            return ending.Length == 0 || check(parts[parts.Length - 1] + ending) ? standard + ending : "";
        }

        /// <summary>Replacement candidates in the word's case, best first, without duplicates.</summary>
        /// <param name="nextWord">The following word, to choose the ending of a noun given the wrong gender.</param>
        public IReadOnlyList<string> Suggest(string word, bool sentenceStart = false, string? nextWord = null)
        {
            // Letters of other alphabets (gırîng): the word in Kurdish letters is judged first, so it or the list's
            // correction of it (girîng: giring) comes before the near spellings of the word as typed.
            var kurdish = ForeignLetters.Aggregate(word, (w, letter) => w.Replace(letter.Key, letter.Value));
            if (kurdish != word)
            {
                var first = IsCorrect(kurdish, sentenceStart) ? new[] { kurdish } : Array.Empty<string>();
                return first.Concat(SuggestWord(kurdish, sentenceStart, nextWord)).Concat(SuggestWord(word, sentenceStart, nextWord))
                    .Where(c => c != word).Distinct(StringComparer.Ordinal).Take(MaxSuggestions).ToList();
            }
            return SuggestWord(word, sentenceStart, nextWord);
        }

        private IReadOnlyList<string> SuggestWord(string word, bool sentenceStart, string? nextWord)
        {
            if (IsNumberWithEnding(word))
            {
                return NumberEndings.Suggest(word, Settings.FeminineNumbers);
            }
            var allCaps = WordCase.IsAllCaps(word);
            var capital = WordCase.StartsUpper(word);
            var candidates = new List<string>(Source.Suggest(word));
            var lower = allCaps ? word.ToLowerInvariant() : WordCase.LowerFirst(word);
            if (allCaps || (sentenceStart && capital))
            {
                // Forbidden capitalised forms like "Kurd" get suggestions only from the lowercase word.
                candidates.AddRange(Source.Suggest(lower));
            }
            // Hunspell offers only the list's correction when one fits (cav: cewab), so near spellings are added (çav).
            candidates.AddRange(NearSpellings(allCaps || (sentenceStart && capital) ? lower : word));

            // Hunspell's order is not by likelihood: REP corrections first, in the order of the rules, then by Kurmancî edit cost.
            var hunspell = Source as HunspellSource;
            // A noun with the other gender's ending first, then the lowercase word before a name made from it.
            var swaps = GenderSwaps(lower, nextWord).ToList();
            // A list correction whose ending only fits the other gender (qaraktereke: karakter is nêr → karakterekî).
            swaps.AddRange(ListFixes(lower).Where(f => !Source.Check(f)).SelectMany(f => GenderSwaps(f, nextWord)));
            // Only where the list has no fix for the whole word (penaga → penageh, not penageha).
            if (!ListFixes(lower, wholeWord: true).Any(Source.Check))
            {
                swaps.AddRange(DroppedEFixes(lower).Where(Source.Check));
            }
            // A name written in lowercase (botanê) is offered with its capital, after a gender fix (zemînekê);
            // not a Wikipedia title (Pratik), which is accepted but never suggested. Where a word list corrects
            // the word (edla: edil, botan: buxtan), the list's form stays first and the name comes second.
            string? name = null;
            if (!capital && !allCaps && word.Length > 1 && Source.Check(WordCase.UpperFirst(word))
                && !IsNoSuggest(WordCase.UpperFirst(word)))
            {
                if (ListFixes(lower, wholeWord: true).Any(Source.Check))
                {
                    name = WordCase.UpperFirst(word);
                }
                else
                {
                    swaps.Add(WordCase.UpperFirst(word));
                }
            }
            var lowercaseWord = !capital && !allCaps;
            // The -îy- spelling of the same word comes first (dawiyê → dawîyê).
            var iy = IyFix(word);
            // With a Weqf rule off, the form the user keeps comes first and the standard one it stands for goes
            // (muxaliff → muxalif, not mixalif).
            var kept = KeptForms(allCaps || (sentenceStart && capital) ? lower : word);
            var replaced = new HashSet<string>(kept.Select(k => k.Standard), StringComparer.Ordinal);
            var ordered = candidates
                .OrderBy(c => lowercaseWord && IsNameOfCommonWord(c))
                .ThenBy(c => ListRank(hunspell, word, lower, c, wholeWordOnly: true))
                .ThenBy(c => !OnlyMarks(lower, WordCase.LowerFirst(c)))
                .ThenBy(c => ListRank(hunspell, word, lower, c, wholeWordOnly: false))
                .ThenBy(c => SuggestionRanking.Cost(word, c));
            var ranked = kept.Select(k => k.Kept).Concat(swaps.Concat(iy).Concat(ordered).Where(c => !replaced.Contains(c)));

            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal) { word };
            foreach (var candidate in ranked)
            {
                var cased = allCaps ? candidate.ToUpperInvariant()
                    : capital && sentenceStart ? WordCase.UpperFirst(candidate)
                    : candidate;
                // "kur-di" duplicates "kur di": hyphenated parts are checked as separate words.
                if (cased.IndexOf('-') >= 0 && seen.Contains(cased.Replace('-', ' ')))
                {
                    continue;
                }
                foreach (var form in IndefiniteForms(cased))
                {
                    if (seen.Add(form) && result.Count < MaxSuggestions)
                    {
                        result.Add(form);
                    }
                }
                if (result.Count == MaxSuggestions)
                {
                    break;
                }
            }
            if (name != null && !result.Contains(name))
            {
                result.Insert(Math.Min(1, result.Count), name);
                if (result.Count > MaxSuggestions)
                {
                    result.RemoveAt(result.Count - 1);
                }
            }
            // With the -îy- rule off the user writes -iy-, so the Weqf's forms are offered that way too (pirtûkiyê).
            if (!Settings.IsOn(CorrectionRule.Iy) && Source is MezopotamyaSource)
            {
                return result.Select(s => s.Replace("îy", "iy").Replace("ÎY", "IY")).Distinct(StringComparer.Ordinal).ToList();
            }
            return result;
        }
    }
}
