using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     System-level tests of the project mode: the tool runs as a process in a working folder, so the path rules of
///     native projects (relative to the project file) and Pandoc defaults (relative to the working folder) are the real ones.
/// </summary>
[Collection("Sequential")]
public class ProjectIntegrationTests
{
    private readonly string _dllPath = Path.Join(AppContext.BaseDirectory, "DemaConsulting.PrintMark.Tool.dll");

    private static void Write(ScratchDirectory folder, string relative, string text)
    {
        var path = Path.Join(folder.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Test that a native project with a glob compiles in file order, with the metadata of --meta, reproducibly.
    /// </summary>
    [Fact]
    public void PrintMarkTool_NativeProject_GlobAndMeta_CompilesInOrderReproducibly()
    {
        // Arrange: a project in a subfolder; the working folder is the scratch folder
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "book/printmark.yaml", "printmark: 1\nfiles: [intro.md, \"chapters/*.md\"]\noutput: \"out/{title} {version}.pdf\"\nmetadata: {title: Book, version: \"1.0\"}\n");
        Write(folder, "book/intro.md", "# Intro\n\nIntro text.\n");
        Write(folder, "book/chapters/b.md", "# Bee\n\nSecond chapter.\n");
        Write(folder, "book/chapters/a.md", "# Ay\n\nFirst chapter.\n");

        // Act: build twice, with --meta overriding the version
        var first = Runner.RunInDirectory(out var console, folder.Path, "dotnet", _dllPath, "--project", "book/printmark.yaml", "--meta", "version=1.2.3");
        var firstBytes = File.ReadAllBytes(Path.Join(folder.Path, "book", "out", "Book 1.2.3.pdf"));
        var second = Runner.RunInDirectory(out _, folder.Path, "dotnet", _dllPath, "book/printmark.yaml", "--meta", "version=1.2.3");
        var secondBytes = File.ReadAllBytes(Path.Join(folder.Path, "book", "out", "Book 1.2.3.pdf"));

        // Assert: success, named from the fields, the chapters in glob order after the intro, identical rebuilds
        Assert.Equal(0, first);
        Assert.Equal(0, second);
        Assert.Contains("Wrote book/out/Book 1.2.3.pdf", console, StringComparison.Ordinal);
        Assert.Equal(firstBytes, secondBytes);
        using var document = PdfDocument.Open(firstBytes);
        Assert.Equal("Book", document.Info.Title);
        var text = PdfFile.AllText(document);
        Assert.True(text.IndexOf("Intro text.", StringComparison.Ordinal) < text.IndexOf("First chapter.", StringComparison.Ordinal));
        Assert.True(text.IndexOf("First chapter.", StringComparison.Ordinal) < text.IndexOf("Second chapter.", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that Pandoc defaults use working-folder paths, report their ignored keys, and that --strict makes them fail.
    /// </summary>
    [Fact]
    public void PrintMarkTool_PandocDefaults_WorkingFolderPathsAndStrict_WarnsOrFails()
    {
        // Arrange: the layout of this repository's documentation sets (paths relative to the repository root)
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/guide/definition.yaml", "input-files:\n  - docs/guide/title.txt\n  - docs/guide/intro.md\ntemplate: template.html\ntable-of-contents: true\nnumber-sections: true\nfilters:\n  - docs/filters/x.lua\n");
        Write(folder, "docs/guide/title.txt", "---\ntitle: Guide\nauthor: DEMA Consulting\nlang: en-US\n---\n");
        Write(folder, "docs/guide/intro.md", "# Intro\n\nHello.\n");

        // Act
        var lax = Runner.RunInDirectory(out var laxOutput, folder.Path, "dotnet", _dllPath, "docs/guide/definition.yaml", "-o", "out/guide.pdf");
        var strict = Runner.RunInDirectory(out var strictOutput, folder.Path, "dotnet", _dllPath, "docs/guide/definition.yaml", "-o", "out/strict.pdf", "--strict");

        // Assert: the template warning (PM0014) and the filters note, but a PDF; strict fails and writes nothing
        Assert.Equal(0, lax);
        Assert.Contains("Warning: docs/guide/definition.yaml", laxOutput, StringComparison.Ordinal);
        Assert.Contains("PM0014", laxOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("PM0017", laxOutput, StringComparison.Ordinal);
        Assert.Contains("Info:", laxOutput, StringComparison.Ordinal);
        using (var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "out", "guide.pdf"))))
        {
            Assert.Equal("Guide", document.Info.Title);
            Assert.Contains("1 Intro", PdfFile.AllText(document), StringComparison.Ordinal);
        }

        Assert.Equal(1, strict);
        Assert.Contains("Error: docs/guide/definition.yaml", strictOutput, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "out", "strict.pdf")));
    }

    /// <summary>
    ///     Test that a contained file scope refuses a project input outside its root, with an error and no output.
    /// </summary>
    [Fact]
    public void PrintMarkTool_FileAccessWithin_InputOutsideRoot_IsRefused()
    {
        // Arrange: the working folder is the project folder; the input is in its parent
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "work/printmark.yaml", "printmark: 1\nfiles: [../outside.md]\n");
        Write(folder, "outside.md", "secret\n");

        // Act
        var exit = Runner.RunInDirectory(
            out var output, Path.Join(folder.Path, "work"), "dotnet", _dllPath, "printmark.yaml", "-o", "o.pdf", "--file-access", "within");

        // Assert
        Assert.Equal(1, exit);
        Assert.Contains("outside.md", output, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "work", "o.pdf")));
    }

    /// <summary>
    ///     Test that a theme file given with --theme styles a plain Markdown compilation over the built-in theme, and that
    ///     an unknown key in the theme is reported with the file of the theme without stopping the document.
    /// </summary>
    [Fact]
    public void PrintMarkTool_ThemeOption_Provided_StylesTheDocumentAndReportsBadThemes()
    {
        // Arrange: a theme that numbers headings as 1-1 and a theme with an unknown key
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "a.md", "# One\n\n## Two\n\ntext\n");
        Write(folder, "good.theme.yaml", "printmark-theme: 1\nextends: default\nheading-numbers: {format: \"{1}-{2}\", depth: 2}\n");
        Write(folder, "bad.theme.yaml", "printmark-theme: 1\nextends: default\nbogus-key: 1\n");

        // Act
        var styled = Runner.RunInDirectory(out _, folder.Path, "dotnet", _dllPath, "a.md", "-o", "styled.pdf", "--theme", "good.theme.yaml", "--number-headings");
        var plain = Runner.RunInDirectory(out _, folder.Path, "dotnet", _dllPath, "a.md", "-o", "plain.pdf", "--number-headings");
        var bad = Runner.RunInDirectory(out var badOutput, folder.Path, "dotnet", _dllPath, "a.md", "-o", "bad.pdf", "--theme", "bad.theme.yaml");

        // Assert: the theme changes the numbers, and the bad theme is named in the report next to a finished document
        Assert.Equal(0, styled);
        Assert.Equal(0, plain);
        using (var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "styled.pdf"))))
        {
            Assert.Contains("1-1 Two", PdfFile.AllText(document), StringComparison.Ordinal);
        }

        using (var document = PdfDocument.Open(File.ReadAllBytes(Path.Join(folder.Path, "plain.pdf"))))
        {
            Assert.DoesNotContain("1-1 Two", PdfFile.AllText(document), StringComparison.Ordinal);
            Assert.Contains("1.1 Two", PdfFile.AllText(document), StringComparison.Ordinal);
        }

        Assert.Equal(0, bad);
        Assert.Contains("bad.theme.yaml", badOutput, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(folder.Path, "bad.pdf")));
    }

    /// <summary>
    ///     Test that the help text lists the project options.
    /// </summary>
    [Fact]
    public void PrintMarkTool_Help_ListsProjectOptions()
    {
        // Act
        var exit = Runner.Run(out var output, "dotnet", _dllPath, "--help");

        // Assert
        Assert.Equal(0, exit);
        foreach (var option in new[] { "--project", "--meta", "--strict", "--theme", "<project.yaml>" })
        {
            Assert.Contains(option, output, StringComparison.Ordinal);
        }
    }
}
