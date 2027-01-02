using DemaConsulting.PrintMark.Highlighting;
using DemaConsulting.PrintMark.Project;
using Md = Markdig.Syntax;

namespace DemaConsulting.PrintMark;

/// <summary>
///     The typed content of the Markdown parser: the listing that a fenced code block with <c>include=</c> makes from a
///     file, and the blocks of a source that is a code, text, or picture file of a project.
/// </summary>
/// <remarks>
///     The file of an <c>include=</c> fence is only ever shown as a listing: it is never parsed, so there is no recursion
///     (an included file cannot include another). Its problems are reported with <see cref="DiagnosticCodes.IncludeProblem"/>
///     at the line of the fence.
/// </remarks>
internal static partial class MarkdownParser
{
    /// <summary>
    ///     The include part of the converter.
    /// </summary>
    private sealed partial class Converter
    {
        /// <summary>
        ///     Converts a fenced code block that includes a file (<c>```cs {include="src/Parser.cs" lines="10-40"}</c>) into a
        ///     listing of the file.
        /// </summary>
        /// <remarks>
        ///     The listing has what the other attributes of the fence ask for (<c>caption</c>, <c>#lst:id</c>,
        ///     <c>line-numbers</c>, <c>start</c>, <c>highlight</c>, <c>font-size</c>, <c>wrap</c>), and the lines that
        ///     <c>lines</c> chooses. A problem is a warning (an error in a strict project): a file that cannot be read leaves
        ///     the block out, a body is ignored, a bad or out-of-range <c>lines</c> shows the whole file or the lines that
        ///     exist, and an unknown language shows plain text.
        /// </remarks>
        /// <param name="code">The Markdig code block.</param>
        /// <param name="line">One-based line where the block starts.</param>
        /// <param name="output">Receives the listing.</param>
        /// <returns><see langword="true"/> when the fence has <c>include=</c> and was handled, also when it left the block out.</returns>
        private bool TryConvertInclude(Md.CodeBlock code, int line, List<Block> output)
        {
            if (code is not Md.FencedCodeBlock { Info: { } info } fenced || string.IsNullOrWhiteSpace(info))
            {
                return false;
            }

            var attributes = ReadFenceAttributes(fenced, out var language);
            if (!attributes.TryGetValue("include", out var reference))
            {
                return false;
            }

            var severity = _links.Strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning;
            if (string.IsNullOrWhiteSpace(reference))
            {
                Report(DiagnosticCodes.IncludeProblem, "The fence has an empty include=; the block was left out.", line, severity);
                return true;
            }

            if (code.Lines.ToString().Trim().Length > 0)
            {
                Report(DiagnosticCodes.IncludeProblem, $"The fence that includes '{reference}' has a body; a fence with include= has none, so the body was ignored.", line, severity);
            }

            if (!_includes.TryRead(_source, reference, out var text, out var problem, out var decoding))
            {
                Report(DiagnosticCodes.IncludeProblem, $"{problem} The block was left out.", line, severity);
                return true;
            }

            // The file that is shown is not clean text: the warning is reported at this fence and names the included file
            if (decoding?.ToDiagnostic($"The included file '{reference}'", _source, (_source, line)) is { } finding)
            {
                _diagnostics.Add(finding.Severity == DiagnosticSeverity.Warning ? finding with { Severity = severity } : finding);
            }

            if (language is { Length: > 0 } && !CodeHighlighter.IsKnown(language))
            {
                Report(DiagnosticCodes.IncludeProblem, $"The language '{language}' of the fence that includes '{reference}' is not one that PrintMark highlights; the lines are shown as plain text.", line, severity);
            }

            language ??= FileKinds.LanguageOf(reference);
            var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').TrimEnd('\n');
            var selection = new LineSelection(normalized, 1, null);
            if (attributes.TryGetValue("lines", out var spec))
            {
                if (LineSpec.TryParse(spec, out var ranges, out var malformed))
                {
                    selection = LineSpec.Select(normalized, ranges);
                    if (selection.Problem is { } outside)
                    {
                        Report(DiagnosticCodes.IncludeProblem, $"The lines='{spec}' of the fence that includes '{reference}': {outside}", line, severity);
                    }
                }
                else
                {
                    Report(DiagnosticCodes.IncludeProblem, $"The lines of the fence that includes '{reference}': {malformed} The whole file is shown.", line, severity);
                }
            }

            output.Add(new CodeBlock(selection.Text, language, _source, line, ReadCodeOptions(attributes)));
            return true;
        }

        /// <summary>
        ///     Reads the language and the attributes that the info string of a fence gives: the first word and the attributes
        ///     after it, or the first class and the attributes of a Pandoc attribute block (<c>{.cs include="..."}</c>).
        /// </summary>
        /// <param name="fenced">The fenced code block, which has an info string.</param>
        /// <param name="language">Receives the language, or <see langword="null"/> when the fence names none.</param>
        /// <returns>The attributes by lower-case key.</returns>
        private static Dictionary<string, string> ReadFenceAttributes(Md.FencedCodeBlock fenced, out string? language)
        {
            var info = fenced.Info!.Trim();
            var arguments = (fenced.Arguments ?? string.Empty).Trim();
            if (info.StartsWith('{'))
            {
                var braced = ParseAttributes(info + " " + arguments);
                language = braced.Keys.FirstOrDefault(key => key.StartsWith('.') && key is not (".numberlines" or ".number-lines"))?[1..];
                return braced;
            }

            language = info.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries)[0];
            return ParseAttributes(info.Length > language.Length ? info[language.Length..] + " " + arguments : arguments);
        }
    }
}
