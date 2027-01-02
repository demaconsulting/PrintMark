---
title: Fonts
summary: Fallback chain and installed fonts.
tags:
  - design
  - theme
see-also:
  - theme/typography
  - theme/weights
  - errors/codes
  - files
  - pdfa
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: body-font.theme.yaml
    description: A theme that sets the body text in a bundled family.
    content: |
      printmark-theme: 1
      styles:
        body: {font: Montserrat}
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that applies the theme.
    content: |
      printmark: 1
      strict: true
      theme: [body-font.theme.yaml]
      metadata: {title: Fonts}
      files: [fonts.markdown]
  - name: sheet
    kind: source
    language: markdown
    save-as: fonts.markdown
    description: A document whose text uses the body font of the theme.
    content: |
      # Fonts

      Body text in Montserrat.
  - name: fallback
    kind: snippet
    language: yaml
    save-as: fallback.theme.yaml
    description: A theme that ships a CJK font and uses it only for the characters that no bundled font has; the font file is not part of the card.
    content: |
      printmark-theme: 1
      fonts:
        Cjk:
          regular: fonts/NotoSansJP-Regular.ttf
      typography:
        fallback-fonts: [Cjk]
---
The text of a document is drawn with the font of its style. The theme [[#theme]] sets the body font
for the project [[#project]] and its file [[#sheet]]. Montserrat is built in: it needs no `fonts`
entry and no file, and it works with confined file access and in strict mode. A character that this
font lacks is drawn
with the first face of a fixed chain that has it: Liberation (Sans, Serif, or Mono, as the font asks), Noto Sans, Noto
Sans Math, Noto Sans Symbols, Noto Sans Symbols 2, and Noto Emoji (monochrome), so check marks, arrows, mathematical
symbols, and emoji render even when a theme font lacks them. Each face is embedded once as a subset, whatever the
output.

## A character that no font has

CJK ideographs, kana, Hangul, Thai, and most Indic scripts are in none of these fonts. Such a character is drawn as `?`
and reported as `PM0035` (a warning, an error in strict mode), once for each distinct code point. For a script that
fonts commonly cover, the message suggests the two ways below, the first one first.

## Fallback fonts of the theme

`fallback-fonts` of `typography` names fonts that the theme defines under `fonts` and puts them at the end of the
fallback chain, after the bundled fonts, as in [[#fallback]]: a list of family names, one name, or `none`
(which clears a list from a lower theme). The fonts are read from files beside the theme, like any font of the
theme, so the PDF file is the same on every machine and strict mode passes. This is the way to draw CJK text in a
build that cannot rely on installed fonts.

- Only the characters that nothing else has are drawn with them. The Latin text keeps the font of its style, and a
  character that a bundled font has (a check mark, an accented letter) never moves to a fallback font. A fallback font
  is embedded as a subset of the characters that the document draws.
- The first font of the list that has a character draws it. A bold or italic request uses the bold or italic face of
  the family when the theme defines one, else the regular face.
- It works in body text, headings, tables, headers and footers, mathematics, and the text of SVG pictures and diagrams
  that PrintMark draws as vector graphics (a picture drawn as pixels, `PM0038`, is drawn by the diagram tool with its
  own fonts).
- A name that the theme does not define under `fonts` is an error that names the key and the name. A font file that
  cannot be read or used is reported once as `PM0018`, and that font draws nothing.
- Installed fonts come after these fonts, so `UseSystemFonts` draws only what the theme fonts lack too.

A font that you ship must have a license that allows embedding in a PDF file. Noto Sans JP (SIL Open Font License) is
large; a subset of the characters of your documents keeps the project small.

## Fallback fonts from the host

A program with no theme folder gives font bytes in `CompileOptions.FallbackFonts`. They come after the theme fonts and
before installed fonts, the file scope never reads them, and no name selects one. `PM0018` reports one that cannot be
used.

## Installed fonts, on request

Installed fonts are never used unless the host sets `CompileOptions.UseSystemFonts` (the command-line tool has an option
for it). Then:

- They are the last resort. The bundled fonts and the fonts of the theme (also its fallback fonts) decide everything
  they have, so text that they cover is the same with and without the option. An installed font draws only a
  character that no other font has.
- Only a font whose license flag allows embedding is used, and it is embedded as a subset, so PDF/A stays valid. A font
  that forbids embedding, or that cannot be loaded, is skipped.
- Of several installed fonts, the first family in alphabetical order that has the character wins, and in it the face
  that is closest in weight and slant to the text.
- Each installed font that was used is reported once as `PM0046` (information, which strict mode accepts): its family,
  its file name, and the characters it drew. The document now depends on the machine that builds it; a machine without
  the font writes `?` and reports `PM0035`.
- A character that no installed font has stays `PM0035`.
- Text is drawn one character after another, without shaping or right-to-left reordering. The option therefore suits
  single CJK ideographs, kana, and Hangul syllables better than Arabic, Thai, or Indic text, whose letters change shape
  in context.

The option is not a key of a project or a theme, because the machine belongs to whoever runs the build. The font folders
of the operating system are read directly, not through the file scope, see [[files]].
