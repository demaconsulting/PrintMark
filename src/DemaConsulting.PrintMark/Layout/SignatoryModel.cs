using System.Globalization;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     One person who signs: the group, the number in the document, the place in the group, and what the metadata says
///     about the person.
/// </summary>
/// <param name="Group">The identifier of the group.</param>
/// <param name="Number">The one-based number of the signer over all groups of the document, in the order of the groups of the theme.</param>
/// <param name="Index">The one-based place of the signer in the group.</param>
/// <param name="Fields">The values of the signer by key (<c>name</c>, <c>role</c>, <c>company</c>, and any other).</param>
internal sealed record Signer(string Group, int Number, int Index, IReadOnlyDictionary<string, string> Fields)
{
    /// <summary>
    ///     Gets the values of the signer by key, as a read-only copy of the dictionary that was given, so that the signer
    ///     cannot change after it was resolved.
    /// </summary>
    public IReadOnlyDictionary<string, string> Fields { get; init; } =
        new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(new Dictionary<string, string>(Fields, StringComparer.Ordinal));
}

/// <summary>
///     A group of signers with its definition.
/// </summary>
/// <param name="Definition">The definition of the group in the theme.</param>
/// <param name="Signers">The signers of the group; empty when the metadata lists none.</param>
internal sealed record SignerGroup(SignatoryGroup Definition, IReadOnlyList<Signer> Signers)
{
    /// <summary>
    ///     Gets the signers, as a read-only snapshot of the collection that was given.
    /// </summary>
    public IReadOnlyList<Signer> Signers { get; init; } = Snapshot.Of(Signers);
}

/// <summary>
///     Reads the signers of a document from its metadata and expands the anchor and field name patterns.
/// </summary>
/// <remarks>
///     The number of a signer counts over all groups of the theme in their order, wherever a group is drawn (a part, a
///     cover), so that one signer has one stable number and one stable anchor. The class is stateless and thread-safe.
/// </remarks>
internal static class SignatoryModel
{
    /// <summary>
    ///     Reads the signers of all groups of a style.
    /// </summary>
    /// <param name="style">The signatory style with the groups.</param>
    /// <param name="metadata">The metadata of the document.</param>
    /// <param name="diagnostics">Receives a warning for an entry that is neither text nor a map.</param>
    /// <returns>All groups in the order of the style, each with its numbered signers.</returns>
    public static IReadOnlyList<SignerGroup> Resolve(SignatoryStyle style, MetaMap metadata, List<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(diagnostics);

        var groups = new List<SignerGroup>();
        var number = 0;
        foreach (var definition in style.Groups)
        {
            var signers = new List<Signer>();
            if (metadata.TryGet(definition.Key, out var value))
            {
                var entries = value is MetaList list ? list.Items : [value];
                foreach (var entry in entries)
                {
                    var fields = ReadFields(entry);
                    if (fields is null)
                    {
                        diagnostics.Add(new Diagnostic(
                            DiagnosticSeverity.Warning,
                            DiagnosticCodes.SignatoryProblem,
                            $"An entry of '{definition.Key}' is neither a name nor a map of name, role, and company, and was left out.",
                            null,
                            null));
                        continue;
                    }

                    number++;
                    signers.Add(new Signer(definition.Id, number, signers.Count + 1, fields));
                }
            }

            groups.Add(new SignerGroup(definition, signers));
        }

        return groups;
    }

    /// <summary>
    ///     Selects the groups with the given identifiers, keeping their order and their numbers.
    /// </summary>
    /// <param name="groups">All groups. Must not be null.</param>
    /// <param name="ids">The identifiers wanted, or <see langword="null"/> for all groups.</param>
    /// <returns>The selected groups.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="groups"/> is null.</exception>
    public static IReadOnlyList<SignerGroup> Select(IReadOnlyList<SignerGroup> groups, IReadOnlyList<string>? ids)
    {
        ArgumentNullException.ThrowIfNull(groups);

        return ids is null ? groups : groups.Where(group => ids.Contains(group.Definition.Id, StringComparer.Ordinal)).ToList();
    }

    /// <summary>
    ///     Expands the placeholders of an anchor or field name pattern for a signer.
    /// </summary>
    /// <remarks>
    ///     Only <c>{n}</c>, <c>{group}</c>, and <c>{index}</c> are replaced and everything else stays as written, so that the
    ///     backslashes of an anchor are literal.
    /// </remarks>
    /// <param name="pattern">The pattern.</param>
    /// <param name="signer">The signer.</param>
    /// <returns>The text.</returns>
    public static string Expand(string pattern, Signer signer)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(signer);

        return pattern
            .Replace("{n}", signer.Number.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{group}", signer.Group, StringComparison.Ordinal)
            .Replace("{index}", signer.Index.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Reads one entry of a list of signers: a name, or a map of values.
    /// </summary>
    /// <param name="entry">The metadata value.</param>
    /// <returns>The values, or <see langword="null"/> when the entry is not usable.</returns>
    private static Dictionary<string, string>? ReadFields(MetaValue entry)
    {
        switch (entry)
        {
            case MetaScalar scalar:
                return new Dictionary<string, string>(StringComparer.Ordinal) { ["name"] = scalar.Text };
            case MetaMap map:
                var fields = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var (key, child) in map.Entries)
                {
                    fields[key] = string.Join(", ", child.Leaves().Select(leaf => leaf.Text).Where(text => text.Length > 0));
                }

                return fields;
            default:
                return null;
        }
    }
}
