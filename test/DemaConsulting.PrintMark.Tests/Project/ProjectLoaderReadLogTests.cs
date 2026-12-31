using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the read log of the ProjectLoader unit (<see cref="ProjectOverrides.ReadLog"/>) through the public
///     <see cref="PrintMarkProject"/> API: every file that loading a project reads is recorded by file identity, also when
///     the project file cannot be used.
/// </summary>
public class ProjectLoaderReadLogTests
{
    private const string FontTheme = "printmark-theme: 1\nfonts: {body: {regular: Body-Regular.otf}}\nstyles: {body: {font: body}}\n";

    /// <summary>
    ///     Gets the kinds of file that loading a project reads.
    /// </summary>
    public static TheoryData<string> LoadKinds => new()
    {
        "project", "defaults", "theme", "theme-extends", "metadata", "attachment", "markdown", "font"
    };

    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Proves that every kind of file that the load reads is recorded in the read log of the overrides, and that a file
    ///     that the project does not read is not.
    /// </summary>
    [Theory]
    [MemberData(nameof(LoadKinds))]
    public void ProjectLoader_Load_ReadLog_EveryKindOfFileTheLoadReads_IsRecorded(string kind)
    {
        // Arrange: a project that reads one kind of file
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# A\n\nText.\n");
        Write(scratch, "unrelated.txt", "not read\n");
        string projectFile = "printmark.yaml", readFile;
        switch (kind)
        {
            case "project":
                Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
                readFile = "printmark.yaml";
                break;
            case "defaults":
                Write(scratch, "definition.yaml", "input-files: [a.md]\nx-printmark: {project: shared.yaml}\n");
                Write(scratch, "shared.yaml", "printmark: 1\nparts:\n  - {id: body, files: [\"${input-files}\"]}\n");
                projectFile = "definition.yaml";
                readFile = "shared.yaml";
                break;
            case "theme":
                Write(scratch, "t.yaml", "printmark-theme: 1\n");
                Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\n");
                readFile = "t.yaml";
                break;
            case "theme-extends":
                Write(scratch, "t.yaml", "printmark-theme: 1\nextends: base.yaml\n");
                Write(scratch, "base.yaml", "printmark-theme: 1\n");
                Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\n");
                readFile = "base.yaml";
                break;
            case "metadata":
                Write(scratch, "meta.yaml", "title: Kept\n");
                Write(scratch, "printmark.yaml", "printmark: 1\nmetadata-files: [meta.yaml]\nfiles: [a.md]\n");
                readFile = "meta.yaml";
                break;
            case "attachment":
                Write(scratch, "notes.txt", "notes\n");
                Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\nattachments: {files: [notes.txt]}\n");
                readFile = "notes.txt";
                break;
            case "font":
                Write(scratch, "t.yaml", FontTheme);
                var font = Path.Join(scratch.Path, "Body-Regular.otf");
                File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), font);
                Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\n");
                readFile = "Body-Regular.otf";
                break;
            default:
                Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
                readFile = "a.md";
                break;
        }

        using var scope = Scope.Trusted(scratch.Path);
        var log = new FileReadLog();

        // Act
        var project = PrintMarkProject.Load(scope, projectFile, new ProjectOverrides { ReadLog = log }, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        Assert.True(log.Contains(scope, readFile), $"{readFile} should be a read file");
        Assert.False(log.Contains(scope, "unrelated.txt"));
    }

    /// <summary>
    ///     Proves that the log keeps the reads of a project whose file is unusable (a failed project), so a host can still
    ///     protect the file that was read.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_ReadLog_FailedProject_StillRecordsItsReads()
    {
        // Arrange: a project file that is not a map of keys
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "printmark.yaml", "- not\n- a map\n");
        using var scope = Scope.Trusted(scratch.Path);
        var log = new FileReadLog();

        // Act
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { ReadLog = log }, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(project.HasErrors);
        Assert.True(log.Contains(scope, "printmark.yaml"));
    }
}
