using System.Linq;
using KurdiSpell.Core.Checking;
using Xunit;

namespace KurdiSpell.Core.Tests
{
    public class InflectionTests
    {
        [Fact]
        public void AVerbWithAPreverbPutsDiAndNaAfterItAndTakesNoBi()
        {
            var forms = Inflection.VerbForms("ra", "pêçîn", "pêçand");
            Assert.Contains("radipêçîne", forms);
            Assert.Contains("ranapêçîne", forms);
            Assert.Contains("rapêçînim", forms);       // ez ê rapêçînim
            Assert.Contains("radipêçand", forms);
            Assert.Contains("ranepêçand", forms);
            Assert.DoesNotContain("dirapêçîne", forms);
            Assert.DoesNotContain("birapêçîne", forms);
        }

        [Fact]
        public void AConsonantEndedPastStemTakesIbuAndTheWeqfsIye()
        {
            var forms = Inflection.VerbForms("ra", "pêçîn", "pêçand");
            Assert.Contains("rapêçandibû", forms);
            Assert.Contains("rapêçandîye", forms);
            Assert.DoesNotContain("rapêçandbû", forms);
            // The -iy- spelling is left to the Tercîh rule, as for any other word.
            Assert.DoesNotContain("rapêçandiye", forms);
            Assert.Contains("rapêçandiye", Inflection.VerbForms("ra", "pêçîn", "pêçand", weqfSpelling: false));
        }

        [Fact]
        public void AVowelEndedPastStemTakesBuAndYe()
        {
            var forms = Inflection.VerbForms("", "pîq", "pîqî");
            Assert.Contains("pîqîbû", forms);
            Assert.Contains("pîqîye", forms);
            Assert.Contains("dipîqe", forms);
            Assert.Contains("bipîqe", forms);
            Assert.Contains("napîqe", forms);
            Assert.DoesNotContain("pîqîibû", forms);
        }

        [Fact]
        public void TheExamplesShowPresentAndPastForms()
        {
            var (present, past) = Inflection.VerbExamples("ra", "pêçîn", "pêçand");
            Assert.Equal(new[] { "radipêçîne", "rapêçîne", "ranapêçîne" }, present);
            Assert.Equal(new[] { "min rapêçand", "min rapêçandîye", "min rapêçandibû" }, past);
        }

        [Theory]
        [InlineData("pîqîn", "f", "pîqîna pîqînê pîqînan pîqîneke pîqînekê")]
        [InlineData("bajar", "m", "bajarê bajarî bajaran bajarekî")]
        [InlineData("çira", "f", "çiraya çirayê çirayan çirayeke")]
        [InlineData("dê", "f", "dîya dê dîyan dîyeke")] // the Weqf writes dîya (Wîkîferheng: diya)
        public void ANounsFormsFollowItsGenderAndLastLetter(string noun, string gender, string expected)
        {
            var forms = Inflection.NounForms(noun, gender);
            foreach (var form in expected.Split(' '))
            {
                Assert.Contains(form, forms);
            }
        }

        [Fact]
        public void APreverbIsSplitOnlyWhenTheRestIsAKnownVerb()
        {
            bool IsWord(string w) => w == "pêçandin" || w == "yîn";
            Assert.Equal(("ra", "pêçîn", "pêçand"), UserEntry.GuessVerb("rapêçandin", IsWord));
            Assert.Equal(("", "rapêçîn", "rapêçand"), UserEntry.GuessVerb("rapêçandin", null));
            Assert.Equal("", UserEntry.GuessVerb("dayîn", IsWord).Preverb);
        }

        [Fact]
        public void APreverbIsKeptOnTheWordsLine()
        {
            var entry = new UserEntry("rapêçandin") { PresentStem = "pêçîn", PastStem = "pêçand", Preverb = "ra" };
            Assert.Equal("rapêçandin\tverb:pêçîn/pêçand/ra", entry.ToLine());
            var read = UserEntry.Parse("rapêçandin", entry.ToLine().Split('\t').Skip(1));
            Assert.Equal("ra", read.Preverb);
            Assert.Equal("", UserEntry.Parse("pîqîn", new[] { "verb:pîq/pîqî" }).Preverb);
        }
            [Fact]
        public void AnIntransitiveVerbsPastInIHasItsIyaFormToo()
        {
            var forms = Inflection.VerbForms("", "pîq", "pîqî", transitive: false);
            Assert.Contains("pîqîya", forms);
            Assert.Contains("pîqîyam", forms);
            Assert.Contains("pîqîyabû", forms);
            Assert.Contains("pîqîbû", forms);
            Assert.DoesNotContain("pîqîya", Inflection.VerbForms("", "pîq", "pîqî", transitive: true));
        }

        [Fact]
        public void ThePastExampleShowsHowTheVerbAgrees()
        {
            Assert.Equal(new[] { "min rapêçand", "min rapêçandîye", "min rapêçandibû" },
                Inflection.VerbExamples("ra", "pêçîn", "pêçand", transitive: true).Past);
            Assert.Equal(new[] { "ez pîqîm", "ez pîqîme", "ez pîqîbûm" },
                Inflection.VerbExamples("", "pîq", "pîqî", transitive: false).Past);
        }

        [Theory]
        [InlineData("sotandin", true)]
        [InlineData("kirin", true)]
        [InlineData("pîqîn", false)]
        [InlineData("çûn", false)]
        public void WhetherAVerbIsTransitiveIsGuessedFromItsEnding(string verb, bool transitive)
        {
            Assert.Equal(transitive, UserEntry.GuessTransitive(verb));
        }

        [Fact]
        public void ANamesGenderAndAVerbsTransitivityAreKeptOnItsLine()
        {
            var entry = new UserEntry("Amed") { IsName = true, NameGender = "f" };
            Assert.Equal("Amed\tname:f", entry.ToLine());
            var verb = UserEntry.Parse("pîqîn", new[] { "verb:pîq/pîqî", "intransitive" });
            Assert.False(verb.Transitive);
            Assert.Equal("pîqîn\tverb:pîq/pîqî\tintransitive", verb.ToLine());
            var old = UserEntry.Parse("Gurgîn", new[] { "name" });
            Assert.True(old.IsName);
            Assert.Null(old.NameGender);
        }
    }
}
