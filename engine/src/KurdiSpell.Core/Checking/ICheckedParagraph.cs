using KurdiSpell.Core.Text;

namespace KurdiSpell.Core.Checking
{
    /// <summary>One paragraph of a document, as the checker sees it; the add-in implements it over a Word range.</summary>
    public interface ICheckedParagraph
    {
        /// <summary>Reads the paragraph as it is now.</summary>
        ParagraphText Read();

        /// <summary>Visible text of a document range, used to confirm words in unreliable paragraphs.</summary>
        string ReadRange(TextSpan document);

        /// <summary>Replaces a document range with new text.</summary>
        void Replace(TextSpan document, string text);

        /// <summary>True if the range lies inside the part being checked, e.g. the selection.</summary>
        bool InScope(TextSpan document);
    }
}
