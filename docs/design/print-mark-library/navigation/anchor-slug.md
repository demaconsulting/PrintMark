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

Trims the text, converts it to lower case with the invariant culture, and walks it by Unicode scalar value (so a letter,
digit, or mark outside the Basic Multilingual Plane is one character, not two code units). It keeps letters, digits,
underscores, hyphens, and marks (non-spacing, spacing combining, and enclosing); spaces and tabs become hyphens and
every other character is dropped, a supplementary character that is not kept being dropped whole. Runs of hyphens are
not merged, as on GitHub. When nothing is left the result is `heading`. Precondition: the text is not null
(`ArgumentNullException` otherwise).

##### AnchorSlug.SplitCustomId(text)

Looks for `{#name}` at the end of the text (the name ends at the first space, so more attributes may follow). It returns
the text before the braces, trimmed, and the name; when there is no identifier, or the braces hold another attribute,
it returns the text unchanged and no name. Precondition: the text is not null.

##### AnchorSlug.SplitAttributes(text)

Reads the whole Pandoc attribute block at the end of the text, `{#id .class1 .class2 key=value}`: the identifier (the
first word that starts with `#`) and the classes (the words that start with `.`) may come in any order, a `key=value`
word is dropped with the block, and any other word is ignored. A block that names neither an identifier nor a class
(`{note}`, `{width=50%}`, `{#}`, an unclosed brace) is text, so the text is returned unchanged with no identifier and no
classes. It returns the text before the block, trimmed, the identifier or null, and the classes without the dot.
`SplitCustomId` stays for callers that only need the identifier. Precondition: the text is not null.

##### AnchorTable.Add(text)

Splits the attribute block from the text (`SplitAttributes`), makes the automatic slug from the text without the block,
and numbers it (`name`, `name-1`, `name-2`) against the slugs handed out before, also when an identifier replaces it, so
that other headings are numbered the same whoever wrote an identifier. The anchor is the identifier, or the numbered
slug. A custom identifier is reserved in the table: an identifier that an earlier heading of the file already owns is
not used again, and an automatic slug that equals an identifier (or any anchor) that a heading owns is numbered further,
so that no two headings share an anchor or a destination, whatever the order of the headings. A heading with an
identifier also records its numbered slug as an alias. The call returns the anchor, the destination name, and the text
without the identifier, and remembers the first destination. The overload `Add(text, out classes)` also gives the
classes of the block (such as `appendix`), which a class never changes the anchor of. Precondition: the text is not null
(`ArgumentNullException` otherwise).

##### AnchorTable.TryFind(anchor, out destination)

Finds the destination for an anchor as a link wrote it: exactly, then through an alias, then ignoring case. It returns
false when no heading has the anchor.

##### AnchorTable.DestinationName(prefix, anchor)

Joins the prefix and the anchor with a number sign.

#### Error Handling

A null text raises `ArgumentNullException` (also from `AnchorTable.Add`). There is no other failure: any text gives an
anchor, a missing identifier is not an error, and a miss in `TryFind` is reported to the caller by the return value,
which the parser turns into a diagnostic.

#### Dependencies

None outside the .NET base class library. The prefix that starts destination names is chosen by the caller.

#### Callers

The parser, which creates one `AnchorTable` for each input file, adds every heading, and looks up the anchor of every
link. The parser also calls `SplitCustomId` to clean the text of headings it keeps.
