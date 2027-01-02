using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     System-level tests of the custom properties with the tool as a process: the facts of the front matter, and the facts
///     that <c>--meta custom-properties.values.NAME=...</c> sets (a host-level value that beats the front matter), are read
///     back from the PDF file; the namespace moves them; a bad name is an error with the file and line; and a severity
///     override lets the build succeed without the fact.
/// </summary>
[Collection("Sequential")]
public class CustomPropertiesIntegrationTests
{
    private const string DefaultNamespace = "https://github.com/demaconsulting/PrintMark/ns/properties/1.0/";

    private readonly string _dllPath = Path.Join(AppContext.BaseDirectory, "DemaConsulting.PrintMark.Tool.dll");

    private const string Document =
        "---\ntitle: Report\ndocnumber: D-100\ncustom-properties:\n  values:\n    DocNumber: \"{docnumber}\"\n    Digest: from-the-front-matter\n---\n# Report\n\nText.\n";

    private static Dictionary<string, string> Facts(string path, string? ns = null)
    {
        using var document = PdfFile.Open(path);
        return document.GetXmpProperties(ns ?? DefaultNamespace).ToDictionary(p => p.Key, p => p.Value);
    }

    /// <summary>
    ///     Test that the facts of the front matter are written (a field expands to the document number), and that a second run
    ///     gives the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkTool_CustomProperties_FrontMatter_WritesTheFactsDeterministically()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(folder.Path, "a.md"), Document);

        // Act
        var first = Runner.RunSeparately(out _, out var error, folder.Path, "dotnet", _dllPath, "a.md", "-o", "one.pdf");
        var second = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "a.md", "-o", "two.pdf");

        // Assert
        Assert.Equal(0, first);
        Assert.Equal(0, second);
        Assert.DoesNotContain("PM0059", error, StringComparison.Ordinal);
        Assert.Equal(
            new Dictionary<string, string> { ["DocNumber"] = "D-100", ["Digest"] = "from-the-front-matter" },
            Facts(Path.Join(folder.Path, "one.pdf")));
        Assert.Equal(File.ReadAllBytes(Path.Join(folder.Path, "one.pdf")), File.ReadAllBytes(Path.Join(folder.Path, "two.pdf")));
    }

    /// <summary>
    ///     Test that <c>--meta</c> sets a fact, beats the fact of the front matter with the same name, and that
    ///     <c>--meta custom-properties.info=true</c> also writes the facts to the information dictionary.
    /// </summary>
    [Fact]
    public void PrintMarkTool_CustomProperties_MetaOption_SetsAndOverridesFacts()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(folder.Path, "a.md"), Document);

        // Act
        var exit = Runner.RunSeparately(
            out _,
            out var error,
            folder.Path,
            "dotnet",
            _dllPath,
            "a.md",
            "-o",
            "out.pdf",
            "--meta",
            "custom-properties.values.Digest=sha256:0123",
            "--meta",
            "custom-properties.values.Build=4711",
            "--meta",
            "custom-properties.info=true");

        // Assert
        Assert.Equal(0, exit);
        Assert.DoesNotContain("PM0059", error, StringComparison.Ordinal);
        var facts = Facts(Path.Join(folder.Path, "out.pdf"));
        Assert.Equal(new Dictionary<string, string> { ["Build"] = "4711", ["DocNumber"] = "D-100", ["Digest"] = "sha256:0123" }, facts);
        using var document = PdfFile.Open(Path.Join(folder.Path, "out.pdf"));
        Assert.Equal("sha256:0123", document.Info.GetCustomEntries().First(e => e.Key == "Digest").Value);
    }

    /// <summary>
    ///     Test that <c>--meta custom-properties.namespace=...</c> moves the facts to that namespace.
    /// </summary>
    [Fact]
    public void PrintMarkTool_CustomProperties_NamespaceOption_MovesTheFacts()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(folder.Path, "a.md"), Document);

        // Act
        var exit = Runner.RunSeparately(out _, out _, folder.Path, "dotnet", _dllPath, "a.md", "-o", "out.pdf", "--meta", "custom-properties.namespace=https://example.com/ns/report/1.0/", "--meta", "custom-properties.prefix=rep");

        // Assert
        Assert.Equal(0, exit);
        Assert.Equal(["Digest", "DocNumber"], Facts(Path.Join(folder.Path, "out.pdf"), "https://example.com/ns/report/1.0/").Keys.Order(StringComparer.Ordinal));
        Assert.Empty(Facts(Path.Join(folder.Path, "out.pdf")));
    }

    /// <summary>
    ///     Test that a fact with a bad name is an error (exit code 1, no file) that names PM0059, the file, and the line of
    ///     the key, and that <c>--severity PM0059=warning</c> lets the run succeed with the fact left out.
    /// </summary>
    [Fact]
    public void PrintMarkTool_CustomProperties_BadName_IsAnErrorWithFileAndLineAndCanBeLowered()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(folder.Path, "a.md"), "---\ncustom-properties:\n  values:\n    Good: v\n    Bad name: x\n---\n# Report\n");

        // Act
        var failed = Runner.RunSeparately(out _, out var failedError, folder.Path, "dotnet", _dllPath, "a.md", "-o", "failed.pdf");
        var lowered = Runner.RunSeparately(out _, out var loweredError, folder.Path, "dotnet", _dllPath, "a.md", "-o", "lowered.pdf", "--severity", "PM0059=warning");

        // Assert
        Assert.Equal(1, failed);
        Assert.Contains("Error: a.md:5: PM0059", failedError, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Join(folder.Path, "failed.pdf")));
        Assert.Equal(0, lowered);
        Assert.Contains("Warning: a.md:5: PM0059", loweredError, StringComparison.Ordinal);
        Assert.Equal(new Dictionary<string, string> { ["Good"] = "v" }, Facts(Path.Join(folder.Path, "lowered.pdf")));
    }
}
