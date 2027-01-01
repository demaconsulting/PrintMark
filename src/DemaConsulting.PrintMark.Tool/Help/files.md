---
extends: files
examples:
  - name: allow-root
    kind: command
    language: shell
    description: Compile the project of this card and allow files only below the working folder; this implies within.
    content: '{{tool}} --project printmark.yaml --allow-root . --output site-visit.pdf'
    expect: 'Wrote'
  - name: block-links
    kind: command
    language: shell
    description: Refuse every link on the way to a file, so that only real paths below the working folder are read.
    content: '{{tool}} --project printmark.yaml --file-access block --output site-visit.pdf'
    expect: 'Wrote'
---

## Command line

`--file-access follow` (the default), `within`, and `block` choose the link mode: `within` follows a link only when
its target is inside an allowed root, and `block` refuses every link. `--allow-root <folder or file>` names a root
(repeatable; alone it implies `within`); a file root allows that file only,
read-only. Without a root the roots are the working folder and the folder of the project file and of each Markdown
input. A refused path is an `Error:`. The theme, project, output, `--output-dir`, log, and
results files are not confined and never replace a file the run read, or each other.
