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
- `AnchorSlug_Slug_SupplementaryAndEnclosingCharacters_AreKept`: a letter, a digit, an ideograph, and a mark outside the
  Basic Multilingual Plane, and an enclosing mark, are kept whole.
- `AnchorSlug_Slug_SupplementarySymbol_IsDroppedWhole`: an emoji between two letters is dropped without leaving half of
  a surrogate pair.
- `AnchorSlug_Slug_NothingToKeep_GivesFallbackAnchor`: text of only punctuation gives the fallback anchor.
- `AnchorSlug_Slug_NullText_ThrowsArgumentNullException`, `AnchorSlug_Add_NullText_ThrowsArgumentNullException`: a null
  text is rejected by the text functions and by the table.
- `AnchorSlug_SplitCustomId_TrailingAttribute_IsSplitOff`: an identifier is split from the end of the text, also when
  more attributes follow, and braces that are not an identifier stay in the text.
- `AnchorSlug_SplitCustomId_OtherBraces_AreHeadingText`: braces inside the text, an attribute without an identifier, an
  empty identifier, and an unclosed brace give no identifier and stay in the text.
- `AnchorSlug_SplitAttributes_AttributeBlock_IsSplitOff` (a theory): the dash, `.unnumbered`, an identifier with two
  classes, a block with no space before it, and a class with pairs (one quoted with a space) give the text before the
  block and the identifier, the classes, and the pairs in order.
- `AnchorSlug_SplitAttributes_NotAttributes_AreText` (a theory): `{Placeholder}`, a block with a word, `{}`, `{.}`,
  `{#}`, an invalid class, an unclosed quote, a text without braces, and an open brace give the text unchanged and no
  attributes.
- `AnchorSlug_TryParseAttributes_Dash_OnlyWhenAllowed`: a lone dash is the class unnumbered for a heading and not an
  attribute for a span; a class, an identifier, and a pair are read for a span.
- `AnchorSlug_Add_Attributes_AreReturnedAndKeptOutOfTheAnchor`: the anchors of `Preface {-}` and `Notes {#my-notes
  .unlisted}` are `preface` and `my-notes`, the text is without the block, the attributes are handed back, and the older
  `{#loose some more words}` still names the heading with no attributes.
- `AnchorSlug_SplitAttributes_NullText_ThrowsArgumentNullException`: a null text is rejected by both functions.
- `AnchorSlug_Add_RepeatedText_NumbersTheRepeats`: three headings with one text get `intro`, `intro-1`, and `intro-2`,
  the destinations start with the prefix, `First` is the first one, and the numbered anchor is found.
- `AnchorSlug_Add_SameTitleInTwoFiles_HasNoSuffix`: the same title in the tables of two files gets no suffix in either.
- `AnchorSlug_Add_HeadingWithCustomIdentifier_StillCountsInTheNumbering`: a heading with an identifier still counts as a
  repeat, so the third `Intro` is `intro-2`.
- `AnchorSlug_Add_CustomIdentifier_ReplacesSlugButSlugStillResolves`: the identifier is the anchor, the text loses it,
  and the identifier, the automatic anchor, and another case all find the heading, while an unknown anchor does not.
- `AnchorSlug_TryFind_UnknownAnchor_IsNotFound`: an anchor that no heading has is not found.
- `AnchorSlug_Add_RepeatedCustomIdentifier_FallsBackToAutomaticAnchor`: a second heading with the same identifier gets
  its automatic anchor.
- `AnchorSlug_Add_CustomIdentifierBeforeSameAutomaticSlug_KeepsAnchorsUnique`: a heading whose automatic anchor equals a
  custom identifier of an earlier heading gets a numbered anchor, and the two destinations differ.
- `AnchorSlug_Add_CustomIdentifierOfEarlierAutomaticAnchor_FallsBackToFreeAnchor`: a custom identifier that an earlier
  automatic anchor owns gives a free numbered anchor.
- `AnchorSlug_Add_MixedCustomAndAutomaticHeadings_AllDestinationsAreUnique`: a mixed list of headings with custom
  identifiers and repeats never gives one destination twice.
- `AnchorSlug_DestinationName_PrefixAndAnchor_AreJoinedPerFile`: destination names join prefix and anchor, differ
  between files for the same anchor, and a file without a heading has no first destination.
- `AnchorSlug_First_FirstHeadingOrNone`: the first destination is that of the first heading added, whatever its anchor.

The attribute block is in `Navigation/AnchorSlugAttributeTests.cs`:

- `AnchorSlug_SplitAttributes_TrailingBlock_GivesTextIdentifierAndClasses` and
  `AnchorSlug_SplitAttributes_NullText_ThrowsArgumentNullException` (`PrintMark-AnchorSlug-HeadingClasses`):
  `{.appendix}`,
  `{#id .appendix}`, `{.appendix #id}`, and `{#x .a .b key=value}` give the text without the block, the identifier, and
  the classes in order; `{width=50%}` is an attribute block that is split off, `{#}`, `{note}`, braces inside the text,
  and a text without braces are unchanged; and a null text is refused.
- `AnchorSlug_Add_HeadingWithClass_HasTheSlugOfItsTextAndReportsTheClasses` (`PrintMark-AnchorSlug-HeadingClasses`): a
  heading with a class has the slug of its text, a repeat is numbered as before, an identifier next to a class names the
  heading, and the classes are reported.
