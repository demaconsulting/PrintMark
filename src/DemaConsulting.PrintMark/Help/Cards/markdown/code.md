---
title: Code blocks
summary: Fenced code, the languages that are highlighted, and the options of a fence.
tags:
  - authoring
  - markdown
see-also:
  - markdown
  - markdown/references
  - project/typed-files
  - errors/codes
examples:
  - name: listing
    kind: source
    language: markdown
    save-as: listing.markdown
    description: A highlighted listing with line numbers, a highlighted range, and a caption, a bash fence, a TOML fence, and a plain fence.
    content: |
      # Listing

      ```csharp {line-numbers start=10 highlight="2,4-5" caption="A listing"}
      var a = 1;
      var b = a + 1;
      // a comment
      var c = b * 2;
      return c;
      ```

      ```bash
      set -e
      echo "hello $USER" # greet
      ```

      ```toml
      [server]
      port = 8080
      name = "demo"
      ```

      ```text
      Any other language is shown as plain text.
      ```
---
A fenced block starts with three backticks or tildes. The first word after the fence is the language, and the Pandoc
form `{.cs ...}` works too. These languages are highlighted, with case ignored:

| Language | Names |
| --- | --- |
| C# | `csharp`, `cs`, `c#` |
| PowerShell | `powershell`, `ps1`, `pwsh`, `ps` |
| JSON, JSON Lines | `json`, `jsonc`, `jsonl`, `ndjson`, `jsonlines` |
| YAML | `yaml`, `yml` |
| XML | `xml`, `csproj`, `props`, `targets`, `xaml`, `html`, `xhtml`, `svg`, `slnx` |
| Shell | `bash`, `sh`, `zsh`, `shell`, `ksh`, `shellscript` |
| TOML | `toml` |
| INI | `ini`, `cfg`, `properties`, `editorconfig` |
| Markdown | `markdown`, `md`, `mdown`, `commonmark`, `gfm` |
| Python | `python`, `py`, `python3`, `py3` |
| JavaScript | `javascript`, `js`, `jsx`, `mjs`, `cjs`, `node` |
| TypeScript | `typescript`, `ts`, `tsx`, `mts`, `cts` |
| SQL | `sql`, `tsql`, `mysql`, `pgsql`, `postgresql`, `plsql`, `sqlite` |
| C | `c`, `h` |
| C++ | `cpp`, `c++`, `cc`, `cxx`, `hpp`, `hh`, `hxx`, `cplusplus` |
| VHDL | `vhdl`, `vhd` |
| Dockerfile | `dockerfile`, `docker`, `containerfile` |
| diff | `diff`, `patch`, `udiff` |
| Groovy | `groovy`, `gradle`, `jenkinsfile` |
| nginx | `nginx`, `nginxconf` |

Fenced code inside a `markdown` fence is colored by its own language, and every language uses the token colors of the
theme, so no language needs a theme key of its own. A console session (`console`, `shell-session`, `terminal`),
text (`text`, `txt`, `plain`, `output`, `log`), any other language, or none is shown as plain text, and that is not
reported. Tabs expand to 4-column stops and trailing blank lines are dropped. The document
[[#listing]] shows the options below.

## Options of a fence

Options follow the language word, inside braces or not:

- `font-size=9` (also `fontsize`, `size`): 3 to 72, else ignored.
- `line-numbers` (also `numbers`, `.numberlines`, `numberlines`): numbers the lines. `start=10` (also `startfrom`,
  `first-line`, `line-start`) gives the first number and turns the numbers on.
- `highlight="2,4-5"` (also `hl_lines`, `hl-lines`, `highlight-lines`): marks lines and ranges, separated by commas,
  spaces, or semicolons.
- `wrap=false` (or `nowrap`): keeps long lines on one line by shrinking the text, down to {{codeMinSize}} points.
- `caption="..."`: numbers the block as "Listing 1: ..." and lists it with the other captions. Add `#lst:name` to the
  attributes to refer to it with `@lst:name`, see [[markdown/references]].

A bare word switches an option on; `=false`, `=no`, `=off`, and `=0` switch it off.

## Including a file

`include="path"` shows a file in the fence; write it with the other options after the opening backticks, such as
`cs {include="src/Parser.cs" lines="10-40,55" caption="Parse"}`. The
path starts at the folder of the Markdown file and is read through the file scope. The fence must have no body (a body
is ignored and reported), the file is never parsed (no recursion, even for a Markdown file), and without a language
word the extension of the file chooses it. `lines` takes one-based ranges; a bad one shows the whole file, and one that
runs past the end is cut there. A missing or refused file leaves the block out. Each of these is `PM0053`, and a file
that is not valid UTF-8 text is `PM0055` at the fence and names the file, and the
other options of a fence apply, `start` and `highlight` counting the lines that are shown. A part of a project can list
a whole file too, see [[project/typed-files]].

## Styling and diagnostics

The theme styles the block (`code`: font, size, background, padding, token colors) and inline code (`inline-code`).
`PM0031` (warning): a block with `wrap=false` is still too wide at the smallest size, so its long lines wrap.
Shorten the lines or leave out `wrap=false`.
