using System.Text;
using KurdiSpell.Core.Text;

namespace KurdiSpell.Core.Checking
{
    /// <summary>Part of a paragraph shown around an unknown word in the check dialog.</summary>
    public sealed class ContextSnippet
    {
        private ContextSnippet(string text, int wordStart, int wordLength)
        {
            Text = text;
            WordStart = wordStart;
            WordLength = wordLength;
        }

        public string Text { get; }
        public int WordStart { get; }
        public int WordLength { get; }

        /// <summary>Visible text around the issue, at most about maxLength characters, with the word's place in it.</summary>
        public static ContextSnippet Create(ParagraphText paragraph, SpellingIssue issue, int maxLength = 300)
        {
            var source = paragraph.Text;
            var half = maxLength / 2;
            var from = System.Math.Max(0, issue.TextStart - half);
            var to = System.Math.Min(source.Length, issue.TextStart + issue.TextLength + half);
            var sb = new StringBuilder();
            int wordStart = 0, wordLength = 0;
            if (from > 0)
            {
                sb.Append('…');
            }
            for (var i = from; i < to; i++)
            {
                if (i == issue.TextStart)
                {
                    wordStart = sb.Length;
                }
                var c = source[i];
                if (Tokenizer.IsInvisible(c))
                {
                    continue;
                }
                sb.Append(char.IsControl(c) ? ' ' : c);
                if (i < issue.TextStart + issue.TextLength && i >= issue.TextStart)
                {
                    wordLength = sb.Length - wordStart;
                }
            }
            var end = sb.ToString().TrimEnd();
            if (to < source.Length && end.Length > 0)
            {
                end += "…";
            }
            return new ContextSnippet(end, wordStart, wordLength);
        }
    }
}
