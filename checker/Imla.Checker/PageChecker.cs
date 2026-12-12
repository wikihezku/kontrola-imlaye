using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using KurdiSpell.Core.Checking;
using KurdiSpell.Core.Sources;
using KurdiSpell.Core.Text;

namespace Imla.Checker
{
    /// <summary>How sure the checker is that a finding is a real error with a right first suggestion.</summary>
    public enum Confidence
    {
        Low,
        Medium,
        High,
    }

    /// <summary>A short Wîkîferheng meaning shown under a suggestion.</summary>
    public sealed record Meaning(string Lemma, string Pos, string Text);

    /// <summary>A Weqf entry's Turkish, English and Persian translations shown under a suggestion.</summary>
    public sealed record Rendering(string Turkish, string English, string Persian);

    /// <summary>The Weqf entry that explains a suggestion and up to <see cref="PageChecker.MaxRenderings"/> of its translations.</summary>
    public sealed record Translations(string Entry, IReadOnlyList<Rendering> Items);

    public sealed record Suggestion(string Word, Meaning? Meaning, Translations? Translations = null);

    /// <summary>An unknown word in a page's text; Start and Length index the text as sent.</summary>
    public sealed record Finding(int Start, int Length, string Word, bool SentenceStart,
                                 IReadOnlyList<Suggestion> Suggestions, Confidence Confidence, string Reason);

    /// <summary>Checks masked wikitext with the KurdiSpell engine and grades each unknown word.</summary>
    public sealed class PageChecker
    {
        public const int MaxSuggestions = 5;

        /// <summary>Translations per suggestion; only the words of a finding are ever looked up.</summary>
        public const int MaxRenderings = 3;

        private static readonly Regex Roman = new Regex("^[IVXLCDM]+$", RegexOptions.CultureInvariant);

        // Mark pairs of the MAP table and letters of other alphabets that the REP table also fixes.
        private static readonly Dictionary<char, string> SameLetter = new Dictionary<char, string>
        {
            ['i'] = "îı", ['î'] = "iı", ['u'] = "ûü", ['û'] = "uü", ['e'] = "ê", ['ê'] = "e",
            ['s'] = "ş", ['ş'] = "s", ['c'] = "ç", ['ç'] = "c", ['o'] = "ö", ['g'] = "ğ",
        };

        private readonly SpellingEngine _engine;
        private readonly HunspellSource _source;
        private readonly Definitions _definitions;
        private readonly HashSet<string> _names;

        public PageChecker(HunspellSource source, Definitions definitions, IEnumerable<string> names, SpellSettings? settings = null)
        {
            _source = source;
            _definitions = definitions;
            _names = new HashSet<string>(names, StringComparer.Ordinal);
            _engine = new SpellingEngine(source, settings ?? new SpellSettings());
        }

        /// <summary>The dictionary in use: "wikiferheng" or "mezopotamya".</summary>
        public string SourceId => _source.Id;

        /// <summary>
        /// Loads Wîkîferheng's definitions and Kurdish Wikipedia's title names from a data folder, with Wîkîferheng's
        /// dictionary, or the Weqf's from its own folder when one is given.
        /// </summary>
        /// <param name="weqf">Folder with ku_mezopotamya.aff and .dic (and .trans for translations), kept outside the repository; null for Wîkîferheng.</param>
        /// <param name="rulesOff">Correction rules to turn off, as "Correction.Iy"; they apply to the Weqf dictionary only.</param>
        public static PageChecker FromDataDirectory(string data, string? weqf = null, IEnumerable<string>? rulesOff = null)
        {
            HunspellSource source = weqf == null
                ? WikiferhengSource.FromDirectory(Path.Combine(data, "wikiferheng"))
                : LoadWeqf(weqf);
            var definitions = Definitions.FromFile(Path.Combine(data, "wikiferheng", Definitions.FileName));
            var namesFile = Path.Combine(data, "wikipedia", "ku_wikipedia.names");
            var names = File.Exists(namesFile)
                ? File.ReadLines(namesFile, Encoding.UTF8).Where(l => l.Length > 0 && l[0] != '#')
                : Enumerable.Empty<string>();
            return new PageChecker(source, definitions, names, Settings(rulesOff ?? Enumerable.Empty<string>()));
        }

        /// <summary>The Weqf dictionary; throws if its files are missing.</summary>
        internal static MezopotamyaSource LoadWeqf(string directory)
        {
            if (!MezopotamyaSource.FilesExist(directory))
            {
                throw new ArgumentException($"{MezopotamyaSource.BaseName}.aff and .dic are not in {directory}");
            }
            return MezopotamyaSource.FromDirectory(directory);
        }

        /// <summary>Default settings with the given correction rules off; throws on an unknown rule.</summary>
        internal static SpellSettings Settings(IEnumerable<string> rulesOff)
        {
            var known = Enum.GetValues(typeof(CorrectionRule)).Cast<CorrectionRule>().Select(r => SpellSettings.Key(r)).ToHashSet();
            var settings = new SpellSettings();
            foreach (var rule in rulesOff.Select(r => r.Trim()).Where(r => r.Length > 0))
            {
                if (!known.Contains(rule))
                {
                    throw new ArgumentException($"unknown rule {rule}; known: {string.Join(", ", known.OrderBy(k => k))}");
                }
                settings.SetOn(rule, false);
            }
            return settings;
        }

        /// <summary>Findings in the text, line by line; markup must already be masked (see the Python side).</summary>
        public IEnumerable<Finding> Check(string text)
        {
            var offset = 0;
            foreach (var line in text.Split('\n'))
            {
                var paragraph = ParagraphText.Create(line, offset, line.Length);
                // Only unknown words: writing rules and words with two accepted spellings are left alone.
                foreach (var issue in _engine.Check(paragraph).Where(i => i.Rule == null))
                {
                    var finding = Grade(line, offset, issue);
                    if (finding != null)
                    {
                        yield return finding;
                    }
                }
                offset += line.Length + 1;
            }
        }

        private Finding? Grade(string line, int offset, SpellingIssue issue)
        {
            var token = issue.Token;
            var word = token.Word;
            if (word.Length < 2 || Roman.IsMatch(word) || _names.Contains(word))
            {
                return null;
            }
            var next = SpellingEngine.FollowingWord(line, token);
            var words = _engine.Suggest(word, token.IsSentenceStart, next).Take(MaxSuggestions).ToList();
            var suggestions = words.Select(w => new Suggestion(w, MeaningOf(w, token.IsSentenceStart), TranslationsOf(w))).ToList();
            var (confidence, reason) = Judge(word, token.IsSentenceStart, words);
            return new Finding(offset + token.Start, token.Length, word, token.IsSentenceStart, suggestions, confidence, reason);
        }

        /// <summary>High when a rule of the word list or a mark gives the first suggestion, medium for one other edit.</summary>
        internal (Confidence, string) Judge(string word, bool sentenceStart, IReadOnlyList<string> suggestions)
        {
            if (suggestions.Count == 0)
            {
                return (Confidence.Low, "no-suggestion");
            }
            // A capital in the middle of a sentence is most often a name the dictionary lacks.
            if (!sentenceStart && WordCase.StartsUpper(word))
            {
                return (Confidence.Low, "capital");
            }
            var top = suggestions[0];
            var lower = WordCase.LowerFirst(word);
            if (_source.IsRuleCorrection(word, top) || _source.IsRuleCorrection(lower, WordCase.LowerFirst(top)))
            {
                return (Confidence.High, "rule");
            }
            if (OnlyMarks(lower, WordCase.LowerFirst(top)))
            {
                return (Confidence.High, "marks");
            }
            return Distance(lower, WordCase.LowerFirst(top)) == 1 ? (Confidence.Medium, "one-edit") : (Confidence.Low, "far");
        }

        private Meaning? MeaningOf(string word, bool sentenceStart)
        {
            var lookup = sentenceStart && WordCase.StartsUpper(word) && _source.Check(WordCase.LowerFirst(word))
                ? WordCase.LowerFirst(word) : word;
            var meanings = _definitions.Explain(lookup, _source.RootOf);
            // A Weqf word without a page of its own: its -iy- spelling (partîyê: partiyê), then the spelling it is listed under.
            var iy = lookup.Replace("îy", "iy");
            if (meanings.Count == 0 && iy != lookup)
            {
                meanings = _definitions.Explain(iy, _source.RootOf);
            }
            var alias = meanings.Count == 0 && _source is MezopotamyaSource weqf ? weqf.AliasOf(lookup) : null;
            if (alias != null)
            {
                meanings = _definitions.Explain(alias, _source.RootOf);
            }
            foreach (var meaning in meanings)
            {
                var first = meaning.Definitions.FirstOrDefault();
                if (first != null)
                {
                    return new Meaning(meaning.FormOf ?? lookup, first.Heading, first.Text);
                }
            }
            return null;
        }

        private Translations? TranslationsOf(string word)
        {
            if (!(_source is MezopotamyaSource weqf) || weqf.Translations.Count == 0)
            {
                return null;
            }
            var found = weqf.TranslationsFor(word);
            if (found == null)
            {
                return null;
            }
            var items = found.Value.Value.Take(MaxRenderings).Select(t => new Rendering(t.Turkish, t.English, t.Persian)).ToList();
            return new Translations(found.Value.Key, items);
        }

        /// <summary>True if the words differ only by marks or by letters of other alphabets (zozanen, zozanên).</summary>
        internal static bool OnlyMarks(string word, string candidate)
        {
            if (word.Length != candidate.Length || word == candidate)
            {
                return false;
            }
            for (var i = 0; i < word.Length; i++)
            {
                var a = char.ToLowerInvariant(word[i]);
                var b = char.ToLowerInvariant(candidate[i]);
                if (a != b && !(SameLetter.TryGetValue(b, out var others) && others.IndexOf(a) >= 0))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Damerau-Levenshtein distance with adjacent swaps.</summary>
        internal static int Distance(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (var j = 0; j <= b.Length; j++) d[0, j] = j;
            for (var i = 1; i <= a.Length; i++)
            {
                for (var j = 1; j <= b.Length; j++)
                {
                    var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    {
                        d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
                    }
                }
            }
            return d[a.Length, b.Length];
        }
    }
}
