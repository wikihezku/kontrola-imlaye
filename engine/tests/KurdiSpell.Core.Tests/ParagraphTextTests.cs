using System.Linq;
using KurdiSpell.Core.Text;
using Xunit;

namespace KurdiSpell.Core.Tests
{
    /// <summary>Simulates Word ranges as strings with a start position.</summary>
    public class ParagraphTextTests
    {
        private const char B = ParagraphText.FieldBegin;
        private const char S = ParagraphText.FieldSeparator;
        private const char E = ParagraphText.FieldEnd;

        private static string[] Words(ParagraphText p) => Tokenizer.Tokenize(p.Text).Select(t => t.Word).ToArray();

        [Fact]
        public void PlainTextMapsOneToOne()
        {
            var p = ParagraphText.Create("Sêv sor e\r", 100, 10);
            Assert.True(p.IsReliable);
            var token = Tokenizer.Tokenize(p.Text).ElementAt(1);
            Assert.Equal(new TextSpan(104, 3), p.ToDocument(token.Start, token.Length));
        }

        [Fact]
        public void MasksFieldCodesAndKeepsResults()
        {
            var raw = $"Binêre {B} PAGEREF _Toc123 \\h {S}rûpel{E} û\r";
            var p = ParagraphText.Create(raw, 0, raw.Length);
            Assert.Equal(new[] { "Binêre", "rûpel", "û" }, Words(p));
            Assert.Equal(raw.Length, p.Text.Length);
        }

        [Fact]
        public void MasksNestedFieldCodes()
        {
            var raw = $"a {B} IF {B} DATE {S}2024{E} = 1 \"erê\" {S}na{E} b";
            var p = ParagraphText.Create(raw, 0, raw.Length);
            Assert.Equal(new[] { "a", "na", "b" }, Words(p));
        }

        [Fact]
        public void FieldWithoutResultIsMasked()
        {
            var raw = $"x {B} XE \"ziman\" {E}y";
            Assert.Equal(new[] { "x", "y" }, Words(ParagraphText.Create(raw, 0, raw.Length)));
        }

        [Fact]
        public void HiddenTextIsRemovedWithoutShiftingOffsets()
        {
            // "ziXXXman" with XXX hidden reads as "ziman".
            var raw = "ez zisirman";
            var p = ParagraphText.Create(raw, 50, raw.Length, new[] { new TextSpan(55, 3) });
            var token = Tokenizer.Tokenize(p.Text).Last();
            Assert.Equal("ziman", token.Word);
            Assert.Equal(new TextSpan(53, 8), p.ToDocument(token.Start, token.Length));
        }

        [Fact]
        public void HiddenWordIsSkipped()
        {
            var raw = "ez veşartî hatim";
            var p = ParagraphText.Create(raw, 0, raw.Length, new[] { new TextSpan(3, 7) });
            Assert.Equal(new[] { "ez", "hatim" }, Words(p));
        }

        [Fact]
        public void CellMarksCollapseToOnePosition()
        {
            // Row of two cells: text has "\r\a" per cell; the document counts one position each.
            var raw = "sêv\r\agul\r\a";
            var p = ParagraphText.Create(raw, 10, raw.Length - 2);
            Assert.True(p.IsReliable);
            var gul = Tokenizer.Tokenize(p.Text).Last();
            Assert.Equal("gul", gul.Word);
            Assert.Equal(new TextSpan(14, 3), p.ToDocument(gul.Start, gul.Length));
        }

        [Fact]
        public void UnexpectedLengthIsUnreliable()
        {
            var p = ParagraphText.Create("sêv sor", 0, 3);
            Assert.False(p.IsReliable);
        }
    }
}
