namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the PandocPreprocessor unit: Pandoc list markers in, ordinary markers of the same width and a style table
///     out.
/// </summary>
public class PandocPreprocessorTests
{
    /// <summary>
    ///     Proves that every Pandoc marker is rewritten to a digit marker of the same width, with the text in the same place.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_FancyListMarkers_AreRewrittenToSameWidthDigits()
    {
        // Arrange: one list of each marker style, each after a blank line
        const string text = "(a) one\n(b) two\n\na) one\nb) two\n\na. one\nb. two\n\n#. one\n#. two\n\n(1) one\n(2) two\n\n(iv) one\n(v) two\n";

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert: markers are digits of the same width (adjacent lists alternate the delimiter so that Markdig keeps them apart)
        Assert.Equal("1)  one\n1)  two\n\n1. one\n1. two\n\n1) one\n1) two\n\n1. one\n1. two\n\n1)  one\n1)  two\n\n1.   one\n1.  two\n", result.Text);
        Assert.Equal(text.Length, result.Text.Length);
        Assert.Equal(text.Count(c => c == '\n'), result.Text.Count(c => c == '\n'));
    }

    /// <summary>
    ///     Proves the style, start, and delimiter that are recorded for each family and delimiter. A marker that could start a
    ///     sentence is a list only with a second item of the next value, so every case has two items.
    /// </summary>
    /// <param name="text">The source text.</param>
    /// <param name="numbering">The expected numbering.</param>
    /// <param name="delimiter">The expected delimiter.</param>
    /// <param name="start">The expected start.</param>
    [Theory]
    [InlineData("(a) x\n(b) y\n", "LowerAlpha", "TwoParens", 1)]
    [InlineData("c) x\nd) y\n", "LowerAlpha", "OneParen", 3)]
    [InlineData("b. x\nc. y\n", "LowerAlpha", "Period", 2)]
    [InlineData("(C) x\n(D) y\n", "UpperAlpha", "TwoParens", 3)]
    [InlineData("C)  x\nD)  y\n", "UpperAlpha", "OneParen", 3)]
    [InlineData("D.  x\nE.  y\n", "UpperAlpha", "Period", 4)]
    [InlineData("(iv) x\n(v) y\n", "LowerRoman", "TwoParens", 4)]
    [InlineData("i. x\nii. y\n", "LowerRoman", "Period", 1)]
    [InlineData("xii) x\nxiii) y\n", "LowerRoman", "OneParen", 12)]
    [InlineData("(IV) x\n(V) y\n", "UpperRoman", "TwoParens", 4)]
    [InlineData("I.  x\nII.  y\n", "UpperRoman", "Period", 1)]
    [InlineData("(3) x\n(4) y\n", "Decimal", "TwoParens", 3)]
    [InlineData("#. x\n", "Decimal", "Period", 1)]
    [InlineData("#) x\n", "Decimal", "OneParen", 1)]
    public void PandocPreprocessor_Run_Marker_StyleStartAndDelimiter(string text, string numbering, string delimiter, int start)
    {
        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert: the list on line 1 has the style that the marker says
        var style = Assert.Single(result.Lists);
        Assert.Equal(1, style.Key);
        Assert.Equal(new PandocListStyle(Enum.Parse<ListNumbering>(numbering), Enum.Parse<ListDelimiter>(delimiter), start), style.Value);
    }

    /// <summary>
    ///     Proves that a first item needs a blank line (or the start of the text) before it.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_FirstItemWithoutBlankLine_IsNotAList()
    {
        // Arrange: text that goes straight on into a marker
        const string text = "Some words\n(a) are here\n(b) and here\n";

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert: nothing changed
        Assert.Same(text, result.Text);
        Assert.Empty(result.Lists);
    }

    /// <summary>
    ///     Proves that an initial with a period and one space ("B. Russell") is not a list, that the same with two spaces is a
    ///     list only with a second item (a solitary one stays a sentence), and that the second item makes it a list.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_UpperCaseLetterWithOneSpace_IsNotAList()
    {
        // Arrange: a name, the same with two spaces, and two items with two spaces
        const string name = "B. Russell wrote it\n";
        const string twoSpaces = "B.  Russell wrote it\n";
        const string list = "B.  Russell wrote it\nC.  Next line\n";

        // Act / Assert: one space keeps the text, two spaces alone keep the text, two items make a list
        Assert.Empty(PandocPreprocessor.Run(name).Lists);
        Assert.Same(twoSpaces, PandocPreprocessor.Run(twoSpaces).Text);
        Assert.Empty(PandocPreprocessor.Run(twoSpaces).Lists);
        Assert.Single(PandocPreprocessor.Run(list).Lists);
    }

    /// <summary>
    ///     Proves that a lone i is a roman numeral and any other lone letter is a letter.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_LoneI_IsRoman_LoneCIsAlpha()
    {
        // Act
        var roman = PandocPreprocessor.Run("i) one\nii) two\nv) five\n").Lists[1];
        var alpha = PandocPreprocessor.Run("c) one\nd) two\n").Lists[1];
        var mixed = PandocPreprocessor.Run("h) one\ni) two\nj) three\n");

        // Assert: roman list takes v as a numeral; alpha takes i as a letter
        Assert.Equal(ListNumbering.LowerRoman, roman.Numbering);
        Assert.Equal(ListNumbering.LowerAlpha, alpha.Numbering);
        Assert.Equal("1) one\n1) two\n1) three\n", mixed.Text);
        Assert.Single(mixed.Lists);
    }

    /// <summary>
    ///     Proves that a list under an item is recognized, with the style of its first item.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_NestedFancyList_UnderListItem_IsRecognized()
    {
        // Arrange: a bullet with a nested list directly under it and one after a blank line, and a deeper indented one
        const string text = "- top\n  (a) nested\n  (b) nested two\n\n- next\n\n    (i) deeper\n    (ii) deeper two\n";

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert: both lists are rewritten, the second (indented four) because it is inside an item
        Assert.Equal("- top\n  1)  nested\n  1)  nested two\n\n- next\n\n    1)  deeper\n    1)   deeper two\n", result.Text);
        Assert.Equal([2, 7], result.Lists.Keys.Order());
    }

    /// <summary>
    ///     Proves that fences, front matter, comments, and indented code are left as they are.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_IndentedCode_FenceFrontMatterAndComment_AreNotTouched()
    {
        // Arrange: a marker inside each region that hides it
        const string text = "---\ntitle: (a) x\n(b) y\n---\n\n```text\n(a) in fence\n```\n\n~~~\n\n(a) in tilde fence\n~~~\n\n<!--\n\n(a) in comment\n-->\n\n    (a) indented code\n";

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert
        Assert.Same(text, result.Text);
        Assert.Empty(result.Lists);
    }

    /// <summary>
    ///     Proves that text after a fence and a comment is read again.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_AfterFenceAndComment_ListIsRecognized()
    {
        // Arrange
        const string text = "```\n(a) code\n```\n\n<!-- note -->\n\n(a) first\n(b) second\n";

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert: only the list after them
        Assert.Equal("```\n(a) code\n```\n\n<!-- note -->\n\n1)  first\n1)  second\n", result.Text);
        Assert.Equal([7], result.Lists.Keys);
    }

    /// <summary>
    ///     Proves that lists of the ordinary kind are left alone.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_PlainDecimalLists_AreUntouched()
    {
        // Arrange: ordinary lists with both delimiters, bullets, and text with periods and parentheses
        const string text = "1. one\n2. two\n\n1) one\n2) two\n\n- a\n- b\n\nSee (a) and b) and c. here.\n";

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert
        Assert.Same(text, result.Text);
        Assert.Empty(result.Lists);
    }

    /// <summary>
    ///     Proves that the automatic number continues an ordinary list.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_HashAfterPlainItem_ContinuesTheList()
    {
        // Arrange
        const string text = "1. one\n#. two\n#. three\n";

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert: the hash markers become numbers, and no style is recorded (the list is an ordinary one)
        Assert.Equal("1. one\n1. two\n1. three\n", result.Text);
        Assert.Empty(result.Lists);
    }

    /// <summary>
    ///     Proves that lines, columns, and line breaks (also carriage returns) stay where they are.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_LineAndColumnCounts_AreUnchanged()
    {
        // Arrange: Windows line breaks and tabs
        const string text = "# Title\r\n\r\n(a)\tone\r\n(b)  two\r\n\r\ntext\r\n\r\n  (i) three\r\n  (ii) four\r\n";

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert: same length, same line breaks
        Assert.Equal(text.Length, result.Text.Length);
        Assert.Equal(text.Where(c => c is '\r' or '\n' or '\t'), result.Text.Where(c => c is '\r' or '\n' or '\t'));
        Assert.Equal([3, 8], result.Lists.Keys.Order());
    }

    /// <summary>
    ///     Proves that a list in a block quotation is not rewritten (a documented limit).
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_BlockQuote_IsNotTouched()
    {
        // Arrange
        const string text = "> (a) one\n> (b) two\n";

        // Act / Assert
        Assert.Same(text, PandocPreprocessor.Run(text).Text);
    }

    /// <summary>
    ///     Proves that a different delimiter or family ends the list and a new one starts after a blank line.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_DifferentMarkerKind_StartsAnotherList()
    {
        // Arrange: an alphabetic list, then a decimal one after a blank line
        const string text = "a. one\nb. two\n\n(1) three\n(2) four\n";

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert: two lists with their own styles
        Assert.Equal(ListNumbering.LowerAlpha, result.Lists[1].Numbering);
        Assert.Equal(ListNumbering.Decimal, result.Lists[4].Numbering);
    }

    /// <summary>
    ///     Proves that a null text is rejected and an empty text comes back unchanged.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_NullAndEmpty_ThrowAndPassThrough()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => PandocPreprocessor.Run(null!));
        Assert.Equal(string.Empty, PandocPreprocessor.Run(string.Empty).Text);
    }

    /// <summary>
    ///     Proves that the same input gives the same output.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_SameInput_SameOutput()
    {
        // Arrange
        const string text = "(a) one\n  (i) nested\n(b) two\n";

        // Act
        var first = PandocPreprocessor.Run(text);
        var second = PandocPreprocessor.Run(text);

        // Assert
        Assert.Equal(first.Text, second.Text);
        Assert.Equal(first.Lists, second.Lists);
    }

    /// <summary>
    ///     Proves that roman numerals are read in the usual form only.
    /// </summary>
    /// <param name="text">The letters.</param>
    /// <param name="valid">Whether they are a numeral.</param>
    /// <param name="value">The expected value.</param>
    [Theory]
    [InlineData("iv", true, 4)]
    [InlineData("XIV", true, 14)]
    [InlineData("mcmxciv", true, 1994)]
    [InlineData("iiii", false, 0)]
    [InlineData("vx", false, 0)]
    [InlineData("abc", false, 0)]
    [InlineData("", false, 0)]
    public void PandocPreprocessor_TryReadRoman_Letters_ValueOrNothing(string text, bool valid, int value)
    {
        // Act
        var result = PandocPreprocessor.TryReadRoman(text, out var actual);

        // Assert
        Assert.Equal(valid, result);
        if (valid)
        {
            Assert.Equal(value, actual);
        }
    }

    /// <summary>
    ///     Proves that text that merely looks like a marker is not one.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("e.g. something\n")]
    [InlineData("i.e. something\n")]
    [InlineData("(abc) something\n")]
    [InlineData("(a)something\n")]
    [InlineData("a.b\n")]
    [InlineData("(0) zero\n")]
    [InlineData("Hello world.\n")]
    [InlineData("#hashtag. text\n")]
    public void PandocPreprocessor_Run_LooksLikeMarkerButIsNot_IsUntouched(string text)
    {
        // Act / Assert
        var result = PandocPreprocessor.Run(text);
        Assert.Same(text, result.Text);
        Assert.Empty(result.Lists);
    }

    /// <summary>
    ///     Proves that a paragraph that starts with a marker that could start a sentence (<c>(a) is a sentence.</c>) is never a
    ///     list on its own: at the start of the source, after a blank line, after a heading, and in the middle of a document the
    ///     text comes back unchanged, with no style recorded and nothing reported.
    /// </summary>
    /// <param name="sentence">The paragraph.</param>
    [Theory]
    [InlineData("(a) is a sentence.")]
    [InlineData("(1) is a sentence.")]
    [InlineData("a) is a sentence.")]
    [InlineData("A.  is a sentence.")]
    [InlineData("i. is a sentence.")]
    [InlineData("I.  is a sentence.")]
    [InlineData("(i) is a sentence.")]
    [InlineData("(iv) is a sentence.")]
    [InlineData("J.  Smith wrote it.")]
    [InlineData("J. Smith wrote it.")]
    public void PandocPreprocessor_Run_SolitaryMarkerParagraph_IsNeverAList(string sentence)
    {
        // Arrange: at the start, after a blank line, straight under a heading, and between two paragraphs
        string[] texts =
        [
            sentence + "\n",
            "Intro.\n\n" + sentence + "\n",
            "# Heading\n" + sentence + "\n",
            "Intro.\n\n" + sentence + "\nIt goes on.\n\nOutro.\n"
        ];

        // Act / Assert: the text is the text that was written
        foreach (var text in texts)
        {
            var result = PandocPreprocessor.Run(text);
            Assert.Same(text, result.Text);
            Assert.Empty(result.Lists);
            Assert.Empty(result.Problems);
        }
    }

    /// <summary>
    ///     Proves that the automatic marker, which is never the start of a sentence, is a list on its own.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_SolitaryAutomaticMarker_IsAList()
    {
        // Act
        var result = PandocPreprocessor.Run("Intro.\n\n#. only item\n");

        // Assert
        Assert.Equal("Intro.\n\n1. only item\n", result.Text);
        Assert.Equal([3], result.Lists.Keys);
    }

    /// <summary>
    ///     Proves that the second item of the same kind, with the next value at the same indent, makes the first one a list too,
    ///     whatever comes between the two (the lines of the item, a blank line), and that every item is rewritten.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_SecondItemWithTheNextValue_MakesAList()
    {
        // Arrange: a list of three with lines in the first item and a blank line before the third
        const string text = "Intro.\n\n(a) is a sentence\n    that goes on.\n(b) two\n\n(c) three\n";

        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert: all three markers are rewritten (the list is one list recorded under its first line)
        Assert.Equal("Intro.\n\n1)  is a sentence\n    that goes on.\n1)  two\n\n1)  three\n", result.Text);
        Assert.Equal([3], result.Lists.Keys);
    }

    /// <summary>
    ///     Proves that a second marker that is not the next item of the first (another value, another delimiter, another family,
    ///     or another indent) does not make a list of either.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("(a) one\n(c) three\n")]
    [InlineData("(a) one\na) two\n")]
    [InlineData("(a) one\n(1) two\n")]
    [InlineData("(a) one\n  (b) two\n")]
    [InlineData("i. one\nj. two\n")]
    public void PandocPreprocessor_Run_SecondMarkerThatIsNotTheNextItem_IsNotAList(string text)
    {
        // Act
        var result = PandocPreprocessor.Run(text);

        // Assert: nothing is rewritten, recorded, or reported
        Assert.Same(text, result.Text);
        Assert.Empty(result.Lists);
        Assert.Empty(result.Problems);
        Assert.Empty(result.Tables);
    }

    /// <summary>
    ///     Proves that a list inside an item that is only text is text too (the work of a list that is never confirmed is
    ///     dropped with it), and that it is rewritten once the list around it is confirmed.
    /// </summary>
    [Fact]
    public void PandocPreprocessor_Run_ListInsideATentativeItem_FollowsTheList()
    {
        // Arrange: the same nested two-item list in a sentence and in a list of two
        const string sentence = "(a) outer\n\n    (i) inner\n    (ii) inner two\n";
        const string list = "(a) outer\n\n    (i) inner\n    (ii) inner two\n(b) outer two\n";

        // Act
        var kept = PandocPreprocessor.Run(sentence);
        var rewritten = PandocPreprocessor.Run(list);

        // Assert
        Assert.Same(sentence, kept.Text);
        Assert.Empty(kept.Lists);
        Assert.Equal("1)  outer\n\n    1)  inner\n    1)   inner two\n1)  outer two\n", rewritten.Text);
        Assert.Equal([1, 3], rewritten.Lists.Keys.Order());
    }
}
