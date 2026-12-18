using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the Compiler unit that keep the shipped API reference honest: every C# example of the XML
///     documentation of the library (members and the <c>NamespaceDoc</c> classes of both public namespaces) and every
///     C# example of the library description of the API reference is compiled against the real API.
/// </summary>
public partial class ApiExampleTests
{
    /// <summary>
    ///     The file name of the XML documentation of the library, which the build copies next to the library.
    /// </summary>
    private const string DocumentationFile = "DemaConsulting.PrintMark.xml";

    /// <summary>
    ///     The path of the project file of the library, linked into the output folder of the tests.
    /// </summary>
    private static readonly string LibraryProjectFile = Path.Join("Fixtures", "Api", "DemaConsulting.PrintMark.csproj");

    /// <summary>
    ///     Finds the fenced C# examples in Markdown text.
    /// </summary>
    /// <returns>The expression that matches a fence and captures its content.</returns>
    [GeneratedRegex("```csharp\\r?\\n(?<code>.*?)\\r?\\n```", RegexOptions.Singleline)]
    private static partial Regex CSharpFence();

    /// <summary>
    ///     Proves that every C# example in the XML documentation and in the library description of the API reference
    ///     compiles against the public API, with only the namespaces that the example itself imports (so a reader can
    ///     copy it), and that the namespace documentation of both public namespaces carries examples.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_ApiExamples_XmlDocAndLibraryDescription_Compile()
    {
        // Arrange: collect the examples of the XML documentation and of the library description
        var examples = ReadXmlDocExamples().Concat(ReadDescriptionExamples()).ToList();
        var references = ReadReferences();

        // Act: compile each example as a program of top-level statements, and collect the errors with the owner of the example
        var failures = new List<string>();
        foreach (var (owner, code) in examples)
        {
            var tree = CSharpSyntaxTree.ParseText(
                code,
                new CSharpParseOptions(LanguageVersion.Latest),
                cancellationToken: TestContext.Current.CancellationToken);
            var compilation = CSharpCompilation.Create(
                "ApiExample",
                [tree],
                references,
                new CSharpCompilationOptions(OutputKind.ConsoleApplication, nullableContextOptions: NullableContextOptions.Enable));
            failures.AddRange(compilation.GetDiagnostics(TestContext.Current.CancellationToken)
                .Where(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error)
                .Select(diagnostic => $"{owner}: {diagnostic.GetMessage()} at {diagnostic.Location.GetLineSpan().StartLinePosition}"));
        }

        // Assert: nothing failed, and the namespace documentation of both namespaces has examples (a rename of the owner would fail here)
        Assert.Empty(failures);
        Assert.Contains(examples, example => example.Owner == "T:DemaConsulting.PrintMark.NamespaceDoc");
        Assert.Contains(examples, example => example.Owner == "T:DemaConsulting.PrintMark.Help.NamespaceDoc");
        Assert.Contains(examples, example => example.Owner == "P:DemaConsulting.PrintMark.Help.PrintMarkHelp.Source");
        Assert.Contains(examples, example => example.Owner == "ApiMarkLibraryDescription");
        Assert.True(examples.Count >= 30, $"Only {examples.Count} examples were found.");
    }

    /// <summary>
    ///     Reads every <c>code</c> element of the XML documentation of the library.
    /// </summary>
    /// <returns>The name of the documented member and the code of the example, without the common indentation.</returns>
    private static IEnumerable<(string Owner, string Code)> ReadXmlDocExamples()
    {
        var document = XDocument.Load(Path.Join(AppContext.BaseDirectory, DocumentationFile));
        foreach (var code in document.Descendants("code"))
        {
            // Every code element of the library is a C# example; an example of another language needs its own check
            Assert.Equal("csharp", (string?)code.Attribute("language"));
            var owner = (string?)code.Ancestors("member").First().Attribute("name") ?? string.Empty;
            yield return (owner, Dedent(code.Value));
        }
    }

    /// <summary>
    ///     Reads the fenced C# examples of the library description, which is a property of the project file of the library.
    /// </summary>
    /// <returns>The marker of the description and the code of each example.</returns>
    private static IEnumerable<(string Owner, string Code)> ReadDescriptionExamples()
    {
        var project = XDocument.Load(Path.Join(AppContext.BaseDirectory, LibraryProjectFile));
        var description = project.Descendants("ApiMarkLibraryDescription").Single().Value;
        foreach (Match match in CSharpFence().Matches(description))
        {
            yield return ("ApiMarkLibraryDescription", Dedent(match.Groups["code"].Value));
        }
    }

    /// <summary>
    ///     Gets the references that an example is compiled against: the assemblies of the running test host, which include
    ///     the library, FileScope, and HelpCards.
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

    /// <summary>
    ///     Removes the indentation that the lines of a documentation comment share, and the blank lines around the code.
    /// </summary>
    /// <param name="text">The text of a code element.</param>
    /// <returns>The code.</returns>
    private static string Dedent(string text)
    {
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var indent = lines
            .Where(line => line.Trim().Length > 0)
            .Select(line => line.Length - line.TrimStart().Length)
            .DefaultIfEmpty(0)
            .Min();
        var trimmed = lines.Select(line => line.Length >= indent ? line[indent..] : line.TrimStart());
        return string.Join('\n', trimmed).Trim('\n');
    }
}
