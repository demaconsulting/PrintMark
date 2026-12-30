## SharpYaml

### Purpose

SharpYaml is the YAML library that PrintMark ships and uses to read its project files, theme files, metadata files, and
the front matter of Markdown files. It was chosen because it is a .NET implementation of YAML 1.2 with a Core schema, a
serializer with explicit limits on the nesting depth and on the expansion of aliases, a model of nodes that keeps the
position of each node, and no dependencies of its own on the supported target frameworks. The alternative, a
hand-written YAML reader, would have to reproduce the rules of the language (indentation, flow collections, quoting,
block scalars), which are long and subtle.

### Features Used

- **Identity** (`PrintMark-OTS-SharpYaml-Identity`): the assembly `SharpYaml`, with `YamlSerializer`, the model
  `YamlElement` (`YamlValue`, `YamlSequence`, and `YamlMapping`), `Parser`, and `YamlException`.
- **Model** (`PrintMark-OTS-SharpYaml-Model`): `YamlSerializer.Deserialize<YamlElement>` reads block and flow styles
  into the same model of sequences, mappings, and scalars.
- **Core schema** (`PrintMark-OTS-SharpYaml-CoreSchema`): with `YamlSchemaKind.Core` each scalar keeps the text that was
  written and its style (plain, single quoted, double quoted, literal, or folded), with escapes decoded; nothing of
  YAML 1.1 (`yes`, `0777`) has a special meaning.
- **Source marks** (`PrintMark-OTS-SharpYaml-SourceMarks`): the `Mark` (`Line` and `Column`, from zero) of every node,
  which the reader copies, made one-based, to its nodes for diagnostics.
- **Aliases and decorations** (`PrintMark-OTS-SharpYaml-Aliases`): an alias is resolved to its anchored node, the `Tag`
  of a node is visible (the reader refuses tags), the plain key `<<` is an ordinary key (the reader refuses it, so that
  nobody expects a merge), and an unknown or a recursive alias is refused.
- **Limits** (`PrintMark-OTS-SharpYaml-Limits`): `YamlSerializerOptions.MaxDepth` and `MaxAliasExpansion`.
- **Documents** (`PrintMark-OTS-SharpYaml-Documents`): the model reads the first document only and accepts a repeated
  key; `Parser.CreateParser` shows every document with `DocumentStart` and `DocumentEnd`.
- **Syntax errors** (`PrintMark-OTS-SharpYaml-SyntaxErrors`): a `YamlException` with `Start` (the position) and `Reason`
  (the text without a position).

The object-graph deserialization into .NET types is not used: PrintMark interprets the values in its own binders,
which report the file and line of each setting, and a typed object cannot give the position of a value.

### Integration Pattern

SharpYaml is a runtime dependency referenced by the package reference of the library project and shipped as a dependency
of the NuGet package. Only the `YamlReader` unit uses it, as strict YAML 1.2 with the Core schema and no relaxed or
pre-processed input: it calls `YamlSerializer.Deserialize<YamlElement>` once per text with explicit options (the Core
schema, a nesting limit of 32 levels, an alias expansion limit of 50,000 nodes, and the name of the file), then reads
the events of the text with `Parser.CreateParser` to refuse a second document that has content (the model leaves later
documents unread) and a repeated key (the events know where an alias is written, and the model does not), and converts
the model into an immutable tree of its own, in which it refuses a tag, the merge key, a null (an empty item or value is
an empty plain scalar at its own position), and a key that is not text, and counts the nodes and the depth again so that
the expansion of an alias is counted node by node. The conversion is the only code that handles SharpYaml types, and
nothing of SharpYaml escapes the unit. The serializer reports a duplicate key only for typed objects, and
`YamlSerializerOptions.DuplicateKeyHandling` has no effect on the model, which is why the reader checks the keys itself.
The reader treats a `YamlException` as invalid YAML and reports its reason and line. The features are verified by direct
tests in `test/OtsSoftwareTests/SharpYamlTests.cs`, which use the serializer and the parser exactly as the reader does.
