---
title: Code blocks
summary: Fenced code, the languages that are highlighted, and the options of a fence.
tags:
  - authoring
  - markdown
see-also:
  - markdown
  - markdown/references
  - errors/codes
examples:
  - name: listing
    kind: source
    language: markdown
    save-as: listing.markdown
    description: A highlighted listing with line numbers, a highlighted range, and a caption, and a plain fence.
    content: |
      # Listing

      ```csharp {line-numbers start=10 highlight="2,4-5" caption="A listing"}
      var a = 1;
      var b = a + 1;
      // a comment
      var c = b * 2;
      return c;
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
| JSON | `json`, `jsonc` |
| YAML | `yaml`, `yml` |
| XML | `xml`, `csproj`, `props`, `targets`, `xaml`, `html`, `xhtml`, `svg`, `slnx` |

Any other language, or none, is shown as plain text, and that is not reported. Tabs expand to 4-column stops and
trailing blank lines are dropped. The document [[#listing]] shows the options below.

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

## Styling and diagnostics

The theme styles the block (`code`: font, size, background, padding, token colors) and inline code (`inline-code`).
`PM0031` (warning): a block with `wrap=false` is still too wide at the smallest size, so its long lines wrap.
Shorten the lines or leave out `wrap=false`.
