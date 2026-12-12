using System.Linq;
using KurdiSpell.Core.Text;
using Xunit;

namespace KurdiSpell.Core.Tests
{
    public class TokenizerTests
    {
        private static string[] Words(string text) => Tokenizer.Tokenize(text).Select(t => t.Word).ToArray();

        [Fact]
        public void SplitsOnSpacesAndPunctuation()
        {
            Assert.Equal(new[] { "Ez", "diçim", "malê", "tu", "jî", "werî" }, Words("Ez diçim malê, tu jî werî!"));
        }

        [Fact]
        public void KeepsKurmanciLetters()
        {
            Assert.Equal(new[] { "ÇÊÎŞÛ", "çêîşû" }, Words("ÇÊÎŞÛ çêîşû"));
        }

        [Fact]
        public void ComposesDecomposedLetters()
        {
            var token = Tokenizer.Tokenize("şêv").Single();
            Assert.Equal("şêv", token.Word);
            Assert.Equal(5, token.Length);
        }

        [Fact]
        public void KeepsApostrophesInsideWords()
        {
            Assert.Equal(new[] { "sal'a", "Qur'an" }, Words("sal’a Qur'an"));
        }

        [Fact]
        public void DropsApostrophesAtWordEdges()
        {
            var tokens = Tokenizer.Tokenize("'gotin' û").ToArray();
            Assert.Equal(new[] { "gotin", "û" }, tokens.Select(t => t.Word));
            Assert.Equal(1, tokens[0].Start);
            Assert.Equal(5, tokens[0].Length);
        }

        [Fact]
        public void SplitsHyphenatedWords()
        {
            Assert.Equal(new[] { "civakî", "siyasî" }, Words("civakî-siyasî"));
        }

        [Fact]
        public void SkipsUrlsAndEmail()
        {
            Assert.Equal(new[] { "binêre", "an", "binivîse" },
                Words("binêre https://ku.wiktionary.org/wiki/sêv an www.example.com/xwes binivîse navê.min@mînak.org"));
        }

        [Fact]
        public void SkipsNumbersAndMarksWordsWithDigits()
        {
            var tokens = Tokenizer.Tokenize("Di 2024an de 1.500 kes 3").ToArray();
            Assert.Equal(new[] { "Di", "2024an", "de", "kes" }, tokens.Select(t => t.Word));
            Assert.True(tokens[1].HasDigits);
            Assert.False(tokens[0].HasDigits);
        }

        [Fact]
        public void SkipsOtherScripts()
        {
            Assert.Equal(new[] { "û" }, Words("کوردی û Курд"));
        }

        [Fact]
        public void InvisibleCharactersStayInsideTheWord()
        {
            var text = "dibe­jî zi​man";
            var tokens = Tokenizer.Tokenize(text).ToArray();
            Assert.Equal(new[] { "dibejî", "ziman" }, tokens.Select(t => t.Word));
            Assert.Equal(7, tokens[0].Length);
            Assert.Equal(6, tokens[1].Length);
        }

        [Fact]
        public void MarksSentenceStarts()
        {
            var tokens = Tokenizer.Tokenize("Ez hatim. Tu çûyî? Belê… Erê, baş e").ToArray();
            Assert.Equal(new[] { "Ez", "Tu", "Belê", "Erê" }, tokens.Where(t => t.IsSentenceStart).Select(t => t.Word));
        }

        [Fact]
        public void OffsetsPointAtTheSourceText()
        {
            const string text = "  «Sêv», gotin’a  ";
            foreach (var token in Tokenizer.Tokenize(text))
            {
                Assert.Equal(token.Word, text.Substring(token.Start, token.Length).Replace('’', '\''));
            }
        }
    }
}
