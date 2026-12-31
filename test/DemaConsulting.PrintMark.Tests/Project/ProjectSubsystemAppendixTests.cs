using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Subsystem-level tests of the Project subsystem for the <c>appendix</c> key of a content part.
/// </summary>
public class ProjectSubsystemAppendixTests
{
    /// <summary>
    ///     Proves that a project that loads from files has the key on the part it was written on, for each file of an each-file
    ///     part too, and that a part without the key is an ordinary part.
    /// </summary>
    [Fact]
    public void ProjectSubsystem_Appendices_PartKey_IsReadAndKeptForEachFile()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# A\n");
        File.WriteAllText(Path.Join(scratch.Path, "b.md"), "# B\n");
        File.WriteAllText(Path.Join(scratch.Path, "c.md"), "# C\n");
        File.WriteAllText(
            Path.Join(scratch.Path, "printmark.yaml"),
            "printmark: 1\nparts:\n  - {id: body, files: [a.md]}\n  - {id: annex, files: [b.md, c.md], each-file: true, appendix: true}\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        Assert.Equal(["body", "annex-1", "annex-2"], project.Spec.Parts.Select(part => part.Id));
        Assert.Equal([false, true, true], project.Spec.Parts.Select(part => part.Appendix));
    }
}
