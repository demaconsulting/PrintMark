// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Text.RegularExpressions;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Integration;
using DemaConsulting.HelpCards.Testing;
using DemaConsulting.PrintMark.Help;
using DemaConsulting.PrintMark.Tool.Cli;

namespace DemaConsulting.PrintMark.Tool.Tests.Cli;

/// <summary>
///     Unit tests for the HelpCommand class.
/// </summary>
public class HelpCommandTests
{
    /// <summary>
    ///     The widest line a printed help card may have.
    /// </summary>
    private const int MaxLineWidth = 120;

    /// <summary>
    ///     The version the width test prints for the <c>{{version}}</c> token: a long prerelease version
    ///     with a commit hash, fixed so that the measured width does not depend on how the build stamps the
    ///     tool (a local build prints <c>0.0.0+hash</c>, a CI build <c>0.0.0-run.N+hash</c>).
    /// </summary>
    private const string RepresentativeVersion = "10.0.0-preview.123+0123456789abcdef0123456789abcdef01234567";

    /// <summary>
    ///     Test that the help verb alone prints the topic index and exits with code 0.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_HelpVerb_PrintsTopicIndexAndReturnsZero()
    {
        // Arrange: a help command that writes to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var command = HelpCommand.Create(output, error);

        // Act: run the help verb
        var answered = command.TryRun(["help"], out var exitCode);

        // Assert: the command answered, succeeded, and listed every root topic under the index header
        Assert.True(answered);
        Assert.Equal(0, exitCode);
        AssertIndexListsRootTopics(output.ToString());
    }

    /// <summary>
    ///     Asserts that help output has the topic index header and lists every root topic as an
    ///     <c>id  description</c> row of the index section, the text between the header and the next blank line.
    /// </summary>
    /// <param name="output">The captured output of the help verb.</param>
    internal static void AssertIndexListsRootTopics(string output)
    {
        // Split on line feeds and drop carriage returns, so the checks do not depend on the platform
        var lines = output.Split('\n').Select(line => line.TrimEnd('\r')).ToList();

        // Find the header and take the index section up to the next blank line
        var header = $"Help topics ({HelpCommand.ToolName} help <topic>):";
        var headerIndex = lines.IndexOf(header);
        Assert.True(headerIndex >= 0, $"The help output has no '{header}' line.");
        var indexSection = string.Join(
            "\n",
            lines.Skip(headerIndex + 1).TakeWhile(line => line.Trim().Length > 0));

        // Every root topic is a row: its id, at least two blanks, then the start of its description
        foreach (var id in HelpCommand.RootCardIds)
        {
            Assert.True(
                Regex.IsMatch(indexSection, $"(?m)^[ \\t]*{Regex.Escape(id)}[ \\t]{{2,}}\\S"),
                $"The help index does not list topic '{id}'.");
        }
    }

    /// <summary>
    ///     Test that the shipped catalog passes validation with warnings treated as errors; the
    ///     validation covers the expected topics, the tag vocabulary, and the command examples.
    /// </summary>
    [Fact]
    public void HelpCommand_CreateOptions_ShippedCatalog_PassesValidation()
    {
        // Arrange: validate exactly the composition the tool ships, with warnings as errors
        var configuration = HelpCommand.CreateOptions().GetCatalogConfiguration();
        var options = new HelpValidationOptions { WarningsAreErrors = true };

        // Act: validate the catalog; the validator throws an exception that lists every defect
        var exception = Record.Exception(() => HelpCardValidator.AssertValid(configuration, options));

        // Assert: no defect was found
        Assert.Null(exception);
    }

    /// <summary>
    ///     Test that the getting-started card shows the local-tool invocation <c>dotnet tool run printmark</c> and never
    ///     the invalid <c>dotnet printmark</c>.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_GettingStartedTopic_UsesDotnetToolRunForLocalTools()
    {
        // Arrange
        using var output = new StringWriter();
        using var error = new StringWriter();
        var command = HelpCommand.Create(output, error);

        // Act
        var answered = command.TryRun(["help", "getting-started"], out var exitCode);

        // Assert: the CI step and the prose use the valid invocation, and the invalid one appears nowhere
        Assert.True(answered);
        Assert.Equal(0, exitCode);
        var text = output.ToString();
        Assert.Contains($"dotnet tool run {HelpCommand.ToolName}", text, StringComparison.Ordinal);
        Assert.DoesNotContain($"dotnet {HelpCommand.ToolName}", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the command-line card states the scope of <c>--strict</c> and the <c>--result</c> alias, and the
    ///     self-validation card names the alias, so the cards match what the tool does.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_CommandLineTopic_StatesStrictScopeAndResultAlias()
    {
        // Arrange
        using var output = new StringWriter();
        using var error = new StringWriter();
        var command = HelpCommand.Create(output, error);

        // Act
        var answered = command.TryRun(["help", "command-line"], out _);
        var validationAnswered = command.TryRun(["help", "self-validation"], out _);

        // Assert
        Assert.True(answered);
        Assert.True(validationAnswered);
        var text = output.ToString();
        Assert.Contains("unresolved links", text, StringComparison.Ordinal);
        Assert.Contains("PDF/A findings", text, StringComparison.Ordinal);
        Assert.Contains("--result", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the tool description (the source card) states the qualified determinism contract: same input,
    ///     options, runtime, and <c>SOURCE_DATE_EPOCH</c>, instead of "identical for identical input".
    /// </summary>
    [Fact]
    public void HelpCommand_Cards_SourceDescription_StatesQualifiedDeterminism()
    {
        // Arrange: the source card is embedded in the tool assembly
        var assembly = typeof(HelpCommand).Assembly;
        var name = assembly.GetManifestResourceNames().Single(n => n.EndsWith("_source.md", StringComparison.Ordinal));

        // Act
        using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        var text = Regex.Replace(reader.ReadToEnd(), "\\s+", " ");

        // Assert
        Assert.Contains("SOURCE_DATE_EPOCH", text, StringComparison.Ordinal);
        Assert.Contains("same input files, options, and .NET runtime", text, StringComparison.Ordinal);
        Assert.DoesNotContain("identical for identical input", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an argument list that does not start with the help verb is not answered and writes nothing.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_NotHelpVerb_ReturnsFalseAndWritesNothing()
    {
        // Arrange: a help command that writes to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var command = HelpCommand.Create(output, error);

        // Act: offer a normal command line, and one that has the verb in the wrong place
        var answeredCompile = command.TryRun(["guide.md", "-o", "guide.pdf"], out _);
        var answeredLate = command.TryRun(["--silent", "help"], out _);

        // Assert: neither was answered, and nothing was written
        Assert.False(answeredCompile);
        Assert.False(answeredLate);
        Assert.Equal(string.Empty, output.ToString());
        Assert.Equal(string.Empty, error.ToString());
    }

    /// <summary>
    ///     Test that an unknown topic is reported on the error writer with exit code 1.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_UnknownTopic_ReturnsOneAndWritesError()
    {
        // Arrange: a help command that writes to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var command = HelpCommand.Create(output, error);

        // Act: ask for a topic that does not exist
        var answered = command.TryRun(["help", "no-such-topic"], out var exitCode);

        // Assert: the command answered with exit code 1 and an error that names the topic and the known topics
        Assert.True(answered);
        Assert.Equal(1, exitCode);
        Assert.Equal(string.Empty, output.ToString());
        Assert.Contains("no-such-topic", error.ToString());

        // The list of known topics is cut after ten, so it names the first topics and points to the full list
        Assert.Contains("project", error.ToString());
        Assert.Contains("printmark help", error.ToString());
    }

    /// <summary>
    ///     Test that an unknown option of the help command is reported on the error writer with exit code 1.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_UnknownOption_ReturnsOneAndWritesError()
    {
        // Arrange: a help command that writes to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var command = HelpCommand.Create(output, error);

        // Act: pass an option that the help command does not have, and one that lacks its value
        var answeredUnknown = command.TryRun(["help", "--no-such-option"], out var unknownExit);
        var answeredMissing = command.TryRun(["help", "command-line", "--example"], out var missingExit);

        // Assert: both were answered with exit code 1 and an error, and nothing went to the output writer
        Assert.True(answeredUnknown);
        Assert.True(answeredMissing);
        Assert.Equal(1, unknownExit);
        Assert.Equal(1, missingExit);
        Assert.Equal(string.Empty, output.ToString());
        Assert.Contains("--no-such-option", error.ToString());
        Assert.Contains("--example", error.ToString());
    }

    /// <summary>
    ///     Test that the options --search, --example, and --json of HelpCards are available.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_SearchExampleAndJsonOptions_AnswerWithExitCodeZero()
    {
        // Arrange: a help command that writes to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var command = HelpCommand.Create(output, error);

        // Act: search, ask for one example, and ask for the index as JSON
        var searched = command.TryRun(["help", "--search", "silent"], out var searchExit);
        var searchText = output.ToString();
        output.GetStringBuilder().Clear();
        var example = command.TryRun(["help", "command-line", "--example", "compile"], out var exampleExit);
        var exampleText = output.ToString();
        output.GetStringBuilder().Clear();
        var json = command.TryRun(["help", "--json"], out var jsonExit);
        var jsonText = output.ToString();

        // Assert: each was answered with exit code 0 and the expected content, and nothing was an error
        Assert.True(searched && example && json);
        Assert.Equal([0, 0, 0], [searchExit, exampleExit, jsonExit]);
        Assert.Contains("command-line", searchText);
        Assert.Contains("printmark guide.md --output guide.pdf", exampleText);
        Assert.StartsWith("{", jsonText.TrimStart());
        Assert.Equal(string.Empty, error.ToString());
    }

    /// <summary>
    ///     Test that the shipped options map every failure of the help command to exit code 1.
    /// </summary>
    [Fact]
    public void HelpCommand_CreateOptions_ExitCodes_UseZeroForSuccessAndOneForEveryFailure()
    {
        // Act: create the options that the tool ships
        var exitCodes = HelpCommand.CreateOptions().ExitCodes;

        // Assert: success is 0; usage errors and a defective catalog are both 1, where HelpCards would use 2 and 70
        Assert.NotNull(exitCodes);
        Assert.Equal(0, exitCodes.Success);
        Assert.Equal(1, exitCodes.UsageError);
        Assert.Equal(1, exitCodes.InternalError);
    }

    /// <summary>
    ///     Test that the shipped catalog lists exactly the library roots followed by the three tool topics, and that every
    ///     card carries a scope tag of the closed vocabulary of the library and no tag outside it.
    /// </summary>
    [Fact]
    public void HelpCommand_CreateOptions_ShippedCatalog_HasLibraryAndToolRootsAndScopeTags()
    {
        // Arrange: the catalog the tool ships
        var catalog = HelpCatalog.Create(HelpCommand.CreateOptions().GetCatalogConfiguration());

        // Act: read the root topics, in order
        var roots = catalog.Roots.Select(card => card.Id).ToList();

        // Assert: the library roots come first, then the tool topics, and the constant is the same list
        Assert.Equal(HelpCommand.RootCardIds, roots);
        Assert.Equal([.. PrintMarkHelp.RootIds, "getting-started", "command-line", "self-validation"], roots);
        Assert.All(catalog.Cards, card =>
        {
            Assert.Contains(card.Tags, tag => HelpTags.ScopeTags.Contains(tag));
            Assert.All(card.Tags, tag => Assert.Contains(tag, HelpTags.All));
        });
        Assert.All(
            catalog.Cards.Where(card => card.SourceName == "printmark-tool"),
            card => Assert.Contains(HelpTags.Hosting, card.Tags));
    }

    /// <summary>
    ///     Test that the tool merges the cards of the library with its own: an overlay extends a library card and adds only
    ///     command examples and a command-line section, and the library cards keep their own examples and text.
    /// </summary>
    [Fact]
    public void HelpCommand_CreateOptions_ShippedCatalog_MergesLibraryCardsAndOverlays()
    {
        // Arrange: the merged catalog and the library alone
        var catalog = HelpCatalog.Create(HelpCommand.CreateOptions().GetCatalogConfiguration());
        var overlays = new[] { "project", "metadata", "errors", "files", "theme", "pdfa", "attachments" };

        // Act and assert: each overlay card is a library card with the command line added to it
        foreach (var id in overlays)
        {
            var merged = catalog.Find(id)!;
            var library = PrintMarkHelp.Catalog.Find(id)!;
            Assert.Equal(PrintMarkHelp.SourceName, merged.SourceName);
            Assert.Equal(library.Title, merged.Title);
            Assert.StartsWith(library.Body, merged.Body, StringComparison.Ordinal);
            Assert.Contains("## Command line", merged.Body, StringComparison.Ordinal);
            Assert.Equal(
                library.Examples.Select(e => e.Name),
                merged.Examples.Take(library.Examples.Count).Select(e => e.Name));
            var added = merged.Examples.Skip(library.Examples.Count).ToList();
            Assert.NotEmpty(added);
            Assert.All(added, example =>
            {
                Assert.Equal(HelpExample.CommandKind, example.Kind);
                Assert.NotEmpty(example.Expect);
            });
        }

        // Assert: a library card without an overlay is unchanged
        Assert.Equal(PrintMarkHelp.Catalog.Find("markdown")!.Body, catalog.Find("markdown")!.Body);
    }

    /// <summary>
    ///     Test that the topic of a library card prints the card with the command line of the tool added.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_LibraryTopic_PrintsTheCardWithToolOverlay()
    {
        // Arrange
        using var output = new StringWriter();
        using var error = new StringWriter();
        var command = HelpCommand.Create(output, error);

        // Act: print the project topic
        var answered = command.TryRun(["help", "project"], out var exitCode);

        // Assert: the library text (the first line of a project) and the overlay (the project option) are both printed
        Assert.True(answered);
        Assert.Equal(0, exitCode);
        var text = output.ToString();
        Assert.Contains("printmark: 1", text, StringComparison.Ordinal);
        Assert.Contains("--project <file>", text, StringComparison.Ordinal);
        Assert.Equal(string.Empty, error.ToString());
    }

    /// <summary>
    ///     Test that every card prints in lines no wider than the maximum line width.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_EveryCard_FitsMaximumLineWidth()
    {
        // Arrange: the cards the tool ships
        var catalog = HelpCatalog.Create(HelpCommand.CreateOptions().GetCatalogConfiguration());

        // Act: print every card through the help command with a fixed version, with its links and tokens
        // expanded, and measure its widest line
        var widths = catalog.Cards.Select(card =>
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            var command = HelpCommand.Create(output, error, RepresentativeVersion);
            var answered = command.TryRun(["help", card.Id], out var exitCode);
            return (card.Id, Answered: answered, ExitCode: exitCode, Width: output.ToString().Split('\n').Max(line => line.TrimEnd('\r').Length));
        }).ToList();

        // Assert: every card was answered with exit code 0, and none has a line wider than the maximum
        Assert.NotEmpty(widths);
        Assert.All(widths, width =>
        {
            Assert.True(width.Answered, $"Card '{width.Id}' was not answered.");
            Assert.Equal(0, width.ExitCode);
            Assert.True(
                width.Width <= MaxLineWidth,
                $"Card '{width.Id}' has a line of {width.Width} characters; the maximum is {MaxLineWidth}.");
        });
    }
}
