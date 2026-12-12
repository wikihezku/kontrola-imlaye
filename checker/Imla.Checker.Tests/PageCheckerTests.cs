using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Imla.Checker.Tests
{
    public class PageCheckerTests
    {
        private static readonly Lazy<PageChecker> Lazy = new Lazy<PageChecker>(() => PageChecker.FromDataDirectory(DataDirectory));

        private static string DataDirectory =>
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../engine/data"));

        private static PageChecker Checker => Lazy.Value;

        [Fact]
        public void FindsMisspelledWordWithOffsetsAndSuggestions()
        {
            var text = "Çem ber bi başur ve diherike.";
            var finding = Assert.Single(Checker.Check(text));
            Assert.Equal("başur", finding.Word);
            Assert.Equal("başur", text.Substring(finding.Start, finding.Length));
            Assert.Equal("başûr", finding.Suggestions[0].Word);
            Assert.Equal(Confidence.High, finding.Confidence);
        }

        [Fact]
        public void OffsetsCountEarlierLines()
        {
            var text = "Ev rast e.\nXanî bi kewirên zer hatine çêkirin.";
            var finding = Assert.Single(Checker.Check(text));
            Assert.Equal("kewirên", text.Substring(finding.Start, finding.Length));
        }

        [Fact]
        public void MaskedMarkupJoinsAWord()
        {
            // '''zozan'''en with the bold marks masked as zero-width spaces.
            var text = "Li ​​​zozan​​​en bilind.";
            var finding = Assert.Single(Checker.Check(text));
            Assert.Equal("zozanen", finding.Word);
        }

        [Fact]
        public void SkipsRomanNumeralsAndSingleLetters()
        {
            Assert.Empty(Checker.Check("Di sedsala XIV de q hat."));
        }

        [Fact]
        public void CapitalInMidSentenceIsLowConfidence()
        {
            var finding = Checker.Check("Ez diçim Zxqwerty.").Single();
            Assert.Equal(Confidence.Low, finding.Confidence);
        }

        [Theory]
        [InlineData("zozanen", "zozanên", true)]
        [InlineData("zemenê", "zemanê", false)]
        [InlineData("gırîng", "girîng", true)]
        [InlineData("dur", "dor", false)]
        public void OnlyMarks(string word, string candidate, bool expected)
        {
            Assert.Equal(expected, PageChecker.OnlyMarks(word, candidate));
        }

        [Fact]
        public void ProtocolAnswersPingAndText()
        {
            Assert.Contains("\"ready\":true", Program.Handle(Checker, "{\"ping\":true}"));
            var answer = Program.Handle(Checker, "{\"id\":\"7\",\"text\":\"ber bi başur ve\"}");
            Assert.Contains("\"id\":\"7\"", answer);
            Assert.Contains("\"word\":\"başur\"", answer);
            Assert.Contains("\"confidence\":\"high\"", answer);
            Assert.Contains("error", Program.Handle(Checker, "{oops"));
        }
    }
}
