using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KurdiSpell.Core.Checking;
using KurdiSpell.Core.Text;
using Xunit;

namespace KurdiSpell.Core.Tests
{
    /// <summary>A document simulated as paragraphs of text laid out one after another.</summary>
    internal sealed class FakeDocument
    {
        public readonly List<string> Paragraphs;
        public TextSpan? Scope;
        public bool ReadOnly;

        public FakeDocument(params string[] paragraphs) => Paragraphs = paragraphs.ToList();

        public int StartOf(int index) => Paragraphs.Take(index).Sum(p => p.Length);

        public IEnumerable<ICheckedParagraph> Walk()
        {
            for (var i = 0; i < Paragraphs.Count; i++)
            {
                yield return new Paragraph(this, i);
            }
        }

        private sealed class Paragraph : ICheckedParagraph
        {
            private readonly FakeDocument _doc;
            private readonly int _index;

            public Paragraph(FakeDocument doc, int index)
            {
                _doc = doc;
                _index = index;
            }

            private string Text => _doc.Paragraphs[_index];
            private int Start => _doc.StartOf(_index);

            public ParagraphText Read() => ParagraphText.Create(Text, Start, Text.Length);

            public string ReadRange(TextSpan d) => Text.Substring(d.Start - Start, d.Length);

            public void Replace(TextSpan d, string text)
            {
                if (_doc.ReadOnly)
                {
                    throw new InvalidOperationException("read-only");
                }
                _doc.Paragraphs[_index] = Text.Substring(0, d.Start - Start) + text + Text.Substring(d.End - Start);
                if (_doc.Scope is TextSpan s && d.End <= s.End)
                {
                    _doc.Scope = new TextSpan(s.Start, s.Length + text.Length - d.Length);
                }
            }

            public bool InScope(TextSpan d) => _doc.Scope is not TextSpan s || (d.Start >= s.Start && d.End <= s.End);
        }
    }

    public sealed class DocumentCheckerTests : IDisposable
    {
        private readonly string _userFile = Path.Combine(Path.GetTempPath(), "kurdispell-" + Guid.NewGuid() + ".txt");

        public void Dispose() => File.Delete(_userFile);

        private DocumentChecker Checker(FakeDocument doc, IgnoreList? ignore = null)
        {
            var engine = new SpellingEngine(TestData.Wikiferheng, new SpellSettings(), new UserDictionary(_userFile));
            return new DocumentChecker(new CheckSession(engine, ignore ?? new IgnoreList()), doc.Walk());
        }

        private static string Next(DocumentChecker checker)
        {
            FindResult r;
            while ((r = checker.FindNext(1)) == FindResult.Pending)
            {
            }
            return r == FindResult.Done ? "<done>" : checker.Current!.Word;
        }

        [Fact]
        public void WalksAllParagraphsAndAppliesChoices()
        {
            var doc = new FakeDocument("Ev sêv xwes e.\r", "Sêva kurdi xwes e.\r", "Ez kurd im. Kurd hat.\r", "zîbalok xwes\r");
            var checker = Checker(doc);

            Assert.Equal("xwes", Next(checker));
            checker.ChangeAll("xweş");
            Assert.Equal("kurdi", Next(checker));
            checker.Change("kurdî");
            // The second "xwes" is replaced automatically.
            Assert.Equal("zîbalok", Next(checker));
            checker.Ignore();
            Assert.Equal("<done>", Next(checker));

            Assert.Equal(new[] { "Ev sêv xweş e.\r", "Sêva kurdî xweş e.\r", "Ez kurd im. Kurd hat.\r", "zîbalok xweş\r" }, doc.Paragraphs);
            Assert.Equal(4, checker.Replacements);
            Assert.Equal(3, checker.IssuesShown);
        }

        [Fact]
        public void ChangeAllReplacesEveryUseAtOnceAndTheWalkGoesOnFromTheRightPlace()
        {
            // The first "xwes" was skipped once; Hemûyan biguhêre on the second replaces all of them, before it too.
            var doc = new FakeDocument("xwes û kurdi xwes, xwes.\r", "Ew xwes e.\r");
            var checker = Checker(doc, new IgnoreList());
            Assert.Equal("xwes", Next(checker));
            checker.Ignore();
            Assert.Equal("kurdi", Next(checker));
            checker.Ignore();
            Assert.Equal("xwes", Next(checker));
            checker.ChangeAll("xweşik", (word, with) =>
            {
                for (var i = 0; i < doc.Paragraphs.Count; i++)
                {
                    doc.Paragraphs[i] = System.Text.RegularExpressions.Regex.Replace(doc.Paragraphs[i], $@"\b{word}\b", with);
                }
            });
            Assert.Equal(new[] { "xweşik û kurdi xweşik, xweşik.\r", "Ew xweşik e.\r" }, doc.Paragraphs);
            Assert.Equal("<done>", Next(checker));
        }

        [Fact]
        public void IgnoreAllAndAddToDictionaryApplyToLaterParagraphs()
        {
            var doc = new FakeDocument("zîbalok û melbezok\r", "melbezok û zîbalok\r", "Zîbalok\r");
            var ignore = new IgnoreList();
            var checker = Checker(doc, ignore);

            Assert.Equal("zîbalok", Next(checker));
            checker.IgnoreAll();
            Assert.Equal("melbezok", Next(checker));
            checker.AddToDictionary();
            // Ignore-all is exact; the user dictionary accepts the capitalised form.
            Assert.Equal("Zîbalok", Next(checker));
            checker.Ignore();
            Assert.Equal("<done>", Next(checker));
            Assert.Contains("zîbalok", ignore.Words);
            Assert.Contains("melbezok", File.ReadAllLines(_userFile));
        }

        [Fact]
        public void ReplacementKeepsLaterOffsetsRight()
        {
            var doc = new FakeDocument("a\r", "kurdi kurdi xwes\r");
            var checker = Checker(doc);
            Assert.Equal("kurdi", Next(checker));
            checker.Change("kurdîyê dirêj");
            Assert.Equal("kurdi", Next(checker));
            Assert.Equal(new TextSpan(2 + 14, 5), checker.Current!.Document);
            checker.Change("kurdî");
            Assert.Equal("xwes", Next(checker));
            Assert.Equal(new TextSpan(2 + 20, 4), checker.Current!.Document);
        }

        [Fact]
        public void StaysInsideTheSelection()
        {
            var doc = new FakeDocument("xwes kurdi xwes\r", "xwes\r");
            doc.Scope = new TextSpan(5, 5);   // "kurdi"
            var checker = Checker(doc);
            Assert.Equal("kurdi", Next(checker));
            checker.Change("kurdî");
            Assert.Equal("<done>", Next(checker));
        }

        [Fact]
        public void FailedReplacementMovesOn()
        {
            var doc = new FakeDocument("kurdi xwes\r") { ReadOnly = true };
            var checker = Checker(doc);
            Assert.Equal("kurdi", Next(checker));
            Assert.Throws<InvalidOperationException>(() => checker.Change("kurdî"));
            Assert.Equal("xwes", Next(checker));
        }

        [Fact]
        public void PendingWhileBudgetRunsOut()
        {
            var doc = new FakeDocument(Enumerable.Repeat("Ev sêv e.\r", 50).Append("xwes\r").ToArray());
            var checker = Checker(doc);
            Assert.Equal(FindResult.Pending, checker.FindNext(20));
            Assert.Equal(FindResult.Pending, checker.FindNext(20));
            Assert.Equal(FindResult.Found, checker.FindNext(20));
            checker.Ignore();
            Assert.Equal(FindResult.Done, checker.FindNext(20));
        }

        [Fact]
        public void ContextShowsVisibleTextAroundTheWord()
        {
            var raw = "Pêşî­ gotin, paşê xwes e\r";
            var p = ParagraphText.Create(raw, 0, raw.Length);
            var engine = new SpellingEngine(TestData.Wikiferheng, new SpellSettings());
            var issue = engine.Check(p).Single();
            var snippet = ContextSnippet.Create(p, issue);
            Assert.Equal("Pêşî gotin, paşê xwes e", snippet.Text);
            Assert.Equal("xwes", snippet.Text.Substring(snippet.WordStart, snippet.WordLength));

            var lengthy = ContextSnippet.Create(p, issue, 10);
            Assert.StartsWith("…", lengthy.Text);
            Assert.Equal("xwes", lengthy.Text.Substring(lengthy.WordStart, lengthy.WordLength));
        }
    }
}
