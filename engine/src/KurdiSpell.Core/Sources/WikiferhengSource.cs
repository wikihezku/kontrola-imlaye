using System.IO;

namespace KurdiSpell.Core.Sources
{
    /// <summary>Dictionary built from the Wîkîferheng XML dump.</summary>
    public sealed class WikiferhengSource : HunspellSource
    {
        public const string SourceId = "wikiferheng";
        public const string BaseName = "ku_wikiferheng";

        private WikiferhengSource(WeCantSpell.Hunspell.WordList words) : base(words)
        {
        }

        public override string Id => SourceId;
        public override string DisplayName => "Wîkîferheng";

        public override string Attribution =>
            "Ferheng ji Wîkîferhengê (https://ku.wiktionary.org/) hatiye çêkirin. " +
            "© Beşdarên Wîkîferhengê, lîsansa CC BY-SA 4.0 (https://creativecommons.org/licenses/by-sa/4.0/).";

        /// <summary>Loads ku_wikiferheng.aff/.dic from a directory.</summary>
        public static WikiferhengSource FromDirectory(string directory) =>
            new WikiferhengSource(Load(directory, BaseName));

        public static WikiferhengSource FromStreams(Stream dic, Stream aff) =>
            new WikiferhengSource(Load(dic, aff));
    }
}
