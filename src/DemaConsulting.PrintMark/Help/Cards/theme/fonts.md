---
title: Fonts
summary: Fallback chain and installed fonts.
tags:
  - design
  - theme
see-also:
  - theme/typography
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
        body: {font: Noto Sans}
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

      Body text in Noto Sans.
---
The text of a document is drawn with the font of its style. The theme [[#theme]] sets the body font
for the project [[#project]] and its file [[#sheet]]. A character that this font lacks is drawn
with the first face of a fixed chain that has it: Liberation (Sans, Serif, or Mono, as the font asks), Noto Sans, Noto
Sans Math, Noto Sans Symbols, Noto Sans Symbols 2, and Noto Emoji (monochrome), so check marks, arrows, mathematical
symbols, and emoji render even when a theme font lacks them. Each face is embedded once as a subset, whatever the
output.

## A character that no font has

CJK ideographs, kana, Hangul, Thai, and most Indic scripts are in none of these fonts. Such a character is drawn as `?`
and reported as `PM0035` (a warning, an error in strict mode), once for each distinct code point. For a script that
installed fonts commonly cover, the message suggests the option below.

## Installed fonts, on request

Installed fonts are never used unless the host sets `CompileOptions.UseSystemFonts` (the command-line tool has an option
for it). Then:

- They are the last resort. The bundled fonts and the fonts of the theme decide everything they have, so text that they
  cover is the same with and without the option. An installed font draws only a character that no other font has.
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
