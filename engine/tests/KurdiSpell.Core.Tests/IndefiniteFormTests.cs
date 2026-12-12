using System.IO;
using System.Linq;
using System.Text;
using KurdiSpell.Core.Checking;
using KurdiSpell.Core.Sources;
using Xunit;

namespace KurdiSpell.Core.Tests
{
    /// <summary>A feminine indefinite with its ezafe: the Weqf writes -eka, most writers -eke.</summary>
    public class IndefiniteFormTests
    {
        private const string Aff = "SET UTF-8\n";
        private const string Dic = "4\ndever\ndeverek\ndevereka\ndevereke\n";

        private static MezopotamyaSource Weqf()
        {
            var dir = Path.Combine(Path.GetTempPath(), "kurdispell-indefinite");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.aff"), Aff);
            File.WriteAllText(Path.Combine(dir, "ku_mezopotamya.dic"), Dic);
            return MezopotamyaSource.FromDirectory(dir);
        }

        [Fact]
        public void WithTheWeqfTheWeqfFormComesFirstThenTheCommonOne()
        {
            var engine = new SpellingEngine(Weqf(), new SpellSettings());
            Assert.Equal(new[] { "devereka", "devereke" }, engine.Suggest("devereki").Take(2));
            Assert.Equal(new[] { "Devereka", "Devereke" }, engine.Suggest("Devereki", sentenceStart: true).Take(2));
        }

        [Fact]
        public void WithTheSettingOffOnlyTheCommonFormIsOffered()
        {
            var settings = new SpellSettings();
            settings.SetOn(SpellingEngine.EkaFirstKey, false);
            var suggestions = new SpellingEngine(Weqf(), settings).Suggest("devereki").ToList();
            Assert.Equal("devereke", suggestions.First());
            Assert.DoesNotContain("devereka", suggestions);
        }

        [Fact]
        public void WithWikiferhengOnlyTheCommonFormIsOffered()
        {
            var source = WikiferhengSource.FromStreams(new MemoryStream(Encoding.UTF8.GetBytes(Dic)), new MemoryStream(Encoding.UTF8.GetBytes(Aff)));
            var suggestions = new SpellingEngine(source, new SpellSettings()).Suggest("devereki").ToList();
            Assert.Equal("devereke", suggestions.First());
            Assert.DoesNotContain("devereka", suggestions);
        }
    }
}
