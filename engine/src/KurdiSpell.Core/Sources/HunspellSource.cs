using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WeCantSpell.Hunspell;

namespace KurdiSpell.Core.Sources
{
    /// <summary>A source backed by one Hunspell .aff/.dic pair.</summary>
    public abstract class HunspellSource : IDictionarySource
    {
        private readonly object _lock = new object();
        private readonly WordList _words;
        private readonly Dictionary<string, List<string>> _wordRules = new Dictionary<string, List<string>>(System.StringComparer.Ordinal);
        private readonly List<KeyValuePair<string, string>> _letterRules = new List<KeyValuePair<string, string>>();
        private readonly Dictionary<string, List<string>> _startRules = new Dictionary<string, List<string>>(System.StringComparer.Ordinal);

        protected HunspellSource(WordList words)
        {
            _words = words;
            foreach (var rule in words.Affix.Replacements)
            {
                // Hunspell writes a space in a REP replacement as "_".
                var output = rule.OutString.Replace('_', ' ');
                if (rule.Type == ReplacementValueType.Isol)
                {
                    if (!_wordRules.TryGetValue(rule.Pattern, out var outputs))
                    {
                        _wordRules[rule.Pattern] = outputs = new List<string>();
                    }
                    outputs.Add(output);
                }
                else if (rule.Type == ReplacementValueType.Med)
                {
                    _letterRules.Add(new KeyValuePair<string, string>(rule.Pattern, output));
                }
                else if (rule.Type == ReplacementValueType.Ini)
                {
                    if (!_startRules.TryGetValue(rule.Pattern, out var outputs))
                    {
                        _startRules[rule.Pattern] = outputs = new List<string>();
                    }
                    outputs.Add(output);
                }
            }
        }

        /// <summary>
        /// True if a REP rule turns the word into the candidate: a whole-word rule (a known non-standard form),
        /// or the letter rules (Turkish letters) applied everywhere.
        /// </summary>
        public bool IsRuleCorrection(string word, string candidate) => RuleRank(word, candidate) < int.MaxValue;

        /// <summary>
        /// Place of the candidate among the REP corrections of the word: whole-word rules in file order
        /// (bajêr: bajarî, then bajar), then start-of-word rules (şiklekî: şekilekî), then the letter rules;
        /// int.MaxValue if no rule gives it.
        /// </summary>
        /// <summary>RuleRank of a start-of-word rule; whole-word rules rank below it.</summary>
        public const int StartRuleRank = 500;

        public int RuleRank(string word, string candidate)
        {
            if (_wordRules.TryGetValue(word, out var list))
            {
                var index = list.IndexOf(candidate);
                if (index >= 0)
                {
                    return index;
                }
            }
            if (IsStartCorrection(word, candidate))
            {
                return StartRuleRank;
            }
            return IsLetterCorrection(word, candidate) ? 1000 : int.MaxValue;
        }

        // A start-of-word rule with the rest of the word kept, also with -iy- written -îy- (tevkariyê: hevkarîyê).
        private bool IsStartCorrection(string word, string candidate)
        {
            for (var length = word.Length; length >= 1; length--)
            {
                if (!_startRules.TryGetValue(word.Substring(0, length), out var outputs))
                {
                    continue;
                }
                var rest = word.Substring(length);
                foreach (var output in outputs)
                {
                    if (candidate == output + rest || candidate == output + rest.Replace("iy", "îy"))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private bool IsLetterCorrection(string word, string candidate)
        {
            var replaced = word;
            foreach (var rule in _letterRules)
            {
                replaced = replaced.Replace(rule.Key, rule.Value);
            }
            return replaced != word && replaced == candidate;
        }

        public abstract string Id { get; }
        public abstract string DisplayName { get; }
        public bool IsConfigured => true;
        public string? NotConfiguredReason => null;

        /// <summary>Licence and attribution text for the About box.</summary>
        public abstract string Attribution { get; }

        protected static WordList Load(string directory, string baseName)
        {
            return WordList.CreateFromFiles(
                Path.Combine(directory, baseName + ".dic"),
                Path.Combine(directory, baseName + ".aff"));
        }

        protected static WordList Load(Stream dic, Stream aff) => WordList.CreateFromStreams(dic, aff);

        public bool Check(string word)
        {
            lock (_lock)
            {
                return _words.Check(word);
            }
        }

        /// <summary>Dictionary root of an accepted word (bajarî: bajar), or null.</summary>
        public string? RootOf(string word)
        {
            lock (_lock)
            {
                var result = _words.CheckDetails(word);
                return result.Correct ? result.Root : null;
            }
        }

        // Hunspell's default limits (0.25 s in all) stop a first, cold search before it finds anything, so the
        // same word got suggestions one time and none the next (Biyadirê: Biryardarê).
        private static readonly QueryOptions SuggestOptions = new QueryOptions
        {
            TimeLimitSuggestGlobal = TimeSpan.FromSeconds(3),
            TimeLimitSuggestStep = TimeSpan.FromSeconds(1),
            TimeLimitCompoundSuggest = TimeSpan.FromSeconds(1),
            TimeLimitCompoundCheck = TimeSpan.FromSeconds(0.5),
        };

        public IReadOnlyList<string> Suggest(string word)
        {
            lock (_lock)
            {
                return _words.Suggest(word, SuggestOptions).ToList();
            }
        }

        /// <summary>Adds a word at run time, so that suggestions can offer it.</summary>
        public void AddWord(string word)
        {
            lock (_lock)
            {
                _words.Add(word);
            }
        }

        /// <summary>Adds a user's word with the endings of its types: each part takes the affixes of a word of the
        /// same kind in this dictionary (pîqîn as a feminine noun takes those of pirtûk).</summary>
        /// <remarks>Only dictionaries that have the model words gain forms; in others the word is added as written.</remarks>
        public void AddEntry(Checking.UserEntry entry)
        {
            AddWord(entry.Word);
            // The forms Wîkîferheng's tables give (pîqîna, pîqîneke; rapêçandibû, radipêçîne), in this dictionary's
            // spelling; the model words below add the rest (clitics, rarer endings).
            var lower = entry.Word.ToLowerInvariant();
            if (entry.NounGender != null)
            {
                AddWords(Checking.Inflection.NounForms(lower, entry.NounGender, WritesIyWithCircumflex));
            }
            if (entry.IsAdjective)
            {
                // Comparative and superlative (xweştir, xweştirîn), whatever the model word's affixes give.
                AddWords(new[] { lower + "tir", lower + "tirîn" });
            }
            if (entry.IsVerb)
            {
                AddWords(Checking.Inflection.VerbForms(entry.Preverb, entry.PresentStem ?? "", entry.PastStem ?? "", WritesIyWithCircumflex,
                    entry.Transitive));
            }
            if (entry.NounGender != null)
            {
                if (entry.NounGender.Contains("f"))
                {
                    AddLike(entry.Word, FeminineModel);
                }
                if (entry.NounGender.Contains("m"))
                {
                    AddLike(entry.Word, MasculineModel);
                }
            }
            if (entry.IsAdjective)
            {
                AddLike(entry.Word, AdjectiveModel);
            }
            if (entry.IsName)
            {
                // A name with its gender takes that gender's endings only (Amedê, not Amedî); without one, a name's.
                if (entry.NameGender != null)
                {
                    AddWords(Checking.Inflection.NounForms(entry.Word, entry.NameGender, WritesIyWithCircumflex));
                }
                else
                {
                    AddLike(entry.Word, NameModel);
                }
            }
            if (entry.IsVerb)
            {
                // The infinitive is also a feminine verbal noun (pîqîna wî).
                AddLike(entry.Word, InfinitiveModel);
                // A model's affixes put di- and bi- before the whole stem (dirapêçîne): a verb with a preverb
                // takes only the forms above.
                if (entry.Preverb.Length > 0)
                {
                    return;
                }
                if (!string.IsNullOrEmpty(entry.PresentStem))
                {
                    AddLike(entry.PresentStem!, PresentModel);
                }
                if (!string.IsNullOrEmpty(entry.PastStem))
                {
                    AddLike(entry.PastStem!, PastModel);
                }
            }
        }

        /// <summary>True for a dictionary that writes -îy- (the Weqf: kirîye), false for one that writes -iy-.</summary>
        protected virtual bool WritesIyWithCircumflex => false;

        private void AddWords(IEnumerable<string> words)
        {
            lock (_lock)
            {
                foreach (var word in words)
                {
                    _words.Add(word);
                }
            }
        }

        // Words with one dictionary entry each, whose affixes a user's word of that kind takes.
        public const string FeminineModel = "pirtûk";
        public const string MasculineModel = "bajar";
        public const string AdjectiveModel = "xweş";
        public const string NameModel = "Einstein";
        public const string InfinitiveModel = "gotin";
        public const string PresentModel = "bêj";
        public const string PastModel = "got";

        private void AddLike(string word, string model)
        {
            lock (_lock)
            {
                if (!_words.ContainsEntriesForRootWord(model))
                {
                    _words.Add(word);
                    return;
                }
                foreach (var detail in _words[model])
                {
                    _words.Add(word, detail);
                }
            }
        }
    }
}
