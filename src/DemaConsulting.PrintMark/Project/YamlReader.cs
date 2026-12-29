using SharpYaml;
using SharpYaml.Events;
using YamlElement = SharpYaml.Model.YamlElement;
using YamlMapping = SharpYaml.Model.YamlMapping;
using YamlSequenceElement = SharpYaml.Model.YamlSequence;
using YamlValue = SharpYaml.Model.YamlValue;

namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     Reads the YAML that PrintMark accepts in project, metadata, and front matter files into a
///     <see cref="YamlNode"/> tree, and reports everything it rejects as diagnostics with the line of the problem.
/// </summary>
/// <remarks>
///     <para>
///         The text is parsed as strict YAML 1.2 with the Core schema by <c>YamlSerializer.Deserialize&lt;YamlElement&gt;</c>
///         of SharpYaml with explicit options: the nesting limit <see cref="MaxDepth"/> (a deeper document would
///         overflow the stack), an alias expansion limit of <see cref="MaxNodes"/> nodes (an alias bomb), and the name
///         of the file. Nothing is relaxed or rewritten before parsing, so <c>yes</c>, <c>on</c>, <c>0777</c>, and
///         <c>&lt;&lt;</c> have no special meaning (they are plain text), and the text of every scalar is kept as
///         written. The library builds the tree of the first document only, accepts a repeated key, and does not look
///         at the start of the document stream again, so the reader adds the few checks that it does not make (below).
///         The model of the library, and not a typed model, is the target because every node of PrintMark's own tree
///         carries <c>file:line:column</c> for the diagnostics of the binders, which a typed object cannot give.
///     </para>
///     <para>
///         Limits: the text may be at most <see cref="MaxTextLength"/> (1,048,576) characters, nested at most
///         <see cref="MaxDepth"/> (32) levels, and contain at most <see cref="MaxNodes"/> (50,000) nodes (a node that an
///         alias repeats counts each time). Each limit is inclusive: text of exactly that many characters, a node at
///         exactly that depth (the root is depth 1), and exactly that many nodes are accepted, and one more is rejected
///         with <see cref="DiagnosticCodes.ProjectFileProblem"/> naming the limit.
///     </para>
///     <para>
///         The accepted language is the YAML 1.2 Core schema as a plain subset: a repeated key in one map (also one
///         that an alias or a quoted spelling repeats), tags, the merge key (<c>&lt;&lt;</c>, which YAML 1.2 does not
///         define), null values and null keys (an empty value, <c>~</c>, <c>null</c>, <c>Null</c>, or <c>NULL</c>; the
///         message advises <c>none</c>), and non-text keys are rejected with
///         <see cref="DiagnosticCodes.ProjectFileProblem"/>. Anchors and aliases are accepted within the limits. All
///         scalars stay text: the plain keyword <c>none</c> is preserved (see <see cref="YamlScalar.IsNone"/>) and a binder
///         decides what <c>true</c> or <c>12</c> mean in its place.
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
            // Strict YAML 1.2, Core schema, bounded depth and alias expansion; the first document only
            var options = new YamlSerializerOptions
            {
                Schema = YamlSchemaKind.Core,
                MaxDepth = MaxDepth,
                MaxAliasExpansion = MaxNodes,
                SourceName = source,
            };
            var root = YamlSerializer.Deserialize<YamlElement>(text, options);

            // The deserializer ignores everything after the first document
            builder.CheckSingleDocument(text);

            // An empty document (a file with no content, or only a marker) is "nothing", not a null value
            return root is null or YamlValue { Scalar: { Style: ScalarStyle.Plain, Value: null or "" } }
                ? null
                : builder.Convert(root, 1);
        }
        catch (RejectedException)
        {
            // The problem was reported where it was found
            return null;
        }
        catch (YamlException ex)
        {
            // Everything that the parser and the deserializer refuse is a YamlException with the place of the problem
            var message = string.IsNullOrEmpty(ex.Reason) ? ex.Message : ex.Reason;
            builder.Report(ex.Start.Line + 1, $"The YAML is not valid: {message}");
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
    ///     Checks the document stream and converts the model of SharpYaml into the tree of PrintMark.
    /// </summary>
    private sealed class TreeBuilder(string source, List<Diagnostic> diagnostics, int lineOffset, DiagnosticSeverity severity)
    {
        /// <summary>
        ///     The number of nodes built so far.
        /// </summary>
        private int _nodes;

        /// <summary>
        ///     Adds a diagnostic for a line of the text.
        /// </summary>
        /// <param name="line">The one-based line within the text.</param>
        /// <param name="message">The message.</param>
        public void Report(int line, string message) =>
            diagnostics.Add(new Diagnostic(severity, DiagnosticCodes.ProjectFileProblem, message, source, line + lineOffset));

        /// <summary>
        ///     Rejects a second document that has content; empty documents (the closing marker of a metadata file) pass.
        /// </summary>
        /// <param name="text">The YAML text.</param>
        /// <exception cref="RejectedException">Thrown, after the problem is reported, when a later document has content.</exception>
        public void CheckSingleDocument(string text)
        {
            using var reader = new StringReader(text);
            var parser = Parser.CreateParser(reader, MaxDepth);
            var documents = 0;

            while (parser.MoveNext())
            {
                if (parser.Current is not DocumentStart || ++documents == 1)
                {
                    continue;
                }

                // A later document must be empty: its first event is an empty plain scalar
                if (parser.MoveNext() &&
                    parser.Current is { } first and not Scalar { Style: ScalarStyle.Plain, Value: null or "", Tag: null or "", Anchor: null or "" })
                {
                    throw Reject(first.Start, "Only one YAML document is allowed; remove the extra '---' section.");
                }
            }
        }

        /// <summary>
        ///     Builds the node of an element.
        /// </summary>
        /// <param name="element">The element of the model.</param>
        /// <param name="depth">The nesting depth of the node, from one.</param>
        /// <returns>The node.</returns>
        public YamlNode Convert(YamlElement element, int depth)
        {
            var start = StartOf(element);
            if (depth > MaxDepth)
            {
                throw Reject(start, $"The nesting is deeper than the limit of {MaxDepth} levels.");
            }

            if (++_nodes > MaxNodes)
            {
                throw Reject(start, $"The file has more than the limit of {MaxNodes} nodes.");
            }

            RejectTag(element, start);
            return element switch
            {
                YamlValue value => ConvertScalar(value),
                YamlSequenceElement sequence => ConvertSequence(sequence, depth),
                YamlMapping mapping => ConvertMap(mapping, depth),
                _ => throw Reject(start, "Unexpected YAML construct."),
            };
        }

        /// <summary>
        ///     Gets the place where an element starts.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The mark; the first position for an element of an unknown kind.</returns>
        private static Mark StartOf(YamlElement element) =>
            element switch
            {
                YamlValue value => value.Scalar.Start,
                YamlSequenceElement sequence => sequence.SequenceStart.Start,
                YamlMapping mapping => mapping.MappingStart.Start,
                _ => default,
            };

        /// <summary>
        ///     Creates the exception that stops reading, after reporting the problem.
        /// </summary>
        /// <param name="mark">The place of the construct.</param>
        /// <param name="message">The message.</param>
        /// <returns>The exception to throw to stop reading.</returns>
        private RejectedException Reject(Mark mark, string message)
        {
            Report(mark.Line + 1, message);
            return new RejectedException();
        }

        /// <summary>
        ///     Rejects a tag: a tag changes what a value means, and PrintMark keeps every scalar as text.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="mark">The place of the element.</param>
        private void RejectTag(YamlElement element, Mark mark)
        {
            if (!string.IsNullOrEmpty(element.Tag))
            {
                throw Reject(mark, "Tags are not supported; remove the tag.");
            }
        }

        /// <summary>
        ///     Tells whether plain text is a null of the Core schema.
        /// </summary>
        /// <param name="text">The text of a plain scalar.</param>
        /// <returns><see langword="true"/> for an empty text, <c>~</c>, <c>null</c>, <c>Null</c>, and <c>NULL</c>.</returns>
        private static bool IsNull(string? text) => text is null or "" or "~" or "null" or "Null" or "NULL";

        /// <summary>
        ///     Builds a scalar and rejects nulls.
        /// </summary>
        /// <param name="value">The scalar element.</param>
        /// <returns>The scalar node.</returns>
        private YamlScalar ConvertScalar(YamlValue value)
        {
            var scalar = value.Scalar;
            var plain = scalar.Style == ScalarStyle.Plain;
            if (plain && IsNull(scalar.Value))
            {
                throw Reject(scalar.Start, "A null (empty) value is not supported; use 'none', 'enabled: false', or omit the key.");
            }

            return new YamlScalar(source, scalar.Start.Line + 1 + lineOffset, scalar.Start.Column + 1, scalar.Value ?? string.Empty, plain);
        }

        /// <summary>
        ///     Builds a sequence.
        /// </summary>
        /// <param name="sequence">The sequence element.</param>
        /// <param name="depth">The depth of the sequence.</param>
        /// <returns>The sequence node.</returns>
        private YamlSequence ConvertSequence(YamlSequenceElement sequence, int depth)
        {
            var items = new List<YamlNode>(sequence.Count);
            foreach (var item in sequence)
            {
                // A null element is an item with no value: the same null that a scalar can be
                items.Add(item is null
                    ? throw Reject(sequence.SequenceStart.Start, "A null (empty) value is not supported; use 'none', 'enabled: false', or omit the key.")
                    : Convert(item, depth + 1));
            }

            var start = sequence.SequenceStart.Start;
            return new YamlSequence(source, start.Line + 1 + lineOffset, start.Column + 1, items);
        }

        /// <summary>
        ///     Builds a map and rejects merge keys, non-text keys, null keys, and duplicate keys.
        /// </summary>
        /// <param name="mapping">The map element.</param>
        /// <param name="depth">The depth of the map.</param>
        /// <returns>The map node.</returns>
        private YamlMap ConvertMap(YamlMapping mapping, int depth)
        {
            var entries = new List<YamlEntry>(mapping.Count);
            var keys = new HashSet<string>(StringComparer.Ordinal);

            foreach (var (keyElement, valueElement) in mapping)
            {
                if (keyElement is not YamlValue { Scalar: var key })
                {
                    throw Reject(StartOf(keyElement), "Map keys must be text.");
                }

                RejectTag(keyElement, key.Start);
                var plain = key.Style == ScalarStyle.Plain;
                if (plain && key.Value == "<<")
                {
                    throw Reject(key.Start, "Merge keys ('<<') are not supported; write the entries out.");
                }

                if (plain && IsNull(key.Value))
                {
                    throw Reject(key.Start, "A null (empty) key is not supported.");
                }

                var keyText = key.Value ?? string.Empty;
                if (!keys.Add(keyText))
                {
                    throw Reject(key.Start, $"The key '{keyText}' appears more than once in the same map.");
                }

                var value = valueElement is null
                    ? throw Reject(key.Start, "A null (empty) value is not supported; use 'none', 'enabled: false', or omit the key.")
                    : Convert(valueElement, depth + 1);
                entries.Add(new YamlEntry(keyText, key.Start.Line + 1 + lineOffset, key.Start.Column + 1, value));
            }

            var start = mapping.MappingStart.Start;
            return new YamlMap(source, start.Line + 1 + lineOffset, start.Column + 1, entries);
        }
    }
}
