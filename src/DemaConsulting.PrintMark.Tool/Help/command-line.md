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
    description: Join files, in this order, into one A4 document.
    content: '{{tool}} intro.md usage.md --output manual.pdf --title "User Manual" --page-size a4 --number-headings'
  - name: reproducible
    kind: snippet
    language: shell
    save-as: reproducible.sh
    description: Fix the creation date for identical rebuilds (POSIX shell).
    content: 'SOURCE_DATE_EPOCH=1700000000 {{tool}} guide.md --output guide.pdf'
  - name: usage
    kind: command
    language: shell
    description: Print the short usage text.
    content: '{{tool}} --help'
    expect: "Run '{{tool}} help' for topics and examples."
  - name: silent-log
    kind: command
    language: shell
    description: Hide the output and log it to a file.
    content: '{{tool}} --silent --log output.log --version'
  - name: unknown-option
    kind: command
    language: shell
    description: An unknown argument is an error. Exits 1.
    content: '{{tool}} --silent --unknown'
    exit: 1
    expect: "Error: Unsupported argument '--unknown'"
---
Options start with `--` (or a single letter after `-`) and may be given in any order. An argument that
does not start with a dash is a Markdown input file, or a project file when it ends in `.yaml` or `.yml`. Give
Markdown files or one project file, not both.

**Compiling.**

| Option | Meaning |
| --- | --- |
| `<input.md>...` | One or more Markdown files, joined in the order given. |
| `<project.yaml>`, `--project <file>` | A project file (native, or Pandoc defaults) instead of Markdown files. |
| `-o`, `--output <file>` | The PDF file to write; required unless the project sets `output`. |
| `--title <text>` | The document title; default: the first level-1 heading, else the first file name. |
| `--author <text>`, `--subject <text>` | The document author and subject. |
| `--keywords <list>` | Comma-separated keywords; repeatable. |
| `--language <tag>` | The document language, such as `de-DE`; default `en-US`. |
| `--meta <key=value>` | Set a metadata value by path such as `author.0.name`. |
| `--strict` | Make the *Strict mode* findings errors. |
| `--theme <file>` | A theme file, layered after the project's themes and below its `overrides`; repeatable. |
| `--page-size <size>` | `letter` or `a4`; beats themes. |
| `--justify` | Justify the body text; beats themes. |
| `--number-headings` | Number the headings 1, 1.1, 1.1.1; beats the project and themes. |
| `--pdfa <level>` | PDF/A-3 level: `a3a`, `a3b`, `a3u`, `none`; beats the project. |
| `--attach-sources` | Embed the sources as associated files; beats the project. |
| `--system-fonts` | Use installed fonts for characters that no other font has. |
| `--pandoc-base <base>` | `working` or `defaults-file`: where Pandoc paths start. |

**Projects.** A native project (`printmark.yaml`, key `printmark: 1`) sets the metadata, themes, and parts of a
document. Any other YAML file is read as Pandoc defaults. Native paths are relative
to the project folder, Pandoc paths to the working folder. Metadata, lowest level first: front matter, metadata
files, the project `metadata`, then `--meta`, `--title`, `--author`. With `--theme`, `--strict`, or `--meta`,
Markdown files form a one-part project.

**General options.**

| Option | Meaning |
| --- | --- |
| `-v`, `--version` | Print only the version. |
| `-?`, `-h`, `--help` | Print the short usage text. |
| `--silent` | Hide console output. |
| `--log <file>` | Also write the output to a file; an existing log is replaced. |
| `--file-access <mode>` | Link handling of the content: `follow` (default), `within`, or `block`. |
| `--allow-root <folder>` | A folder that files may be in (repeatable; implies `within`). |
| `--validate` | Run the self-tests. |
| `--results <file>` | With `--validate`, also write the outcome as `.trx` or `.xml`. |
| `--result <file>` | The legacy alias of `--results`. |
| `--depth <n>` | With `--validate`, the heading level (1 to 6) of the report; default 1. |

**Strict mode.** `--strict` (or `strict: true` in a project) makes these errors: a link or anchor without a target
(`PM0006`, `PM0028`, `PM0043`); an image that is not drawn (`PM0002`), missing, or unreadable, in a figure or a page
layer (`PM0019`, `PM0024`, `PM0025`); a diagram that cannot be drawn (`PM0026`) or is drawn as pixels (`PM0038`); a
picture option that does nothing (`PM0044`); an equation shown as TeX source (`PM0045`); a character that no font has
(`PM0035`); a theme style with no font face (`PM0052`); clipped text or a signer block that does not fit
(`PM0022`); a cross-reference to nothing (`PM0039`, `PM0040`, `PM0041`); a Pandoc table that fits no form (`PM0050`);
a failed `include=` (`PM0053`);
every warning found while the project, its metadata, and its themes are loaded; and a PDF/A finding (`PM0034`). An error
exits 1 and writes no PDF file. `PM0015` (a field without a value) is never an error, except in the `output` file name:
an error also without `--strict`. Other warnings and raw HTML stay
warnings, and information stays information (`PM0046`); see [[errors/strict]].

**File access.** Links are followed by default; `--file-access` and `--allow-root` restrict them and the paths
that the content may use, see [[files]]. The theme, project, output, log, and results files are not confined;
the last three never replace an input, a theme, or each other.

**Diagnostics.** Markdown that the tool cannot render becomes readable text and a `Warning: file:line: PM0003: message`
on stderr; an `Error:` line (a missing input file) exits 1.

**Reproducible output.** The environment variable `SOURCE_DATE_EPOCH`, whole seconds since 1970-01-01 UTC from 0 to
253402300799, sets the creation date of the PDF file. Without it (or when empty) the file has no date, so the same
input, options, and .NET runtime give the same file. Any other value is an error.

**Order and errors.** `--version` alone prints only the version; otherwise the tool prints a banner and handles the
first of `--help`, `--validate`, or the compilation. An unknown argument or an option without its value is an
`Error: ...` printed before `--silent` and `--log` take effect.

**Exit codes.** 0 means success; 1 means failure of any kind.

**Help.** `help` is a command and must be the first argument; an unknown topic exits 1.
