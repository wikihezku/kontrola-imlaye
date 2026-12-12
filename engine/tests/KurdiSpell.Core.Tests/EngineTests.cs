using System;
using System.IO;
using System.Linq;
using KurdiSpell.Core.Checking;
using KurdiSpell.Core.Text;
using Xunit;

namespace KurdiSpell.Core.Tests
{
    public class EngineTests
    {
        private static SpellingEngine Engine(SpellSettings? settings = null, UserDictionary? user = null) =>
            new SpellingEngine(TestData.Wikiferheng, settings ?? new SpellSettings(), user);

        [Theory]
        [MemberData(nameof(TestData.FixtureWords), MemberType = typeof(TestData))]
        public void FixtureWordsMidSentence(string word, bool ok, string note)
        {
            Assert.True(ok == Engine().IsCorrect(word, sentenceStart: false), $"{word}: {note}");
        }

        [Fact]
        public void ForbiddenCapitalIsAcceptedOnlyAtSentenceStart()
        {
            var engine = Engine();
            Assert.False(engine.IsCorrect("Kurd", sentenceStart: false));
            Assert.True(engine.IsCorrect("Kurd", sentenceStart: true));
            Assert.True(engine.IsCorrect("kurd", sentenceStart: false));
            var issue = Assert.Single(engine.CheckText("Ez kurd im. Kurd li vir in, lê Kurd çûn."));
            Assert.Equal(31, issue.Start);
        }

        [Fact]
        public void CapitalisedCommonWordIsAcceptedAnywhere()
        {
            Assert.True(Engine().IsCorrect("Sêv", sentenceStart: false));
        }

        [Fact]
        public void ProperNounNeedsItsCapital()
        {
            var engine = Engine();
            Assert.True(engine.IsCorrect("Kurdistanê", sentenceStart: false));
            Assert.False(engine.IsCorrect("kurdistanê", sentenceStart: false));
        }

        [Fact]
        public void AllCapsFollowsTheSetting()
        {
            Assert.True(Engine().IsCorrect("XWES", sentenceStart: false));
            var strict = Engine(new SpellSettings { IgnoreAllCaps = false });
            Assert.False(strict.IsCorrect("XWES", sentenceStart: false));
            Assert.True(strict.IsCorrect("XWEŞ", sentenceStart: false));
            Assert.True(strict.IsCorrect("KURDISTANÊ", sentenceStart: false));
        }

        [Fact]
        public void WordsWithDigitsFollowTheSetting()
        {
            Assert.Empty(Engine().CheckText("sala 2024xx"));
            Assert.Single(Engine(new SpellSettings { IgnoreWordsWithDigits = false }).CheckText("sala 2024xx"));
        }

        [Fact]
        public void ParagraphIssuesMapToDocument()
        {
            var raw = "Ev sêv xwes e\r";
            var issues = Engine().Check(ParagraphText.Create(raw, 1000, raw.Length)).ToArray();
            Assert.Single(issues);
            Assert.Equal("xwes", issues[0].Word);
            Assert.Equal(new TextSpan(1007, 4), issues[0].Document);
        }

        [Theory]
        [InlineData("xwes", "xweş")]
        [InlineData("kurdi", "kurdî")]
        [InlineData("dikım", "dikim")]
        [InlineData("mehne", "mane")]
        [InlineData("derbaz", "derbas")]
        [InlineData("cav", "çav")]
        [InlineData("germi", "germî")]
        [InlineData("bzin", "bizin")]
        public void SuggestsTheStandardForm(string wrong, string right)
        {
            Assert.Contains(right, Engine().Suggest(wrong));
        }

        [Theory]
        [InlineData("xwes", "xweş")]
        [InlineData("kurdi", "kurdî")]
        [InlineData("dikım", "dikim")]
        [InlineData("mehne", "mane")]
        [InlineData("derbaz", "derbas")]
        [InlineData("manayê", "maneyê")]
        [InlineData("Manayê", "Maneyê")]
        [InlineData("kitêp", "kitêb")]
        public void SuggestsTheStandardFormFirst(string wrong, string right)
        {
            Assert.Equal(right, Engine().Suggest(wrong)[0]);
        }

        [Fact]
        public void AFeminineNounWithAMasculineEndingGetsTheFeminineOneFirst()
        {
            Assert.Equal("zemînekê", Engine().Suggest("zemînekî", false, "de")[0]);        }

        [Theory]
        [InlineData("DYAyê", true)]
        [InlineData("NATOyê", true)]
        [InlineData("PKKê", true)]
        [InlineData("Dyayê", false)]
        [InlineData("DYAxyz", false)]
        public void AbbreviationsTakeKurdishEndings(string word, bool expected)
        {
            Assert.Equal(expected, SpellingEngine.IsAbbreviationWithEnding(word));
        }

        [Theory]
        [InlineData("di zemînekî kirêç de", "kirêç")]
        [InlineData("di zemînekî de", "de")]
        [InlineData("zemînekî, kirêç", null)]
        [InlineData("zemînekî", null)]
        public void FollowingWordStopsAtPunctuation(string text, string? expected)
        {
            var token = Tokenizer.Tokenize(text).First(t => t.Word == "zemînekî");
            Assert.Equal(expected, SpellingEngine.FollowingWord(text, token));
        }

        [Fact]
        public void RankingPrefersVowelSlipsAndKeepsTheFirstLetter()
        {
            Assert.True(SuggestionRanking.Cost("manayê", "maneyê") < SuggestionRanking.Cost("manayê", "manatê"));
            Assert.True(SuggestionRanking.Cost("manayê", "maneyê") < SuggestionRanking.Cost("manayê", "mînayê"));
            Assert.True(SuggestionRanking.Cost("manayê", "manatê") < SuggestionRanking.Cost("manayê", "danayê"));
            Assert.True(SuggestionRanking.Cost("kurdi", "kurdî") < SuggestionRanking.Cost("kurdi", "kurdo"));
            Assert.True(SuggestionRanking.Cost("manayê", "mangayê") < SuggestionRanking.Cost("manayê", "ma nayê"));
            Assert.Equal(0, SuggestionRanking.Cost("Kurd", "kurd"));
        }

        [Fact]
        public void SuggestionsKeepCase()
        {
            var engine = Engine();
            Assert.Contains("Xweş", engine.Suggest("Xwes", sentenceStart: true));
            Assert.Contains("XWEŞ", engine.Suggest("XWES"));
            Assert.Contains("kurd", engine.Suggest("Kurd"));
        }

        [Fact]
        public void SuggestionsHaveNoDuplicatesAndNotTheWord()
        {
            var list = Engine().Suggest("Xwes", sentenceStart: true);
            Assert.Equal(list.Count, list.Distinct().Count());
            Assert.DoesNotContain("Xwes", list);
            Assert.InRange(list.Count, 1, SpellingEngine.MaxSuggestions);
            Assert.DoesNotContain("kur-di", Engine().Suggest("kurdi"));
        }

        [Fact]
        public void UserWordsAreAcceptedAndSuggested()
        {
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".txt");
            try
            {
                var engine = Engine(user: new UserDictionary(path));
                Assert.False(engine.IsCorrect("qelandoşk", false));
                engine.UserDictionary!.Add("qelandoşk");
                Assert.True(engine.IsCorrect("qelandoşk", false));
                Assert.True(engine.IsCorrect("Qelandoşk", false));
                Assert.Contains("qelandoşk", engine.Suggest("qelandosk"));
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
