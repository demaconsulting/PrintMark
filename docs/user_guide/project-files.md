# Project Files

A project file describes one document: the Markdown files, how they are grouped into parts, the theme, the metadata,
and the PDF options. Its usual name is `printmark.yaml`. A project builds the same from any folder, because its paths
are relative to the project file, see *Paths and File Access*.

## A Complete Example

```yaml
---
printmark: 1
output: "{title}-{version}.pdf"
language: en-US
metadata-files: [metadata.yaml]
metadata:
  title: Orchid Control Unit
  version: "3.4.0"
  author: [{name: R. Delacroix, role: Firmware lead}]
theme: [themes/orchid.theme.yaml]
resource-path: [images]
heading-numbers: {enabled: true, depth: 3}
toc: {depth: 2}
link-base-url: https://example.com/orchid/blob/main/
pdfa: a3u
attachments: {sources: true, project-files: true}
page-runs:
  front: {style: lower-roman, start: 1}
  main: {style: arabic, start: 1}
parts:
  - {id: cover, kind: cover, template: cover, run: front}
  - {id: contents, kind: toc, title: Contents, start: next, run: front}
  - {id: revisions, kind: revisions, start: next, run: front}
  - {id: notes, files: [notes/*.md], start: recto, run: main, restart: true}
  - {id: signatures, kind: signatories, start: next}
```

A project has to have content: either `parts` or the shorthand `files`, but not both.

## Top-Level Keys

| Key | Meaning |
| ------------------- | --------------------------------------------------------------------------------- |
| `printmark` | Required. The format version; this release reads `1` |
| `output` | The PDF file to write, as a template; see *Output Name and Output Folder* |
| `language` | The language tag of the text, such as `en-US`; below `metadata.language` |
| `metadata-files` | Metadata files, applied in order |
| `metadata` | The metadata of the document, as a map |
| `theme` | Theme files, applied in order, after the built-in theme |
| `overrides` | A partial theme that is applied after every theme file |
| `resource-path` | Folders searched for fonts and images, after the folder of the file that names them |
| `heading-numbers` | `enabled` (`true` or `false`) and `depth` (1 to 6) of the section numbers |
| `toc` | The defaults `depth` (1 to 6) and `title` for the contents parts |
| `page-runs` | The numbering sequences of the pages, see *Page Runs* |
| `layout` | `first-page-side`: `recto` (default) or `verso` |
| `strict` | `true` is the same as `--strict`, see *Command-Line Reference* |
| `severity` | Codes to `info`, `warning`, or `error`; see *Diagnostics* |
| `link-base-url` | An absolute `http` or `https` address, no query or fragment, for links outside the document |
| `document-wide-links` | `true` (default) or `false`, see *Links, Contents, and Bookmarks* |
| `pdfa` | `none`, `a3a`, `a3b`, or `a3u`; see *PDF Output* |
| `attachments` | Files to embed in the PDF file, see *Signatories, Revisions, and Attachments* |
| `parts` | The parts of the document in order |
| `files` | A shorthand for one content part with the id `body`; not allowed with `parts` |

An unknown key is a warning (`PM0013`) that suggests the closest known key. A key that starts with `x-` is free-form and
is never reported, in the project and in every other map of a project or theme file. The `printmark` key decides how a
YAML file is read: a file that has it is a native project, and any other file is read as Pandoc defaults. A Pandoc
defaults file can carry the keys of a native project in its `x-printmark` key (a frame), so that one defaults file
drives a document with a cover, signatories, revisions, and a theme; see *Importing Pandoc Defaults Files*.

Every path is relative to the folder of the project file. A `theme` or `files` entry may be one text instead of a list.
The `severity` key lists codes with the level that each gets (`info`, `warning`, or `error`, in lower case); it beats
the project's own `strict` for those codes upwards and ranks below the `--severity` option. It can only raise a code:
it cannot lower one below the level that the code has, with or without `--strict` (the information `PM0057` reports the
entry that was refused, and lowering is left to the host); a code that this release
does not define is a `PM0012` warning. It is not a theme key, and a Pandoc defaults file can carry it in its
`x-printmark` frame, and so can a shared project that the frame names; the same rules hold for each.

## The YAML That PrintMark Reads

Project, theme, metadata, and front matter files are read as strict YAML 1.2 with the Core schema, and nothing is
relaxed: the booleans, octal numbers, and merge keys of YAML 1.1 have no special meaning, so `yes`, `on`, and `0777` are
plain text. The files are limited so that no input can make the reader allocate or loop without bounds: a file may be at
most 1 MiB, may nest at most 32 levels, and may have at most 50,000 nodes (a node that an alias repeats counts each
time). Anchors and aliases are allowed within these limits. These constructs are errors (`PM0012`): tags, merge keys
(`<<`), null values (an empty value, `~`, or `null`), keys that are not text, duplicate keys (however the repeat is
written), and an alias of an unknown anchor. Write the plain word `none` for a value that is deliberately empty.
Booleans must be a plain word of the Core schema (`true`, `True`, `TRUE`, `false`, `False`, or `FALSE`); other spellings
such as `yes` are errors where a setting needs a boolean, and text anywhere else. A whole number is a plain decimal
integer with an optional sign (`3` or `+3`), and `0o14` and `0x1F` are not numbers for a setting. Numbers and dates stay
text until a key reads them, so `version: "3.4.0"` and `date: 2026-03-01` both work as metadata.

A document that starts with `---` and ends with a second `---` is read as its first document, which is the style of
metadata files. A second document that has content is an error.

## Output Name and Output Folder

The `output` key is a template. It may use the fields of the metadata (`{title}`, `{version}`, `{docnumber|draft}`) and
the constants of the theme (`{theme.template-pn}`), but not the fields that exist only while the pages are laid out
(`{page}`), which are an error (`PM0016`). Each field
value is changed into a harmless file name part: path separators and the characters `<>:"/\|?*` become `-`, `..`
becomes `-`, and a Windows device name such as `CON` gets a leading underscore. The text of the template itself must be
relative and free of `..`. The result is joined to the folder of the project file and may not be one of the inputs.

```yaml
output: "build/{docnumber}-{version}.pdf"
```

Without a title in the metadata, `{title}` falls back to the first level-1 heading, then to the first file name. The
`--output` option replaces the template, and the tool uses it literally. A project with no `output` needs `--output`.

The `--output-dir <folder>` option (`ProjectOverrides.OutputDirectory` in the library) chooses the folder and leaves
the name to the project. The template is expanded exactly as above, from the metadata of the front matter, the
project, and `--meta`: a field without a value is still a `PM0012` error with nothing written, `{field|default}`
still works, and the template must still be relative and free of `..`, so it cannot leave the folder; subfolders
that it names are created below the folder. The expanded path is joined to the folder that you give instead of the
folder of the project file. A project with no `output`, such as an imported Pandoc defaults file whose shared project
sets none, has no file name for the folder to hold, and none is invented from the title: the run stops with a `PM0012`
error that names the missing `output`, and nothing is written. Set `output` in the project, or give the exact file with
`--output` instead of `--output-dir`. Markdown files on the command line have no project, so `--output-dir` with them is
a usage error, and a path that is an existing file is an error too (`--output-dir '...' must be a folder`). A literal
`--output` that has field syntax, such as `--output "{docnumber}.pdf"`, is used as written and draws the warning
`PM0054`: name the file with `output` in the project and choose the folder with `--output-dir`.

The folder is chosen by you, like `--output`: it is not confined by `--file-access` and `--allow-root`, so it may lie
outside the repository, for example a staging folder of a CI build, and it is created when it does not exist (with the
folders above it). Naming both `--output` and `--output-dir` is an error. This keeps the naming convention in one shared
project while the caller decides where the files go. A shared project that every collection of a repository imports
through `x-printmark: {project: ../theme/shared.yaml, base: defaults-file}` can carry

```yaml
output: "{docnumber}-{version} {title} {subtitle} Rev {docrev}.pdf"
```

and the local build and the CI build then choose their folders (here with the front matter `title`, `subtitle`,
`docnumber`, and `docrev` of each collection):

```bash
printmark docs/overview/definition.yaml --meta version=1.2.3 --file-access within --allow-root docs --allow-root . \
  --strict --output-dir docs/overview/generated --log docs/overview/generated/printmark.log
printmark docs/design/definition.yaml --meta version=1.2.3 --file-access within --allow-root docs \
  --strict --output-dir "$STAGING" --log "$TEMP/design-printmark.log"
```

The first command writes `docs/overview/generated/10020001-1.2.3 Acme Widget Library Overview Rev A.pdf`, and the second
writes a file of the same convention to the folder in `$STAGING`.

## Parts

A part is a run of pages with its own page template, start rule, and numbering. The parts of a document appear in the
order written. The kinds are:

| Kind | Content |
| ------------------- | ------------------------------------------------------------------------------------- |
| `content` | The default kind: flowing Markdown from the `files` of the part |
| `cover` | One page built from a page template alone, with no flowing content |
| `back-cover` | The same, closing the document |
| `toc` | A table of contents built from the headings of the document |
| `list-of-figures` | A list of the figures that have a caption |
| `list-of-tables` | A list of the tables that have a caption |
| `signatories` | Signature blocks built from the metadata |
| `revisions` | The revision history as a table, built from the metadata |

Every part may have an `id`, which must be unique in the project; a part without one is named `part-1`, `part-2`, and
so on by its position. The keys that a kind accepts are:

| Key | Kinds | Meaning |
| ---------------- | ---------------------------- | ----------------------------------------------------------- |
| `id` | all | The identifier, unique in the project |
| `kind` | all | One of the kinds above; the default is `content` |
| `files` | `content` | Files or patterns, in document order; an entry is a path or a map, see *Typed Files* |
| `each-file` | `content` | `true` makes every matched file a part of its own |
| `numbered` | `content` | `false` leaves the headings of the part without numbers |
| `appendix` | `content` | `true` letters the headings of the part (A, B, C; A.1) |
| `toc` | `content`, `signatories`, `revisions` | `false` leaves the part out of the table of contents; default `true` |
| `template` | all | The page template of the part |
| `first-template` | all except covers | The page template of the first page of the part |
| `start` | all except covers | `any`, `next`, `recto`, or `verso` |
| `run` | all | The name of the page run that the part joins |
| `restart` | all except covers | `true` restarts the numbering of the run at this part |
| `title` | `toc`, lists, `signatories`, `revisions` | The title of the part |
| `depth` | `toc` | The deepest heading level that the contents lists, 1 to 6 |
| `groups` | `signatories` | The ids of the groups of signers to print |
| `anchors` | `signatories` | `true` or `false` for the e-signature anchors |
| `signature-fields` | `signatories` | `true` or `false` for empty PDF signature fields |
| `show-empty` | `revisions` | `false` leaves the part out when the document has no revisions; default `true` |

A key that is valid for another kind but not for this one is an error. A `content` part needs `files`, and every input
file may be listed once in the whole document. The `toc` key of a part only decides whether the headings of that part
are listed in the generated table of contents; it is not the top-level `toc` key, which sets the depth and title of the
contents. The part keeps its numbering, links, and bookmarks, see *Links, Contents, and Bookmarks*.

### Start Rules

`start` decides where the first page of a part begins:

- `any`, the default, continues on the page of the part before when the content fits.
- `next` starts on a new page.
- `recto` starts on the next right-hand page, and `verso` on the next left-hand page. When the part would start on the
  wrong side, PrintMark inserts a blank page, which uses the template that `defaults.blank-template` of the theme names,
  else a template named `blank`, else an empty page of the same size.

Some parts always start on a new page, whatever `start` says: a cover is a page of its own, the part after a cover
starts on a new page, a part with a `first-template` starts on a new page, and so does a part that uses another page
template than the part before it. A generated part (a contents page or a list) starts on a new page when it follows a
content part, and a content part starts on a new page after a generated part, but consecutive generated parts share one
page unless one of them says `start: next`. A heading style can ask for the same with `start: next`, `recto`, or
`verso`, see *Themes*. The side of a page depends on its physical position: page 1 is a right-hand page, unless `layout`
sets `first-page-side: verso`.

### Content Parts

The `files` of a part are files or patterns, see *Paths and File Access*; most are Markdown, and a part can list code,
text, and picture files as well, see *Typed Files*. With `each-file: true`, each matched
file becomes a part of its own with the id `{id}-1`, `{id}-2`, and so on, and the other keys of the part apply to each
of them, except that `restart` applies to the first file only. This is how a book gets one chapter per file:

```yaml
parts:
  - id: chapters
    files: [chapters/*.md]
    each-file: true
    template: body
    first-template: opener
    start: recto
    run: main
    restart: true
```

Every content part has static fields that a page template can print as `{part.title}` and similar, see *Metadata and
Fields*.

### Typed Files

A document can be composed of files that are not Markdown. Each entry of the `files` of a part has a type, which comes
from the extension of the file or from the key `as`:

```yaml
files:
  - intro.md                                  # Markdown
  - src/Parser.cs                             # a code listing, in C#
  - build.log                                 # preformatted text
  - diagrams/flow.mmd                         # a figure
  - {path: notes.cs, as: markdown}            # an explicit type
  - {path: tool.out, as: text, caption: "Tool output"}
  - {path: Rules.inc, as: code, language: vhdl, lines: "10-40"}
```

| Type | Extensions | The file becomes |
| ---------- | ----------------------------------------------------------------- | ----------------------------------- |
| `code` | `.cs .c .cpp .h .hpp .py .ps1 .sh .vhd .vhdl .js .ts .sql` | A highlighted listing |
| `code` | `.json .yaml .xml` (data that is shown as code) | A highlighted listing |
| `text` | `.log .out` | A listing that is not highlighted |
| `figure` | Every picture that PrintMark draws, see *Writing Markdown* | A figure |
| `markdown` | `.md`, `.markdown`, `.txt`, and every other extension | Markdown, parsed as it always was |

`as: markdown`, `as: code`, `as: text`, or `as: figure` overrides the type of the extension, in both directions: a `.cs`
file that holds Markdown is listed with `as: markdown`, and a `.txt` file that holds code with `as: code`. An unknown
`as` is an error (`PM0012`). The input files of a Pandoc defaults file, and the files that you give on the command line
or to `PrintMarkProject.LoadFiles`, are always Markdown, whatever their extension. A pattern types each file that it
matches by its own extension, with the options of its entry.

A listing is laid out exactly like a fenced code block with a caption, and a figure like an image on a line of its own.
A file that is a listing or a figure makes no heading, so the contents, the numbering, and the bookmarks of the document
do not change, and the file is not parsed as Markdown: no front matter, no heading, and no link. A listing or a figure
takes the caption numbers and the labels of the document: a caption makes "Listing 1" or "Figure 1" in the lists, and a
`label` (`lst:name` for a listing, `fig:name` for a figure) is what `@lst:name` and `@fig:name` refer to, see
*Navigation*.

An entry is a path, or a map with a `path` and these options:

| Option | Applies to | Meaning |
| --------------- | ------------------ | --------------------------------------------------------------------------- |
| `as` | all | `markdown`, `code`, `text`, or `figure` |
| `language` | `code` | The highlighter language, such as `vhdl`; the default follows the extension |
| `lines` | `code`, `text` | The lines to show: one-based numbers and ranges such as `"10-40,55"` |
| `caption` | `code`, `text`, `figure` | The caption, which numbers the listing or the figure |
| `label` | `code`, `text`, `figure` | The label of a cross-reference: `lst:` for a listing, `fig:` for a figure |
| `line-numbers` | `code`, `text` | `true` numbers the lines |
| `start` | `code`, `text` | The number of the first line shown; it also turns the numbers on |
| `highlight` | `code`, `text` | The lines that stand out, as they are numbered on the page, such as `"2,4-5"` |
| `width` | `figure` | The width: `50%`, `8cm`, or `400px` |
| `alt` | `figure` | The alternative text; the default is the caption, then the name of the file |
| `dpi` | `figure` | The resolution of a PDF, PowerPoint, or Visio page, 36 to 1200 |

The line numbers count the lines that are shown, from 1 or from `start`: `lines: "10-40"` shows 31 lines, numbered 1 to
31 (write `start: 10` to number them from 10). The shown lines are in the order of the file, once each, however the
ranges are written. A mistake is reported at the line of the entry in the project file, so that it can be fixed there:

- An unknown `as`, an entry with no `path`, and a value of the wrong kind (`line-numbers: 3`) are errors (`PM0012`).
- A file that is missing, or that the file scope refuses (outside the allowed roots), is an error (`PM0012`) at the
  entry. A missing Markdown file is still reported against the file itself, as before.
- A `lines` or `highlight` that is not a list of ranges (the whole file is shown, and no line stands out), a range that
  runs past the end of the file (it is cut there), a `lines` that chooses no line (the whole file is shown), a
  `language` that the highlighter does not know (the lines are plain), a `label` without the prefix of its target, a
  `width` that is not a length, a `dpi` out of range, and an option that its type does not take (such as `width` on
  code) are warnings (`PM0012`) at the line of the value, and errors in a strict project. An unknown key of an entry is
  `PM0013`, with a suggestion.

A file may be listed once in the whole document, whatever its type. To show two parts of one file, list the file once
and include the other part with a fence (see *Including a File in a Code Block* in *Writing Markdown*). The files are
read through the file scope like every other file, so `--file-access` and `--allow-root` apply, and with
`attachments: sources` the text of a code or text file is embedded like a Markdown source (a picture is not).

A document that listed a file with one of these extensions and expected Markdown writes `as: markdown`. Release notes
call these the extensions that change meaning in 0.2.0.

### Generated Parts

A `toc`, `list-of-figures`, or `list-of-tables` part builds its entries from the headings, figure captions, and table
captions of the whole document. The `title` of the part replaces the default ("Contents", "List of Figures", "List of
Tables"). The `depth` of a `toc` part, then `toc.depth` of the project, then the depth of the theme, decide how many
heading levels it lists. See *Links, Contents, and Bookmarks*.

```yaml
- {id: contents, kind: toc, title: Contents, depth: 3, start: next}
- {id: tables, kind: list-of-tables, title: List of Tables}
```

The `signatories` and `revisions` parts are described in *Signatories, Revisions, and Attachments*.

## Page Runs

A page run is a sequence of pages that are numbered together. Every part joins the run that its `run` key names, and the
run `main` exists without being written: Arabic numbers from 1. The pages of a run are counted from the first part that
joins it, and `restart: true` starts the count again at that part. The number that a page prints is the field `{page}`,
and `{pages}` is the number of pages of the run since its last restart.

| Key | Meaning |
| ---------- | ------------------------------------------------------------------------------------------ |
| `style` | `arabic` (the default), `lower-roman`, `upper-roman`, `lower-alpha`, or `upper-alpha` |
| `start` | The number of the first page, 1 to 100000; the default is 1 |
| `blanks` | `count` (the default) numbers the blank pages that PrintMark inserts, `skip` leaves them out |
| `prefix` | Text printed before the number, such as `A-`, and also the prefix of the PDF page label |

```yaml
page-runs:
  front: {style: lower-roman, start: 1}
  main: {style: arabic, start: 1}
  appendix: {style: arabic, start: 1, prefix: "A-"}
```

A part that joins a run that `page-runs` does not define is an error that lists the runs. When the project writes
`page-runs`, the PDF file also records page labels, so a PDF viewer shows `iii` or `A-2` in its page list as the page
prints it. The letter styles repeat the letter (`a` to `z`, then `aa`), and Roman numbers above 3999 fall back to
digits. Without `page-runs`, the cover counts as page 1 and the whole document is one Arabic run.

## Heading Numbers and Contents Defaults

`heading-numbers` turns on section numbers (1, 1.1, 1.1.1) for the parts that are numbered. Its `enabled` key is `false`
unless you write `true`, so `{depth: 3}` alone does not turn it on. The `format` of the number belongs to the theme, see
*Themes*. The command-line option `--number-headings` turns the numbers on for any project. Lettered appendices
(`appendix: true` on a part) use the same numbering and need it to be on.

```yaml
heading-numbers: {enabled: true, depth: 3}
toc: {depth: 3, title: Contents}
```

## Link Base Address

A link from a Markdown file to another file that is not part of the document needs an address to point at. When the
project sets `link-base-url`, the path of the file, relative to the project folder, is appended to it. A file in
`notes/` that links `[the script](../tools/build.ps1)` gets a link to
`https://example.com/orchid/blob/main/tools/build.ps1`. A file outside the project folder is resolved against the
address as a relative reference, so `../` steps up from it: `[the samples](../../samples/README.md)` in a file of the
project folder links to `https://example.com/orchid/samples/README.md`, whether or not the file exists. Without the key,
the link text is written without a link (`PM0006`); so it is for an empty target, a target that starts with `/` or `\`,
a drive letter, or another scheme. The address must be absolute and use `http` or `https`. See *Links, Contents, and
Bookmarks*.

## Overrides

`overrides` is a partial theme: the same keys as a theme file, without the `printmark-theme` line, applied after every
theme file of the project and of the command line. Use it for the few values that a build changes, and keep the design
in theme files. A font or an image that it names is looked for next to the project file, then in the `resource-path`,
whatever the folder in which the tool is started:

```yaml
overrides:
  palette: {accent: "#8A1538"}
  page-templates:
    default:
      footer:
        all: {right: "Page {page} of {pages}"}
```

The `overrides` may carry `constants` as well, which is how one build changes a constant of the theme; a template
identity such as a part number is normally left to the theme file. Document metadata cannot change a constant, but
`overrides` can. See *Themes*.

## Default Templates

The theme chooses which page template a part uses when it names none: its `defaults.parts` map gives one template name
for `content`, `cover`, `back-cover`, and `toc` parts (which the lists use as well). See *Page Templates and Numbering*.

## What a Project Loads

Loading a project reads every file that it names, through the file scope: the project, the metadata files, the theme
files and their fonts and images, the attachments, and every Markdown file. The tool reports a problem with the
contents of a file as a diagnostic, never as a crash. A project that has an error is not compiled. The library offers
the same loading as `PrintMarkProject.Load`, see *Library Usage*.
