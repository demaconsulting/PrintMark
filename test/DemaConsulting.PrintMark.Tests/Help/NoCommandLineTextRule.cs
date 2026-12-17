using System.Text.RegularExpressions;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Testing;

namespace DemaConsulting.PrintMark.Tests.Help;

/// <summary>
///     A rule of the PrintMark help cards: the cards of the library never contain command-line text, so that every host
///     (a tool, an editor, or an AI agent) can serve them. The tool adds its own command examples in overlay cards.
/// </summary>
/// <remarks>
///     The rule finds the name of the tool used as a command word (<c>printmark</c> that is not part of a file name such
///     as <c>printmark.yaml</c>, a key such as <c>printmark: 1</c>, or a name such as <c>printmark-theme</c>), every
///     option written as <c>--name</c>, and every example of the kind <c>command</c>. It reports one error for each
///     distinct finding of a card.
/// </remarks>
internal sealed partial class NoCommandLineTextRule : IHelpCardRule
{
    /// <summary>
    ///     The rule identifier of the problems that this rule reports.
    /// </summary>
    internal const string RuleId = "no-command-line-text";

    /// <summary>
    ///     Finds the name of the tool where it is used as a word: not followed by a dot, a colon, a hyphen, or a letter, and
    ///     not preceded by a letter, a dot, or a hyphen.
    /// </summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex(@"(?<![\w.-])printmark(?![\w.:-])")]
    private static partial Regex ToolNameRegex();

    /// <summary>
    ///     Finds a long option such as <c>--strict</c>: two hyphens followed by a lower-case letter, not preceded by a
    ///     hyphen or a word character (so that <c>---</c> and <c>--&gt;</c> are not options).
    /// </summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex(@"(?<![\w-])--[a-z][a-z0-9-]+")]
    private static partial Regex OptionRegex();

    /// <summary>
    ///     Finds the command-line text in the text of one card.
    /// </summary>
    /// <param name="text">The text to scan.</param>
    /// <returns>The distinct findings, in order of appearance; empty when the text has no command-line text.</returns>
    internal static IReadOnlyList<string> Find(string text)
    {
        var findings = new List<string>();
        foreach (Match match in ToolNameRegex().Matches(text))
        {
            AddOnce(findings, $"the tool name '{match.Value}' used as a command");
        }

        foreach (Match match in OptionRegex().Matches(text))
        {
            AddOnce(findings, $"the option '{match.Value}'");
        }

        return findings;
    }

    /// <summary>
    ///     Checks one card: its title, summary, body, and every example.
    /// </summary>
    /// <param name="card">The card to check.</param>
    /// <returns>One error problem for each distinct finding.</returns>
    public IEnumerable<HelpProblem> Check(HelpCard card)
    {
        var file = card.LocalId + ".md";
        var problems = new List<HelpProblem>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void Report(string finding)
        {
            if (seen.Add(finding))
            {
                problems.Add(new HelpProblem(
                    HelpSeverity.Error,
                    RuleId,
                    card.SourceName,
                    file,
                    0,
                    $"A library card has command-line text: {finding}. Put commands in the overlay card of the tool."));
            }
        }

        foreach (var text in new[] { card.Title, card.Summary, card.Body })
        {
            foreach (var finding in Find(text))
            {
                Report(finding);
            }
        }

        foreach (var example in card.Examples)
        {
            if (example.Kind == HelpExample.CommandKind)
            {
                Report($"the command example '{example.Name}'");
                continue;
            }

            foreach (var text in new[] { example.Description, example.Content })
            {
                foreach (var finding in Find(text))
                {
                    Report($"{finding} in the example '{example.Name}'");
                }
            }
        }

        return problems;
    }

    /// <summary>
    ///     Adds a finding unless it is already in the list.
    /// </summary>
    /// <param name="findings">The list.</param>
    /// <param name="finding">The finding.</param>
    private static void AddOnce(List<string> findings, string finding)
    {
        if (!findings.Contains(finding))
        {
            findings.Add(finding);
        }
    }
}
