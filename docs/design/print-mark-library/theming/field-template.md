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
| `Strict` | whether a missing field is reported as a warning instead of information |
| `TryGetLateField` | virtual; supplies a field known only while pages are laid out; the base class knows none |
| `LateFieldNames` | the names of the late fields, listed below |

The late fields are `page`, `page.number`, `pages`, `pages.total`, `physical-page`, `section`, `section-number`, and
`part`.

`FieldTemplate` is a static class with no state; it is safe for concurrent use. The syntax of a template is:

- `{name}` is a field; the name is a dotted path into the metadata (`author.0.name`), where `*` matches every key or
  index (`{author.*.name}`). A name that starts with `part.` is a field of the current part. Several values, a list, or
  a map expand to all their text values joined with a comma and a space.
- `{name|default}` uses the default when the field is missing or empty; `{name|}` is an empty default, which is silent.
- `{{` and `}}` are literal braces.

#### Key Methods

##### FieldTemplate.Expand(template, context, diagnostics, source, line, filter)

Preconditions: the template, the context, and the list of diagnostics are not null (otherwise `ArgumentNullException`).
The method scans the template once, copying text and expanding each field; the result is the expanded text and problems
are added to the list of diagnostics with the optional source name and line. The optional filter is applied to the value
of each field and not to the literal text, so that a caller that builds file names can clean the values only.

Expansion of one field, in order: an expression with an empty name or an empty segment in its path is malformed; a name
in `LateFieldNames` is asked of the context and, when the context does not know it, is an error (such a field cannot be
used where pages are not laid out) - so a late field wins over a metadata key of the same name; a name that starts with
`part.` is looked up in the part fields; any other name is looked up in the metadata. A path with a wildcard counts as
found when the wildcard matched at least one value, even when every matched value is deliberately empty; a path whose
wildcard matches nothing is missing. A list index that is negative, beyond the list, or not a number is not found
(nothing is thrown). A value that is found and not
empty is the result; otherwise the default, when there is one; otherwise nothing. A field that is not found and has no
default is reported as information (a warning when the context is strict); a value that exists but is empty (the keyword
`none` in the metadata, or a wildcard of only such values) is a deliberate choice and is not reported.

#### Error Handling

Nothing is thrown for bad templates. A closing brace without an opening one, an opening brace that is never closed, a
field with an empty name or path segment, and a late field used where it is not known are added to the diagnostics as
errors with the code for a bad field, and expand to nothing (or, for an unclosed brace, end the expansion); a missing
field is reported with the code for a missing field. Only a null argument is an exception, because it is a programming
error of the caller.

#### Dependencies

- **DocumentMetadata** (Project): the metadata tree (`MetaMap`) that fields are looked up in.
- **Compiler**: the `Diagnostic` type, its severity, and the stable diagnostic codes for a missing and a bad field.

#### Callers

`ProjectLoader` expands the output file name template with a static context and a filter that cleans file name parts.
`Paginator` creates the static context of each part, and `PageLayerPainter` expands the text of headers, footers,
layers, and the condition of a layer with a derived context that supplies the page fields; `BlockLayouter` expands the
text of an empty signatory block.
