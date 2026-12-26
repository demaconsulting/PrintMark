using System.Text;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests for the stacked signatory rows that the reproductions of the issues of PrintMark 0.1.5 describe, compiled
///     as a project (a body and a signatories part, with a theme of its own) and read back from the finished PDF file.
/// </summary>
public class PrintMarkLibrarySignatoryRowTests
{
    private static readonly DateTimeOffset FixedDate = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private const string Groups = "groups: [{id: authors, key: author, heading: Author}, {id: approvers, key: approver, heading: Approver}]";

    private const string LabelRows = "rows: [\"{group}  {signature-line:200pt}  Date {date-line:80pt}\", \"{name}{?, {role}}{?, {company}}\"]";

    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static string People(string prefix, int count)
    {
        var text = new StringBuilder();
        for (var i = 1; i <= count; i++)
        {
            text.Append("    - {name: ").Append(prefix).Append(' ').Append(i.ToString("00", System.Globalization.CultureInfo.InvariantCulture)).Append(", role: Role ").Append(i).Append(", company: ACME}\n");
        }

        return text.ToString();
    }

    private static int Count(string text, string find) =>
        (text.Length - text.Replace(find, string.Empty, StringComparison.Ordinal).Length) / find.Length;

    /// <summary>
    ///     Writes the project of issue 64 (a body and a signatories part, a stacked theme whose rows start with the group
    ///     label) and compiles it as the command of the issue does, with --strict.
    /// </summary>
    /// <param name="signatories">The body of the <c>signatories</c> section of the theme, without the layout.</param>
    /// <param name="approvers">The number of approvers besides the one author.</param>
    /// <param name="result">Receives the result of the compilation.</param>
    /// <param name="pdfa">The PDF/A level, or null for none.</param>
    /// <param name="themeExtra">More top-level sections of the theme (such as <c>styles</c>), each line ending in a line feed.</param>
    /// <param name="strict">Whether the run is strict (as the command of the issue is).</param>
    private static byte[] BuildIssue64(string signatories, int approvers, out CompileResult result, PdfALevel? pdfa = null, string themeExtra = "", bool strict = true)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "body.md", "# Release\n\nThe signers approve this release.\n");
        Write(scratch, "sign.theme.yaml", "printmark-theme: 1\nname: sign\nsignatories:\n  layout: stacked\n  " + signatories.Replace("\n", "\n  ", StringComparison.Ordinal) + "\n" + themeExtra);
        Write(
            scratch,
            "printmark.yaml",
            "printmark: 1\ntheme: [sign.theme.yaml]\nmetadata:\n  title: Release Approval\n  author: [{name: Jane Doe, role: Lead Engineer, company: ACME}]\n  approver:\n"
            + People("Approver Person", approvers)
            + "parts: [{id: body, files: [body.md]}, {id: sign, kind: signatories, start: next}]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = strict });
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = FixedDate, PdfA = pdfa }).Compile(project, out result);
    }

    /// <summary>
    ///     Proves the reproduction of issue 64 with the headings off (two approvers and one author, strict): the build is
    ///     clean, the label of each group is in its rows only (Author once, Approver twice), no heading element is in the
    ///     tag tree above the groups, no text of a small size stands in for a hidden heading, and with the headings on the
    ///     labels appear twice for the first signer of each group, as the issue reports.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_Issue64Repro_HidesGroupHeadingsAndKeepsRowLabels()
    {
        // Arrange / Act
        var hidden = BuildIssue64("group-headings: false\n" + Groups + "\n" + LabelRows, 2, out var result);
        var shown = BuildIssue64(Groups + "\n" + LabelRows, 2, out var shownResult);

        // Assert: strict clean
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        Assert.Empty(shownResult.Diagnostics);

        // Assert: the labels are in the rows only
        using var pdf = PdfReadback.Open(hidden);
        var text = pdf.AllText;
        Assert.Equal(1, Count(text, "Author"));
        Assert.Equal(2, Count(text, "Approver Person"));
        Assert.Equal(2, Count(text.Replace("Approver Person", string.Empty, StringComparison.Ordinal), "Approver"));

        // Assert: nothing is a heading element, and every line that holds a label is drawn at a readable size
        Assert.DoesNotContain(pdf.Elements, element => element.Text is "Author" or "Approver");
        var lines = Enumerable.Range(0, pdf.PageCount).SelectMany(page => pdf.Lines(page)).Where(line => line.Text.StartsWith("Author", StringComparison.Ordinal) || line.Text.StartsWith("Approver", StringComparison.Ordinal)).ToList();
        Assert.Equal(3 + 2, lines.Count);
        Assert.All(lines, line => Assert.True(line.FontSize >= 8, $"{line.Text} at {line.FontSize}"));
        Assert.Empty(pdf.AccessibilityIssues);

        // Assert: with the headings on the first signer of each group shows its label twice
        using var withHeadings = PdfReadback.Open(shown);
        Assert.Equal(2, Count(withHeadings.AllText, "Author"));
        Assert.Equal(3, Count(withHeadings.AllText.Replace("Approver Person", string.Empty, StringComparison.Ordinal), "Approver"));
        Assert.Contains(withHeadings.Elements, element => element.Text == "Author");
    }

    /// <summary>
    ///     Proves that a group can choose its heading against the theme: with the headings off the approvers print theirs
    ///     (<c>show-heading: true</c>) and the authors do not, and with them on the authors hide theirs; the label of each
    ///     row is printed in both cases.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_GroupShowHeading_OverridesTheThemeForOneGroup()
    {
        // Arrange
        const string approversShown = "groups: [{id: authors, key: author, heading: Author}, {id: approvers, key: approver, heading: Approver, show-heading: true}]";
        const string authorsHidden = "groups: [{id: authors, key: author, heading: Author, show-heading: false}, {id: approvers, key: approver, heading: Approver}]";

        // Act
        var off = BuildIssue64("group-headings: false\n" + approversShown + "\n" + LabelRows, 1, out var offResult);
        var on = BuildIssue64(authorsHidden + "\n" + LabelRows, 1, out var onResult);

        // Assert
        Assert.Empty(offResult.Diagnostics);
        Assert.Empty(onResult.Diagnostics);
        using var offPdf = PdfReadback.Open(off);
        using var onPdf = PdfReadback.Open(on);
        Assert.Equal(1, Count(offPdf.AllText, "Author"));
        Assert.Equal(2, Count(offPdf.AllText.Replace("Approver Person", string.Empty, StringComparison.Ordinal), "Approver"));
        Assert.Equal(1, Count(onPdf.AllText, "Author"));
        Assert.Equal(2, Count(onPdf.AllText.Replace("Approver Person", string.Empty, StringComparison.Ordinal), "Approver"));
    }

    /// <summary>
    ///     Proves that a hidden heading is not drawn on the pages that continue a group: with 60 approvers and the headings
    ///     repeated (<c>repeat-headings: true</c>) no page has a "(continued)" heading, every approver is printed once and in
    ///     order, the label of every row is there, and with the headings on the same document does print the marker.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_HiddenHeadings_NoContinuedHeadingOnContinuationPages()
    {
        // Arrange
        const int approvers = 60;

        // Act
        var hidden = BuildIssue64("group-headings: false\nrepeat-headings: true\n" + Groups + "\n" + LabelRows, approvers, out var result);
        var shown = BuildIssue64("repeat-headings: true\n" + Groups + "\n" + LabelRows, approvers, out _);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(hidden);
        Assert.True(pdf.PageCount >= 3, "the approvers continue on further pages");
        Assert.DoesNotContain("continued", pdf.AllText, StringComparison.Ordinal);
        var names = System.Text.RegularExpressions.Regex.Matches(pdf.AllText, @"Approver Person (\d\d)", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5))
            .Select(match => int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))
            .ToList();
        Assert.Equal(Enumerable.Range(1, approvers), names);
        Assert.Equal(approvers, Count(pdf.AllText.Replace("Approver Person", string.Empty, StringComparison.Ordinal), "Approver"));
        Assert.Equal(1, Count(pdf.AllText, "Author"));
        Assert.Empty(pdf.AccessibilityIssues);

        // Assert: the control, with the headings on the marker is printed
        using var withHeadings = PdfReadback.Open(shown);
        Assert.Contains("Approver (continued)", withHeadings.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the hidden headings give valid PDF/A-3 files at every level, an empty report of accessibility findings,
    ///     and the same bytes for the same input.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_Signatories_HiddenHeadings_IsDeterministicPdfAAndPdfUA(PdfALevel level)
    {
        // Arrange
        const string signatories = "group-headings: false\n" + Groups + "\n" + LabelRows;

        // Act
        var first = BuildIssue64(signatories, 3, out var result, level);
        var second = BuildIssue64(signatories, 3, out _, level);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding || d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(first, second);
        using var pdf = PdfReadback.Open(first);
        Assert.Equal(1, Count(pdf.AllText, "Author"));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    private const string AlignedLabelRows = "rows: [\"{group:60pt}{signature-line:200pt}  Date {date-line:80pt}\", \"{gap:60pt}{name}{?, {role}}{?, {company}}\"]";

    /// <summary>
    ///     Reads the left edge of every signing line (a filled rectangle 200 points wide and thin) on every page, in order.
    /// </summary>
    private static List<double> SigningLineLefts(PdfReadback pdf) =>
        [.. Enumerable.Range(0, pdf.PageCount).SelectMany(page => pdf.Rectangles(page)).Where(rule => Math.Abs(rule.Width - 200) < 0.5 && rule.Height < 3).Select(rule => rule.Left)];

    /// <summary>
    ///     Reads the left edge of every line of text that starts with a prefix, on every page, in order.
    /// </summary>
    private static List<double> LinesStartingWith(PdfReadback pdf, string prefix) =>
        [.. Enumerable.Range(0, pdf.PageCount).SelectMany(page => pdf.Lines(page)).Where(line => line.Text.StartsWith(prefix, StringComparison.Ordinal)).Select(line => line.Left)];

    /// <summary>
    ///     Proves the reproduction of issue 65 (the project of issue 64 with two approvers, and the theme of the issue,
    ///     strict): the build is clean (a width on <c>{group:60pt}</c> is no unknown field), the signing line of the author and
    ///     of both approvers starts at the same place although "Author" is shorter than "Approver", the name row of the
    ///     issue stays at the left edge, and the variant <c>{gap:60pt}{name}</c> starts the name where the line starts.
    /// </summary>
    /// <param name="nameRow">The second row of the theme.</param>
    /// <param name="indented">Whether the name stands under the signing line.</param>
    [Theory]
    [InlineData("{name}{?, {role}}{?, {company}}", false)]
    [InlineData("{gap:60pt}{name}{?, {role}}{?, {company}}", true)]
    public void PrintMarkLibrary_Signatories_Issue65Repro_AlignsSigningLinesAndIndentsNameRows(string nameRow, bool indented)
    {
        // Arrange
        var rows = "rows: [\"{group:60pt}{signature-line:200pt}  Date {date-line:80pt}\", \"" + nameRow + "\"]";

        // Act
        var bytes = BuildIssue64(Groups + "\n" + rows, 2, out var result);

        // Assert: strict clean, and the lines of the author and the two approvers start at one place
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        var lines = SigningLineLefts(pdf);
        Assert.Equal(3, lines.Count);
        Assert.All(lines, left => Assert.Equal(lines[0], left, 3));

        // Assert: the names stand at the left edge, or under the line when the row has a gap of the width of the label
        var edge = lines[0] - 60;
        var jane = LinesStartingWith(pdf, "Jane Doe");
        var approvers = LinesStartingWith(pdf, "Approver Person");
        Assert.Single(jane);
        Assert.Equal(2, approvers.Count);
        Assert.All([.. jane, .. approvers], left => Assert.Equal(indented ? lines[0] : edge, left, 0));
        Assert.Contains("Jane Doe, Lead Engineer, ACME", pdf.FoldedAllText, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the alignment does not depend on the font or its size: with a row style of another size and with another
    ///     font family the signing lines start at 60 points from the left edge of the block in every row, and with a width in
    ///     <c>ch</c> they still start at the same place in every row.
    /// </summary>
    /// <param name="style">The row style.</param>
    /// <param name="width">The width of the label and the gap.</param>
    [Theory]
    [InlineData("{size: 8}", "60pt")]
    [InlineData("{size: 14}", "60pt")]
    [InlineData("{size: 12, bold: true}", "60pt")]
    [InlineData("{size: 8}", "9ch")]
    [InlineData("{size: 14}", "9ch")]
    public void PrintMarkLibrary_Signatories_WidthRows_KeepAlignmentWhenFontOrSizeChanges(string style, string width)
    {
        // Arrange
        var rows = $"rows: [\"{{group:{width}}}{{signature-line:200pt}}  Date {{date-line:80pt}}\", \"{{gap:{width}}}{{name}}\"]\nrow-style: sign";

        // Act
        var bytes = BuildIssue64(Groups + "\n" + rows, 2, out var result, themeExtra: "styles:\n  sign: " + style + "\n");

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        var lines = SigningLineLefts(pdf);
        Assert.Equal(3, lines.Count);
        Assert.All(lines, left => Assert.Equal(lines[0], left, 3));
        Assert.All(LinesStartingWith(pdf, "Approver Person"), left => Assert.Equal(lines[0], left, 0));
        if (width == "60pt")
        {
            Assert.Equal(lines[0] - 60, LinesStartingWith(pdf, "Author")[0], 0);
        }
    }

    /// <summary>
    ///     Proves that a label that is longer than its width wraps inside it and is never cut: with a 60-point column and a
    ///     long group label every word of the label is in the file, in order, on lines that stay inside the column, the
    ///     label takes more than one line, and the signing line starts where the one of a short label starts.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_Issue65Repro_LongGroupLabel_WrapsInsideItsColumn()
    {
        // Arrange
        const string label = "Chief Approving Officer Group";
        var groups = "groups: [{id: authors, key: author, heading: Author}, {id: approvers, key: approver, heading: " + label + "}]";

        // Act
        var bytes = BuildIssue64("group-headings: false\n" + groups + "\n" + AlignedLabelRows, 2, out var result);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(2, Count(pdf.FoldedAllText, label));
        var lines = SigningLineLefts(pdf);
        Assert.Equal(3, lines.Count);
        Assert.All(lines, left => Assert.Equal(lines[0], left, 3));
        var edge = lines[0] - 60;
        var wrapped = Enumerable.Range(0, pdf.PageCount).SelectMany(page => pdf.Lines(page))
            .Where(line => line.Text is "Chief" or "Approving" or "Officer" or "Group" or "Chief Approving")
            .ToList();
        Assert.True(wrapped.Count >= 2 * 2, "each label takes more than one line");
        Assert.All(wrapped, line => Assert.InRange(line.Right, edge, edge + 60.5));
        Assert.True(wrapped.Select(line => Math.Round(line.Top)).Distinct().Count() >= 4);
    }

    /// <summary>
    ///     Proves that a malformed width gives PM0016: a warning that leaves the build successful without --strict, an error
    ///     with --strict, and that without --strict the signers are all printed (the field without a width), so nothing is
    ///     dropped.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_BadWidth_IsWarningWithoutStrictAndErrorWithStrict()
    {
        // Arrange
        const string signatories = Groups + "\nrows: [\"{group:60xx}{signature-line:200pt}\", \"{gap:-5pt}{name}\"]";

        // Act
        var lenient = BuildIssue64(signatories, 2, out var warned, strict: false);
        _ = BuildIssue64(signatories, 2, out var strict);

        // Assert
        Assert.True(warned.Success, string.Join("; ", warned.Diagnostics.Select(d => d.Message)));
        var warnings = warned.Diagnostics.Where(d => d.Code == DiagnosticCodes.BadField).ToList();
        Assert.Equal(2, warnings.Count);
        Assert.All(warnings, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.DoesNotContain(warned.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);
        using var pdf = PdfReadback.Open(lenient);
        Assert.Contains("Approver Person 01", pdf.AllText, StringComparison.Ordinal);
        Assert.Contains("Approver Person 02", pdf.AllText, StringComparison.Ordinal);
        Assert.Contains("Jane Doe", pdf.AllText, StringComparison.Ordinal);
        Assert.False(strict.Success);
        Assert.Equal(2, strict.Diagnostics.Count(d => d.Code == DiagnosticCodes.BadField && d.Severity == DiagnosticSeverity.Error));
    }

    /// <summary>
    ///     Proves that the rows with widths give valid PDF/A-3 files at every level, an empty report of accessibility
    ///     findings, the same bytes for the same input, and the same structure (one paragraph for each row) as the rows
    ///     without widths.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_Signatories_WidthRows_AreDeterministicPdfAAndPdfUA(PdfALevel level)
    {
        // Arrange
        const string signatories = "group-headings: false\n" + Groups + "\n" + AlignedLabelRows;

        // Act
        var first = BuildIssue64(signatories, 3, out var result, level);
        var second = BuildIssue64(signatories, 3, out _, level);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding || d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(first, second);
        using var pdf = PdfReadback.Open(first);
        Assert.Equal(4, SigningLineLefts(pdf).Count);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that no signer is dropped when the rows with widths run over several pages: with 40 approvers every one of
    ///     the 41 signers is printed once, in order, and the signing lines of all of them start at the same place on every
    ///     page.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_PartWith40Approvers_WidthRows_NoSignerDropped()
    {
        // Arrange
        const int approvers = 40;

        // Act
        var bytes = BuildIssue64("group-headings: false\nrepeat-headings: true\n" + Groups + "\n" + AlignedLabelRows, approvers, out var result);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        Assert.True(pdf.PageCount >= 3);
        var names = System.Text.RegularExpressions.Regex.Matches(pdf.AllText, @"Approver Person (\d\d)", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5))
            .Select(match => int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))
            .ToList();
        Assert.Equal(Enumerable.Range(1, approvers), names);
        Assert.Equal(1, Count(pdf.AllText, "Jane Doe"));
        var lines = SigningLineLefts(pdf);
        Assert.Equal(approvers + 1, lines.Count);
        Assert.All(lines, left => Assert.Equal(lines[0], left, 3));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Reads the lines of text of the body size (not the invisible anchors of the signing lines, which stand on the line of
    ///     their label in a small size) of every page, in order, with the left and the right edge of the ink.
    /// </summary>
    private static List<(string Text, double Left, double Right)> InkLines(PdfReadback pdf)
    {
        var result = new List<(string Text, double Left, double Right)>();
        foreach (var page in Enumerable.Range(0, pdf.PageCount))
        {
            var text = new StringBuilder();
            double left = 0, right = 0, bottom = 0;
            var any = false;

            void Flush()
            {
                if (any)
                {
                    result.Add((text.ToString().Trim(), left, right));
                }

                text.Clear();
                any = false;
            }

            foreach (var letter in pdf.Letters(page).Where(letter => letter.FontSize >= 6))
            {
                if (any && Math.Abs(letter.Bounds.Bottom - bottom) > 1)
                {
                    Flush();
                }

                if (!any)
                {
                    bottom = letter.Bounds.Bottom;
                    left = letter.Bounds.Left;
                    right = letter.Bounds.Right;
                    any = true;
                }

                text.Append(letter.Text);
                if (!string.IsNullOrWhiteSpace(letter.Text))
                {
                    left = Math.Min(left, letter.Bounds.Left);
                    right = Math.Max(right, letter.Bounds.Right);
                }
            }

            Flush();
        }

        return result;
    }

    /// <summary>
    ///     Proves the reproduction of issue 84 (the project of issue 64 with two approvers, the theme of the issue with
    ///     <c>{group:80pt:right}</c>, strict): the build is clean, "Author" and "Approver" end at the same place, which is the
    ///     start of the signing line, and the signing line of the author and of both approvers starts at the same place.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_Issue84Repro_RightAlignsLabelsAndKeepsLinesAligned()
    {
        // Arrange
        const string signatories = "group-headings: false\n" + Groups + "\nrows: [\"{group:80pt:right}{signature-line:200pt}\"]";

        // Act
        var bytes = BuildIssue64(signatories, 2, out var result);

        // Assert: strict clean (the alignment is no unknown field and no malformed width)
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        var lines = SigningLineLefts(pdf);
        Assert.Equal(3, lines.Count);
        Assert.All(lines, left => Assert.Equal(lines[0], left, 3));

        // Assert: both labels end at the start of the signing line, although "Author" is shorter than "Approver"
        var labels = InkLines(pdf).Where(line => line.Text is "Author" or "Approver").ToList();
        Assert.Equal(3, labels.Count);
        Assert.All(labels, label => Assert.InRange(label.Right, lines[0] - 0.5, lines[0] + 0.5));
        Assert.True(labels[0].Left > labels[1].Left, "the shorter label starts further right");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that <c>center</c> puts the label in the middle of its width, and that <c>left</c> and no word keep the label
    ///     at the left edge of the width as before, with the signing lines at the same place in all three.
    /// </summary>
    /// <param name="align">The alignment suffix of the field.</param>
    /// <param name="shift">Where the middle of the label stands in the 80 points: 0.5 for center, 0 for the left edge.</param>
    [Theory]
    [InlineData(":center", 0.5)]
    [InlineData(":left", 0.0)]
    [InlineData("", 0.0)]
    public void PrintMarkLibrary_Signatories_RowAlign_CenterAndDefault_PlaceTheLabelInItsWidth(string align, double shift)
    {
        // Arrange
        var signatories = "group-headings: false\n" + Groups + "\nrows: [\"{group:80pt" + align + "}{signature-line:200pt}\"]";

        // Act
        var bytes = BuildIssue64(signatories, 2, out var result);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        var lines = SigningLineLefts(pdf);
        Assert.Equal(3, lines.Count);
        Assert.All(lines, left => Assert.Equal(lines[0], left, 3));
        var labels = InkLines(pdf).Where(line => line.Text is "Author" or "Approver").ToList();
        Assert.Equal(3, labels.Count);
        Assert.All(labels, label =>
        {
            var width = label.Right - label.Left;
            Assert.InRange(label.Left, (lines[0] - 80) + (shift * (80 - width)) - 0.5, (lines[0] - 80) + (shift * (80 - width)) + 0.5);
        });
    }

    /// <summary>
    ///     Proves that a label that wraps inside its width is aligned line by line: with a 60-point width and
    ///     <c>right</c> every line of the long label ends at the start of the signing line, and every word is in the file.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_RowAlign_WrappedLabel_IsAlignedLineByLine()
    {
        // Arrange
        const string label = "Chief Approving Officer Group";
        var groups = "groups: [{id: authors, key: author, heading: Author}, {id: approvers, key: approver, heading: " + label + "}]";
        const string rows = "rows: [\"{group:60pt:right}{signature-line:200pt}\"]";

        // Act
        var bytes = BuildIssue64("group-headings: false\n" + groups + "\n" + rows, 2, out var result);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(2, Count(pdf.FoldedAllText, label));
        var lines = SigningLineLefts(pdf);
        Assert.Equal(3, lines.Count);
        var wrapped = InkLines(pdf)
            .Where(line => line.Text is "Chief" or "Approving" or "Officer" or "Group" or "Chief Approving")
            .ToList();
        Assert.True(wrapped.Count >= 4, "each long label takes more than one line");
        Assert.All(wrapped, line => Assert.InRange(line.Right, lines[0] - 0.5, lines[0] + 0.5));
    }

    /// <summary>
    ///     Proves that an alignment word that is not <c>left</c>, <c>center</c>, or <c>right</c> gives PM0016: a warning that
    ///     leaves the build successful without --strict, an error with --strict, and that without --strict every label is
    ///     printed at the left edge of its width, so nothing is dropped.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_BadAlignment_IsWarningWithoutStrictAndErrorWithStrict()
    {
        // Arrange
        const string signatories = "group-headings: false\n" + Groups + "\nrows: [\"{group:80pt:middle}{signature-line:200pt}\"]";

        // Act
        var lenient = BuildIssue64(signatories, 2, out var warned, strict: false);
        _ = BuildIssue64(signatories, 2, out var strict);

        // Assert
        Assert.True(warned.Success, string.Join("; ", warned.Diagnostics.Select(d => d.Message)));
        var warning = Assert.Single(warned.Diagnostics, d => d.Code == DiagnosticCodes.BadField);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("middle", warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(warned.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);
        using var pdf = PdfReadback.Open(lenient);
        var lines = SigningLineLefts(pdf);
        Assert.Equal(3, lines.Count);
        var labels = InkLines(pdf).Where(line => line.Text is "Author" or "Approver").ToList();
        Assert.Equal(3, labels.Count);
        Assert.All(labels, text => Assert.InRange(text.Left, (lines[0] - 80) - 0.5, (lines[0] - 80) + 0.5));
        Assert.False(strict.Success);
        Assert.Single(strict.Diagnostics, d => d.Code == DiagnosticCodes.BadField && d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>
    ///     Proves that the rows with aligned fields give valid PDF/A-3 files at every level, an empty report of accessibility
    ///     findings, and the same bytes for the same input.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_Signatories_RowAlign_AreDeterministicPdfAAndPdfUA(PdfALevel level)
    {
        // Arrange
        const string signatories = "group-headings: false\n" + Groups + "\nrows: [\"{group:80pt:right}{signature-line:200pt}  Date {date-line:80pt}\", \"{gap:80pt}{name:100pt:center}\"]";

        // Act
        var first = BuildIssue64(signatories, 3, out var result, level);
        var second = BuildIssue64(signatories, 3, out _, level);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding || d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(first, second);
        using var pdf = PdfReadback.Open(first);
        Assert.Equal(4, SigningLineLefts(pdf).Count);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Writes the project of issue 66 (a cover whose approvals box holds one author and many approvers, then a body part)
    ///     and compiles it as the command of the issue does, with --strict.
    /// </summary>
    /// <param name="signatories">The body of the <c>signatories</c> section of the theme, after the layout and the row.</param>
    /// <param name="approvers">The number of approvers besides the one author.</param>
    /// <param name="result">Receives the result of the compilation.</param>
    /// <param name="pdfa">The PDF/A level, or null for none.</param>
    /// <param name="layerExtra">More keys of the layer, written with a leading comma, or empty.</param>
    private static byte[] BuildIssue66(string signatories, int approvers, out CompileResult result, PdfALevel? pdfa = null, string layerExtra = "")
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "body.md", "# Body\n\nText.\n");
        Write(
            scratch,
            "cover.theme.yaml",
            "printmark-theme: 1\nname: cover-test\npage-templates:\n  cover:\n    layers:\n"
            + "      - {id: title, kind: text, box: {left: 72, right: 72, top: 150, height: 60}, align: center, text: [\"{title}\"]}\n"
            + "      - {id: approvals, kind: signatories, box: {left: 1.25in, right: 1.25in, top: 230, bottom: 66, height: auto}, title: \"Approvals:\", border: {color: \"#333333\", width: 0.75}" + layerExtra + "}\n"
            + "defaults: {parts: {cover: cover}}\n"
            + "signatories: {layout: stacked, rows: [\"{name}  {signature-line:200pt}\"]" + signatories + "}\n");
        Write(
            scratch,
            "printmark.yaml",
            "printmark: 1\ntheme: [cover.theme.yaml]\nmetadata:\n  title: Demo Cover Title\n  author: [Jane Doe]\n  approver:\n"
            + People("Approver", approvers)
            + "parts:\n  - {id: cover, kind: cover}\n  - {id: body, files: [body.md], start: next}\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true });
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = FixedDate, PdfA = pdfa }).Compile(project, out result);
    }

    /// <summary>
    ///     Proves the reproduction of issue 66 (the cover of the issue with one author and 40 approvers, strict): the build is
    ///     clean, the cover has the plain title, every page that continues the layer (pages 2 and 3 of the issue, and the
    ///     last of them) starts with "Approvals: (continued)" followed by the heading of the group, the body page has no
    ///     title, and the structure has the title of the first continuation page once.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_Issue66Repro_TitleOnEveryContinuationPage()
    {
        // Arrange / Act
        var bytes = BuildIssue66(string.Empty, 40, out var result);

        // Assert: strict clean
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        Assert.True(pdf.PageCount >= 4, $"{pdf.PageCount} pages");

        // Assert: the cover, then every continuation page starts with the title, then the body without it
        var last = pdf.PageCount - 1;
        Assert.StartsWith("Demo Cover Title Approvals: Authors", pdf.FoldedText(0), StringComparison.Ordinal);
        for (var page = 1; page < last; page++)
        {
            Assert.StartsWith("Approvals: (continued)", pdf.FoldedText(page), StringComparison.Ordinal);
            Assert.Equal(1, Count(pdf.Text(page), "Approvals: (continued)"));
        }

        Assert.DoesNotContain("Approvals", pdf.Text(last), StringComparison.Ordinal);
        Assert.Contains("Body", pdf.FoldedText(last), StringComparison.Ordinal);
        Assert.Equal(last - 1, Count(pdf.AllText, "Approvals: (continued)"));

        // Assert: the headings repeat under the title, and the structure has the title once (the repeats are artifacts)
        Assert.Contains("Approvals:(continued)Approvers(continued)", pdf.FoldedText(2).Replace(" ", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Single(pdf.Elements, element => element.Type == "P" && element.Text == "Approvals: (continued)");
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that no approver is dropped or repeated by the repeated title: the author and the 40 approvers of the cover
    ///     each appear once, in order, over the cover and its continuation pages.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_Issue66Repro_Cover40Approvers_EveryApproverOnceInOrder()
    {
        // Arrange / Act
        var bytes = BuildIssue66(string.Empty, 40, out var result);

        // Assert
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        var names = System.Text.RegularExpressions.Regex.Matches(pdf.AllText, @"Approver (\d\d)", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5))
            .Select(match => int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))
            .ToList();
        Assert.Equal(Enumerable.Range(1, 40), names);
        Assert.Equal(1, Count(pdf.AllText, "Jane Doe"));
        Assert.Equal(41, SigningLineLefts(pdf).Count);
    }

    /// <summary>
    ///     Proves the variant that the issue names as its impact: with the group headings hidden, every continuation page still
    ///     starts with the title (it was the only heading, and the later pages had none), no page has a group heading, and
    ///     the layer's <c>continuation-title</c> is the text that every page repeats when the layer names one.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_Issue66Repro_HiddenGroupHeadings_TitleStillOnEveryContinuationPage()
    {
        // Arrange / Act
        var hidden = BuildIssue66(", group-headings: false", 40, out var result);
        var named = BuildIssue66(string.Empty, 40, out var namedResult, layerExtra: ", continuation-title: \"Approvals, signatures\"");

        // Assert
        Assert.Empty(result.Diagnostics);
        Assert.Empty(namedResult.Diagnostics);
        using var pdf = PdfReadback.Open(hidden);
        var last = pdf.PageCount - 1;
        Assert.True(last >= 3, $"{pdf.PageCount} pages");
        for (var page = 1; page < last; page++)
        {
            Assert.StartsWith("Approvals:(continued)Approver", pdf.FoldedText(page).Replace(" ", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
            Assert.DoesNotContain("Approvers", pdf.Text(page), StringComparison.Ordinal);
        }

        using var override66 = PdfReadback.Open(named);
        for (var page = 1; page < override66.PageCount - 1; page++)
        {
            Assert.StartsWith("Approvals, signatures", override66.FoldedText(page), StringComparison.Ordinal);
        }

        Assert.DoesNotContain("Approvals: (continued)", override66.AllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the repeated title gives valid PDF/A-3 files at every level, an empty report of accessibility findings,
    ///     and the same bytes for the same input.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_Signatories_TitleRepeat_IsDeterministicPdfAAndPdfUA(PdfALevel level)
    {
        // Arrange / Act
        var first = BuildIssue66(string.Empty, 40, out var result, level);
        var second = BuildIssue66(string.Empty, 40, out _, level);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding || d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(first, second);
        using var pdf = PdfReadback.Open(first);
        Assert.StartsWith("Approvals: (continued)", pdf.FoldedText(2), StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }
}
