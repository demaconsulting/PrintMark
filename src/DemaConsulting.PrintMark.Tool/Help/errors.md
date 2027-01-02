---
extends: errors
examples:
  - name: compile
    kind: command
    language: shell
    description: Compile the strict project of this card; a clean document exits 0.
    content: '{{tool}} --project printmark.yaml --output release.pdf'
    expect: 'Wrote'
  - name: missing-project
    kind: command
    language: shell
    description: A project file that does not exist is an error. It exits 1.
    content: '{{tool}} --project absent.yaml'
    exit: 1
    expect: "Error: Project file 'absent.yaml' was not found"
---

## Command line

The tool prints every diagnostic as `Severity: file:line: code: message`: warnings to standard error, `Info:` notes to
standard output. A warning keeps the exit code 0. An `Error:` exits 1 and writes no PDF file. `--strict` turns on strict
mode for any project; see [[errors/strict]]. `--severity CODE=level` sets one code: [[errors/severity]]. `--silent`
hides the output, not the exit code. `PM0035` for a character of a script that installed fonts cover (CJK, Thai, ...)
suggests `--system-fonts`, see [[command-line]].
