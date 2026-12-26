---
title: Font weights
summary: The weight key and weight font files.
tags:
  - design
  - theme
see-also:
  - theme/typography
  - theme/fonts
  - theme/layers
  - markdown/spans
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: weights.theme.yaml
    description: A cover with a Montserrat ExtraBold title and a Light subtitle, and a Light body with an ExtraBold heading.
    content: |
      printmark-theme: 1
      palette: {night: "#0B1020", accent: "#F2B87A"}
      styles:
        body: {font: Montserrat, size: 10, weight: light}
        h1: {font: Montserrat, size: 20, weight: extra-bold}
        cover-title: {font: Montserrat, size: 34, weight: extra-bold, color: "#FFFFFF", line-height: 1.15}
        cover-sub: {font: Montserrat, size: 15, weight: light, color: $accent, line-height: 1.3}
        spans:
          firm: {weight: bold}
      page-templates:
        splash:
          size: a4
          margins: 0
          header: none
          footer: none
          layers:
            - {id: backdrop, kind: rect, fill: $night, box: {inset: 0}}
            - id: title
              kind: text
              box: {left: 70, right: 70, top: 235}
              text:
                - {style: cover-title, text: "{title}", align: left}
                - {style: cover-sub, text: "{subtitle}", align: left}
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project with a cover and one chapter.
    content: |
      printmark: 1
      strict: true
      theme: [weights.theme.yaml]
      metadata: {title: Orchard Gateway, subtitle: Servicing the field gateway}
      parts:
        - {id: cover, kind: cover, template: splash}
        - {id: chapter, files: [weights.markdown], start: next}
  - name: sheet
    kind: source
    language: markdown
    save-as: weights.markdown
    description: The chapter, with a strong word and a span of the class firm.
    content: |
      # Service

      The gateway is **strong** in a Light paragraph, and [firm]{.firm} here.
  - name: fonts
    kind: snippet
    language: yaml
    save-as: weight-fonts.theme.yaml
    description: A family with a file for every weight and slant; the font files are not part of the card.
    content: |
      printmark-theme: 1
      fonts:
        Brand:
          regular: fonts/Brand-Regular.ttf
          italic: fonts/Brand-Italic.ttf
          bold: fonts/Brand-Bold.ttf
          bold-italic: fonts/Brand-BoldItalic.ttf
          thin: fonts/Brand-Thin.ttf
          thin-italic: fonts/Brand-ThinItalic.ttf
          extra-light: fonts/Brand-ExtraLight.ttf
          extra-light-italic: fonts/Brand-ExtraLightItalic.ttf
          light: fonts/Brand-Light.ttf
          light-italic: fonts/Brand-LightItalic.ttf
          medium: fonts/Brand-Medium.ttf
          medium-italic: fonts/Brand-MediumItalic.ttf
          semi-bold: fonts/Brand-SemiBold.ttf
          semi-bold-italic: fonts/Brand-SemiBoldItalic.ttf
          extra-bold: fonts/Brand-ExtraBold.ttf
          extra-bold-italic: fonts/Brand-ExtraBoldItalic.ttf
          black: fonts/Brand-Black.ttf
          black-italic: fonts/Brand-BlackItalic.ttf
      styles:
        body: {font: Brand, weight: light}
---
A text style has a weight on the scale of the CSS `font-weight`. The theme [[#theme]] sets a cover title in
Montserrat ExtraBold and its subtitle in Light; [[#project]] applies it to a cover and
the chapter [[#sheet]].

## The weight key

`weight` is a keyword or a whole number from 100 to 900. It is a text key of `body`, `h1` to `h6`, the other text
styles, and the classes of `styles.spans`; see [[theme/typography]]. `normal` is another name of `regular`.

| Weight | Keyword | Keys of `fonts` |
| --- | --- | --- |
| 100 | `thin` | `thin`, `thin-italic` |
| 200 | `extra-light` | `extra-light`, `extra-light-italic` |
| 300 | `light` | `light`, `light-italic` |
| 400 | `regular` | `regular`, `italic` |
| 500 | `medium` | `medium`, `medium-italic` |
| 600 | `semi-bold` | `semi-bold`, `semi-bold-italic` |
| 700 | `bold` | `bold`, `bold-italic` |
| 800 | `extra-bold` | `extra-bold`, `extra-bold-italic` |
| 900 | `black` | `black`, `black-italic` |

Any other value (`heavy`, `950`, `400.5`, a quoted number) is `PM0012`, and the weight that the style inherits stays. A
number between two keywords, such as `350`, is valid. A style that does not state a weight inherits it as it inherits
its other keys.

## bold and weight

`bold: true` is weight 700 and `bold: false` is 400; both keys keep working. When one style states both and they
disagree (`bold: true` with `weight: light`, or `bold: false` with `weight: bold`), `weight` is used and `PM0012` is a
warning, an error in strict mode. A theme that states `bold` or `weight` replaces what a theme below it said with either
key, so layering never makes that conflict.

## Which face is drawn

A family has faces of some weights only, and the nearest face is drawn, by the matching of CSS Fonts 4: 400 tries 500
first and 500 tries 400 first, then both the lighter faces and then the heavier; below 400 the lighter faces come first,
then the heavier; above 500 the heavier faces come first, then the lighter. Montserrat has Light (300),
Regular (400), Bold (700), and ExtraBold (800), and an italic and a bold italic: 200 draws Light, 500 Regular, 600 Bold,
and 900 ExtraBold. Liberation and Noto Sans have a regular and a bold face: 500 or less is regular, 501 or more is bold.

## A face that the family lacks

When no face has the weight and slant that a style of the theme asks for (Light in Liberation Sans, a Light italic in
Montserrat, bold text in a custom family with only a regular face), the nearest face is drawn and `PM0052` reports it: a
warning, an error in strict mode. It is reported once for each family, weight, and slant, however much text asks for it,
and names the theme file, style, and key that asked (the tool adds the line), for example "Noto Sans has no Light face;
its Regular face is used instead (theme 'brand.theme.yaml', style 'body', key 'weight')". Choose a weight that the
family has, or add the face under `fonts` (naming the same file again is allowed). A character that another font of the
fallback chain draws is not a missing face, and inline code never asks its family for a weight that it lacks. The text
of a picture is never reported, see below.

## The weight of derived text

- Strong text, a bold table header (`header-bold`), a caption label (`label-bold`), a footnote number, a definition
  term, and a level 1 contents entry use at least 700, and never a lighter weight than the text around them: the strong
  word of a Light paragraph is Bold, and one in an ExtraBold heading stays ExtraBold.
- Emphasis keeps the weight and turns the text italic.
- Inline code takes the class of the text around it, 400 below 600 and 700 from 600, so that the code font is never
  asked for a weight that it lacks.
- A span class with a `weight` replaces the weight of the text. A table and a caption have a regular weight of their own
  unless they state one.

## Font files for each weight

`fonts` maps a family name to files, as in [[#fonts]]. The key sets the weight and slant of its file, whatever
the file says about itself, and `regular` is required. A request is met by the nearest face of the family, so a
family needs only the weights that it uses. The built-in Montserrat needs no entry, see [[theme/fonts]].

## Pictures

In an SVG picture drawn as vector graphics, `font-weight` (a number from 1 to 1000, or `normal`, `bold`, `bolder`, and
`lighter`) chooses the face in the same way, see [[markdown/figures/svg-vector]]. A weight or slant that the
family lacks is answered with the nearest face, as CSS defines, and is never reported: no `PM0052`, not even in strict
mode, for the text of an SVG, a diagram, a chart, or math.
