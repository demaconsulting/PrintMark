# Metadata and Fields

The metadata of a document is a tree of values: the title, the authors, the version, and any key that you add. PrintMark
writes some of it into the PDF file, and it prints any of it, as *fields*, in headers, footers, covers, and file names.

## Where Metadata Comes From

Metadata is layered. A value that is written at a higher level replaces the same value at a lower one. From the lowest
to the highest level the sources are:

| Level | Source | Where it is written |
| ----- | ------------------------------------ | ------------------------------------------------------------- |
| 1 | Front matter of the Markdown files | A YAML block at the very start of a file, in file order |
| 2 | Metadata files | `metadata-files` of the project, in order |
| 3 | The language, then the inline metadata | `language`, then `metadata` of the project |
| 4 | The command line | `--meta`, `--subject`, `--language`, `--keywords`, `--title`, `--author` |

This order differs from Pandoc, where a metadata block inside a document beats a metadata file. In PrintMark the front
matter is the lowest level, so a project, or the command line of a build, can set the title, the version, or the
document number without editing the Markdown files, which other documents may share. At every level a map merges by
key with the levels below it, and a scalar or a list replaces the value below. A later front matter block replaces an
earlier one. See *Importing Pandoc Defaults Files* for the Pandoc keys that map to these levels.

```yaml
# metadata.yaml, level 2
title: Orchid Control Unit
version: "3.3.0"
author:
  - {name: R. Delacroix, role: Firmware lead}
```

With `metadata: {version: "3.4.0"}` in the project and `--meta author.0.role="Lead engineer"` on the command line, the
document has version 3.4.0 and a first author whose role is "Lead engineer". A `--meta` key is a path into the tree:
dots separate the keys, and a number picks an item of a list.

A number in the path is a list index, counted from 0, and it follows these rules:

- A number inside the list sets that item or one of its fields: `--meta author.0.role=Lead` changes the first author.
- A number equal to the length of the list appends an item. With three revisions, `--meta revisions.3.version=4.0`
  adds a fourth; a later `--meta revisions.3.date=2026-05-01` fills another field of it.
- `0` where the key holds no list creates a list with one item, so `--meta approver.0.name="Sam Reed"` works on a
  project without an `approver`.
- A number on a map that already has that key is just that key: `--meta versions.1.name=x` works where the map
  `versions` has the key `1`. PrintMark never creates a map key from a number.
- Any other number cannot be applied: a number past the end of a list, a number on a text, a number on a map that does
  not have that key, or a number above 0 where nothing exists. PrintMark ignores that value, never replaces or changes
  an existing list or map, and reports a
  warning (`PM0037`) that names the path and the reason. With `--strict` or `strict: true` the warning is an error.

The values apply in the order that they are given (the library: the order of the dictionary), so add an item before
you set a later field of it: `revisions.4.version` before `revisions.3.version` is past the end of a list of three, and
is ignored with a warning. A path without a number creates or replaces keys as before.

### Front Matter

A block that starts on the first line of a Markdown file with `---` and ends with `---` is read as YAML metadata, and it
is not printed. The block must be a map of keys. A problem in a front matter block is a warning, not an error, and the
file still prints. A metadata file and a project follow the stricter rules of *The YAML That PrintMark Reads* in the
*Project Files* chapter, and a problem there is an error.

The front matter is read the same way in every build: for a project, for plain Markdown files, and for the library call
that compiles Markdown sources. Plain files need no `--meta`, `--theme`, or `--strict` for it. The `title`, `author`,
`subject`, `keywords`, and `language` (or `lang`) of the front matter fill the properties of the PDF file wherever
`--title`, `--author`, `--subject`, `--keywords`, `--language`, and `--meta` (or the options of the library) give no
value, and the other keys are available as fields in headers and footers. A language that is not a language tag, such
as `english`, is an error in the front matter as it is in a project.

```markdown
---
title: Boot Sequence
hero: images/boot.png
---

# Boot Sequence
```

### The Value none

The plain word `none` in a metadata file, a front matter block, or a project means "deliberately empty". The field has
the empty text, and no diagnostic reports it. A key that is missing is different: its field is reported (`PM0015`)
unless it has a default.

## Metadata That PrintMark Reads

Most keys are yours to choose. These are read by PrintMark itself:

| Key | Used for |
| ------------------------------ | ------------------------------------------------------------------------------ |
| `title` | The PDF title (unless `pdf-title` is set), the header text, and the `{title}` field |
| `pdf-title` | A field template for the PDF title (Info and XMP), such as `"{docnumber} {title}{? - {subtitle}}"` |
| `pdf-author` | A field template for the PDF author, for an author who does not sign, such as `"Example Co"` |
| `pdf-subject` | A field template for the PDF subject, such as `"{title} of {company}"` |
| `pdf-keywords` | A field template for the PDF keywords, split at the commas, such as `"{docnumber}, report"` |
| `author` | The PDF author (unless `pdf-author` is set): a text, a list of texts, or of maps with `name` |
| `subject`, else `description` | The PDF subject (unless `pdf-subject` is set) |
| `keywords` | The PDF keywords (unless `pdf-keywords` is set): a list, or one comma-separated text |
| `language`, else `lang` | The language of the text, a tag such as `en-GB`, for screen readers |
| `date` | The document date that PDF/A and attachments record, in an ISO format such as `2026-11-30` |
| `author`, `reviewer`, `approver` | The default signature groups, see *Signatories, Revisions, and Attachments* |
| `revisions` | The list of the revision history |
| `canvasnet-math` | `false` (also `no` or `off`) leaves the dollar signs as text, see *Math* in *Writing Markdown* |

Without a `title`, the title is the text of the first level-1 heading (math in it stays the TeX as typed, such as
`The $x^2$ law`, because a title is plain text), then the name of the first input file without its
folder and extension, then `Untitled`.

`pdf-title` sets the title in the PDF information and the XMP metadata (what a PDF reader shows in its title bar and
what archives index) separately from `title`, which keeps printing in headers. It is a field template with the syntax of
the header cells, including conditional groups:

```yaml
metadata:
  title: Product Requirements
  docnumber: EX-100
  subtitle: Draft
  pdf-title: "{docnumber} {title}{? - {subtitle}}"
```

The PDF title above is `EX-100 Product Requirements - Draft`; without the `subtitle` it is
`EX-100 Product Requirements`. White space in the result is collapsed. `{title}` is the title of the metadata (or the
first heading, as above). A missing field is reported like in a header cell (`PM0015`, a warning with `--strict`), a
field that exists only while pages are laid out (`{page}`) is a `PM0016` error, and a template that expands to nothing
is a `PM0015` note and leaves `title` as the PDF title. A title given with `--title` (or `Title` in the library options
or overrides) wins over `pdf-title`. Both the Info title and the XMP `dc:title` carry the same text, so PDF/A and PDF/UA
checks stay valid.

### The Author, Subject, and Keywords of the PDF

`pdf-author`, `pdf-subject`, and `pdf-keywords` are field templates for the other properties of the PDF information, and
work like `pdf-title`: the same syntax, the same reports (`PM0015` for a missing field, `PM0016` for a late field, and a
`PM0015` note when the result is empty), the theme constants as `{theme.name}`, and the same text in the Info dictionary
and in the XMP metadata (`/Author` and `dc:creator`, `/Subject` and `dc:description`, `/Keywords` and `pdf:Keywords`).
When a template expands to text, that text is the property; when it is absent, `none`, or expands to nothing, the
property is what the document says as before (`author`, `subject` else `description`, `keywords`), so no existing
document changes. The text of `pdf-keywords` is split at the commas, and a keyword is trimmed.

The signers of the default `authors` group read the key `author`, so a name given there is also printed as a signer.
`pdf-author` sets an author who does not sign:

```yaml
metadata:
  title: Quarterly Report
  pdf-author: "Example Co"        # the Author of the PDF; no signer
  approver: [{name: Bob Boss, role: Director}]
```

With an `author` list the signers stay as they are, and `pdf-author` wins for the PDF only:

```yaml
metadata:
  author: [{name: Ann Author, role: Lead}]
  pdf-author: "{author.*.name} for {theme.company}"
```

Write `{author.*.name}` for the names of a list of maps: a bare `{author}` expands to every text value, the roles too.
There is no option for the template: set it in the metadata, or on the command line with `--meta pdf-author=Example Co`
(`--meta` is the highest level of the metadata). `--author` still sets the key `author`, so the person it names signs,
and in a project a `pdf-author` of the metadata wins over it for the PDF; `--subject` and `--keywords` set `subject` and
`keywords` the same way. The options of the library (`CompileOptions.Author`, `Subject`, and `Keywords`) and the options
of a compilation of plain files win over the templates, which are then not expanded.

`canvasnet-math` is a switch and is read like any other key: in the front matter, in the project `metadata`, or with
`--meta canvasnet-math=false`. The highest priority wins, so the option turns math off for a project that has it on.

### Custom Properties

A custom property is a named fact about the document that a program can read back from the PDF file without parsing its
text: a document number, a revision, the digest of a data set, a build number. The facts are written to the XMP metadata
of the file, in a namespace, and can also be copied to the Info dictionary. They are metadata, so they are written in
the key `custom-properties`, in the front matter, in a metadata file, in the project `metadata`, or on the command line:

```yaml
metadata:
  title: Quality Record
  docnumber: QR-2026-014
  custom-properties:
    values:
      DocNumber: "{docnumber}"
      Revision: "B"
      Digest: "sha256:9f2c5a"
```

The block has four keys, and the facts are under `values` so that a fact can never be mistaken for a setting:

| Key | Meaning |
| ----------- | --------------------------------------------------------------------------------------------- |
| `values` | The facts: a map from the name of a fact to its text |
| `namespace` | The XMP namespace, an absolute URI (the default is given below) |
| `prefix` | The XMP prefix; the default is `printmark` (a reader finds a fact by namespace and name) |
| `info` | `true` also copies the facts to the Info dictionary (the default is `false`) |

The default namespace is `urn:demaconsulting:printmark:properties:`. The value of `info` is a
boolean of YAML 1.2 (an unquoted `true` or `false`; `yes`, `on`, and quoted text are refused). An unknown key of the
block is the warning `PM0013` (an error with `--strict`). The value of a fact is a field template like `pdf-title`,
with the fields of the metadata and the constants of the theme, so the fact and the page cannot drift apart:
`DocNumber: "{docnumber}"` is the document number that the header shows. `{{` and `}}` write literal braces. A field
without a value, a page field
such as `{page}`, and bad syntax leave the fact out with `PM0059`: a fact is never written empty or half expanded. The
text is kept exactly (spaces are not trimmed or collapsed), except that a line break is written as a line feed. An empty
text (`""` or `none`) is a valid, empty fact. The value must be text: a list or a map is `PM0059`.

A name is an XML name without a colon: letters, digits, `.`, `-`, and `_`, not starting with a digit or a hyphen, at
most 127 bytes in UTF-8. A name with a dot works in YAML but cannot be set with `--meta`, whose dots separate keys. A
value has at most 4,096 characters and no control character (a tab and a line feed are allowed), and at most 256 facts
are written (the first 256 in alphabetical order of the name, upper case before lower case, with one `PM0059` for the
rest). The facts are written in that order, so the order of the keys in the front matter never changes the file.

The XMP metadata always has the facts. The Info dictionary is old (it is deprecated in PDF 2.0), has no namespace, and
PDF/A-4 allows only its `/ModDate` entry, so the copy is off by default; set `info: true` for a reader that only knows
that dictionary. A name that cannot be an entry of the dictionary (one of `Title`, `Author`, `Subject`, `Keywords`,
`Creator`, `Producer`, `CreationDate`, `ModDate`, and `Trapped`) stays in XMP and is reported as the warning `PM0060`
(an error with `--strict`). The facts are written with the rest of the metadata, so a file that is signed afterwards
keeps them intact.

The levels of the metadata merge fact by fact: a later front matter file beats an earlier one, the project `metadata`
beats the front matter, and `--meta` is the highest level:

```text
printmark report.md -o report.pdf --meta custom-properties.values.Digest=sha256:9f2c5a --meta custom-properties.info=true
```

`--meta` is the way to give a fact that a build computed (a digest, a build number), because it overrules the same name
in the document. A program that uses the library gives literal facts with `CompileOptions.CustomProperties` (see *Custom
Properties from the Host* in the library chapter), which win over the content in the same way.

A problem with a fact is reported as `PM0059` with the file and the line of its key, and it makes the compilation fail
(it is an error by default) while the PDF file is still produced without that fact; `--severity PM0059=warning` accepts
the loss. A namespace or a prefix that cannot be used (a relative address, a namespace that the PDF library manages
itself, a prefix that starts with `xml`) writes no fact at all, because the facts could not be found by their address.

**About the namespace.** A namespace URI is an identifier, and nothing ever fetches it:
`urn:demaconsulting:printmark:properties:` need not exist as a web page, and a namespace such as
`https://example.com/ns/report/1.0/` is only a name. The XMP
packet joins the namespace and the name of a fact, so the default namespace gives the fact `contentDigest` the identity
`urn:demaconsulting:printmark:properties:contentDigest`. You may override the namespace with `namespace` in the front
matter, in the project `metadata`, or with `CompileOptions.CustomPropertyNamespace`; the host wins, as for the facts. A
program that reads the facts must use the same namespace URI to find them: a fact under another namespace is not found.
A PDF/A document lists each custom namespace, with its prefix and the names of its facts, in the extension schema
declaration of its XMP metadata, and PrintMark writes that declaration for you. End a namespace that you choose with
`/`, `#`, or `:`, so that the joined identity stays readable and two names cannot run together.

## Fields

A field is a placeholder in a piece of text that PrintMark fills in. Fields are written in braces:

| Syntax | Meaning |
| -------------------- | ------------------------------------------------------------------------------------ |
| `{name}` | The value of the metadata key `name` |
| `{author.0.name}` | A path into the tree: dots separate keys, and a number picks an item of a list |
| `{author.*.name}` | Every key or item at the `*`, joined with ", " |
| `{theme.<name>}` | A constant of the theme, see *The Constants of a Theme* |
| `{{` and `}}` | A literal `{` and `}` |
| `{? text {name}}` | A conditional group: left out with its text when every field in it is empty |

A field may have a default, which is written after a bar and is used when the value is missing or empty: `{status|-}`
prints a hyphen when there is no `status`. The default `{subtitle|}` is empty, so nothing is printed and nothing is
reported.

A conditional group, written `{? ...}`, makes literal text depend on its fields. The whole group is left out, literal
text included, when every field in it is empty or missing, and it is written otherwise:
`"{docnumber}{? Rev {docrev}}"` prints `TBD00000` for a document without a `docrev` and `TBD00000 Rev B` for one with
`docrev: B`. White space is kept as written (the space after `{?` is part of the group), a group with no field is always
written, and a field inside a group that is left out is not reported as missing. Defaults, filters, and spans work
inside a group, and a group works everywhere a field does: in headers, footers, layer text, signatory rows, and the
`output` of a project. A group cannot contain another group and must be closed (`PM0016`); write `{{?` for a literal
`{?`. The text is read from left to right, so in `{? a {x}}}` the first `}` closes the field and the next two are a
literal brace, which leaves the group open.

A list or a map expands to all its text values, joined with ", ". A field that is missing and has no default expands to
nothing and is reported as a note (`PM0015`), or as a warning in strict mode (never an error), so a typo does not go
unnoticed. The report is located at the metadata, in the form `Info: printmark.yaml:12: PM0015: ...`, where
`printmark.yaml:12` is the file and line where the metadata really is: the key that the field sits below, else (for a
field that is set in no file) the metadata of this document itself: the front matter of its first file, or `--meta`
(shown as `Info: --meta: PM0015: ...`, with no line, when only the command line gave metadata), or the project file at
line 1; never the `metadata` key of the project, which other documents may share. Give the value in the metadata of this
document, where the message points. Its text names the theme file and line of the template that reads the field, where
you write a default. The one exception is the `output` of a project: there a field without a value is an error with or
without strict mode, and nothing is written, because the name decides where the file goes (write `{x|default}`). A
template with a brace that does not pair, or a bad field name, is an error (`PM0016`).

A value may run over several lines where it is printed. Write `<br>` (or `<br/>`, `<br />`, in any case) in it, or give
it a line ending, with a `|` block scalar or `\n` in a double-quoted string, and the text is broken there:
`role: "Head of Design <br> Program Office"` prints two lines in a signatory row or a header cell. The spaces around the
break are dropped, and the one line ending that a `|` block scalar keeps at its end is ignored. In a stacked signatory
row that is laid out in columns (it has a gap, a field with a width, or a line) the last text of the row breaks there,
and the next line starts under the first, after the gap or the field; a break in any other text of such a row, or in a
text that has no room left, is printed as a space and never joins two words. A folded or plain value that spans lines is
still folded into one line by YAML. This applies to the text of a value only: a `<br>` in a template or in the constant
of a theme is printed as written, and the title of the PDF file keeps the text as it is written.

### The Constants of a Theme

A name that starts with `theme.` reads a constant of the theme, the fixed texts that the `constants` key of a theme
holds (see *Themes*), and never reads the metadata: `{theme.template-pn}` is the constant `template-pn`. The prefix
works in every place that reads fields, and in the `output` of a project too. A constant that is missing is reported
like any missing field (`PM0015`), with a message that names the constant; a default works as always, as in
`{theme.template-rev|-}`. The value of a constant is inserted as written and is not expanded again.

Only the names that start with `theme.` are reserved. The bare name `{theme}` stays an ordinary key of the metadata.
When the metadata has a key at the same path as a constant, such as a map `theme` with a child `template-pn` that
`--meta theme.template-pn=X` creates, the constant still wins, and a warning (`PM0016`) says that the metadata key is
not readable through the field. The metadata can never set or change a constant: front matter, a metadata file, the
`metadata` of a project, `--meta`, and imported Pandoc metadata fill the metadata only.

### The Fields of a Page

A header, a footer, and a layer print these fields besides the metadata. They are only known while the pages are laid
out, so they cannot be used in the `output` of a project:

| Field | Value |
| ----------------- | ------------------------------------------------------------------------------------- |
| `{page}` | The label of the page in its run, in the style of the run and with its prefix |
| `{page.number}` | The number of the page in its run, in digits |
| `{pages}` | The number of numbered pages of the run, counted from its last restart |
| `{pages.total}` | The number of pages of the whole file |
| `{physical-page}` | The position of the page in the file, starting at 1 |
| `{section}` | The text of the last level-1 heading that starts on or before the page |
| `{section-number}` | The number of that heading, when headings are numbered |
| `{part}` | The id of the part that the page belongs to |

An inserted blank page that takes no number (`blanks: skip` in its run) has an empty `{page}`. The built-in footer
prints `Page {page} of {pages}`.

### The Fields of a Part

A content part adds fields that start with `part.`. They are known when the project is loaded, so they work in layers
and in headers and footers of any page of the part:

| Field | Value |
| ------------------ | ---------------------------------------------------------------------------------------- |
| `{part.id}` | The id of the part |
| `{part.index}` | The position of the part in the project, starting at 1 |
| `{part.chapter}` | The number of the part among the content parts, starting at 1 |
| `{part.file}` | The name of the first file of the part, without folder and extension |
| `{part.title}` | The `title` of the front matter of the part, else its first level-1 heading, else its file name |
| `{part.<key>}` | Any other key of the front matter of the files of the part, such as `{part.hero}` |

The front matter of the files of a part is flattened, so a nested key is written with dots. A later file of the part
replaces an earlier one. A chapter opener that shows a picture and a label from the front matter of its file uses them
this way:

```yaml
layers:
  - {id: banner, kind: image, src: "{part.hero}", box: {left: 0, right: 0, top: 0, height: 2in}}
  - {id: label, kind: text, when: "{part.label}", box: {left: 1in, top: 2.2in}, text: "{part.label}"}
```

### Where Fields Work

| Place | Which fields |
| ------------------------------------------- | --------------------------------------------------------------- |
| `output` of a project | The metadata and the constants of the theme, and no page fields |
| Header and footer cells of a page template | The metadata, the constants, the part fields, and the page fields |
| `text` of a text layer, and its `when` | The same; a layer with a `when` is drawn only when it is not empty |
| `src` of an image layer | The same, so a picture can come from the front matter |
| `text` of a watermark layer | The same |
| `empty` of a signature group | The metadata and the constants; see *Signatories, Revisions, and Attachments* |

The patterns of the e-signature anchors and the names of the signature fields do not use fields; they use their own
three placeholders `{n}`, `{group}`, and `{index}`.
