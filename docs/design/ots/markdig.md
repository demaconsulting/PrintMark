## Markdig

### Purpose

Markdig is the Markdown parser that PrintMark ships and uses to read Markdown. It was chosen because it is a mature,
CommonMark-compliant parser written in .NET with the extensions PrintMark needs, a typed syntax tree that records the
source line of every block, and no dependencies of its own on the supported target frameworks. The alternative, a
hand-written parser, would have to reproduce the CommonMark rules, which are long and subtle.

### Features Used

- **CommonMark parsing** into a typed tree of blocks (headings in both styles, paragraphs, lists, quotations, fenced and
  indented code, thematic breaks, HTML blocks) and inlines (emphasis, code spans, links, images, line breaks, entities,
  inline HTML), including whether a list is loose and the start number of a numbered list, soft and hard line breaks,
  and the character an entity stands for.
- **Emphasis extras** for strikethrough (two tildes), **superscript** (carets) and **subscript** (one tilde), reported
  as emphasis runs of one delimiter character and count; **auto links** for bare web addresses, **pipe tables** (with
  the column widths inferred from the separator row) and **grid tables**, **definition lists** (a term and its colon
  lines, one item for each colon line, the terms as the leading children of an item), **task lists** (the box as an
  inline that carries its state, found at the start of a list item and, as Markdig also reports it, in the middle of
  one), **custom containers** for admonitions and styled blocks, **footnotes** (a reference resolved through the link
  reference definitions of the document to a definition that is a container of blocks, which ends with an arrow back to
  the reference, and which Markdig leaves out of the tree when nothing refers to it), and **YAML front matter**, each
  enabled on the shared pipeline so that the construct is recognized (and, where PrintMark does not render it, reported)
  instead of being misread as text.
- **Extension point**: the definition list parser takes every colon line that follows a paragraph, so with the extension
  alone the colon caption of a Pandoc pipe table would turn the table into a definition. Markdig lets a pipeline replace
  a parser, and PrintMark replaces the definition list parser by a subclass that declines a caption (see *MarkdownParser
  Design*). Markdig has no inline note (`^[text]`), which PrintMark adds as an inline parser before the emphasis parser,
  and it reads two footnote references side by side as a reference link that loses the first one, so PrintMark adds an
  inline parser for the closing bracket that hands the first bracket to the link parser of the pipeline on its own.
- **Source positions**: the zero-based line of each block, nested blocks and the blocks of the extensions included.
- **Depth limit**: block quotes nested to a depth well beyond real documents are parsed completely, and input nested
  without bound is refused with a catchable `ArgumentException` instead of crashing the process.

Features that PrintMark does not use are not enabled: Markdig is used only to parse, never to render HTML.

### Integration Pattern

Markdig is a runtime dependency referenced by the package reference of the library project and shipped as a dependency
of the NuGet package. The `MarkdownParser` unit builds one `MarkdownPipeline` with the extensions above when the type is
first used and reuses it for every parse; the pipeline is immutable and needs no disposal. `Markdown.Parse` is called
once per source and the resulting tree is converted at once to the document model, so no Markdig type is exposed outside
the unit. The only exception handled is the depth-limit `ArgumentException`. The pipeline configuration is mirrored in
the verification tests (`test/OtsSoftwareTests/MarkdigTests.cs`), which call Markdig directly.
