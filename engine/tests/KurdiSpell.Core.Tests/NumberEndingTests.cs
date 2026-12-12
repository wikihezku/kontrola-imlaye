using KurdiSpell.Core.Checking;
using Xunit;

namespace KurdiSpell.Core.Tests
{
    public class NumberEndingTests
    {
        [Theory]
        // Examples of the Weqf's guide: the last number word read decides the ending.
        [InlineData("1ê")]
        [InlineData("21ê")]
        [InlineData("1941ê")]
        [InlineData("11an")]
        [InlineData("17an")]
        [InlineData("1945an")]
        [InlineData("928an")]
        [InlineData("2011an")]
        [InlineData("2yan")]
        [InlineData("1952yan")]
        [InlineData("2003yan")]
        [InlineData("60î")]
        [InlineData("1990î")]
        [InlineData("100î")]
        [InlineData("1500î")]
        [InlineData("1000î")]
        [InlineData("1870yî")]
        [InlineData("70yî")]
        [InlineData("3000an")]
        [InlineData("20000î")]
        // The ezafe -ê and the ordinals fit every number.
        [InlineData("20ê")]
        [InlineData("1920ê")]
        [InlineData("3yê")]
        [InlineData("5em")]
        [InlineData("2yemîn")]
        public void RightEndings(string word)
        {
            Assert.True(NumberEndings.Check(word));
        }

        [Theory]
        [InlineData("1990an", "1990î")]
        [InlineData("21an", "21ê")]
        [InlineData("1945î", "1945an")]
        [InlineData("2an", "2yan")]
        [InlineData("1870î", "1870yî")]
        [InlineData("1990'î", "1990î")]
        [InlineData("3ê", "3yê")]
        [InlineData("2em", "2yem")]
        public void WrongEndingsGetTheRightOneFirst(string wrong, string right)
        {
            Assert.False(NumberEndings.Check(wrong));
            Assert.Equal(right, NumberEndings.Suggest(wrong)[0]);
        }

        [Theory]
        [InlineData("1990î", "1990ê")]
        [InlineData("2yan", "2yê")]
        [InlineData("1945an", "1945ê")]
        public void TheFeminineSystemTakesEEverywhere(string word, string right)
        {
            Assert.False(NumberEndings.Check(word, feminine: true));
            Assert.True(NumberEndings.Check(right, feminine: true));
            Assert.Equal(right, NumberEndings.Suggest(word, feminine: true)[0]);
        }

        [Theory]
        [InlineData("5km")]
        [InlineData("224V")]
        [InlineData("H2O")]
        [InlineData("1990")]
        public void OtherWordsWithDigitsAreNotJudged(string word)
        {
            Assert.Null(NumberEndings.Check(word));
        }
    }
}
