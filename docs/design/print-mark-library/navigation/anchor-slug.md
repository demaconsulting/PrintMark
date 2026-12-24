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
`HeadingAttributes` (an immutable record in the same file) holds the identifier, the classes, and the key-value pairs
of a Pandoc attribute block.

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

##### AnchorSlug.SplitAttributes(text) and TryParseAttributes(inner, allowDash)

Looks for a Pandoc attribute block at the end of the text: the last `{` to the closing `}`. The inside is read as words
separated by white space, where a word is `#id`, `.class` (a letter followed by letters, digits, underscores, and
hyphens), `key=value` (a key of letters, digits, `_`, `-`, `:`, and `.` that starts with a letter or an underscore, and
a value that is a bare word or is quoted with `"` or `'` and may then hold white space), or a lone `-`, which is the
class `unnumbered`. The block is split off only when every word is one of these and there is at least one; otherwise
(`{Placeholder}`, `{field name}`, `{}`, an unclosed quote) the text is unchanged and there are no attributes. It returns
the text before the block, trimmed, and a `HeadingAttributes` record with the first identifier, the classes in order,
and the pairs in order. `TryParseAttributes` is the same reader for the inside of the braces, with the dash allowed (a
heading) or not (a span, where `{-}` is text); the parser uses it for the attribute list of a bracketed span.
Precondition: the text is not null.

##### AnchorTable.Add(text, out attributes)

Splits the attribute block from the text (`SplitAttributes`; when the text has none, the older `SplitCustomId`, which
also accepts `{#id other words}`), makes the automatic slug, and numbers it (`name`, `name-1`, `name-2`) against the
slugs handed out before, also when an identifier replaces it, so that other headings are numbered the same whoever
wrote an identifier. The anchor is the identifier, or the numbered slug. A custom identifier is reserved in the table:
an identifier that an earlier heading of the file already owns is not used again, and an automatic slug that equals an
identifier (or any anchor) that a heading owns is numbered further, so that no two headings share an anchor or a
destination, whatever the order of the headings. A heading with an identifier also records its numbered slug as an
alias. The call returns the anchor, the destination name, and the text without the attributes, hands back the
attributes (null when there were none), and remembers the first destination. The slug never holds the dash, a class, or
a pair, because it is made from the text without the block. `Add(text)` is the same call without the attributes.
Precondition: the text is not null (`ArgumentNullException` otherwise).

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
link. The parser also calls `SplitAttributes` and `SplitCustomId` to clean the text of headings it keeps, and
`TryParseAttributes` to read the attribute list of a bracketed span.
