---
extends: errors/severity
examples:
  - name: unknown-code
    kind: command
    language: shell
    description: A code that no release defines is an error before any file is read. It exits 1.
    content: '{{tool}} --severity PM9999=info'
    exit: 1
    expect: "Error: Unknown diagnostic code 'PM9999'; see help errors/codes"
---

## Command line

`--severity CODE=level` sets one code; the level is `info`, `warning`, or `error` in any letter case, and the option
repeats (the last entry for a code wins). `--strict --severity PM0035=warning` keeps a missing glyph a warning, and
`--severity PM0027=error` fails on a broken word; a code that is not named follows `--strict`. The option is the host's
choice: it beats the `severity` key of a project file and may lower a code, also what `--strict` raised
(`--strict --severity PM0006=info`). The key cannot: a project file can only raise a code, never lower it below the
level it has, with or without `--strict`, and it gets the note `PM0057` for trying. An error exits 1 and writes no PDF
file. An undefined code, a level that is none of the three words, or a value without `=` is an `Error:`. With Markdown
files and no project, the option applies to that run; a project file takes it as the overrides of its load and
compilation.
