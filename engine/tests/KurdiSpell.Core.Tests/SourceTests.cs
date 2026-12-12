using KurdiSpell.Core.Sources;
using Xunit;

namespace KurdiSpell.Core.Tests
{
    public class SourceTests
    {
        [Fact]
        public void MezopotamyaIsNotOfferedWithoutItsFiles()
        {
            var info = new SourceCatalog(System.IO.Path.GetTempPath()).Describe(MezopotamyaSource.SourceId);
            Assert.False(info.Configured);
            Assert.Equal("Hê ne amade ye", info.Reason);
        }

        [Fact]
        public void ANewUserGetsTheWeqfDictionaryWhenItIsInstalled()
        {
            var data = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ks-preferred-" + System.Guid.NewGuid().ToString("N"));
            Assert.Equal(WikiferhengSource.SourceId, new SourceCatalog(data).PreferredSourceId);
            var weqf = System.IO.Directory.CreateDirectory(System.IO.Path.Combine(data, "mezopotamya")).FullName;
            System.IO.File.WriteAllText(System.IO.Path.Combine(weqf, "ku_mezopotamya.aff"), "SET UTF-8\n");
            System.IO.File.WriteAllText(System.IO.Path.Combine(weqf, "ku_mezopotamya.dic"), "1\nav\n");
            Assert.Equal(MezopotamyaSource.SourceId, new SourceCatalog(data).PreferredSourceId);
            System.IO.Directory.Delete(data, true);
        }
    }
}
