# Paths and File Access

Every file that PrintMark reads or writes goes through a file scope. The files that a document names (Markdown files,
the code, text, and picture files of a project, the files that fenced code blocks include, pictures, the data file of
a chart, the files that an SVG links to or a diagram includes) go
through the content scope, which is the whole policy for them: no file is read or made behind it. The few files that you
choose for the run (the theme, the project file, and the output, log, and results files) go through a second, trusted
scope that the policy does not confine. This chapter explains where each kind of path starts, how patterns match
files, and how to limit what a build may touch, which matters most when you compile a tree that you do not fully trust.

## Where a Path Starts

A path that is written in a file is relative to a folder that depends on the kind of file. The text `${.}` stands for
the folder of the file that contains it, and a rooted (absolute) path is kept as written: the file access policy, not
the path, decides whether it may be used.

| Path | Written in | Relative to |
| ------------------------------------- | ------------------------------- | ------------------------------------ |
| `files`, `metadata-files` | A native project | The folder of the project file |
| `files` (code, text, and picture files) | A native project | The folder of the project file |
| `include="..."` of a fenced code block | A Markdown file | The Markdown file |
| `theme`, `resource-path` | A native project | The folder of the project file |
| `attachments.files[].path` | A native project | The folder of the project file |
| `output` | A native project | The folder of the project file, or the `--output-dir` folder |
| `input-files`, `metadata-files` | Pandoc defaults | The working folder, or the defaults file by choice |
| `resource-path` | Pandoc defaults | The working folder, or the defaults file by choice |
| `extends` | A theme file | The folder of the theme file |
| `fonts` faces | A theme file | The theme folder, then `resource-path` |
| `src` and `image` of layers | A theme file | The theme folder, then `resource-path` |
| `fonts` faces, `src` and `image` of layers | `overrides` of a project | The project folder, then `resource-path` |
| Pictures of figures | A Markdown file | The Markdown file, then `resource-path` |
| Links to other files | A Markdown file | The Markdown file that holds the link |
| `--output`, `--output-dir`, `--theme`, `--log` | The command line | The working folder |
| Markdown files and `--project` | The command line | The working folder |
| `fonts` faces, `src` and `image` of layers | A `--theme` file | Only the folder of that theme file |

The *working folder* is the folder in which the tool was started. The tool reads it once, at the start, and resolves
every relative path of the command line against it.

On Windows the working folder and the documents need not be on one drive: a Markdown file or a project on another drive
(`printmark X:\docs\a.md`) is read, and the includes, pictures, and data files that it names next to itself are found,
under the same file access policy (with `--file-access within`, name the folder on the other drive with `--allow-root`).

A relative path in a native project is relative to the project file, not to the folder in which you run the tool, so a
project builds the same from any folder. Pandoc defaults files are the exception: they follow Pandoc, where the working
folder is the base, so a `definition.yaml` that is built from the repository root names its files from the repository
root.

## Search Order for Fonts and Images

A path that a theme file writes for a font face or a layer image is looked for in the folder of that theme file first,
and then in each `resource-path` folder in the order given. A picture of a figure is looked for next to the Markdown
file that holds it first, then in the `resource-path` folders, then as written. The first file that exists wins, so a
project can keep shared pictures in one folder:

```yaml
resource-path: [../images]
```

A layer image whose path contains a field, such as `{part.hero}`, is looked up when the pages are laid out, with the
same order. The `overrides` key of a project works like a theme file whose folder is the folder of the project file, so
a font or an image that it names is found next to the project file, or in the `resource-path`, and not relative to the
folder in which you run the tool. Keep the fonts and images of a design in a theme file, and use `overrides` for the few
values that a build changes.

The theme files that you give with `--theme` are the exception: a font or an image that such a theme writes is read from
the folder of that theme file only (and the same for each theme that it extends, from the folder of that file), and
never from a `resource-path` folder. A path that leaves the folder, such as `../fonts/brand.ttf`, is refused (`PM0018`
for a font, `PM0019` for an image), so a theme keeps its fonts and images in or below its own folder. See *Host Inputs
and Content* below.

## Patterns

An entry of `files` that contains `*`, `?`, or `[` is a pattern that is matched against the files below the folder that
the entry is relative to (the project folder for a native project), and `**` matches folders at any depth. The matches
of one pattern are in ordinal (alphabetical) order, and the entries are expanded one at a time, so the order that you
write is the order of the document:

```yaml
parts:
  - id: chapters
    files: [chapters/*.md]
    each-file: true
```

A pattern that matches no file is a warning (`PM0012`), reported once for each pattern, and an error with `--strict`. A
file that more than one entry names is an error: every input file may appear once in a document.

## File Access Policy

By default the tool acts with the permissions of the person who runs it, follows symbolic links and junctions wherever
they lead, and enforces no folder. That is right for your own repository. When you compile a tree that you do not fully
trust, such as a pull request from a fork, a link inside it could make the tool read a file outside the tree, or write
the PDF file or the log over a file elsewhere. `--file-access` lets you decide, for every file that the content of a
document can reach: the Markdown files, the files that a project names (its parts, metadata files, theme files, and
attachments), and the pictures and the files that they name. The files that you choose for the run are not confined;
see *Host Inputs and Content* below.

| Value | Meaning |
| ---------- | --------------------------------------------------------------------------------------- |
| `follow` | The default. Links are followed wherever they lead, and no folder is enforced |
| `within` | A link is followed only when its final target is inside an allowed root; every path must be in a root |
| `block` | Every link is refused; every path must be in a root |

`--allow-root <folder or file>` names a folder, or one file, that the content may be in. Repeat it for several roots.
The options are read by FileScope, the file access library of DEMA Consulting, so their messages are the ones that every
tool of the program gives (see the
[command-line contract of FileScope](https://github.com/demaconsulting/FileScope/blob/0.4.1/docs/user_guide/cli-contract.md)).
These rules apply:

- A relative root is relative to the working folder, and a root must exist and be a regular file or a folder.
- `--allow-root` alone implies `within`. It cannot be combined with `--file-access follow`, in either order.
- With `within` or `block` and no `--allow-root`, the roots are the working folder and the folder of each document or
  configuration file that you name: the project file or Pandoc defaults file (given with `--project` or as an
  argument) and each Markdown input. The `--theme` files, the outputs, the log, and the results file do not give a root.
  An input in a folder that does not exist is refused at the start, naming the file. Giving any `--allow-root` replaces
  these defaults with exactly the roots that you give.
- A root that is a file allows exactly that file, read-only (see *One File as a Root* below).
- A root inside another root is accepted, in either order. A nested root that is reached through a link that the mode
  does not allow, such as `--allow-root docs --allow-root docs/shared` where `docs/shared` is a link, is refused when
  the run starts: name the real path of the folder.
- With `within` or `block`, a network share or a file system that FileScope does not know to be local is refused, and so
  is a file with more than one hard link. There is no switch for either: use local files, or `--file-access follow`.
- The values are not case-sensitive, and if you give `--file-access` twice, the last value wins. The values `any`,
  `roots`, and `no-symlinks` of an earlier version, and both spellings of their combination (`roots,no-symlinks` and
  `no-symlinks,roots`), are refused with the value to write instead (`follow` for `any`, `within` for `roots`, and
  `block` for `no-symlinks` and for both comma forms). The next argument is always the value of the option, so
  `--file-access --silent` reports `--silent` as an invalid mode.

```bash
# Read the content only below the working folder, and follow only links that stay inside it
printmark docs/guide.md -o build/guide.pdf --file-access within

# Allow two folders, and refuse every link
printmark docs/guide.md -o build/guide.pdf --file-access block --allow-root docs --allow-root build
```

A path of the content that the policy refuses is an error (`Error: ...`, exit code 1) and nothing is written. A mistake
in the options (an unknown value, a root that does not exist, `--allow-root` with `follow`) is reported before any input
is read:

```text
Error: Path '../notes.md' is outside the allowed roots; add a folder that contains it to the allowed roots.
```

### A Shared Project Outside the Working Folder

A collection of documents can share one project that holds the theme and the output name, with each collection's
`definition.yaml` importing it through `x-printmark: {project: ../theme/shared.yaml, base: defaults-file}`. With the
default `follow`, nothing is confined and the shared project is found wherever it is. With `--file-access within` (or
`block`) and no `--allow-root`, the roots are only the working folder and the folders of the files that you name, so
when you run from inside a collection folder, the shared project in `../theme/` is refused, as the contract says. Name
the folder that holds both, or run from the repository root:

```bash
# From docs/overview: allow the docs folder, which holds the collection and the shared project
printmark definition.yaml --file-access within --allow-root .. --output-dir ../../build

# From the repository root: the working folder is a root already
printmark docs/overview/definition.yaml --file-access within --output-dir build
```

Giving any `--allow-root` replaces the defaults, so list every root that the build needs.

### One File as a Root

A document set can include one file from outside its content folder, such as the `README.md` of the repository, without
opening the folder that holds it. Name the file with `--allow-root`:

```bash
# docs/overview/definition.yaml lists ../../README.md; allow that file and the docs folder, nothing else
printmark docs/overview/definition.yaml --allow-root docs --allow-root README.md --strict -o out.pdf
```

A file root allows exactly that file, by its identity, and it is read-only: its folder, its siblings, and a file that
replaced it are refused, a pattern that names it selects it but a wildcard pattern needs a folder root, and a picture
that the file names needs its own folder as a root. It is never written, so an `output` that names it is refused.

When the content is a Pandoc defaults file whose bare input names are meant to be relative to the defaults file, the
working folder can put such a name outside the allowed roots. The error is then the one that names the file found
beside the defaults file and the `defaults-file` base (see *Where Relative Paths Start* in
[Pandoc Import](pandoc-import.md)), not `outside the allowed roots`; a name that is really outside the roots keeps that
message.

A picture of a figure that is nowhere is reported as not found, in the same words with a confining mode as without it
(`PM0024`:
`The image 'nope.png' was not found (looked next to the Markdown file, in the resource path, and as written).`). The
folders that the policy would refuse are not looked at, so they do not turn a missing picture into a refusal. The reason
`outside the allowed roots` is given for a picture only when the path that you wrote leaves the roots, or when the
policy refuses a file that is there, and then it is said once, with the one fix that it suggests.

Whatever the mode, the tool never replaces or truncates a file that the run read. The run keeps the identity of every
file that it reads (the Markdown files, the project file and the project that a Pandoc defaults file imports, the theme
files and the files they extend, the metadata files, the attachments, the files that fenced code blocks include, the
pictures and the files that they name, the data of a diagram, and the fonts), and the output file, the log file, and the
results file are each written to a temporary file next to their path and replace the path at the end of the run only
when it is not one of those files, also through a link, a hard link, or another spelling (decided by the identity of the
file, not the text of the path). A path that the command line names (a Markdown file, a project, a theme) is refused up
front; the other files are found when the output is written, with the error
`'...' was not written because it is a file that the run read` (and `The log file '...' was not written because ...` for
the log), exit code 1, and the file left as it was. When the PDF file was already written, the log error says so:
`The PDF file 'o.pdf' was written, but the log file '...' was not written because it is a file that the run read`. Only
the log was refused, so the PDF is complete and kept; the entries of the run are on the console, and the refused log is
not kept in a temporary file (choose another `--log` path to have them in a file). The results file must not be the
output file or the log file either. The files are written as a whole, to a temporary file that replaces the old file, so
a link or hard link at an output path that you chose is replaced as a name and never written through. The one exception
is the `output` that a project names (when you give neither `--output` nor `--output-dir`), which is content and is
written through the content scope, so the mode decides what a link at its name means: with `follow` the link is replaced
as a name; with `within` a symbolic link is written through to the file it names when that file is under a folder root
(the link stays, and the temporary file is made in the folder of that file, so you need to be able to write there), and
a link to a file outside the roots is refused; with `block` a link is refused. In both contained modes a file with more
than one hard link is refused, and the file of a file root is never written. A file name that is too long (more than 255
characters) or not valid is refused with one message in every mode, for example when the `title` that the `output`
template uses is very long.

The guarantee has documented limits. The fonts that are installed on the machine (`--system-fonts`) are read from the
operating system, outside the files that the run records, so an output named like an installed font is not refused (do
not name one). A library caller that gives its own resolver is recorded only when the resolver reports the real path of
the files it opens. A path that another process replaces between the check and the replacement is not covered, because
the check and the replacement are not one atomic step. On a network or FAT volume that reports no file identity the tool
compares the real paths instead, which does not recognize a hard link there; where the identity of an existing target
cannot be found at all, the output is refused.

## Host Inputs and Content

The policy protects you from the content of a document, not from yourself. Some files are chosen by whoever runs the
tool, and a document cannot name them, so the policy does not confine them. This is the one deliberate relaxation of
the policy:

| Kind | Files | Confined? |
| ------------ | ---------------------------------------------------------------------- | --------- |
| Content | Markdown files, files that a project names, pictures, diagram data | Yes |
| Host input | `--theme` files with their fonts and images, the `--project` file | No |
| Host output | The `--output` file, the `--output-dir` folder, and the `--log` and `--results` files | No |

The command-line paths are trusted and the files that the documents name are confined. The folders of the project file
and of the Markdown inputs are still default roots (see above), so the content beside them can be read, but the
project file itself and the theme files are read through the trusted scope.

It is safe because only the person who runs the tool can name a host file, so a document cannot reach it: a picture,
a link, or a `files` entry that names the folder of a theme is still content, and is refused outside the roots. A theme
can read only the folder of its own file, so a `--theme` file does not open any other folder to the build. Under `block`
a host file is even used through a link, because you chose it. The project is still a project: the files it names (its
Markdown files, metadata files, `theme` list, and the `output` key of the project) are content and stay confined,
so a project file cannot widen what the build may read. The `output` key only names the file: with `--output-dir` the
folder is your choice, so the file is written outside the roots when you say so, while the name from the project still
cannot contain `..` or a rooted path and so cannot leave that folder. The folder is created when it is missing.

```bash
# The project, the theme, and the output are outside the one folder that the content may use
printmark --project docs/printmark.yaml --allow-root docs --theme themes/brand.theme.yaml -o build/guide.pdf
```

The theme in this example may keep its fonts and images in `themes/`, and the document may not read from there. A
`--theme` that cannot be read is an error (`PM0012`) like any other theme.

## What a Picture May Read

A diagram (Mermaid, PlantUML, or Vega-Lite) is drawn in memory, as vector graphics, so no temporary folder or file is
made, and the file access mode does not change whether a diagram is vector graphics. A picture reads another file only
through the same scope as every other file, and a reference in a picture starts at the folder of the picture (the folder
of the Markdown file for a diagram written in the Markdown): the data file of a Vega-Lite chart
(`"data": {"url": "data.csv"}`), the file that a PlantUML diagram or an OpenSCAD model includes, and the file that an
SVG links to (`<image href>`, a nested SVG). An SVG that links to a page of a PDF file, a slide, a Visio page, or a
model (`<image href="spec.pdf#page=2"/>`, a composition) reads that file through the scope too, as the Markdown
reads `![](spec.pdf#page=2)`: the file is looked for without its fragment, and the mode below decides. The mode
decides, as for an image in the Markdown:

- With `follow` (a trusted scope, which has no roots), any readable file that a picture names is read, as
  `![](/absolute/file.png)` is. Use it for your own files.
- With `within` or `--allow-root`, a file inside the allowed roots is read, and a file outside them, or behind a link
  whose target is outside, is refused.
- With `block`, a file inside the roots is read, but not through a link.

A refusal is not a failure of the whole document. A chart or diagram whose data file or include is refused is reported
as `PM0026` with the reason of the scope (an error with `--strict`), and its source is shown as code. A link of an SVG
or picture that is refused is reported as `PM0024`, and the picture is drawn without it. A diagram that cannot be drawn
as vector graphics is drawn as pixels, with the warning `PM0038` that says why; an SVG that links to a picture is one
vector drawing that holds the picture as an image when the linked file is read, and is drawn as pixels, with `PM0038`
and the refusal `PM0024`, when it is not. A page, a slide, a Visio page, or a model that the Markdown names
is pixels by nature and is never `PM0038`. The search for a picture (next to the Markdown file, then the
`resource-path` folders, then as written) goes on past a file that is missing, and stops at the first file that the
scope refuses, so the message names the reason. A file larger than 16 MiB is refused as too large.

The options are the same in every tool of DEMA Consulting that is built on FileScope. In the library, the same choices
are made with the `Scope` that you pass in, see *Library Usage*. A library host can also give the content resolver
separately (`CompileOptions.Resources`), for example files held in memory, and a project still reads through its own
scope.
