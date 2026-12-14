---
title: Command-line options
summary: Every option, the diagnostics the tool prints, and how a run proceeds.
aliases:
  - options
  - flags
tags:
  - reference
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
    description: Give the PDF file a fixed creation date, so that a rebuild gives the same bytes (POSIX shell).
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
does not start with a dash is a Markdown input file, or a project file when it ends in `.yaml` or `.yml`.

**Compiling.**

| Option | Meaning |
| --- | --- |
| `<input.md>...` | One or more Markdown files, joined in the order given. |
| `<project.yaml>` | A project file instead of Markdown files. |
| `--project <file>` | The same. |
| `-o`, `--output <file>` | The PDF file to write; its folder is created. Required unless the project sets `output`. |
| `--title <text>` | The document title. Default: the first level-1 heading, else the first file name. |
| `--author <text>` | The document author. |
| `--subject <text>` | The document subject. |
| `--keywords <list>` | Comma-separated keywords. Repeating the option adds more. |
| `--language <tag>` | The document language, such as `de-DE`. Default `en-US`. |
| `--meta <key=value>` | Set a metadata value; the key may be a path such as `author.0.name`. |
| `--strict` | Treat the warnings of a project as errors. |
| `--theme <file>` | A theme file, layered after the project's. |
| `--page-size <size>` | `letter` or `a4`; beats any theme. |
| `--justify` | Justify the body text. |
| `--number-headings` | Number the headings 1, 1.1, 1.1.1, and so on. |
| `--pdfa <level>` | Identify the file as PDF/A-3: `a3a`, `a3b`, `a3u`, or `none`; beats the project. |
| `--attach-sources` | Embed the Markdown sources in the PDF as associated files; beats the project. |

**Projects.** A native project (`printmark.yaml`, key `printmark: 1`) lists its own files; any other YAML
file is read as Pandoc defaults, and keys PrintMark cannot use are reported (`PM0014`, `PM0017`). Native paths are
relative to the project folder, Pandoc paths to the working folder. Metadata, lowest level first: front matter of
the input files, metadata files, the project `metadata`, then `--meta`, `--title`, `--author`.

The command that [[#compile]] prints writes one file, and the one that [[#many]] prints sets several
options. The PDF file is written only when the compilation has no error, and replaces an existing output file
only then. It never replaces an input file.

**General options.**

| Option | Meaning |
| --- | --- |
| `-v`, `--version` | Print only the version. |
| `-?`, `-h`, `--help` | Print the short usage text. |
| `--silent` | Hide console output. Errors still set exit code 1. |
| `--log <file>` | Also write the output to a file. A missing folder is created; an existing log is replaced. |
| `--file-access <mode>` | How links are treated: `follow` (default), `within`, or `block`. See below. |
| `--allow-root <folder>` | A folder that files may be in (repeatable; implies `within`). See below. |
| `--validate` | Run the self-tests; see [[self-validation]]. |
| `--results <file>` | Write the self-test results as `.trx` or `.xml`. `--result` also works. |
| `--depth <n>` | First heading level of the self-test report, 1 to 6; default 1. |

**File access.** By default the tool follows links, as it always did. `--file-access within` follows a link only when
its target is inside an allowed root, and `block` refuses every link; both require every path (the Markdown files, the
PDF file, the log, and the results file) to be inside a root. `--allow-root` names a root, can be repeated, and alone
implies `within`; without it, the only root is the working folder. A refused path is an `Error:` and nothing is written,
and a mistake in these options is reported before any input is read. Whatever the mode, the output, the log, and the
results file never replace an input.

**Diagnostics.** Markdown that the tool cannot render (tables, images, HTML, footnotes, links to other
files) is replaced by readable text and reported as `Warning: file:line: PM0001: message` on stderr. A warning
does not change the exit code. Notes are printed as `Info:` on stdout. An `Error:` line, such as a missing
input file, an unusable option value, or a bad `SOURCE_DATE_EPOCH`, exits 1 and writes no PDF file.

**Reproducible output.** The environment variable `SOURCE_DATE_EPOCH`, whole seconds since 1970-01-01 UTC from
0 to 253402300799, sets the creation date of the PDF file, as [[#reproducible]] shows. Without it (or when it is
empty) the file has no date, so the same input always gives the same file on one .NET runtime. Any other value is
an error.

**Order.** `--version`, when all arguments are valid, prints only the version and skips everything else.
Without it, the tool prints a banner, then handles the first of `--help`, `--validate`, or the compilation.
The command that [[#silent-log]] prints writes the version to the log file only.

**Exit codes.** 0 means success; 1 means failure, for every kind of failure.

**Errors.** An unknown argument, or an option without its value, prints `Error: ...` and exits 1
([[#unknown-option]]). These errors are found before `--silent` and `--log` take effect, so they are always
printed and never logged. Other errors, such as a missing input file, follow `--silent` and `--log`,
and also exit 1.

**Help.** `help` is a command, not an option, and must be the first argument. `--silent` and `--log` do not
apply to it, and an unknown topic exits 1 like any other failure.
