using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     System-level tests of the output folder (<c>--output-dir</c>) with the tool as a process, on a synthetic
///     documentation repository modeled on the two builds of the feature request: several collections that each have a title
///     page and a Pandoc defaults file importing one shared project from another folder, a local build that writes beside
///     each collection, and a CI build that writes outside the repository, both with <c>--file-access within</c>,
///     <c>--allow-root</c>, <c>--strict</c>, and <c>--meta</c>.
/// </summary>
[Collection("Sequential")]
public class OutputDirectoryIntegrationTests
{
    private readonly string _dllPath = Path.Join(AppContext.BaseDirectory, "DemaConsulting.PrintMark.Tool.dll");

    private static void Write(ScratchDirectory folder, string relative, string text)
    {
        var path = Path.Join(folder.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Writes the synthetic repository: the shared project with the naming template, a cover, contents, a body, and
    ///     revisions, and two collections with a title page, a chapter, and a defaults file that imports the shared project.
    /// </summary>
    /// <param name="folder">The folder that holds the repository.</param>
    private static void WriteRepository(ScratchDirectory folder)
    {
        Write(folder, "docs/theme/shared.yaml", "printmark: 1\noutput: \"{docnumber}-{version} {title} {subtitle} Rev {docrev}.pdf\"\nmetadata:\n  company: Acme Widgets Inc.\n  author: [{name: Alex Doe, role: Author}]\n  revisions:\n    - {version: \"1.2.3\", date: 2026-12-29, description: First release., author: Alex Doe}\nparts:\n  - {id: cover, kind: cover}\n  - {id: contents, kind: toc, title: Contents, start: next}\n  - {id: body, files: [\"${input-files}\"], start: next}\n  - {id: revisions, kind: revisions, start: next, toc: false}\n");
        foreach (var (collection, subtitle, docnumber) in new[] { ("overview", "Overview", "10020001"), ("design", "Software Design Document", "10020002") })
        {
            Write(folder, $"docs/{collection}/title.txt", $"---\ntitle: Acme Widget Library\nsubtitle: {subtitle}\ndocnumber: \"{docnumber}\"\ndocrev: A\n---\n");
            Write(folder, $"docs/{collection}/chapter.md", $"# {subtitle}\n\nThe Acme Widget Library builds widgets.\n");
            Write(folder, $"docs/{collection}/definition.yaml", "input-files: [title.txt, chapter.md]\nx-printmark: {project: ../theme/shared.yaml, base: defaults-file}\n");
        }
    }

    private static string AllText(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return PdfFile.AllText(document);
    }

    /// <summary>
    ///     Test the local build of the feature request: every collection writes its PDF file to its own
    ///     <c>generated</c> folder inside the repository, the file name is made by the shared project from the metadata
    ///     (the front matter and <c>--meta</c>), the log is written beside it, nothing lands in the folder of the shared
    ///     project, and the file has the metadata of its document.
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputDir_LocalBuild_EachCollectionWritesItsNamedFileBesideItself()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        WriteRepository(folder);

        // Act
        var overview = Runner.RunSeparately(out var overviewOut, out var overviewError, folder.Path, "dotnet", _dllPath, "docs/overview/definition.yaml", "--meta", "version=1.2.3", "--meta", "date=2026-12-29", "--file-access", "within", "--allow-root", "docs", "--allow-root", ".", "--strict", "--output-dir", "docs/overview/generated", "--log", "docs/overview/generated/printmark.log");
        var design = Runner.RunSeparately(out _, out var designError, folder.Path, "dotnet", _dllPath, "docs/design/definition.yaml", "--meta", "version=1.2.3", "--meta", "date=2026-12-29", "--file-access", "within", "--allow-root", "docs", "--allow-root", ".", "--strict", "--output-dir", "docs/design/generated", "--log", "docs/design/generated/printmark.log");

        // Assert: success without a report
        Assert.Equal([0, 0], [overview, design]);
        Assert.DoesNotContain("Warning", overviewError + designError, StringComparison.Ordinal);
        Assert.DoesNotContain("Error", overviewError + designError, StringComparison.Ordinal);

        // Assert: the exact names, in the folders of the collections, and nothing in the folder of the shared project
        var overviewFile = Path.Join(folder.Path, "docs", "overview", "generated", "10020001-1.2.3 Acme Widget Library Overview Rev A.pdf");
        var designFile = Path.Join(folder.Path, "docs", "design", "generated", "10020002-1.2.3 Acme Widget Library Software Design Document Rev A.pdf");
        Assert.True(File.Exists(overviewFile));
        Assert.True(File.Exists(designFile));
        Assert.DoesNotContain(Directory.GetFiles(Path.Join(folder.Path, "docs", "theme")), file => file.EndsWith(".pdf", StringComparison.Ordinal));
        Assert.Contains("10020001-1.2.3 Acme Widget Library Overview Rev A.pdf", overviewOut, StringComparison.Ordinal);

        // Assert: the log is beside the file, and the PDF file says what its name says
        Assert.Contains("Wrote ", File.ReadAllText(Path.Join(folder.Path, "docs", "overview", "generated", "printmark.log")), StringComparison.Ordinal);
        var text = AllText(File.ReadAllBytes(overviewFile));
        Assert.Contains("Acme Widget Library", text, StringComparison.Ordinal);
        Assert.Contains("Overview", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test the CI build of the feature request: the PDF file is written to a staging folder outside the repository and
    ///     outside the allowed roots, with the same file name, the log goes to a third folder, and the same input gives the
    ///     same bytes as the local build.
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputDir_CiBuild_WritesOutsideTheRepositoryAndTheRoots()
    {
        // Arrange: the repository, a staging folder, and a folder for logs, none of them below docs
        using var folder = ScratchDirectory.Create("printmark_test_");
        using var staging = ScratchDirectory.Create("printmark_staging_");
        using var logs = ScratchDirectory.Create("printmark_logs_");
        WriteRepository(folder);
        var log = Path.Join(logs.Path, "design-printmark.log");

        // Act
        var ci = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "docs/design/definition.yaml", "--meta", "version=1.2.3", "--meta", "date=2026-12-29", "--file-access", "within", "--allow-root", "docs", "--strict", "--output-dir", staging.Path, "--log", log);
        var local = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "docs/design/definition.yaml", "--meta", "version=1.2.3", "--meta", "date=2026-12-29", "--file-access", "within", "--allow-root", "docs", "--strict", "--output-dir", "docs/design/generated");

        // Assert: success, the name the shared project gives, and the log where it was asked for
        Assert.Equal([0, 0], [ci, local]);
        Assert.DoesNotContain("Error", error, StringComparison.Ordinal);
        var name = "10020002-1.2.3 Acme Widget Library Software Design Document Rev A.pdf";
        var staged = Path.Join(staging.Path, name);
        Assert.True(File.Exists(staged));
        Assert.Contains(name, File.ReadAllText(log), StringComparison.Ordinal);

        // Assert: the folder does not change the document
        Assert.Equal(File.ReadAllBytes(staged), File.ReadAllBytes(Path.Join(folder.Path, "docs", "design", "generated", name)));
    }

    /// <summary>
    ///     Test that a folder that does not exist is created (with the folders above it), that a subfolder in the template
    ///     is created below it, and that a field with a default names the file when the document has no value for it.
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputDir_MissingFolderAndSubfolderTemplate_AreCreated()
    {
        // Arrange: a native project whose template names a subfolder and has a default
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "printmark.yaml", "printmark: 1\noutput: \"{docnumber}/{title} {docrev|draft}.pdf\"\nfiles: [a.md]\nmetadata: {title: Widget Guide, docnumber: D-7}\n");
        Write(folder, "a.md", "# Guide\n");

        // Act
        var exit = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "printmark.yaml", "--output-dir", "build/pdf/new");

        // Assert
        Assert.Equal(0, exit);
        Assert.True(File.Exists(Path.Join(folder.Path, "build", "pdf", "new", "D-7", "Widget Guide draft.pdf")), error);
    }

    /// <summary>
    ///     Test that a template field without a value is a PM0012 error with exit code 1 and nothing is written, and that
    ///     a template with a parent folder is rejected, with the folder given.
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputDir_MissingFieldAndUnsafeTemplate_FailWithNothingWritten()
    {
        // Arrange: the repository without a version, and a project whose template leaves the folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        WriteRepository(folder);
        Write(folder, "escape.yaml", "printmark: 1\noutput: \"../escape.pdf\"\nfiles: [a.md]\n");
        Write(folder, "a.md", "# Guide\n");

        // Act
        var missing = Runner.RunSeparately(out _, out var missingError, folder.Path, "dotnet", _dllPath, "docs/overview/definition.yaml", "--output-dir", "out");
        var escape = Runner.RunSeparately(out _, out var escapeError, folder.Path, "dotnet", _dllPath, "escape.yaml", "--output-dir", "out");

        // Assert
        Assert.Equal([1, 1], [missing, escape]);
        Assert.Contains("PM0012", missingError, StringComparison.Ordinal);
        Assert.Contains("'{version}'", missingError, StringComparison.Ordinal);
        Assert.Contains("must be a relative path without '..'", escapeError, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Join(folder.Path, "out")));
        Assert.False(File.Exists(Path.Join(folder.Path, "escape.pdf")));
    }

    /// <summary>
    ///     Test that a project without <c>output</c> (a Pandoc defaults file with a title) and a folder is a PM0012 error
    ///     that names the missing <c>output</c>, with exit code 1 and the message that the project has errors and was not compiled, and that
    ///     nothing is written: the file is not named after the title, and the folder is not created.
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputDir_ProjectWithoutOutput_FailsWithNothingWritten()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "d/definition.yaml", "input-files: [a.md]\nmetadata: {title: Widget Handbook}\nx-printmark: {base: defaults-file}\n");
        Write(folder, "d/a.md", "Text.\n");

        // Act
        var exit = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "d/definition.yaml", "--output-dir", "out");

        // Assert
        Assert.Equal(1, exit);
        Assert.Contains("PM0012", error, StringComparison.Ordinal);
        Assert.Contains("the project has no 'output'", error, StringComparison.Ordinal);
        Assert.Contains("has errors and was not compiled", error, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Join(folder.Path, "out")));
        Assert.Empty(Directory.GetFiles(Path.Join(folder.Path, "d"), "*.pdf"));
    }

    /// <summary>
    ///     Test that Markdown files on the command line with a folder are a usage error with exit code 1 that points to
    ///     <c>--output</c> and to a project file, and that nothing is written: the file is not named after the title, and
    ///     the folder is not created.
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputDir_MarkdownFiles_IsAUsageErrorAndWritesNothing()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "guide.md", "# Plain Guide\n");

        // Act
        var plain = Runner.RunSeparately(out _, out var plainError, folder.Path, "dotnet", _dllPath, "guide.md", "--output-dir", "out");
        var strict = Runner.RunSeparately(out _, out var strictError, folder.Path, "dotnet", _dllPath, "guide.md", "--strict", "--meta", "version=1", "--output-dir", "out");

        // Assert
        Assert.Equal([1, 1], [plain, strict]);
        Assert.Contains("--output-dir holds the file that the 'output' of a project names", plainError, StringComparison.Ordinal);
        Assert.Contains("--output-dir holds the file that the 'output' of a project names", strictError, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Join(folder.Path, "out")));
    }

    /// <summary>
    ///     Test that <c>--output</c> together with <c>--output-dir</c> is a usage error with exit code 1 and no file and no
    ///     folder.
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputDir_WithOutput_IsAUsageErrorAndWritesNothing()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        WriteRepository(folder);

        // Act
        var conflict = Runner.RunSeparately(out _, out var conflictError, folder.Path, "dotnet", _dllPath, "docs/overview/definition.yaml", "--meta", "version=1", "--output-dir", "other", "--output", "x.pdf");

        // Assert
        Assert.Equal(1, conflict);
        Assert.Contains("--output and --output-dir cannot be used together", conflictError, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Join(folder.Path, "other")));
        Assert.False(File.Exists(Path.Join(folder.Path, "x.pdf")));
    }

    /// <summary>
    ///     Test that an empty <c>--output-dir</c> is a usage error with exit code 1 and nothing written.
    /// </summary>
    [Fact]
    public void PrintMarkTool_OutputDir_EmptyFolder_IsAUsageErrorAndWritesNothing()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        WriteRepository(folder);

        // Act
        var empty = Runner.RunSeparately(out _, out var emptyError, folder.Path, "dotnet", _dllPath, "docs/overview/definition.yaml", "--meta", "version=1", "--output-dir", "");

        // Assert
        Assert.Equal(1, empty);
        Assert.Contains("--output-dir requires a folder", emptyError, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(Path.Join(folder.Path, "docs", "theme"), "*.pdf"));
    }
}
