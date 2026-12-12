namespace KurdiSpell.Core.Sources
{
    /// <summary>The spelling rule behind a suggestion.</summary>
    public enum CorrectionRule
    {
        /// <summary>-iy- is written -îy- (aborîyê).</summary>
        Iy,
        /// <summary>Arabic mu- is written mi- (mihîm).</summary>
        Mu,
        /// <summary>A letter of another alphabet (ı).</summary>
        Letter,
        /// <summary>A non-standard form in the Weqf word list (şikl → şekil).</summary>
        Weqf,
        /// <summary>The Weqf's oblique with a vowel change (bajêr → bajarî).</summary>
        Oblique,
        /// <summary>A variant page in Wîkîferheng (tevkarî → hevkarî).</summary>
        Variant,
        /// <summary>An ending of the other gender (deverekî → devereka: dever is feminine). Text is the stem,
        /// Wrong the misspelled ending. Only explains; it has no setting.</summary>
        Gender,
    }

    /// <summary>A rule and the word or letter it names.</summary>
    public sealed class CorrectionReason
    {
        public CorrectionReason(CorrectionRule rule, string text, string wrong = "")
        {
            Rule = rule;
            Text = text;
            Wrong = wrong;
        }

        /// <summary>The non-standard word of the list that matched (eşkere, or şikl in şiklekî), or "".</summary>
        public string Wrong { get; }

        public CorrectionRule Rule { get; }

        /// <summary>The standard word (Weqf, Oblique, Variant), the letter (Letter), or "".</summary>
        public string Text { get; }
    }
}
