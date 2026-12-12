using System;
using System.IO;
using System.Text;
using KurdiSpell.Core.Checking;
using KurdiSpell.Core.Text;
using Xunit;

namespace KurdiSpell.Core.Tests
{
    public sealed class CheckingTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "kurdispell-" + Guid.NewGuid());

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, true);
            }
        }

        [Fact]
        public void UserDictionaryFollowsHunspellCase()
        {
            var dict = new UserDictionary(Path.Combine(_dir, "ferhenga-min.txt"));
            dict.Add("sêvok");
            dict.Add("Amedê");
            Assert.True(dict.Contains("sêvok"));
            Assert.True(dict.Contains("Sêvok"));
            Assert.True(dict.Contains("SÊVOK"));
            Assert.False(dict.Contains("sÊvok"));
            Assert.True(dict.Contains("AMEDÊ"));
            Assert.False(dict.Contains("amedê"));
        }

        [Fact]
        public void UserDictionaryIsUtf8OneWordPerLine()
        {
            var path = Path.Combine(_dir, "ferhenga-min.txt");
            Directory.CreateDirectory(_dir);
            File.WriteAllText(path, "﻿şêr\r\n\r\n  gul  \nbê’hal", new UTF8Encoding(true));
            var dict = new UserDictionary(path);
            Assert.True(dict.Contains("şêr"));
            Assert.True(dict.Contains("gul"));
            Assert.True(dict.Contains("bê'hal"));
            dict.Add("xanî");
            Assert.Equal(new[] { "", "  gul  ", "bê’hal", "xanî" }, File.ReadAllLines(path, Encoding.UTF8)[1..]);
            Assert.Equal(4, new UserDictionary(path).Words.Count);
        }

        [Fact]
        public void IgnoreListRoundTripsThroughXml()
        {
            var list = new IgnoreList();
            list.Add("Xwes");
            list.Add("a<b&c");
            Assert.True(list.IsDirty);
            var xml = list.ToXml();
            Assert.Contains(IgnoreList.Namespace, xml);
            var back = IgnoreList.FromXml(xml);
            Assert.True(back.Contains("Xwes"));
            Assert.True(back.Contains("a<b&c"));
            Assert.False(back.Contains("xwes"));
            Assert.False(back.IsDirty);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("<not xml")]
        [InlineData("<other xmlns=\"urn:x\"><w>a</w></other>")]
        public void BadIgnoreXmlGivesEmptyList(string? xml)
        {
            Assert.Empty(IgnoreList.FromXml(xml).Words);
        }

        [Fact]
        public void SettingsRoundTripAndDefault()
        {
            var path = Path.Combine(_dir, "settings.ini");
            var defaults = SpellSettings.Load(path);
            Assert.Equal("wikiferheng", defaults.SourceId);
            Assert.True(defaults.IgnoreAllCaps);
            Assert.True(defaults.IgnoreWordsWithDigits);

            new SpellSettings { SourceId = "mezopotamya", IgnoreAllCaps = false }.Save(path);
            var loaded = SpellSettings.Load(path);
            Assert.Equal("mezopotamya", loaded.SourceId);
            Assert.False(loaded.IgnoreAllCaps);
            Assert.True(loaded.IgnoreWordsWithDigits);
        }

        [Fact]
        public void ASkippedPlaceStaysSkippedButTheSameWordElsewhereIsMarked()
        {
            var engine = new SpellingEngine(TestData.Wikiferheng, new SpellSettings());
            var list = new IgnoreList();
            var raw = "ez xwes im û tu xwes î";
            var issues = engine.Check(ParagraphText.Create(raw, 0, raw.Length), list);
            var first = System.Linq.Enumerable.First(issues);
            list.AddPlace(IgnoreList.PlaceOf(raw, first.TextStart, first.TextLength));
            var left = System.Linq.Enumerable.ToList(engine.Check(ParagraphText.Create(raw, 0, raw.Length), list));
            Assert.Equal(new[] { raw.LastIndexOf("xwes", StringComparison.Ordinal) }, left.ConvertAll(i => i.TextStart));
            // The words around it changed: the place is checked again.
            var edited = "ez xwes bûm û tu xwes î";
            Assert.Equal(2, System.Linq.Enumerable.Count(engine.Check(ParagraphText.Create(edited, 0, edited.Length), list)));
            // An edit further away keeps the skip.
            var further = "Belê, ez xwes im û tu xwes î";
            Assert.Single(engine.Check(ParagraphText.Create(further, 0, further.Length), list));
        }

        [Fact]
        public void SkippedPlacesRoundTripThroughXmlAndMerge()
        {
            var list = new IgnoreList();
            list.Add("meriv");
            list.AddPlace(IgnoreList.PlaceOf("asman gihîştine hevûdu, meriv, heywan", 24, 5));
            var back = IgnoreList.FromXml(list.ToXml());
            Assert.True(back.IsSkippedAt("asman gihîştine hevûdu, meriv, heywan", 24, 5));
            var other = new IgnoreList();
            other.MergeFrom(back);
            Assert.False(other.IsDirty);
            Assert.True(other.Contains("meriv"));
            Assert.True(other.IsSkippedAt("hevûdu meriv heywan", 7, 5));
        }

        [Fact]
        public void SessionWalksAParagraph()
        {
            var engine = new SpellingEngine(TestData.Wikiferheng, new SpellSettings(),
                new UserDictionary(Path.Combine(_dir, "u.txt")));
            var session = new CheckSession(engine, new IgnoreList());
            var raw = "xwes û kurdi û xwes û qelandoşka";
            var p = ParagraphText.Create(raw, 0, raw.Length);

            var first = session.NextIssue(p)!;
            Assert.Equal("xwes", first.Word);
            session.ChangeAllTo("xwes", "xweş");

            // Replace in the text, as the add-in would in the document, and read the paragraph again.
            raw = "xweş" + raw.Substring(4);
            p = ParagraphText.Create(raw, 0, raw.Length);
            var second = session.NextIssue(p, CheckSession.ContinueAfter(first, "xweş"))!;
            Assert.Equal("kurdi", second.Word);
            session.IgnoreAll("kurdi");

            var third = session.NextIssue(p, CheckSession.ContinueAfter(second))!;
            Assert.Equal("xwes", third.Word);
            Assert.Equal("xweş", session.AutoReplacement(third.Word));

            var fourth = session.NextIssue(p, CheckSession.ContinueAfter(third))!;
            Assert.Equal("qelandoşka", fourth.Word);
            session.AddToDictionary("qelandoşka");
            Assert.Null(session.NextIssue(p, CheckSession.ContinueAfter(fourth)));
            Assert.Equal("xwes", session.NextIssue(p, 7)!.Word);
            Assert.True(session.IgnoreList.IsDirty);
        }
    }
}
