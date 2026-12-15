### PageNumbering

![Layout Structure](LayoutView.svg)

The PageNumbering unit writes page numbers in the style of a page run. Its source file is `Layout/PageNumbering.cs`.

#### Purpose

A page is numbered in the form that its numbering run asks for: digits in the body, Roman numerals in the front matter,
letters in appendices. The printed number (the field `{page}` of the page furniture and of the table of contents) must
have the same form as the label that a PDF reader shows for the page, which PdfKit writes from the same style. The unit
holds the one function that writes a number, so that both agree.

#### Data Model

The unit is a static class without state. It uses the enumeration `PageNumberStyle` of the project (arabic, lower and
upper Roman, lower and upper alpha) and one table of the Roman digits from 1000 down to 1 (`m`, `cm`, `d`, `cd`, `c`,
`xc`, `l`, `xl`, `x`, `ix`, `v`, `iv`, `i`). The highest number that is written as a Roman numeral is 3999.

#### Key Methods

##### PageNumbering.Format(style, number)

Writes `number` (one or more) in `style` without a prefix, using the invariant culture. Arabic gives the decimal digits.
Lower Roman gives the numeral by subtracting the largest digit from the table until nothing is left; upper Roman is the
same text in upper case. Lower alpha gives the letter of the number (`a` to `z`) repeated for each full run of 26, so 27
is `aa`, 28 is `bb`, and 54 is `bbb` (the letter repeats, it does not count in base 26, which is the form of the PDF
alpha page labels); upper alpha is the same in upper case. A number below one, or above 3999 for a Roman style, is
written in decimal digits. Postcondition: the result is never empty and depends on the arguments only.

#### Error Handling

N/A - the function is total: every style and every number gives a text, and a number that a style cannot express falls
back to decimal digits instead of failing, so that a page is never left without a number.

#### Dependencies

- **ProjectFile** (Project): the `PageNumberStyle` enumeration of the page runs.

#### Callers

`Paginator`, which writes the label of every page (the text of `{page}` and the range of PDF page labels is the same
style), and through the paginator the page furniture and the generated tables of contents.
