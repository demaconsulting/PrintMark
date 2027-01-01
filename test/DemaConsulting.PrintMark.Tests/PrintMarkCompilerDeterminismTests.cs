using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the Compiler unit that concern the values that a host fixes to make a file reproducible: the
///     modification date and the document identifier (<see cref="CompileOptions.ModificationDate"/> and
///     <see cref="CompileOptions.DocumentId"/>), the validation of the identifier, and that a project compilation carries
///     them.
/// </summary>
public class PrintMarkCompilerDeterminismTests
{
    /// <summary>
    ///     A document with some content, so that its file differs from the file of another text.
    /// </summary>
    private const string Markdown = "# Title\n\nSome **bold** text.\n";

    /// <summary>
    ///     An identifier of 32 hexadecimal digits.
    /// </summary>
    private const string Id = "0123456789ABCDEF0123456789ABCDEF";

    /// <summary>
    ///     A creation date with an offset, so that a test can tell the offset is kept.
    /// </summary>
    private static readonly DateTimeOffset Created = new(2026, 3, 1, 12, 0, 0, TimeSpan.FromHours(1));

    /// <summary>
    ///     A modification date that differs from <see cref="Created"/>.
    /// </summary>
    private static readonly DateTimeOffset Modified = new(2026, 3, 2, 8, 30, 15, TimeSpan.FromHours(-5));

    private static byte[] Compile(string markdown, CompileOptions options) =>
        new PrintMarkCompiler(options).Compile([new MarkdownSource("doc.md", markdown)], out _);

    /// <summary>
    ///     Reads the two parts of the file identifier from the trailer of a file, as upper-case hexadecimal text.
    /// </summary>
    private static (string Permanent, string Changing) ReadId(byte[] bytes)
    {
        using var document = PdfDocument.Open(bytes);
        var id = Assert.IsType<PdfArray>(document.Trailer[new PdfName("ID")]);
        Assert.Equal(2, id.Count);
        return (Convert.ToHexString(Assert.IsType<PdfString>(id[0]).Bytes.Span), Convert.ToHexString(Assert.IsType<PdfString>(id[1]).Bytes.Span));
    }

    /// <summary>
    ///     Proves that a modification date that differs from the creation date reaches the information dictionary and the
    ///     XMP metadata with its own value and offset, and leaves the creation date alone.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ModificationDate_IsWrittenToInfoAndXmp()
    {
        // Act
        var bytes = Compile(Markdown, new CompileOptions { CreationDate = Created, ModificationDate = Modified });

        // Assert
        using var pdf = PdfDocument.Open(bytes);
        Assert.Equal(Created, pdf.Info.CreationDate);
        Assert.Equal(Modified, pdf.Info.ModificationDate);
        var xmp = pdf.GetXmpInfo();
        Assert.NotNull(xmp);
        Assert.Equal(Created, xmp.CreationDate);
        Assert.Equal(Modified, xmp.ModificationDate);
    }

    /// <summary>
    ///     Proves that without a modification date the creation date is also the modification date, and that a
    ///     modification date without a creation date is written alone, in both places.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ModificationDate_DefaultsToCreationAndCanStandAlone()
    {
        // Act
        var byDefault = Compile(Markdown, new CompileOptions { CreationDate = Created });
        var alone = Compile(Markdown, new CompileOptions { ModificationDate = Modified });

        // Assert: the default follows the creation date
        using var dated = PdfDocument.Open(byDefault);
        Assert.Equal(Created, dated.Info.ModificationDate);
        Assert.Equal(Created, dated.GetXmpInfo()?.ModificationDate);

        // Assert: alone, there is no creation date and the modification date is still written
        using var standing = PdfDocument.Open(alone);
        Assert.Null(standing.Info.CreationDate);
        Assert.Equal(Modified, standing.Info.ModificationDate);
        Assert.Null(standing.GetXmpInfo()?.CreationDate);
        Assert.Equal(Modified, standing.GetXmpInfo()?.ModificationDate);
    }

    /// <summary>
    ///     Proves that the modification date is whole seconds, and that with PDF/A (whose checker requires the information
    ///     dictionary and the XMP metadata to agree) the file with both fixed dates and an identifier has no finding.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_PdfAWithBothDatesAndId_HasNoPdfAFinding()
    {
        // Arrange: a modification date with a fraction of a second
        var fractional = Modified.AddMilliseconds(789);

        // Act
        var bytes = Compile(Markdown, new CompileOptions
        {
            PdfA = PdfALevel.A3b,
            CreationDate = Created,
            ModificationDate = fractional,
            DocumentId = Id
        });

        // Assert
        using var pdf = PdfDocument.Open(bytes);
        Assert.Empty(PdfAChecker.Check(pdf));
        Assert.Equal(Modified, pdf.Info.ModificationDate);
        Assert.Equal(Modified, pdf.GetXmpInfo()?.ModificationDate);
    }

    /// <summary>
    ///     Proves that a document identifier sets the permanent (first) part of the file identifier, in either case,
    ///     and that the second part is still derived from the content: the same for the same content, another for other
    ///     content.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_DocumentId_SetsThePermanentPartAndLeavesTheChangingPart()
    {
        // Arrange
        var options = new CompileOptions { DocumentId = Id, CompressStreams = false };

        // Act
        var first = ReadId(Compile(Markdown, options));
        var again = ReadId(Compile(Markdown, options));
        var other = ReadId(Compile(Markdown + "\nMore.\n", options));
        var lower = ReadId(Compile(Markdown, new CompileOptions { DocumentId = Id.ToLowerInvariant(), CompressStreams = false }));

        // Assert
        Assert.Equal(Id, first.Permanent);
        Assert.Equal(first, again);
        Assert.Equal(Id, other.Permanent);
        Assert.NotEqual(first.Changing, other.Changing);
        Assert.Equal(first, lower);
        Assert.NotEqual(new string('0', 32), first.Changing);
    }

    /// <summary>
    ///     Proves that without a document identifier both parts come from the content (the same content has the same
    ///     identifier, other content has another), that the identifier is not the one that a caller would set, and that
    ///     setting the identifier changes only the first part.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_NoDocumentId_IsDerivedFromTheContent()
    {
        // Arrange
        var options = new CompileOptions { CompressStreams = false };

        // Act
        var first = ReadId(Compile(Markdown, options));
        var again = ReadId(Compile(Markdown, options));
        var other = ReadId(Compile(Markdown + "\nMore.\n", options));
        var set = ReadId(Compile(Markdown, new CompileOptions { DocumentId = Id, CompressStreams = false }));

        // Assert
        Assert.Equal(first, again);
        Assert.NotEqual(first, other);
        Assert.NotEqual(Id, first.Permanent);
        Assert.Equal(first.Changing, set.Changing);
        Assert.NotEqual(first.Permanent, set.Permanent);
    }

    /// <summary>
    ///     Proves that a document identifier that is not exactly 32 hexadecimal digits is rejected when the compiler is
    ///     created, with the argument name of the options, while a valid one of either case is accepted.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("0123456789ABCDEF")]
    [InlineData("0123456789ABCDEF0123456789ABCDEF0")]
    [InlineData("0123456789ABCDEF0123456789ABCDE!")]
    [InlineData("0123456789ABCDEF 123456789ABCDEF")]
    [InlineData(" 123456789ABCDEF0123456789ABCDEF")]
    public void PrintMarkCompiler_New_InvalidDocumentId_ThrowsArgumentException(string id)
    {
        // Act
        var exception = Assert.Throws<ArgumentException>(() => new PrintMarkCompiler(new CompileOptions { DocumentId = id }));

        // Assert
        Assert.Equal("options", exception.ParamName);
        Assert.Contains("32 hexadecimal digits", exception.Message, StringComparison.Ordinal);
        _ = new PrintMarkCompiler(new CompileOptions { DocumentId = Id.ToLowerInvariant() });
        _ = new PrintMarkCompiler(new CompileOptions { DocumentId = Id });
    }

    /// <summary>
    ///     Proves that a project compilation carries the modification date and the document identifier of the options of
    ///     the compiler, and that the file is the same on a second compilation.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_DatesAndDocumentId_AreWrittenAndRepeatable()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), Markdown);
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), "printmark: 1\nfiles: [a.md]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        var compiler = new PrintMarkCompiler(new CompileOptions
        {
            CreationDate = Created,
            ModificationDate = Modified,
            DocumentId = Id,
            CompressStreams = false
        });

        // Act
        var first = compiler.Compile(project, out _);
        var second = compiler.Compile(project, out _);

        // Assert
        Assert.Equal(first, second);
        using var pdf = PdfDocument.Open(first);
        Assert.Equal(Created, pdf.Info.CreationDate);
        Assert.Equal(Modified, pdf.Info.ModificationDate);
        Assert.Equal(Id, ReadId(first).Permanent);
    }
}
