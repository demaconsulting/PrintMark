### YamlReader

![Project Structure](ProjectView.svg)

The YamlReader unit reads the YAML of project, metadata, and front matter files, as strict YAML 1.2 with the Core
schema. Its source files are `Project/YamlReader.cs` (the reader), `Project/YamlNode.cs` (the tree), and
`Project/YamlBinder.cs` (typed access).

#### Purpose

The files of a project come from authors and sometimes from outside the organization. The unit reads them with
the serializer of SharpYaml, which builds a model of nodes with their positions, and converts the model into its own
small tree. The serializer is given explicit limits, so no input can make the YAML library allocate or recurse beyond
them; no value can mean something other than what it shows, because nothing is relaxed (the booleans, octal numbers,
and merge key of YAML 1.1 are plain text), and every later problem can name a file and a line. The model is used and no
typed object is bound, because a typed object cannot give the position of a value; the unit adds only what the
serializer does not check (a second document, a repeated key, and the constructs that PrintMark refuses).

#### Data Model

- **`YamlNode`** (abstract): `Source` (file name), `Line`, `Column` (one-based), and `KindName` (for messages).
  `YamlScalar` holds `Value` (text), `IsPlain` (written without quotes), and `IsNone` (the plain word `none`);
  `YamlSequence` holds `Items`; `YamlMap` holds `Entries` (`YamlEntry`: key, line, column, value) in the order written
  and `Find(key)`.
- **`YamlReader`** (static): the limits `MaxTextLength` (1,048,576 characters, 1 MiB), `MaxDepth` (32 levels), and
  `MaxNodes` (50,000 nodes). Each limit is inclusive: exactly the limit is accepted and one more is rejected.
- **`YamlBinder`**: wraps the diagnostics list of one file; typed accessors `AsMap`, `AsSequence`, `AsText`, `AsBool`,
  `AsInt`, and `AsTextList`, reporters `Error`, `Report`, and `Later`, and `CheckKeys`.

Invariants: the keys of a map are unique and text; all scalars are text; the tree has no tags, merge keys, or
nulls, and an alias has been replaced by a copy of the node that it stands for.

#### Key Methods

##### YamlReader.Read(text, source, diagnostics, lineOffset, errorSeverity)

Preconditions: no argument is null. Text longer than 1,048,576 characters (`MaxTextLength`) is refused before parsing.
Otherwise `YamlSerializer.Deserialize<YamlElement>` reads the first document into the model with the Core schema, a
nesting limit of 32 levels (`MaxDepth`), an alias expansion limit of 50,000 nodes (`MaxNodes`), and the name of the
file. The event parser then reads the text to find a second document that has content (an empty one, such as the closing
marker of a metadata file, is no problem) and a repeated key in a map, whether the repeat is plain, quoted, or an alias
(the serializer leaves this to the caller, and the option `DuplicateKeyHandling` has no effect on the model); only the
events know where an alias is written, so the problem is reported at the alias, with the text of the anchored scalar. A
recursive converter then builds the tree from the model; it counts depth and nodes again, because the serializer counts
the depth of collections only and an alias expands to nodes that the converter counts one by one. The root is at depth 1
and scalars, sequences, and maps all count as one node each; the converter rejects a node whose depth is above 32 and
the node that is number 50,001, so exactly the limit is accepted. The converter rejects, at the line of the construct: a
tag; a merge key (which YAML 1.2 does not define, so that nobody expects a merge); a plain null scalar (empty, `~`,
`null`, `Null`, `NULL`) as a value with the advice to write `none`, `enabled: false`, or to omit the key, and the same
spellings as a map key; a key that is not a scalar; nesting deeper than the limit; and more nodes than the limit. An
item of a list or a value of a key with no content is an empty plain scalar at its own line, and is reported as a null
at that line. Anchors and aliases are accepted within the limits; an alias of an unknown anchor and an alias of a node
that contains it are syntax errors of the serializer. A quoted null word, as a value or as a key, is ordinary text. An
empty first document gives no node and no problem. Every problem is added to `diagnostics` with the code `PM0012`, the
severity `errorSeverity`, the name of the source, and the line plus `lineOffset`; a limit problem names the limit
(`The file is larger than the limit of 1048576 characters.` at line 1,
`The nesting is deeper than the limit of 32 levels.`, `The file has more than the limit of 50000 nodes.`; the nesting
limit of the serializer is reported as `The YAML is not valid: The maximum nesting depth of 32 has been exceeded.`). The
first problem stops the reading. The result is the root node, or null for empty text or after a problem. The classes of
hostile input (tags, unknown aliases, nulls, merge keys, duplicate keys, a second document, and the three limits) are
verified together in one test so that each is known to give `PM0012` with a line.

##### YamlBinder accessors and CheckKeys

An accessor returns the value when the node has the shape and null after reporting an error that names the setting and
the shape found (`'x' must be a map, not a list.`). `AsBool` accepts only the plain words of the YAML 1.2 Core schema
(`true`, `True`, `TRUE`, `false`, `False`, and `FALSE`; `yes`, `on`, `y`, and the like are text and are refused);
`AsInt` accepts only a plain (unquoted) scalar that is a Core decimal integer (`[-+]?[0-9]+`, so `+3` is accepted; the
octal and hexadecimal forms are not) within the range, because a quoted number is text and has no numeric meaning;
`AsTextList` accepts one text as a list of one. `CheckKeys(map, known, place)` warns (`PM0013`) about each key that is
not in `known` and does not start with `x-`, naming the place and, through `Suggest`, the known key with the smallest
edit distance when that distance is at most one third of the length of the key (at least two). The warning has the line
of the key and the file of the **value of the key**, not the file of the map: a theme that is layered from several files
is one merged map that carries the name of the last file, while each entry and its value keep the file where they were
written, so a key is reported in its own file.

#### Error Handling

All problems are diagnostics; nothing the YAML text can contain makes the reader throw. A private exception type stops
the reading at the first rejected construct and never leaves the unit. A `YamlException` of the YAML
library, which signals invalid syntax and every failure of the serializer (also the limits and the aliases that cannot
be resolved), is caught and reported as `The YAML is not valid:` followed by its reason, with the one-based line of its
position. Null
arguments are programming errors and raise `ArgumentNullException`.

#### Dependencies

- **SharpYaml** (runtime OTS): the serializer, the model, and the event parser; see *SharpYaml Integration Design*.
- **Compiler**: `Diagnostic`, `DiagnosticSeverity`, and `DiagnosticCodes`.

#### Callers

`ProjectLoader` (the project file, the metadata files, and the front matter), `ProjectFile`, `PandocImport`, and the
Compiler unit (the front matter of a part) call the reader; `ProjectFile` and `PandocImport` use the binder.
