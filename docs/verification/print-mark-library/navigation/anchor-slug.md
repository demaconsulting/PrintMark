### AnchorSlug Verification

This document describes the unit-level verification strategy for the `AnchorSlug` unit.

#### Verification Approach

The unit is verified by unit tests in `Navigation/AnchorSlugTests.cs` that call `AnchorSlug.Slug`,
`AnchorSlug.SplitCustomId`, and `AnchorTable` directly with heading texts and assert on the anchors, destinations, and
lookups they return. The unit has no dependencies other than the .NET base class library, so nothing is mocked. Letters
outside the basic Latin range are built from their code points so that the tests do not depend on how the source file
is encoded.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. An anchor that differs from the GitHub rules, a repeat that is not
numbered or is numbered across files, an identifier that is not split off or is used twice in a file, a lookup that
fails for a spelling the unit promises to find, or a destination name that is not unique across files is a failure.

#### Test Scenarios

- `AnchorSlug_Slug_HeadingText_FollowsGitHubRules`: punctuation is dropped, spaces become hyphens without merging,
  underscores are kept, digits are kept, text with nothing to keep gives the fallback, and inline code marks are gone.
- `AnchorSlug_Slug_NonAsciiLetter_IsKeptInLowerCase`: an upper case letter outside basic Latin is kept in lower case.
- `AnchorSlug_Slug_CombiningMark_IsKept`: a combining mark after a letter is kept.
- `AnchorSlug_Slug_NothingToKeep_GivesFallbackAnchor`: text of only punctuation gives the fallback anchor.
- `AnchorSlug_Slug_NullText_ThrowsArgumentNullException`: a null text is rejected by both text functions.
- `AnchorSlug_SplitCustomId_TrailingAttribute_IsSplitOff`: an identifier is split from the end of the text, also when
  more attributes follow, and braces that are not an identifier stay in the text.
- `AnchorSlug_Add_RepeatedText_NumbersTheRepeats`: three headings with one text get `intro`, `intro-1`, and `intro-2`,
  the destinations start with the prefix, `First` is the first one, and the numbered anchor is found.
- `AnchorSlug_Add_SameTitleInTwoFiles_HasNoSuffix`: the same title in the tables of two files gets no suffix in either.
- `AnchorSlug_Add_CustomIdentifier_ReplacesSlugButSlugStillResolves`: the identifier is the anchor, the text loses it,
  and the identifier, the automatic anchor, and another case all find the heading, while an unknown anchor does not.
- `AnchorSlug_Add_RepeatedCustomIdentifier_FallsBackToAutomaticAnchor`: a second heading with the same identifier gets
  its automatic anchor.
- `AnchorSlug_DestinationName_PrefixAndAnchor_AreJoinedPerFile`: destination names join prefix and anchor, differ
  between files for the same anchor, and a file without a heading has no first destination.
