### ThemeLayers

![Theming Structure](ThemingView.svg)

The ThemeLayers unit reads theme files and theme text into trees of keys and merges those trees in layers: the first
half of building a theme, which works on YAML trees before any value is typed. Its source files are
`Theming/ThemeLayers.cs` and `Theming/ThemeAssets.cs` (the resolver of the assets of host themes).

**Unit boundary.** `ThemeAssets` is a part of this unit, not a unit of its own, unlike `MathRenderer`. A unit is a class
or a tightly coupled set of types that is specified, tested, and reviewed as one. `ThemeAssets` has no behavior that is
specified apart from the host theme behavior of ThemeLayers: its rules (references that start in the folder of the
theme file, a refusal for a path that leaves the folder, a miss for a reference that no host theme named, and the
layering over the content resolver) are the requirements `PrintMark-ThemeLayers-HostThemeAssets`,
`-HostThemeAssetConfinement`, `-HostThemeAssetScope`, and `-HostThemeAssetMissing` of this unit. The class is internal
and exists only to hold what `ThemeLayers` registers while it reads a host theme: the project loader and the compiler
create one object for each load or compilation, hand it to `ThemeLayers`, and call only `In` and `IsEmpty` to obtain the
layered resolver, so the behavior they rely on is the one that this unit specifies. Its source and its tests
(`Theming/ThemeAssetsTests.cs`) are in the review set of this unit.

#### Purpose

A document's theme is the result of several sources: the built-in default, the theme files of a project, theme files of
the command line, the overrides that a project states, and a few command-line options. The unit turns each source into a
tree and merges the trees in a fixed order, so that a source can change one key of a deeply nested value without
restating the rest. It also finds the files that a theme names (the theme files it extends, fonts, and images) so that
the merged tree holds paths that can be opened whichever file named them. Typing the merged tree is the job of the
*ThemeBinder Design*.

#### Data Model

The unit is a static class with no state. A tree is a `YamlMap` of the YAML reader unit (see *YamlReader Design*), which
keeps the source and line of every node, so that a problem in a merged tree is still reported at the place where the
key was written. Two public constants belong to the unit: `MaxExtendsDepth` (8, the longest chain of `extends` that is
followed) and `CommandLineSource` (`command line`, the source that is named for the layer of command-line options).

The precedence of the layers, from the lowest to the highest, is fixed by the order in which callers pass them to
`Layer`:

1. the built-in `default` theme;
2. the theme files of the project, in order, each with its `extends` chain first;
3. the theme files of the command line, in order, and then the theme sources that the caller supplied as text, in order;
4. the heading numbering of the project, and the `overrides` of the project;
5. the command-line options for the page size, justification, and heading numbers, which count only when they are given.

A compilation of Markdown sources has no project, so it passes the layers 1, 3 (the theme sources), and 5 only.

The merge rules are: maps merge by key; `bold` and `weight` of a style are one setting, so a higher map that states one
of them removes the other of the lower map (except below `constants`, `palette`, and `fonts`, whose keys are names or
files), which keeps a merge from making a contradiction that no file wrote; a scalar or a list of a higher layer
replaces the one below; the keyword `none` (a plain scalar) replaces whatever the lower layers have at that place; and
the lists named `layers` (the page layers of a template) are merged by the `id` of their entries, so that a higher entry
with the id of a lower one is merged over it (for example `{id: logo, enabled: false}` switches the lower layer off) and
any other entry is appended.

The `constants` of a theme (see *ThemeBinder Design*) need no rule of their own: they are an ordinary map, so the layers
above merge it by name and a higher layer, including the `overrides` of the project, wins over a lower one (the
constants `{pn: A, rev: B}` under a file and `{rev: C}` in the overrides give `pn` A and `rev` C), and the keyword
`none` for the whole map clears the constants of the lower layers. The unit reads no constant from the metadata of the
document: metadata never enters a theme tree.

The rule for `layers` is tied to the place of the list: only the list that is the `layers` of a page template (the path
`page-templates` / name / `layers`) is merged by `id`. A list that has the name `layers` anywhere else, for example one
that a constant holds (`constants: {layers: [a, b]}`), is an ordinary list and the higher one replaces the lower one.

#### Key Methods

##### ThemeLayers.BuiltIn()

Reads the text of the built-in theme (see *BuiltInTheme Design*) into a tree. The text is a constant, so the result is
the same for every call; a text that does not read raises `InvalidOperationException` that names the problem, because it
would be a defect of the product.

##### ThemeLayers.FromText(text, name, diagnostics) and LoadFile(scope, path, resourcePaths, diagnostics)

`FromText` reads theme text. `LoadFile` reads a theme file through the file scope (see *FileScope Integration Design*),
so that access is decided by the scope, and then follows its `extends`. `TryRead` gets the bytes with
`Scope.TryReadAllBytes` and decodes them with `TextDecoder`: a file that is not clean UTF-8 text adds `PM0055`, and a
converted UTF-16 or UTF-32 file adds the note `PM0056`, at the theme file (a warning; the text is still used), to the
diagnostics or to the separate list that `ThemeSource.FromHostFile` gives it, so that a finding never makes the file
unusable. Both check that the map starts with
`printmark-theme: 1` and drop the keys of the header (`printmark-theme`, `extends`, `name`) from the tree. A file that
is missing, cannot be read, has no header of this version, is not a map, or that the YAML reader rejects gives no tree
and an error. Theme text has no file to resolve a name against, so `FromText` accepts only `extends: default` (the
header is dropped as for a file); any other `extends` gives no tree and a `ProjectFileProblem` (`PM0012`) error at the
line of the key, instead of silently losing the inheritance.

`extends` is the name `default` (the built-in theme) or a path relative to the folder of the file that names it. The
parent is loaded first and the tree of the file is merged over it, so the file changes only what it names. A theme that
extends itself, themes that extend each other, and a chain that has reached `MaxExtendsDepth` files are errors
(`ThemeCycle`, `PM0020`), and no tree is returned for the file that started the chain.

##### ThemeLayers.FromSource(source, resolver, resourcePaths, diagnostics) and FromSources(sources, resolver, resourcePaths, diagnostics)

`FromSource` reads a theme that the caller holds as a `ThemeSource` (see *Compiler Design*) and makes it a layer like a
theme file that lies in the `BaseFolder` of the source. It first reports the `ReadFindings` of the source (`PM0055` or
`PM0056` from the decoder that the factory used). It calls `FromText` with the text and the name of the source, so
the header, the shape, and the `extends` rules are those of `FromText` (which is not changed). `FromText` stays silent
about text that holds nothing (empty, white space, or only comments: the YAML reader reads no node and has nothing to
report), as `LoadFile` does for a file; for a source that is a mistake of the calling program, so `FromSource` adds a
`ProjectFileProblem` (`PM0012`) error, "the theme '{name}' is empty", when the tree is missing and nothing was reported.
The resolver of the resources is the `Resources` of the source when it has one, else the resolver that the caller passes
(the content resolver of the compilation): any `IResourceResolver` of FileScope, so a theme that holds its fonts and
images in memory finds them without a folder, and a `Scope` works as before. With a resolver the tree then goes through
`ResolveResources` with the base folder of the source (a location in the resolver) and the resource paths; without one
(a compilation that has none) the paths stay as written and the later stages report the files that cannot be read
(`CustomFonts.Load` with a null resolver, and the `ImageLibrary` without a resolver). `FromSources` applies `FromSource`
to a list in order and returns one entry per source, null for a source that cannot be used, so the result can go to
`Layer` as it is. The theme files themselves (`Load` and `LoadFile`, with their `extends` chain) are read through a
`Scope`, as before; a host source takes the path of the previous section.

##### Host themes: FromSource for a source made by ThemeSource.FromHostFile

A theme that the person or program that runs the build chose (`ThemeSource.FromHostFile(hostScope, path)`; the `--theme`
option of the tool) is a host input, not content, so it is not read through the scope that confines the content. This is
the one deliberate relaxation of confinement, and the unit keeps it as small as the theme itself. A source made from a
host file carries the host `Scope` (internal) and the problems that reading its file met (the file is read when the
source is made, but a file that cannot be read is not thrown: it is a `ProjectFileProblem` (`PM0012`) error that names
the file, reported here, and no layer). `FromSource` reads such a source with `Load` (the same loader as for a theme
file, with its cycle and depth rules) through the host scope, using the text that was read for the file itself and
reading each theme that it extends through the host scope relative to the file that names it, so a chain may lie in
several folders anywhere the host can read.

The assets of every file of the chain are handled per file, and never with the resource folders of the project or the
content resolver. Instead of `ResolveResources` the unit rewrites the font paths, the `src` of the layers, and the
`image` of the backgrounds to *references*: the folder of the theme file and the path as written, joined without
resolving a parent segment (`themes/fonts/a.ttf`; `themes/../b.ttf` for `../b.ttf`), relative to the base folder of
the host scope when the folder lies in it and fully qualified when it does not, with `${.}` standing for the folder.
Each reference is registered with a `ThemeAssets` object that the caller passes (`hostAssets`) together with the host
scope and the folder; a path with a field (`img/{part.hero}.png`) is registered as a pattern in which the field stands
for one name part and never for a folder separator.

`ThemeAssets` (internal) is an `IResourceResolver` that the loader of a project and the compiler create for one load or
compilation (it is safe for concurrent reads and is never shared between loads). It opens only a registered reference
(an exact match, or a match of a pattern), through the host scope that registered it, and only when the file that was
opened (the real path of its handle) lies in the folder of the theme file that named it, so a `..` or a link that leaves
the folder is refused with `PathFault.Denied` and the reason "lies outside the folder of the theme that names it"
(reported as `PM0018` or `PM0019` by the stage that reads the font or the image). A registered reference whose file is
not in the folder of any theme file that names it is refused too, with `PathFault.Denied` and a reason that names the
file and the folder of the theme ("is not in the folder of the theme ('themes')"), not answered as a miss: a miss is
passed on to the content resolver, which could then read a file of the same name from the document. For a reference that
no theme named it answers `PathFault.NotFound`, which a layered resolver passes on. `In(content)` layers it over the
content resolver (it
is the content resolver itself when nothing was registered), and only the fonts and the layer images of the theme are
read through the result: the pictures of the document and the files that they name never are (see the *ImageLibrary
Design*), which keeps the folder of a theme out of reach of a document even when it lies inside the content roots. A
reference that a document names with the same text as one of the theme is served the same file that the theme names, and
nothing more.

The files that were read (the theme file and every file of its chain, by the path used to read it) are reported through
an optional collection that the caller passes to `LoadFile`, `FromSource`, and `FromSources` (`files`); the project
loader keeps them as the configuration files of the project (see *ProjectLoader Design*).

##### ThemeLayers.ResolveResources(tree, resolver, folder, resourcePaths)

While a file is read, `LoadFile` passes its tree to `ResolveResources`, the one resolver for every tree that names a
resource. It rewrites the font files named under `fonts` and the images named by the `src` of the layers and the
`image` of the backgrounds of the page templates, and returns a new tree (the one passed in is not changed):

- A path without a field is rewritten to a path that exists: the folder of the tree (the folder of the theme file)
  first,
  then each resource folder of the project in order; when none has the file, the path beside the theme file is kept so
  that a later message names it.
- A path that has a field in it (`{part.hero}`; the text `${.}` is not a field) cannot be tested before the pages are
  laid out, so the field is kept and the path is anchored to the folder that holds its static folder part, that is the
  part before the first field: the folder of the theme file first, then each resource folder, and the first folder that
  holds the static part wins. A path with no static folder part, or one that no folder holds, is anchored to the folder
  of the theme file. The origin of a nested theme therefore survives, and a theme finds its own images before those of
  another theme or of a resource folder that has the same relative path.
- The folder is a path of the resolver (empty for the base folder); a path that is not valid for the resolver is left as
  written. Whether a file exists is asked of a scope with `TryFileExists`, and of any other resolver by opening the file
  (`TryOpen`) and closing it again: a miss and a refusal both count as not found here (the stage that reads the file
  reports the reason). A folder can be tested only on a `Scope`
  (`FolderExists`), which a resolver of another kind cannot answer, so a template image whose path has a field in it is
  anchored to the base folder alone when the resolver is not a scope.

The rewriting is done per file, before the merge, so each path stays relative to the file that named it. The project
loader calls `ResolveResources` for the `overrides` of a project with the folder of the project file and the resource
path, so the fonts and images of the overrides are found by the same rule as those of a theme file.

##### ThemeLayers.Layer(layers) and Merge(lower, higher)

`Layer` merges a sequence of layers from the lowest to the highest and skips layers that are null (a file that could not
be read, or a missing option layer); no layer gives an empty tree. `Merge` applies the merge rules above to two nodes
and is also used by the binder to resolve template inheritance.

##### ThemeLayers.CommandLine(pageSize, justify, numberHeadings) and HeadingNumbers(source, depth)

`CommandLine` builds the top layer from the options that were given (the paper size as the size of the `default` page
template, the justification as `typography.justify`, and the heading numbering as `heading-numbers.enabled`) and returns
null when none was given. `HeadingNumbers` builds the layer with which a project switches heading numbering on, with the
depth only when one is given, and names the project file as the source.

#### Error Handling

Problems are added to the list that the caller passes, as errors of `ProjectFileProblem` (`PM0012`) for a path that is
not valid or cannot be read, a file that is not found, a missing or wrong header, a value that is not a map, an
`extends` that is not a path or, in theme text, is not `default`, and text of a theme source that holds nothing; and as
`ThemeCycle` (`PM0020`) for a cycle or a chain that is too deep. A file that has a problem gives null so that the caller
can go on with the other layers; the exceptions that file access can raise (`PathException`, `IOException`,
`UnauthorizedAccessException`) are caught and become diagnostics. A call that checks whether a font or image exists
never fails: access that is not allowed counts as not found.

#### Dependencies

- **YamlReader**: `YamlReader.Read` and the node types; see *YamlReader Design*.
- **ProjectFile**: the path helpers (`ProjectPaths`) that resolve a path against a folder and normalize it.
- **BuiltInTheme**: `BuiltInThemeYaml.Text`, the lowest layer, and `BuiltInThemeYaml.Name`, the name `default`.
- **FileScope** (Shared Package): the resolver (`IResourceResolver`; a `Scope` is one, so are files held in memory)
  through which the resources are checked and read, the scope through which theme files are read, the host scope, and
  `Scope.TryGetRealPath`, `PathDecision`, `PathIdentity`, and the `Overlay` decorator for the assets of host themes; see
  *FileScope Integration Design*.
- **Compiler**: `Diagnostic`, `DiagnosticCodes`, `PageSize`, and `ThemeSource`; see *Compiler Design*.

#### Callers

The project loader (`ProjectLoader`) builds levels 1 to 4 of the precedence for a project: the built-in layer, each
theme file, the theme sources of the overrides, the heading numbering, and the overrides (whose resource paths it
resolves with `ResolveResources`); the compiler adds level 5 from the options of the compilation and layers all of them.
Without a project the compiler layers the built-in theme, the theme sources of its options (`FromSources`), and level 5.
The binder calls `Merge` to resolve the inheritance of page templates. `ThemeSource.FromHostFile` calls `TryRead` to
read the file of a host theme.
