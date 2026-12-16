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
`Navigation/MarkdownParserLinkTests.cs`; both are evidence for those units and not repeated here.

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
the number gap and the widest number plus 0.6 em, a page label that does not end at the right edge of the content, a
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
- `NavigationSubsystem_Parse_FileOutsideDocumentWithoutBase_ReportsAndKeepsTheLinkText`,
  `NavigationSubsystem_Parse_FileOutsideRootFolder_ReportsAndKeepsTheLinkText`: with no base address, and with a file
  outside the root folder under a base address, the link is reported with PM0006 and the text of the link stays in the
  paragraph; a link to a file inside the root folder of the same document gets its address.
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
  outline entry that the project does not leave out of the contents (the maintenance procedure leaves out two), and the
  number of links in the text that the sample is known to have.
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
- `NavigationSubsystem_Toc_NumberGap_AlignsTitles` (`PrintMark-Navigation-TocNumberGap`): with the contents gaps 40 and
  60 points, the title of a first-level entry starts 40 points and that of a second-level entry 14 plus 60 points from
  the left margin, the continuation line of a long title starts in the same column, and every page label ends at the
  right edge of the content.
- `NavigationSubsystem_Toc_NumberGap_BelowTheMinimum_StartsTitlesAfterTheWidestNumber`
  (`PrintMark-Navigation-TocNumberGap`): for gaps of 2, 10, 40, and 60 points with one-, two-, and three-digit numbers,
  every title starts at the left margin plus the larger of the gap and the widest number of the level plus 0.6 em
  (within 0.01 point), the continuation lines of a long title start in that column, and every page label ends at the
  right edge of the content (within 0.01 point).
