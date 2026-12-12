using System;
using System.Collections.Generic;
using System.Linq;
using KurdiSpell.Core.Text;

namespace KurdiSpell.Core.Checking
{
    public enum FindResult
    {
        /// <summary>An unknown word waits for the user in <see cref="DocumentChecker.Current"/>.</summary>
        Found,

        /// <summary>The step budget ran out; call again after letting the UI run.</summary>
        Pending,

        /// <summary>All paragraphs are checked.</summary>
        Done,
    }

    /// <summary>Walks paragraphs for the check dialog, a few at a time, and applies the user's choices.</summary>
    public sealed class DocumentChecker
    {
        private readonly IEnumerator<ICheckedParagraph> _paragraphs;
        private ICheckedParagraph? _paragraph;
        private ParagraphText? _text;
        private int _cursor;

        public DocumentChecker(CheckSession session, IEnumerable<ICheckedParagraph> paragraphs)
        {
            Session = session;
            _paragraphs = paragraphs.GetEnumerator();
        }

        public CheckSession Session { get; }

        /// <summary>The word shown to the user, or null.</summary>
        public SpellingIssue? Current { get; private set; }

        /// <summary>Paragraph that holds <see cref="Current"/>.</summary>
        public ICheckedParagraph? CurrentParagraph => Current == null ? null : _paragraph;

        /// <summary>Paragraph text that holds <see cref="Current"/>, for showing context.</summary>
        public ParagraphText? CurrentText => Current == null ? null : _text;

        /// <summary>Number of words replaced, including automatic "change all" replacements.</summary>
        public int Replacements { get; private set; }

        /// <summary>Number of unknown words shown to the user.</summary>
        public int IssuesShown { get; private set; }

        /// <summary>Looks for the next unknown word in at most maxParagraphs paragraphs.</summary>
        public FindResult FindNext(int maxParagraphs = 20)
        {
            Current = null;
            for (var step = 0; step < maxParagraphs; step++)
            {
                if (_paragraph == null)
                {
                    if (!_paragraphs.MoveNext())
                    {
                        return FindResult.Done;
                    }
                    _paragraph = _paragraphs.Current;
                    _text = null;
                    _cursor = 0;
                }
                _text ??= _paragraph.Read();
                if (FindInParagraph())
                {
                    IssuesShown++;
                    return FindResult.Found;
                }
                _paragraph = null;
            }
            return FindResult.Pending;
        }

        private bool FindInParagraph()
        {
            while (true)
            {
                var issue = Session.NextIssue(_text!, _cursor);
                if (issue == null)
                {
                    return false;
                }
                _cursor = CheckSession.ContinueAfter(issue);
                if (!_paragraph!.InScope(issue.Document))
                {
                    continue;
                }
                if (!issue.IsReliable && Tokenizer.NormalizeWord(_paragraph.ReadRange(issue.Document)) != issue.Word)
                {
                    continue;
                }
                var auto = Session.AutoReplacement(issue.Word);
                if (auto != null)
                {
                    Apply(issue, auto);
                    continue;
                }
                Current = issue;
                return true;
            }
        }

        // The cursor moves past the word first, so a failed replacement does not stop the walk.
        private void Apply(SpellingIssue issue, string replacement)
        {
            _cursor = CheckSession.ContinueAfter(issue);
            _paragraph!.Replace(issue.Document, replacement);
            _text = _paragraph.Read();
            _cursor = CheckSession.ContinueAfter(issue, replacement);
            Replacements++;
        }

        /// <summary>Biguhêre.</summary>
        public void Change(string replacement)
        {
            Apply(Take(), replacement);
        }

        /// <summary>Hemûyan biguhêre. <paramref name="everywhere"/>, if given, replaces the word (as typed, whole
        /// word) in the whole document at once, also before this place; uses the walk has not reached are still
        /// replaced as they come, in case it missed one.</summary>
        public void ChangeAll(string replacement, Action<string, string>? everywhere = null)
        {
            var issue = Take();
            Session.ChangeAllTo(issue.Word, replacement);
            Apply(issue, replacement);
            if (everywhere == null || _paragraph == null || _text == null)
            {
                return;
            }
            // Uses earlier in this paragraph move the place the walk goes on from.
            var before = Tokenizer.Tokenize(_text.Text).Count(t => t.Start + t.Length <= _cursor && t.Word == issue.Word);
            everywhere(issue.Word, replacement);
            _text = _paragraph.Read();
            _cursor = Math.Max(0, Math.Min(_text.Text.Length, _cursor + before * (replacement.Length - issue.Word.Length)));
        }

        /// <summary>Derbas bike: this place is skipped from now on, also when the document is opened again.
        /// Returns the place, for the underlines.</summary>
        public string Ignore()
        {
            var text = _text?.Text ?? string.Empty;
            var issue = Take();
            var place = IgnoreList.PlaceOf(text, issue.TextStart, issue.TextLength);
            Session.IgnoreList.AddPlace(place);
            return place;
        }

        /// <summary>Hemûyan derbas bike.</summary>
        public void IgnoreAll() => Session.IgnoreAll(Take().Word);

        /// <summary>Li ferhengê zêde bike; the entry, if given, says the word's types (and may name its base form).</summary>
        public void AddToDictionary(UserEntry? entry = null)
        {
            var issue = Take();
            // A rule breach is not a word to add; it is skipped instead.
            if (issue.Rule == null)
            {
                Session.AddToDictionary(entry ?? new UserEntry(issue.Word));
            }
        }

        private SpellingIssue Take()
        {
            var issue = Current ?? throw new System.InvalidOperationException("No current word.");
            Current = null;
            return issue;
        }
    }
}
