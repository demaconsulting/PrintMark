### ThemeLayers Verification

This document describes the unit-level verification strategy for the `ThemeLayers` unit.

#### Verification Approach

The unit is verified by unit tests in `Theming/ThemeLayersTests.cs`. The tests read theme text and theme files into
trees and inspect the trees as they are (the keys and their text values), so that no theme is bound and the unit is
verified without the `ThemeBinder` unit. Theme files are written to a scratch folder and opened through a trusted file
scope; the YAML reader, the path helpers of the project file, the theme file of `BuiltInTheme`, `Diagnostic`, and the
file scope are documented dependencies and are used for real. Nothing is mocked.

The tests of `Theming/ThemeFileTests.cs` are not tests of this unit: they bind the merged trees with `ThemeBinder` and
lay out pages, so they exercise `ThemeLayers` together with `ThemeBinder`, `FontLibrary`, `Paginator`, and
`FieldTemplate`. They are cross-unit integration tests of the Theming pipeline and are covered by the verification of
the Theming subsystem, not by this document. The resource-path behavior is verified here at the level of the tree that
`ThemeLayers` returns: the tests build themes with competing files in theme folders and resource folders (including a
nested theme) and check the path that each tree names, which is exactly what later lookups use.

#### Test Environment

The file tests create a scratch folder through the file scope package, which deletes it when the test ends. No other
setup is needed.

#### Acceptance Criteria

All scenarios below pass on every target framework. A merge that loses a key that only the lower layer names, that keeps
a value that a higher layer replaces, that does not remove a node for `none`, or that adds a list instead of replacing
it; page layers that are not merged by id; a layer that has the wrong precedence; a command-line option that is applied
when it was not given; a file that is accepted without the header, that is not a map, or that is missing; an `extends`
that is not resolved against the file that names it, a cycle or a chain over the limit that is not reported or that is
accepted; theme text that extends another theme and is accepted; and a font or image path that is not found beside the
theme file or in the resource folders, that loses its origin after merging, that is taken from a resource folder or
another theme although the theme folder holds it, or a path with a field that loses its field or is not anchored to the
folder that holds its static part; and a path of the overrides of a project that is not resolved as the path of a theme
file, a constant of a higher layer that does not win over the same name of a lower layer, or a constant that a lower
layer loses although no higher layer names it, is a failure.

#### Test Scenarios

- `ThemeLayers_BuiltIn_ReturnsTreeOfTheDefaultTheme`: the tree has the body font, a heading size, and the default page
  template of the built-in theme.
- `ThemeLayers_Layer_MapsMergeByKeyAndScalarsReplace`: keys that only the lower layer names are kept, higher scalars
  win, and new keys are added.
- `ThemeLayers_Layer_ListReplacesLowerList`: only the list of the higher layer is left.
- `ThemeLayers_Layer_NoneReplacesLowerNode`: `none` removes the lower header and leaves the footer beside it.
- `ThemeLayers_Layer_MissingLayers_AreSkipped`: null layers are skipped, and no layer gives an empty tree.
- `ThemeLayers_Layer_PageLayersWithSameId_MergeOverTheLowerLayer`: a layer with the id of a lower one is merged over it
  (keeping its keys and gaining the switch), a new id is appended, and the order is kept.
- `ThemeLayers_Layer_FiveLevels_HigherLevelWins`: the built-in theme, project theme, command-line theme, overrides, and
  command-line options override each other in that order, and an option that is not given changes nothing.
- `ThemeLayers_CommandLine_Options_SetOnlyWhatIsGiven`: the page size, justification, and heading numbers are set, with
  the command line as the source, and options that are not given set nothing.
- `ThemeLayers_CommandLine_NoOptions_ReturnsNull`: no option gives no layer.
- `ThemeLayers_HeadingNumbers_DepthGivenOrNot_SetsEnabledAndDepth`: the layer enables numbering, has the depth only when
  one is given, and names the file as its source.
- `ThemeLayers_FromText_HeaderAndShape_AreChecked`: a good theme has its keys without the header keys, and text without
  the header, with another version, or that is a list gives no tree and one error with the source.
- `ThemeLayers_FromText_ExtendsOtherThanDefault_IsReportedAsError`: theme text that extends another file gives no tree
  and one `PM0012` error at the line of the `extends` key, and theme text that extends `default` is accepted.
- `ThemeLayers_FromSource_Text_ReadsLikeFromTextAndReportsEmptyText`: a source has its keys without the header keys, an
  `extends` other than `default` is the error of `FromText` at its line, text that holds only a comment gives no tree
  and one `PM0012` error that names the source and says it is empty, and `FromText` itself stays silent about empty
  text.
- `ThemeLayers_FromSource_Resources_AreResolvedAgainstTheBaseFolderOnlyWithAScope` (also
  `PrintMark-ThemeLayers-ThemeResources`): with a scope (which is a resolver) a font beside the base folder, a font on
  the resource path, and an image that is nowhere are rewritten as for a theme file; without a scope nothing is
  rewritten; `FromSources` gives one entry per source with null for the one that cannot be used. That a resolver that
  holds files in memory, or that a theme brings with it (`ThemeSource.Resources`), is used the same way is proved
  through the compiler by `PrintMarkCompiler_Compile_Resources_ThemeAssetsInMemory_FontAndImageAreUsed` and
  `PrintMarkCompiler_Compile_Resources_ThemeWithItsOwnResolver_FontAndImageAreUsed` (see *Compiler Verification*).
- `ThemeLayers_LoadFile_GoodAndBadFiles_GiveTreeOrProblem`: a good file gives its keys, and a missing file, a file
  without the header, and a file with a null value give no tree and a problem.
- `ThemeLayers_LoadFile_Extends_StartsFromTheParentTheme`: a file that extends `default` has the built-in values under
  its own, and a file that extends a file in another folder by a relative path has the keys of the parent and wins
  where it names a key.
- `ThemeLayers_LoadFile_ExtendsCycle_IsThemeCycle`: files that extend each other and a file that extends itself give no
  tree and a theme cycle problem.
- `ThemeLayers_LoadFile_ExtendsChainDepth_IsLimited`: a chain of eight files loads, and a chain of nine gives no tree
  and a theme cycle problem that names the limit.
- `ThemeLayers_LoadFile_FontPaths_AreFoundBesideTheFileThenInResourceFolders`: a font beside the theme file, a font in a
  resource folder, and a font that exists nowhere are named by the path beside the file, the path in the resource
  folder, and the path beside the file.
- `ThemeLayers_LoadFile_FontPathOfExtendedTheme_StaysRelativeToItsOwnFile`: the fonts of a parent and of a child in
  different folders are named by the path of the folder of the file that named them.
- `ThemeLayers_LoadFile_ImagePaths_AreFoundBesideTheFileAndFieldPathsAreAnchored`: the paths of a background image and
  of
  an image layer are rewritten to the path beside the theme file, and a path with a field keeps its field and is
  anchored to the folder of the theme file.
- `ThemeLayers_LoadFile_NestedThemeFieldPaths_KeepTheFolderOfTheNamingTheme`: a child theme that extends a parent in
  another folder, with a resource folder that holds the same relative folders as both themes (competing files), keeps
  each field path in the folder of the theme file that wrote it, so the theme folder wins over the resource folder and
  the origin of the nested theme survives the merge.
- `ThemeLayers_LoadFile_FieldPathInResourceFolder_IsAnchoredToTheResourceFolder`: a field path whose static folder is
  only in the resource folder is anchored there (the resource fallback for field paths).
- `ThemeLayers_ResolveResources_FontAndImagePaths_AreResolvedAgainstFolderAndResourcePath`: the shared resolver, called
  as the project loader calls it for the overrides of a project, rewrites a font that is in the given folder and an
  image that is only in a resource folder.
- `ThemeLayers_Layer_ConstantsAcrossFileOverridesAndExtends_HigherLayerWins`: constants of a parent theme, of the theme
  file that extends it, and of the overrides are layered in that order: the higher layer wins by name, a name that only
  a lower layer has is kept, and the built-in theme has no constants.
- `ThemeLayers_Layer_ConstantNamedLayers_IsReplacedByTheHigherList`: a list that a constant holds under the name
  `layers` (at the top of the constants and nested) is replaced by the higher list, while the `layers` of a page
  template are still merged by `id` (the higher entry with the id of a lower one is merged over it and a new one is
  appended).
