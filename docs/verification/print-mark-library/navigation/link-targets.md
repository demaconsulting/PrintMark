### LinkTargets Verification

This document describes the unit-level verification strategy for the `LinkTargets` unit.

#### Verification Approach

The unit is verified by unit tests in `Navigation/LinkTargetsTests.cs`. Tests that need a file scope create the files in
a scratch folder and use a real `Scope` over it, because finding an input by its real path is the behavior to prove;
tests of the names-only behavior and of the address functions need no files. One test parses two files with the targets
to prove that the parser resolves a link through them, which is how the unit is used. The `FileScope` package and the
`MarkdownSource` of the compiler are documented dependencies and are used for real. Nothing is mocked.

#### Test Environment

A scratch folder is created for the tests that use a scope and removed when they finish. The tests that prove
case handling do not depend on the operating system: they compute the expected result from the path identity rule of
the system (`PathIdentity` of the file scope) and assert that the unit follows it, so that they run, and prove
something, on Windows, macOS, and Linux.

#### Acceptance Criteria

All scenarios below pass on every target framework. An input that is not found under another spelling of its path, a
file outside the document that is taken for an input, an address that is wrongly built or made for a file outside the
root folder, a base address that is wrongly accepted or refused, a fragment that is not encoded, or a setting that is
lost is a failure.

#### Test Scenarios

- `LinkTargets_TryFindSource_DotSegments_FindsInput`: a path with a parent segment finds the input; a file that is not
  an input is not found.
- `LinkTargets_TryFindSource_OtherCase_FollowsPathIdentityRuleOfTheSystem`: a link written in another case finds the
  input where the system ignores case, and does not where it does not.
- `LinkTargets_ForNames_NamesDifferingInCase_FollowPathIdentityRuleOfTheSystem`: without a scope, two names that differ
  only in case are one input where the system ignores case, and two where it does not.
- `LinkTargets_ForNames_NormalizedNames_FindsInput`: without a scope the normalized names are compared, and the targets
  without file knowledge find nothing.
- `LinkTargets_Parse_ScopeBased_ResolvesLinkAcrossFolders`: a link between files of different folders is resolved by the
  parser through the targets, with no diagnostics.
- `LinkTargets_MakeUrl_RootFolder_StripsRootAndResolvesOutside`: the root folder is stripped from the address, a file
  outside it is resolved against the base address, and targets without a base address make none.
- `LinkTargets_MakeUrl_OutsideRoot_StepsUpFromBase` (`PrintMark-LinkTargets-ExternalOutsideRoot`): a theory of root
  folders and paths one and two levels up (and from a folder below the root) gives the RFC 3986 result.
- `LinkTargets_MakeUrl_BaseWithoutTrailingSlash_IsAFolder`: a base address without a trailing slash is a folder, so
  stepping up leaves its last name.
- `LinkTargets_MakeUrl_AboveHostRoot_IsClampedAtTheRoot`: steps above the host root stop at the root, with no error.
- `LinkTargets_MakeUrl_OnlyStepsUp_IsTheParentFolder`: `..` and `../..` are the parent folders of the base address.
- `LinkTargets_MakeUrl_RootAboveScopeBase_GivesNoAddress`, `LinkTargets_MakeUrl_PathIsTheRootFolder_GivesNoAddress`: a
  root folder above the base folder of the scope with a path not under it, and the root folder itself, give no address.
- `LinkTargets_MakeUrl_OutsideRootWithFragment_KeepsEncodedFragment`,
  `LinkTargets_MakeUrl_OutsideRootWithColon_StaysAPath`, and
  `LinkTargets_MakeUrl_BackslashPath_ResolvesLikeSlashesOnWindows` (checked on Windows only, where the backslash
  separates folders): the fragment is kept and encoded, a colon in a name cannot make a scheme, and a backslash path
  resolves like the slash path.
- `LinkTargets_Parse_OutsideFolderThroughScope_MakesAddressWithoutOpeningTheFile`: through a contained scope whose
  policy blocks links and refuses paths outside it, and through a trusted scope, with the target present or absent, a
  link outside the project folder gets its address with no exception and no diagnostic in strict mode: only the address
  is made, the file is never opened.
- `LinkTargets_MakeUrl_DotSegmentsInRootOrPath_AreNormalized`: a root folder or a path with dot segments gives the same
  address as the plain spelling.
- `LinkTargets_MakeUrl_DotSegmentsLeavingRoot_ResolveAgainstBase`: a path that leaves the root folder through dot
  segments resolves against the base address.
- `LinkTargets_MakeUrl_FragmentWithReservedCharacters_IsEncoded`: a space, number sign, question mark, ampersand, slash,
  and non-ASCII letter in the fragment are percent-encoded.
- `LinkTargets_MakeUrl_BaseUrlWithQueryOrFragment_GivesNoAddress`: a base address with a query or a fragment is not
  valid and gives no address.
- `LinkTargets_MakeUrl_SpecialCharactersAndEscapingPaths_EscapedOrResolved`: a space in a segment is escaped, a path
  that climbs out of the folder is the folder above the base address, and an empty path gets no address.
- `LinkTargets_IsValidBaseUrl_Text_AcceptsWebAddressesOnly`: web addresses without a query or fragment are accepted;
  other schemes, relative text, addresses with a query or fragment, and null are not.
- `LinkTargets_ForNames_Settings_AreKept`: the base address, root folder, and strict setting are read back, and the
  targets without file knowledge have none of them.
- `LinkTargets_ForNames_DocumentWide_DefaultsOnAndCanBeTurnedOff` (`PrintMark-LinkTargets-DocumentWide`): the
  document-wide anchor rule is on unless the factory is told otherwise, and on for the targets without file knowledge.
- `LinkTargets_ForNames_FirstAnchorWins_DefaultsOffAndIsKept` (`PrintMark-LinkTargets-FirstAnchor`): the first-anchor
  setting is off unless the factory is told otherwise, is read back when set, and is off for the targets without file
  knowledge.
- `LinkTargets_ForNames_NullSources_ThrowsArgumentNullException`: a missing list of inputs is rejected.
