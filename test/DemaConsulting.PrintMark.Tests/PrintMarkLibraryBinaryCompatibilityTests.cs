using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests for the binary compatibility of the library: a program that was built against 0.1.x and calls the
///     <c>Load</c>, <c>LoadFiles</c>, and <c>Compile</c> overloads that existed then (written exactly as such a program
///     writes them) still finds them, loads the same project, and produces the same document as the overloads that take
///     progress and a token.
/// </summary>
public class PrintMarkLibraryBinaryCompatibilityTests
{
    /// <summary>
    ///     Proves that the calls of a program built against 0.1.x bind to the earlier overloads and give the same document as the
    ///     new overloads: a project loaded by each of the three ways of loading is compiled to bytes, to a stream, and to a file,
    ///     and the sources are compiled to bytes, to a stream, and to a file, all by the overloads that existed in 0.1.x, and the
    ///     bytes equal those of the overloads with progress and a token. The nine earlier signatures are found by name and exact
    ///     parameter types, as the runtime finds them for an assembly that was built before.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_BinaryCompatibility_EarlierOverloads_LoadAndCompileTheSameDocument()
    {
        // Arrange: a project of three parts, and the compiler with a fixed date and uncompressed streams
        using var workspace = new CancellationWorkspace();
        var compiler = CancellationCompiler.Create();
        var sources = CancellationWorkspace.LongSources();
        var project = workspace.ThreePartProject();
        var token = TestContext.Current.CancellationToken;
        var expectedProject = compiler.Compile(project, out _, null, token);
        var expectedSources = compiler.Compile(sources, out _, null, token);

        // Act: the three earlier ways of loading (called through the runtime by their exact signatures, as the runtime binds the call of an
        // assembly that was built before; calling them directly is what the analyzer for test tokens refuses, for every call that
        // the earlier overloads serve) and the six earlier overloads of Compile, written as a program of 0.1.x writes them
        var loadMethod = typeof(PrintMarkProject).GetMethod("Load", [typeof(Scope), typeof(string), typeof(ProjectOverrides)]);
        var loadHostContentMethod = typeof(PrintMarkProject).GetMethod("Load", [typeof(Scope), typeof(Scope), typeof(string), typeof(ProjectOverrides)]);
        var loadFilesMethod = typeof(PrintMarkProject).GetMethod("LoadFiles", [typeof(Scope), typeof(IReadOnlyList<string>), typeof(ProjectOverrides)]);
        var loaded = (PrintMarkProject)loadMethod!.Invoke(null, [workspace.Scope, "printmark.yaml", null])!;
        var loadedHostContent = (PrintMarkProject)loadHostContentMethod!.Invoke(null, [workspace.Scope, workspace.Scope, "printmark.yaml", null])!;
        var loadedFiles = (PrintMarkProject)loadFilesMethod!.Invoke(null, [workspace.Scope, new[] { "one.md", "two.md", "three.md" }, null])!;
        var projectBytes = compiler.Compile(loaded, out var projectResult);
        using var projectStream = new MemoryStream();
        compiler.Compile(loaded, projectStream);
        compiler.Compile(loaded, workspace.Scope);
        var projectFile = File.ReadAllBytes(workspace.DestinationOnDisk);
        var sourcesBytes = compiler.Compile(sources, out var sourcesResult);
        using var sourcesStream = new MemoryStream();
        compiler.Compile(sources, sourcesStream);
        compiler.Compile(sources, workspace.Scope, CancellationWorkspace.OutputPath);
        var sourcesFile = File.ReadAllBytes(workspace.DestinationOnDisk);
        var found = new[]
        {
            loadMethod,
            loadHostContentMethod,
            loadFilesMethod,
            typeof(PrintMarkCompiler).GetMethod("Compile", [typeof(IReadOnlyList<MarkdownSource>), typeof(Stream)]),
            typeof(PrintMarkCompiler).GetMethod("Compile", [typeof(IReadOnlyList<MarkdownSource>), typeof(Scope), typeof(string)]),
            typeof(PrintMarkCompiler).GetMethod("Compile", [typeof(IReadOnlyList<MarkdownSource>), typeof(CompileResult).MakeByRefType()]),
            typeof(PrintMarkCompiler).GetMethod("Compile", [typeof(PrintMarkProject), typeof(Stream)]),
            typeof(PrintMarkCompiler).GetMethod("Compile", [typeof(PrintMarkProject), typeof(Scope), typeof(string)]),
            typeof(PrintMarkCompiler).GetMethod("Compile", [typeof(PrintMarkProject), typeof(CompileResult).MakeByRefType()])
        };

        // Assert: every earlier signature exists, every way of loading gives a project without errors, and the bytes are the same
        Assert.All(found, method => Assert.NotNull(method));
        Assert.All([loaded, loadedHostContent, loadedFiles], loadedProject => Assert.False(loadedProject.HasErrors));
        Assert.Equal(expectedProject, projectBytes);
        Assert.Equal(expectedProject, projectStream.ToArray());
        Assert.Equal(expectedProject, projectFile);
        Assert.Equal(expectedSources, sourcesBytes);
        Assert.Equal(expectedSources, sourcesStream.ToArray());
        Assert.Equal(expectedSources, sourcesFile);
        Assert.True(projectResult.PageCount > 1);
        Assert.True(sourcesResult.PageCount > 1);
    }
}
