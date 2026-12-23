### BuiltInTheme Verification

This document describes the unit-level verification strategy for the `BuiltInTheme` unit.

#### Verification Approach

The unit is verified by unit tests in `Theming/BuiltInThemeTests.cs` that create the default theme and assert on its
values: page dimensions, typography, colors, running text, bundled families, defaults of every kind of content, and
repeatability. The `Theme` unit and its `Rgb` contrast function are documented dependencies and are used for real. The
theme file of the unit (`BuiltInThemeYaml`) is verified by reading it through `ThemeLayers` and `ThemeBinder`, the
units that consume it, and comparing the result with the theme that `Create` returns; no other collaborator is used.
Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A wrong page dimension or margin, a page size outside Letter and A4
that is accepted, a heading that does not shrink, a code face that is not fixed-pitch, a text color below the contrast
threshold, an unbundled family, header or footer text that is wrong or outside the margins, a value that differs between
two calls for the same page size, a difference between the two paper sizes other than the page, a content default that
is missing or unreadable, a theme file that has a problem or that differs from the theme made in code, or a theme file
that gives the cover or the table of contents a header or footer, or a body page none, is a failure.

#### Test Scenarios

- `BuiltInTheme_Create_PageSize_HasPaperDimensionsAndContentArea`: Letter is 612 by 792 points and A4 is 595.28 by
  841.89 points, with the matching content area.
- `BuiltInTheme_Create_PageSize_HasOneInchMargins`: the margins are 72 points on every side for both sizes.
- `BuiltInTheme_Create_UndefinedPageSize_ThrowsArgumentOutOfRangeException`: the extremes of the integer range, -1, 2,
  and 99 are rejected.
- `BuiltInTheme_Create_PageSizes_DifferOnlyInPage`: every field other than the page is equal for A4 and Letter, and the
  A4 theme with the Letter page equals the Letter theme.
- `BuiltInTheme_Create_Headings_AreBoldAndShrinkWithLevel`: six bold heading styles with strictly decreasing sizes that
  never fall below body size.
- `BuiltInTheme_Create_BodyAndCode_UseSansAndFixedPitchWithReadableSpacing`: body text is sans-serif and code is
  fixed-pitch, each with a positive size and a line height above one.
- `BuiltInTheme_Create_ListBullets_AreDistinctForThreeLevels`: at least three non-empty, different bullets.
- `BuiltInTheme_Create_Options_AreUnnumberedHeadingsAndLeftAlignedBody`: headings are unnumbered and body is left
  aligned.
- `BuiltInTheme_Create_SamePageSizeTwice_GivesEqualValues`: two calls for the same size give equal values in every
  field.
- `BuiltInTheme_Create_TextColors_MeetAccessibleContrast`: body, heading, code, running, quotation, and link colors have
  a contrast ratio of at least 4.5 against white, and the code text against its panel.
- `BuiltInTheme_Create_Furniture_HasTitleHeaderAndPageFooter`: the header is the title and the footer is "Page N of M".
- `BuiltInTheme_Create_Furniture_SitsInsideTheMargins`: both distances from the page edge are positive and smaller than
  the margins.
- `BuiltInTheme_Create_TextStyles_UseBundledFamilies`: every text style names a bundled family; code and inline code use
  the fixed-pitch family and body text uses the sans-serif family.
- `BuiltInTheme_Create_ContentStyles_ProvideReadableDefaultsForEveryKindOfContent`: table text follows the body family,
  the table, caption, and admonition text reaches 4.5 to 1 on its background, figures are centered with the caption
  below, typography is the standard one, bookmarks are on, the signatory groups and revision columns are the standard
  ones, and the five kinds of admonition are styled.
- `BuiltInTheme_ThemeFile_BoundAsTheme_EqualsCodeBuiltTheme`: the theme file bound as a theme gives no problem and has
  the body, headings, code, inline code, link, quotation, list, rule, running text, distances, page, heading numbering
  switch, and typography of the theme that `Create` returns for Letter.
- `BuiltInTheme_ThemeFile_Text_IsAValidThemeFileNamedDefault`: the text reads as a theme file without a problem, its
  name is `default`, and the tree has styles and page templates.
- `BuiltInTheme_ThemeFile_PageTemplates_PutFurnitureOnBodyPagesOnly`: the default and body templates have the title as
  header and "Page N of M" as footer, the cover and table of contents have none, the part templates are body, cover, and
  toc, and the default template is Letter.
- `BuiltInTheme_ExtendsDefault_ThemeText_InheritsEveryValueItDoesNotGive`: a theme text that declares `extends: default`
  goes through the layering and binding, changes the body size and a heading color, and has the built-in value of every
  other section and the four built-in page templates.
- `BuiltInTheme_Create_TocStylesAndCodeTokens_ProvideReadableDefaults`: the table of contents title and entry styles
  follow the heading and body styles, level 1 entries are bold, and the code text and every code token color reach 4.5
  to 1 on the code background of the theme.
- `BuiltInTheme_PageMasters_ContentLikePartsUseBodyAndLandscapeIsThemeDefined`: the built-in file defines only the
  default, body, cover, and toc masters and names body for content parts; a theme adds a landscape master that swaps the
  page size and keeps the header and footer of the default, and an appendix master that inherits body and changes one
  margin.
- `MarkdownStyle_Defaults_AreTheDocumentedValues` and
  `MarkdownStyle_BuiltInThemeFile_BindsToTheNewValuesOfTheBuiltInTheme` (`PrintMark-BuiltInTheme-MarkdownStyles`): the
  built-in theme has bold terms, a 24 point indent, the ballot boxes, and scripts at 0.7 of the size raised by 0.35 and
  lowered by 0.15, and the built-in theme file binds to the same values.
