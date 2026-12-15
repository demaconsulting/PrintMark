### ThemeLayers Verification

This document describes the unit-level verification strategy for the `ThemeLayers` unit.

#### Verification Approach

The unit is verified by unit tests in `Theming/ThemeLayersTests.cs`. The tests read theme text and theme files into
trees and inspect the trees as they are (the keys and their text values), so that no theme is bound and the unit is
verified without the `ThemeBinder` unit. Theme files are written to a scratch folder and opened through a trusted file
scope; the YAML reader, the path helpers of the project file, the theme file of `BuiltInTheme`, `Diagnostic`, and the
file scope are documented dependencies and are used for real. Nothing is mocked.

#### Test Environment

The file tests create a scratch folder through the file scope package, which deletes it when the test ends. No other
setup is needed.

#### Acceptance Criteria

All scenarios below pass on every target framework. A merge that loses a key that only the lower layer names, that keeps
a value that a higher layer replaces, that does not remove a node for `none`, or that adds a list instead of replacing
it; page layers that are not merged by id; a layer that has the wrong precedence; a command-line option that is applied
when it was not given; a file that is accepted without the header, that is not a map, or that is missing; an `extends`
that is not resolved against the file that names it, a cycle or a chain over the limit that is not reported or that is
accepted; and a font or image path that is not found beside the theme file or in the resource folders, that loses its
origin after merging, or a path with a field that is rewritten, is a failure.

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
- `ThemeLayers_LoadFile_ImagePaths_AreFoundBesideTheFileAndFieldPathsAreKept`: the paths of a background image and of an
  image layer are rewritten, and a path with a field is left as written.
