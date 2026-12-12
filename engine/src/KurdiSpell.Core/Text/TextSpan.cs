namespace KurdiSpell.Core.Text
{
    /// <summary>A half-open range [Start, Start + Length).</summary>
    public readonly struct TextSpan
    {
        public TextSpan(int start, int length)
        {
            Start = start;
            Length = length;
        }

        public int Start { get; }
        public int Length { get; }
        public int End => Start + Length;

        public bool Contains(int position) => position >= Start && position < End;

        public override string ToString() => $"[{Start}, {End})";
    }
}
