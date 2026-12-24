using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;
using SourceFace = DemaConsulting.Fonts.FontFace;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the installed fonts of <see cref="FontLibrary"/> (<see cref="SystemFonts"/>): the last resort for a
///     character that no bundled face has. The tests never look at the fonts of the machine: the installed faces are the
///     faces of fixture fonts (<c>Fixtures/Fonts/PrintMarkTest*.ttf</c>) given through the face source of
///     <see cref="SystemFonts"/>, or a source that fails when it is asked.
/// </summary>
public class FontLibrarySystemFontTests
{
    /// <summary>
    ///     The ideograph (U+4E2D) that the regular, bold, locked, and broken fixtures all have.
    /// </summary>
    private const string Ideograph = "\u4E2D";

    /// <summary>
    ///     The ideograph (U+6587) that only the regular fixture has.
    /// </summary>
    private const string OtherIdeograph = "\u6587";

    /// <summary>
    ///     The ideograph (U+4E2E) that only the fixture with the license that forbids embedding has.
    /// </summary>
    private const string LockedIdeograph = "\u4E2E";

    /// <summary>
    ///     The ideograph (U+4E2F) that only the fixture that cannot be loaded has.
    /// </summary>
    private const string BrokenIdeograph = "\u4E2F";

    /// <summary>
    ///     Reads a fixture font as an installed face (a face of a file, as the catalog of the machine makes them).
    /// </summary>
    /// <param name="name">The file name of the fixture.</param>
    /// <returns>The face.</returns>
    internal static SourceFace Installed(string name) =>
        SourceFace.FromFile(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", name));

    /// <summary>
    ///     Makes the installed fonts of a machine that has the four fixtures, in an order that is not the stable order.
    /// </summary>
    /// <returns>The installed fonts.</returns>
    internal static SystemFonts Machine() => new(() =>
    [
        Installed("PrintMarkTestScripts-Regular.ttf"),
        Installed("PrintMarkTestBroken-Regular.ttf"),
        Installed("PrintMarkTestScripts-Bold.ttf"),
        Installed("PrintMarkTestLocked-Regular.ttf")
    ]);

    /// <summary>
    ///     Proves that a library without installed fonts never uses one: a character that no bundled face has is replaced
    ///     by a question mark and reported as missing, nothing is drawn with a face of the machine, and the report of
    ///     installed fonts is empty.
    /// </summary>
    [Fact]
    public void FontLibrary_SystemFonts_Off_UncoveredCharacterStaysMissing()
    {
        // Arrange
        var library = new FontLibrary();
        var face = library.Resolve("Liberation Sans", false, false);
        var missing = new List<int>();

        // Act
        var shown = face.MakeShowable($"a{Ideograph}b", missing);
        var runs = face.Runs($"a{Ideograph}b");

        // Assert
        Assert.False(library.UsesSystemFonts);
        Assert.Equal("a?b", shown);
        Assert.Equal([0x4E2D], missing);
        Assert.All(runs, run => Assert.DoesNotContain(Ideograph, run.Text, StringComparison.Ordinal));
        Assert.Empty(library.SystemFontReport());
    }

    /// <summary>
    ///     Proves that the source of installed faces is asked only when a character needs one: a library with installed
    ///     fonts that is given text that the bundled faces cover (and a custom family that is not installed) never reads
    ///     the source, so the scan of the font folders of the machine does not run for such a document.
    /// </summary>
    [Fact]
    public void FontLibrary_SystemFonts_BundledTextOnly_NeverReadsTheSource()
    {
        // Arrange: a source that fails when it is read
        var reads = 0;
        var library = new FontLibrary(kerning: false, custom: null, new SystemFonts(() =>
        {
            reads++;
            throw new InvalidOperationException("The installed fonts must not be read.");
        }));
        var face = library.Resolve("Liberation Sans", false, false);

        // Act: Latin text, symbols of the fallback chain, and white space
        var text = "Plain text \u2713 \u2192 \U0001F389 with\u00A0spaces";
        var shown = face.MakeShowable(text);
        var width = face.Measure(text, 11);

        // Assert
        Assert.True(library.UsesSystemFonts);
        Assert.Equal(text, shown);
        Assert.True(width > 0);
        Assert.Equal(0, reads);
        Assert.Empty(library.SystemFontReport());
    }

    /// <summary>
    ///     Proves that a character that no bundled face has is drawn with the installed face that has it: it is not
    ///     replaced, the text is split into the bundled face and the installed face, the face is the fixture, and the used
    ///     face is reported.
    /// </summary>
    [Fact]
    public void FontLibrary_SystemFonts_UncoveredCharacter_IsDrawnWithTheInstalledFace()
    {
        // Arrange
        var library = new FontLibrary(kerning: false, custom: null, Machine());
        var face = library.Resolve("Liberation Sans", false, false);
        var missing = new List<int>();

        // Act
        var shown = face.MakeShowable($"a{Ideograph}b", missing);
        var runs = face.Runs(shown);

        // Assert: nothing missing, three stretches (bundled, installed, bundled), and the installed stretch has the character
        Assert.Equal($"a{Ideograph}b", shown);
        Assert.Empty(missing);
        Assert.Equal(["a", Ideograph, "b"], runs.Select(run => run.Text));
        Assert.Equal("Liberation Sans", runs[0].Face.Family);
        Assert.Equal("PrintMark Test Scripts", runs[1].Face.Family);
        Assert.True(runs[1].Face.CanShow(0x4E2D));
        Assert.True(face.Measure(shown, 12) > face.Measure("ab", 12));
    }

    /// <summary>
    ///     Proves that a character that both a bundled face and an installed face have is drawn with the bundled face: the
    ///     installed font is only the last resort, so text that the bundled fonts cover is the same with and without it,
    ///     and nothing is reported as used.
    /// </summary>
    [Fact]
    public void FontLibrary_SystemFonts_CharacterBothHave_BundledFaceWins()
    {
        // Arrange: the fixture has a letter A as well (1000 units wide where the bundled A is narrower)
        var library = new FontLibrary(kerning: false, custom: null, Machine());
        var plain = new FontLibrary();

        // Act
        var face = library.Resolve("Liberation Sans", false, false);
        var runs = face.Runs("AAA A");

        // Assert
        Assert.Equal("Liberation Sans", Assert.Single(runs).Face.Family);
        Assert.Equal(plain.Resolve("Liberation Sans", false, false).Measure("AAA A", 12), face.Measure("AAA A", 12));
        Assert.Empty(library.SystemFontReport());
    }

    /// <summary>
    ///     Proves that a custom font of the theme is a primary face that wins over the installed fonts: a character that
    ///     the custom face has is drawn with it, and the installed face draws only what neither the custom face nor the
    ///     bundled chain has.
    /// </summary>
    [Fact]
    public void FontLibrary_SystemFonts_CustomFamily_WinsAndTheInstalledFaceDrawsTheRest()
    {
        // Arrange: the ASCII custom font of the tests as the family "Ascii", with installed fonts on
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), Path.Join(scratch.Path, "ascii.otf"));
        using var scope = Scope.Trusted(scratch.Path);
        var custom = CustomFonts.Load([new FontSpec("Ascii", "ascii.otf", null, null, null)], scope, []);
        var library = new FontLibrary(kerning: false, custom, Machine());

        // Act
        var face = library.Resolve("Ascii", false, false);
        var runs = face.Runs($"Text {Ideograph} end");

        // Assert: the custom face draws the ASCII text, the installed fixture the ideograph, and the report names only the fixture
        Assert.Equal("Ascii", runs[0].Face.Family);
        Assert.Contains(runs, run => run.Face.Family == "PrintMark Test Scripts" && run.Text == Ideograph);
        Assert.DoesNotContain(runs, run => run.Face.Family == "Liberation Sans" && run.Text.Contains('T', StringComparison.Ordinal));
        Assert.Single(library.SystemFontReport());
    }

    /// <summary>
    ///     Proves that a face whose license flag forbids embedding is never used, although its family sorts before the
    ///     embeddable one: the character that only it has stays missing (replaced and reported as missing), and the
    ///     character that both have is drawn with the embeddable face.
    /// </summary>
    [Fact]
    public void FontLibrary_SystemFonts_FaceThatForbidsEmbedding_IsSkipped()
    {
        // Arrange
        var library = new FontLibrary(kerning: false, custom: null, Machine());
        var face = library.Resolve("Liberation Sans", false, false);
        var missing = new List<int>();

        // Act
        var shown = face.MakeShowable($"{Ideograph}{LockedIdeograph}", missing);
        _ = face.Runs(shown);

        // Assert: the locked fixture has both characters, but only the other fixture is offered
        Assert.False(Installed("PrintMarkTestLocked-Regular.ttf").IsEmbeddable);
        Assert.Equal($"{Ideograph}?", shown);
        Assert.Equal([0x4E2E], missing);
        var report = Assert.Single(library.SystemFontReport());
        Assert.Contains("PrintMarkTestScripts-Regular.ttf", report.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Locked", report.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(library.SystemFontReport(), note => note.Message.Contains("PrintMarkTestLocked", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that an installed face that PdfKit cannot load is skipped: the next face that has the character is used,
    ///     a character that only the broken face has stays missing, and nothing fails.
    /// </summary>
    [Fact]
    public void FontLibrary_SystemFonts_FaceThatCannotBeLoaded_IsSkipped()
    {
        // Arrange: the broken fixture sorts first and has both ideographs
        var library = new FontLibrary(kerning: false, custom: null, Machine());
        var face = library.Resolve("Liberation Sans", false, false);
        var missing = new List<int>();

        // Act
        var shown = face.MakeShowable($"{Ideograph}{BrokenIdeograph}", missing);
        var runs = face.Runs(shown);

        // Assert
        Assert.Equal($"{Ideograph}?", shown);
        Assert.Equal([0x4E2F], missing);
        Assert.Contains(runs, run => run.Face.Family == "PrintMark Test Scripts" && run.Text == Ideograph);
        Assert.DoesNotContain(library.SystemFontReport(), note => note.Message.Contains("Broken", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a used installed face is reported once, however often and wherever it is used: two texts, one with
    ///     two characters of the face used twice, give one information note that names the family, the file name without
    ///     its folder, both characters, and that the document depends on the machine.
    /// </summary>
    [Fact]
    public void FontLibrary_SystemFonts_UsedTwice_IsReportedOnce()
    {
        // Arrange
        var library = new FontLibrary(kerning: false, custom: null, Machine());
        var face = library.Resolve("Liberation Sans", false, false);

        // Act
        _ = face.Measure($"{Ideograph}{OtherIdeograph} and {Ideograph}", 12);
        _ = face.Runs($"again {OtherIdeograph}{Ideograph}");
        var report = library.SystemFontReport();

        // Assert
        var note = Assert.Single(report);
        Assert.Equal(DiagnosticSeverity.Info, note.Severity);
        Assert.Equal(DiagnosticCodes.SystemFontUsed, note.Code);
        Assert.Contains("'PrintMark Test Scripts'", note.Message, StringComparison.Ordinal);
        Assert.Contains("'PrintMarkTestScripts-Regular.ttf'", note.Message, StringComparison.Ordinal);
        Assert.Contains("U+4E2D, U+6587", note.Message, StringComparison.Ordinal);
        Assert.Contains("depends on the fonts installed on this machine", note.Message, StringComparison.Ordinal);
        Assert.False(note.Message.Contains('/', StringComparison.Ordinal) || note.Message.Contains('\\', StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the installed face is chosen to match the weight of the text: bold text takes the bold face of the
    ///     family and regular text the regular face, and the two faces are reported separately.
    /// </summary>
    [Fact]
    public void FontLibrary_SystemFonts_BoldText_PrefersTheBoldFace()
    {
        // Arrange
        var library = new FontLibrary(kerning: false, custom: null, Machine());

        // Act
        var bold = library.Resolve("Liberation Sans", true, false).Runs(Ideograph);
        var regular = library.Resolve("Liberation Sans", false, false).Runs(Ideograph);

        // Assert
        Assert.True(Assert.Single(bold).Face.Bold);
        Assert.False(Assert.Single(regular).Face.Bold);
        Assert.Equal(2, library.SystemFontReport().Count);
        Assert.Contains(library.SystemFontReport(), note => note.Message.Contains("PrintMarkTestScripts-Bold.ttf", StringComparison.Ordinal));
        Assert.Contains(library.SystemFontReport(), note => note.Message.Contains("PrintMarkTestScripts-Regular.ttf", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the choice does not depend on the order in which a machine lists its fonts or on a face listed
    ///     twice: two sources with the same faces in other orders (and a repeat) choose the same faces and give the same
    ///     report, and the report is the same on a second run.
    /// </summary>
    [Fact]
    public void FontLibrary_SystemFonts_OtherListingOrder_GivesTheSameChoice()
    {
        // Arrange
        var first = new SystemFonts(() => [Installed("PrintMarkTestScripts-Regular.ttf"), Installed("PrintMarkTestScripts-Bold.ttf")]);
        var second = new SystemFonts(() => [Installed("PrintMarkTestScripts-Bold.ttf"), Installed("PrintMarkTestScripts-Regular.ttf"), Installed("PrintMarkTestScripts-Bold.ttf")]);

        // Act
        static string Report(SystemFonts fonts)
        {
            var library = new FontLibrary(kerning: false, custom: null, fonts);
            _ = library.Resolve("Liberation Serif", false, true).Measure($"{Ideograph}{OtherIdeograph}", 10);
            _ = library.Resolve("Liberation Sans", true, false).Measure(Ideograph, 10);
            return string.Join("\n", library.SystemFontReport().Select(note => note.Message));
        }

        // Assert
        Assert.Equal(first.Faces.Select(face => face.FileName), second.Faces.Select(face => face.FileName));
        Assert.Equal(Report(first), Report(second));
        Assert.Equal(Report(first), Report(first));
        Assert.Equal(["PrintMarkTestScripts-Regular.ttf", "PrintMarkTestScripts-Bold.ttf"], first.Faces.Select(face => face.FileName));
    }

    /// <summary>
    ///     Proves that the installed faces the library is offered keep only the faces that may be embedded, in the order of
    ///     family, weight, slant, and file name, and read the source once.
    /// </summary>
    [Fact]
    public void SystemFonts_Faces_KeepEmbeddableFacesInStableOrderAndReadTheSourceOnce()
    {
        // Arrange
        var reads = 0;
        var fonts = new SystemFonts(() =>
        {
            reads++;
            return new[]
            {
                Installed("PrintMarkTestLocked-Regular.ttf"),
                Installed("PrintMarkTestScripts-Bold.ttf"),
                Installed("PrintMarkTestBroken-Regular.ttf"),
                Installed("PrintMarkTestScripts-Regular.ttf")
            };
        });

        // Act
        var names = fonts.Faces.Select(face => face.FileName).ToList();
        _ = fonts.Faces;

        // Assert: the locked face is dropped; Broken, then Scripts regular before bold
        Assert.Equal(["PrintMarkTestBroken-Regular.ttf", "PrintMarkTestScripts-Regular.ttf", "PrintMarkTestScripts-Bold.ttf"], names);
        Assert.Equal(1, reads);
    }

    /// <summary>
    ///     Proves the table of scripts that installed fonts commonly cover: the scripts of the message about a missing
    ///     character are found, and a symbol or private-use character is of no script.
    /// </summary>
    [Theory]
    [InlineData(0x4E2D, "CJK")]
    [InlineData(0x3042, "CJK")]
    [InlineData(0x30AB, "CJK")]
    [InlineData(0x20000, "CJK")]
    [InlineData(0xD55C, "Hangul")]
    [InlineData(0x1100, "Hangul")]
    [InlineData(0x0E01, "Thai")]
    [InlineData(0x0915, "Devanagari")]
    [InlineData(0x0627, "Arabic")]
    [InlineData(0xFB50, "Arabic")]
    [InlineData(0x05D0, "Hebrew")]
    [InlineData(0x0B85, "Indic")]
    [InlineData(0xE000, null)]
    [InlineData(0x1AB0, null)]
    [InlineData(0x1F389, null)]
    [InlineData(0x2713, null)]
    [InlineData(0x0041, null)]
    public void SystemFonts_ScriptOf_Character_NamesTheScriptOrNothing(int codePoint, string? expected)
    {
        // Act
        var script = SystemFonts.ScriptOf(codePoint);

        // Assert
        Assert.Equal(expected, script);
    }
}
