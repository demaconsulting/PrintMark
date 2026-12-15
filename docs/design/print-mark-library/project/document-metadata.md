### DocumentMetadata

![Project Structure](ProjectView.svg)

The DocumentMetadata unit holds the metadata of a document, layers it, and maps it to the PDF document information. Its
source files are `Project/DocumentMetadata.cs` (layering and mapping) and `MetaValue.cs` (the value types).

#### Purpose

Metadata is described at several levels by several people and is used in many places (header and footer fields, the
output name, the generated parts, the PDF properties). One immutable tree with one precedence rule keeps all of those
consistent.

#### Data Model

- **`MetaValue`** (public, abstract): a node of the tree, with `TryGet(path, out value)` (map keys and zero-based list
  indexes separated by dots, such as `author.0.name`) and `Flatten()` (every text value by path, ordinal order).
- **`MetaScalar`** (public): `Text` and `Origin` (the file that declared the value, null for the command line).
- **`MetaList`** (public): `Items`.
- **`MetaMap`** (public): `Entries` in the order first added, `Empty`, `Merge(over)` (maps merge by key, recursively; a
  text or a list of `over` replaces), and `With(path, value)` (a copy with a value set, creating maps for missing
  segments; a numeric segment addresses an item of an existing list; a node that cannot hold the segment is replaced by
  a map). The insertion order is a guarantee by design: the entries are stored in an `OrderedDictionary` (an ordered
  collection with a key index), never in a hash table whose enumeration order is not specified. A key that is added
  again keeps its first place and takes the last value; `Merge` keeps the keys of the lower map first and appends new
  keys of the upper map in their order; `With` keeps the place of an existing key and appends a new one.
- **`PdfInfo`** (record, internal): `Title`, `Author`, `Subject`, `Keywords`, `Language`.
- **`DocumentMetadata`** (static, internal): `FromYaml`, `FromRoot`, `FrontMatterLevels`, `Layer`, `ToPdfInfo`, and
  `TextOf`.

Invariants: the root of metadata is a map; values are never changed, only copied with a change; a repeated key in a map
keeps the last value.

#### Key Methods

##### MetaValue.TryGet(path, out value)

Parameters: `path` (`string`, not null; an empty string is the value itself) and the found `value`. A null path raises
`ArgumentNullException`. A segment is a map key or a zero-based list index; an index that is past the end, negative, or
not a number, a key that is not in the map, and a segment below a text all make the result false with no value.

##### DocumentMetadata.FromYaml(node) and FromRoot(root, diagnostics, severity)

`FromYaml` converts scalars to `MetaScalar` (the plain word `none` becomes empty text, the file is the origin),
sequences to `MetaList`, and maps to `MetaMap`. `FromRoot` accepts a map or no node (an empty file, giving an empty map)
and reports any other root as `PM0012` with the given severity, giving an empty map.

##### DocumentMetadata.FrontMatterLevels(blocks, diagnostics)

Reads each front matter block that the parser surfaced (`FrontMatter`: the file, the text, and the line offset) with
`YamlReader.Read` at warning severity, so that a broken block is a warning at its line in its file, and converts the
root with `FromRoot` at warning severity. It gives one map for each block, in order, the lowest level of the metadata.
`ProjectLoader.LayerMetadata` uses it for level 1, and `PrintMarkCompiler` uses it for plain sources, so that the two
paths read front matter in one way.

##### DocumentMetadata.Layer(levels)

Folds the maps from the lowest to the highest with `Merge`, so the later map always wins key by key.

##### DocumentMetadata.ToPdfInfo(metadata)

`Title` from `title`; `Subject` from `subject`, else `description`; `Language` from `language`, else `lang`; `Author`
from the names in `author` (a text, a list of text, a map with `name`, or a list whose items are texts or maps with
`name`; blank and nameless items are skipped), joined with a comma and a space; `Keywords` from a list of text or one
comma-separated text. A blank value counts as absent, so the fallback key is used when the preferred one is blank; when
both are set the preferred key wins.

#### Error Handling

The value types reject null arguments with `ArgumentNullException` and a list or map that contains null with
`ArgumentException`. `With` rejects an empty or malformed path (an empty segment) with an
`ArgumentException`, which `ProjectLoader` turns into a diagnostic for a command-line key. A path that does not exist
makes `TryGet` return false; nothing else can fail.

#### Dependencies

- **YamlReader**: the `YamlNode` tree that `FromYaml` converts.
- **Compiler**: `Diagnostic` and its codes.

#### Callers

`ProjectLoader` (layers and maps the metadata), `ProjectFile` and `PandocImport` (read `metadata` and `variables`), the
Compiler unit (the title and the fields of the parts, the revision history, and the document date), and the Theming and
Layout units that read metadata for fields (`FieldTemplate`, `PageLayerPainter`, and the signatory blocks).
