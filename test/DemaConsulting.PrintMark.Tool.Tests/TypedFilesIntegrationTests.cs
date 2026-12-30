using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     System-level tests of the typed files of a project, with the tool as a process: a project of Markdown, code, text,
///     and picture files and an included file compiles with <c>--file-access within --allow-root docs --strict</c> and the
///     same bytes twice, a mistake in an entry is reported with the file and the line of the entry, and a file outside the
///     allowed roots is refused for an entry and for an include, which is an error with <c>--strict</c> that writes no file.
/// </summary>
[Collection("Sequential")]
public class TypedFilesIntegrationTests
{
    private readonly string _dllPath = Path.Join(AppContext.BaseDirectory, "DemaConsulting.PrintMark.Tool.dll");

    private static void Write(ScratchDirectory folder, string relative, string text)
    {
        var path = Path.Join(folder.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Test that a project that lists Markdown, a C file, a VHDL file, a log, a diagram, and a file that a fence includes
    ///     compiles with the confinement and strict rules of the issue with nothing reported, has the listings with their
    ///     captions and the figure in the PDF file, and gives the same bytes on a second build.
    /// </summary>
    [Fact]
    public void PrintMarkTool_TypedFiles_WithinAndStrict_ComposeAndRebuildIdentically()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/printmark.yaml", "printmark: 1\nmetadata: {title: Typed, date: 2026-01-01}\nfiles:\n  - intro.md\n  - {path: src/hello.c, caption: \"Hello in C\", label: \"lst:hello\", line-numbers: true}\n  - {path: rtl/blink.vhd, caption: \"Blinker\"}\n  - build.log\n  - {path: flow.mmd, caption: \"The flow\"}\n");
        Write(folder, "docs/intro.md", "# Intro\n\nSee @lst:hello.\n\n```cpp {include=\"src/util.hpp\" caption=\"Utility\"}\n```\n");
        Write(folder, "docs/src/hello.c", "#include <stdio.h>\nint main(void) { puts(\"hi\"); return 0; }\n");
        Write(folder, "docs/src/util.hpp", "template <typename T> T twice(T v) { return v + v; }\n");
        Write(folder, "docs/rtl/blink.vhd", "entity blink is port (clk : in std_logic; led : out std_logic); end blink;\n");
        Write(folder, "docs/build.log", "compiled 3 files\n");
        Write(folder, "docs/flow.mmd", "graph TD; A-->B;\n");

        // Act
        var first = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "out.pdf");
        var second = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "docs/printmark.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "again.pdf");

        // Assert: success, nothing reported, the same bytes
        Assert.Equal([0, 0], [first, second]);
        Assert.DoesNotContain("Warning", error, StringComparison.Ordinal);
        Assert.DoesNotContain("Error", error, StringComparison.Ordinal);
        var bytes = File.ReadAllBytes(Path.Join(folder.Path, "out.pdf"));
        Assert.Equal(bytes, File.ReadAllBytes(Path.Join(folder.Path, "again.pdf")));

        // Assert: the content of every file is in the PDF file with the captions
        using var document = PdfDocument.Open(bytes);
        var text = System.Text.RegularExpressions.Regex.Replace(PdfFile.AllText(document), @"\s+", " ", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5));
        Assert.Contains("Listing 1: Utility", text, StringComparison.Ordinal);
        Assert.Contains("Listing 2: Hello in C", text, StringComparison.Ordinal);
        Assert.Contains("Listing 3: Blinker", text, StringComparison.Ordinal);
        Assert.Contains("Figure 1: The flow", text, StringComparison.Ordinal);
        Assert.Contains("See Listing 2.", text, StringComparison.Ordinal);
        Assert.Contains("T twice(T v)", text, StringComparison.Ordinal);
        Assert.Contains("entity blink is port", text, StringComparison.Ordinal);
        Assert.Contains("compiled 3 files", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a mistake in an entry of the file list is reported on the error stream with the file and the line of the
    ///     entry: an unknown <c>as</c> and a missing file are errors that stop the build (exit code 1, no PDF file), and a
    ///     bad <c>lines</c> is a warning that is an error with <c>--strict</c>.
    /// </summary>
    [Fact]
    public void PrintMarkTool_TypedFiles_MistakesInEntries_AreReportedAtTheLineOfTheEntry()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "printmark.yaml", "printmark: 1\noutput: out.pdf\nfiles:\n  - a.md\n  - {path: b.cs, as: pdf}\n  - {path: gone.cs}\n");
        Write(folder, "a.md", "x\n");
        Write(folder, "b.cs", "x\n");
        Write(folder, "warn.yaml", "printmark: 1\noutput: warn.pdf\nfiles:\n  - a.md\n  - {path: b.cs, lines: \"9-2\"}\n");

        // Act
        var broken = Runner.RunSeparately(out _, out var errors, folder.Path, "dotnet", _dllPath, "printmark.yaml");
        var warned = Runner.RunSeparately(out _, out var warnings, folder.Path, "dotnet", _dllPath, "warn.yaml");
        var strict = Runner.RunSeparately(out _, out var strictErrors, folder.Path, "dotnet", _dllPath, "warn.yaml", "--strict", "-o", "strict.pdf");

        // Assert
        Assert.Equal(1, broken);
        Assert.Contains("Error: printmark.yaml:5: PM0012: 'as' must be markdown, code, text, or figure, not 'pdf'.", errors, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "out.pdf")));
        Assert.Equal(0, warned);
        Assert.Contains("Warning: warn.yaml:5: PM0012: 'lines': '9-2' is not a list of line numbers and ranges such as 10-40,55", warnings, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(folder.Path, "warn.pdf")));
        Assert.Equal(1, strict);
        Assert.Contains("Error: warn.yaml:5: PM0012", strictErrors, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "strict.pdf")));
    }

    /// <summary>
    ///     Test that <c>--file-access within --allow-root</c> refuses a code file that an entry lists outside the root and a
    ///     file that a fence includes outside the root: the entry is an error at its line, the include is a warning at the line
    ///     of the fence (an error with <c>--strict</c>, which writes no file), and the text of the files reaches no PDF file.
    /// </summary>
    [Fact]
    public void PrintMarkTool_TypedFiles_OutsideTheAllowedRoots_AreRefusedForEntriesAndIncludes()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        Write(folder, "docs/entry.yaml", "printmark: 1\noutput: entry.pdf\nfiles:\n  - a.md\n  - ../secret.cs\n");
        Write(folder, "docs/include.yaml", "printmark: 1\noutput: include.pdf\nfiles: [b.md]\n");
        Write(folder, "docs/a.md", "x\n");
        Write(folder, "docs/b.md", "Text.\n\n```text {include=\"../secret.cs\"}\n```\n");
        Write(folder, "secret.cs", "TOPSECRET\n");

        // Act
        var entry = Runner.RunSeparately(out _, out var entryError, folder.Path, "dotnet", _dllPath, "docs/entry.yaml", "--file-access", "within", "--allow-root", "docs");
        var include = Runner.RunSeparately(out _, out var includeError, folder.Path, "dotnet", _dllPath, "docs/include.yaml", "--file-access", "within", "--allow-root", "docs");
        var strict = Runner.RunSeparately(out _, out var strictError, folder.Path, "dotnet", _dllPath, "docs/include.yaml", "--file-access", "within", "--allow-root", "docs", "--strict", "-o", "strict.pdf");

        // Assert
        Assert.Equal(1, entry);
        Assert.Contains("Error: docs/entry.yaml:5: PM0012: Input file 'secret.cs' cannot be read", entryError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "docs", "entry.pdf")));
        Assert.Equal(0, include);
        Assert.Contains("Warning: docs/b.md:3: PM0053: The file '../secret.cs' was not found or may not be read through the file scope", includeError, StringComparison.Ordinal);
        var bytes = File.ReadAllBytes(Path.Join(folder.Path, "docs", "include.pdf"));
        Assert.DoesNotContain("TOPSECRET", System.Text.Encoding.Latin1.GetString(bytes), StringComparison.Ordinal);
        Assert.Equal(1, strict);
        Assert.Contains("Error: docs/b.md:3: PM0053", strictError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "strict.pdf")));
    }
}
