### FieldTemplate

![Theming Structure](ThemingView.svg)

The FieldTemplate unit expands text that contains fields in braces, such as `{title}`, `{docnumber}`, `{version}`,
`{date}`, `{page}`, `{pages}`, `{section}`, or any other key of the document metadata. It is used for the text of
headers and footers, for text and image layers, and for output file names. Its source file is
`Theming/FieldTemplate.cs`.

#### Purpose

The unit gives every place that shows document information one way to write it and one place that decides what a field
is worth, so that a header, a watermark, a signatory text, and an output name all follow the same rules for paths,
defaults, missing values, and escapes. It does not know where page numbers come from: the fields that are known only
while pages are laid out are supplied by a derived context (see *PageLayerPainter Design*).

#### Data Model

`FieldContext` (a class in the `DemaConsulting.PrintMark.Theming` namespace, internal to the assembly) holds what a
template is expanded against:

| Member | Meaning |
| --- | --- |
| `Metadata` | the metadata tree of the document |
| `Part` | the static fields of the current part by name, without the prefix `part.` |
| `Constants` | the constants of the theme by name, without the prefix `theme.` (empty when none are given) |
| `Strict` | whether a missing field is reported as a warning instead of information |
| `MetadataPlace` | optional `SourcePlace` of the metadata: where a missing field is reported by default |
| `MissingFields` | optional collector of the names of the fields without a value, for a caller that must not go on |
| `PlaceOfField(name)` | the place of the nearest key of the field that exists, else `MetadataPlace` |
| `TemplateOrigins` | optional index of the files and lines of the theme templates, to name a template in a report |
| `PlaceOfTemplate(template, surface)` | the theme file and line of a template, else the surface name and no line |
| `TryGetLateField` | virtual; supplies a field known only while pages are laid out; the base class knows none |
| `LateFieldNames` | the names of the late fields, listed below |

The late fields are `page`, `page.number`, `pages`, `pages.total`, `physical-page`, `section`, `section-number`, and
`part`.

`FieldTemplate` is a static class with no state; it is safe for concurrent use. The syntax of a template is:

- `{name}` is a field; the name is a dotted path into the metadata (`author.0.name`), where `*` matches every key or
  index (`{author.*.name}`). A name that starts with `part.` is a field of the current part. Several values, a list, or
  a map expand to all their text values joined with a comma and a space.
- `{theme.name}` is a constant of the theme; the name after the prefix is the dotted name that the theme gave (the
  binder flattens nested maps and lists), and there is no wildcard. It is never read from the metadata. The bare name
  `{theme}` is still an ordinary metadata key.
- `{name|default}` uses the default when the field is missing or empty; `{name|}` is an empty default, which is silent.
- `{{` and `}}` are literal braces.
- `{? ...}` is a conditional group (see *Conditional groups* below): the group, literal text included, is left out when
  every field in it is empty or unset, and written otherwise.
- `[text]{.class}` marks `text` with the character style `class` (see *Spans* below). The markers are not fields: they
  are split off with `SplitSpans` before the fields of each piece are expanded.
- A caller can opt in to widths (`widths: true` on `Expand`, `ResolveGroups`, and `FieldNames`; the rows of a stacked
  signatory block do): the text after the first colon of the name (before the bar) is a width and not part of the name,
  so `{group:60pt}` and `{name:12ch|none}` are the fields `group` and `name`, the second with a default. A second colon
  after the width starts an alignment word (`{group:80pt:right}`); a name that has two colons (`a:b:c`) is therefore the
  field `a` with the width `b` and the alignment `c`, and an alignment `c:d` is everything after the second colon. The
  width and the alignment are not checked here (`SplitWidth` cuts them off, `TemplateField.Width` and
  `TemplateField.Align` carry them, and the caller reads them); a caller that
  does not opt in sees a colon as part of the name, as before, so headers, footers, and file names are unchanged.

#### Key Methods

##### FieldTemplate.Expand(template, context, diagnostics, source, line, filter, widths)

Preconditions: the template, the context, and the list of diagnostics are not null (otherwise `ArgumentNullException`).
The method scans the template once, copying text and expanding each field; the result is the expanded text and problems
are added to the list of diagnostics with the optional source name and line. The optional filter is applied to the value
of each field and not to the literal text, so that a caller that builds file names can clean the values only.

Expansion of one field, in order: an expression with an empty name or an empty segment in its path is malformed; a name
in `LateFieldNames` is asked of the context and, when the context does not know it, is an error (such a field cannot be
used where pages are not laid out) - so a late field wins over a metadata key of the same name; a name that starts with
`part.` is looked up in the part fields; a name that starts with `theme.` is looked up in the constants of the context
and never in the metadata (a name that is not a constant is missing); any other name is looked up in the metadata. When
the name starts with `theme.` and the metadata also has a value at that same path (a metadata map `theme`), the constant
still wins and the expansion adds a warning with the code for a bad field that names the hidden metadata key. The value
of a constant is literal text: it is not expanded again, so braces inside it stay as written and constants cannot refer
to one another; the default, the value filter, and the doubled braces around it work as for any other field. A path with
a wildcard counts as
found when the wildcard matched at least one value, even when every matched value is deliberately empty; a path whose
wildcard matches nothing is missing. A list index that is negative, beyond the list, or not a number is not found
(nothing is thrown). A value that is found and not
empty is the result; otherwise the default, when there is one; otherwise nothing. A field that is not found and has no
default is reported as information (a warning when the context is strict); a value that exists but is empty (the keyword
`none` in the metadata, or a wildcard of only such values, or a constant written as `none` or as an empty text) is a
deliberate choice and is not reported. A constant that is not defined is reported with the code for a missing field and
a message that names the constant and tells the author to define it under `constants` or to give a default.

The text of a value that is read from the metadata or from the fields of a part (never the template, never a constant)
is normalized by `BreakLines` before it is joined or tested for emptiness: `<br>`, `<br/>`, and `<br />` (any case)
become a line feed, a carriage return and a carriage return with a line feed become a line feed, and the one line feed
that a block scalar keeps at its end is dropped. `LineBreaker` ends a line at a line feed (and drops the white space
around it), so a field such as a role runs over several lines in every place that expands it: the stacked signatory
rows (in columns too, see *BuildLineRow* in the design of `BlockLayouter`), the cells of the header and footer, and the
text layers. No diagnostic is made. A list is joined after each text
was normalized. The metadata itself is not changed, so other readers of it, such as the title of the PDF file, see the
text as it was written.

##### FieldTemplate.WithLineBreaks(value)

Gives a copy of a metadata value (a map, a list, or a text) in which every text is normalized as above; the original is
not changed. It is for the places that read the values of the metadata without a template, such as the signers of the
table layout of the signatories, which the paginator and the layer painter pass the copy to; they print the line breaks
of a role as the stacked layout does through `Expand`.

##### FieldTemplate.ResolveGroups(template, context, diagnostics, source, line, isNotAField, widths)

Decides every conditional group `{? ...}` of a template and returns a template without groups, still holding the
fields that remain. `Expand` calls it first, so every caller of `Expand` gets groups. A caller that splits a template
into spans before it expands the pieces calls it before `SplitSpans`, so that no span boundary falls inside a group.

The scan is strictly left to right and returns a template without `{?` at once. Text outside a group is copied; a
doubled brace is copied as a pair (so `{{?` is a literal `{?`); a field is read up to its first `}`. A group starts at
`{?` and ends at the next single `}` that is not part of a field or of a doubled `}}`: a `}` that follows a field closes
the field, and a following second `}` makes a literal pair, so `{? a {x}}}` is a field `x`, a literal brace, and a group
that is never closed. Inside a group the text is collected, and each field is evaluated with the lookup of `Expand`
(the default applies; a late field is asked of the context; the test is on the unfiltered value) against a scratch
list of diagnostics. A marker `]{.class}` and an expression for which the caller's `isNotAField` is true (the line
tokens of a stacked signatory row) are text for a later stage and do not count as fields. When the group ends it is
written (without the braces of the group, its fields unexpanded) when it has no field or any field has a value, and
dropped otherwise. Whitespace is never trimmed.

A group inside a group is a bad-field error and the outer group is left out (the depth of the nested group is counted
so that one message is reported). A group that is never closed is a bad-field error and is left out. A group that is
left out reports the errors of its own fields (a malformed name or a late field the context does not know) and no
missing value; a group that is written is expanded afterwards by `Expand`, which reports as it always did. The method is
idempotent: its result holds no group, and calling it again returns the text unchanged.

##### FieldTemplate.SplitSpans(template) and FieldTemplate.IsClassName(name)

`SplitSpans` cuts a template into `TemplateSpan` pieces (the text, still holding its fields, and the class or null) at
the markers of spans, `[text]{.class}`, and returns the whole template as one piece when it holds none (the common case,
which costs one search for `]{.`). It runs before any field is expanded, on the template and never on a value, so that
the metadata of a document cannot write a span. The scan walks the template once: a doubled brace is skipped as a pair,
a field (`{` up to the next `}`) is skipped whole (a bracket in the default of a field means nothing), `[` remembers the
closest opener, and `]` followed by `{.class}` closes the span of that opener when the span has text and the class is
valid (a letter followed by letters, digits, underscores, and hyphens; `IsClassName`). Everything else stays text: a
bracket without a partner, an empty `[]{.class}`, a marker without an opener, a gap before the braces, and an invalid
class. The closest opener wins, so spans do not nest in a template (`[a [b]{.x}` is the text `[a ` and a span `b`), and
a marker is never found inside a doubled brace (`]{{.x}}` is text). The opener `{?` of a conditional group is skipped as
two characters, not as a field, so the text inside a group is searched for spans like any other text. The callers expand
each piece with `Expand` and make it showable in its own style; the pieces of one line are measured, folded, and placed
as one line (see *PageLayerPainter Design*). A missing (null) template is rejected with `ArgumentNullException`, as for
`Expand`.

##### FieldTemplate.FieldNames(template, isNotAField, widths)

Lists the fields of a template as `TemplateField` values (the trimmed name before the bar, and whether a bar, and so a
default, follows; with `widths` the name is without the width and the alignment, which are in `TemplateField.Width` and
`TemplateField.Align`, unchecked, and null when the field has none), in order and with duplicates, without values and
without diagnostics. It follows the brace rules of `ResolveGroups`: a doubled brace is skipped as a pair, the opener
`{?` of a group is skipped as two characters, the single `}` that ends a group is not a field, a field is
`{` up to the next `}`, and a character style marker (`]{.class}`) and an expression that `isNotAField` accepts (the
line tokens of a signatory row) are not fields. A field inside a conditional group is listed whether or not the group
would stay, which is what lets a caller check the names of a template that depends on the signer. An opening brace that
is never closed ends the scan. A null template is rejected with `ArgumentNullException`. The signatory rows of the block
layouter use it to report a field that nothing defines.

#### Error Handling

Nothing is thrown for bad templates. A closing brace without an opening one, an opening brace that is never closed, a
field with an empty name or path segment, and a late field used where it is not known are added to the diagnostics as
errors with the code for a bad field, and expand to nothing (or, for an unclosed brace, end the expansion); a
conditional group that is nested or never closed is the same error and the group is left out; a theme constant that
hides a metadata key is the same code as a warning, and the expansion still gives the constant; a missing field is
reported with the code for a missing field (`FieldTemplate.MissingField`: Info, Warning when strict, never an error).
That report is located at the nearest key of the field that exists in the metadata, with the file and line that key was
written at (`FieldContext.PlaceOfNearestKey`, and `PlaceOfField` that adds the fallback: `author.0.email` below an
author that a front matter wrote names that front matter), else, for a key that is set in no file, at the
`MetadataPlace` of the context (the file and line of the metadata source of the document itself, never the `metadata`
key of a project that other documents share, so that a tool that reads `file:line:` attaches it to the file that lacks
the key; the message then asks for the value "in the metadata of this document (the location of this message)", where a
key that exists keeps the words "in the metadata (the location of this message)") and, when the caller gave a file and a
line for the template (a theme template found through `PlaceOfTemplate`), its message ends with the theme file and line
of the template, where a default is written. An undefined theme constant is located at the template when that place is
known, because the metadata is not what is missing. A context without a place reports at the `source` and `line` of the
call, as before. `SourcePlace` is a small record declared in this unit (the file and a line that is null for a
command-line option). A caller that must not go on with a missing field, the output path
(`ProjectLoader.ResolveOutput`), sets `FieldContext.MissingFields`: `ExpandField` notes the name of each field that has
no value and no default (not the trial expansions that decide a conditional group), and the caller turns the names into
its own error. Only a null argument is an exception, because it is a programming error of the caller.

#### Dependencies

- **DocumentMetadata** (Project): the metadata tree (`MetaMap`) that fields are looked up in.
- **Compiler**: the `Diagnostic` type, its severity, and the stable diagnostic codes for a missing and a bad field.

#### Callers

`ProjectLoader` expands the output file name template with a static context (carrying the theme constants) and a filter
that cleans file name parts. `Paginator` creates the static context of each part, and `PageLayerPainter` expands the
text of headers, footers, layers, and the condition of a layer with a derived context that supplies the page fields;
both pass the constants of the theme on. `BlockLayouter` expands the text of an empty signatory block and the row
templates of the stacked signatory layout. The callers that split a template into spans first (the cells of a header or
footer, the entries of a text layer, the texts and the row templates of the signatories) call `ResolveGroups` before
`SplitSpans`.
