using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for <see cref="SignatoryModel"/>: reading the signers of the groups of a theme from the metadata of a
///     document, numbering them over all groups, selecting groups, and expanding anchor and field name patterns.
/// </summary>
public class SignatoryModelTests
{
    private static MetaScalar Text(string text) => new(text);

    private static MetaMap Map(params (string Key, MetaValue Value)[] entries) =>
        new(entries.Select(entry => new KeyValuePair<string, MetaValue>(entry.Key, entry.Value)));

    private static MetaList List(params MetaValue[] items) => new(items);

    /// <summary>
    ///     Proves that signers are read from text entries and from maps, and are numbered over all groups in the order of the
    ///     groups of the style, with their place in their own group.
    /// </summary>
    [Fact]
    public void SignatoryModel_Resolve_TextAndMapEntries_NumberedOverAllGroupsInStyleOrder()
    {
        // Arrange: approvers are listed before authors in the metadata but come after them in the style
        var metadata = Map(
            ("approver", List(Map(("name", Text("Bob Boss")), ("role", Text("Manager"))), Text("Cy Chief"))),
            ("author", List(Text("Ann Author"))));
        var diagnostics = new List<Diagnostic>();

        // Act
        var groups = SignatoryModel.Resolve(SignatoryStyle.Default, metadata, diagnostics);

        // Assert
        Assert.Equal(["authors", "reviewers", "approvers"], groups.Select(group => group.Definition.Id));
        var signers = groups.SelectMany(group => group.Signers).ToList();
        Assert.Equal(["Ann Author", "Bob Boss", "Cy Chief"], signers.Select(signer => signer.Fields["name"]));
        Assert.Equal([1, 2, 3], signers.Select(signer => signer.Number));
        Assert.Equal([1, 1, 2], signers.Select(signer => signer.Index));
        Assert.Equal("Manager", signers[1].Fields["role"]);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a single entry that is not a list is one signer, and that a group the metadata does not mention has no
    ///     signers.
    /// </summary>
    [Fact]
    public void SignatoryModel_Resolve_SingleEntryAndMissingKey_OneSignerAndEmptyGroup()
    {
        // Arrange
        var metadata = Map(("reviewer", Text("Rae Reviewer")));

        // Act
        var groups = SignatoryModel.Resolve(SignatoryStyle.Default, metadata, []);

        // Assert
        Assert.Empty(groups[0].Signers);
        Assert.Equal("Rae Reviewer", Assert.Single(groups[1].Signers).Fields["name"]);
        Assert.Empty(groups[2].Signers);
    }

    /// <summary>
    ///     Proves that an entry that is neither text nor a map is left out with a warning and takes no number.
    /// </summary>
    [Fact]
    public void SignatoryModel_Resolve_EntryThatIsAList_WarnedAndLeftOut()
    {
        // Arrange
        var metadata = Map(("author", List(List(Text("nested")), Text("Ann Author"))));
        var diagnostics = new List<Diagnostic>();

        // Act
        var groups = SignatoryModel.Resolve(SignatoryStyle.Default, metadata, diagnostics);

        // Assert
        var signer = Assert.Single(groups[0].Signers);
        Assert.Equal(("Ann Author", 1), (signer.Fields["name"], signer.Number));
        var warning = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.SignatoryProblem, warning.Code);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("author", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the values of a map entry that are lists are joined into one text.
    /// </summary>
    [Fact]
    public void SignatoryModel_Resolve_ListValueInMapEntry_IsJoinedWithCommas()
    {
        // Arrange
        var metadata = Map(("author", Map(("name", Text("Ann Author")), ("role", List(Text("Writer"), Text("Editor"))))));

        // Act
        var groups = SignatoryModel.Resolve(SignatoryStyle.Default, metadata, []);

        // Assert
        Assert.Equal("Writer, Editor", Assert.Single(groups[0].Signers).Fields["role"]);
    }

    /// <summary>
    ///     Proves that selecting groups keeps their order and the document-wide numbers of their signers, and that no
    ///     selection keeps every group.
    /// </summary>
    [Fact]
    public void SignatoryModel_Select_GroupIds_KeepsOrderAndNumbers()
    {
        // Arrange
        var metadata = Map(("author", Text("Ann Author")), ("approver", Text("Bob Boss")));
        var groups = SignatoryModel.Resolve(SignatoryStyle.Default, metadata, []);

        // Act
        var selected = SignatoryModel.Select(groups, ["approvers", "authors"]);
        var all = SignatoryModel.Select(groups, null);

        // Assert
        Assert.Equal(["authors", "approvers"], selected.Select(group => group.Definition.Id));
        Assert.Equal(2, selected[1].Signers[0].Number);
        Assert.Same(groups, all);
    }

    /// <summary>
    ///     Proves that only the number, group, and place placeholders are replaced, and that every other character, such as
    ///     the backslashes of an anchor, stays as written.
    /// </summary>
    [Fact]
    public void SignatoryModel_Expand_Pattern_ReplacesOnlyKnownPlaceholders()
    {
        // Arrange
        var signer = new Signer("approvers", 3, 2, new Dictionary<string, string>());

        // Act
        var anchor = SignatoryModel.Expand(@"\s{n}\", signer);
        var name = SignatoryModel.Expand("sig-{group}-{index}-{other}", signer);

        // Assert
        Assert.Equal(@"\s3\", anchor);
        Assert.Equal("sig-approvers-2-{other}", name);
    }

    /// <summary>
    ///     Proves that null arguments are rejected.
    /// </summary>
    [Fact]
    public void SignatoryModel_Resolve_NullArguments_ThrowArgumentNullException()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => SignatoryModel.Resolve(null!, MetaMap.Empty, []));
        Assert.Throws<ArgumentNullException>(() => SignatoryModel.Resolve(SignatoryStyle.Default, null!, []));
        Assert.Throws<ArgumentNullException>(() => SignatoryModel.Resolve(SignatoryStyle.Default, MetaMap.Empty, null!));
        Assert.Throws<ArgumentNullException>(() => SignatoryModel.Expand(null!, new Signer("a", 1, 1, new Dictionary<string, string>())));
        Assert.Throws<ArgumentNullException>(() => SignatoryModel.Expand("{n}", null!));
    }
}
