using System.Collections.Generic;

namespace KurdiSpell.Core.Text
{
    /// <summary>
    /// Text of one Word paragraph (or other range) prepared for checking, with a map from text index to document position.
    /// </summary>
    /// <remarks>
    /// The raw text must be read with field codes and hidden text included, so that it lines up with
    /// document positions. Field codes and hidden text are then masked without shifting any index.
    /// </remarks>
    public sealed class ParagraphText
    {
        public const char FieldBegin = '\u0013';
        public const char FieldSeparator = '\u0014';
        public const char FieldEnd = '\u0015';
        public const char CellMark = '\u0007';

        // Hidden text is removed from words; field codes separate words.
        private const char Removed = '​';
        private const char Separator = ' ';

        private readonly int[] _positions;
        private readonly bool[] _masked;

        private ParagraphText(string text, int[] positions, bool[] masked, int documentStart, bool isReliable)
        {
            Text = text;
            _positions = positions;
            _masked = masked;
            DocumentStart = documentStart;
            IsReliable = isReliable;
        }

        /// <summary>True if the character at the index stands for a field code or hidden text.</summary>
        public bool IsMasked(int index) => index >= 0 && index < _masked.Length && _masked[index];

        /// <summary>Text to tokenize; the same length as the raw text.</summary>
        public string Text { get; }

        /// <summary>Document position of the range start.</summary>
        public int DocumentStart { get; }

        /// <summary>False if the raw text and the document range do not line up; callers should verify each match.</summary>
        public bool IsReliable { get; }

        /// <summary>Builds the checkable text.</summary>
        /// <param name="rawText">Range text read with field codes and hidden text included.</param>
        /// <param name="documentStart">Range.Start.</param>
        /// <param name="documentLength">Range.End - Range.Start.</param>
        /// <param name="hiddenSpans">Hidden text, in document positions.</param>
        public static ParagraphText Create(string rawText, int documentStart, int documentLength,
                                           IEnumerable<TextSpan>? hiddenSpans = null)
        {
            var positions = MapPositions(rawText, documentStart, documentLength, out var reliable);
            var chars = rawText.ToCharArray();
            var masked = new bool[chars.Length];
            MaskFieldCodes(chars, masked);
            if (hiddenSpans != null)
            {
                foreach (var span in hiddenSpans)
                {
                    for (var i = 0; i < chars.Length; i++)
                    {
                        if (span.Contains(positions[i]))
                        {
                            chars[i] = Removed;
                            masked[i] = true;
                        }
                    }
                }
            }
            return new ParagraphText(new string(chars), positions, masked, documentStart, reliable);
        }

        /// <summary>Document range of text[start, start + length).</summary>
        public TextSpan ToDocument(int start, int length)
        {
            if (length <= 0)
            {
                return new TextSpan(_positions.Length > start ? _positions[start] : DocumentStart, 0);
            }
            var first = _positions[start];
            var last = _positions[start + length - 1];
            return new TextSpan(first, last - first + 1);
        }

        // Text index -> document position. The end-of-cell mark is "\r\a" in text but one position in the document.
        private static int[] MapPositions(string raw, int documentStart, int documentLength, out bool reliable)
        {
            var positions = new int[raw.Length];
            var extra = raw.Length - documentLength;
            var cellMarks = 0;
            for (var i = 1; i < raw.Length; i++)
            {
                if (raw[i] == CellMark && raw[i - 1] == '\r')
                {
                    cellMarks++;
                }
            }
            var collapse = extra > 0 && extra == cellMarks;
            reliable = extra == 0 || collapse;

            var pos = documentStart;
            for (var i = 0; i < raw.Length; i++)
            {
                if (collapse && raw[i] == CellMark && i > 0 && raw[i - 1] == '\r')
                {
                    positions[i] = positions[i - 1];
                    continue;
                }
                positions[i] = pos++;
            }
            return positions;
        }

        // Masks { code } of every field, keeps the result; nested fields are handled with a stack.
        private static void MaskFieldCodes(char[] chars, bool[] masked)
        {
            var inCode = new Stack<bool>();
            for (var i = 0; i < chars.Length; i++)
            {
                switch (chars[i])
                {
                    case FieldBegin:
                        inCode.Push(true);
                        chars[i] = Separator;
                        masked[i] = true;
                        break;
                    case FieldSeparator when inCode.Count > 0:
                        inCode.Pop();
                        inCode.Push(false);
                        chars[i] = Separator;
                        masked[i] = true;
                        break;
                    case FieldEnd when inCode.Count > 0:
                        inCode.Pop();
                        chars[i] = Separator;
                        masked[i] = true;
                        break;
                    default:
                        if (IsInCode(inCode))
                        {
                            chars[i] = Separator;
                            masked[i] = true;
                        }
                        break;
                }
            }
        }

        // True if any enclosing field is still in its code part.
        private static bool IsInCode(Stack<bool> stack)
        {
            foreach (var inCode in stack)
            {
                if (inCode)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
