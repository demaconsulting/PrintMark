using System.Globalization;
using System.Security.Cryptography;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests of the determinism that the library documents (the help card <c>project/determinism</c>): the same
///     input and options give the same bytes, whatever the culture, the folder, and the process, and an uncompressed file
///     with fixed dates and identifier has one pinned SHA-256 digest on every runtime and operating system that the tests
///     run on.
/// </summary>
public class PrintMarkLibraryDeterminismTests
{
    /// <summary>
    ///     The SHA-256 digest of the file that <see cref="PinnedOptions"/> and <see cref="PinnedMarkdown"/> compile to. The
    ///     test project targets both supported runtimes and CI runs it on Windows, Linux, and macOS, so one constant
    ///     checks that the file does not depend on the runtime or the operating system.
    /// </summary>
    /// <remarks>
    ///     A change of the output (a new PrintMark, PdfKit, Fonts, or Markdig version, or a change of the layout) changes
    ///     the digest on purpose: the failure message of the test prints the new value, which replaces this constant
    ///     when the change is intended.
    /// </remarks>
    private const string PinnedDigest = "CB1077ABF290AFAC474AD3B40D9E6EB7A0990A325A220CD1078465CD1EAB4A09";

    /// <summary>
    ///     A fixed document that is simple on purpose: headings, inline formatting, a list, a table, a highlighted code
    ///     block, and a footnote, with no diagram that depends on floating-point functions.
    /// </summary>
    private const string PinnedMarkdown =
        "# Pinned document\n\n"
        + "A paragraph with **bold**, *italic*, `code`, and a [link](https://example.com/) and a note.[^n]\n\n"
        + "## A list\n\n- first\n- second\n  - nested\n\n1. one\n2. two\n\n"
        + "## A table\n\n| Name | Value |\n| --- | ---: |\n| alpha | 1 |\n| beta | 22 |\n\n"
        + "## Code\n\n```csharp\nvar x = 1 + 2; // sum\nConsole.WriteLine(x);\n```\n\n"
        + "> A quotation.\n\n"
        + "[^n]: The footnote.\n";

    /// <summary>
    ///     The options of the pinned file: fixed dates and identifier, and no compression, which is what makes the bytes
    ///     independent of the runtime.
    /// </summary>
    private static readonly CompileOptions PinnedOptions = new()
    {
        Title = "Pinned document",
        Author = "DEMA Consulting",
        CreationDate = new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero),
        ModificationDate = new DateTimeOffset(2026, 3, 2, 8, 30, 0, TimeSpan.Zero),
        DocumentId = "0123456789ABCDEF0123456789ABCDEF",
        CompressStreams = false,

        // The producer text carries the version of the build, which is not fixed, so the pinned file sets its own
        ProducerOverride = "PrintMark determinism test"
    };

    private static byte[] CompilePinned() =>
        new PrintMarkCompiler(PinnedOptions).Compile([new MarkdownSource("pinned.md", PinnedMarkdown)], out _);

    /// <summary>
    ///     Proves that two compilations with fixed inputs give identical bytes, compressed and uncompressed, and with PDF/A
    ///     and embedded sources, which need a date.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Determinism_FixedInputs_TwoCompilesGiveIdenticalBytes()
    {
        // Arrange: the fixed document with each combination of the options that write dates and embedded files
        MarkdownSource[] sources = [new("pinned.md", PinnedMarkdown)];
        CompileOptions[] variants =
        [
            new() { CreationDate = PinnedOptions.CreationDate, ModificationDate = PinnedOptions.ModificationDate, DocumentId = PinnedOptions.DocumentId },
            new() { CreationDate = PinnedOptions.CreationDate, CompressStreams = false },
            new() { PdfA = PdfALevel.A3b, AttachSources = true, CreationDate = PinnedOptions.CreationDate, DocumentId = PinnedOptions.DocumentId },
            new() { PdfA = PdfALevel.A3u, AttachSources = true }
        ];

        foreach (var options in variants)
        {
            // Act
            var first = new PrintMarkCompiler(options).Compile(sources, out _);
            var second = new PrintMarkCompiler(options).Compile(sources, out _);

            // Assert
            Assert.Equal(first, second);
        }
    }

    /// <summary>
    ///     Proves that the file does not depend on the culture of the thread that compiles it: a culture with other
    ///     decimal separators, digits, and casing rules gives the same bytes as the invariant culture.
    /// </summary>
    [Theory]
    [InlineData("tr-TR")]
    [InlineData("de-DE")]
    [InlineData("ar-SA")]
    public void PrintMarkLibrary_Determinism_AnyCulture_GivesTheSameBytes(string culture)
    {
        // Arrange
        var previous = CultureInfo.CurrentCulture;
        var previousUi = CultureInfo.CurrentUICulture;
        var baseline = CompilePinned();

        try
        {
            CultureInfo chosen;
            try
            {
                chosen = CultureInfo.GetCultureInfo(culture);
            }
            catch (CultureNotFoundException)
            {
                // A host without the culture data (invariant globalization) has nothing to vary
                return;
            }

            CultureInfo.CurrentCulture = chosen;
            CultureInfo.CurrentUICulture = chosen;

            // Act
            var other = CompilePinned();

            // Assert
            Assert.Equal(baseline, other);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            CultureInfo.CurrentUICulture = previousUi;
        }
    }

    /// <summary>
    ///     Proves that the folder that a project is in does not change the file: the same project in two folders with
    ///     different names and depths compiles to the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Determinism_ProjectInAnotherFolder_GivesTheSameBytes()
    {
        // Arrange: two folders, one deeper, each with the same project
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var deep = Path.Join(scratch.Path, "one", "two", "three");
        var shallow = Path.Join(scratch.Path, "other");
        Directory.CreateDirectory(deep);
        Directory.CreateDirectory(shallow);
        var compiler = new PrintMarkCompiler(new CompileOptions
        {
            CreationDate = PinnedOptions.CreationDate,
            DocumentId = PinnedOptions.DocumentId,
            AttachSources = true,
            PdfA = PdfALevel.A3b
        });

        byte[] Build(string folder)
        {
            File.WriteAllText(Path.Join(folder, "a.md"), PinnedMarkdown);
            File.WriteAllText(Path.Join(folder, "printmark.yaml"), "printmark: 1\nmetadata: {title: Folders}\nfiles: [a.md]\n");
            using var scope = Scope.Trusted(folder);
            var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
            return compiler.Compile(project, out _);
        }

        // Act
        var first = Build(deep);
        var second = Build(shallow);

        // Assert
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves the pinned digest: the uncompressed file with fixed dates and identifier has the same SHA-256 digest on
    ///     every runtime and operating system. This is the evidence for the statement of the help card
    ///     <c>project/determinism</c> that the file is the same across runtimes with <c>CompressStreams = false</c>.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Determinism_FixedFixture_MatchesPinnedDigest()
    {
        // Act
        var digest = Convert.ToHexString(SHA256.HashData(CompilePinned()));

        // Assert
        Assert.True(
            string.Equals(PinnedDigest, digest, StringComparison.Ordinal),
            $"The pinned file changed. If the change is intended (a new version, or a change of the output), replace PinnedDigest with '{digest}'; "
            + "otherwise the output now depends on the runtime or the operating system, which is a defect.");
    }
}
