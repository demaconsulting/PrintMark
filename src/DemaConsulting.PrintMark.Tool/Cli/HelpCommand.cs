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

using DemaConsulting.HelpCards.Integration;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.PrintMark.Help;

namespace DemaConsulting.PrintMark.Tool.Cli;

/// <summary>
///     Answers the <c>printmark help</c> command from the help cards of the PrintMark library and the help cards embedded
///     in the tool assembly.
/// </summary>
/// <remarks>
///     The only unit of the tool that references HelpCards. The cards of the library (<see cref="PrintMarkHelp"/>) say
///     how to write projects, Markdown, and themes without any command-line text; the cards of the tool add the command
///     line to them: overlay cards that extend a library card with command examples and a command-line section, and the
///     tool-only topics. Creating an instance performs no I/O, and the catalog is built only when the first argument is
///     <c>help</c>. Exit codes follow the one rule of the tool: 0 for success and 1 for every failure (a wrong argument,
///     an unknown topic, or a defective catalog), where HelpCards would use 2 and 70 by default. The bypass of
///     <see cref="Context"/> is described in the HelpCommand design.
/// </remarks>
internal sealed class HelpCommand
{
    /// <summary>
    ///     The name of the tool as the user types it; the usage lines and the <c>{{tool}}</c> token use it.
    /// </summary>
    internal const string ToolName = "printmark";

    /// <summary>
    ///     Ids of the root cards: the topics that <c>printmark help</c> lists, the roots of the library first and then the
    ///     topics of the tool. A missing or extra root card fails the catalog.
    /// </summary>
    internal static readonly string[] RootCardIds = [.. PrintMarkHelp.RootIds, "getting-started", "command-line", "self-validation"];

    /// <summary>
    ///     The cards embedded in the tool assembly, which import the source of the library so that their overlays can
    ///     extend library cards and their links can name them; declared before <see cref="Default"/> so that it is
    ///     initialized first. Creating the source reads nothing.
    /// </summary>
    private static readonly HelpSource Cards =
        HelpSource.FromAssembly(typeof(HelpCommand).Assembly).Imports(PrintMarkHelp.Source);

    /// <summary>
    ///     The underlying command-line helper.
    /// </summary>
    private readonly HelpCli _cli;

    /// <summary>
    ///     Initializes a new instance of the <see cref="HelpCommand"/> class.
    /// </summary>
    /// <param name="output">The writer for output, or <see langword="null"/> for the console output.</param>
    /// <param name="error">The writer for errors, or <see langword="null"/> for the console error.</param>
    /// <param name="version">The version to show, or <see langword="null"/> for <see cref="Program.Version"/>.</param>
    private HelpCommand(TextWriter? output, TextWriter? error, string? version) =>
        _cli = HelpCli.Create(CreateOptions(output, error, version));

    /// <summary>
    ///     Gets the instance used by the tool, which writes to the console.
    /// </summary>
    internal static HelpCommand Default { get; } = new(null, null, null);

    /// <summary>
    ///     Gets the sentence that ends the usage text and points to <c>printmark help</c>.
    /// </summary>
    public string Footer => _cli.Footer;

    /// <summary>
    ///     Creates the options of the command-line helper; tests build the shipped catalog from
    ///     <see cref="HelpCliOptions.GetCatalogConfiguration"/>.
    /// </summary>
    /// <param name="output">The writer for output, or <see langword="null"/> for the console output.</param>
    /// <param name="error">The writer for errors, or <see langword="null"/> for the console error.</param>
    /// <param name="version">The version to show, or <see langword="null"/> for <see cref="Program.Version"/>.</param>
    /// <returns>The options.</returns>
    internal static HelpCliOptions CreateOptions(TextWriter? output = null, TextWriter? error = null, string? version = null) =>
        new()
        {
            ToolName = ToolName,
            Version = version ?? Program.Version,
            ConfigureCatalog = (builder, _) => PrintMarkHelp.Configure(builder)
                .AddSource(Cards)
                .ExpectedRoots(RootCardIds),
            UsageLines = [$"{ToolName} help [topic]", $"{ToolName} help --search <words>"],
            IndexPreamble = $"Start with '{ToolName} help getting-started'.",
            ExitCodes = new HelpCliExitCodes { Success = 0, UsageError = 1, InternalError = 1 },
            Output = output,
            Error = error
        };

    /// <summary>
    ///     Creates a help command that writes to the given writers.
    /// </summary>
    /// <param name="output">The writer for output.</param>
    /// <param name="error">The writer for errors.</param>
    /// <param name="version">The version to show, or <see langword="null"/> for <see cref="Program.Version"/>.</param>
    /// <returns>The new help command.</returns>
    internal static HelpCommand Create(TextWriter output, TextWriter error, string? version = null) =>
        new(output, error, version);

    /// <summary>
    ///     Runs the help command when the first argument is <c>help</c>.
    /// </summary>
    /// <param name="args">The command-line arguments of the tool.</param>
    /// <param name="exitCode">Receives the exit code when the command was answered.</param>
    /// <returns>
    ///     <see langword="true"/> when the command was answered; <see langword="false"/> when the tool should
    ///     continue with its own option parser.
    /// </returns>
    public bool TryRun(string[] args, out int exitCode) => _cli.TryRun(args, out exitCode);
}
