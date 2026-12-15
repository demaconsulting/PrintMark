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
- **`YamlReader`** (static): the limits `MaxTextLength` (1,048,576 characters, 1 MiB), `MaxDepth` (32 levels), and
  `MaxNodes` (50,000 nodes). Each limit is inclusive: exactly the limit is accepted and one more is rejected.
- **`YamlBinder`**: wraps the diagnostics list of one file; typed accessors `AsMap`, `AsSequence`, `AsText`, `AsBool`,
  `AsInt`, and `AsTextList`, reporters `Error`, `Report`, and `Later`, and `CheckKeys`.

Invariants: the keys of a map are unique and text; all scalars are text; the tree has no anchors, aliases, tags, merge
keys, or nulls.

#### Key Methods

##### YamlReader.Read(text, source, diagnostics, lineOffset, errorSeverity)

Preconditions: no argument is null. Text longer than 1,048,576 characters (`MaxTextLength`) is refused before parsing.
Otherwise the YAML parser's events are turned into nodes by a recursive builder that counts depth and nodes. The root is
at depth 1 and scalars, sequences, and maps all count as one node each; the builder rejects a node whose depth is above
32 and the node that is number 50,001, so exactly the limit is accepted. The builder rejects, at the line of the
construct: an alias; an anchor or a tag; a merge key; a plain null scalar (empty, `~`, `null`, `Null`, `NULL`) as a
value with the advice to write `none`, `enabled: false`, or to omit the key, and the same spellings as a map key; a key
that is not a scalar; a repeated key in one map; nesting deeper than the limit; more nodes than the limit; and a second
document that has content. A quoted null word, as a value or as a key, is ordinary text. An empty first document gives
no node and no problem. Every problem is added to `diagnostics` with the code `PM0012`, the severity `errorSeverity`,
the name of the source, and the line plus `lineOffset`; a limit problem names the limit (`The file is larger than the
limit of 1048576 characters.` at line 1, `The nesting is deeper than the limit of 32 levels.`, `The file has more than
the limit of 50000 nodes.`). The first problem stops the reading. The result is the root node, or null for empty text
or after a problem. The classes of hostile input (tags, anchors, aliases, nulls, merge keys, duplicate keys, and the
three limits) are verified together in one test so that each is known to give `PM0012` with a line.

##### YamlBinder accessors and CheckKeys

An accessor returns the value when the node has the shape and null after reporting an error that names the setting and
the shape found (`'x' must be a map, not a list.`). `AsBool` accepts only the plain words `true` and `false`; `AsInt`
accepts only a plain (unquoted) scalar of digits within the range, because a quoted number is text and has no numeric
meaning; `AsTextList` accepts one text as a list of one. `CheckKeys(map, known, place)` warns
(`PM0013`) about each key that is not in `known` and does not start with `x-`, naming the place and, through `Suggest`,
the known key with the smallest edit distance when that distance is at most one third of the length of the key (at least
two). The warning has the line of the key and the file of the **value of the key**, not the file of the map: a theme
that is layered from several files is one merged map that carries the name of the last file, while each entry and its
value keep the file where they were written, so a key is reported in its own file.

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
