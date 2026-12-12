using System.IO;
using System.Linq;
using KurdiSpell.Core.Checking;
using Xunit;

namespace KurdiSpell.Core.Tests
{
    public class DefinitionsTests
    {
        private static readonly Definitions Data = Definitions.FromReader(new StringReader(
            "# header\nbajar\tNavdêr\tCihê ku gelek avahî lê hene.\nbajar\tNavdêr\tNavenda bajarî.\n" +
            "bîn\tNavdêr\tbêhn\nKurd\tNavdêr\tGelê Kurd.\nbajarî\t=\tbajar\nbajarî\tNavdêr\tKesê li bajêr.\nbad line\n"));

        [Fact]
        public void Reads_every_definition_of_a_word()
        {
            Assert.Equal(new[] { "Cihê ku gelek avahî lê hene.", "Navenda bajarî." }, Data.Lookup("bajar").Select(d => d.Text));
            Assert.Equal("Navdêr", Data.Lookup("bajar")[0].Heading);
            Assert.Equal(4, Data.Count);
        }

        [Fact]
        public void Falls_back_to_the_lowercase_word()
        {
            Assert.Single(Data.Lookup("Bîn"));
            Assert.Equal(2, Data.Lookup("BAJAR").Count);
            Assert.Empty(Data.Lookup("tune"));
            Assert.Empty(Definitions.FromFile("missing.def").Lookup("bajar"));
        }

        [Fact]
        public void An_inflected_form_shows_its_lemma_first_then_its_own_meaning()
        {
            var bajari = Data.Explain("bajarî");
            Assert.Equal(new[] { "bajar", null }, bajari.Select(m => m.FormOf));
            Assert.Equal("Kesê li bajêr.", bajari[1].Definitions[0].Text);
            Assert.Equal("bajar", Data.Explain("bajarê", w => "bajar")[0].FormOf);
        }

        [Fact]
        public void A_prefixed_verb_does_not_get_its_stem_homonym()
        {
            Assert.Empty(Data.Explain("bibîne", w => "bîn"));
            Assert.Empty(Data.Explain("bajara"));
        }
    }
}
