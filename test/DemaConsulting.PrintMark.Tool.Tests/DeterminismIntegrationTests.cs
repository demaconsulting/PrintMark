using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     System-level tests of the determinism of the tool as a process: two separate runs with the fixed dates and the
///     document identifier, in different folders and with different working folders, write the same bytes, and a
///     <c>SOURCE_DATE_EPOCH</c> that the run ignores (because the option is given) does not change them.
/// </summary>
[Collection("Sequential")]
public class DeterminismIntegrationTests
{
    private readonly string _dllPath = Path.Join(AppContext.BaseDirectory, "DemaConsulting.PrintMark.Tool.dll");

    /// <summary>
    ///     Test that two processes in different working folders write the same bytes with the three options, and that the
    ///     environment of the process (time zone and <c>SOURCE_DATE_EPOCH</c>) does not matter.
    /// </summary>
    [Fact]
    public void PrintMarkTool_Determinism_TwoProcessesWithFixedOptions_WriteIdenticalBytes()
    {
        // Arrange: the same document in two folders of different names
        const string Markdown = "# Guide\n\nHello **world**, with `code`.\n\n| a | b |\n|---|---|\n| 1 | 2 |\n\n```csharp\nvar x = 1;\n```\n";
        using var first = ScratchDirectory.Create("printmark_test_a_");
        using var second = ScratchDirectory.Create("printmark_test_bb_");
        File.WriteAllText(Path.Join(first.Path, "a.md"), Markdown);
        File.WriteAllText(Path.Join(second.Path, "a.md"), Markdown);
        string[] options =
        [
            "a.md", "-o", "o.pdf", "--creation-date", "2026-03-01T12:00:00Z", "--modification-date", "2026-03-02T08:30:00+02:00",
            "--document-id", "0123456789abcdef0123456789abcdef"
        ];

        // Act
        var exitFirst = Runner.RunWithEnvironment(
            out _, out var errorFirst, first.Path, new Dictionary<string, string> { ["TZ"] = "UTC" }, "dotnet", [_dllPath, .. options]);
        var exitSecond = Runner.RunWithEnvironment(
            out _, out var errorSecond, second.Path,
            new Dictionary<string, string> { ["TZ"] = "Asia/Tokyo", ["SOURCE_DATE_EPOCH"] = "1700000000" }, "dotnet", [_dllPath, .. options]);

        // Assert
        Assert.True(exitFirst == 0, errorFirst);
        Assert.True(exitSecond == 0, errorSecond);
        Assert.Equal(File.ReadAllBytes(Path.Join(first.Path, "o.pdf")), File.ReadAllBytes(Path.Join(second.Path, "o.pdf")));
    }
}
