### YamlReader

![Project Structure](ProjectView.svg)

The YamlReader unit reads the restricted YAML of project, metadata, and front matter files. Its source files are
`Project/YamlReader.cs` (the reader), `Project/YamlNode.cs` (the tree), and `Project/YamlBinder.cs` (typed access).

#### Purpose

The files of a project come from authors and sometimes from outside the organization. The unit reads them with the event
parser of YamlDotNet into its own small tree, so no input can make the YAML library allocate or recurse beyond the
limits set here, no value can mean something other than what it shows, and every later problem can name a file and a
line.

#### Data Model

- **`YamlNode`** (abstract): `Source` (file name), `Line`, `Column` (one-based), and `KindName` (for messages).
  `YamlScalar` holds `Value` (text), `IsPlain` (written without quotes), and `IsNone` (the plain word `none`);
  `YamlSequence` holds `Items`; `YamlMap` holds `Entries` (`YamlEntry`: key, line, column, value) in the order written
  and `Find(key)`.
- **`YamlReader`** (static): the limits `MaxTextLength` (1 MiB), `MaxDepth` (32), and `MaxNodes` (50 000).
- **`YamlBinder`**: wraps the diagnostics list of one file; typed accessors `AsMap`, `AsSequence`, `AsText`, `AsBool`,
  `AsInt`, and `AsTextList`, reporters `Error`, `Report`, and `Later`, and `CheckKeys`.

Invariants: the keys of a map are unique and text; all scalars are text; the tree has no anchors, aliases, tags, merge
keys, or nulls.

#### Key Methods

##### YamlReader.Read(text, source, diagnostics, lineOffset, errorSeverity)

Preconditions: no argument is null. Text longer than the limit is refused before parsing. Otherwise the YAML parser's
events are turned into nodes by a recursive builder that counts depth and nodes. The builder rejects, at the line of the
construct: an alias; an anchor or a tag; a merge key; a plain null scalar (empty, `~`, `null`, `Null`, `NULL`) with the
advice to write `none`, `enabled: false`, or to omit the key; a key that is not a scalar or is a null; a repeated key in
one map; nesting deeper than 32 levels; more than 50 000 nodes; and a second document that has content. An empty first
document gives no node and no problem. Every problem is added to `diagnostics` with the code `PM0012`, the severity
`errorSeverity`, the name of the source, and the line plus `lineOffset`; the first problem stops the reading. The result
is the root node, or null for empty text or after a problem.

##### YamlBinder accessors and CheckKeys

An accessor returns the value when the node has the shape and null after reporting an error that names the setting and
the shape found (`'x' must be a map, not a list.`). `AsBool` accepts only the plain words `true` and `false`; `AsInt`
accepts digits within the range; `AsTextList` accepts one text as a list of one. `CheckKeys(map, known, place)` warns
(`PM0013`) about each key that is not in `known` and does not start with `x-`, naming the place and, through `Suggest`,
the known key with the smallest edit distance when that distance is at most one third of the length of the key (at least
two).

#### Error Handling

All problems are diagnostics; nothing the YAML text can contain makes the reader throw. A private exception type stops
the reading at the first rejected construct and never leaves the unit. Exceptions of the YAML library that signal
invalid syntax (`YamlException`, and the `InvalidOperationException` that its scanner raises for some malformed flow
collections) are caught and reported as `The YAML is not valid:` with the line when the library gives one. Null
arguments are programming errors and raise `ArgumentNullException`.

#### Dependencies

- **YamlDotNet** (runtime OTS): the event parser; see *YamlDotNet Integration Design*.
- **Compiler**: `Diagnostic`, `DiagnosticSeverity`, and `DiagnosticCodes`.

#### Callers

`ProjectLoader` (the project file, the metadata files, and the front matter), `ProjectFile`, `PandocImport`, and the
Compiler unit (the front matter of a part) call the reader; `ProjectFile` and `PandocImport` use the binder.
