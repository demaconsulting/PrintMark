### StructureTagger

![Rendering Structure](RenderingView.svg)

The StructureTagger unit builds the logical structure of the tagged PDF file. Its source file is
`Rendering/StructureTagger.cs`.

#### Purpose

The children of a structure element in a tagged PDF file are recorded in the order they are created, and an element can
only get children while it is open. Layout describes the structure of each box as a node with its ancestors; the unit
keeps the matching PDF elements open exactly as long as the drawn content needs them, so the structure of the file
follows the reading order and an element that spans lines or pages stays one element.

#### Data Model

An instance belongs to one PDF document and is not thread safe. It holds the structure builder of the document, the
document element (opened by the constructor), and the list of the currently open elements below it, each paired with the
structure node it was created for, outermost first. `OpenCount` reports the length of that list. Nodes are compared by
reference, which is the identity that layout gives them. Two more collections belong to the tables: the **parked cells**
(a dictionary from the node of a table cell to its element, for a cell that was left while its row is still open) and
the **table audit** (for every table element that was begun, its node and the column count of each of its row
elements).

| Node kind | Standard type |
| --- | --- |
| Heading | `H1` to `H6` by the outline depth (see below) |
| Paragraph | `P` |
| List | `L` |
| List item | `LI` |
| Label | `Lbl` |
| List body | `LBody` |
| Block quotation | `BlockQuote` |
| Code block | `Code` |
| Division (a note box) | `Div` |
| Link | `Link` |
| Table | `Table` |
| Table head, table body | `THead`, `TBody` |
| Table row | `TR` |
| Table header cell | `TH` |
| Table data cell | `TD` |
| Caption | `Caption` |
| Figure | `Figure` |
| Formula (an equation) | `Formula` |
| Table of contents | `TOC` |
| Table of contents item | `TOCI` |
| Note (a footnote) | `Note` |
| Reference (the number of a footnote in the text) | `Reference` |

A footnote is a `Note` directly in the document element, with a `Lbl` (that holds a `Link` back to the reference) and
the elements of its blocks; the number in the text is a `Reference` that holds a `Link` to the note, in the element of
the block that holds the text. The notes of a page are drawn after its body, so they stand at the end of the page in the
structure. Every `Note` element has an identifier (`/ID`, `pm-fn-N`), as PDF/UA requires; the second and later element
begun for the same note take it with a counter (`pm-fn-N-2`), so no identifier is used twice. A note that continues on
the next page is entered again there: when the page that continues it also has body text the element is ended in between
and a second `Note` element (without label) holds the rest, and a page that holds only the rest keeps the open element.

A table row is drawn line by line, cell by cell, and a row that a page break cuts is entered again on the next page with
only the cells that continue. Ending the element of a cell as soon as another cell is entered would make the continuing
cell a second `TD` of the row, so a row would span one more column than the others (the accessibility finding PM0011 on
a well-formed table, issue 77). A cell element that is left is therefore **parked** instead of ended: it stays open, and
entering its node again takes the parked element up, so a cell is one element however many pages its text runs over. A
parked cell ends when its row (`TR`) is closed, before the row itself, and `Finish` ends any that are left. PdfKit
accepts several open sibling elements under one parent; the children of the row are the cells in the order they were
begun, and layout makes that the order of the columns (see `BlockLayouter`: every cell is anchored in the first line of
its row).

#### Key Methods

##### StructureTagger.Enter(node)

Makes the element of the node the innermost open element. The path of the node (`PathFromRoot`, outermost first) is
compared with the open elements from the outside in; the open elements after the shared part are ended, innermost first;
the missing elements of the path are begun from the outermost inwards, each as a child of the previous one (the first as
a child of the document element). Each element that is begun gets the details of its node: a table header cell is marked
as the head of its column (scope column), a cell whose node spans more than one column records the number of columns it
spans, a figure gets the alternative text of its node, and a formula gets the TeX text of its node (the `Alt` of the
node) as its alternate description and as its replacement text (`ActualText`), because an equation is drawn as glyphs of
a math font that cannot be read back as the text that the author wrote, and PDF/UA requires an alternate description for
a formula. An inline equation is a `Formula` inside the element of its text: the paragraph, the heading, the table cell
(`TH` or `TD`), the caption, the label (`Lbl`) of a definition term, or the link (`Link`) when it is in link text; a
display equation is a `Paragraph` element that holds the `Formula` and the text of its number. A formula whose parent is
a link is entered while the link is open (the open path is shared), so the link stays one element when its text goes on
after the equation, and the clickable area of the link that the renderer adds for the equation (`AddLinkArea`) finds the
element open. Returns the element of the node, to tag the content with. Entering the node that is already innermost
creates nothing. A cell element that was parked is resumed (the same element, not counted again); a cell that is left is
parked, and the end of a row ends the parked cells of that row first.

##### StructureTagger.InconsistentTables()

The table audit. Whenever an element is begun the tagger counts what the accessibility checker counts: a begun `Table`
starts a new entry, a begun `TR` adds a row to the last entry, and a begun cell (`TD` or `TH`) adds the columns it spans
(at least 1) to the last row. A resumed cell is not counted again. The method returns, in the order the tables were
begun, a `TableLocation` (the source file name and line that layout gave the table node) for each table whose rows do
not all have the same count; it is empty for a well-formed file. The checker reports such a table without a page or an
object, so this is the only way to say which table it is; the compiler gives these places to the findings (see
`PrintMarkCompiler.CheckAccessibility`). A table that has no source (a generated table) is listed with no file name and
line 0.

##### StructureTagger.TypeOf(node)

The mapping of the table above. A heading takes its type from the outline depth that layout computed (one level below
the nearest earlier heading with a smaller written level, so never skipping a level and starting at 1), limited to 6; a
heading node without an outline depth falls back to the level as written. The visual size of a heading is not affected,
because layout chooses it from the level as written. Accessibility checkers require that the first heading is level 1
and that a heading is never more than one level deeper than the one before it, which is why the tags follow the outline.

##### StructureTagger.AddLinkArea(page, link, area, uri, description)

Adds a link annotation with the address and the description to the page and makes it part of the element of the link,
but only while that element is open (the text of the link was just drawn). Returns `false` and adds nothing when the
element is not open.

##### StructureTagger.AddDestinationArea(page, link, area, destination, description)

The same for a link that jumps to a named destination inside the document: adds a link annotation that goes to the named
destination, with the description, to the page and makes it part of the element of the link while that element is open;
returns `false` and adds nothing when the element is not open.

##### StructureTagger.Finish()

Ends all open elements, any parked cells that are left, and then the document element, so that the document can be saved
(saving requires that no element is open).

#### Error Handling

Null arguments raise `ArgumentNullException`; a node of an unknown kind raises `ArgumentOutOfRangeException` from
`TypeOf` (and therefore from `Enter`) instead of being tagged by guesswork. Calling `Enter` after `Finish` is a misuse
that PdfKit rejects with its own exception, which is not caught.

#### Dependencies

- **PageLayout** (Layout): `StructureNode` and `StructureKind`.
- **PdfKit** (Shared Package): the structure builder, element builders, standard structure types, table scope and cell
  span, alternate descriptions, and link annotations (to addresses and to named destinations).

#### Callers

`PdfRenderer` creates one tagger per rendering and calls `Enter` before each stretch of content, `AddLinkArea` or
`AddDestinationArea` for each link area, and `Finish` after the last page; it then returns `InconsistentTables()` with
the file.
