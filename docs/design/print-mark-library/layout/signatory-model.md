### SignatoryModel

The SignatoryModel unit reads the people who sign a document. Its source file is `Layout/SignatoryModel.cs`.

#### Purpose

Who signs a document is data in its metadata. This unit turns that data into numbered signers in the groups that the
theme defines (authors, reviewers, approvers, or any list), and expands the patterns that name an e-signature anchor or
a signature field for a signer. It has no idea how a signer is drawn; the block layouter and the page layer painter draw
the same signers in a part and on a cover, and because the numbering lives here one signer has one number everywhere.

#### Data Model

- **`Signer`** (`Group`, `Number`, `Index`, `Fields`, `GroupHeading`): one person who signs. `Group` is the identifier
  of the group, `Number` the one-based number over all groups of the document, `Index` the one-based place in the
  group, `Fields` the values by key (`name`, `role`, `company`, and any other key the author uses), held as a read-only
  copy of the dictionary it was made from, and `GroupHeading` the heading of the group (the value of the row field
  `group`; `Resolve` fills it from the definition, and it is empty for a signer made without one). It does not depend on
  whether the heading of the group is printed (`SignatoryGroup.ShowHeading`, `SignatoryStyle.GroupHeadings`): a hidden
  heading is a matter of the layout only, and the rows still read the heading text.
- **`SignerGroup`** (`Definition`, `Signers`): a group with its definition from the theme (`SignatoryGroup`) and its
  signers, empty when the metadata lists none, held as a read-only snapshot of the list it was made from.
- The metadata entry of a group is a list or a single entry; an entry is a text (the name) or a map of values; a value
  that is a list or a map contributes its text leaves joined with commas.

The class is static, has no state, and is thread safe. Signers and groups are immutable values: the dictionary and the
list are copied when the value is made, so the signer that a part draws and the one that a cover layer draws cannot
drift apart through a collection that someone still holds.

#### Key Methods

##### SignatoryModel.Resolve(style, metadata, diagnostics)

Goes through the groups of the style in order. For each group the entries are read from the metadata at the key of the
group (a dotted path). Every entry that is a text or a map becomes a signer with the next document number and the next
place in the group; an entry that is neither (for example a nested list) is left out, takes no number, and adds a
warning (`PM0032`) that names the group. A group the metadata does not mention has no signers. Postcondition: one
`SignerGroup` per group of the style, in the order of the style, with numbers that count over all groups.

##### SignatoryModel.Select(groups, ids)

Returns the groups whose identifiers are listed, in the original order and with their original numbers, or all groups
for `null`. This is how a part or a cover layer shows some of the groups without renumbering the signers.
Precondition: `groups` is not null.

##### SignatoryModel.Expand(pattern, signer)

Replaces `{n}` (the number of the signer), `{group}` (the group identifier), and `{index}` (the place in the group) and
nothing else, so that the backslashes of an anchor such as `\s{n}\` are literal in the result. Here `{group}` is the
identifier, which is what an e-signature service matches; the row field of the same name is the heading (see
`FieldValue`).

##### SignatoryModel.FieldValue(signer, field)

Gives the value of a field of a signer for a stacked row or a table column: the value of a key of the signer when the
signer has it (a key of the signer wins), otherwise `GroupHeading` for `group`, the place in the group for `index`, and
the number over all groups for `n` (invariant culture, no padding), otherwise `null`. `BuiltInFields` lists the three
names, so that the row context of the block layouter is built from the same list and the same values. Preconditions:
neither argument is null.

##### SignatoryModel.KnownKeys(style, metadata)

Collects the keys that any signer of any group of the style has (read from the metadata with the same rules as
`Resolve`, without reporting anything), together with `name`, `role`, and `company`. The block layouter uses it to tell
a field of a row that a signer may lack from one that nothing defines. Preconditions: neither argument is null.

#### Error Handling

Null arguments raise `ArgumentNullException`. An entry that cannot be read is reported through the diagnostics passed in
and does not stop the other entries.

#### Dependencies

- **Theme** (the signatory style and its groups, `SignatoryStyle` and `SignatoryGroup`).
- **DocumentMetadata** (the metadata tree, `MetaMap`, `MetaList`, and `MetaScalar`).
- **Compiler** (`Diagnostic` and `DiagnosticCodes`).

#### Callers

`Paginator` (signatory parts) and `PageLayerPainter` (signatory layers of a cover) resolve and select the groups, and
`BlockLayouter` expands the anchor and field name patterns.
