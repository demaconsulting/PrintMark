using DemaConsulting.FileScope;
using DemaConsulting.Fonts.Montserrat;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the report of a requested face that a family does not have
///     (<see cref="FontLibrary.FaceFallbackReport"/>, <see cref="DiagnosticCodes.FaceNotAvailable"/>): a request that no
///     face of the family satisfies exactly is reported once for each family, requested weight, and requested slant,
///     however often it is asked for; a request that a face satisfies exactly, the standard cases of the bundled families,
///     and the characters that the fallback chain draws are never reported.
/// </summary>
public class FontLibraryFaceFallbackTests
{
    /// <summary>
    ///     Writes a Montserrat regular face as a font file for a custom family.
    /// </summary>
    /// <param name="folder">The scratch folder.</param>
    private static void WriteRegular(string folder) =>
        File.WriteAllBytes(Path.Join(folder, "regular.ttf"), MontserratFonts.Regular.ReadAllBytes());

    /// <summary>
    ///     Loads the custom families into a library.
    /// </summary>
    /// <param name="folder">The scratch folder with the font files.</param>
    /// <param name="specs">The font specifications of the families.</param>
    /// <returns>The library.</returns>
    private static FontLibrary LoadLibrary(string folder, params FontSpec[] specs)
    {
        using var scope = Scope.Trusted(folder);
        var diagnostics = new List<Diagnostic>();
        var custom = CustomFonts.Load(specs, scope, diagnostics);
        return new FontLibrary(kerning: false, custom);
    }

    /// <summary>
    ///     Proves that a library that was asked for nothing reports nothing.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_NoRequest_IsEmpty()
    {
        // Act
        var report = new FontLibrary().FaceFallbackReport();

        // Assert
        Assert.Empty(report);
    }

    /// <summary>
    ///     Proves the warning: it is a Warning of the code PM0052 with no source and no line, and its text names the
    ///     family, the face that was asked for (the weight keyword), and the face that is used.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_WeightTheFamilyLacks_IsOneWarningThatNamesBothFaces()
    {
        // Arrange: Noto Sans has regular and bold faces only
        var library = new FontLibrary();

        // Act
        var face = library.Resolve("Noto Sans", 300, false);
        var diagnostic = Assert.Single(library.FaceFallbackReport());

        // Assert: the regular face is drawn, and the warning says which request it answers
        Assert.Same(library.Resolve("Noto Sans", 400, false).Font, face.Font);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("PM0052", diagnostic.Code);
        Assert.Equal(DiagnosticCodes.FaceNotAvailable, diagnostic.Code);
        Assert.Null(diagnostic.Source);
        Assert.Null(diagnostic.Line);
        Assert.StartsWith("The font 'Noto Sans' has no Light face; its Regular face is used instead.", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("declare the face under 'fonts'", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a request for a slant that the family has no face of is named with the italic: Montserrat has no
    ///     Light Italic, so the Italic face (400) is drawn, and no extra-bold italic either, so the Bold Italic is drawn.
    /// </summary>
    [Theory]
    [InlineData(300, "Light Italic", "Italic")]
    [InlineData(800, "Extra-Bold Italic", "Bold Italic")]
    public void FontLibrary_FaceFallbackReport_ItalicTheFamilyLacks_NamesTheItalicFaces(int weight, string requested, string used)
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        _ = library.Resolve("Montserrat", weight, true);
        var diagnostic = Assert.Single(library.FaceFallbackReport());

        // Assert
        Assert.Equal($"The font 'Montserrat' has no {requested} face; its {used} face is used instead. Choose a weight and style that the family has, or declare the face under 'fonts'.", diagnostic.Message);
    }

    /// <summary>
    ///     Proves that a weight without a keyword is named by its number, for the requested face and the face that is used.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_WeightWithoutKeyword_IsNamedByItsNumber()
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        _ = library.Resolve("Liberation Sans", 350, false);
        _ = library.Resolve("Liberation Sans", 350, true);

        // Assert: Liberation Sans has 400 and 700 only, in both slants
        Assert.Equal(
            [
                "The font 'Liberation Sans' has no weight 350 face; its Regular face is used instead.",
                "The font 'Liberation Sans' has no weight 350 italic face; its Italic face is used instead."
            ],
            library.FaceFallbackReport().Select(d => d.Message.Split(" Choose", StringSplitOptions.None)[0]));
    }

    /// <summary>
    ///     Proves that the same request asked for again and again (the runs of every paragraph, table, and header) is one
    ///     warning, whether it comes through a family name or a CSS family list.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_SameRequestManyTimes_IsReportedOnce()
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        for (var run = 0; run < 500; run++)
        {
            _ = library.Resolve("Noto Sans", 300, false);
            _ = library.ResolveList("\"Noto Sans\", sans-serif", 300, false);
        }

        // Assert
        Assert.Single(library.FaceFallbackReport());
    }

    /// <summary>
    ///     Proves that a request that the family answers with another face is reported once even when the same face is
    ///     also asked for exactly: the exact request is no finding and the substituted one is.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_ExactAndSubstitutedRequestForTheSameFace_OnlyTheSubstituteIsReported()
    {
        // Arrange
        var library = new FontLibrary();

        // Act: regular exactly, then light (answered with regular)
        _ = library.Resolve("Noto Sans", 400, false);
        _ = library.Resolve("Noto Sans", 300, false);
        _ = library.Resolve("Noto Sans", 400, false);

        // Assert
        Assert.Contains("no Light face", Assert.Single(library.FaceFallbackReport()).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that each distinct family, requested weight, and requested slant is reported once, in a stable order (by
    ///     family, then weight, then upright before italic) whatever the order of the requests.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_DistinctRequests_AreReportedOnceEachInASortedOrder()
    {
        // Arrange
        var library = new FontLibrary();

        // Act: out of order, each asked for twice
        foreach (var round in new[] { 1, 2 })
        {
            _ = library.Resolve("Noto Sans", 300, true);
            _ = library.Resolve("Liberation Mono", 300, false);
            _ = library.Resolve("Noto Sans", 300, false);
            _ = library.Resolve("Noto Sans", 200, false);
            _ = library.Resolve("Montserrat", 300, true);
        }

        // Assert: five keys, five warnings, sorted by family (Liberation, Montserrat, Noto), weight, then slant
        Assert.Equal(
            [
                ("Liberation Mono", "Light"),
                ("Montserrat", "Light Italic"),
                ("Noto Sans", "Extra-Light"),
                ("Noto Sans", "Light"),
                ("Noto Sans", "Light Italic")
            ],
            library.FaceFallbackReport().Select(d => (Family: d.Message.Split('\'')[1], Face: d.Message.Split(" has no ")[1].Split(" face")[0])));
    }

    /// <summary>
    ///     Proves that the order does not depend on the order of the requests: two libraries asked in opposite orders give
    ///     the same warnings.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_OrderOfTheRequests_DoesNotChangeTheReport()
    {
        // Arrange
        var first = new FontLibrary();
        var second = new FontLibrary();
        (string Family, int Weight, bool Italic)[] requests = [("Noto Sans", 300, false), ("Liberation Mono", 100, false), ("Noto Sans", 300, true), ("Montserrat", 200, true)];

        // Act
        foreach (var (family, weight, italic) in requests)
        {
            _ = first.Resolve(family, weight, italic);
        }

        foreach (var (family, weight, italic) in requests.Reverse())
        {
            _ = second.Resolve(family, weight, italic);
        }

        // Assert
        Assert.Equal(first.FaceFallbackReport().Select(d => d.Message), second.FaceFallbackReport().Select(d => d.Message));
    }

    /// <summary>
    ///     Proves that the standard cases never report: regular, bold, italic, and bold italic of every bundled family that
    ///     has them, asked for by the flags and by the weights 400 and 700 (the compiler asks for the flags and the weights
    ///     of the themes in these cases).
    /// </summary>
    [Theory]
    [InlineData("Liberation Sans")]
    [InlineData("Liberation Serif")]
    [InlineData("Liberation Mono")]
    [InlineData("Noto Sans")]
    [InlineData("Montserrat")]
    [InlineData("Arial")]
    [InlineData("monospace")]
    public void FontLibrary_FaceFallbackReport_StandardCasesOfBundledFamilies_ReportNothing(string family)
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        foreach (var bold in new[] { false, true })
        {
            foreach (var italic in new[] { false, true })
            {
                _ = library.Resolve(family, bold, italic);
                _ = library.Resolve(family, bold ? 700 : 400, italic);
                _ = library.ResolveList(family, bold, italic);
                _ = library.ResolveList($"\"{family}\", serif", bold ? 700 : 400, italic);
            }
        }

        // Assert
        Assert.Empty(library.FaceFallbackReport());
    }

    /// <summary>
    ///     Proves that the weights that Montserrat has (300, 400, 700, and 800 upright; 400 and 700 italic) are exact
    ///     requests and report nothing.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_MontserratFaces_ReportNothing()
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        foreach (var weight in new[] { 300, 400, 700, 800 })
        {
            _ = library.Resolve("Montserrat", weight, false);
        }

        foreach (var weight in new[] { 400, 700 })
        {
            _ = library.Resolve("Montserrat", weight, true);
        }

        // Assert
        Assert.Empty(library.FaceFallbackReport());
    }

    /// <summary>
    ///     Proves that a bold theme on a bundled family that lacks a face is reported correctly: Liberation Mono has no
    ///     Light face, and a request for 700 in an upright family is still exact.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_LiberationMonoLight_IsReportedAndBoldIsNot()
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        _ = library.Resolve("Liberation Mono", 700, false);
        _ = library.Resolve("Liberation Mono", 300, false);

        // Assert
        var diagnostic = Assert.Single(library.FaceFallbackReport());
        Assert.StartsWith("The font 'Liberation Mono' has no Light face; its Regular face is used instead.", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a custom family with a regular face only is reported when bold or italic text asks for it, and
    ///     that declaring the faces (even by naming the regular file for them) satisfies the request exactly.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_CustomFamilyWithoutBold_IsReportedUntilTheFaceIsDeclared()
    {
        // Arrange: Plain has a regular file only, Full names the same file for bold, italic, and bold italic
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteRegular(scratch.Path);
        var library = LoadLibrary(
            scratch.Path,
            new FontSpec("Plain", "regular.ttf", null, null, null),
            new FontSpec("Full", "regular.ttf", "regular.ttf", "regular.ttf", "regular.ttf"));

        // Act
        foreach (var family in new[] { "Plain", "Full" })
        {
            _ = library.Resolve(family, true, false);
            _ = library.Resolve(family, false, true);
            _ = library.Resolve(family, true, true);
            _ = library.Resolve(family, false, false);
        }

        // Assert: Plain answers the three requests with its regular face; Full answers all of them exactly
        Assert.Equal(
            [
                "The font 'Plain' has no Italic face; its Regular face is used instead.",
                "The font 'Plain' has no Bold face; its Regular face is used instead.",
                "The font 'Plain' has no Bold Italic face; its Regular face is used instead."
            ],
            library.FaceFallbackReport().Select(d => d.Message.Split(" Choose", StringSplitOptions.None)[0]));
    }

    /// <summary>
    ///     Proves that a family of the theme whose fonts could not be loaded is not reported here: the font problem was
    ///     reported when the fonts were loaded, and the bundled face that stands in for it is no answer to a request.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_UnusableFamily_IsNotReported()
    {
        // Arrange: a family whose only file is not a font
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "junk.ttf"), "this is not a font");
        var library = LoadLibrary(scratch.Path, new FontSpec("Broken", "junk.ttf", null, null, null));

        // Act: light text in a family that cannot be used
        var face = library.Resolve("Broken", 300, false);
        var again = library.Resolve("Broken", 700, true);

        // Assert: the stand-in face is drawn and nothing is reported for it
        Assert.NotNull(face);
        Assert.NotNull(again);
        Assert.Empty(library.FaceFallbackReport());
    }

    /// <summary>
    ///     Proves that the stand-in of an unusable family does not hide a later request for the same face of the real
    ///     family: the first request must not decide whether the others are reported.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_UnusableFamilyThenTheStandIn_StillReportsTheRealRequest()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "junk.ttf"), "this is not a font");
        var library = LoadLibrary(scratch.Path, new FontSpec("Broken", "junk.ttf", null, null, null));

        // Act: the stand-in first (Liberation Sans, weight 300), then the same request by its real name
        _ = library.Resolve("Broken", 300, false);
        _ = library.Resolve("Liberation Sans", 300, false);

        // Assert
        Assert.Contains("'Liberation Sans' has no Light face", Assert.Single(library.FaceFallbackReport()).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a character that a face lacks and another family of the fallback chain draws (Greek, an arrow, and an
    ///     emoji in Liberation Sans text) is no missing face: splitting and measuring text never reports.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_GlyphsFromAnotherFamilyOfTheChain_ReportNothing()
    {
        // Arrange
        var library = new FontLibrary();
        var face = library.Resolve("Montserrat", 300, false);

        // Act: text that Montserrat Light does not draw alone
        var runs = library.Split(face, "Alpha \u03B1\u03B2 arrow \u2192 emoji \U0001F600 end");
        var width = face.Measure("Alpha \u03B1\u03B2 arrow \u2192 emoji \U0001F600 end", 12);

        // Assert: more than one face draws the text, and nothing is reported
        Assert.True(runs.Count > 1);
        Assert.True(width > 0);
        Assert.Empty(library.FaceFallbackReport());
    }

    /// <summary>
    ///     Proves that the text of a picture is never reported: a CSS family list asks as CSS does, and the nearest face
    ///     (CSS Fonts Level 4) is the defined answer, whether the family is found (monospace in weight 600, Liberation Sans
    ///     in light, italic in a family without it) or not (a list with no known family gives the bundled sans-serif).
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_ListRequests_AreNeverReported()
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        var unknown = library.ResolveList("Segoe UI Light", 300, false);
        _ = library.ResolveList("sans-serif", 600, false);
        _ = library.ResolveList("monospace", 600, false);
        _ = library.ResolveList("monospace", 300, true);
        _ = library.ResolveList("\"Noto Sans\", sans-serif", 900, true);
        _ = library.ResolveList("Montserrat", 100, true);

        // Assert: the face is the nearest one, and nothing is reported
        Assert.NotNull(unknown);
        Assert.Equal("Liberation Sans", unknown.Family);
        Assert.Empty(library.FaceFallbackReport());
    }

    /// <summary>
    ///     Proves that the text of a picture does not change what a theme style reports: the same face asked for by a
    ///     list first, and then by a theme style, is one warning for the style, and asking by list again changes nothing.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_ListRequestNextToStyleRequest_DoesNotChangeTheReport()
    {
        // Arrange
        var styleOnly = new FontLibrary();
        var both = new FontLibrary();

        // Act: the list asks first and last, the style asks in between
        _ = both.ResolveList("Liberation Mono", 300, false);
        _ = both.Resolve("Liberation Mono", 300, false);
        _ = both.ResolveList("monospace", 300, false);
        _ = both.ResolveList("Liberation Mono", 600, true);
        _ = styleOnly.Resolve("Liberation Mono", 300, false);

        // Assert: one warning for the style request, identical with and without the pictures
        var diagnostic = Assert.Single(both.FaceFallbackReport());
        Assert.Equal(Assert.Single(styleOnly.FaceFallbackReport()).Message, diagnostic.Message);
        Assert.Contains("'Liberation Mono' has no Light face", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a library that knows the styles of its theme names the style that asked, with the file and the key in
    ///     the message and the file and the line of the key as the source and line of the diagnostic, however the request
    ///     is written (the family as the theme names it, or as the library resolves it).
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_StyleOfTheTheme_IsNamedInTheMessageAndTheLocation()
    {
        // Arrange: a style that asks for Light in Arial (a common name of Liberation Sans)
        var origins = new FaceOrigins();
        origins.Add(new FaceAsk("Arial", 300, false, new FaceOrigin("brand.theme.yaml", 12, "style 'heading-1'", "weight")));
        var library = new FontLibrary(faceOrigins: origins);

        // Act
        _ = library.Resolve("Liberation Sans", 300, false);
        _ = library.Resolve("Liberation Sans", 300, false);
        var diagnostic = Assert.Single(library.FaceFallbackReport());

        // Assert
        Assert.Equal(
            "The font 'Liberation Sans' has no Light face; its Regular face is used instead (theme 'brand.theme.yaml', style 'heading-1', key 'weight'). Choose a weight and style that the family has, or declare the face under 'fonts'.",
            diagnostic.Message);
        Assert.Equal("brand.theme.yaml", diagnostic.Source);
        Assert.Equal(12, diagnostic.Line);
    }

    /// <summary>
    ///     Proves that the first style in reading order that asks for a face is the one that is named, whatever the order of
    ///     the requests, and that the strong or emphasized text of a style is named by the style that it is in.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_StyleOrder_DecidesWhichStyleIsNamedAndDerivedTextNamesItsStyle()
    {
        // Arrange: two styles ask for Light Liberation Mono (the first one is named), and the body asks for Light Noto Sans
        var origins = new FaceOrigins();
        origins.Add(new FaceAsk("Liberation Mono", 300, false, new FaceOrigin("a.yaml", 3, "style 'code'", "weight")));
        origins.Add(new FaceAsk("Liberation Mono", 300, false, new FaceOrigin("a.yaml", 9, "style 'table'", "weight")));
        origins.Add(new FaceAsk("Noto Sans", 300, false, new FaceOrigin("a.yaml", 5, "style 'body'", "weight")));
        var forward = new FontLibrary(faceOrigins: origins);
        var backward = new FontLibrary(faceOrigins: origins);

        // Act: emphasis in the Light body asks for Light Italic, which Noto Sans lacks as well
        _ = forward.Resolve("Liberation Mono", 300, false);
        _ = forward.Resolve("Noto Sans", 300, true);
        _ = forward.Resolve("Noto Sans", 300, false);
        _ = backward.Resolve("Noto Sans", 300, false);
        _ = backward.Resolve("Noto Sans", 300, true);
        _ = backward.Resolve("Liberation Mono", 300, false);

        // Assert
        var report = forward.FaceFallbackReport();
        Assert.Equal(backward.FaceFallbackReport().Select(d => d.Message), report.Select(d => d.Message));
        Assert.Equal(
            [
                "The font 'Liberation Mono' has no Light face; its Regular face is used instead (theme 'a.yaml', style 'code', key 'weight').",
                "The font 'Noto Sans' has no Light face; its Regular face is used instead (theme 'a.yaml', style 'body', key 'weight').",
                "The font 'Noto Sans' has no Light Italic face; its Italic face is used instead (theme 'a.yaml', style 'body', key 'weight', for its strong or emphasized text)."
            ],
            report.Select(d => d.Message.Split(" Choose", StringSplitOptions.None)[0]));
        Assert.Equal([3, 5, 5], report.Select(d => d.Line!.Value));
    }

    /// <summary>
    ///     Proves that a span class that leaves the family to the surrounding text is named for the weight or slant that it
    ///     asks for, in any family, and that a request that no style states is reported without a place.
    /// </summary>
    [Fact]
    public void FontLibrary_FaceFallbackReport_SpanClassWithoutFamily_IsNamedAndUnknownRequestHasNoPlace()
    {
        // Arrange
        var origins = new FaceOrigins();
        origins.Add(new FaceAsk(null, 300, null, new FaceOrigin("theme.yaml", 7, "span class 'quiet'", "weight")));
        var library = new FontLibrary(faceOrigins: origins);

        // Act: the span asks for Light in Noto Sans, and a request that no style states asks for Thin
        _ = library.Resolve("Noto Sans", 300, false);
        _ = library.Resolve("Noto Sans", 100, false);
        var report = library.FaceFallbackReport();

        // Assert
        Assert.Equal(
            [
                "The font 'Noto Sans' has no Thin face; its Regular face is used instead. Choose a weight and style that the family has, or declare the face under 'fonts'.",
                "The font 'Noto Sans' has no Light face; its Regular face is used instead (theme 'theme.yaml', span class 'quiet', key 'weight'). Choose a weight and style that the family has, or declare the face under 'fonts'."
            ],
            report.Select(d => d.Message));
        Assert.Equal([null, "theme.yaml"], report.Select(d => d.Source));
        Assert.Equal([null, 7], report.Select(d => d.Line));
    }
}
