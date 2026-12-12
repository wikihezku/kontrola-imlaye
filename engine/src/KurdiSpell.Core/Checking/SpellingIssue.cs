using System.Collections.Generic;
using KurdiSpell.Core.Text;

namespace KurdiSpell.Core.Checking
{
    /// <summary>An unknown word in a paragraph.</summary>
    public sealed class SpellingIssue
    {
        public SpellingIssue(Token token, TextSpan document, bool isReliable)
        {
            Token = token;
            Document = document;
            IsReliable = isReliable;
        }

        /// <summary>A breach of a writing rule, with the fixes to offer; Token holds the text it covers.</summary>
        public SpellingIssue(Token token, TextSpan document, bool isReliable, StyleRule rule, IReadOnlyList<string> fixes)
            : this(token, document, isReliable)
        {
            Rule = rule;
            Fixes = fixes;
        }

        /// <summary>The writing rule broken, or null for an unknown word.</summary>
        public StyleRule? Rule { get; }

        /// <summary>Fixes for a rule issue, best first; empty for unknown words, whose suggestions come from the engine.</summary>
        public IReadOnlyList<string> Fixes { get; } = System.Array.Empty<string>();

        public Token Token { get; }

        public string Word => Token.Word;

        /// <summary>Index in the paragraph text.</summary>
        public int TextStart => Token.Start;

        public int TextLength => Token.Length;

        /// <summary>Range to select in the document.</summary>
        public TextSpan Document { get; }

        /// <summary>False if the caller must confirm that the document range still holds the word.</summary>
        public bool IsReliable { get; }

        public override string ToString() => $"{Word} {Document}";
    }
}
