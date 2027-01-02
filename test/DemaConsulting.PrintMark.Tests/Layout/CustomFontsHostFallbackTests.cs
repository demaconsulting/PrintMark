using DemaConsulting.PrintMark.Layout;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the fonts that a host gives as fallback fonts (<see cref="CustomFonts.LoadHost"/>,
///     <see cref="CustomFonts.WithHostFallback"/>, and the chain of <see cref="FontLibrary"/> that they extend): what the
///     fallback chain of the font package does with relabeled faces (the first test is the spike that the design rests
///     on), the faces that load and the problems that are reported, and the guarantee that a host font is not a family
///     that any name can select. The fonts are the fixtures of <c>Fixtures/Fonts</c>.
/// </summary>
public class CustomFontsHostFallbackTests
{
    /// <summary>
    ///     The ideograph (U+4E2D) that the CJK fixture, the script fixtures, and the locked and broken fixtures have.
    /// </summary>
    private const string Ideograph = "\u4E2D";

    /// <summary>
    ///     The ideograph (U+6587) that the CJK fixture and the regular face of the script fixture have.
    /// </summary>
    private const string OtherIdeograph = "\u6587";

    /// <summary>
    ///     Reads a fixture font as a font of the host.
    /// </summary>
    /// <param name="file">The file name of the fixture.</param>
    /// <returns>The source.</returns>
    internal static FontSource Host(string file) => new(file, File.ReadAllBytes(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", file)));

    /// <summary>
    ///     Loads fixture fonts as host fallback fonts.
    /// </summary>
    /// <param name="diagnostics">Receives the problems of loading.</param>
    /// <param name="files">The file names of the fixtures, in the order of the host.</param>
    /// <returns>The host fonts.</returns>
    internal static CustomFonts LoadHost(List<Diagnostic> diagnostics, params string[] files) =>
        CustomFonts.LoadHost(files.Select(Host), diagnostics);

    /// <summary>
    ///     Makes a library with the fonts of the host and nothing else.
    /// </summary>
    /// <param name="files">The file names of the fixtures, in the order of the host.</param>
    /// <returns>The library.</returns>
    private static FontLibrary HostLibrary(params string[] files)
    {
        var diagnostics = new List<Diagnostic>();
        var fonts = CustomFonts.None.WithHostFallback(LoadHost(diagnostics, files));
        Assert.Empty(diagnostics);
        return new FontLibrary(kerning: false, fonts);
    }

    /// <summary>
    ///     The spike of the design: the fallback chain of the font package makes one stage for the faces of a relabeled
    ///     family, gives a bold request the bold face of the stage, keeps a host face apart from a bundled family of the same
    ///     declared name, and does not add the same font data twice.
    /// </summary>
    [Fact]
    public void FontFallbackChain_HostFaces_RelabeledFamilyIsOneStageAndNeverJoinsABundledFamily()
    {
        // Arrange: the regular and bold script faces (one declared family), relabeled the way the host route does
        var diagnostics = new List<Diagnostic>();
        var host = LoadHost(diagnostics, "PrintMarkTestScripts-Regular.ttf", "PrintMarkTestScripts-Bold.ttf");
        Assert.Empty(diagnostics);
        var faces = host.HostFallbackFaces;

        // Assert: both faces carry the relabeled family, with the weight that the font file declares
        Assert.Equal(2, faces.Count);
        Assert.All(faces, face => Assert.Equal("host-fallback: PrintMark Test Scripts", face.Family));
        Assert.Equal([400, 700], faces.Select(face => face.Weight));

        // Act: the chain of the standard fonts plus the host faces
        var library = new FontLibrary(kerning: false, host);
        var chain = library.FallbackChain;
        var regular = library.Resolve("Liberation Sans", false, false);
        var bold = library.Resolve("Liberation Sans", true, false);

        // Assert: the host faces are one stage more than the standard chain, so a regular and a bold request each get one
        // candidate of that stage, and it is the face of the weight that matches
        var stage = chain.GetCandidates(regular.Source!).Where(candidate => candidate.Family.StartsWith(CustomFonts.HostFamilyPrefix, StringComparison.Ordinal)).ToList();
        Assert.Single(stage);
        Assert.Equal(400, stage[0].Weight);
        var boldStage = chain.GetCandidates(bold.Source!).Where(candidate => candidate.Family.StartsWith(CustomFonts.HostFamilyPrefix, StringComparison.Ordinal)).ToList();
        Assert.Single(boldStage);
        Assert.Equal(700, boldStage[0].Weight);

        // Assert: the host stage comes after every bundled stage
        var all = chain.GetCandidates(regular.Source!).ToList();
        Assert.Equal(all.Count - 1, all.FindIndex(candidate => candidate.Family.StartsWith(CustomFonts.HostFamilyPrefix, StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Proves that the host faces are in the set for the chain and for the PDF fonts but are not families: the resolver
    ///     does not know them, so no name (the declared family, the relabeled family, a font stack of a picture) selects one.
    /// </summary>
    [Fact]
    public void CustomFonts_LoadHost_FacesAreNotFamilies()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var host = LoadHost(diagnostics, "PrintMarkTestCjk-Regular.ttf");

        // Assert
        Assert.Empty(diagnostics);
        var face = Assert.Single(host.HostFallbackFaces);
        Assert.Equal("host-fallback: PrintMark Test CJK", face.Family);
        Assert.True(host.TryGetFont(face, out _));
        Assert.Empty(host.Faces);
        Assert.Equal(0, host.Count);
        Assert.Empty(host.Families);
        Assert.False(host.Contains("PrintMark Test CJK"));
        Assert.False(host.Contains(face.Family));

        // Assert: a library over the host fonts resolves neither name; a picture's stack falls back to the bundled face
        var library = new FontLibrary(kerning: false, host);
        Assert.Throws<ArgumentException>(() => library.Resolve("PrintMark Test CJK", false, false));
        Assert.Throws<ArgumentException>(() => library.Resolve(face.Family, false, false));
        Assert.Equal("Liberation Sans", library.ResolveList("\"PrintMark Test CJK\", \"" + face.Family + "\"", false, false).Family);
    }

    /// <summary>
    ///     Proves that an OpenType font with CFF outlines loads as a host face like a TrueType font.
    /// </summary>
    [Fact]
    public void CustomFonts_LoadHost_CffFont_Loads()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var host = LoadHost(diagnostics, "PrintMarkTestCff-Regular.otf");

        // Assert
        Assert.Empty(diagnostics);
        var face = Assert.Single(host.HostFallbackFaces);
        Assert.Equal("host-fallback: PrintMark Test CFF", face.Family);
        Assert.True(host.TryGetFont(face, out var font));
        Assert.True(font.IsSubsettable);
    }

    /// <summary>
    ///     Proves that a host font that declares the family of a bundled font neither replaces nor joins that family: the
    ///     relabeling keeps it out of the stage of the bundled family, so the stages of the bundled fonts are unchanged and the
    ///     host font is one stage after all of them.
    /// </summary>
    [Fact]
    public void CustomFonts_Relabel_FontDeclaringABundledFamily_NeverJoinsTheBundledStage()
    {
        // Arrange: a face that declares the family of a bundled font (the fixture, told to call itself Liberation Sans)
        var bytes = File.ReadAllBytes(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"));
        var declared = DemaConsulting.Fonts.FontFace.FromBytes(bytes, "liberation.otf").WithFamily("Liberation Sans");
        var library = new FontLibrary();
        var regular = library.Resolve("Liberation Sans", false, false);

        // Act
        var relabeled = CustomFonts.Relabel(declared);
        var chain = library.FallbackChain.Append([relabeled]);

        // Assert: the family is relabeled, the style is the file's, and the chain has one stage more (the bundled
        // stages offer what they offered before, and the host stage is last)
        Assert.Equal("host-fallback: Liberation Sans", relabeled.Family);
        Assert.Equal(declared.Weight, relabeled.Weight);
        Assert.Equal(declared.IsItalic, relabeled.IsItalic);
        var before = library.FallbackChain.GetCandidates(regular.Source!);
        var after = chain.GetCandidates(regular.Source!);
        Assert.Equal(before.Count + 1, after.Count);
        Assert.Equal(before, after.Take(before.Count));
        Assert.Equal("host-fallback: Liberation Sans", after[^1].Family);
        Assert.Equal("Liberation Sans", regular.Family);
    }

    /// <summary>
    ///     Proves that a regular and a bold face of one declared family make one stage of the chain in which the bold text
    ///     gets the bold face (the style matching of the chain), and the regular text the regular face.
    /// </summary>
    [Fact]
    public void FontLibrary_HostFallback_FacesOfOneFamily_BoldTextGetsTheBoldFace()
    {
        // Arrange
        var library = HostLibrary("PrintMarkTestScripts-Regular.ttf", "PrintMarkTestScripts-Bold.ttf");

        // Act
        var regularRuns = library.Resolve("Liberation Sans", false, false).Runs(Ideograph);
        var boldRuns = library.Resolve("Liberation Sans", true, false).Runs(Ideograph);

        // Assert
        Assert.Equal(400, Assert.Single(regularRuns).Face.Weight);
        Assert.Equal(700, Assert.Single(boldRuns).Face.Weight);
        Assert.All(regularRuns.Concat(boldRuns), run => Assert.Equal("host-fallback: PrintMark Test Scripts", run.Face.Family));
    }

    /// <summary>
    ///     Proves that a font whose license forbids embedding is reported as PM0018 (Error) with the name of the font, and
    ///     skipped.
    /// </summary>
    [Fact]
    public void CustomFonts_LoadHost_LockedFont_IsReportedAndSkipped()
    {
        var diagnostics = new List<Diagnostic>();
        var host = LoadHost(diagnostics, "PrintMarkTestLocked-Regular.ttf", "PrintMarkTestCjk-Regular.ttf");

        var problem = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.FontProblem, problem.Code);
        Assert.Equal(DiagnosticSeverity.Error, problem.Severity);
        Assert.Equal("PrintMarkTestLocked-Regular.ttf", problem.Source);
        Assert.Contains("The fallback font 'PrintMarkTestLocked-Regular.ttf' cannot be used", problem.Message, StringComparison.Ordinal);
        Assert.Contains("forbids embedding", problem.Message, StringComparison.Ordinal);
        Assert.Equal(["host-fallback: PrintMark Test CJK"], host.HostFallbackFaces.Select(face => face.Family));
    }

    /// <summary>
    ///     Proves that a font that PdfKit refuses is reported as PM0018 (Error) and skipped.
    /// </summary>
    [Fact]
    public void CustomFonts_LoadHost_BrokenFont_IsReportedAndSkipped()
    {
        var diagnostics = new List<Diagnostic>();
        var host = LoadHost(diagnostics, "PrintMarkTestBroken-Regular.ttf");

        var problem = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.FontProblem, problem.Code);
        Assert.Equal(DiagnosticSeverity.Error, problem.Severity);
        Assert.Equal("PrintMarkTestBroken-Regular.ttf", problem.Source);
        Assert.Empty(host.HostFallbackFaces);
    }

    /// <summary>
    ///     Proves that empty content and content that is no font at all are reported as PM0018 (Error), not thrown.
    /// </summary>
    [Fact]
    public void CustomFonts_LoadHost_EmptyAndGarbageContent_AreReported()
    {
        var diagnostics = new List<Diagnostic>();
        var host = CustomFonts.LoadHost([new FontSource("empty.ttf", Array.Empty<byte>()), new FontSource("garbage.ttf", new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 })], diagnostics);

        Assert.Empty(host.HostFallbackFaces);
        Assert.Equal(["empty.ttf", "garbage.ttf"], diagnostics.Select(d => d.Source));
        Assert.All(diagnostics, d =>
        {
            Assert.Equal(DiagnosticCodes.FontProblem, d.Code);
            Assert.Equal(DiagnosticSeverity.Error, d.Severity);
        });
        Assert.Contains("no content", diagnostics[0].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a font over the size limit of the compilation is reported as PM0018 (Error) without being parsed,
    ///     and that a font at the limit loads.
    /// </summary>
    [Fact]
    public void CustomFonts_LoadHost_FontOverTheLimit_IsReported()
    {
        var source = Host("PrintMarkTestCjk-Regular.ttf");
        var size = source.Content.Length;

        var over = new List<Diagnostic>();
        var refused = CustomFonts.LoadHost([source], over, new DemaConsulting.FileScope.ResourceLimits(size - 1));
        var atLimit = new List<Diagnostic>();
        var accepted = CustomFonts.LoadHost([source], atLimit, new DemaConsulting.FileScope.ResourceLimits(size));

        Assert.Empty(refused.HostFallbackFaces);
        var problem = Assert.Single(over);
        Assert.Equal(DiagnosticCodes.FontProblem, problem.Code);
        Assert.Contains("more than the limit", problem.Message, StringComparison.Ordinal);
        Assert.Empty(atLimit);
        Assert.Single(accepted.HostFallbackFaces);
    }

    /// <summary>
    ///     Proves that <see cref="CustomFonts.WithHostFallback"/> never changes the set it is called on (a project shares its
    ///     fonts between compilations), gives back the same instance when there is nothing to add, and keeps the families
    ///     of the theme.
    /// </summary>
    [Fact]
    public void CustomFonts_WithHostFallback_DoesNotChangeTheInstanceItIsCalledOn()
    {
        // Arrange: a theme family, and a host set
        var diagnostics = new List<Diagnostic>();
        var theme = FontLibraryThemeFallbackTests.Load(diagnostics, ("Cjk", "PrintMarkTestCjk-Regular.ttf"));
        var host = LoadHost(diagnostics, "PrintMarkTestScripts-Regular.ttf");
        Assert.Empty(diagnostics);

        // Act
        var combined = theme.WithHostFallback(host);

        // Assert: the theme set is as it was; the combined set has the theme family and the host face
        Assert.Empty(theme.HostFallbackFaces);
        Assert.Equal(["Cjk"], theme.Families);
        Assert.NotSame(theme, combined);
        Assert.Equal(["Cjk"], combined.Families);
        Assert.Equal(theme.Faces, combined.Faces);
        Assert.Single(combined.HostFallbackFaces);
        Assert.True(combined.TryGetFont(combined.HostFallbackFaces[0], out _));
        Assert.True(combined.TryGetFont(theme.Faces[0], out _));
        Assert.Same(theme, theme.WithHostFallback(LoadHost(new List<Diagnostic>())));
        Assert.Same(CustomFonts.None, CustomFonts.None.WithHostFallback(CustomFonts.None));
        Assert.Empty(CustomFonts.None.HostFallbackFaces);
    }

    /// <summary>
    ///     Proves the order of the chain: the fonts of the theme come before the fonts of the host, and a character that both
    ///     have is drawn with the font of the theme, while the character only the host font has is drawn with the host font.
    /// </summary>
    [Fact]
    public void FontLibrary_HostFallback_ThemeFontsComeBeforeHostFonts()
    {
        // Arrange: the CJK fixture is the theme fallback font (U+4E2D, U+6587); the script fixture is the host font (U+4E2D,
        // U+6587, and Hangul)
        var diagnostics = new List<Diagnostic>();
        var theme = FontLibraryThemeFallbackTests.Load(diagnostics, ("Cjk", "PrintMarkTestCjk-Regular.ttf"));
        var fonts = theme.WithHostFallback(LoadHost(diagnostics, "PrintMarkTestScripts-Regular.ttf"));
        Assert.Empty(diagnostics);
        var library = new FontLibrary(kerning: false, fonts, null, ["Cjk"]);
        var face = library.Resolve("Liberation Sans", false, false);

        // Act
        var runs = face.Runs(face.MakeShowable(Ideograph + "\uD55C", null));

        // Assert
        Assert.True(library.HasThemeFallbackFonts);
        Assert.True(library.HasHostFallbackFonts);
        Assert.Equal(["Cjk", "host-fallback: PrintMark Test Scripts"], runs.Select(run => run.Face.Family));
        Assert.Equal([Ideograph, "\uD55C"], runs.Select(run => run.Text));
    }

    /// <summary>
    ///     Proves that a host font draws only what nothing before it has: the text of the bundled fonts is unchanged (one run
    ///     with the face of its style), a character that the bundled fonts lack is drawn with the host face, and
    ///     <see cref="FontLibrary.MakeShowable"/> still replaces a character that nothing has.
    /// </summary>
    [Fact]
    public void FontLibrary_HostFallback_DrawsOnlyWhatNothingEarlierHas()
    {
        // Arrange
        var library = HostLibrary("PrintMarkTestCjk-Regular.ttf");
        var face = library.Resolve("Liberation Sans", false, false);
        var missing = new List<int>();

        // Act
        var shown = face.MakeShowable("Latin \u2713 " + Ideograph + OtherIdeograph + " \uD55C", missing);
        var runs = face.Runs(shown);

        // Assert: the check mark stays with the bundled fonts, the ideographs go to the host font, and Hangul (which the
        // host font lacks) is a question mark that is reported
        Assert.Equal("Latin \u2713 " + Ideograph + OtherIdeograph + " ?", shown);
        Assert.Equal([0xD55C], missing);
        Assert.Contains(runs, run => run.Face.Family == "host-fallback: PrintMark Test CJK" && run.Text == Ideograph + OtherIdeograph);
        Assert.DoesNotContain(runs, run => run.Face.Family == "host-fallback: PrintMark Test CJK" && run.Text.Contains('L', StringComparison.Ordinal));
        Assert.True(library.HasHostFallbackFonts);
        Assert.False(library.HasThemeFallbackFonts);
    }

    /// <summary>
    ///     Proves that a library without host fonts says so, and that its fallback chain is the same instance for the
    ///     libraries that add nothing (the accessor for the text of pictures).
    /// </summary>
    [Fact]
    public void FontLibrary_FallbackChain_WithoutHostFonts_HasNoHostStage()
    {
        var plain = new FontLibrary();
        var withHost = HostLibrary("PrintMarkTestCjk-Regular.ttf");

        Assert.False(plain.HasHostFallbackFonts);
        Assert.True(withHost.HasHostFallbackFonts);
        Assert.Equal(plain.FallbackChain.Faces.Count + 1, withHost.FallbackChain.Faces.Count);
        Assert.Equal("host-fallback: PrintMark Test CJK", withHost.FallbackChain.Faces[^1].Family);
        Assert.DoesNotContain(plain.FallbackChain.Faces, face => face.Family.StartsWith(CustomFonts.HostFamilyPrefix, StringComparison.Ordinal));
    }
}
