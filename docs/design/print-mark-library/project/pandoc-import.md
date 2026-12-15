### PandocImport

![Project Structure](ProjectView.svg)

The PandocImport unit reads a Pandoc defaults file into the project model. Its source file is `Project/PandocImport.cs`.

#### Purpose

Existing documentation is built with Pandoc defaults files (`definition.yaml`). The unit maps what has a counterpart,
reports what has none, and gives the same `ProjectFile` model as a native project, so the rest of the pipeline does not
know where a project came from.

#### Data Model

The unit is a stateless static class with two key lists: the keys that only steer Pandoc (`filters`, `lua-filter`,
`embed-resources`, `pdf-engine`, `from`, `to`, `css`, and the like) and the keys that are mapped (`input-files`,
`metadata-files`, `metadata`, `variables`, `resource-path`, `table-of-contents`, `toc`, `toc-depth`, `number-sections`,
and `template`). The result is a `ProjectFile` with a folder equal to the folder of the defaults file, the metadata, the
paths, the heading numbering flag, and the parts.

#### Key Methods

##### PandocImport.Parse(root, path, diagnostics)

1. Reports keys: `template` is a warning (`PM0014`: the theme lays pages out); a steering key is an Info (`PM0014`); any
   key that is neither mapped nor steering is an unknown key (`PM0013`) with the nearest key.
2. Resolves `input-files`, `metadata-files`, and `resource-path` relative to the working folder (the base folder of the
   scope), with `${.}` for the folder of the defaults file.
3. Reads `variables` and `metadata` as metadata and layers them, variables first, so that metadata wins.
4. `number-sections: true` turns heading numbers on.
5. Adds a table of contents part (`toc`) when `table-of-contents` or `toc` is true (its depth from `toc-depth`, 1 to 6),
   then one content part `body` with the input files; no input files is an error.

Postcondition: the result is null after an error; otherwise a model with the implicit run `main`, no theme files, and no
overrides.

#### Error Handling

Problems are diagnostics added to the list the caller gives, with the file and line of the key. A value of the wrong
shape is an error reported by the binder. The unit never throws for the content of a file and reads no file itself (it
only resolves paths).

#### Dependencies

- **YamlReader** (`YamlBinder`): typed access and key checking.
- **ProjectFile**: the model and `ProjectPaths`.
- **DocumentMetadata**: the metadata trees of `metadata` and `variables`.

#### Callers

`ProjectLoader` calls `Parse` when a project file has no `printmark` key.
