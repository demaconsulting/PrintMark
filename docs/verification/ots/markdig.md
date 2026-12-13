## Markdig Verification

This document provides the verification evidence for the Markdig runtime OTS software item. Requirements for this OTS
item are defined in the Markdig OTS Software Requirements document (`docs/reqstream/ots/markdig.yaml`).

### Verification Approach

Markdig is verified by integration tests in `test/OtsSoftwareTests/MarkdigTests.cs` that call Markdig directly, not
through the library, with the same pipeline configuration the library builds (CommonMark plus strikethrough, auto links,
pipe tables, footnotes, and YAML front matter). Each test parses a small Markdown text and asserts on the typed syntax
tree: the kinds of blocks and inlines, the properties PrintMark reads (levels, delimiters, addresses, list properties,
line numbers), and the exception that Markdig raises for excessive nesting. Vendor evidence is not used because the
properties under test are those of the extension configuration of this repository.

### Test Environment

No setup beyond the standard test runner; the tests use only in-memory strings and run on every target framework.

### Acceptance Criteria

All scenarios below pass on every target framework. A construct that is not recognized as the expected kind of syntax
node, a property with a wrong value, or an exception that is not thrown for the nesting scenario is a failure.

### Test Scenarios

- `Markdig_Parse_CommonMarkBlocks_ProducesTypedSyntaxTree` and `Markdig_Parse_Lists_ReportLooseAndStartNumber`
  (`PrintMark-OTS-Markdig-CommonMark`): headings in both styles with levels, a paragraph, a bullet list holding a
  numbered list, a quotation, fenced code with its info string, indented code, a thematic break, and list looseness and
  start number.
- `Markdig_Parse_CommonMarkInlines_ProducesTypedInlines` and `Markdig_Parse_WrappedLine_ProducesSoftBreak`
  (`PrintMark-OTS-Markdig-Inlines`): emphasis and strong delimiters, a code span, a link and an image with their
  addresses, hard and soft breaks, an entity, and inline HTML.
- `Markdig_Parse_Strikethrough_ProducesTildeEmphasis` (`PrintMark-OTS-Markdig-Strikethrough`): double tildes.
- `Markdig_Parse_AutoLinks_RecognizesBareAngleAndMailAddresses` (`PrintMark-OTS-Markdig-AutoLinks`): bare,
  angle-bracket, and mail addresses.
- `Markdig_Parse_PipeTables_ProducesRowsAndCells` (`PrintMark-OTS-Markdig-PipeTables`): a table with a header row and a
  body row of two cells each.
- `Markdig_Parse_Footnotes_ProducesReferenceAndDefinition` (`PrintMark-OTS-Markdig-Footnotes`): a reference and a
  labeled definition in a footnote group.
- `Markdig_Parse_YamlFrontMatter_ProducesFrontMatterBlock` (`PrintMark-OTS-Markdig-FrontMatter`): front matter as the
  first block.
- `Markdig_Parse_SourcePositions_ReportZeroBasedLines` (`PrintMark-OTS-Markdig-SourcePositions`): lines of a paragraph
  and a heading.
- `Markdig_Parse_HtmlBlocks_ReportKindIncludingComments` (`PrintMark-OTS-Markdig-HtmlBlocks`): a comment block and
  another HTML block are told apart.
- `Markdig_Parse_ExcessiveNesting_ThrowsArgumentException` (`PrintMark-OTS-Markdig-NestingLimit`): thousands of nested
  quotation levels raise an `ArgumentException`.
