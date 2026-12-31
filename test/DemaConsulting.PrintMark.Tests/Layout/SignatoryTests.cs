using System.Text;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     System tests for the signatory blocks and the revision history: the groups of signers read from the metadata,
///     the table with a line to sign and date on, the roll over to further pages with the group heading and the column
///     header repeated, the empty state, the e-signature anchors, and the revision table, all read back from the finished PDF file.
/// </summary>
public class SignatoryTests
{
    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static string People(string prefix, int count, string indent = "    ")
    {
        var text = new StringBuilder();
        for (var i = 1; i <= count; i++)
        {
            text.Append(indent).Append("- {name: ").Append(prefix).Append(' ').Append(i).Append(", role: Role ").Append(i).Append(", company: Acme}\n");
        }

        return text.ToString();
    }

    private static PdfReadback Build(ScratchDirectory scratch, string project, out CompileResult result, bool compress = false)
    {
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, project);
        Assert.False(loaded.HasErrors, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = compress }).Compile(loaded, out result);
        return PdfReadback.Open(bytes);
    }

    private static PdfReadback Signatures(string metadata, string part = "{id: sign, kind: signatories}", string overrides = "", string? extraParts = null)
    {
        var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# Intro\n\nBody.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nmetadata:\n  title: Doc\n" + metadata + overrides + "parts:\n  - {id: body, files: [a.md]}\n  - " + part + "\n" + extraParts);
        try
        {
            return Build(scratch, "printmark.yaml", out _);
        }
        finally
        {
            scratch.Dispose();
        }
    }

    private static int Count(string text, string find) =>
        (text.Length - text.Replace(find, string.Empty, StringComparison.Ordinal).Length) / find.Length;

    private static int PageOf(PdfReadback pdf, string find) =>
        Enumerable.Range(0, pdf.PageCount).First(page => pdf.Text(page).Contains(find, StringComparison.Ordinal));

    /// <summary>
    ///     Proves that the signatories part lists the groups with their headings, the signers with their data, and a
    ///     signature line and a date line for each of them, and that the file stays accessible.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_Part_ListsGroupsSignersAndLines()
    {
        // Arrange / Act
        using var pdf = Signatures("  author: [{name: Ann Author, role: Writer, company: Acme}]\n  approver:\n" + People("Pat", 2));

        // Assert
        var page = PageOf(pdf, "Signatures");
        var text = pdf.FoldedText(page);
        Assert.Contains("Signatures Authors Name Role Company Signature Date Ann Author Writer Acme", text, StringComparison.Ordinal);
        Assert.Contains("Approvers Name Role Company Signature Date Pat 1 Role 1 Acme", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Reviewers", text, StringComparison.Ordinal);

        // Three signers: a signature line and a date line each
        var lines = pdf.Rectangles(page).Where(r => r.Height is > 0.7 and < 0.8 && r.Width < 200).ToList();
        Assert.Equal(6, lines.Count);
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Contains(pdf.Elements, e => e.Type == "TH" && e.Text == "Signature");
        Assert.Contains(pdf.Elements, e => e.Type == "TD" && e.Text == "Pat 2");
    }

    /// <summary>
    ///     Proves that a group with many signers rolls over to further pages, each of which starts with the group heading,
    ///     marked as continued, and the column header again, that the repeated copies are not part of the structure, and that
    ///     no signer is split.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_ManySigners_RollOverWithRepeatedHeadings()
    {
        // Arrange / Act
        using var pdf = Signatures("  approver:\n" + People("Pat", 40));

        // Assert
        var first = PageOf(pdf, "Signatures");
        Assert.True(pdf.PageCount >= first + 3, "40 signers need three or more pages");
        for (var page = first; page < pdf.PageCount; page++)
        {
            var text = pdf.FoldedText(page).Replace(" ", string.Empty, StringComparison.Ordinal);
            Assert.Contains(page == first ? "ApproversNameRoleCompanySignatureDate" : "Approvers(continued)NameRoleCompanySignatureDate", text, StringComparison.Ordinal);
            Assert.Equal(pdf.Lines(page).Count(l => l.Text.StartsWith("Pat ", StringComparison.Ordinal)), pdf.Rectangles(page).Count(r => r.Height is > 0.7 and < 0.8 && r.Width < 200 && r.Width > 80));
        }

        Assert.Equal(40, Enumerable.Range(first, pdf.PageCount - first).Sum(page => System.Text.RegularExpressions.Regex.Matches(pdf.Text(page), @"Role \d", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5)).Count));

        // The structure has the group heading once and one header row, however many pages carry the copy
        Assert.Single(pdf.Elements, e => e.Type == "P" && e.Text == "Approvers");
        Assert.Equal(5, pdf.Elements.Count(e => e.Type == "TH"));
        Assert.Equal(40, pdf.Elements.Count(e => e.Type == "TD" && e.Text.StartsWith("Pat ", StringComparison.Ordinal)));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a heading is never left alone at the bottom of a page: it stays with the column header and the first signer.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_GroupHeading_StaysWithItsFirstSigner()
    {
        // Arrange / Act: authors fill most of the page so that the next group does not fit below them
        using var pdf = Signatures("  author:\n" + People("Auth", 12) + "  approver:\n" + People("Pat", 3));

        // Assert: wherever the Approvers heading is, the first approver is on the same page
        var page = PageOf(pdf, "Approvers");
        Assert.Contains("Pat 1", pdf.Text(page), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that every signer has a signature anchor and a date anchor, exactly once, in signer order across the
    ///     groups, starting at the left end of its line, as small white artifact text that does not disturb accessibility.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_Anchors_AreOnTheLinesInSignerOrder()
    {
        // Arrange / Act
        using var pdf = Signatures("  author: [{name: A One}]\n  reviewer: [{name: R One}]\n  approver:\n" + People("Pat", 2));

        // Assert
        var page = PageOf(pdf, "Signatures");
        var text = pdf.Text(page);
        for (var n = 1; n <= 4; n++)
        {
            Assert.Equal(1, Count(text, $"\\s{n}\\"));
            Assert.Equal(1, Count(text, $"\\d{n}\\"));
        }

        Assert.True(text.IndexOf("\\s1\\", StringComparison.Ordinal) < text.IndexOf("\\s2\\", StringComparison.Ordinal));
        Assert.True(text.IndexOf("\\s3\\", StringComparison.Ordinal) < text.IndexOf("\\s4\\", StringComparison.Ordinal));

        // The first letter of an anchor is at the left end of a line, and the text sits on that line (above its top edge)
        var letters = pdf.Letters(page);
        var lines = pdf.Rectangles(page).Where(r => r.Height is > 0.7 and < 0.8 && r.Width < 200).ToList();
        var height = pdf.Document.Pages[page].MediaBox.Height;
        foreach (var anchor in new[] { "\\s1\\", "\\d2\\", "\\s4\\" })
        {
            var index = string.Concat(letters.Select(l => l.Text)).IndexOf(anchor, StringComparison.Ordinal);
            Assert.True(index >= 0, anchor);
            var letter = letters[index];
            var line = lines.OrderBy(l => Math.Round(Math.Abs(l.Left - letter.Bounds.Left))).ThenBy(l => Math.Abs(l.Top - (height - letter.Bounds.Bottom))).First();
            Assert.Equal(line.Left, letter.Bounds.Left, 0.6);
            Assert.True(height - letter.Bounds.Bottom <= line.Top + 1.5, "the anchor text is not below its line");
            Assert.Equal(3, letter.FontSize, 0.01);
        }

        // Artifacts: not in the structure, and the file is still accessible
        Assert.DoesNotContain(pdf.Elements, e => e.Text.Contains("\\s1\\", StringComparison.Ordinal));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the anchor patterns, the date anchor, and the switch of a part are honored.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_AnchorSettings_ChangePatternDateAndSwitch()
    {
        // Arrange
        var theme = "overrides:\n  signatories:\n    anchors: {signature: '/sig-{group}-{index}/', date: none}\n";

        // Act
        using var custom = Signatures("  approver:\n" + People("Pat", 2), overrides: theme);
        using var off = Signatures("  approver:\n" + People("Pat", 2), part: "{id: sign, kind: signatories, anchors: false}");

        // Assert
        var page = PageOf(custom, "Signatures");
        Assert.Contains("/sig-approvers-1/", custom.Text(page), StringComparison.Ordinal);
        Assert.Contains("/sig-approvers-2/", custom.Text(page), StringComparison.Ordinal);
        Assert.DoesNotContain("\\d1\\", custom.Text(page), StringComparison.Ordinal);
        Assert.DoesNotContain("\\s1\\", custom.Text(page), StringComparison.Ordinal);
        Assert.DoesNotContain("\\s1\\", off.Text(PageOf(off, "Signatures")), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the empty state: a group without signers prints its empty text (with fields), a group with
    ///     <c>show-empty: false</c> is left out, and naming the group in the part shows it anyway.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_EmptyGroup_PrintsTheEmptyText()
    {
        // Arrange
        var theme = """
            overrides:
              signatories:
                groups:
                  - {id: authors, key: author, heading: Authors}
                  - {id: approvers, key: approver, heading: Approvers, empty: "N/A - {justification|none given}"}
                  - {id: witnesses, key: witness, heading: Witnesses, show-empty: false}

            """;

        // Act
        using var hidden = Signatures("  author: [{name: A One}]\n  justification: Not needed for a draft.\n", overrides: theme);
        using var named = Signatures("  author: [{name: A One}]\n", part: "{id: sign, kind: signatories, groups: [approvers, witnesses]}", overrides: theme);

        // Assert
        var text = hidden.FoldedText(PageOf(hidden, "Signatures"));
        Assert.Contains("Approvers N/A - Not needed for a draft.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Witnesses", text, StringComparison.Ordinal);
        var namedText = named.FoldedText(PageOf(named, "Signatures"));
        Assert.Contains("Approvers N/A - none given", namedText, StringComparison.Ordinal);
        Assert.Contains("Witnesses N/A", namedText, StringComparison.Ordinal);
        Assert.DoesNotContain("Authors", namedText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the columns, their headers, and their order are configurable and that a list of plain names works.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_CustomColumns_AreHonored()
    {
        // Arrange
        var theme = """
            overrides:
              signatories:
                groups: [{id: approvers, key: approver, heading: Sign-off}]
                columns:
                  - {field: signature, header: Sign here, width: 60}
                  - {field: name, header: Who, width: 40}
                column-headers: true

            """;

        // Act
        using var pdf = Signatures("  approver: [Pat Plain, Quinn Quiet]\n", overrides: theme);

        // Assert: signature column first, then the name
        var page = PageOf(pdf, "Sign-off");
        var text = pdf.FoldedText(page);
        Assert.Contains("Sign-off Sign here Who", text, StringComparison.Ordinal);
        Assert.Contains("Pat Plain", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Company", text, StringComparison.Ordinal);
        var letters = pdf.Letters(page);
        var all = string.Concat(letters.Select(l => l.Text));
        Assert.True(letters[all.IndexOf("Sign here", StringComparison.Ordinal)].Bounds.Left < letters[all.IndexOf("Who", StringComparison.Ordinal)].Bounds.Left);
    }

    /// <summary>
    ///     Proves that the numbering of the signers counts over all groups of the theme even when a part shows only some of them.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_GroupFilter_KeepsDocumentWideNumbers()
    {
        // Arrange / Act
        using var pdf = Signatures("  author: [{name: A One}]\n  approver: [{name: P One}]\n", part: "{id: sign, kind: signatories, groups: [approvers]}");

        // Assert: the approver is signer 2 although the authors are not shown
        var text = pdf.Text(PageOf(pdf, "Signatures"));
        Assert.Contains("\\s2\\", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\\s1\\", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the revision history is a table of the revisions with its columns, that a multi-line description
    ///     keeps its lines, that the newest-first order works, and that the heading is in the outline.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Revisions_Part_PrintsTheTableAndTheHeading()
    {
        // Arrange
        var revisions = "  revisions:\n    - {version: \"1.0\", date: 2026-01-02, description: First release., author: Ann}\n    - version: \"1.1\"\n      date: 2026-02-03\n      description: |\n        Line one.\n        Line two.\n      author: Bob\n";

        // Act
        using var pdf = Signatures(revisions, part: "{id: rev, kind: revisions}");
        using var newest = Signatures(revisions, part: "{id: rev, kind: revisions}", overrides: "overrides:\n  revisions: {newest-first: true, title: Changes}\n");

        // Assert
        var page = PageOf(pdf, "Revision History");
        var text = pdf.FoldedText(page);
        Assert.Contains("Revision History Revision Date Description Author 1.0 2026-01-02 First release. Ann 1.1 2026-02-03 Line one. Line two. Bob", text, StringComparison.Ordinal);
        Assert.Contains(pdf.Document.Outline.Descendants(), item => item.Title == "Revision History");
        Assert.Empty(pdf.AccessibilityIssues);
        var newestText = newest.FoldedText(PageOf(newest, "Changes"));
        Assert.True(newestText.IndexOf("1.1 2026-02-03", StringComparison.Ordinal) < newestText.IndexOf("1.0 2026-01-02", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a long revision history continues on further pages with the header row repeated, and that a document
    ///     without revisions prints the empty text.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Revisions_ManyAndNone_RepeatHeaderAndShowEmptyText()
    {
        // Arrange
        var many = new StringBuilder("  revisions:\n");
        for (var i = 1; i <= 70; i++)
        {
            many.Append("    - {version: \"").Append(i).Append("\", date: 2026-01-01, description: Change ").Append(i).Append(", author: Ann}\n");
        }

        // Act
        using var pdf = Signatures(many.ToString(), part: "{id: rev, kind: revisions}");
        using var none = Signatures(string.Empty, part: "{id: rev, kind: revisions}");

        // Assert
        var first = PageOf(pdf, "Revision History");
        Assert.True(pdf.PageCount >= first + 2);
        Assert.Contains("RevisionDateDescriptionAuthor", pdf.FoldedText(pdf.PageCount - 1).Replace(" ", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Single(pdf.Elements, e => e.Type == "TH" && e.Text == "Description");
        Assert.Contains("No revisions recorded.", none.Text(PageOf(none, "Revision History")), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the signatories part and the revisions part are valid part kinds with their own keys and that a key of
    ///     another kind is reported.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_PartKeys_AreCheckedPerKind()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# A\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nparts:\n  - {id: a, files: [a.md]}\n  - {id: r, kind: revisions, groups: [x]}\n  - {id: s, kind: signatories, depth: 2}\n");

        // Act
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(project.HasErrors);
        Assert.Contains(project.Diagnostics, d => d.Message.Contains("'groups' is not valid for a part of kind 'revisions'", StringComparison.Ordinal));
        Assert.Contains(project.Diagnostics, d => d.Message.Contains("'depth' is not valid for a part of kind 'signatories'", StringComparison.Ordinal));
    }

    private const string IssueRows = "\"{group}  {signature-line:200pt}  Date {date-line:80pt}\", \"{name}{?, {role}}{?, {company}}\"";

    private static readonly DateTimeOffset FixedDate = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    /// <summary>
    ///     Writes the project of issue 60 (a body and a signatories part, a theme with a stacked layout and the given row
    ///     templates) and compiles it as the command of the issue does, with --strict.
    /// </summary>
    private static byte[] BuildIssue60(string rows, int approvers, out CompileResult result, bool strict = true, PdfALevel? pdfa = null)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "body.md", "# Release\n\nThe signers approve this release.\n");
        Write(
            scratch,
            "sign.theme.yaml",
            "printmark-theme: 1\nname: sign\nsignatories: {layout: stacked, groups: [{id: authors, key: author, heading: Author}, {id: approvers, key: approver, heading: Approver}], rows: [" + rows + "]}\n");
        Write(
            scratch,
            "printmark.yaml",
            "printmark: 1\ntheme: [sign.theme.yaml]\nmetadata:\n  title: Release Approval\n  author: [{name: Ada Quill, role: Lead Engineer, company: Quill Ltd}]\n"
            + (approvers == 0 ? string.Empty : "  approver:\n" + People("Approver Person", approvers, "    "))
            + "parts: [{id: body, files: [body.md]}, {id: sign, kind: signatories, start: next}]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = strict });
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return new PrintMarkCompiler(new CompileOptions { CompressStreams = false, CreationDate = FixedDate, PdfA = pdfa }).Compile(project, out result);
    }

    private static List<string> SigningLines(PdfReadback pdf) =>
        [.. Enumerable.Range(0, pdf.PageCount).SelectMany(page => pdf.Lines(page)).Select(line => line.Text).Where(text => text.Contains("Date", StringComparison.Ordinal))];

    /// <summary>
    ///     Proves the reproduction of issue 60, with 0, 1, and 25 approvers besides the one author: the build is strict clean, every
    ///     signing line of the stacked rows begins with the heading of the group of its signer (Author or Approver) and not
    ///     once per group, the signers keep their order, and the file is accessible.
    /// </summary>
    /// <param name="approvers">The number of approvers.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(25)]
    public void PrintMarkLibrary_Signatories_StackedGroupField_EverySigningLineBeginsWithItsGroup(int approvers)
    {
        // Arrange / Act
        var bytes = BuildIssue60(IssueRows, approvers, out var result);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Empty(result.Diagnostics);
        using var pdf = PdfReadback.Open(bytes);
        var lines = SigningLines(pdf);
        Assert.Equal(1 + approvers, lines.Count);
        Assert.StartsWith("Author", lines[0], StringComparison.Ordinal);
        Assert.All(lines.Skip(1), line => Assert.StartsWith("Approver", line, StringComparison.Ordinal));
        Assert.Equal(approvers, Count(string.Join('\n', Enumerable.Range(0, pdf.PageCount).Select(pdf.Text)), "Approver Person"));
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that the rows with <c>{group}</c>, <c>{index}</c>, and <c>{n}</c> give valid PDF/A-3 files at every level, that
    ///     the report of PDF/A and accessibility findings stays empty, that the numbers restart per group, and that two builds
    ///     give the same bytes.
    /// </summary>
    /// <param name="level">The PDF/A level.</param>
    [Theory]
    [InlineData(PdfALevel.A3a)]
    [InlineData(PdfALevel.A3b)]
    [InlineData(PdfALevel.A3u)]
    public void PrintMarkLibrary_Signatories_RowFields_PdfAAndAccessibilityPassAndAreDeterministic(PdfALevel level)
    {
        // Arrange
        const string rows = "\"{group} {index} (no. {n})  {signature-line:150pt}\", \"{name}\"";

        // Act
        var first = BuildIssue60(rows, 2, out var result, pdfa: level);
        var second = BuildIssue60(rows, 2, out _, pdfa: level);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.PdfAFinding or DiagnosticCodes.AccessibilityFinding || d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(first, second);
        using var pdf = PdfReadback.Open(first);
        var text = string.Join(' ', Enumerable.Range(0, pdf.PageCount).Select(pdf.FoldedText));
        Assert.Contains("Author 1 (no. 1)", text, StringComparison.Ordinal);
        Assert.Contains("Approver 1 (no. 2)", text, StringComparison.Ordinal);
        Assert.Contains("Approver 2 (no. 3)", text, StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a field no signer or metadata defines (the <c>{group.heading}</c> of the issue) is reported with PM0015:
    ///     information that leaves the build successful, and a warning with --strict that leaves it successful too (a
    ///     missing field is never an error).
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Signatories_StackedUnknownField_IsInfoAndWarnsInStrictMode()
    {
        // Arrange
        const string rows = "\"{group.heading}  {signature-line:200pt}  Date {date-line:80pt}\", \"{name}\"";

        // Act
        _ = BuildIssue60(rows, 1, out var lenient, strict: false);
        _ = BuildIssue60(rows, 1, out var strict, strict: true);

        // Assert
        Assert.True(lenient.Success);
        var warning = Assert.Single(lenient.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);
        Assert.Equal(DiagnosticSeverity.Info, warning.Severity);
        Assert.Contains("{group.heading}", warning.Message, StringComparison.Ordinal);
        Assert.True(strict.Success);
        Assert.Contains(strict.Diagnostics, d => d.Code == DiagnosticCodes.MissingField && d.Severity == DiagnosticSeverity.Warning);
        Assert.DoesNotContain(strict.Diagnostics, d => d.Code == DiagnosticCodes.MissingField && d.Severity == DiagnosticSeverity.Error);
    }
}
