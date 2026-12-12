using System;
using System.IO;
using System.Linq;
using System.Text;
using KurdiSpell.Core.Checking;
using Xunit;

namespace KurdiSpell.Core.Tests
{
    public sealed class ProfileTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "kurdispell-profile-" + Guid.NewGuid());

        public ProfileTests() => Directory.CreateDirectory(_dir);

        public void Dispose() => Directory.Delete(_dir, true);

        [Theory]
        [InlineData("pîqîn", "pîq", "pîqî")]
        [InlineData("sotandin", "sotîn", "sotand")]
        [InlineData("gotin", "got", "got")]
        [InlineData("çûn", "çû", "çû")]
        public void AVerbsStemsAreGuessedFromItsInfinitive(string infinitive, string present, string past)
        {
            Assert.Equal((present, past), UserEntry.GuessStems(infinitive));
        }

        [Fact]
        public void TypesFollowTheWordOnItsLine()
        {
            var entry = UserDictionary.ParseLine("pîqîn\tnoun:f\tverb:pîq/pîqî")!;
            Assert.Equal("f", entry.NounGender);
            Assert.Equal("pîq", entry.PresentStem);
            Assert.Equal("pîqî", entry.PastStem);
            Assert.Equal("pîqîn\tnoun:f\tverb:pîq/pîqî", entry.ToLine());
            Assert.False(UserDictionary.ParseLine("gul")!.HasTypes);
        }

        [Fact]
        public void TypesAddedLaterGoOnTheWordsOwnLine()
        {
            var path = Path.Combine(_dir, "ferhenga-min.txt");
            File.WriteAllText(path, "gul\npîqîn\nxanî\n", new UTF8Encoding(false));
            var dict = new UserDictionary(path);
            dict.Add(new UserEntry("pîqîn") { NounGender = "f" });
            dict.Add(new UserEntry("pîqîn") { NounGender = "m", PresentStem = "pîq", PastStem = "pîqî" });
            Assert.Equal(new[] { "gul", "pîqîn\tnoun:fm\tverb:pîq/pîqî", "xanî" }, File.ReadAllLines(path, Encoding.UTF8));
            Assert.Equal("fm", new UserDictionary(path).EntryFor("pîqîn")!.NounGender);
        }

        [Fact]
        public void AProfileCarriesSettingsAndWordsWithTheirTypes()
        {
            var settings = new SpellSettings { FeminineNumbers = true };
            settings.SetOn("Correction.Iy", false);
            var dict = new UserDictionary(Path.Combine(_dir, "a.txt"));
            dict.Add("Gurgîn");
            dict.Add(new UserEntry("pîqîn") { NounGender = "f", PresentStem = "pîq", PastStem = "pîqî" });
            var file = Path.Combine(_dir, "min" + Profile.Extension);
            Profile.Export(file, settings, dict);

            var other = new SpellSettings();
            var otherDict = new UserDictionary(Path.Combine(_dir, "b.txt"));
            otherDict.Add(new UserEntry("pîqîn") { IsAdjective = true });
            var added = Profile.Read(file).ApplyTo(other, otherDict);

            Assert.Equal(1, added);
            Assert.True(other.FeminineNumbers);
            Assert.False(other.IsOn("Correction.Iy"));
            Assert.True(otherDict.Contains("Gurgîn"));
            var pîqîn = otherDict.EntryFor("pîqîn")!;
            Assert.True(pîqîn.IsAdjective);
            Assert.Equal("f", pîqîn.NounGender);
            Assert.Equal("pîqî", pîqîn.PastStem);
        }

        [Fact]
        public void AFileThatIsNoProfileIsRefused()
        {
            var file = Path.Combine(_dir, "x" + Profile.Extension);
            File.WriteAllText(file, "gul\n");
            Assert.Throws<InvalidDataException>(() => Profile.Read(file));
        }
    }
}
