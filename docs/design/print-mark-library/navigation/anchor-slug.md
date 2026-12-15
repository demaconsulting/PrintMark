### AnchorSlug

![Navigation Structure](NavigationView.svg)

The AnchorSlug unit makes the anchors that links use to name headings. Its source file is `Navigation/AnchorSlug.cs`,
which holds the static class `AnchorSlug` and the class `AnchorTable`.

#### Purpose

A link such as `[text](#getting-started)` names a heading by an anchor. The unit makes that anchor from the heading text
by the rules that GitHub applies to Markdown headings, so that a document written for a repository viewer works
unchanged in the PDF file, lets an author fix the anchor with a custom identifier, and keeps the anchors of one file
unique.

#### Data Model

`AnchorSlug` is stateless; its constant `EmptyAnchor` (`heading`) is the anchor of a heading with nothing to keep.

`AnchorTable` holds the state of one input file: the slugs handed out so far (to number repeats), the destination of
each anchor that a heading owns, the destination of the automatic slug of each heading that has a custom identifier (the
alias), the prefix of the file that starts every destination name, and the destination of the first heading (`First`).
There is one table for each file, created by the parser before the file is read.

#### Key Methods

##### AnchorSlug.Slug(text)

Trims the text, converts it to lower case with the invariant culture, and keeps letters, digits, underscores, hyphens,
and combining marks; spaces and tabs become hyphens and every other character is dropped. Runs of hyphens are not
merged, as on GitHub. When nothing is left the result is `heading`. Precondition: the text is not null.

##### AnchorSlug.SplitCustomId(text)

Looks for `{#name}` at the end of the text (the name ends at the first space, so more attributes may follow). It returns
the text before the braces, trimmed, and the name; when there is no identifier, or the braces hold another attribute,
it returns the text unchanged and no name. Precondition: the text is not null.

##### AnchorTable.Add(text)

Splits the identifier from the text, makes the automatic slug, and numbers it (`name`, `name-1`, `name-2`) against the
slugs handed out before, also when an identifier replaces it, so that other headings are numbered the same whoever
wrote an identifier. The anchor is the identifier, or the numbered slug. An identifier that an earlier heading of the
file already owns is not used again; the heading gets its numbered slug. A heading with an identifier also records its
numbered slug as an alias. The call returns the anchor, the destination name, and the text without the identifier, and
remembers the first destination.

##### AnchorTable.TryFind(anchor, out destination)

Finds the destination for an anchor as a link wrote it: exactly, then through an alias, then ignoring case. It returns
false when no heading has the anchor.

##### AnchorTable.DestinationName(prefix, anchor)

Joins the prefix and the anchor with a number sign.

#### Error Handling

A null text raises `ArgumentNullException`. There is no other failure: any text gives an anchor, a missing identifier is
not an error, and a miss in `TryFind` is reported to the caller by the return value, which the parser turns into a
diagnostic.

#### Dependencies

None outside the .NET base class library. The prefix that starts destination names is chosen by the caller.

#### Callers

The parser, which creates one `AnchorTable` for each input file, adds every heading, and looks up the anchor of every
link. The parser also calls `SplitCustomId` to clean the text of headings it keeps.
