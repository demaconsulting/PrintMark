using System.Text;
using System.Xml;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     The custom properties of a document after they were read, checked, and ordered: the namespace and prefix they are
///     written under, the facts for the XMP packet, and the copies for the information dictionary.
/// </summary>
/// <param name="Namespace">The XMP namespace of the facts.</param>
/// <param name="Prefix">The XMP prefix of the namespace.</param>
/// <param name="Facts">The facts (name and text) in ordinal order of the name; every one is valid.</param>
/// <param name="InfoEntries">The facts that are also written to the information dictionary, in ordinal order of the name.</param>
internal sealed record ResolvedProperties(
    string Namespace,
    string Prefix,
    IReadOnlyList<KeyValuePair<string, string>> Facts,
    IReadOnlyList<KeyValuePair<string, string>> InfoEntries)
{
    /// <summary>
    ///     Gets the set that has no facts, which writes nothing.
    /// </summary>
    public static ResolvedProperties Empty { get; } = new(
        CompileOptions.DefaultCustomPropertyNamespace,
        CompileOptions.DefaultCustomPropertyPrefix,
        [],
        []);
}

/// <summary>
///     Reads the custom properties of a document: the <c>custom-properties</c> block of the metadata and the facts of the
///     host, checked and merged into the set that the renderer writes.
/// </summary>
/// <remarks>
///     <para>
///         <b>Sources.</b> The block <c>custom-properties</c> of the layered metadata (front matter, metadata files, project
///         metadata, and <c>--meta</c>) has the optional keys <c>namespace</c>, <c>prefix</c>, and <c>info</c>, and the facts
///         under <c>values</c>. The host gives facts with <see cref="CompileOptions.CustomProperties"/> and may set the
///         namespace, the prefix, and the copy to the information dictionary.
///     </para>
///     <para>
///         <b>Precedence.</b> The host wins, fact by fact: a fact of the host replaces the fact of the content with the same
///         name, and a name of the host that is not valid still reserves the name, so the content can never supply what the
///         host tried to control. A namespace or prefix that is not usable (the effective one, host over content over the
///         default) writes no fact at all, because the facts would be unreachable for a reader.
///     </para>
///     <para>
///         <b>Values.</b> A value of the content is a field template that is expanded against the static metadata and the
///         constants of the theme (<c>{docnumber}</c>, <c>{theme.name}</c>), so that the fact equals what the document
///         states; a fact whose expansion has a problem (a field without a value, a page field, bad syntax) is left out and
///         reported, never written empty or half expanded. A value of the host is literal. Neither is trimmed or
///         collapsed; a line break becomes a line feed.
///     </para>
///     <para>
///         <b>Determinism.</b> The facts are ordered by the ordinal order of the name, so the order of the front matter and
///         of the dictionary of the host does not change the output, and nothing reads the clock, the machine, the culture,
///         or a path.
///     </para>
///     <para>
///         The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class DocumentProperties
{
    /// <summary>
    ///     The metadata key of the block.
    /// </summary>
    internal const string Key = "custom-properties";

    /// <summary>
    ///     The most facts that are written; the first ones in ordinal order of the name are kept.
    /// </summary>
    internal const int MaxProperties = 256;

    /// <summary>
    ///     The most characters a value has.
    /// </summary>
    internal const int MaxValueLength = 4096;

    /// <summary>
    ///     The most UTF-8 bytes a name has (the implementation limit of a PDF name is 127 bytes).
    /// </summary>
    internal const int MaxNameBytes = 127;

    /// <summary>
    ///     The keys that the block has.
    /// </summary>
    private static readonly HashSet<string> BlockKeys = new(StringComparer.Ordinal) { "namespace", "prefix", "info", "values" };

    /// <summary>
    ///     The nine keys of the information dictionary that PDF defines and that a custom entry may not use.
    /// </summary>
    private static readonly HashSet<string> StandardInfoKeys = new(StringComparer.Ordinal)
    {
        "Title", "Author", "Subject", "Keywords", "Creator", "Producer", "CreationDate", "ModDate", "Trapped"
    };

    /// <summary>
    ///     The namespaces that the PDF library writes itself and that custom properties may not use.
    /// </summary>
#pragma warning disable S5332 // XML namespace identifiers are names, not addresses that are ever fetched
    private static readonly HashSet<string> ManagedNamespaces = new(StringComparer.Ordinal)
    {
        "http://purl.org/dc/elements/1.1/",
        "http://ns.adobe.com/xap/1.0/",
        "http://ns.adobe.com/xap/1.0/rights/",
        "http://ns.adobe.com/xap/1.0/mm/",
        "http://ns.adobe.com/pdf/1.3/",
        "http://www.aiim.org/pdfa/ns/id/",
        "http://www.aiim.org/pdfa/ns/extension/",
        "http://www.aiim.org/pdfa/ns/schema#",
        "http://www.aiim.org/pdfa/ns/property#",
        "http://www.aiim.org/pdfa/ns/type#",
        "http://www.aiim.org/pdfa/ns/field#",
        "http://www.aiim.org/pdfua/ns/id/",
        "http://www.w3.org/1999/02/22-rdf-syntax-ns#",
        "http://www.w3.org/XML/1998/namespace",
        "adobe:ns:meta/"
    };
#pragma warning restore S5332

    /// <summary>
    ///     The prefixes of the namespaces that the PDF library writes itself.
    /// </summary>
    private static readonly HashSet<string> ReservedPrefixes = new(StringComparer.Ordinal)
    {
        "dc", "xmp", "xmpRights", "xmpMM", "pdf", "pdfaid", "pdfaExtension", "pdfaSchema", "pdfaProperty", "pdfaType",
        "pdfaField", "pdfuaid", "rdf", "x", "xml"
    };

    /// <summary>
    ///     A fact on its way to the result.
    /// </summary>
    /// <param name="Name">The name.</param>
    /// <param name="Value">The text, with its line breaks normalized.</param>
    /// <param name="Place">The place of the key in a file, or <see langword="null"/> for a fact of the host.</param>
    private sealed record Fact(string Name, string Value, SourcePlace? Place);

    /// <summary>
    ///     A setting of the block or of the host.
    /// </summary>
    /// <param name="Text">The text, or <see langword="null"/> when the setting is not a text.</param>
    /// <param name="Place">The place of the key, or <see langword="null"/> for the host.</param>
    private sealed record Setting(string? Text, SourcePlace? Place);

    /// <summary>
    ///     Tells whether a text starts with a URI scheme (a letter, then letters, digits, plus, dot, or hyphen, then a colon),
    ///     so that a text such as <c>/docs</c> is never an absolute URI on one operating system and a relative one on another.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when the text starts with a scheme and its colon.</returns>
    private static bool HasScheme(string text)
    {
        if (text.Length == 0 || !char.IsAsciiLetter(text[0]))
        {
            return false;
        }

        var end = 1;
        while (end < text.Length && (char.IsAsciiLetterOrDigit(text[end]) || text[end] is '+' or '.' or '-'))
        {
            end++;
        }

        return end < text.Length && text[end] == ':';
    }

    /// <summary>
    ///     Reads, checks, merges, and orders the custom properties of a document.
    /// </summary>
    /// <param name="metadata">The layered metadata, which holds the <c>custom-properties</c> block and the fields of its templates.</param>
    /// <param name="themeConstants">The theme constants that <c>{theme.name}</c> reads, or null for none.</param>
    /// <param name="hostValues">The facts of the host by name; their values are literal.</param>
    /// <param name="hostNamespace">The namespace of the host, or null to follow the block.</param>
    /// <param name="hostPrefix">The prefix of the host, or null to follow the block.</param>
    /// <param name="hostInInfo">Whether the host asks for the copy to the information dictionary, or null to follow the block.</param>
    /// <param name="infoAllowed">Whether the information dictionary may hold custom entries (it may not in PDF/A-4).</param>
    /// <param name="strict">Whether a warning of this class is an error.</param>
    /// <param name="metadataPlace">The place of the metadata, which a report names when the block has none, or null.</param>
    /// <param name="diagnostics">Receives the problems.</param>
    /// <returns>The facts to write; <see cref="ResolvedProperties.Empty"/> when there are none or the namespace or prefix is not usable.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument that is not optional is null.</exception>
    public static ResolvedProperties Resolve(
        MetaMap metadata,
        IReadOnlyDictionary<string, string>? themeConstants,
        IReadOnlyDictionary<string, string> hostValues,
        string? hostNamespace,
        string? hostPrefix,
        bool? hostInInfo,
        bool infoAllowed,
        bool strict,
        SourcePlace? metadataPlace,
        List<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(hostValues);
        ArgumentNullException.ThrowIfNull(diagnostics);

        var block = ReadBlock(metadata, metadataPlace, strict, diagnostics);
        if (block is null && hostValues.Count == 0 && hostNamespace is null && hostPrefix is null && hostInInfo is null)
        {
            return ResolvedProperties.Empty;
        }

        var blockPlace = block?.Place ?? metadataPlace;

        // The namespace and the prefix decide whether any fact can be found, so a bad one writes nothing at all
        var ns = ReadText(hostNamespace, block, "namespace", CompileOptions.DefaultCustomPropertyNamespace, blockPlace, diagnostics, "CompileOptions.CustomPropertyNamespace");
        var prefix = ReadText(hostPrefix, block, "prefix", CompileOptions.DefaultCustomPropertyPrefix, blockPlace, diagnostics, "CompileOptions.CustomPropertyPrefix");
        var usable = true;
        if (ns.Text is null || !IsValidNamespace(ns.Text))
        {
            usable = false;
            if (ns.Text is not null)
            {
                diagnostics.Add(Problem(ns.Place, $"The custom property namespace '{Show(ns.Text)}' is not an absolute URI without white space or control characters that the PDF library does not manage itself; no custom property was written."));
            }
        }

        if (prefix.Text is null || !IsValidPrefix(prefix.Text))
        {
            usable = false;
            if (prefix.Text is not null)
            {
                diagnostics.Add(Problem(prefix.Place, $"The custom property prefix '{Show(prefix.Text)}' is not an XML name without a colon, or starts with 'xml', or is the prefix of a namespace that the PDF library manages itself; no custom property was written."));
            }
        }

        var copyToInfo = hostInInfo ?? ReadInfo(block, diagnostics);
        var facts = new Dictionary<string, Fact>(StringComparer.Ordinal);

        // The names of the host are decided first: a name the host gave (valid or not) is never taken from the content
        var reserved = new HashSet<string>(hostValues.Keys, StringComparer.Ordinal);
        AddContentFacts(block, reserved, themeConstants, metadata, metadataPlace, diagnostics, facts);
        AddHostFacts(hostValues, diagnostics, facts);
        if (!usable)
        {
            return ResolvedProperties.Empty;
        }

        var ordered = facts.Values.OrderBy(fact => fact.Name, StringComparer.Ordinal).ToList();
        if (ordered.Count > MaxProperties)
        {
            diagnostics.Add(Problem(blockPlace, $"{ordered.Count} custom properties were given, and at most {MaxProperties} are written; the {ordered.Count - MaxProperties} that come last in ordinal order of the name were left out."));
            ordered.RemoveRange(MaxProperties, ordered.Count - MaxProperties);
        }

        var infoEntries = copyToInfo ? InfoCopies(ordered, infoAllowed, strict, diagnostics) : [];
        return new ResolvedProperties(
            ns.Text!,
            prefix.Text!,
            ordered.Select(fact => new KeyValuePair<string, string>(fact.Name, fact.Value)).ToList(),
            infoEntries);
    }

    /// <summary>
    ///     Tells whether a name can be a custom property in the XMP packet: an XML name without a colon (an NCName) of at
    ///     most <see cref="MaxNameBytes"/> UTF-8 bytes.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns><see langword="true"/> when the name is valid.</returns>
    internal static bool IsValidName(string name) =>
        name.Length > 0 && IsNcName(name) && Encoding.UTF8.GetByteCount(name) <= MaxNameBytes;

    /// <summary>
    ///     Tells whether a text is an XML name without a colon (an NCName).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when the text is an NCName.</returns>
    private static bool IsNcName(string text) => XmlReader.IsName(text) && !text.Contains(':', StringComparison.Ordinal);

    /// <summary>
    ///     Tells whether a name can be an entry of the information dictionary: a valid name (an NCName has no PDF
    ///     delimiter, white space, number sign, or control character) that is not one of the nine standard keys.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns><see langword="true"/> when the name can be a custom entry.</returns>
    internal static bool IsValidInfoName(string name) => IsValidName(name) && !StandardInfoKeys.Contains(name);

    /// <summary>
    ///     Tells whether a text can be the namespace of the custom properties: an absolute URI that starts with a scheme,
    ///     has no white space or control character, and is not a namespace that the PDF library manages itself.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when the namespace is usable.</returns>
    internal static bool IsValidNamespace(string text) =>
        text.Length > 0
        && HasScheme(text)
        && !text.Any(c => char.IsWhiteSpace(c) || char.IsControl(c))
        && !ManagedNamespaces.Contains(text)
        && Uri.TryCreate(text, UriKind.Absolute, out _);

    /// <summary>
    ///     Tells whether a text can be the prefix of the namespace: an XML name without a colon that does not start with
    ///     <c>xml</c> in any letter case and is not the prefix of a namespace that the PDF library manages itself.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when the prefix is usable.</returns>
    internal static bool IsValidPrefix(string text) =>
        text.Length > 0
        && IsNcName(text)
        && !text.StartsWith("xml", StringComparison.OrdinalIgnoreCase)
        && !ReservedPrefixes.Contains(text);

    /// <summary>
    ///     Gives the text of a value as it is written: a carriage return, alone or before a line feed, becomes a line feed
    ///     (XMP readers normalize it anyway, and the PDF library refuses it).
    /// </summary>
    /// <param name="value">The text.</param>
    /// <returns>The normalized text.</returns>
    internal static string NormalizeValue(string value) =>
        value.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    /// <summary>
    ///     Finds why a value cannot be written.
    /// </summary>
    /// <param name="value">The normalized text.</param>
    /// <returns>The reason, or <see langword="null"/> when the value is valid.</returns>
    internal static string? ValueProblem(string value)
    {
        if (value.Length > MaxValueLength)
        {
            return $"is longer than {MaxValueLength} characters";
        }

        var index = 0;
        while (index < value.Length)
        {
            var c = value[index];
            if (char.IsHighSurrogate(c) && index + 1 < value.Length && char.IsLowSurrogate(value[index + 1]))
            {
                index += 2;
                continue;
            }

            if (char.IsSurrogate(c))
            {
                return "has a lone surrogate";
            }

            if ((char.IsControl(c) && c != '\n' && c != '\t') || c is (char)65534 or (char)65535)
            {
                return $"has the control character U+{(int)c:X4}";
            }

            index++;
        }

        return null;
    }

    /// <summary>
    ///     Reads the block from the metadata and reports the keys it does not have.
    /// </summary>
    /// <param name="metadata">The layered metadata.</param>
    /// <param name="metadataPlace">The place of the metadata, or null.</param>
    /// <param name="strict">Whether an unknown key is an error.</param>
    /// <param name="diagnostics">Receives the problems.</param>
    /// <returns>The block, or <see langword="null"/> when there is none (or it is not a map, which is reported).</returns>
    private static MetaMap? ReadBlock(MetaMap metadata, SourcePlace? metadataPlace, bool strict, List<Diagnostic> diagnostics)
    {
        if (!metadata.TryGet(Key, out var raw))
        {
            return null;
        }

        if (raw is not MetaMap block)
        {
            // Deliberately empty (the plain word none, or an empty text) is no block
            if (raw is not MetaScalar { Text.Length: 0 })
            {
                diagnostics.Add(Problem(raw.Place ?? metadataPlace, $"The '{Key}' key must be a map with the keys namespace, prefix, info, and values, not a text or a list."));
            }

            return null;
        }

        foreach (var (name, value) in block.Entries)
        {
            if (!BlockKeys.Contains(name))
            {
                var place = value.Place ?? block.Place ?? metadataPlace;
                diagnostics.Add(new Diagnostic(
                    strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning,
                    DiagnosticCodes.UnknownKey,
                    $"The key '{Show(name)}' of '{Key}' is not known (the keys are namespace, prefix, info, and values); it was ignored.",
                    place?.File,
                    place?.Line));
            }
        }

        return block;
    }

    /// <summary>
    ///     Reads the namespace or the prefix: the host, else the block, else the default.
    /// </summary>
    /// <param name="host">The setting of the host, or null.</param>
    /// <param name="block">The block, or null.</param>
    /// <param name="key">The key of the block.</param>
    /// <param name="fallback">The default.</param>
    /// <param name="blockPlace">The place of the block, or null.</param>
    /// <param name="diagnostics">Receives the problem of a key that is not a text.</param>
    /// <param name="hostName">The name of the host option, for a report.</param>
    /// <returns>The setting; its text is null when the key of the block is not a text (reported).</returns>
    private static Setting ReadText(string? host, MetaMap? block, string key, string fallback, SourcePlace? blockPlace, List<Diagnostic> diagnostics, string hostName)
    {
        if (host is not null)
        {
            return new Setting(host, null);
        }

        if (block is null || !block.Entries.TryGetValue(key, out var value))
        {
            return new Setting(fallback, null);
        }

        var place = value.Place ?? blockPlace;
        if (value is MetaScalar scalar)
        {
            return new Setting(scalar.Text, place);
        }

        diagnostics.Add(Problem(place, $"The '{key}' of '{Key}' must be a text; no custom property was written (the host can set it with {hostName})."));
        return new Setting(null, place);
    }

    /// <summary>
    ///     Reads the <c>info</c> key of the block: a boolean of the YAML 1.2 Core schema, false when there is none.
    /// </summary>
    /// <param name="block">The block, or null.</param>
    /// <param name="diagnostics">Receives the problem of a value that is not a boolean.</param>
    /// <returns>Whether the copy to the information dictionary is asked for.</returns>
    private static bool ReadInfo(MetaMap? block, List<Diagnostic> diagnostics)
    {
        if (block is null || !block.Entries.TryGetValue("info", out var value))
        {
            return false;
        }

        switch (value is MetaScalar { IsPlain: true } scalar ? scalar.Text : null)
        {
            case "true" or "True" or "TRUE":
                return true;
            case "false" or "False" or "FALSE":
                return false;
            default:
                diagnostics.Add(Problem(value.Place ?? block.Place, "The 'info' of 'custom-properties' must be true or false (the booleans of YAML 1.2); no copy to the information dictionary was written."));
                return false;
        }
    }

    /// <summary>
    ///     Adds the facts of the block: each name is checked and each value is expanded and checked.
    /// </summary>
    /// <param name="block">The block, or null.</param>
    /// <param name="reserved">The names that the host gave; the content does not supply them.</param>
    /// <param name="themeConstants">The theme constants, or null.</param>
    /// <param name="metadata">The metadata that templates read.</param>
    /// <param name="metadataPlace">The place of the metadata, or null.</param>
    /// <param name="diagnostics">Receives the problems.</param>
    /// <param name="facts">Receives the facts that are valid.</param>
    private static void AddContentFacts(
        MetaMap? block,
        HashSet<string> reserved,
        IReadOnlyDictionary<string, string>? themeConstants,
        MetaMap metadata,
        SourcePlace? metadataPlace,
        List<Diagnostic> diagnostics,
        Dictionary<string, Fact> facts)
    {
        if (block is null || !block.Entries.TryGetValue("values", out var raw))
        {
            return;
        }

        if (raw is not MetaMap values)
        {
            if (raw is not MetaScalar { Text.Length: 0 })
            {
                diagnostics.Add(Problem(raw.Place ?? block.Place ?? metadataPlace, "The 'values' of 'custom-properties' must be a map of names and texts."));
            }

            return;
        }

        foreach (var (name, value) in values.Entries)
        {
            if (reserved.Contains(name))
            {
                continue;
            }

            var place = value.Place ?? values.Place ?? block.Place ?? metadataPlace;
            if (!IsValidName(name))
            {
                diagnostics.Add(Problem(place, $"The custom property name '{Show(name)}' is not an XML name without a colon of at most {MaxNameBytes} UTF-8 bytes (letters, digits, '.', '-', and '_', not starting with a digit); the fact was left out."));
                continue;
            }

            if (value is not MetaScalar scalar)
            {
                diagnostics.Add(Problem(place, $"The custom property '{name}' must be a text, not a list or a map; the fact was left out."));
                continue;
            }

            if (Expand(name, scalar.Text, place, themeConstants, metadata, metadataPlace, diagnostics) is { } text
                && Accept(name, text, place, diagnostics) is { } accepted)
            {
                facts[name] = accepted;
            }
        }
    }

    /// <summary>
    ///     Adds the facts of the host: a name that is valid and a value that can be written; the others are reported.
    /// </summary>
    /// <param name="hostValues">The facts of the host.</param>
    /// <param name="diagnostics">Receives the problems.</param>
    /// <param name="facts">Receives the facts; a fact replaces the fact of the content with the same name.</param>
    private static void AddHostFacts(IReadOnlyDictionary<string, string> hostValues, List<Diagnostic> diagnostics, Dictionary<string, Fact> facts)
    {
        foreach (var name in hostValues.Keys.Order(StringComparer.Ordinal))
        {
            facts.Remove(name);
            if (!IsValidName(name))
            {
                diagnostics.Add(Problem(null, $"The custom property name '{Show(name)}' of CompileOptions.CustomProperties is not an XML name without a colon of at most {MaxNameBytes} UTF-8 bytes; the fact was left out, and the content does not supply it."));
                continue;
            }

            if (Accept(name, hostValues[name], null, diagnostics) is { } accepted)
            {
                facts[name] = accepted;
            }
        }
    }

    /// <summary>
    ///     Expands the template of a fact of the content against the static metadata and the constants of the theme.
    /// </summary>
    /// <param name="name">The name of the fact.</param>
    /// <param name="template">The template.</param>
    /// <param name="place">The place of the key.</param>
    /// <param name="themeConstants">The theme constants, or null.</param>
    /// <param name="metadata">The metadata that the fields read.</param>
    /// <param name="metadataPlace">The place of the metadata, or null.</param>
    /// <param name="diagnostics">Receives the problems of a fact that is left out, and the notes of one that is kept.</param>
    /// <returns>The text, or <see langword="null"/> when the expansion had a problem or came out empty for a template that is not empty.</returns>
    private static string? Expand(
        string name,
        string template,
        SourcePlace? place,
        IReadOnlyDictionary<string, string>? themeConstants,
        MetaMap metadata,
        SourcePlace? metadataPlace,
        List<Diagnostic> diagnostics)
    {
        var scratch = new List<Diagnostic>();
        var context = new FieldContext(metadata, null, false, themeConstants) { MetadataPlace = metadataPlace };
        var expanded = FieldTemplate.Expand(template, context, scratch, place?.File, place?.Line);
        var failure = scratch.FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error || d.Code == DiagnosticCodes.MissingField);
        if (failure is not null)
        {
            diagnostics.Add(Problem(place, $"The custom property '{name}' was left out: {failure.Message}"));
            return null;
        }

        if (template.Length > 0 && expanded.Length == 0)
        {
            diagnostics.Add(Problem(place, $"The custom property '{name}' was left out: the template '{Show(template)}' expands to nothing (write an empty text for an empty fact)."));
            return null;
        }

        diagnostics.AddRange(scratch);
        return expanded;
    }

    /// <summary>
    ///     Checks a value and normalizes its line breaks.
    /// </summary>
    /// <param name="name">The name of the fact.</param>
    /// <param name="value">The text.</param>
    /// <param name="place">The place of the key, or null for the host.</param>
    /// <param name="diagnostics">Receives the problem.</param>
    /// <returns>The fact, or <see langword="null"/> when the value cannot be written.</returns>
    private static Fact? Accept(string name, string value, SourcePlace? place, List<Diagnostic> diagnostics)
    {
        var text = NormalizeValue(value);
        if (ValueProblem(text) is { } reason)
        {
            var where = place is null ? "of CompileOptions.CustomProperties " : string.Empty;
            diagnostics.Add(Problem(place, $"The value {where}of the custom property '{name}' {reason}; the fact was left out."));
            return null;
        }

        return new Fact(name, text, place);
    }

    /// <summary>
    ///     Decides which facts are also written to the information dictionary, and reports the ones that cannot be.
    /// </summary>
    /// <param name="facts">The facts in ordinal order.</param>
    /// <param name="infoAllowed">Whether the dictionary may hold custom entries at all.</param>
    /// <param name="strict">Whether the report is an error.</param>
    /// <param name="diagnostics">Receives the reports.</param>
    /// <returns>The entries in ordinal order.</returns>
    private static List<KeyValuePair<string, string>> InfoCopies(List<Fact> facts, bool infoAllowed, bool strict, List<Diagnostic> diagnostics)
    {
        var entries = new List<KeyValuePair<string, string>>();
        var severity = strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning;
        foreach (var fact in facts)
        {
            string? reason = null;
            if (!infoAllowed)
            {
                reason = "PDF/A-4 allows only /ModDate in the information dictionary";
            }
            else if (!IsValidInfoName(fact.Name))
            {
                reason = "the name is one of the standard keys of the information dictionary";
            }

            if (reason is null)
            {
                entries.Add(new KeyValuePair<string, string>(fact.Name, fact.Value));
                continue;
            }

            var source = fact.Place is null ? " (CompileOptions.CustomProperties)" : string.Empty;
            diagnostics.Add(new Diagnostic(
                severity,
                DiagnosticCodes.PropertyNotInInfo,
                $"The custom property '{fact.Name}'{source} was not copied to the information dictionary: {reason}; it stays in the XMP metadata.",
                fact.Place?.File,
                fact.Place?.Line));
        }

        return entries;
    }

    /// <summary>
    ///     Makes the report of a custom property that is not valid.
    /// </summary>
    /// <param name="place">The place of the key, or null for the host.</param>
    /// <param name="message">The message.</param>
    /// <returns>The diagnostic (an error).</returns>
    private static Diagnostic Problem(SourcePlace? place, string message) =>
        new(DiagnosticSeverity.Error, DiagnosticCodes.PropertyProblem, message, place?.File, place?.Line);

    /// <summary>
    ///     Makes a name or text from a file safe to put in a message: control characters are shown as the replacement character and a long text
    ///     is cut.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text for a message.</returns>
    private static string Show(string text)
    {
        var clean = new string(text.Select(c => char.IsControl(c) ? (char)65533 : c).ToArray());
        return clean.Length <= 64 ? clean : string.Concat(clean.AsSpan(0, 64), "...");
    }
}
