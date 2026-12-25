using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for <see cref="SignatoryModel"/>: reading the signers of the groups of a theme from the metadata of a
///     document, numbering them over all groups, selecting groups, and expanding anchor and field name patterns.
/// </summary>
public class SignatoryModelTests
{
    /// <summary>
    ///     Makes a text value of the metadata.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The value.</returns>
    private static MetaScalar Text(string text) => new(text);

    /// <summary>
    ///     Makes a map value of the metadata.
    /// </summary>
    /// <param name="entries">The keys with their values.</param>
    /// <returns>The map.</returns>
    private static MetaMap Map(params (string Key, MetaValue Value)[] entries) =>
        new(entries.Select(entry => new KeyValuePair<string, MetaValue>(entry.Key, entry.Value)));

    /// <summary>
    ///     Makes a list value of the metadata.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <returns>The list.</returns>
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

        // Assert: the same groups with the same signer numbers, whichever way they are held
        Assert.Equal(["authors", "approvers"], selected.Select(group => group.Definition.Id));
        Assert.Equal(2, selected[1].Signers[0].Number);
        Assert.Equal(groups.Select(group => group.Definition.Id), all.Select(group => group.Definition.Id));
        Assert.Equal(
            groups.SelectMany(group => group.Signers).Select(signer => (signer.Number, signer.Fields["name"])),
            all.SelectMany(group => group.Signers).Select(signer => (signer.Number, signer.Fields["name"])));
    }

    /// <summary>
    ///     Proves that a null list of groups is rejected, with or without a selection, as the contract says.
    /// </summary>
    [Fact]
    public void SignatoryModel_Select_NullGroups_ThrowArgumentNullException()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => SignatoryModel.Select(null!, null));
        Assert.Throws<ArgumentNullException>(() => SignatoryModel.Select(null!, ["authors"]));
    }

    /// <summary>
    ///     Proves that resolved signers and groups cannot be changed through the collections they expose: changing the
    ///     dictionary or list that they were made from afterwards does not change them, and they accept no change.
    /// </summary>
    [Fact]
    public void SignatoryModel_Resolve_ResolvedValues_AreIsolatedFromTheirSources()
    {
        // Arrange
        var fields = new Dictionary<string, string> { ["name"] = "Ann Author" };
        var signers = new List<Signer>();

        // Act
        var signer = new Signer("authors", 1, 1, fields);
        signers.Add(signer);
        var group = new SignerGroup(SignatoryStyle.Default.Groups[0], signers);
        fields["name"] = "Changed";
        fields["role"] = "Added";
        signers.Clear();

        // Assert
        Assert.Equal("Ann Author", signer.Fields["name"]);
        Assert.False(signer.Fields.ContainsKey("role"));
        Assert.Single(group.Signers);
        Assert.False(signer.Fields is Dictionary<string, string>);
        Assert.False(group.Signers is List<Signer>);
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)signer.Fields)["name"] = "Hacked");
        Assert.Throws<NotSupportedException>(() => ((IList<Signer>)group.Signers).Clear());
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
    ///     Proves that the built-in row fields give the group heading, the place in the group (restarting for each group),
    ///     and the document-wide number, that a key of the signer itself wins, and that anything else is not a field.
    /// </summary>
    [Fact]
    public void SignatoryModel_FieldValue_BuiltInsAndOwnKeys_SignerKeyWins()
    {
        // Arrange: approvers come after authors, so the first approver is signer 2 and place 1
        var metadata = Map(
            ("author", List(Text("Ann Author"))),
            ("approver", List(Text("Bob Boss"), Map(("name", Text("Cy Chief")), ("index", Text("A-7")), ("group", Text("Mine"))))));
        var signers = SignatoryModel.Resolve(SignatoryStyle.Default, metadata, []).SelectMany(group => group.Signers).ToList();

        // Act / Assert: built-ins
        Assert.Equal("Authors", SignatoryModel.FieldValue(signers[0], "group"));
        Assert.Equal("Approvers", SignatoryModel.FieldValue(signers[1], "group"));
        Assert.Equal(["1", "1", "A-7"], signers.Select(signer => SignatoryModel.FieldValue(signer, "index")));
        Assert.Equal(["1", "2", "3"], signers.Select(signer => SignatoryModel.FieldValue(signer, "n")));

        // Assert: a key of the signer itself wins over the built-in of the same name; the others stay built in
        Assert.Equal("A-7", SignatoryModel.FieldValue(signers[2], "index"));
        Assert.Equal("Mine", SignatoryModel.FieldValue(signers[2], "group"));
        Assert.Equal("3", SignatoryModel.FieldValue(signers[2], "n"));
        Assert.Equal("Cy Chief", SignatoryModel.FieldValue(signers[2], "name"));

        // Assert: neither a key nor a built-in
        Assert.Null(SignatoryModel.FieldValue(signers[0], "heading"));
        Assert.Null(SignatoryModel.FieldValue(signers[0], "group.heading"));
        Assert.Throws<ArgumentNullException>(() => SignatoryModel.FieldValue(null!, "group"));
        Assert.Throws<ArgumentNullException>(() => SignatoryModel.FieldValue(signers[0], null!));
    }

    /// <summary>
    ///     Proves the boundaries of the built-in fields: no signer gives no keys beyond the standard three, a single signer
    ///     is place 1 and number 1, and a signer made without a heading has an empty group field.
    /// </summary>
    [Fact]
    public void SignatoryModel_FieldValueAndKnownKeys_ZeroOneAndManySigners_Boundaries()
    {
        // Arrange
        var none = Map();
        var one = Map(("author", Text("Ann Author")));
        var many = Map(("author", List(Map(("name", Text("A")), ("badge", Text("7"))), Text("B"))), ("approver", List(Map(("name", Text("C")), ("seat", Text("9"))))));

        // Act
        var noneKeys = SignatoryModel.KnownKeys(SignatoryStyle.Default, none);
        var oneKeys = SignatoryModel.KnownKeys(SignatoryStyle.Default, one);
        var manyKeys = SignatoryModel.KnownKeys(SignatoryStyle.Default, many);
        var single = SignatoryModel.Resolve(SignatoryStyle.Default, one, []).SelectMany(group => group.Signers).Single();
        var bare = new Signer("g", 5, 2, new Dictionary<string, string>());

        // Assert
        Assert.Equal(["company", "name", "role"], noneKeys.Order(StringComparer.Ordinal));
        Assert.Equal(noneKeys.Order(StringComparer.Ordinal), oneKeys.Order(StringComparer.Ordinal));
        Assert.Equal(["badge", "company", "name", "role", "seat"], manyKeys.Order(StringComparer.Ordinal));
        Assert.Equal(("1", "1", "Authors"), (SignatoryModel.FieldValue(single, "index"), SignatoryModel.FieldValue(single, "n"), SignatoryModel.FieldValue(single, "group")));
        Assert.Equal(string.Empty, SignatoryModel.FieldValue(bare, "group"));
        Assert.Equal("5", SignatoryModel.FieldValue(bare, "n"));
        Assert.Throws<ArgumentNullException>(() => SignatoryModel.KnownKeys(null!, none));
        Assert.Throws<ArgumentNullException>(() => SignatoryModel.KnownKeys(SignatoryStyle.Default, null!));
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
