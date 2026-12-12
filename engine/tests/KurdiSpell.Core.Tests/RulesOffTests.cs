using System.IO;
using System.Linq;
using KurdiSpell.Core.Checking;
using KurdiSpell.Core.Sources;
using KurdiSpell.Core.Text;
using Xunit;

namespace KurdiSpell.Core.Tests
{
    public class RulesOffTests
    {
        private static SpellingEngine Engine(params string[] off)
        {
            var dir = Path.Combine(Path.GetTempPath(), "kurdispell-rulesoff");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.aff"), "SET UTF-8\n");
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.dic"), "8\nkirîye\nmihîm\nşekil\nşekilê\nbajarî\nhevkarî\ngirîng\nşînahî\n");
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.reasons"),
                "şikl\tşekil\tweqf\nbajêr\tbajarî\toblique\ntevkarî\thevkarî\twiki\n");
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.disputed"), "şênî\tşînahî\n");
            var settings = new SpellSettings();
            foreach (var rule in off)
            {
                settings.RulesOff.Add(rule);
            }
            return new SpellingEngine(MezopotamyaSource.FromDirectory(dir), settings);
        }

        [Theory]
        [InlineData("kiriye", "Correction.Iy")]
        [InlineData("muhîm", "Correction.Mu")]
        [InlineData("gırîng", "Correction.Letter")]
        [InlineData("şikl", "Correction.Weqf")]
        [InlineData("şiklê", "Correction.Weqf")]
        [InlineData("bajêr", "Correction.Oblique")]
        [InlineData("tevkarî", "Correction.Variant")]
        public void AWordIsAcceptedOnlyWhenItsRuleIsOff(string word, string rule)
        {
            Assert.False(Engine().IsCorrect(word, false));
            Assert.True(Engine(rule).IsCorrect(word, false));
            Assert.False(Engine("Correction.Iy" == rule ? "Correction.Mu" : "Correction.Iy").IsCorrect(word, false));
        }

        [Fact]
        public void WithTheIyRuleOffSuggestionsAreWrittenWithIy()
        {
            Assert.Equal("kirîye", Engine().Suggest("kirîyee")[0]);
            Assert.Equal("kiriye", Engine("Correction.Iy").Suggest("kirîyee")[0]);
            Assert.Equal("kiriye", Engine("Correction.Iy").Suggest("kiriyee")[0]);
        }

        [Theory]
        [InlineData("muhîmm", "Correction.Mu", "muhîm", "mihîm")]
        [InlineData("şiklêê", "Correction.Weqf", "şiklê", "şekilê")]
        [InlineData("tevkarîî", "Correction.Variant", "tevkarî", "hevkarî")]
        public void WithARuleOffTheKeptFormIsSuggested(string typo, string rule, string kept, string standard)
        {
            Assert.Equal(standard, Engine().Suggest(typo)[0]);
            var suggestions = Engine(rule).Suggest(typo);
            Assert.Equal(kept, suggestions[0]);
            Assert.DoesNotContain(standard, suggestions);
        }

        [Fact]
        public void AWordInForeignLettersGetsItsKurdishSpellingFirst()
        {
            Assert.Equal("girîng", Engine().Suggest("gırîng")[0]);
            Assert.Equal("girîng", Engine().Suggest("gırînk")[0]);
        }

        [Fact]
        public void ATextRuleTurnedOffIsNotReported()
        {
            var text = "\"girîng\"";
            var para = ParagraphText.Create(text, 0, text.Length);
            Assert.Contains(Engine().Check(para), i => i.Rule == StyleRule.Quotes);
            Assert.DoesNotContain(Engine("Style.Quotes").Check(para), i => i.Rule == StyleRule.Quotes);
        }

        // Rule issues only; the small test dictionary lacks the other words.
        private static System.Collections.Generic.List<SpellingIssue> Issues(SpellingEngine engine, string text) =>
            engine.Check(ParagraphText.Create(text, 0, text.Length)).Where(i => i.Rule != null).ToList();

        [Fact]
        public void ANumberEndingIsARuleThatCanBeTurnedOff()
        {
            var issue = Assert.Single(Issues(Engine(), "sala 1990an"));
            Assert.Equal(StyleRule.NumberEnding, issue.Rule);
            Assert.Equal("1990î", issue.Fixes[0]);
            Assert.Empty(Issues(Engine("Style.NumberEnding"), "sala 1990an"));
            Assert.Empty(Issues(Engine(), "sala 1990î"));
        }

        [Fact]
        public void TheFeminineSystemWantsEOnEveryNumber()
        {
            var engine = Engine();
            engine.Settings.FeminineNumbers = true;
            Assert.Equal("1990ê", Assert.Single(Issues(engine, "sala 1990î")).Fixes[0]);
            Assert.Equal("2yê", Assert.Single(Issues(engine, "ji 2yan")).Fixes[0]);
            Assert.Empty(Issues(engine, "sala 1990ê"));
        }

        [Fact]
        public void TheCircumpositionRuleIsOffUntilTurnedOn()
        {
            var engine = Engine();
            Assert.DoesNotContain(Issues(engine, "di bajarî de"), i => i.Rule == StyleRule.Circumposition);
            Assert.True(engine.Settings.SetOn("Style.Circumposition", true));
            var issue = Assert.Single(Issues(engine, "di bajarî de"), i => i.Rule == StyleRule.Circumposition);
            Assert.Equal("da", issue.Fixes[0]);
        }

        [Fact]
        public void TurnedOnRulesAndTheNumberSystemAreSaved()
        {
            var path = Path.Combine(Path.GetTempPath(), "kurdispell-ruleson.settings");
            var settings = new SpellSettings { FeminineNumbers = true };
            settings.SetOn("Style.Circumposition", true);
            settings.Save(path);
            var loaded = SpellSettings.Load(path);
            Assert.True(loaded.FeminineNumbers);
            Assert.True(loaded.IsOn(StyleRule.Circumposition));
            Assert.False(new SpellSettings().IsOn(StyleRule.Circumposition));
        }

        [Fact]
        public void TurnedOffRulesAreSaved()
        {
            var path = Path.Combine(Path.GetTempPath(), "kurdispell-rulesoff.settings");
            var settings = new SpellSettings();
            settings.RulesOff.Add("Correction.Iy");
            settings.RulesOff.Add("Style.Quotes");
            settings.Save(path);
            Assert.Equal(new[] { "Correction.Iy", "Style.Quotes" }, SpellSettings.Load(path).RulesOff.OrderBy(r => r));
        }

        private static SpellingEngine WritingEngine(params string[] off)
        {
            var dir = Path.Combine(Path.GetTempPath(), "kurdispell-writing-off");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.aff"), "SET UTF-8\n");
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.dic"), "6\nAnkara\nAnkarayê\nmezin\ne\new\nez\n");
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.nominal"), "mezin\n");
            var settings = new SpellSettings();
            foreach (var rule in off)
            {
                settings.RulesOff.Add(rule);
            }
            return new SpellingEngine(MezopotamyaSource.FromDirectory(dir), settings);
        }

        private static string[] Marks(SpellingEngine engine, string text) =>
            engine.Check(ParagraphText.Create(text, 0, text.Length)).Select(i => (i.Rule?.ToString() ?? "spelling") + ":" + i.Word).ToArray();

        [Theory]
        [InlineData("ez Ankara'yê", "Style.Apostrophe", "Apostrophe:Ankara'yê")]
        [InlineData("ew mezine", "Style.Copula", "Copula:mezine")]
        public void AWritingIsAcceptedWhenItsRuleIsOff(string text, string rule, string marked)
        {
            Assert.Equal(new[] { marked }, Marks(WritingEngine(), text));
            Assert.Empty(Marks(WritingEngine(rule), text));
        }

        [Fact]
        public void AMisspellingIsStillMarkedWhenTheRuleIsOff()
        {
            Assert.Equal(new[] { "spelling:Ankra'yê" }, Marks(WritingEngine("Style.Apostrophe"), "ez Ankra'yê"));
        }
    }
}
