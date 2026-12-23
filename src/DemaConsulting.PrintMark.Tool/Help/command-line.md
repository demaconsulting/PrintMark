---
title: Command-line options
summary: Every option, the diagnostics the tool prints, and how a run proceeds.
aliases:
  - options
  - flags
tags:
  - hosting
  - file-access
order: 2
see-also:
  - getting-started
  - self-validation
examples:
  - name: compile
    kind: command
    language: shell
    description: Compile one Markdown file into a PDF file.
    content: '{{tool}} guide.md --output guide.pdf'
  - name: many
    kind: command
    language: shell
    description: Join several files, in this order, into one A4 document with a title and numbered headings.
    content: '{{tool}} intro.md usage.md --output manual.pdf --title "User Manual" --page-size a4 --number-headings'
  - name: reproducible
    kind: snippet
    language: shell
    save-as: reproducible.sh
    description: Fix the creation date, so that a rebuild gives the same bytes (POSIX shell).
    content: 'SOURCE_DATE_EPOCH=1700000000 {{tool}} guide.md --output guide.pdf'
  - name: usage
    kind: command
    language: shell
    description: Print the short usage text. It ends with a pointer to this help.
    content: '{{tool}} --help'
    expect: "Run '{{tool}} help' for topics and examples."
  - name: silent-log
    kind: command
    language: shell
    description: Hide the console output and keep it in a log file.
    content: '{{tool}} --silent --log output.log --version'
  - name: unknown-option
    kind: command
    language: shell
    description: An unknown argument is an error, printed even with --silent. Exits 1.
    content: '{{tool}} --silent --unknown'
    exit: 1
    expect: "Error: Unsupported argument '--unknown'"
---
Options start with `--` (or a single letter after `-`) and may be given in any order. An argument that
does not start with a dash is a Markdown input file, or a project file when it ends in `.yaml` or `.yml`. Give
Markdown files or exactly one project file, not both.

**Compiling.**

| Option | Meaning |
| --- | --- |
| `<input.md>...` | One or more Markdown files, joined in the order given. |
| `<project.yaml>`, `--project <file>` | A project file (native, or Pandoc defaults) instead of Markdown files. |
| `-o`, `--output <file>` | The PDF file to write (its folder is created); required unless the project sets `output`. |
| `--title <text>` | The document title. Default: the first level-1 heading, else the first file name. |
| `--author <text>`, `--subject <text>` | The document author and subject. |
| `--keywords <list>` | Comma-separated keywords; repeatable. |
| `--language <tag>` | The document language, such as `de-DE`; default `en-US`. |
| `--meta <key=value>` | Set a metadata value by path such as `author.0.name`; an index may add a list item. |
| `--strict` | Make the findings listed under *Strict mode* errors. |
| `--theme <file>` | A theme file, layered after the project's themes and below its `overrides`; repeatable. |
| `--page-size <size>` | `letter` or `a4`; beats themes. |
| `--justify` | Justify the body text; beats themes. |
| `--number-headings` | Number the headings 1, 1.1, 1.1.1, and so on; beats the project and themes. |
| `--pdfa <level>` | PDF/A-3 level: `a3a`, `a3b`, `a3u`, `none`; beats the project. |
| `--attach-sources` | Embed the Markdown sources as associated files; beats the project. |

**Projects.** A native project (`printmark.yaml`, key `printmark: 1`) sets the metadata, themes, and parts of a
document, as [[getting-started]] shows. Any other YAML file is read as Pandoc defaults; keys PrintMark cannot use
are reported (`PM0014`, `PM0017`). Native paths are relative to the project folder, Pandoc paths to the working
folder. Metadata, lowest level first: front matter, metadata files, the project `metadata`, then `--meta`, `--title`,
`--author`. With `--theme`, `--strict`, or `--meta`, Markdown files form a one-part project.

**General options.**

| Option | Meaning |
| --- | --- |
| `-v`, `--version` | Print only the version. |
| `-?`, `-h`, `--help` | Print the short usage text. |
| `--silent` | Hide console output. Errors still set exit code 1. |
| `--log <file>` | Also write the output to a file; an existing log is replaced. |
| `--file-access <mode>` | Link handling: `follow` (default), `within`, or `block`; see *File access*. |
| `--allow-root <folder>` | A folder that files may be in (repeatable; implies `within`); see *File access*. |
| `--validate` | Run the self-tests; see [[self-validation]]. |
| `--results <file>` | With `--validate`, also write the outcome as `.trx` or `.xml`. |
| `--result <file>` | The legacy alias of `--results`. |
| `--depth <n>` | With `--validate`, the heading level (1 to 6) of the report; default 1. |

**Strict mode.** `--strict` (or `strict: true` in a project) makes these findings errors: a link or anchor without a
target, a missing or unreadable image (a figure or a page layer), a broken cross-reference, every warning found while
the project, its metadata, and its themes are loaded (such as an unknown key), a field without a value in the `output`
file name, and a PDF/A finding. An error exits 1 and writes no PDF file. Other layout warnings (such as a character the
fonts lack) stay warnings.

**File access.** Links are followed by default; `--file-access` and `--allow-root` restrict them and the paths that may
be used, as [[files]] explains. A refused path is an `Error:` and nothing is written. The output, the log, and the
results file never replace an input, a project, a theme, or each other.

**Diagnostics.** Markdown that the tool cannot render (HTML, an image inside running text) is replaced by
readable text and reported as `Warning: file:line: PM0003: message` on stderr; other problems have their own `PM`
codes. A warning does not change the exit code. An `Error:` line, such as a
missing input file or an invalid project, exits 1 and writes no PDF file.

**Reproducible output.** The environment variable `SOURCE_DATE_EPOCH`, whole seconds since 1970-01-01 UTC from 0 to
253402300799, sets the creation date of the PDF file, as [[#reproducible]] shows. Without it (or when empty) the file
has no date, so the same input, options, and .NET runtime give the same file. Any other value is an error.

**Order and errors.** With valid arguments, `--version` prints only the version; otherwise the tool prints a banner and
handles the first of `--help`, `--validate`, or the compilation. An unknown argument or an option without its value
prints `Error: ...` ([[#unknown-option]]) before `--silent` and `--log` take effect, so it is always printed and never
logged.

**Exit codes.** 0 means success; 1 means failure, for every kind of failure.

**Help.** `help` is a command, not an option, and must be the first argument; an unknown topic exits 1.
