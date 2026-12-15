## YamlDotNet

### Purpose

YamlDotNet is the YAML library that PrintMark ships and uses to read its project files, theme files, metadata files, and
the front matter of Markdown files. It was chosen because it is a mature .NET implementation of YAML with a pull parser
that reports the syntax events of the text with their positions and has no dependencies of its own on the supported
target frameworks. The alternative, a hand-written YAML reader, would have to reproduce the rules of the language
(indentation, flow collections, quoting, block scalars), which are long and subtle.

### Features Used

- **Pull parser events** (`PrintMark-OTS-YamlDotNet-EventParser`): `Parser` over a `StringReader` yields the events of
  the stream (`StreamStart`, `DocumentStart`, `MappingStart`, `SequenceStart`, `Scalar`, and their ends) for block and
  flow styles alike.
- **Scalar styles** (`PrintMark-OTS-YamlDotNet-ScalarStyles`): each `Scalar` has its text value and `Style` (plain,
  single quoted, double quoted, literal, or folded), with escapes decoded and no implicit typing.
- **Source marks** (`PrintMark-OTS-YamlDotNet-SourceMarks`): `Start.Line` and `Start.Column` of every event, which the
  reader copies to its nodes for diagnostics.
- **Decorations** (`PrintMark-OTS-YamlDotNet-Decorations`): the `Anchor` and `Tag` of a node, the `AnchorAlias` event,
  and the plain key `<<`, which the reader refuses.
- **Documents** (`PrintMark-OTS-YamlDotNet-Documents`): `DocumentStart` and `DocumentEnd` per document.
- **Syntax errors** (`PrintMark-OTS-YamlDotNet-SyntaxErrors`): a `YamlException` that carries the position of the
  problem (and, for some malformed flow collections, an `InvalidOperationException`).

The object-graph serializer and deserializer of YamlDotNet are not used: they would resolve anchors, tags, and merge
keys and convert scalars to .NET types, which PrintMark does on purpose in its own binders.

### Integration Pattern

YamlDotNet is a runtime dependency referenced by the package reference of the library project and shipped as a
dependency of the NuGet package. Only the `YamlReader` unit uses it: it creates one `Parser` per text, reads the events
once, builds an immutable tree of its own, and lets nothing of YamlDotNet escape the unit. The reader enforces its own
limits on the size, the nesting depth, and the number of nodes while it reads, and treats a `YamlException` or an
`InvalidOperationException` from the parser as invalid YAML. The parser needs no configuration and no disposal. The
features are verified by direct tests in `test/OtsSoftwareTests/YamlDotNetTests.cs`, which use the parser exactly as the
reader does.
