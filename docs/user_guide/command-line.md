# Command-Line Reference

The `printmark` tool compiles Markdown files, or a project, into one PDF file. This chapter lists every option, the
messages that the tool prints, and its exit codes. The built-in help (`printmark help`) carries the same information
for people and for AI agents that have only the installed tool.

## Synopsis

```text
printmark <input.md>... --output <file.pdf> [options]
printmark <project.yaml> [--output <file.pdf> | --output-dir <folder>] [options]
printmark help [topic]
printmark --validate [--results <file>]
```

Options start with `--`, or a single letter after `-`, and may be given in any order. An argument that does not start
with a dash is an input: a file that ends in `.yaml` or `.yml` is a project file, and any other file is a Markdown
file. An option that takes a value never swallows another option of the tool: `--log --silent` is an error, not a log
file named `--silent`.

## Compile a Document

Name the Markdown files to compile and the PDF file to write:

```bash
printmark guide.md --output guide.pdf
```

When several files are named, they are joined into one document in the order given. Every file keeps its name, so a
diagnostic points at the file and line that caused it:

```bash
printmark intro.md usage.md reference.md -o manual.pdf --title "User Manual" --page-size a4 --number-headings
```

The folder of the output file is created when it does not exist. The PDF file is written only when the compilation has
no error: it is written to a temporary file in the output folder and moved into place when complete, so a failed run
leaves an existing output file as it was and leaves no partial file behind. The tool never replaces or truncates a file
that the run read (an input file, the project file, a theme file and the files it extends, a metadata file, an
attachment, an include, a picture, the data of a diagram, a font): an output path that names one of them is an error
(see *Paths and File Access*).

To compile a project instead, name its project file. The project lists its own files, so Markdown files cannot be
listed next to it, and only one project file can be given:

```bash
printmark docs/user_guide/printmark.yaml --output guide.pdf
printmark --project docs/user_guide/printmark.yaml
```

The `--output` option is optional for a project that sets `output`, and `--output-dir` names the folder of that file
instead (see *Output Name and Output Folder* in *Project Files*). A project file that has the top-level key
`printmark` is a native project; any other YAML file is read as Pandoc defaults, see *Importing Pandoc Defaults Files*.

## Options That Choose Inputs and Output

| Option | Meaning |
| ---------------------------- | ----------------------------------------------------------------------------- |
| `<input.md>...` | Markdown files to compile, joined in the order given |
| `<project.yaml>` | A project file instead of Markdown files (a name that ends in `.yaml` or `.yml`) |
| `--project <file>` | The same, with an explicit option |
| `-o`, `--output <file>` | The PDF file, used as written; required unless the project sets `output` |
| `--output-dir <folder>` | The folder of the file that the project's `output` names; not with `-o` |
| `--theme <file>` | A theme file, applied after the theme files of the project; repeatable |
| `--pandoc-base <base>` | Where Pandoc paths start: `working` (default) or `defaults-file`; beats the file |

The path of `--output` is used literally, relative to the working folder: no fields are expanded, even if it contains
braces. When the value has field syntax such as `{docnumber}.pdf`, the tool says so with the warning `PM0054` (it still
writes the file with the braces in its name; strict mode does not make it an error, and `--severity PM0054=error` does):
name the file with `output` in the project, which is a template, and choose the folder with `--output-dir`. The `output`
key of a project is a template that is written relative to the project folder instead, see *Project Files*;
`--output-dir` puts that file in a folder of your choice, see *Output Name and Output Folder* in *Project Files*.
`--pandoc-base` applies to the input files, the metadata files, and the resource path of a Pandoc defaults file only (a
native project and Markdown files are not affected), see *Importing Pandoc Defaults Files*. One or more `--theme` files
turn a list of Markdown files into a project of one content part, so the theme layering applies to them as well. The
themes layer in the order given, and the last one wins key by key, see *Themes*. A `--theme` file is your choice, so
`--file-access` and `--allow-root` do not apply to it, and the fonts and images that it names are read from its own
folder only, see *Host Inputs and Content* in *Paths and File Access*. A theme file that cannot be read or is not valid
is an error, and a key that PrintMark does not know is a warning that names the file and the line (an error with
`--strict`).

`--output-dir` always names a file through a project, so it needs a project file whose `output` is set: for Markdown
files on the command line (which have no project) it is a usage error, and for a project without `output` it is an error
that names the missing `output`; use `--output <file.pdf>` instead in both cases. The folder must be a folder: a path
that is an existing file is an error (`--output-dir '...' must be a folder, but it is a file`), and nothing is written.

## Options That Set Document Values

These options set the document properties that a PDF reader shows, and they are the highest level of the metadata:

| Option | Meaning |
| ---------------------------- | ----------------------------------------------------------------------------- |
| `--title <text>` | Document title; default: the front matter title, else the first heading, else the file name |
| `--author <text>` | Document author |
| `--subject <text>` | Document subject |
| `--keywords <list>` | Comma-separated keywords; repeating the option adds more |
| `--language <tag>` | Language tag of the text, such as `en-US` or `de-DE`; default `en-US` |
| `--meta <key=value>` | Sets a metadata value; the key may be a path such as `author.0.name`; repeatable |

`--meta` splits at the first equals sign, so a value may contain one. A repeated key takes the last value. The option
works for plain Markdown files and for a project alike, and its values replace the front matter of the files and the
metadata of the project. The metadata keys that these options set are `title`, `author`, `subject`, `keywords`,
`language`, and the keys that `--meta` names, which are the same values that headers, footers, covers, and output names
print as fields. See *Metadata and Fields* for the order in which the levels of metadata override each other.

A number in the key is a list index. It sets an item of an existing list, appends an item when it equals the length of
the list (`--meta revisions.3.version=4.0` on three revisions), or creates the list when it is 0 and the key holds none.
Any other index is ignored with the warning `PM0037`, which names the path and the reason (a number on a map that
already has that key is just that map key); the options apply in the
order that you write them, so add an item before you set another field of it. See *Metadata and Fields* for the rules.

```bash
printmark printmark.yaml --meta version=2.1 --meta status=Released --author "Pat Writer"
```

`--meta` is also the way to give a custom property that the build computed:
`--meta custom-properties.values.Digest=sha256:9f2c5a` writes the fact `Digest` to the XMP metadata of the file and
beats a fact of the same name in the document, and `--meta custom-properties.info=true` also copies the facts to the
Info dictionary. See *Custom Properties* in *Metadata and Fields*. A fact that is not valid is the error `PM0059` with
the file and line of its key.

Without a title, the tool uses the `title` of the front matter of the files, then the text of the first level-1 heading,
then the name of the first input file without its
folder and extension (`docs/guide.md` gives `guide`), then `Untitled`.

## Options That Change the Look

| Option | Meaning |
| ---------------------------- | ----------------------------------------------------------------------------- |
| `--page-size <size>` | `letter` or `a4`; replaces the size of the `default` page template of every theme |
| `--justify` | Justifies the body text; overrides every theme |
| `--number-headings` | Numbers the headings 1, 1.1, 1.1.1, and so on; overrides the project and the theme |
| `--strict` | Makes unresolved links and loader warnings errors, see below |
| `--severity <CODE=level>` | Sets the level of one code (`info`, `warning`, `error`); beats `--strict` and the file |

The first three are the highest level of the theme precedence, above the project and its theme files, so a build can
always force them from the command line, and no project key or theme overrides them. Page templates other than
`default` inherit the size of `default` unless they set their own `size`. See *Themes* for the precedence.

`--strict`, `--severity`, and `--meta` work for plain Markdown files as well as for a project: you need neither a
project file nor a theme to use them.

### Strict Mode

With `--strict`, or `strict: true` in the project, these findings become errors, and a build with an error writes no PDF
file and exits with code 1:

- A link whose target cannot be followed (`PM0006`: a file outside the document without a `link-base-url`, an unsafe
  scheme, or an absolute path) and a link whose heading does not exist (`PM0028`), in plain Markdown files as well as in
  a project.
- An image that is not drawn and is written as its alternative text (`PM0002`): an image in a table cell, a heading, a
  caption, a line block, or a link, or with an empty or a remote address, so that a lost picture cannot be published by
  a strict build.
- A picture that was not found or cannot be read (`PM0024`, `PM0025`) and the image of a page layer, such as a cover
  logo, that cannot be used (`PM0019`), so that a figure that is replaced by a line such as `[Image: alt text]` cannot
  be published by a strict build.
- An option of a picture that does nothing (`PM0044`): an attribute that nothing reads, or one that the kind of picture
  does not use, so that a picture never differs silently from what was asked for.
- A character that no font has (`PM0035`), which is replaced by a question mark. A note about an installed font that
  was used (`PM0046`, with `--system-fonts`) is information and never fails a strict build.
- A TeX equation that is shown as its source instead of being drawn (`PM0045`).
- A weight or slant that a style of the theme asks for and that a font has no face of, so that the nearest face is drawn
  (`PM0052`), once for each family, weight, and slant, with the theme file, style, and key that asked. The text of
  pictures (SVG, diagrams, charts, math) is never reported; it is drawn with the nearest face as CSS defines.
- Text that does not fit the box of a layer and is cut, and a signer block that is taller than a
  page (`PM0022`).
- A diagram or chart that cannot be drawn and is shown as code instead (`PM0026`), for example a Vega-Lite chart whose
  data file the file access mode refuses.
- A file that an SVG or a picture links to and the file access mode refuses (`PM0024`).
- A diagram or an SVG picture that is drawn as pixels instead of vector graphics (`PM0038`), because a vector drawing
  was lost.
- The warnings found while a project or a theme is loaded: an unknown key (`PM0013`), a file pattern that matches no
  file (`PM0012`), a `--meta` list index that cannot be applied (`PM0037`),
  and the other loader warnings. The Pandoc keys that only steer Pandoc (`PM0014`) are notes and never fail a build.
- A finding of the PDF/A checker (`PM0034`).

A field that has no value (`PM0015`) is a note, and with `--strict` a warning, wherever it is read (a page header or
footer, a signatory row, a `pdf-title` template); it never fails a build. The one exception is the output file name of a
project: it decides where the file is written, so a field of it that has no value (and no default, as in
`{rev|draft}`) is an error with or without `--strict` (`PM0012`), the exit code is 1, and no file is written, so a file
that is already there is not replaced by a name such as `.pdf`. The other warnings that are found while
the pages are laid out stay warnings, because they depend on the content of the pages and not on the input: raw HTML
(`PM0003`, `PM0004`), and the like. Without the flag, the same findings are warnings, the exit code stays 0, and the PDF
file is written.

### Severity Overrides

`--severity CODE=level` sets the level of one diagnostic code, and it is repeatable. The level is `info`, `warning`, or
`error`, and the code and the level may be written in any letter case (`--severity pm0035=Warning`); a later option for
the same code wins. It beats `--strict` for the code it names, in both directions, and every other code follows
`--strict` as before:

```shell
# A missing glyph stays a warning in a strict build; every other strict finding still fails it
printmark guide.md --output guide.pdf --strict --severity PM0035=warning

# A broken word in a table fails the build, with or without --strict
printmark guide.md --output guide.pdf --severity PM0027=error
```

The `severity` key of a project file sets levels too, and `--severity` wins over it. The key is content, so it can only
raise a code, never lower one below the level that the code has, with or without `--strict` (`severity: {PM0006: info}`
leaves a broken link a warning, or an error with `--strict`, and the information `PM0057` says so), while
`--severity PM0006=info`, with or without `--strict`, is your own choice and works. The option works for plain
Markdown files as well as for a project. The exit code, the `Error:`, `Warning:`, or `Info:` prefix, and whether the PDF
file is written follow the final level. An error found while a project is loaded is never lowered; a warning of loading
that is raised to `error` makes the project have errors, so it is not compiled. A code that is not defined, a level
that is none of the three words, or a value without `=` is an `Error:` before any file is read. See *Diagnostics*.

## Options That Choose the PDF Variant

| Option | Meaning |
| ---------------------------- | ----------------------------------------------------------------------------- |
| `--pdfa <level>` | PDF/A-3 level: `a3a`, `a3b`, `a3u`, or `none`; overrides the project |
| `--attach-sources` | Embeds the Markdown sources in the PDF file as associated files; overrides the project |

Without `--pdfa`, the file follows the `pdfa` key of the project, and has no PDF/A identification when the project says
nothing. The values are not case-sensitive. See *PDF Output* and *Signatories, Revisions, and Attachments*.

## Options That Fix the Dates and the Identifier

| Option | Meaning |
| ---------------------------- | ----------------------------------------------------------------------------- |
| `--creation-date <date>` | The creation date of the PDF file; beats `SOURCE_DATE_EPOCH` |
| `--modification-date <date>` | The modification date; the creation date when not given |
| `--document-id <hex>` | First part of the file identifier: 32 hexadecimal digits; from the content when not given |

A date is `2026-03-01T12:00:00Z` (UTC), `2026-03-01T12:00:00+01:00` (with an offset, which is kept), or `2026-03-01`
(midnight UTC), to the whole second; any other form, including a time without an offset and a fraction of a second, is
an `Error:` before any file is read. The identifier is exactly 32 hexadecimal digits in either case. A modification date
needs no creation date. The options work for Markdown files and for a project alike; a project has no key for them,
because they belong to one build, not to the document. See *Reproducible Output*.

## Option That Uses Installed Fonts

| Option | Meaning |
| ---------------------------- | ----------------------------------------------------------------------------- |
| `--system-fonts` | Draws a character that no bundled or theme font has with a font installed on this machine |

The bundled fonts have no CJK ideographs, kana, Hangul, Thai, and some other scripts, so such a character is written as
a question mark and reported as `PM0035`; the message suggests naming a font in `typography.fallback-fonts` of the theme
(the file then is the same on every machine, see *Fallback Fonts* in *Themes*) and then `--system-fonts`. The option is
off by default, so a default build gives the same file on every machine. With it:

- Installed fonts are only the last resort. The bundled fonts and the fonts of the theme (also its fallback fonts)
  decide everything they have, so text that they cover is the same file with and without the option. An installed font
  draws only a character that nothing else has.
- Only a font whose license allows embedding in a PDF file is used, and the file embeds the characters it uses as a
  subset, so PDF/A stays valid. A font that forbids embedding, or that cannot be loaded, is skipped.
- Each installed font that was used is reported once as information (`PM0046`), with the family, the file name, and the
  characters it drew. `--strict` accepts it, because the choice of the option was yours. The document now depends on the
  machine that builds it: the same input on a machine without that font writes question marks and reports `PM0035`.
- A character that no installed font has stays `PM0035`, without the suggestion.
- The same machine gives the same fonts for the same input: of several installed fonts, the first family in alphabetical
  order that has the character wins, and in it the face that is closest in weight and slant to the text.
- Text is drawn character by character, without shaping or right-to-left reordering, so the option suits an occasional
  CJK ideograph, kana, or Hangul syllable in an example better than Arabic, Thai, or Indic text, whose letters change
  shape in context.
- It works for Markdown files and for a project alike. A project has no key for it, because the machine that builds the
  document is the business of whoever runs the build, as for `--strict`. The font folders of the operating system are
  read directly, not through the file scope, so `--file-access` and `--allow-root` do not apply to them.

## General Options

| Option | Meaning |
| ---------------------------- | ----------------------------------------------------------------------------- |
| `-v`, `--version` | Prints only the version and exits |
| `-?`, `-h`, `--help` | Prints the usage text |
| `--silent` | Suppresses console output; errors still set exit code 1 |
| `--log <file>` | Writes the output to a log file that appears at its path when the run ends; the console stays live |
| `--file-access <mode>` | How files named by documents are opened: `follow` (default), `within`, or `block` |
| `--allow-root <folder or file>` | A folder or file those files may be in; repeatable, implies `within` |
| `--validate` | Runs the self-tests |
| `--results <file>` | Writes the self-test results as `.trx` (TRX) or `.xml` (JUnit); `--result` also works |
| `--depth <#>` | First heading level of the self-test report, 1 to 6; default 1 |

`--file-access` and `--allow-root` are described in *Paths and File Access*, and their words and messages are those of
FileScope; the values `any`, `roots`, and `no-symlinks` of an earlier version, and both spellings of their combination
(`roots,no-symlinks` and `no-symlinks,roots`), are refused with the value to write instead (`block` for both comma
forms). They confine the content of a document and not the files that you chose for the run (`--theme`, `--project`,
`--output`, `--output-dir`, `--log`, and `--results`), and they do not change how diagrams are drawn (vector graphics in
every mode). With `within` or `block`, a shared project that a Pandoc defaults file names outside the working folder and
the folders of the files that you name is refused unless its folder is a root: run from the repository root or add
`--allow-root docs`, see *A Shared Project Outside the Working Folder* in *Paths and File Access*. The order of the
actions is fixed: `--version`, when all arguments are valid, prints only the version and skips everything else. Without
it, the tool prints its banner and then handles the first of `--help`, `--validate`, or the compilation.

## Messages and Diagnostics

Markdown or a project that PrintMark cannot use exactly as written is reported with the file, the line, and a stable
code. Warnings go to standard error and do not change the exit code. Notes are printed as `Info:` on standard output.
For example, a project with a misspelled key and a missing picture reports:

```text
Warning: printmark.yaml:4: PM0013: Unknown key 'themes' in the project file; it is ignored. Did you mean 'theme'?
Warning: guide.md:9: PM0024: The image 'logo.png' was not found (looked next to the Markdown file, in the resource
path, and as written).
Info: PM0033: PDF/A and attachments need a document date and none was given (use SOURCE_DATE_EPOCH or a 'date' in
the metadata); 1970-01-01 is recorded to keep the output reproducible.
Wrote guide.pdf (12 pages)
```

The chapter *Diagnostics* lists every code. A message that names no file has no `file:line:` part. An error prints a
line that starts with `Error:` and writes no PDF file:

```text
Error: Input file 'missing.md' was not found
```

Argument errors are found before `--silent` and `--log` take effect, so they are always printed and never logged. Other
errors, such as a missing input file, are hidden from the console by `--silent`, written to the log file by `--log`, and
still give exit code 1. The tool reports every missing input file in one run, not only the first.

## Exit Codes

| Exit code | Meaning |
| ---------- | ---------------------------------------------------------------------------------------- |
| `0` | The PDF file was written (warnings do not matter), or the version, help, or validation succeeded |
| `1` | An expected failure of any kind: a bad argument, a missing file, a project with errors, or a failed validation |

An unexpected internal failure, which the input did not cause, is printed as `Unexpected error:` and ends the process
with the failure code of the runtime, which is not `0` and not `1`: it is a defect of the tool, to be reported, and not
a mistake that you can correct.

## Reproducible Output

The same input files and options give the same file on one PrintMark version and .NET runtime, on any machine. Three
options fix what would otherwise vary, and the environment variable `SOURCE_DATE_EPOCH` is the older way to set the
creation date:

```bash
printmark guide.md --output guide.pdf --creation-date 2026-03-01T12:00:00Z --document-id 0123456789abcdef0123456789abcdef
SOURCE_DATE_EPOCH=1700000000 printmark guide.md --output guide.pdf
```

The variable, in whole seconds since 1970-01-01 UTC from 0 to 253402300799, sets the creation date of the PDF file, so
that a rebuild of a documentation set gives the same files. `--creation-date` beats it, but an invalid value of the
variable is still an error. Without either, or when the variable is empty, the file has no creation date, and the same
input always gives the same bytes on one .NET runtime. Any other value of the variable is an error. With PDF/A or
attachments, the date comes from `--creation-date`, else the variable, else the `date` metadata, else it is 1970-01-01
(`PM0033`). The guarantee across .NET runtimes, PrintMark versions, and fonts is in *PDF Output*, and the help topic
`project/determinism` says the same.

## Built-in Help

The `help` command prints help topics with worked examples:

```bash
printmark help
printmark help command-line
printmark help project/schema
printmark help errors/codes
printmark help --search "file access"
printmark help --all
printmark help --tag theme
printmark help theme/tables --examples
```

`help --all` lists every topic with its subtopics, `help --tag theme` lists the topics with a tag, and `--examples`
prints every example of a topic. When PrintMark is a local tool, write `dotnet printmark help ...`. An AI agent finds
the topic for a task with `--all`, `--tag`, or `--search`, as *Working with an AI Agent* in the *Introduction* shows.

The topics about the files that you write come from the PrintMark library and are `project`, `metadata`, `markdown`,
`navigation`, `theme`, `signatures`, `revisions`, `attachments`, `pdfa`, `errors`, `limits`, and `files`; most have
subtopics, such as `project/schema`, `markdown/tables`, and `errors/codes` (every diagnostic code). Where the tool
controls what a topic describes, the topic also prints the command line, such as `--project` or `--pdfa`. The topics
`getting-started`, `command-line`, and `self-validation` are about the tool itself. `help` is a command, not an option:
it must be the first argument, and `--silent` and `--log` do not apply to it. An unknown topic exits with code 1. The
help command accepts these options:

| Option | Meaning |
| ------------------------- | --------------------------------------------------------------------------------- |
| `--search <words>` | Finds the topics that match the words |
| `--tag <tag>` | Lists the topics with a tag |
| `--examples` | Prints the examples of a topic |
| `--example <name>` | Prints one example of a topic |
| `--json` | Prints any help answer as JSON |
| `--format <name>` | Chooses the output format: `text`, `markdown`, or `json` |
| `--width <n>` | Sets the line width of text output in columns, or `auto` |

## Self-Validation

Self-validation produces a report that demonstrates that PrintMark works on the machine where it runs, which is useful
in regulated industries where tool validation evidence is required:

```bash
printmark --validate
printmark --validate --results results.trx
```

The format of the results file is chosen by its extension: `.trx` for TRX (MSTest) format, or `.xml` for JUnit format.
The folder of the results file is created when it does not exist, and the file must not be a file that the run read (an
input file, a project or theme file) or the output file or the log file. A results path that cannot be written, such as
a folder, is an error with exit code 1 and leaves no partial file. Use `--depth <#>` to set the heading level of the
report (default `1`) when you embed it in a larger Markdown document. The report contains the tool version, machine
name, operating system version, .NET runtime version, time stamp, and the results of the tests. When a test fails, the
tool exits with code 1. Each test has a stable name:

- **`PrintMark_VersionDisplay`**: `--version` prints a valid version string.
- **`PrintMark_HelpDisplay`**: `--help` prints the usage and options.
- **`PrintMark_CompileSample`**: a built-in Markdown sample compiles into a PDF file that starts with the PDF
  signature, has at least one page, and raises no warning.
- **`PrintMark_DeterministicOutput`**: compiling the same sample twice gives identical bytes.

## Logging and Silent Mode

`--silent` suppresses console output. `--log <file>` writes the output to a log file and creates its folder when needed.
The log is written to a temporary file next to the log path while the run goes on, and it appears at its path, replacing
an older log in one step, when the run ends. So the console shows the output as it happens, but the log file does not
exist (or still holds the previous run) until the end: `tail -f` on the log path does not follow a run. A run that is
killed leaves the previous log and a temporary file named `.fs-` followed by twelve hexadecimal digits and `.tmp` beside
the log path; it holds every entry that was written, and you can delete it. The log file must not be a file that the run
read: an input file, the project file, a theme file (a file that a theme extends too), a metadata file, an attachment,
an include, a picture, the data of a diagram, a font, or a file that the project names. A path that the command line
names is refused with `Failed to open log file` before anything is created; any other file is found when the run ends:
the log is then not written, the file is left as it was, and the tool reports
`The log file '...' was not written because it is a file that the run read` and exits with code 1. When that is found
after the PDF file was written, which is the usual case for a file that the document reads, the message says which file
succeeded:
`The PDF file 'guide.pdf' was written, but the log file '...' was not written because it is a file that the run read; the log entries are on the console, so choose another --log path`.
The PDF is complete and kept and only the log was refused; the refused log is not kept in a temporary file, so take the
entries from the console, or run again with another `--log` path. A run with a project or a theme that ends before the
project is loaded (a usage error, a missing project) cannot know the files that the project names, so it does not
replace an existing file with its log. They combine:

```bash
printmark guide.md -o guide.pdf --silent --log artifacts/logs/printmark.log
```

## Use in a CI Pipeline

Install the tool as a local tool, and compile the documents as a build step. The step fails on an error, and the
warnings stay in the log. Add `--strict` to make a project with warnings fail the build, and `SOURCE_DATE_EPOCH` to make
the files reproducible:

```yaml
- name: Set up .NET
  uses: actions/setup-dotnet@v4
  with:
    dotnet-version: 10.x
- name: Restore the local .NET tools
  run: dotnet tool restore
- name: Compile the document
  run: dotnet tool run printmark docs/user_guide/printmark.yaml --output guide.pdf --strict
  env:
    SOURCE_DATE_EPOCH: "1700000000"
```

When every document names its PDF file from its own metadata, give the folder instead of the file, so that the pipeline
does not rebuild the name; see *Output Name and Output Folder* in *Project Files*:

```yaml
- name: Compile the document
  run: >
    dotnet tool run printmark docs/design/definition.yaml --meta version=$(BuildVersionSemantic)
    --file-access within --allow-root docs --strict --output-dir "$(Build.ArtifactStagingDirectory)"
```
