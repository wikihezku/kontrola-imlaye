using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace KurdiSpell.Core.Checking
{
    /// <summary>One short Kurmancî definition of a word, with its part-of-speech heading.</summary>
    public sealed class Definition
    {
        public Definition(string heading, string text)
        {
            Heading = heading;
            Text = text;
        }

        public string Heading { get; }
        public string Text { get; }
    }

    /// <summary>Short Wîkîferheng definitions (ku_wikiferheng.def: word, heading, definition per line).</summary>
    public sealed class Definitions
    {
        public const string FileName = "ku_wikiferheng.def";

        private static readonly IReadOnlyList<Definition> None = new Definition[0];
        private readonly Dictionary<string, List<Definition>> _words = new Dictionary<string, List<Definition>>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _lemmas = new Dictionary<string, string>(StringComparer.Ordinal);

        public static Definitions Empty { get; } = new Definitions();

        public static Definitions FromFile(string path)
        {
            if (!File.Exists(path))
            {
                return Empty;
            }
            using (var reader = new StreamReader(path, Encoding.UTF8))
            {
                return FromReader(reader);
            }
        }

        public static Definitions FromReader(TextReader reader)
        {
            var result = new Definitions();
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }
                var parts = line.Split('\t');
                if (parts.Length != 3)
                {
                    continue;
                }
                // "form = lemma": the page of an inflected form names its lemma (bajarî = bajar).
                if (parts[1] == "=")
                {
                    result._lemmas[parts[0]] = parts[2];
                    continue;
                }
                if (!result._words.TryGetValue(parts[0], out var list))
                {
                    result._words[parts[0]] = list = new List<Definition>();
                }
                list.Add(new Definition(parts[1], parts[2]));
            }
            return result;
        }

        public int Count => _words.Count;

        /// <summary>
        /// What the pane shows for a word: first, if it is an inflected form, its base word and the base's
        /// definitions (bajarî: Formeke bajar); then the word's own definitions, if it has a page (bajarî: city dweller).
        /// The base is the lemma the form's Wîkîferheng page names, else the dictionary root the word starts
        /// with (kitêbê: kitêb); a prefixed verb (bibîne, root bîn) gets no base rather than a homonym's.
        /// </summary>
        public IReadOnlyList<Meaning> Explain(string word, Func<string, string?>? root = null)
        {
            var result = new List<Meaning>();
            var own = Own(word);
            var form = BaseOf(word, root);
            if (form != null)
            {
                result.Add(new Meaning(form, _words[form]));
            }
            if (own != null)
            {
                result.Add(new Meaning(null, own));
            }
            return result;
        }

        /// <summary>Definitions of the word itself, or of its lowercase form.</summary>
        public IReadOnlyList<Definition> Lookup(string word)
        {
            return Own(word) ?? None;
        }


        private List<Definition>? Own(string word)
        {
            foreach (var form in Forms(word))
            {
                if (_words.TryGetValue(form, out var list))
                {
                    return list;
                }
            }
            return null;
        }

        private string? BaseOf(string word, Func<string, string?>? root)
        {
            foreach (var form in Forms(word))
            {
                if (_lemmas.TryGetValue(form, out var lemma) && _words.ContainsKey(lemma))
                {
                    return lemma;
                }
            }
            foreach (var form in Forms(word))
            {
                var stem = root?.Invoke(form);
                if (!string.IsNullOrEmpty(stem) && stem != form && form.StartsWith(stem, StringComparison.Ordinal)
                    && _words.ContainsKey(stem!))
                {
                    return stem;
                }
            }
            return null;
        }

        private static IEnumerable<string> Forms(string word)
        {
            var lower = WordCase.IsAllCaps(word) ? word.ToLowerInvariant() : WordCase.LowerFirst(word);
            yield return word;
            if (lower != word)
            {
                yield return lower;
            }
        }
    }

    /// <summary>Definitions shown together: of the word itself (FormOf null) or of the word it is a form of.</summary>
    public sealed class Meaning
    {
        public Meaning(string? formOf, IReadOnlyList<Definition> definitions)
        {
            FormOf = formOf;
            Definitions = definitions;
        }

        public string? FormOf { get; }
        public IReadOnlyList<Definition> Definitions { get; }
    }
}