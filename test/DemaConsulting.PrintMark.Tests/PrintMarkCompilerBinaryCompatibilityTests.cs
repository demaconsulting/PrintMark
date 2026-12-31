using System.Reflection;
using DemaConsulting.FileScope;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the binary compatibility of the Compiler unit: the six overloads of <c>Compile</c> and the three
///     overloads of <c>Load</c> and <c>LoadFiles</c> that a program built against 0.1.x calls still exist with exactly the
///     signatures that they had (same names, types, order, defaults, and return types, so that the runtime finds them and
///     no <see cref="MissingMethodException"/> is thrown), they give what the new overloads give, and a call written for
///     0.1.x still binds to them (the new overloads, which take progress and a token, never take such a call over).
/// </summary>
public class PrintMarkCompilerBinaryCompatibilityTests
{
    /// <summary>
    ///     The type of the <c>sources</c> parameter of the overloads for Markdown.
    /// </summary>
    private static readonly Type SourceList = typeof(IReadOnlyList<MarkdownSource>);

    /// <summary>
    ///     The type of the <c>out CompileResult</c> parameter.
    /// </summary>
    private static readonly Type ResultOut = typeof(CompileResult).MakeByRefType();

    /// <summary>
    ///     One public signature as it was in 0.1.x.
    /// </summary>
    /// <param name="Owner">The type that has the method.</param>
    /// <param name="Name">The name of the method.</param>
    /// <param name="Return">The return type.</param>
    /// <param name="Parameters">The parameters in order: the name, the type, and whether the parameter has a default value (always <see langword="null"/>).</param>
    private sealed record Signature(Type Owner, string Name, Type Return, params (string Name, Type Type, bool Optional)[] Parameters);

    /// <summary>
    ///     Gets the nine public signatures of 0.1.x that the changes of #105 could have replaced.
    /// </summary>
    private static Signature[] EarlierSignatures =>
    [
        new(typeof(PrintMarkCompiler), "Compile", typeof(CompileResult), ("sources", SourceList, false), ("output", typeof(Stream), false)),
        new(typeof(PrintMarkCompiler), "Compile", typeof(CompileResult), ("sources", SourceList, false), ("scope", typeof(Scope), false), ("outputPath", typeof(string), false)),
        new(typeof(PrintMarkCompiler), "Compile", typeof(byte[]), ("sources", SourceList, false), ("result", ResultOut, false)),
        new(typeof(PrintMarkCompiler), "Compile", typeof(CompileResult), ("project", typeof(PrintMarkProject), false), ("output", typeof(Stream), false)),
        new(typeof(PrintMarkCompiler), "Compile", typeof(CompileResult), ("project", typeof(PrintMarkProject), false), ("scope", typeof(Scope), false), ("outputPath", typeof(string), true)),
        new(typeof(PrintMarkCompiler), "Compile", typeof(byte[]), ("project", typeof(PrintMarkProject), false), ("result", ResultOut, false)),
        new(typeof(PrintMarkProject), "Load", typeof(PrintMarkProject), ("scope", typeof(Scope), false), ("path", typeof(string), false), ("overrides", typeof(ProjectOverrides), true)),
        new(typeof(PrintMarkProject), "Load", typeof(PrintMarkProject), ("hostScope", typeof(Scope), false), ("contentScope", typeof(Scope), false), ("path", typeof(string), false), ("overrides", typeof(ProjectOverrides), true)),
        new(typeof(PrintMarkProject), "LoadFiles", typeof(PrintMarkProject), ("scope", typeof(Scope), false), ("markdownFiles", typeof(IReadOnlyList<string>), false), ("overrides", typeof(ProjectOverrides), true))
    ];

    /// <summary>
    ///     Finds a public method of a type by name and the types of its parameters, as the runtime does when it binds a call that
    ///     an assembly built against 0.1.x makes.
    /// </summary>
    /// <param name="signature">The signature.</param>
    /// <returns>The method, or <see langword="null"/> when there is none with exactly these parameter types.</returns>
    private static MethodInfo? Find(Signature signature) =>
        signature.Owner.GetMethod(
            signature.Name,
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly,
            null,
            [.. signature.Parameters.Select(parameter => parameter.Type)],
            null);

    /// <summary>
    ///     Proves that every public signature of <c>PrintMarkCompiler.Compile</c> of 0.1.x still exists, found by the name and the
    ///     exact types of the parameters as the runtime finds it, with the same return type, the same parameter names in the
    ///     same order, the same <see langword="out"/> modifiers, and the same default values (only the last parameter of one of
    ///     the six is optional, and its default is <see langword="null"/>).
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_EarlierSignatures_ExistWithTheirNamesTypesAndDefaults() =>
        AssertSignaturesExist([.. EarlierSignatures.Where(signature => signature.Owner == typeof(PrintMarkCompiler))]);

    /// <summary>
    ///     Proves that every public signature of <c>PrintMarkProject.Load</c> and <c>LoadFiles</c> of 0.1.x still exists, found by
    ///     the name and the exact types of the parameters as the runtime finds it, with the same return type, the same parameter
    ///     names in the same order, and the same default values (the last parameter of each of the three is optional, and its
    ///     default is <see langword="null"/>).
    /// </summary>
    [Fact]
    public void PrintMarkProject_Load_EarlierSignatures_ExistWithTheirNamesTypesAndDefaults() =>
        AssertSignaturesExist([.. EarlierSignatures.Where(signature => signature.Owner == typeof(PrintMarkProject))]);

    /// <summary>
    ///     Asserts that each signature exists exactly as it was in 0.1.x.
    /// </summary>
    /// <param name="signatures">The signatures of 0.1.x.</param>
    private static void AssertSignaturesExist(Signature[] signatures)
    {
        Assert.NotEmpty(signatures);
        foreach (var signature in signatures)
        {
            var label = $"{signature.Owner.Name}.{signature.Name}({string.Join(", ", signature.Parameters.Select(parameter => $"{parameter.Type.Name} {parameter.Name}"))})";
            var method = Find(signature);

            Assert.True(method is not null, $"{label} does not exist: a program built against 0.1.x would fail with MissingMethodException.");
            Assert.Equal(signature.Return, method.ReturnType);
            var parameters = method.GetParameters();
            Assert.Equal(signature.Parameters.Select(parameter => parameter.Name), parameters.Select(parameter => parameter.Name));
            for (var index = 0; index < parameters.Length; index++)
            {
                var expected = signature.Parameters[index];
                Assert.True(parameters[index].IsOut == expected.Type.IsByRef, $"{label}: the out modifier of '{expected.Name}' changed.");
                Assert.True(parameters[index].HasDefaultValue == expected.Optional, $"{label}: the default of '{expected.Name}' changed.");
                if (expected.Optional)
                {
                    Assert.Null(parameters[index].DefaultValue);
                }
            }
        }
    }

    /// <summary>
    ///     Proves that the six earlier overloads of <c>Compile</c>, called through the runtime by their exact signatures as a
    ///     program built against 0.1.x calls them, give the bytes and the result that the new overloads give with no progress
    ///     callback and a token that is not cancelled, for sources and for a project, to a stream, to a file, and as bytes.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_EarlierOverloads_GiveTheBytesAndTheResultOfTheNewOverloads()
    {
        // Arrange: the expected bytes from the new overloads, and the sources and the project that both compile
        using var workspace = new CancellationWorkspace();
        var compiler = CancellationCompiler.Create();
        var sources = CancellationWorkspace.LongSources();
        var project = workspace.ThreePartProject();
        var token = TestContext.Current.CancellationToken;
        var expectedSources = compiler.Compile(sources, out var expectedSourcesResult, null, token);
        var expectedProject = compiler.Compile(project, out var expectedProjectResult, null, token);
        var signatures = EarlierSignatures;

        // Act: call each earlier overload by its signature
        var sourcesStream = CallStream(compiler, signatures[0], sources, out var sourcesStreamResult);
        var sourcesFile = CallFile(compiler, signatures[1], workspace, sources, CancellationWorkspace.OutputPath, out var sourcesFileResult);
        var sourcesBytes = CallBytes(compiler, signatures[2], sources, out var sourcesBytesResult);
        var projectStream = CallStream(compiler, signatures[3], project, out var projectStreamResult);
        var projectFile = CallFile(compiler, signatures[4], workspace, project, null, out var projectFileResult);
        var projectBytes = CallBytes(compiler, signatures[5], project, out var projectBytesResult);

        // Assert: the same bytes and the same page count and diagnostics as the new overloads
        Assert.Equal(expectedSources, sourcesStream);
        Assert.Equal(expectedSources, sourcesFile);
        Assert.Equal(expectedSources, sourcesBytes);
        Assert.Equal(expectedProject, projectStream);
        Assert.Equal(expectedProject, projectFile);
        Assert.Equal(expectedProject, projectBytes);
        foreach (var result in new[] { sourcesStreamResult, sourcesFileResult, sourcesBytesResult })
        {
            Assert.Equal(expectedSourcesResult.PageCount, result.PageCount);
            Assert.Equal(expectedSourcesResult.Diagnostics.Select(diagnostic => diagnostic.Code), result.Diagnostics.Select(diagnostic => diagnostic.Code));
        }

        foreach (var result in new[] { projectStreamResult, projectFileResult, projectBytesResult })
        {
            Assert.Equal(expectedProjectResult.PageCount, result.PageCount);
            Assert.Equal(expectedProjectResult.Diagnostics.Select(diagnostic => diagnostic.Code), result.Diagnostics.Select(diagnostic => diagnostic.Code));
        }
    }

    /// <summary>
    ///     Proves that the three earlier overloads of <c>Load</c> and <c>LoadFiles</c>, called through the runtime by their exact
    ///     signatures, load the same project as the new overloads with a token that is not cancelled: the same input files and the
    ///     same diagnostics, including the one for a file that cannot be read, which stays a diagnostic.
    /// </summary>
    [Fact]
    public void PrintMarkProject_Load_EarlierOverloads_GiveTheProjectOfTheNewOverloads()
    {
        // Arrange: a project that names one file that exists and one that does not (a diagnostic, not an exception)
        using var workspace = new CancellationWorkspace();
        workspace.Write("printmark.yaml", "printmark: 1\nparts:\n  - {id: body, files: [a.md, missing.md]}\n");
        workspace.Write("a.md", "# A\n");
        var overrides = new ProjectOverrides { Title = "Compatibility" };
        var token = TestContext.Current.CancellationToken;
        var signatures = EarlierSignatures;
        var expected = new[]
        {
            PrintMarkProject.Load(workspace.Scope, "printmark.yaml", overrides, token),
            PrintMarkProject.Load(workspace.Scope, workspace.Scope, "printmark.yaml", overrides, token),
            PrintMarkProject.LoadFiles(workspace.Scope, ["a.md", "missing.md"], overrides, token)
        };

        // Act: call each earlier overload by its signature
        var actual = new[]
        {
            (PrintMarkProject)Find(signatures[6])!.Invoke(null, [workspace.Scope, "printmark.yaml", overrides])!,
            (PrintMarkProject)Find(signatures[7])!.Invoke(null, [workspace.Scope, workspace.Scope, "printmark.yaml", overrides])!,
            (PrintMarkProject)Find(signatures[8])!.Invoke(null, [workspace.Scope, new[] { "a.md", "missing.md" }, overrides])!
        };

        // Assert: the same project, and the missing file is reported as a diagnostic by each
        for (var index = 0; index < expected.Length; index++)
        {
            Assert.Equal(expected[index].InputFiles, actual[index].InputFiles);
            Assert.Equal(expected[index].HasErrors, actual[index].HasErrors);
            Assert.Equal(
                expected[index].Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Message)),
                actual[index].Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Message)));
            Assert.Contains(actual[index].Diagnostics, diagnostic => diagnostic.Message.Contains("missing.md", StringComparison.Ordinal));
        }
    }

    /// <summary>
    ///     Proves that a call of <c>Compile</c> written for 0.1.x still binds, when its source is compiled again, to the earlier
    ///     overload (no progress and no token in its signature) and that a call with progress or a token binds to the new
    ///     overload, for every way of writing the arguments that 0.1.x allowed (omitting the optional output path, passing
    ///     <see langword="null"/> for it, or passing a value), so that the new overloads never make a call ambiguous or take
    ///     it over.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_CallsWrittenForEarlierVersions_BindToTheEarlierOverloads() =>
        AssertCallsBind(
        [
            ("compiler.Compile(sources, stream);", "sources,output"),
            ("compiler.Compile(sources, scope, \"a.pdf\");", "sources,scope,outputPath"),
            ("compiler.Compile(sources, out var bytes1);", "sources,result"),
            ("compiler.Compile(project, stream);", "project,output"),
            ("compiler.Compile(project, scope);", "project,scope,outputPath"),
            ("compiler.Compile(project, scope, \"a.pdf\");", "project,scope,outputPath"),
            ("compiler.Compile(project, scope, null);", "project,scope,outputPath"),
            ("compiler.Compile(project, out var bytes2);", "project,result"),
            ("compiler.Compile(sources, stream, null, token);", "sources,output,progress,cancellationToken"),
            ("compiler.Compile(sources, stream, progress);", "sources,output,progress,cancellationToken"),
            ("compiler.Compile(sources, scope, \"a.pdf\", progress);", "sources,scope,outputPath,progress,cancellationToken"),
            ("compiler.Compile(sources, out var bytes3, progress);", "sources,result,progress,cancellationToken"),
            ("compiler.Compile(sources, out var bytes4, null, token);", "sources,result,progress,cancellationToken"),
            ("compiler.Compile(project, stream, null, token);", "project,output,progress,cancellationToken"),
            ("compiler.Compile(project, scope, null, null, token);", "project,scope,outputPath,progress,cancellationToken"),
            ("compiler.Compile(project, scope, \"a.pdf\", progress);", "project,scope,outputPath,progress,cancellationToken"),
            ("compiler.Compile(project, out var bytes5, null, token);", "project,result,progress,cancellationToken")
        ]);

    /// <summary>
    ///     Proves that a call of <c>Load</c> or <c>LoadFiles</c> written for 0.1.x still binds, when its source is compiled
    ///     again, to the earlier overload (no token in its signature) and that a call with a token binds to the new overload, for
    ///     every way of writing the arguments that 0.1.x allowed (omitting the optional overrides, passing <see langword="null"/>
    ///     for them, or passing a value), so that the new overloads never make a call ambiguous or take it over.
    /// </summary>
    [Fact]
    public void PrintMarkProject_Load_CallsWrittenForEarlierVersions_BindToTheEarlierOverloads() =>
        AssertCallsBind(
        [
            ("PrintMarkProject.Load(scope, \"p.yaml\");", "scope,path,overrides"),
            ("PrintMarkProject.Load(scope, \"p.yaml\", null);", "scope,path,overrides"),
            ("PrintMarkProject.Load(scope, \"p.yaml\", overrides);", "scope,path,overrides"),
            ("PrintMarkProject.Load(host, scope, \"p.yaml\");", "hostScope,contentScope,path,overrides"),
            ("PrintMarkProject.Load(host, scope, \"p.yaml\", null);", "hostScope,contentScope,path,overrides"),
            ("PrintMarkProject.Load(host, scope, \"p.yaml\", overrides);", "hostScope,contentScope,path,overrides"),
            ("PrintMarkProject.LoadFiles(scope, files);", "scope,markdownFiles,overrides"),
            ("PrintMarkProject.LoadFiles(scope, files, null);", "scope,markdownFiles,overrides"),
            ("PrintMarkProject.LoadFiles(scope, files, overrides);", "scope,markdownFiles,overrides"),
            ("PrintMarkProject.Load(scope, \"p.yaml\", null, token);", "scope,path,overrides,cancellationToken"),
            ("PrintMarkProject.Load(scope, \"p.yaml\", overrides, token);", "scope,path,overrides,cancellationToken"),
            ("PrintMarkProject.Load(host, scope, \"p.yaml\", null, token);", "hostScope,contentScope,path,overrides,cancellationToken"),
            ("PrintMarkProject.LoadFiles(scope, files, null, token);", "scope,markdownFiles,overrides,cancellationToken")
        ]);

    /// <summary>
    ///     Compiles a program that has one call on each line, as a program written for 0.1.x or for this version is written, and
    ///     asserts that it has no error (so no call is ambiguous) and that each call is bound to the overload whose parameters
    ///     are named.
    /// </summary>
    /// <param name="cases">The calls in order, each with the names of the parameters, joined by commas, of the overload that it must bind to.</param>
    private static void AssertCallsBind((string Call, string Parameters)[] cases)
    {
        // Arrange: a program with one call on each line
        var program = "using System; using System.IO; using System.Threading; using System.Collections.Generic;\n"
            + "using DemaConsulting.FileScope; using DemaConsulting.PrintMark;\n"
            + "class Calls\n{\n    void Run(PrintMarkCompiler compiler, IReadOnlyList<MarkdownSource> sources, PrintMarkProject project, Stream stream, Scope scope, Scope host, ProjectOverrides overrides, IReadOnlyList<string> files, IProgress<CompileProgress> progress, CancellationToken token)\n    {\n"
            + string.Concat(cases.Select(item => $"        {item.Call}\n"))
            + "    }\n}\n";
        var tree = CSharpSyntaxTree.ParseText(program, new CSharpParseOptions(LanguageVersion.Latest), cancellationToken: TestContext.Current.CancellationToken);
        var compilation = CSharpCompilation.Create(
            "EarlierCalls",
            [tree],
            ReadReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        // Act: bind every call
        var errors = compilation.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error)
            .Select(diagnostic => diagnostic.ToString())
            .ToList();
        var model = compilation.GetSemanticModel(tree);
        var bound = tree.GetRoot(TestContext.Current.CancellationToken).DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Select(call => (Text: call.ToString() + ";", Method: model.GetSymbolInfo(call, TestContext.Current.CancellationToken).Symbol as IMethodSymbol))
            .ToList();

        // Assert: no error (so no ambiguity), and each call is bound to the overload that its parameters name
        Assert.Empty(errors);
        Assert.Equal(cases.Length, bound.Count);
        for (var index = 0; index < cases.Length; index++)
        {
            Assert.Equal(cases[index].Call, bound[index].Text);
            Assert.True(bound[index].Method is not null, $"{cases[index].Call} is bound to no method.");
            Assert.Equal(cases[index].Parameters, string.Join(',', bound[index].Method!.Parameters.Select(parameter => parameter.Name)));
        }
    }

    /// <summary>
    ///     Calls an earlier overload that returns the result and writes to a stream, through the runtime.
    /// </summary>
    /// <param name="compiler">The compiler.</param>
    /// <param name="signature">The signature of the overload.</param>
    /// <param name="document">The sources or the project.</param>
    /// <param name="result">Receives the result.</param>
    /// <returns>The bytes that were written to the stream.</returns>
    private static byte[] CallStream(PrintMarkCompiler compiler, Signature signature, object document, out CompileResult result)
    {
        using var stream = new MemoryStream();
        result = (CompileResult)Find(signature)!.Invoke(compiler, [document, stream])!;
        return stream.ToArray();
    }

    /// <summary>
    ///     Calls an earlier overload that returns the result and writes a file, through the runtime.
    /// </summary>
    /// <param name="compiler">The compiler.</param>
    /// <param name="signature">The signature of the overload.</param>
    /// <param name="workspace">The workspace whose scope writes the file and whose output file is read.</param>
    /// <param name="document">The sources or the project.</param>
    /// <param name="outputPath">The path to write, or <see langword="null"/> for the output of the project.</param>
    /// <param name="result">Receives the result.</param>
    /// <returns>The bytes of the file.</returns>
    private static byte[] CallFile(PrintMarkCompiler compiler, Signature signature, CancellationWorkspace workspace, object document, string? outputPath, out CompileResult result)
    {
        result = (CompileResult)Find(signature)!.Invoke(compiler, [document, workspace.Scope, outputPath])!;
        return File.ReadAllBytes(workspace.DestinationOnDisk);
    }

    /// <summary>
    ///     Calls an earlier overload that returns the bytes and the result through an <see langword="out"/> parameter, through
    ///     the runtime.
    /// </summary>
    /// <param name="compiler">The compiler.</param>
    /// <param name="signature">The signature of the overload.</param>
    /// <param name="document">The sources or the project.</param>
    /// <param name="result">Receives the result.</param>
    /// <returns>The bytes.</returns>
    private static byte[] CallBytes(PrintMarkCompiler compiler, Signature signature, object document, out CompileResult result)
    {
        object?[] arguments = [document, null];
        var bytes = (byte[])Find(signature)!.Invoke(compiler, arguments)!;
        result = (CompileResult)arguments[1]!;
        return bytes;
    }

    /// <summary>
    ///     Gets the references that a program is compiled against: the assemblies of the running test host, which include the
    ///     library and FileScope.
    /// </summary>
    /// <returns>One reference for each trusted platform assembly.</returns>
    private static List<MetadataReference> ReadReferences()
    {
        var assemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        return assemblies
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToList();
    }
}
