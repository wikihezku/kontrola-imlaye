using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KurdiSpell.Core.Sources;

namespace KurdiSpell.Core.Tests
{
    /// <summary>The real dictionary, loaded once for all tests.</summary>
    public static class TestData
    {
        public static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "data");

        private static readonly Lazy<WikiferhengSource> LazySource =
            new Lazy<WikiferhengSource>(() => WikiferhengSource.FromDirectory(Path.Combine(DataDirectory, "wikiferheng")));

        public static WikiferhengSource Wikiferheng => LazySource.Value;

        /// <summary>Rows of tests/fixtures/kurmanci_words.tsv: word, expected ok, note.</summary>
        public static IEnumerable<object[]> FixtureWords() =>
            File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "fixtures", "kurmanci_words.tsv"))
                .Where(l => l.Length > 0 && !l.StartsWith("#", StringComparison.Ordinal))
                .Select(l => l.Split('\t'))
                .Select(c => new object[] { c[0], c[1] == "ok", c.Length > 2 ? c[2] : "" });
    }
}
