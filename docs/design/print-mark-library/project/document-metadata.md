### DocumentMetadata

![Project Structure](ProjectView.svg)

The DocumentMetadata unit holds the metadata of a document, layers it, and maps it to the PDF document information. Its
source files are `Project/DocumentMetadata.cs` (layering and mapping), `Project/DocumentProperties.cs` (the custom
properties), and `MetaValue.cs` (the value types).

#### Purpose

Metadata is described at several levels by several people and is used in many places (header and footer fields, the
output name, the generated parts, the PDF properties). One immutable tree with one precedence rule keeps all of those
consistent.

#### Data Model

- **`MetaValue`** (public, abstract): a node of the tree, with `TryGet(path, out value)` (map keys and zero-based list
  indexes separated by dots, such as `author.0.name`) and `Flatten()` (every text value by path, ordinal order).
- **`MetaScalar`** (public): `Text` and `Origin` (the file that declared the value, null for the command line).
- **`MetaList`** (public): `Items`.
- **`MetaMap`** (public): `Entries` in the order first added, `Empty`, `Merge(over)` (maps merge by key, recursively; a
  text or a list of `over` replaces), `With(path, value)` (a copy with a value set, creating maps for missing key
  segments; a segment of digits is a list index, see `MetaMap.TryWith` below; a text at a key segment is replaced by a
  map), and the internal `TryWith(path, value, out result, out reason)`. The insertion order is a guarantee by design:
  the entries are stored in an `OrderedDictionary` (an ordered
  collection with a key index), never in a hash table whose enumeration order is not specified. A key that is added
  again keeps its first place and takes the last value; `Merge` keeps the keys of the lower map first and appends new
  keys of the upper map in their order; `With` keeps the place of an existing key and appends a new one.
- **`PdfInfo`** (record, internal): `Title`, `Author`, `Subject`, `Keywords`, `Language`, and `PdfTitle`, `PdfAuthor`,
  `PdfSubject`, and `PdfKeywords` (the expanded `pdf-title`, `pdf-author`, `pdf-subject`, and `pdf-keywords`, null until
  a caller sets them with `with`, and null again when the template is absent, `none`, or gives nothing).
- **`DocumentMetadata`** (static, internal): `FromYaml`, `FromEntry`, `FromRoot`, `FrontMatterLevels`, `Layer`,
  `ToPdfInfo`, `ExpandPdfTitle`, `ExpandPdfAuthor`, `ExpandPdfSubject`, `ExpandPdfKeywords`, `ExpandPdfInformation`,
  `PlaceOfMetadata`, and `TextOf`.
- **`ResolvedProperties`** (record, internal): the custom properties of a document after they were read and checked: the
  XMP `Namespace` and `Prefix`, the `Facts` (name and text, every one valid, in ordinal order of the name), the
  `InfoEntries` (the facts that are also copied to the information dictionary, in the same order), and `Empty`.
- **`DocumentProperties`** (static, internal): `Resolve` and the rules it applies (`IsValidName`, `IsValidInfoName`,
  `IsValidNamespace`, `IsValidPrefix`, `NormalizeValue`, `ValueProblem`), and the limits `MaxProperties` (256),
  `MaxValueLength` (4,096), and `MaxNameBytes` (127).

Invariants: the root of metadata is a map; values are never changed, only copied with a change; a repeated key in a map
keeps the last value.

#### Key Methods

##### MetaValue.TryGet(path, out value)

Parameters: `path` (`string`, not null; an empty string is the value itself) and the found `value`. A null path raises
`ArgumentNullException`. A segment is a map key or a zero-based list index; an index that is past the end, negative, or
not a number, a key that is not in the map, and a segment below a text all make the result false with no value.

##### MetaMap.TryWith(path, value, out result, out reason)

Parameters: `path` (`string`, not null or empty; dotted), `value` (not null), and the outputs `result` (the new map, or
this map when the path is refused) and `reason` (null, or the text that says why the path was refused). The result is
`true` when the value was set. A segment is an *index* when it is not empty and has only the digits 0 to 9 (a number
too large for an integer is an index that is past the end of any list); any other segment is a *key*. The tree is
walked from the root, and one rule applies to the node that a segment reaches:

- **A list of *n* items**: an index below *n* changes that item; an index equal to *n* appends an item; an index above
  *n* is refused. A key segment is refused, because it is not a list index.
- **A map**: an index that names a key the map already has is just that key, so it is set (and a path may go on into
  that entry) exactly as a key segment is; any other index is refused, because an index never creates a map key. A key
  segment sets or creates the key.
- **A text**: an index is refused, because a text has no index; a key segment replaces the text by a map.
- **Nothing (no key yet)**: index `0` creates a list with one item; an index above 0 is refused; a key segment creates
  a map.

The walk is atomic: a refusal at any depth returns the original map and the reason, so nothing is created partly and an
existing list or map is never replaced. The reason names the node, such as `index 5 is past the end of the list
'revisions' (it has 3 items; use 0 to 3, where 3 appends an item)`, `'title' holds a text, not a list, so it has no
index 0`, `'co' is a map with no key '0'; an index cannot be added to a map`, `'revisions' does not exist, so only
index 0 can create the list`, or `'keywords' is a list and 'x' is not a list index`; the root is called "the
metadata". An empty segment is not a refusal but a malformed path and throws, as `With` does.

##### DocumentMetadata.FromYaml(node) and FromRoot(root, diagnostics, severity)

`FromYaml` converts scalars to `MetaScalar` (the plain word `none` becomes empty text, the file is the origin),
sequences to `MetaList`, and maps to `MetaMap`. `FromRoot` accepts a map or no node (an empty file, giving an empty map)
and reports any other root as `PM0012` with the given severity, giving an empty map.

##### DocumentMetadata.FrontMatterLevels(blocks, diagnostics)

Reads each front matter block that the parser surfaced (`FrontMatter`: the file, the text, and the line offset) with
`YamlReader.Read` at warning severity, so that a broken block is a warning at its line in its file, and converts the
root with `FromRoot` at warning severity. It gives one map for each block, in order, the lowest level of the metadata.
`ProjectLoader.LayerMetadata` uses it for level 1, and `PrintMarkCompiler` uses it for plain sources, so that the two
paths read front matter in one way.

##### DocumentMetadata.Layer(levels)

Folds the maps from the lowest to the highest with `Merge`, so the later map always wins key by key.

##### DocumentMetadata.ToPdfInfo(metadata)

`Title` from `title`; `Subject` from `subject`, else `description`; `Language` from `language`, else `lang`; `Author`
from the names in `author` (a text, a list of text, a map with `name`, or a list whose items are texts or maps with
`name`; blank and nameless items are skipped), joined with a comma and a space; `Keywords` from a list of text or one
comma-separated text. A blank value counts as absent, so the fallback key is used when the preferred one is blank; when
both are set the preferred key wins. `ToPdfInfo` stays pure and does not read `pdf-title`.

##### DocumentMetadata.ExpandPdfTitle(metadata, fallbackTitle, constants, strict, diagnostics, source)

Expands the `pdf-title` template (a scalar of the metadata) with `FieldTemplate.Expand` against the metadata and the
theme constants, so the syntax, the conditional groups, and the diagnostics are those of the cells of a page header: a
missing field is PM0015 (Info, Warning when strict, never Error, also in a strict project) and a field that is only
known while pages are laid out is a PM0016 error. `title` falls back to `fallbackTitle` (the first heading, else the
first file name) like it does for the output name. White space of the result is collapsed to single spaces. The result
is null, which leaves `title` as the PDF title, when there is no template, when the expansion added an error, and when
the text is empty (then a PM0015 note says so). The report of a missing field, and the note for an empty result, are
located at the optional `place` (see below). The method is a pure function of its arguments, so the output stays
deterministic.

##### DocumentMetadata.ExpandPdfAuthor, ExpandPdfSubject, ExpandPdfKeywords, and ExpandPdfInformation

`ExpandPdfAuthor`, `ExpandPdfSubject`, and `ExpandPdfKeywords` expand the `pdf-author`, `pdf-subject`, and
`pdf-keywords` templates by the one private routine that `ExpandPdfTitle` also uses (`ExpandPdfProperty`), so the
syntax, the constants, the collapsing of white space, the diagnostics (PM0015 for a missing field and for an empty
result, PM0016 for a late field), the place of the report (a missing field at the nearest key that exists, else the
place of the metadata; the note for an empty result at the key of the template), and the null result are those of the
title; only the key and the words of the PM0015 note (`the author is used for the PDF information instead`) differ.
`ExpandPdfKeywords` splits the collapsed text at the commas, trims each keyword, and drops the empty ones, as a text of
the key `keywords` is read, so Info and XMP both write the keywords joined with a comma and a space; when nothing is
left it reports the note and gives null. `ExpandPdfInformation` calls the four expansions into a `PdfInfo` (`PdfTitle`,
`PdfAuthor`, `PdfSubject`, `PdfKeywords`), leaving a property alone when its `skip` flag says that the caller has a
value for it (a title option or override, an author, a subject, or keywords option of a compilation of plain sources).
`{author}` of a list of maps expands to every text value, the roles too, so the documentation recommends
`{author.*.name}`.

##### DocumentMetadata.PlaceOfMetadata(projectPath, frontMatter, sources, commandLine)

Chooses the place that a report of a missing field (PM0015) names as its file and line when no existing key lies above
the field, that is, for a key that is set in no file (the place of a key that exists is kept per key, see
`MetaValue.Place`): the metadata source of the document itself, never the `metadata` key of the project (a value that
was set there would be the value of every document that shares the project, and the report would hide the failure
for all of them, #103), and never a metadata file. In order it is the first front matter block of the first input
(`LineOffset + 1`; the front matter of a later input is not used), else
the command-line option that gave metadata (`--meta`, else `--title`, else `--author`, with no line), else the project
or defaults file (the definition of the document) at line 1, else the first source at line 1, else null, so the place
does not depend on whether the project has a `metadata` key. `ProjectLoader` and
`PrintMarkCompiler` both call it, so a project and a plain compilation agree.

##### Places of the keys (MetaValue.Place)

Every `MetaValue` carries an internal `Place` (`SourcePlace`: the file, and the line of the key, or of the item of a
list; no line for a command-line option). `FromYaml` records it for every scalar, list, and map from the YAML node (the
line of the key that holds the value); `FromEntry` gives the `metadata` (or `variables`) map of a project or defaults
file the place of the key itself. `MetaMap.Merge` keeps the node of each key as it was, so a key of a lower level keeps
its own file and line, and a merged map takes the place of the higher level that has one. `TryWith` keeps the places of
the keys it does not set and gives a map or list that the path creates the place of the new value (`--meta` for a
command-line value); `FieldTemplate.WithLineBreaks` copies the places. The places are never part of equality and never
change the output.

##### DocumentMetadata.FromEntry(entry, diagnostics)

Reads the value of the `metadata` key of a project or a Pandoc defaults file with `FromRoot` (a root that is not a map
is `PM0012`) and gives the map the place of the key, so a report names the line of `metadata:` also for a map that is
empty.

##### DocumentProperties.Resolve(metadata, themeConstants, hostValues, host settings, strict, diagnostics)

Reads the custom properties of a document (issue #125) from two sources and returns the `ResolvedProperties` that the
renderer writes. The call is a pure function of its arguments: it reads no clock, machine, culture, or path, and it
adds problems to `diagnostics` without throwing for any content.

1. **The block.** The key `custom-properties` of the layered metadata (front matter, `metadata-files`, project
   `metadata`, and `--meta`, merged by `Layer` and `MetaMap.Merge`, so a later level wins fact by fact) is a map with
   the keys `namespace`, `prefix`, `info`, and `values`. An unknown key is `PM0013` (a warning, an error when `strict`)
   at the place of the key. A block, a `values`, or a fact that is not a map or a text is `PM0059`; the plain word
   `none` (empty text) is no block. The facts are under `values` so that a fact can never collide with a setting.
2. **Settings.** The effective namespace, prefix, and copy to the information dictionary are the host value, else the
   block, else the default (`CompileOptions.DefaultCustomPropertyNamespace`, the prefix `printmark`, and no copy). The
   namespace must be an absolute URI that starts with a scheme (so `/docs` is never absolute on one operating system
   and relative on another), without white space or control characters, and not one of the namespaces that the PDF
   library manages; the prefix must be an NCName that does not start with `xml` (any letter case) and is not a prefix
   that the library manages. A namespace or prefix that is not usable is `PM0059` (once for each) and no fact at all is
   written, because the facts could not be found by their address (fail closed). `info` is read as a boolean of YAML 1.2
   (`true`, `True`, `TRUE`, `false`, `False`, `FALSE`); `yes` and `on` are text and are `PM0059`.
3. **The host wins, fact by fact.** The names of `hostValues` are reserved first: a fact of the content with a reserved
   name is skipped without being checked, and a fact of the host replaces it. A name of the host that is not valid, or a
   value that cannot be written, is reported (`PM0059`, no file, the message names
   `CompileOptions.CustomProperties`) and the name stays reserved, so the content cannot supply the value that the host
   tried to control.
4. **Names.** A name is an XML name without a colon (an NCName, tested with `XmlReader.IsName` and no colon) of at most
   127 UTF-8 bytes (the limit of a PDF name). The information dictionary also refuses the nine standard keys. The rule
   is applied here because the PDF library does not validate a key of the information dictionary as a PDF name (it
   accepted `a/b` and a name of 200 characters), and an NCName has no PDF delimiter, white space, number sign, or
   control character. A name that is not valid is left out of XMP and Info (`PM0059`).
5. **Values.** A value of the content is a field template, expanded by `FieldTemplate.Expand` with a static
   `FieldContext` (the layered metadata and the constants of the theme, no late field), so `{docnumber}` is the text
   that the header shows and `{{` and `}}` are literal braces. The expansion goes to a scratch list: a fact whose
   expansion reported an error (a late field such as `{page}`, bad syntax) or a missing field (`PM0015`) is left out
   with one `PM0059` that carries the reason, never written empty or half expanded; a template that is not empty and
   expands to nothing is `PM0059` too, while an empty text (or the word `none`) is a valid empty fact. A value of the
   host is literal (never expanded). The text is kept exactly (no trimming or collapsing) except that `\r\n` and `\r`
   become `\n` (an XMP reader would normalize a carriage return, and the PDF library refuses it). A value with a control
   character (tab and line feed are allowed), a non-character, a lone surrogate, or more than 4,096 characters is
   `PM0059`.
6. **Limits and order.** The facts are sorted by `string.CompareOrdinal` of the name, so the front matter order and the
   insertion order of the host dictionary never reach the bytes. At most 256 facts are kept (the first in ordinal
   order), with one `PM0059` for the rest; the limit exists because `SetXmpProperty` rewrites the packet for every fact
   (256 facts take about 0.3 seconds, 3,000 about 28 seconds), and the content is untrusted.
7. **The copy to the information dictionary.** Only when asked. With `infoAllowed` false (PDF/A-4) every fact is
   reported as `PM0060` and no entry is written; a fact whose name is a standard key is `PM0060` and stays in XMP only.
   `PM0060` is a warning, and an error when `strict`.
8. **Places.** A report about a fact of the content names the file and line of its key (`MetaValue.Place`), a report
   about the block the place of the block, else the place of the metadata; a name that comes from a file is shown with
   control characters replaced and cut at 64 characters so that it cannot forge a line of a report.

The default namespace is `https://github.com/demaconsulting/PrintMark/ns/properties/1.0/`; nothing else depends on its
text.

#### Error Handling

The value types reject null arguments with `ArgumentNullException` and a list or map that contains null with
`ArgumentException`. `With` rejects an empty or malformed path (an empty segment) with an
`ArgumentException`, which `ProjectLoader` turns into a PM0012 diagnostic for a command-line key, and it also throws an
`ArgumentException` whose message is the reason when an index cannot be applied (`ProjectLoader` calls `TryWith`
instead, so that the refusal is a PM0037 warning and not an exception). A path that does not exist
makes `TryGet` return false; nothing else can fail.

#### Dependencies

- **YamlReader**: the `YamlNode` tree that `FromYaml` converts.
- **Compiler**: `Diagnostic` and its codes, and `CompileOptions` for the default namespace and prefix.
- **FieldTemplate**: the expansion of the values of the content.

#### Callers

`ProjectLoader` (layers and maps the metadata), `ProjectFile` and `PandocImport` (read `metadata` and `variables`), the
Compiler unit (the title and the fields of the parts, the revision history, and the document date), and the Theming and
Layout units that read metadata for fields (`FieldTemplate`, `PageLayerPainter`, and the signatory blocks).
