using System;
using System.Collections.Generic;
using System.Linq;
using KurdiSpell.Core.Checking;
using Xunit;

namespace KurdiSpell.Core.Tests
{
    public class StyleCheckerTests
    {
        private static readonly HashSet<string> Words = new HashSet<string>(StringComparer.Ordinal)
        {
            "ez", "tu", "kurd", "hat", "swêdî", "bi", "dibêjim", "ku", "jî", "ew", "hat", "dixwînim", "di", "sala", "da",
        };

        private static readonly StyleChecker Checker = new StyleChecker(
            (word, start) => Words.Contains(word) || (start && Words.Contains(WordCase.LowerFirst(word))),
            new HashSet<string> { "kurdî", "kurd", "gulanê", "îlonê" }, new HashSet<string> { "kurd", "swêdî" });

        private static (StyleRule Rule, string Text, string? Fix) One(string text)
        {
            var f = Checker.Check(text).Single();
            return (f.Rule, text.Substring(f.Start, f.Length), f.Fix);
        }

        [Theory]
        [InlineData("ez , tu", StyleRule.SpaceBefore, " ,", ",")]
        [InlineData("ez,tu", StyleRule.SpaceAfter, ",", ", ")]
        [InlineData("Ez hat.Tu hat", StyleRule.SpaceAfter, ".", ". ")]
        [InlineData("ew ( tu) hat", StyleRule.SpaceInside, "( ", "(")]
        [InlineData("ew (tu ) hat", StyleRule.SpaceInside, " )", ")")]
        [InlineData("ez  tu", StyleRule.DoubleSpace, "  ", " ")]
        [InlineData("ez di Kurdistan’ê da", StyleRule.Apostrophe, "Kurdistan’ê", "Kurdistanê")]
        [InlineData("di sala 1979'an da", StyleRule.Apostrophe, "1979'an", "1979an")]
        [InlineData("ez, jî hat", StyleRule.CommaBefore, ", jî", " jî")]
        [InlineData("ew di malê de", StyleRule.Circumposition, "de", "da")]
        [InlineData("ew ji te re", StyleRule.Circumposition, "re", "ra")]
        [InlineData("ew ji alîyekî va", StyleRule.Circumposition, "va", "ve")]
        [InlineData("ew tê de", StyleRule.Circumposition, "de", "da")]
        [InlineData("ew ber bi Xelîfan de çû", StyleRule.Circumposition, "de", "ve")]
        [InlineData("ew 4.25 e", StyleRule.Decimal, "4.25", "4,25")]
        [InlineData("ew 1.212.245 e", StyleRule.Thousands, "1.212.245", "1 212 245")]
        [InlineData("ew 25% e", StyleRule.Percent, "25%", "% 25")]
        [InlineData("ew ji % 25 e", StyleRule.Percent, "ji % 25", "% 25")]
        [InlineData("ew 9.8.2011 hat", StyleRule.Date, "9.8.2011", "09.08.2011")]
        [InlineData("ew 2011-03-21 hat", StyleRule.Date, "2011-03-21", "21.03.2011")]
        [InlineData("Ez kurdim", StyleRule.Copula, "kurdim", "kurd im")]
        [InlineData("Ez swêdîme", StyleRule.Copula, "swêdîme", "swêdî me")]
        [InlineData("ez bi Kurdî dibêjim", StyleRule.Lowercase, "Kurdî", "kurdî")]
        public void FindsTheBreach(string text, StyleRule rule, string covered, string fix)
        {
            Assert.Equal((rule, covered, fix), One(text));
        }

        [Theory]
        [InlineData("Ez kurd im, tu jî.")]
        [InlineData("Ew “Çîyayê Sasonê” dixwînim.")]
        [InlineData("ew % 25 e, 4,25 û 21.03.2011 û 2 500")]
        [InlineData("Kurdî dibêjim")]
        [InlineData("ez di meha Îlona Reş da")]
        [InlineData("http://www.kurdlib.org , ez")]
        [InlineData("Gava ku ez wî bibînim, ez dê jê ra …")]
        [InlineData("ew hate kirin")]
        public void AcceptsTheGuidesOwnExamples(string text)
        {
            Assert.Empty(Checker.Check(text));
        }

        [Fact]
        public void PairsStraightQuotes()
        {
            var fixes = Checker.Check("ew got \"tu\" hat").Select(f => f.Fix).ToList();
            Assert.Equal(new[] { "“", "”" }, fixes);
            Assert.Empty(Checker.Check("ew 5\" hat"));
            Assert.Equal("”", Checker.Check("ew got “tu\" hat").Single().Fix);
            Assert.Equal("“", Checker.Check("ew got \"tu” hat").Single().Fix);
        }

        [Fact]
        public void TwoDigitYearsAreMarkedWithoutAFix()
        {
            var f = Checker.Check("ew 09.08.11 hat").Single();
            Assert.Equal(StyleRule.Date, f.Rule);
            Assert.Null(f.Fix);
        }

        [Fact]
        public void EngineMergesRulesWithUnknownWordsInOrder()
        {
            var aff = new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes("SET UTF-8\n"));
            var dic = new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes("2\nez\ntu\n"));
            var engine = new SpellingEngine(KurdiSpell.Core.Sources.MezopotamyaSource.FromStreams(dic, aff), new SpellSettings());
            var issues = engine.Check(KurdiSpell.Core.Text.ParagraphText.Create("ez , xyz Kurdistan’ê", 0, 20)).ToList();
            Assert.Equal(new StyleRule?[] { StyleRule.SpaceBefore, null, StyleRule.Apostrophe }, issues.Select(i => i.Rule));
            Assert.Equal("Kurdistanê", issues[2].Fixes.Single());
        }

        [Fact]
        public void CheckerMovesPastRuleIssues()
        {
            var aff = new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes("SET UTF-8\n"));
            var dic = new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes("3\nez\ntu\nkurd\n"));
            var engine = new SpellingEngine(KurdiSpell.Core.Sources.MezopotamyaSource.FromStreams(dic, aff), new SpellSettings());
            var doc = new FakeDocument("Ez kurd , tu.Ez tu\r");
            var checker = new DocumentChecker(new CheckSession(engine, new IgnoreList()), doc.Walk());
            var seen = new List<string>();
            while (checker.FindNext() == FindResult.Found && seen.Count < 10)
            {
                seen.Add(checker.Current!.Rule + ":" + checker.Current.Word);
                checker.Ignore();
            }
            Assert.Equal(new[] { "SpaceBefore: ,", "SpaceAfter:." }, seen);
        }

        private static readonly StyleChecker Oblique = new StyleChecker((w, s) => w != "nûvejiyayî", new HashSet<string>(), new HashSet<string> { "kew", "ax", "kêlek" },
            new HashSet<string> { "bajar", "xanî", "dest", "cih", "serî", "kewa", "axa" }, new HashSet<string> { "xistin", "dixe" });

        [Theory]
        [InlineData("Ez ji bajar hatim.", "bajar", "bajarî")]
        [InlineData("Ji bajar hatim.", "bajar", "bajarî")]
        [InlineData("ew li xanî ye", "xanî", "xanîyî")]
        [InlineData("ez ji bajar.", "bajar", "bajarî")]
        [InlineData("ew li kewa.", "kewa", "kewayî")]
        [InlineData("ez ji axa pirsî", "axa", "axayî")]
        public void MasculineNounsAfterPrepositionsTakeTheOblique(string text, string covered, string fix)
        {
            var f = Oblique.Check(text).Single();
            Assert.Equal((StyleRule.Oblique, covered, fix), (f.Rule, text.Substring(f.Start, f.Length), f.Fix));
        }

        [Theory]
        [InlineData("Ez ji bajarî hatim.")]
        [InlineData("ji bajarê Amedê")]
        [InlineData("ew bi dest dixe")]
        [InlineData("ew ji dest xistin")]
        [InlineData("ew bajar dibîne")]
        [InlineData("ji, bajar")]
        [InlineData("Ew di cih de hat.")]
        [InlineData("di serî de")]
        [InlineData("çav li dest û tiliyên wî")]
        [InlineData("carinan li kewa kêleka rastê dinêre")]
        [InlineData("Bîhneke xweş ji axa nûvejiyayî radibe.")]
        [InlineData("ji kewa min")]
        public void LeavesTheObliqueRuleAlone(string text)
        {
            Assert.DoesNotContain(Oblique.Check(text), f => f.Rule == StyleRule.Oblique);
        }

        private static readonly StyleChecker Compounds = new StyleChecker((w, s) => true, new HashSet<string>(), new HashSet<string>(),
            new HashSet<string> { "bajar", "dest" }, new HashSet<string> { "dixe", "hatim", "çû" }, new HashSet<string> { "bi dest", "ji dest" });

        [Theory]
        [InlineData("ew bi dest dixe", false)]
        [InlineData("ew ji dest çû", false)]
        [InlineData("Ez ji bajar hatim.", true)]
        [InlineData("ew li dest dixe", true)]
        public void OnlyAPairThatStartsACompoundVerbKeepsTheNounBare(string text, bool marked)
        {
            Assert.Equal(marked, Compounds.Check(text).Any(f => f.Rule == StyleRule.Oblique));
        }

        private static readonly StyleChecker Phrases = new StyleChecker((w, s) => true, new HashSet<string>(), new HashSet<string>(),
            new HashSet<string> { "gel", "bajar" }, new HashSet<string>(), new HashSet<string>(), new HashSet<string> { "li gel" });

        [Theory]
        [InlineData("Ew li gel me bû.", false)]
        [InlineData("Ew li bajar e.", true)]
        public void APhraseTheWordListWritesApartKeepsItsNounBare(string text, bool marked)
        {
            Assert.Equal(marked, Phrases.Check(text).Any(f => f.Rule == StyleRule.Oblique));
        }

        [Theory]
        [InlineData("Çend avahî ber bi jor, ber bi asmanî hildikişin.", "ber bi", "ber bi")]
        [InlineData("Ew ber bi malê çû.", "ber bi")]
        [InlineData("Ez di nav xelkê me.", "di nav")]
        [InlineData("Ji aliyê din divê neyê jibîrkirin.", "Ji aliyê")]
        [InlineData("Ber bi malê ve çû. Di bin darê ma.", "Di bin")]
        public void MarksACircumpositionLeftOpen(string text, params string[] marked)
        {
            Assert.Equal(marked, Checker.Check(text).Where(f => f.Rule == StyleRule.CircumpositionOpen)
                .Select(f => text.Substring(f.Start, f.Length)).ToArray());
        }

        [Theory]
        [InlineData("Çend avahî ber bi jor ve, ber bi asmanî ve hildikişin.")]
        [InlineData("Çend avahî ber bi jor, ber bi asmanî ve hildikişin.")]
        [InlineData("ber bi malê ve")]
        [InlineData("Ew di nav Zekerî, Mûsî û Bûbî de dijî.")]
        [InlineData("di bin xanîyî da")]
        [InlineData("Ew ji alîyê wî ve hat kirin.")]
        [InlineData("Ew li ber bi.")]
        [InlineData("Rêya Teng a Ber Bi Bakûrî Ve")]
        [InlineData("Rexne ber bi pêşve diçe.")]
        [InlineData("Min ber bi gora wê baz da.")]
        public void LeavesAClosedCircumpositionAlone(string text)
        {
            Assert.DoesNotContain(Checker.Check(text), f => f.Rule == StyleRule.CircumpositionOpen);
        }

        [Theory]
        [InlineData("ber bi", "ve")]
        [InlineData("Ji aliyê", "ve")]
        [InlineData("di nav", "da")]
        [InlineData("di dema", "da")]
        public void NamesTheSecondPartOfACircumposition(string start, string end)
        {
            Assert.Equal(end, StyleChecker.CircumpositionEnd(start));
        }

        [Fact]
        public void SkipsMaskedText()
        {
            Assert.Empty(Checker.Check("ez  tu", i => i == 3));
        }
    }
}
