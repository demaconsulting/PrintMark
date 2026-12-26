## Navigation Verification

This document describes the subsystem-level verification strategy for the Navigation subsystem.

### Verification Approach

The subsystem is verified by integration tests whose names start with `NavigationSubsystem_`. They exercise the
`AnchorSlug` and `LinkTargets` units together with the stages that use them, the way the compiler does, and read the
results at the level where the reader sees them:

- `Navigation/NavigationSubsystemTests.cs` parses small multi-file documents with link targets to prove anchors,
  links between files, links to files outside the document, and the reporting of missing targets, and compiles a project
  with a table of contents and lists of figures and tables to a PDF file that is read back.
- `Navigation/NavigationLayoutTests.cs` and `Navigation/CaptionDestinationTests.cs` lay documents out and assert on the
  destinations, outline, link nodes, and navigation marks of the page layout.
- `Navigation/NavigationRenderingTests.cs` compiles documents and reads the PDF file back with the PDF library:
  outline, named destinations, and link annotations.
- `Navigation/TocLayoutTests.cs`, `Navigation/TocSettlingTests.cs`, and `Navigation/TocRenderingTests.cs` lay out and
  render parts with a table of contents or lists, covering the entries, columns, leaders, page labels, settled numbers,
  and the structure and links in the file.
- `Navigation/SampleProjectTests.cs` compiles the sample projects of the repository and checks the bookmarks, the
  contents page, and the links.

The behavior of the subsystem is implemented by the parser, the layout stage, and the renderer as well as by its own
units, and those documented dependencies are used for real. Nothing is mocked. The binding of the `navigation` keys of a
theme file (bookmark and contents settings and their diagnostics) is verified with the theme binder in
`Navigation/ThemeNavigationTests.cs`, and the link resolution of the parser itself in
`Navigation/MarkdownParserLinkTests.cs`; both are evidence for those units and not repeated here, except that the
binding of the connector style, the leader map, and the number gap is a scenario of this subsystem (below), because the
subsystem requirements for them name it.

### Test Environment

The tests create scratch folders for the projects they compile and remove them when they finish. The sample project
tests read the `samples` folder of the repository. They are the declared acceptance evidence, so a checkout without
that folder is a setup error: the tests fail with a message that names the missing prerequisite, and
`NavigationSubsystem_SampleProject_Prerequisite_IsPresentInTheCheckout` states the prerequisite as a test of its own.
They never pass silently without the samples.

### Acceptance Criteria

All scenarios below pass on every target framework. A link that goes to the wrong heading or file, a broken link that is
not reported, a warning that is not an error in strict mode, a heading or caption without a destination, a bookmark with
the wrong title, nesting, or page, a list that misses a caption, a page label in a table of contents that differs from
the real label of the page, a title of the contents (or a continuation line of it) that does not start at the larger of
the number gap and the widest number plus one space, a page label that does not end at the right edge of the content, a
connector hairline or a leader that is not where the theme states, a
table that cannot settle without a report, a file that fails the accessibility check, or
output that differs between two compilations of the same input is a failure.

### Test Scenarios

#### Anchors and Links

- `NavigationSubsystem_Parse_Headings_GetGitHubAnchorsWithNumberedRepeatsAndCustomIds`: GitHub anchors, numbered
  repeats within a file but not across files, a custom identifier, and a link by the automatic anchor of a heading that
  has an identifier.
- `NavigationSubsystem_Compile_CustomIdentifier_NamesTheDestination`: both spellings of an anchor reach the destination
  that the identifier names, and the outline shows the heading text without the identifier.
- `NavigationSubsystem_Parse_LinksBetweenFiles_ResolveToHeadingDestinations`: links by anchor, to a file, and within a
  file, written relative to a file in another folder.
- `NavigationSubsystem_Compile_CrossFileLink_GoesToNamedDestinationOnTheRightPage`: a link to a heading of another file
  is an internal link annotation to the named destination on the right page, and the file is accessible.
- `NavigationSubsystem_Layout_LinkToDestination_HasNodeWithDestination`: a link to a destination becomes a link node
  with the destination and no address.
- `NavigationSubsystem_Parse_FileOutsideDocument_BecomesAddressOrWarning`: an address under the base address, or a
  report and plain text without one.
- `NavigationSubsystem_Parse_FileOutsideDocumentWithoutBase_ReportsAndKeepsTheLinkText`: with no base address the link
  is reported with PM0006 and the text of the link stays in the paragraph.
- `NavigationSubsystem_Parse_FileOutsideRootFolder_ResolvesAgainstBase`: a file outside the root folder gets an address
  that steps up from the base address, like a file inside the root folder gets one under it, and nothing is reported.
- `NavigationSubsystem_Parse_TargetWithoutAddress_WithBaseUrl_DoesNotAskToSetIt`: the project folder itself has no
  address; PM0006 names `link-base-url` only when none is set.
- `NavigationSubsystem_Parse_RelativePathWithDotSegments_ResolvesAgainstTheLinkingFile`: paths with `./` and `..`
  segments resolve against the folder of the linking file.
- `NavigationSubsystem_Parse_LinkToFileWithoutAnchor_GoesToTheFirstHeadingOfThatFile`: a link to a file goes to its
  first heading, and a link to a file with no heading is reported.
- `NavigationSubsystem_Parse_MissingTarget_WarnsAndStrictModeReportsError`: three kinds of missing target give PM0028 as
  warnings, and as errors in strict mode.
- `NavigationSubsystem_Parse_MissingTarget_KeepsTheOriginalLinkText`: the text of each broken link is in the paragraph,
  in lenient and in strict mode.

#### Destinations and Bookmarks

- `NavigationSubsystem_Layout_Headings_DefineOneDestinationEach`: one destination for each heading, on its page, at the
  line of its text.
- `NavigationSubsystem_Layout_HeadingWithoutAnchor_GetsGeneratedDestination`: a heading that the parser did not make
  gets a generated destination.
- `NavigationSubsystem_Captions_Table_CaptionAbove_DefinesDestinationAtCaption`: a destination for each table
  caption, at the caption line.
- `NavigationSubsystem_Captions_FigureAndTable_AreCountedSeparately`: figures and tables are counted in series of their
  own.
- `NavigationSubsystem_Captions_Figure_CaptionBelow_DefinesDestinationAtPicture`: the destination of a figure with its
  caption below is at the picture.
- `NavigationSubsystem_Captions_Rows_CarryLabelAndText`: navigation marks carry the printed label and the plain text.
- `NavigationSubsystem_Compile_Navigation_IsDeterministic`: two compilations give the same bytes, also when the files
  have other names.
- `NavigationSubsystem_Parse_DestinationNames_AreUniqueAndIndependentOfFileNames`: the destination names of the
  headings of two files with the same headings are all different, and the same content under other file names gives
  the same names.
- `NavigationSubsystem_Layout_NumberedHeadings_OutlineHasNumberAndText`,
  `NavigationSubsystem_Layout_UnnumberedHeadings_OutlineHasTextOnly`: the outline with and without heading numbers.
- `NavigationSubsystem_Layout_BookmarkDepthAndSwitch_LimitTheOutline`: the depth and the switch of the theme limit the
  outline and not the destinations.
- `NavigationSubsystem_Compile_Headings_WriteOutlineWithNumbersAndPages`: the outline in the file has numbers, nesting,
  open state, and pages for the headings of two files.
- `NavigationSubsystem_Render_BookmarksDisabled_WritesNoOutline`: no outline when the theme turns bookmarks off, and the
  links still work.
- `NavigationSubsystem_TocRendering_Outline_HasNoTocEntry`: the table of contents is not an entry of the outline.
- `NavigationSubsystem_SampleProject_Compile_IsCleanAndNavigable`: the sample projects compile without warnings,
  pass the accessibility check, have an outline, and those with contents have a link on the contents page for every
  outline entry that the project does not leave out of the contents (the maintenance procedure and the controlled form
  leave out two each), and the
  number of links in the text that the sample is known to have.
- `NavigationSubsystem_SampleProject_ControlledForm_ShowsTheHouseLook`: a regression test of the controlled form sample
  (the system-level scenario of the sample, `PrintMark-Lib-ControlledFormSample`, cites it): strict-clean and
  accessible, the chapter numbers "1.", "1.1", and "1.1.1" in the heading, the contents, and the outline, the reference
  "Section 4", the bold centered titles of the contents, the revision history, and the signatures, a centered table
  header over right aligned data, and the labels of the signers ending at one place.
- `NavigationSubsystem_SampleProject_MaintenanceProcedure_ShowsStackedSignatoriesAndCharacterStyles`: a regression test
  of the maintenance procedure sample (no requirement of this subsystem names it; the system-level scenario of the
  sample cites it). The sample compiles with no diagnostic above information and no accessibility finding; its cover has
  the approvals with the role of its approver; its signatories part shows "Prepared by:", a signer without a role
  without a gap, and the placeholder of the empty group, has no underscore in the structure and the anchors of all five
  signers; its headings show "1 Overview" (the number apart from the title). On the contents page the titles of the
  three levels start 30, 40, and 50 points from their numbers (numbers at 72, 86, and 100 points), thirteen entries each
  end at the right edge (540 points). The header rule is a 0.75 point rule across the content, the header text ends
  above it, and the body of the page starts at the top margin (72 to 75 points) below the rule. The header labels are
  bold and their values regular at 8.5 points; on every page the footer span reads in capitals, in bold, at 85% of the
  footer size, every glyph advancing its own width plus 0.08 em (within 0.02 point), after text that is regular, 8.5
  points, and not spaced; in the body a placeholder span is italic, in the color of the mark, on a panel that covers it,
  and a unit span is in the mono face at 90% of the body size. The wrapped-title behavior of the contents is not in this
  sample (no entry wraps) and is shown by the number gap scenarios above.
- `NavigationSubsystem_SampleProject_TechnicalBuildNotes_FooterShowsTemplateIdentity`: the technical build notes sample
  compiles with no diagnostic above information, and on every page that has the footer the template number and revision
  from the constants of its theme are on a line below the confidentiality line, in the cell that is on the other side
  from "Page N of M" (the left cell on odd pages and the right cell on even pages), with the page number on the line of
  the template (the bottom of the row). This is an acceptance check of the sample; the requirements for theme constants
  are verified at the library, Theming, Layout, and Project levels.
- `NavigationSubsystem_SampleProject_FormalReport_CoverShowsHeaderAndContentsHaveNoPageLabels`
  (`PrintMark-Navigation-TocNoPageNumberLinks`): the formal report
  sample compiles with no diagnostic above information and passes the accessibility check, its cover (a `kind: cover`
  part whose template says `header: inherit` and `footer: inherit`) shows the header and footer text, the contents page
  has entries (with a connector glyph) that are each a link, and each entry (one `TOCI` structure element, read from the
  structure and not from the last character of the line) is only its glyph and a title of the outline, so no label of
  any kind (Arabic, Roman, alphabetic, or with a prefix) is part of it, the revision history and the
  signatures are not in the contents but are in the file and its outline, and the first table has the frame and column
  lines of the vertical border mode.

#### Lists and Table of Contents

- `NavigationSubsystem_Compile_ListsAndCaptions_AreNumberedAndLinked`: a project with a contents part and lists of
  figures and tables names the numbered captions, numbers listings in a series of their own, links every entry to a
  resolved destination, and is accessible.
- `NavigationSubsystem_TocLayout_ListOfTables_ShowsCaptionsWithPages`,
  `NavigationSubsystem_TocLayout_ListOfFigures_ListsFiguresWithOrWithoutNumber`,
  `NavigationSubsystem_TocLayout_NothingToList_TitleOnlyWithInfo`: the lists show captions and page labels, and an empty
  list gives its title and an information message.
- `NavigationSubsystem_TocRendering_Project_TocAndListOfTables_CompileEndToEnd`: a project with a table of contents and
  a list of tables compiles to a PDF file with the lists first, working links, and the outline.
- `NavigationSubsystem_TocLayout_Entries_ListHeadingsUpToDepth`: the headings up to the depth are listed, three by
  default.
- `NavigationSubsystem_TocLayout_Entries_ThemeDepthLimitsEntriesAndPartDepthWins`: the depth that the theme sets limits
  the entries when the part names none, and the depth of the part wins over the theme.
- `NavigationSubsystem_TocLayout_Title_DefaultsAndOverride`: the titles are Contents, List of Figures, and List of
  Tables, and a title of the part wins.
- `NavigationSubsystem_TocLayout_Title_ComesFromTheme`: the title of the theme is used when the part names none.
- `NavigationSubsystem_TocLayout_Indent_FollowsLevel`: each level is indented by the theme's indent.
- `NavigationSubsystem_TocLayout_Numbers_FormAlignedColumn`: the heading numbers of a level form a column in which the
  titles line up.
- `NavigationSubsystem_TocLayout_Leader_EndsAtOnePlaceAndLabelsAreRightAligned`: the leaders end at one place and the
  page labels are right-aligned.
- `NavigationSubsystem_TocLayout_Leader_FollowsTheme`: the leader character comes from the theme and a
  space turns the leader off.
- `NavigationSubsystem_TocLayout_LongTitle_WrapsWithLabelOnLastLine`: a long title wraps and the label is on its last
  line.
- `NavigationSubsystem_TocLayout_Entries_NeverSplitAcrossPages`: an entry never splits across pages.
- `NavigationSubsystem_TocLayout_ConsecutiveGeneratedParts_ShareAPageUnlessNewPageRequested`: generated parts share a
  page unless a new page is requested, and the content starts on a page of its own.
- `NavigationSubsystem_TocLayout_TitleAfterGeneratedPart_HasSpaceAbove`: the title of a list after another generated
  part has the space of a heading above it.
- `NavigationSubsystem_TocRendering_Structure_IsTocItemLinkAndAccessible`: every entry is a structure element holding a
  link, and the file is accessible with a contents part of two pages.
- `NavigationSubsystem_TocRendering_Links_GoToHeadingsAndCoverTheWholeEntry`: each link goes to the destination of its
  heading and covers the whole line.
- `NavigationSubsystem_TocRendering_Template_NoFurnitureByDefaultAndOverridable`: no running text by default, and a
  theme can give the page template a footer.
- `NavigationSubsystem_TocRendering_Render_IsDeterministic`: two renderings give the same bytes.

#### Page Numbers

- `NavigationSubsystem_TocLayout_PageLabels_AreThoseOfTheHeadingPages`: the label printed for an entry is that of the
  page of the heading.
- `NavigationSubsystem_TocSettling_MultiPageToc_PrintsRealLabels`: a contents part of several pages shifts the content
  and prints the real labels of all entries.
- `NavigationSubsystem_TocSettling_RomanFrontRun_ShowsArabicLabelsOfContent`: the contents pages are numbered in roman
  and list the arabic labels of the content.
- `NavigationSubsystem_TocSettling_TooFewPasses_ReportsUnstableAndStillLaysOut`: with one pass allowed the layout is
  complete (the same page count, every entry in order, a printed label on every entry, and a destination for every
  heading) and PM0029 is reported; with the default it is not.
- `NavigationSubsystem_TocSettling_SameInput_SameLayout`: the same input gives the same layout.
- `NavigationSubsystem_TocSettling_TocAfterContent_ListsAndLabelsAreRight`: a table of contents that follows the content
  lists the real labels.

#### Presentation and Exclusion

- `NavigationSubsystem_Toc_PartTocFalse_ExcludesHeadingsButKeepsLinks` (`PrintMark-Navigation-TocPartExclusion`): a part
  that is not in the contents has no entry,
  while its heading is on its page with its destination and its entry of the outline.
- `NavigationSubsystem_Toc_ProjectTocFalse_IsParsedAndKeepsLinksDestinationsAndOutline`
  (`PrintMark-Navigation-TocPartExclusion`): a project file with `toc: false` on a part is parsed into that part only
  (the other parts are listed), the compiled file has no contents entry for its heading but has the caption of its table
  in the list of tables, the outline entry of the heading, and a link from another file that goes to a resolved
  destination on the page of the heading.
- `NavigationSubsystem_Toc_NoPageNumbers_EntriesStayLinks` (`PrintMark-Navigation-TocNoPageNumberLinks`): with page
  numbers off, the entries of the contents and of a
  list of tables are only their titles, every run of an entry is part of a link whose destination is exactly that of
  its own heading or caption (the outline entry or `pm:table-1`), and in the rendered file the entries are as many link
  annotations as entries that go to resolved destinations on the pages of "Alpha" and of the table caption, with no
  entry that ends with a digit.
- `NavigationSubsystem_Toc_NumberGap_AlignsTitles` (`PrintMark-Navigation-TocNumberGap`, `-TocNumberGap-Hanging`, and
  `-TocNumberGap-PageLabels`): with the contents gaps 40 and
  60 points, the title of a first-level entry starts 40 points and that of a second-level entry 14 plus 60 points from
  the left margin, the continuation line of a long title starts in the same column, and every page label ends at the
  right edge of the content.
- `NavigationSubsystem_Toc_NumberGap_BelowTheMinimum_StartsTitlesAfterTheWidestNumber`
  (`PrintMark-Navigation-TocNumberGap`, `-TocNumberGap-Floor`, `-TocNumberGap-Hanging`, and `-TocNumberGap-PageLabels`):
  for gaps of 0, 2, 10, 40, and 60 points with one-, two-, and three-digit numbers, every title starts at the left
  margin plus the larger of the gap and the widest number of the level plus one space (within 0.01 point), the
  continuation lines of a long title start in that column, and every page label ends at the right edge of the content
  (within 0.01 point).
- `NavigationSubsystem_ThemeNavigation_TocLeaderMapAndNumberGap_AreBound` (`PrintMark-Navigation-TocNumberGap-Theme`,
  `PrintMark-Navigation-TocLeaderSpacing-Theme`): a theme file with `leader: {glyph: "-", spacing: 2pt}` and
  `number-gap: 0` binds the glyph, the spacing, and a number gap of 0; a map with a glyph only has no spacing and one
  with a spacing only has the dot; the scalar form keeps a leader without spacing; and a spacing of 3 em and one of 80
  points are errors `PM0012` of the theme file at their line that leave the default contents style.
- `NavigationSubsystem_Compile_TocConnectorLeaderAndNumberGap_FromThemeFile_ShapeTheContents`
  (`PrintMark-Navigation-TocNumberGap-Theme`, `PrintMark-Navigation-TocConnectorLine-Theme`,
  `PrintMark-Navigation-TocLeaderSpacing-Theme`): a project whose theme file states a drawn connector (1 by 8 points), a
  leader with spacing 0, and a number gap of 0 compiles to a contents page with two ticks and two stems at the indent
  of the second level, no corner glyph, titles of the second level that start 8 points after the indent, the width of
  the widest number (1.1) and one space after it, dots that are exactly one dot advance apart, three links, and nothing
  for the accessibility checker.

#### Connector and Leader

- `NavigationSubsystem_TocLayout_ConnectorLine_DrawsStemAndTickAcrossPages` (`PrintMark-Navigation-TocConnectorLine` and
  `-TocConnectorLine-Title`): a
  contents of one chapter and 90 sections over several pages with a connector of 1 point and a space of 4 points before
  the second level gives every section a tick (as long as the font size, 1 point thick, 0.26 em above the baseline of
  the first line, at the indent 14 from the margin) and a stem of the same left edge and thickness that ends at the
  lower edge of the tick (for the last section; the stem of every other section runs on to the end of its row, where the
  stem of the next section takes it up); the stem starts at the lower edge of the row above it, so that it covers the
  space of 4 points between the rows, and at the top of the row where a page begins; the title of the entry starts after
  the length; and the chapter and the title have none (there are exactly two rules for each section on each page).
- `NavigationSubsystem_TocLayout_ConnectorLine_NestedEntriesAcrossPages_BridgeTheStemAndLeaveNoOrphan`
  (`PrintMark-Navigation-TocConnectorLine` and `-TocConnectorLine-RunOn`): a contents of one chapter, 40 sections, and
  ten subsections (after every fourth section) over several pages with a connector of 1 point on levels 2 and 3 gives
  all 50 entries a tick; the stems of level 2 form one line on each page without a gap between two stems, from the first
  to the last row of the page (also through the rows of the subsections, which are crossed by exactly one stem of level
  2 from top to bottom and have a stem of level 3 that ends at their tick); the stem runs to the end of the last row of
  the first page and begins at the top of the first row of the next page; and the stem of the last section ends at its
  tick, above the row of the subsection after it.
- `NavigationSubsystem_ThemeNavigation_TocConnectorStyle_IsBoundAndChecked`
  (`PrintMark-Navigation-TocConnectorLine-Theme`): a theme file binds `style: line` with the default width (0.5 point),
  length (the size of the entry), and levels (2 to 6), with a color, a width of 0.75 point, a length of 9 points, and
  the level 2, and the style `glyph` equal to a connector without the key; a glyph with the style line, a width with a
  glyph connector, a width of 9 points, and the style `curve` are four errors `PM0012` of the theme file at their line,
  each leaving no connector.
- `NavigationSubsystem_TocLayout_LeaderSpacing_EndsTogetherOnEveryPage` (`PrintMark-Navigation-TocLeaderSpacing` and
  `-TocLeaderSpacing-End`): a
  contents of 120 entries with the leader `{glyph: ".", spacing: S}` for S of 0 and 5 points has on every entry one run
  of dots whose letter spacing is the pitch less the advance of a dot (the pitch is the larger of S and the advance),
  whose width is the number of dots times the pitch, and that ends 6 points before the widest label (one and two
  digits), on every page; every label ends at the right edge of the content.
- `NavigationSubsystem_TocLayout_LeaderSpacing_WrappedEntries_EndOnTheLastLine`
  (`PrintMark-Navigation-TocLeaderSpacing`, `-TocLeaderSpacing-End`, and `-TocLeaderSpacing-WrappedEntries`): a contents
  of one short entry and two entries of thirty words that wrap over several lines, with the leader
  `{glyph: ".", spacing: S}` for S of 0 and 5 points, has the leader and the page label on the last line of each entry
  only (no earlier line has a leader or a label), the leader of every entry (one dot or more) is as wide as its dots
  times the pitch, ends 6 points before the widest label at the same x, the label ends at the right edge, and all lines
  of an entry start at the same x.
- `NavigationSubsystem_SampleProject_TypesetHandbook_ShowsTheFidelityPolishFeatures`
  (`PrintMark-Navigation-TocConnectorLine-Theme`): the typeset handbook sample compiles in strict mode with no
  diagnostic and no accessibility finding. Its contents title is in small capitals (20 and 16 points) at the same
  baseline as the titles of its chapters (the space before is kept at the top of the page), the second level is in
  capitals of 82% of the size, ten entries have a tick of 8 by 0.5 points and a stem (four of the second level at the
  indent 14, six of the third at 28; the stems of the entries that another of their level follows also run through the
  three rows of their children, 13 stems in all) and no corner glyph is written, the titles start after the connector
  and one space after the widest number of their level (the number gap is 0), the leader dots of an entry are one dot
  advance apart and end at one place on every line, a character style in the text is in capitals of 85% of the size, and
  the rows of a signer are 13 plus 4 points apart.

#### Appendices

- `NavigationSubsystem_Appendices_HeadingClass_KeepsAnchorsAndLinkTargets` (`PrintMark-Navigation-HeadingAttributes`, in
  `Navigation/NavigationSubsystemAppendixTests.cs`): headings with `{.appendix}` and `{#sec:tools .appendix}` have the
  anchors `limits` and `sec:tools` and the destinations of those, the three links that name them (two by the anchor, one
  to a heading without a class) go to the destinations, and no link is reported.
- `NavigationSubsystem_SampleProject_TechnicalBuildNotes_AppendicesAreLetteredInContentsAndOutline`
  (`PrintMark-Navigation-HeadingAttributes`, in `Navigation/SampleProjectTests.cs`): the build notes sample compiles
  without a report, its outline ends with "Appendix A Pinned toolchain", "A.1", "A.1.1", "A.2", "Appendix B Calibration
  limits", "B.1", and "B.2", and its contents list the appendices.
