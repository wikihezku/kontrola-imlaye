using System.IO;
using System.Linq;
using KurdiSpell.Core.Checking;
using KurdiSpell.Core.Sources;
using Xunit;

namespace KurdiSpell.Core.Tests
{
    public class ReasonTests
    {
        private static MezopotamyaSource Source()
        {
            var dir = Path.Combine(Path.GetTempPath(), "kurdispell-reasons");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.aff"), "SET UTF-8\nSFX A Y 2\nSFX A 0 a .\nSFX A 0 ekê .\n");
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.dic"), "11\nxeter/Nf\nhevkarî/Nf\nşekil\nbajar/NmAt\nbajarî\nşênî\nşînahî\nnişk/A\nnişkê\nji\nve\n");
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.reasons"),
                "Abdulla\tEvdila\twiki\npart\tpartî\twiki\nşikl\tşekil\tweqf\nbajêr\tbajarî\toblique\nbajêr\tbajar\tweqf\ntevkarî\thevkarî\twiki\nxani\txanî\twiki\ngirîng\tgiring\tweqf\nfêm\tfam\tweqf\nxetere\txeter\twiki\n");
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.disputed"), "şênî\tşînahî\nnişk\tji_nişkê_ve\n");
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.trans"), "bajar\tşehir\tcity\tشهر\tnoun:m\nşekil\tşekil\tshape\nşînahî\tmavilik\tblueness\n");
            return MezopotamyaSource.FromDirectory(dir);
        }

        [Theory]
        [InlineData("xeterekî", "xetereka", "xeter", "ekî")]
        [InlineData("xeterî", "xeterê", "xeter", "î")]
        [InlineData("bajareke", "bajarekî", "bajar", "eke")]
        [InlineData("hevkariyekî", "hevkarîyeka", "hevkarî", "ekî")]
        public void AnEndingOfTheOtherGenderNamesTheNounsGender(string word, string suggestion, string noun, string ending)
        {
            var reason = Source().ReasonsFor(word, suggestion).Single(r => r.Rule == CorrectionRule.Gender);
            Assert.Equal((noun, ending), (reason.Text, reason.Wrong));
        }

        [Theory]
        [InlineData("bajarekî", "bajarekê")]
        [InlineData("xeterekê", "xeterekî")]
        [InlineData("şeklekî", "şekleka")]
        public void AnEndingOfTheNounsOwnGenderIsNoGenderReason(string word, string suggestion)
        {
            Assert.DoesNotContain(Source().ReasonsFor(word, suggestion), r => r.Rule == CorrectionRule.Gender);
        }

        [Theory]
        [InlineData("bajar", "bajar", "city")]
        [InlineData("Bajar", "bajar", "city")]
        [InlineData("şikl", "şekil", "shape")]
        [InlineData("şênî", "şînahî", "blueness")]
        public void TheWeqfEntryOfAWordGivesItsTranslations(string word, string entry, string english)
        {
            var found = Source().TranslationsFor(word);
            Assert.Equal((entry, english), (found!.Value.Key, found.Value.Value.Single().English));
        }

        [Fact]
        public void PersianIsReadWhenTheDataHasIt()
        {
            Assert.Equal(("شهر", ""), (Source().TranslationsFor("bajar")!.Value.Value.Single().Persian,
                                       Source().TranslationsFor("şekil")!.Value.Value.Single().Persian));
        }

        [Fact]
        public void TheWeqfWordTypeAndGenderComeWithTheTranslations()
        {
            var bajar = Source().TranslationsFor("bajar")!.Value.Value.Single();
            var şekil = Source().TranslationsFor("şekil")!.Value.Value.Single();
            Assert.Equal(("noun", "m", "", ""), (bajar.PartOfSpeech, bajar.Gender, şekil.PartOfSpeech, şekil.Gender));
        }

        [Fact]
        public void AWordOutsideTheWeqfHasNoTranslations()
        {
            Assert.Null(Source().TranslationsFor("xeter"));
        }

        [Fact]
        public void AWordListPairMustCoverTheWholeStart()
        {
            Assert.Equal(new[] { CorrectionRule.Iy }, Source().ReasonsFor("partiyeke", "partîyeka").Select(r => r.Rule));
        }

        [Theory]
        [InlineData("şikl", "şekil", CorrectionRule.Weqf, "şekil")]
        [InlineData("şiklekî", "şekilekî", CorrectionRule.Weqf, "şekil")]
        [InlineData("bajêr", "bajarî", CorrectionRule.Oblique, "bajarî")]
        [InlineData("bajêr", "bajar", CorrectionRule.Weqf, "bajar")]
        [InlineData("tevkariyê", "hevkarîyê", CorrectionRule.Variant, "hevkarî")]
        [InlineData("aboriyê", "aborîyê", CorrectionRule.Iy, "")]
        [InlineData("xaniyên", "xanîyên", CorrectionRule.Iy, "")]
        [InlineData("girîng", "giring", CorrectionRule.Weqf, "giring")]
        [InlineData("girîngtir", "giringtir", CorrectionRule.Weqf, "giring")]
        [InlineData("xetereyan", "xeteran", CorrectionRule.Variant, "xeter")]
        [InlineData("fêm", "fam", CorrectionRule.Weqf, "fam")]
        [InlineData("muhim", "mihim", CorrectionRule.Mu, "")]
        [InlineData("dikım", "dikim", CorrectionRule.Letter, "ı")]
        [InlineData("Abdullayê", "Evdilayê", CorrectionRule.Variant, "Evdila")]
        public void NamesTheRuleFirst(string word, string suggestion, CorrectionRule rule, string text)
        {
            var reason = Source().ReasonsFor(word, suggestion).First();
            Assert.Equal(rule, reason.Rule);
            Assert.Equal(text, reason.Text);
        }

        [Fact]
        public void AVariantWithIyGivesBothRules()
        {
            Assert.Equal(new[] { CorrectionRule.Variant, CorrectionRule.Iy },
                Source().ReasonsFor("tevkariyê", "hevkarîyê").Select(r => r.Rule));
        }

        [Theory]
        [InlineData("şênî", "şînahî|şênî")]
        [InlineData("Şênî", "Şînahî|Şênî")]
        [InlineData("hevkarî", "")]
        public void ADisputedWordOffersTheWeqfFormAndItself(string word, string expected)
        {
            var engine = new SpellingEngine(Source(), new SpellSettings());
            Assert.Equal(expected, string.Join("|", engine.DisputedFixes(word)));
        }

        [Theory]
        [InlineData("nişkekê", "ji", "ve", "nişkê|nişkekê")]
        [InlineData("nişka", "ji", "ve", "nişkê|nişka")]
        [InlineData("nişk", null, null, "ji nişkê ve|nişk")]
        [InlineData("nişkekê", null, null, "")]
        public void AStandardPhraseGetsNoEndingGluedOn(string word, string? previous, string? next, string expected)
        {
            // ji nişkê ve: inside the phrase only its middle word is offered; never "ji nişkê veekê".
            var engine = new SpellingEngine(Source(), new SpellSettings());
            Assert.Equal(expected, string.Join("|", engine.DisputedFixes(word, previous, next)));
        }

        [Fact]
        public void OnlyANounTheWeqfGivesAGenderHasItsGenderFromTheWeqf()
        {
            Assert.True(Source().WeqfGivesGender("bajar"));
            // şekil is in the Weqf without a word type, şînahî without a gender.
            Assert.False(Source().WeqfGivesGender("şekil"));
            Assert.False(Source().WeqfGivesGender("şînahî"));
        }

        [Fact]
        public void GenderComesFromTheNounFlags()
        {
            Assert.Equal("nêr", Source().GenderOf("bajar"));
            Assert.Equal("mê", Source().GenderOf("hevkarî"));
            Assert.Null(Source().GenderOf("şekil"));
        }

        private static SpellingEngine SuggestEngine()
        {
            var dir = Path.Combine(Path.GetTempPath(), "kurdispell-suggest");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.aff"), "SET UTF-8\nREP 2\nREP ^qarakter karakter\nREP ^botan buxtan\n");
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.dic"), "7\nkarakter/Nm\nkarakterekî\nBotan/Nf\nBotanê\nbuxtanê\nTirkîyeyê\nbaxçeyê\n");
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.reasons"), "qarakter\tkarakter\twiki\nbotan\tbuxtan\tweqf\nbexçe\tbaxçe\tweqf\n");
            return new SpellingEngine(MezopotamyaSource.FromDirectory(dir), new SpellSettings());
        }

        [Fact]
        public void AListFixTakesTheEndingOfTheStandardWordsGender()
        {
            var engine = SuggestEngine();
            Assert.Equal("karakterekî", engine.Suggest("qaraktereke").First());
            var reason = ((MezopotamyaSource)engine.Source).ReasonsFor("qaraktereke", "karakterekî").First();
            Assert.Equal(CorrectionRule.Variant, reason.Rule);
        }

        [Theory]
        [InlineData("x")]
        [InlineData("q")]
        [InlineData("xq")]
        public void AOneOrTwoLetterWordGetsSuggestionsWithoutFailing(string word)
        {
            Assert.NotNull(SuggestEngine().Suggest(word));
        }

        [Fact]
        public void AListedWordThatDroppedItsEGetsTheStandardForm()
        {
            var engine = SuggestEngine();
            Assert.Equal("baxçeyê", engine.Suggest("bexçê").First());
            Assert.Equal(CorrectionRule.Weqf, ((MezopotamyaSource)engine.Source).ReasonsFor("bexçê", "baxçeyê").Single().Rule);
        }

        [Fact]
        public void ALowercaseNameWithIyGetsTheCapitalIyForm()
        {
            Assert.Equal("Tirkîyeyê", SuggestEngine().Suggest("tirkiyeyê").First());
        }

        [Fact]
        public void ANameInLowercaseIsOfferedAfterTheListCorrection()
        {
            Assert.Equal(new[] { "buxtanê", "Botanê" }, SuggestEngine().Suggest("botanê").Take(2));
        }

        [Fact]
        public void TheMatchedNonStandardWordIsKept()
        {
            Assert.Equal("şikl", Source().ReasonsFor("şiklekî", "şekilekî").First().Wrong);
        }

        [Fact]
        public void UnrelatedSuggestionsHaveNoReason()
        {
            Assert.Empty(Source().ReasonsFor("xwes", "xweş"));
        }
    }
}
