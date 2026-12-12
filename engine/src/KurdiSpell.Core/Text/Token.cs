namespace KurdiSpell.Core.Text
{
    /// <summary>A word found in a text, with its position in that text.</summary>
    public sealed class Token
    {
        public Token(int start, int length, string word, bool isSentenceStart, bool hasDigits)
        {
            Start = start;
            Length = length;
            Word = word;
            IsSentenceStart = isSentenceStart;
            HasDigits = hasDigits;
        }

        /// <summary>Index of the first character in the source text.</summary>
        public int Start { get; }

        /// <summary>Number of source characters, invisible characters inside the word included.</summary>
        public int Length { get; }

        public int End => Start + Length;

        /// <summary>The word to check: NFC, ASCII apostrophe, invisible characters removed.</summary>
        public string Word { get; }

        /// <summary>True for the first word of a paragraph or after . ! ? …</summary>
        public bool IsSentenceStart { get; }

        /// <summary>True if the word contains digits, as in 2000ê.</summary>
        public bool HasDigits { get; }

        public override string ToString() => $"{Word}@{Start}";
    }
}
