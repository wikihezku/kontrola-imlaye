using System;
using System.Collections.Generic;
using KurdiSpell.Core.Text;

namespace KurdiSpell.Core.Checking
{
    /// <summary>State of one run of the check dialog: change-all pairs and the document's ignore list.</summary>
    /// <remarks>
    /// The add-in reads one paragraph at a time, calls <see cref="NextIssue"/>, and after a replacement reads the
    /// paragraph again and continues from <see cref="ContinueAfter"/>. Only the current paragraph is held, so long
    /// documents are checked in small steps.
    /// </remarks>
    public sealed class CheckSession
    {
        private readonly Dictionary<string, string> _changeAll = new Dictionary<string, string>(StringComparer.Ordinal);

        public CheckSession(SpellingEngine engine, IgnoreList ignoreList)
        {
            Engine = engine;
            IgnoreList = ignoreList;
        }

        public SpellingEngine Engine { get; }
        public IgnoreList IgnoreList { get; }

        public IReadOnlyDictionary<string, string> ChangeAll => _changeAll;

        /// <summary>The first unknown word at or after fromIndex, or null when the paragraph is done.</summary>
        public SpellingIssue? NextIssue(ParagraphText paragraph, int fromIndex = 0)
        {
            foreach (var issue in Engine.Check(paragraph, IgnoreList, fromIndex))
            {
                return issue;
            }
            return null;
        }

        /// <summary>The replacement chosen earlier with "Hemûyan biguhêre", if any.</summary>
        public string? AutoReplacement(string word) => _changeAll.TryGetValue(word, out var r) ? r : null;

        /// <summary>Hemûyan biguhêre: replace this word everywhere in this run.</summary>
        public void ChangeAllTo(string word, string replacement) => _changeAll[word] = replacement;

        /// <summary>Hemûyan derbas bike: skip this word in this document.</summary>
        public void IgnoreAll(string word) => IgnoreList.Add(word);

        /// <summary>Li ferhengê zêde bike.</summary>
        public void AddToDictionary(string word) => AddToDictionary(new UserEntry(word));

        /// <summary>Li ferhengê zêde bike, with the word's types so its other forms are accepted too.</summary>
        public void AddToDictionary(UserEntry entry)
        {
            if (Engine.UserDictionary == null)
            {
                throw new InvalidOperationException("No user dictionary.");
            }
            Engine.UserDictionary.Add(entry);
        }

        /// <summary>Text index to continue from after the issue was skipped or replaced.</summary>
        public static int ContinueAfter(SpellingIssue issue, string? replacement = null) =>
            issue.TextStart + (replacement?.Length ?? issue.TextLength);
    }
}
