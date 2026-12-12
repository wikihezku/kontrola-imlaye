using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Imla.Checker.Tests
{
    /// <summary>The Weqf dictionary, loaded from a made-up sample in its files' format (tests/fixtures/weqf-sample).</summary>
    public class WeqfTests
    {
        private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));

        private static string DataDirectory => Path.Combine(Root, "engine", "data");

        private static string Sample => Path.Combine(Root, "tests", "fixtures", "weqf-sample");

        private static readonly Lazy<PageChecker> Lazy = new Lazy<PageChecker>(() => PageChecker.FromDataDirectory(DataDirectory, Sample));

        [Fact]
        public void UsesWeqfDictionary()
        {
            Assert.Equal("mezopotamya", Lazy.Value.SourceId);
            Assert.Contains("\"source\":\"mezopotamya\"", Program.Handle(Lazy.Value, "{\"ping\":true}"));
        }

        [Fact]
        public void ListedCorrectionIsHighConfidence()
        {
            var finding = Lazy.Value.Check("Min kitab dît.").Single();
            Assert.Equal("kitab", finding.Word);
            Assert.Equal("kitêb", finding.Suggestions[0].Word);
            Assert.Equal(Confidence.High, finding.Confidence);
            Assert.Equal("rule", finding.Reason);
        }

        [Fact]
        public void WritingRulesAreNotReported()
        {
            // The double space breaks a Weqf writing rule; only unknown words are reported.
            Assert.Empty(Lazy.Value.Check("Ev  xanî mezin."));
        }

        [Fact]
        public void MeaningComesFromIySpelling()
        {
            var finding = Lazy.Value.Check("Min partiyê dît.").Single();
            Assert.Equal("partîyê", finding.Suggestions[0].Word);
            Assert.NotNull(finding.Suggestions[0].Meaning);
        }

        [Fact]
        public void IyRuleCanBeTurnedOff()
        {
            var checker = PageChecker.FromDataDirectory(DataDirectory, Sample, new[] { "Correction.Iy" });
            Assert.DoesNotContain(checker.Check("Min partiyê dît."), f => f.Word == "partiyê");
        }

        [Fact]
        public void IyRuleIsOffByDefault()
        {
            Assert.Equal(new[] { "Correction.Iy" }, Program.RulesOff(null));
            Assert.Empty(Program.RulesOff("none"));
            Assert.Equal(new[] { "Correction.Mu", "Correction.Iy" }, Program.RulesOff("Correction.Mu,Correction.Iy"));
        }

        [Fact]
        public void UnknownRuleIsRefused()
        {
            var e = Assert.Throws<ArgumentException>(() => PageChecker.Settings(new[] { "Correction.Nope" }));
            Assert.Contains("Correction.Iy", e.Message);
        }

        [Fact]
        public void MissingFilesAreRefused()
        {
            var empty = Directory.CreateTempSubdirectory().FullName;
            var e = Assert.Throws<ArgumentException>(() => PageChecker.LoadWeqf(empty));
            Assert.Contains("ku_mezopotamya.aff", e.Message);
        }

        [Fact]
        public void SuggestionCarriesItsTranslations()
        {
            var translations = Lazy.Value.Check("Min kitab dît.").Single().Suggestions[0].Translations;
            Assert.NotNull(translations);
            Assert.Equal("kitêb", translations!.Entry);
            Assert.Equal(PageChecker.MaxRenderings, translations.Items.Count);
            Assert.Equal(new Rendering("kitap", "book", "کتاب"), translations.Items[0]);
        }

        [Fact]
        public void TranslationsAreLeftOutWithoutTheirFile()
        {
            var folder = Directory.CreateTempSubdirectory().FullName;
            foreach (var file in Directory.GetFiles(Sample, "ku_mezopotamya.*").Where(f => !f.EndsWith(".trans")))
            {
                File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
            }
            var checker = PageChecker.FromDataDirectory(DataDirectory, folder);
            Assert.Null(checker.Check("Min kitab dît.").Single().Suggestions[0].Translations);
            Assert.DoesNotContain("translations", Program.Handle(checker, "{\"id\":\"1\",\"text\":\"Min kitab dît.\"}"));
        }
    }
}
