# Command-Line Reference

The `printmark` tool compiles Markdown files, or a project, into one PDF file. This chapter lists every option, the
messages that the tool prints, and its exit codes. The built-in help (`printmark help`) carries the same information
for people and for AI agents that have only the installed tool.

## Synopsis

```text
printmark <input.md>... --output <file.pdf> [options]
printmark <project.yaml> [--output <file.pdf>] [options]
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
leaves an existing output file as it was and leaves no partial file behind. The tool never replaces an input file: an
output path that names one of the input files is an error, also when the two paths differ only in case, or reach the
same file through a link.

To compile a project instead, name its project file. The project lists its own files, so Markdown files cannot be
listed next to it, and only one project file can be given:

```bash
printmark docs/user_guide/printmark.yaml --output guide.pdf
printmark --project docs/user_guide/printmark.yaml
```

The `--output` option is optional for a project that sets `output`. A project file that has the top-level key
`printmark` is a native project; any other YAML file is read as Pandoc defaults, see *Importing Pandoc Defaults Files*.

## Options That Choose Inputs and Output

| Option | Meaning |
| ---------------------------- | ----------------------------------------------------------------------------- |
| `<input.md>...` | Markdown files to compile, joined in the order given |
| `<project.yaml>` | A project file instead of Markdown files (a name that ends in `.yaml` or `.yml`) |
| `--project <file>` | The same, with an explicit option |
| `-o`, `--output <file>` | The PDF file to write; required unless the project sets `output` |
| `--theme <file>` | A theme file, applied after the theme files of the project; repeatable |

The path of `--output` is used literally, relative to the working folder: no fields are expanded, even if it contains
braces. The `output` key of a project is a template that is written relative to the project folder instead, see
*Project Files*. One or more `--theme` files turn a list of Markdown files into a project of one content part, so the
theme layering applies to them as well.

## Options That Set Document Values

These options set the document properties that a PDF reader shows, and they are the highest level of the metadata:

| Option | Meaning |
| ---------------------------- | ----------------------------------------------------------------------------- |
| `--title <text>` | Document title; default: the first level-1 heading, else the first file name |
| `--author <text>` | Document author |
| `--subject <text>` | Document subject |
| `--keywords <list>` | Comma-separated keywords; repeating the option adds more |
| `--language <tag>` | Language tag of the text, such as `en-US` or `de-DE`; default `en-US` |
| `--meta <key=value>` | Sets a metadata value; the key may be a path such as `author.0.name`; repeatable |

`--meta` splits at the first equals sign, so a value may contain one. A repeated key takes the last value. The metadata
keys that these options set are `title`, `author`, `subject`, `keywords`, `language`, and the keys that `--meta` names,
which are the same values that headers, footers, covers, and output names print as fields. See *Metadata and Fields*
for the order in which the levels of metadata override each other.

```bash
printmark printmark.yaml --meta version=2.1 --meta status=Released --author "Pat Writer"
```

Without a title, the tool uses the text of the first level-1 heading, then the name of the first input file without its
folder and extension (`docs/guide.md` gives `guide`), then `Untitled`.

## Options That Change the Look

| Option | Meaning |
| ---------------------------- | ----------------------------------------------------------------------------- |
| `--page-size <size>` | `letter` or `a4`; replaces the size of the `default` page template of every theme |
| `--justify` | Justifies the body text; overrides every theme |
| `--number-headings` | Numbers the headings 1, 1.1, 1.1.1, and so on; overrides the project and the theme |
| `--strict` | Treats the warnings of a project as errors, see below |

The first three are the highest level of the theme precedence, above the project and its theme files, so a build can
always force them from the command line, and no project key or theme overrides them. Page templates other than
`default` inherit the size of `default` unless they set their own `size`. See *Themes* for the precedence.

`--strict` and `--meta` take effect when a project file or at least one `--theme` file is given. When the tool compiles
plain Markdown files with neither, it ignores them without a message.

### Strict Mode

With `--strict`, or `strict: true` in the project, the problems found while the project is loaded and its files are
read become errors: unknown keys (`PM0013`), the Pandoc `template` key (`PM0014`), file patterns
that match nothing (`PM0012`), and the other loader warnings. A link whose heading does not exist (`PM0028`) becomes an
error, and so does a finding of the PDF/A checker (`PM0034`). A field that has no value (`PM0015`) is a warning instead
of a note. Warnings that are found while the pages are laid out, such as a missing image (`PM0024`), stay warnings.
A build with an error writes no PDF file.

## Options That Choose the PDF Variant

| Option | Meaning |
| ---------------------------- | ----------------------------------------------------------------------------- |
| `--pdfa <level>` | PDF/A-3 level: `a3a`, `a3b`, `a3u`, or `none`; overrides the project |
| `--attach-sources` | Embeds the Markdown sources in the PDF file as associated files; overrides the project |

Without `--pdfa`, the file follows the `pdfa` key of the project, and has no PDF/A identification when the project says
nothing. The values are not case-sensitive. See *PDF Output* and *Signatories, Revisions, and Attachments*.

## General Options

| Option | Meaning |
| ---------------------------- | ----------------------------------------------------------------------------- |
| `-v`, `--version` | Prints only the version and exits |
| `-?`, `-h`, `--help` | Prints the usage text |
| `--silent` | Suppresses console output; errors still set exit code 1 |
| `--log <file>` | Writes the output to a log file; an existing log file is replaced |
| `--file-access <mode>` | How links are treated: `follow` (default), `within`, or `block` |
| `--allow-root <folder>` | A folder that files may be in; repeatable, implies `within` |
| `--validate` | Runs the self-tests |
| `--results <file>` | Writes the self-test results as `.trx` (TRX) or `.xml` (JUnit); `--result` also works |
| `--depth <#>` | First heading level of the self-test report, 1 to 6; default 1 |

`--file-access` and `--allow-root` are described in *Paths and File Access*. The order of the actions is fixed:
`--version`, when all arguments are valid, prints only the version and skips everything else. Without it, the tool
prints its banner and then handles the first of `--help`, `--validate`, or the compilation.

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
| `1` | An error of any kind: a bad argument, a missing file, a project with errors, or a failed validation |

An unexpected internal failure is printed as `Unexpected error:` and ends the process with the failure code of the
runtime, which is not `0`.

## Reproducible Output

The environment variable `SOURCE_DATE_EPOCH`, in whole seconds since 1970-01-01 UTC from 0 to 253402300799, sets the
creation date of the PDF file, so that a rebuild of a documentation set gives the same files:

```bash
SOURCE_DATE_EPOCH=1700000000 printmark guide.md --output guide.pdf
```

Without the variable, or when it is empty, the file has no creation date, and the same input always gives the same
bytes on one .NET runtime. Any other value is an error. With PDF/A or attachments, the date comes from the
variable, else from the `date` metadata, else it is 1970-01-01 (`PM0033`). See *PDF Output*.

## Built-in Help

The `help` command prints help topics with worked examples:

```bash
printmark help
printmark help command-line
printmark help --search "file access"
```

The topics are `getting-started`, `command-line`, and `self-validation`. `help` is a command, not an option: it must be
the first argument, and `--silent` and `--log` do not apply to it. An unknown topic exits with code 1. The help command
accepts these options:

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
The folder of the results file is created when it does not exist, and the file must not be an input file, the output
file, or the log file. Use `--depth <#>` to set the heading level of the report (default `1`) when you embed it in a
larger Markdown document. The report contains the tool version, machine name, operating system version, .NET runtime
version, time stamp, and the results of the tests. When a test fails, the tool exits with code 1. Each test has a
stable name:

- **`PrintMark_VersionDisplay`**: `--version` prints a valid version string.
- **`PrintMark_HelpDisplay`**: `--help` prints the usage and options.
- **`PrintMark_CompileSample`**: a built-in Markdown sample compiles into a PDF file that starts with the PDF
  signature, has at least one page, and raises no warning.
- **`PrintMark_DeterministicOutput`**: compiling the same sample twice gives identical bytes.

## Logging and Silent Mode

`--silent` suppresses console output. `--log <file>` writes the output to a log file and creates its folder when needed.
The log file must not be one of the input files or the output file: the tool then reports an error and exits with code 1
before it opens the log file, so no file is replaced. They combine:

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
  run: dotnet printmark docs/user_guide/printmark.yaml --output guide.pdf --strict
  env:
    SOURCE_DATE_EPOCH: "1700000000"
```
