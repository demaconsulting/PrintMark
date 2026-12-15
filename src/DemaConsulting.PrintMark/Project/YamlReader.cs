using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     Reads the restricted YAML that PrintMark accepts in project, metadata, and front matter files into a
///     <see cref="YamlNode"/> tree, and reports everything it rejects as diagnostics with the line of the problem.
/// </summary>
/// <remarks>
///     <para>
///         The reader uses the event parser of the YAML library and builds its own tree, so no input can make the
///         library allocate or recurse beyond the caps here: the text may be at most <see cref="MaxTextLength"/>
///         (1,048,576) characters, nested at most <see cref="MaxDepth"/> (32) levels, and contain at most
///         <see cref="MaxNodes"/> (50,000) nodes. Each limit is inclusive: text of exactly that many characters, a node at
///         exactly that depth (the root is depth 1), and exactly that many nodes are accepted, and one more is rejected
///         with <see cref="DiagnosticCodes.ProjectFileProblem"/> naming the limit.
///     </para>
///     <para>
///         The accepted language is a plain subset: anchors, aliases, tags, merge keys (<c>&lt;&lt;</c>), null values
///         and null keys (an empty value, <c>~</c>, <c>null</c>, <c>Null</c>, or <c>NULL</c>; the message advises
///         <c>none</c>), non-text keys, and duplicate
///         keys are all rejected with <see cref="DiagnosticCodes.ProjectFileProblem"/>. All scalars stay text: the
///         plain keyword <c>none</c> is preserved (see <see cref="YamlScalar.IsNone"/>) and a binder decides what
///         <c>true</c> or <c>12</c> mean in its place.
///     </para>
///     <para>
///         A document that starts with <c>---</c> and ends with a second <c>---</c> (the metadata file style) yields
///         the first document; a second document with content is an error. The reader is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class YamlReader
{
    /// <summary>
    ///     The largest text, in characters, that is parsed (1 MiB).
    /// </summary>
    public const int MaxTextLength = 1024 * 1024;

    /// <summary>
    ///     The deepest nesting of collections and scalars that is accepted.
    /// </summary>
    public const int MaxDepth = 32;

    /// <summary>
    ///     The largest number of nodes (scalars, sequences, and maps) that is accepted.
    /// </summary>
    public const int MaxNodes = 50_000;

    /// <summary>
    ///     Reads YAML text into a tree.
    /// </summary>
    /// <param name="text">The YAML text. Must not be null.</param>
    /// <param name="source">The name of the file, used in the diagnostics and the nodes. Must not be null.</param>
    /// <param name="diagnostics">Receives the problems found. Must not be null.</param>
    /// <param name="lineOffset">
    ///     The number of lines to add to every reported line, for text that is embedded in another file (front matter).
    /// </param>
    /// <param name="errorSeverity">The severity of every problem; <see cref="DiagnosticSeverity.Warning"/> for optional input.</param>
    /// <returns>
    ///     The root node, or <see langword="null"/> when the text is empty or a problem was reported.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static YamlNode? Read(
        string text,
        string source,
        List<Diagnostic> diagnostics,
        int lineOffset = 0,
        DiagnosticSeverity errorSeverity = DiagnosticSeverity.Error)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(diagnostics);

        var builder = new TreeBuilder(source, diagnostics, lineOffset, errorSeverity);
        if (text.Length > MaxTextLength)
        {
            builder.Report(1, $"The file is larger than the limit of {MaxTextLength} characters.");
            return null;
        }

        try
        {
            return builder.ReadDocuments(new Parser(new StringReader(text)));
        }
        catch (RejectedException)
        {
            // The problem was reported where it was found
            return null;
        }
        catch (Exception ex) when (ex is YamlException or InvalidOperationException)
        {
            // The scanner of the YAML library raises a plain InvalidOperationException for some malformed flow
            // collections, and YamlException for everything else it detects; both mean "this is not valid YAML"
            var line = ex is YamlException yaml ? (int)yaml.Start.Line : 1;
            var message = ex is YamlException syntax ? syntax.Message : "The text is not valid YAML.";
            builder.Report(line, $"The YAML is not valid: {message}");
            return null;
        }
    }

    /// <summary>
    ///     Thrown inside the reader to stop at the first rejected construct; never leaves the reader.
    /// </summary>
    /// <remarks>
    ///     The type is private to the reader on purpose: it is a control-flow signal, not part of any API.
    /// </remarks>
#pragma warning disable S3871 // Exception types should be public: this one is an internal control-flow signal
    private sealed class RejectedException : Exception
#pragma warning restore S3871
    {
    }

    /// <summary>
    ///     Builds the tree from the events of one parse.
    /// </summary>
    private sealed class TreeBuilder(string source, List<Diagnostic> diagnostics, int lineOffset, DiagnosticSeverity severity)
    {
        /// <summary>
        ///     The number of nodes built so far.
        /// </summary>
        private int _nodes;

        /// <summary>
        ///     The event source of the parse in progress.
        /// </summary>
        private Parser _parser = null!;

        /// <summary>
        ///     Adds a diagnostic for a line of the text.
        /// </summary>
        /// <param name="line">The one-based line within the text.</param>
        /// <param name="message">The message.</param>
        public void Report(int line, string message) =>
            diagnostics.Add(new Diagnostic(severity, DiagnosticCodes.ProjectFileProblem, message, source, line + lineOffset));

        /// <summary>
        ///     Reads all documents of the stream; the first gives the tree.
        /// </summary>
        /// <param name="parser">The parser positioned before the first event.</param>
        /// <returns>The root of the first document, or null when it is empty.</returns>
        public YamlNode? ReadDocuments(Parser parser)
        {
            _parser = parser;
            YamlNode? root = null;
            var index = 0;

            while (Next() is { } current)
            {
                if (current is StreamEnd)
                {
                    break;
                }

                if (current is not DocumentStart)
                {
                    continue;
                }

                var first = Next() ?? throw new RejectedException();
                var empty = first is Scalar { Style: ScalarStyle.Plain, Value.Length: 0 };

                if (index == 0)
                {
                    // An empty first document (a file with no content) is "nothing", not a null value
                    root = empty ? null : ReadNode(first, 1);
                }
                else if (!empty)
                {
                    throw Reject(first.Start, "Only one YAML document is allowed; remove the extra '---' section.");
                }

                // Consume the closing event of the document
                Next();
                index++;
            }

            return root;
        }

        /// <summary>
        ///     Moves to the next event.
        /// </summary>
        /// <returns>The event, or null at the end.</returns>
        private ParsingEvent? Next() => _parser.MoveNext() ? _parser.Current : null;

        /// <summary>
        ///     Creates the exception that stops reading.
        /// </summary>
        /// <returns>The exception.</returns>
        private static RejectedException RejectedAt() => new();

        /// <summary>
        ///     Reports a rejected construct.
        /// </summary>
        /// <param name="mark">The place of the construct.</param>
        /// <param name="message">The message.</param>
        /// <returns>The exception to throw to stop reading.</returns>
        private RejectedException Reject(Mark mark, string message)
        {
            Report((int)mark.Line, message);
            return RejectedAt();
        }

        /// <summary>
        ///     Builds the node that starts with an event.
        /// </summary>
        /// <param name="current">The first event of the node.</param>
        /// <param name="depth">The nesting depth of the node, from one.</param>
        /// <returns>The node.</returns>
        private YamlNode ReadNode(ParsingEvent current, int depth)
        {
            if (depth > MaxDepth)
            {
                throw Reject(current.Start, $"The nesting is deeper than the limit of {MaxDepth} levels.");
            }

            if (++_nodes > MaxNodes)
            {
                throw Reject(current.Start, $"The file has more than the limit of {MaxNodes} nodes.");
            }

            switch (current)
            {
                case AnchorAlias:
                    throw Reject(current.Start, "Aliases are not supported; write the value out.");

                case Scalar scalar:
                    return ReadScalar(scalar);

                case SequenceStart sequence:
                    RejectDecoration(sequence.Anchor, sequence.Tag, sequence.Start);
                    return ReadSequence(sequence, depth);

                case MappingStart mapping:
                    RejectDecoration(mapping.Anchor, mapping.Tag, mapping.Start);
                    return ReadMap(mapping, depth);
            }

            throw Reject(current.Start, "Unexpected YAML construct.");
        }

        /// <summary>
        ///     Rejects an anchor or a tag.
        /// </summary>
        /// <param name="anchor">The anchor of the node.</param>
        /// <param name="tag">The tag of the node.</param>
        /// <param name="mark">The place of the node.</param>
        private void RejectDecoration(AnchorName anchor, TagName tag, Mark mark)
        {
            if (!anchor.IsEmpty)
            {
                throw Reject(mark, "Anchors are not supported; write the value out.");
            }

            if (!tag.IsEmpty)
            {
                throw Reject(mark, "Tags are not supported; remove the tag.");
            }
        }

        /// <summary>
        ///     Builds a scalar and rejects nulls.
        /// </summary>
        /// <param name="scalar">The scalar event.</param>
        /// <returns>The scalar node.</returns>
        private YamlScalar ReadScalar(Scalar scalar)
        {
            RejectDecoration(scalar.Anchor, scalar.Tag, scalar.Start);
            var plain = scalar.Style == ScalarStyle.Plain;
            if (plain && scalar.Value is "" or "~" or "null" or "Null" or "NULL")
            {
                throw Reject(scalar.Start, "A null (empty) value is not supported; use 'none', 'enabled: false', or omit the key.");
            }

            return new YamlScalar(source, (int)scalar.Start.Line + lineOffset, (int)scalar.Start.Column, scalar.Value, plain);
        }

        /// <summary>
        ///     Builds a sequence.
        /// </summary>
        /// <param name="start">The start event.</param>
        /// <param name="depth">The depth of the sequence.</param>
        /// <returns>The sequence node.</returns>
        private YamlSequence ReadSequence(SequenceStart start, int depth)
        {
            var items = new List<YamlNode>();
            while (Next() is { } current && current is not SequenceEnd)
            {
                items.Add(ReadNode(current, depth + 1));
            }

            return new YamlSequence(source, (int)start.Start.Line + lineOffset, (int)start.Start.Column, items);
        }

        /// <summary>
        ///     Builds a map and rejects merge keys, non-text keys, and duplicate keys.
        /// </summary>
        /// <param name="start">The start event.</param>
        /// <param name="depth">The depth of the map.</param>
        /// <returns>The map node.</returns>
        private YamlMap ReadMap(MappingStart start, int depth)
        {
            var entries = new List<YamlEntry>();
            var keys = new HashSet<string>(StringComparer.Ordinal);

            while (Next() is { } current && current is not MappingEnd)
            {
                if (current is not Scalar key)
                {
                    throw Reject(current.Start, "Map keys must be text.");
                }

                RejectDecoration(key.Anchor, key.Tag, key.Start);
                if (key.Style == ScalarStyle.Plain && key.Value == "<<")
                {
                    throw Reject(key.Start, "Merge keys ('<<') are not supported; write the entries out.");
                }

                if (key.Style == ScalarStyle.Plain && key.Value is "" or "~" or "null" or "Null" or "NULL")
                {
                    throw Reject(key.Start, "A null (empty) key is not supported.");
                }

                if (!keys.Add(key.Value))
                {
                    throw Reject(key.Start, $"The key '{key.Value}' appears more than once in the same map.");
                }

                var valueEvent = Next() ?? throw new RejectedException();
                entries.Add(new YamlEntry(key.Value, (int)key.Start.Line + lineOffset, (int)key.Start.Column, ReadNode(valueEvent, depth + 1)));
            }

            return new YamlMap(source, (int)start.Start.Line + lineOffset, (int)start.Start.Column, entries);
        }
    }
}
