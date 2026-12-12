using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace KurdiSpell.Core.Checking
{
    /// <summary>What the user chose to skip in one document, stored in the document's custom XML part:
    /// words skipped everywhere (Hemûyan derbas bike) and single places skipped once (Derbas bike).</summary>
    /// <remarks>A place is the skipped text with the word before and after it in its paragraph, so it survives edits
    /// elsewhere and is checked again when the words around it change.</remarks>
    public sealed class IgnoreList
    {
        public const string Namespace = "urn:kurdispell:ignore:1";
        private static readonly XNamespace Ns = Namespace;

        private readonly HashSet<string> _words = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _places = new HashSet<string>(StringComparer.Ordinal);
        private const char Separator = '\u001F';

        public IReadOnlyCollection<string> Words => _words;

        /// <summary>True once a word was added since load; the add-in then writes the XML part.</summary>
        public bool IsDirty { get; private set; }

        public bool Contains(string word) => _words.Contains(word);

        public void Add(string word)
        {
            if (_words.Add(word))
            {
                IsDirty = true;
            }
        }

        public void MarkSaved() => IsDirty = false;

        /// <summary>The place of a skipped issue: its text with the word before and after it in the paragraph.</summary>
        public static string PlaceOf(string paragraph, int start, int length) =>
            WordBefore(paragraph, start) + Separator + paragraph.Substring(start, length) + Separator + WordAfter(paragraph, start + length);

        /// <summary>Derbas bike: skip this one place from now on.</summary>
        public void AddPlace(string place)
        {
            if (_places.Add(place))
            {
                IsDirty = true;
            }
        }

        public bool HasPlaces => _places.Count > 0;

        public bool IsSkippedAt(string paragraph, int start, int length) =>
            _places.Count > 0 && _places.Contains(PlaceOf(paragraph, start, length));

        /// <summary>Adds what another copy of the list holds (the one in the document), without marking a change.</summary>
        public void MergeFrom(IgnoreList other)
        {
            _words.UnionWith(other._words);
            _places.UnionWith(other._places);
        }

        private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '\'' || c == '’';

        private static string WordBefore(string text, int index)
        {
            var end = index;
            while (end > 0 && !IsWordChar(text[end - 1]))
            {
                end--;
            }
            var start = end;
            while (start > 0 && IsWordChar(text[start - 1]))
            {
                start--;
            }
            return text.Substring(start, end - start);
        }

        private static string WordAfter(string text, int index)
        {
            var start = index;
            while (start < text.Length && !IsWordChar(text[start]))
            {
                start++;
            }
            var end = start;
            while (end < text.Length && IsWordChar(text[end]))
            {
                end++;
            }
            return text.Substring(start, end - start);
        }

        public string ToXml()
        {
            var root = new XElement(Ns + "ignore",
                _words.OrderBy(w => w, StringComparer.Ordinal).Select(w => new XElement(Ns + "w", w)),
                _places.OrderBy(p => p, StringComparer.Ordinal).Select(p =>
                {
                    var parts = p.Split(Separator);
                    return new XElement(Ns + "p", new XAttribute("before", parts[0]), new XAttribute("text", parts[1]),
                                        new XAttribute("after", parts[2]));
                }));
            return root.ToString(SaveOptions.DisableFormatting);
        }

        /// <summary>Reads the XML part; malformed XML gives an empty list.</summary>
        public static IgnoreList FromXml(string? xml)
        {
            var list = new IgnoreList();
            if (string.IsNullOrWhiteSpace(xml))
            {
                return list;
            }
            try
            {
                var root = XDocument.Parse(xml).Root;
                if (root != null && root.Name == Ns + "ignore")
                {
                    foreach (var w in root.Elements(Ns + "w"))
                    {
                        if (w.Value.Length > 0)
                        {
                            list._words.Add(w.Value);
                        }
                    }
                    foreach (var p in root.Elements(Ns + "p"))
                    {
                        var text = (string?)p.Attribute("text");
                        if (!string.IsNullOrEmpty(text))
                        {
                            list._places.Add((string?)p.Attribute("before") + Separator + text + Separator + (string?)p.Attribute("after"));
                        }
                    }
                }
            }
            catch (System.Xml.XmlException)
            {
            }
            return list;
        }
    }
}
