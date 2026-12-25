---
title: Limits
summary: The hard limits of the compiler and the diagnostic that each one raises.
tags:
  - limits
see-also:
  - errors/codes
  - project/schema
  - theme
  - markdown/figures
---
These limits are fixed in the code. The numbers on this page are read from the code, so they are the numbers in force.

## Files and structure

| Limit | Value | What happens |
| --- | --- | --- |
| YAML file size | {{yamlMaxChars}} characters | `PM0012` error: the file is larger than the limit. |
| YAML nesting depth | {{yamlMaxDepth}} levels | `PM0012` error: the nesting is deeper than the limit. |
| YAML nodes | {{yamlMaxNodes}} | `PM0012` error: the file has more nodes than the limit. |
| Theme `extends` chain | {{maxExtendsDepth}} themes | `PM0020` error: the theme extends too deep or in a cycle. |
| Markdown nesting | {{nestingDepth}} levels | `PM0007` warning: the deeper content is dropped. |
| Signatory rows | {{maxSignatoryRows}} | A theme error: 1 to {{maxSignatoryRows}} row templates are allowed. |

There is no limit on the number of parts, files, or attachments, and none on the size of an attachment.

## Pictures and code

| Limit | Value | What happens |
| --- | --- | --- |
| Raster image | {{maxRasterPixels}} pixels | `PM0025` warning: the file is not used. |
| Resource read by a resolver | 16 MiB (default) | `PM0024` warning: the file is refused, with the reason. |
| Vector picture | {{maxVectorOperations}} operations | `PM0038` warning: more are drawn as pixels. |
| Picture drawn as pixels | {{maxVectorPixels}} pixels | The width is reduced to stay within the limit. |
| Code with `wrap=false` | {{codeMinSize}} points | `PM0031` warning: the lines wrap when still too wide. |
| Table of contents passes | {{maxTocPasses}} | `PM0029` warning: the last pass is printed. |
| Roman page numbers | up to {{maxRoman}} | Higher numbers are printed as digits. |

A filter on an element of an SVG is drawn as pixels for that element alone: at most {{maxFilteredElements}} such
elements for a picture and {{maxElementPixels}} pixels for each (the resolution is lowered to fit). More than that, or
an element that would get less than one pixel for four units, draws the whole picture as pixels (`PM0038` warning).

## Ranges of keys

- `heading-numbers.depth`, `toc.depth`, and the `depth` of a contents part: 1 to 6.
- `page-runs` `start`: 1 to 100000.
- Page template `size`: width and height of 20 to 5000 points. Margins must leave at least 36 points of content;
  otherwise they revert to 72 points.
- Code `font-size`: 3 to 72 (a value outside the range is ignored).
- Typography `widows` and `orphans`: 1 to 10.

A value outside its range is a `PM0012` error that names the key and the range, except where noted above.
