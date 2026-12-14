namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     The built-in <c>default</c> theme written as a theme file: the bottom layer of every theme, and the same look
///     as <see cref="BuiltInTheme.Create(PageSize)"/> (a test keeps the two equal).
/// </summary>
internal static class BuiltInThemeYaml
{
    /// <summary>
    ///     The name that a theme file writes in <c>extends</c> for the built-in theme.
    /// </summary>
    public const string Name = "default";

    /// <summary>
    ///     The text of the built-in theme file.
    /// </summary>
    public const string Text = """
        printmark-theme: 1
        name: default
        palette: {ink: "#1F2328", muted: "#3F4752", running: "#4B5563", link: "#0B57D0", panel: "#F3F4F6", hairline: "#C9CED6", bar: "#9CA3AF"}
        typography: {kerning: true, justify: false, widows: 2, orphans: 2}
        heading-numbers: {format: "{1}.{2}.{3}.{4}.{5}.{6}", depth: 6}
        styles:
          body: {font: Liberation Sans, size: 11, color: $ink, line-height: 1.45, align: left, space-before: 0, space-after: 8}
          h1: {font: Liberation Sans, size: 26, bold: true, color: $ink, line-height: 1.25, space-before: 24, space-after: 10}
          h2: {font: Liberation Sans, size: 21, bold: true, color: $ink, line-height: 1.25, space-before: 20, space-after: 8}
          h3: {font: Liberation Sans, size: 17, bold: true, color: $ink, line-height: 1.25, space-before: 16, space-after: 6}
          h4: {font: Liberation Sans, size: 14, bold: true, color: $ink, line-height: 1.25, space-before: 14, space-after: 6}
          h5: {font: Liberation Sans, size: 12, bold: true, color: $ink, line-height: 1.25, space-before: 12, space-after: 4}
          h6: {font: Liberation Sans, size: 11, bold: true, color: $ink, line-height: 1.25, space-before: 12, space-after: 4}
          code: {font: Liberation Mono, size: 10, color: $ink, line-height: 1.35, background: $panel, padding: 6, space-before: 0, space-after: 10}
          quote: {color: $muted, bar-color: $bar, bar-width: 3, indent: 18, space-before: 0, space-after: 8}
          list: {indent: 20, bullets: ["\u2022", "\u25E6", "\u25AA"], item-spacing: 2, loose-item-spacing: 8, space-before: 0, space-after: 8}
          rule: {color: $hairline, thickness: 0.75, space-before: 10, space-after: 14}
          link: {color: $link, underline: true}
          furn: {font: Liberation Sans, size: 9, color: $running, line-height: 1.2}
        defaults:
          parts: {content: body, cover: cover, toc: toc}
        page-templates:
          default:
            size: letter
            orientation: portrait
            margins: {top: 72, right: 72, bottom: 72, left: 72, gutter: 0, mirror: false}
            style: furn
            header-distance: 36
            footer-distance: 36
            content: {valign: top}
            header:
              all: {left: "{title}"}
            footer:
              all: {center: "Page {page} of {pages}"}
          body: {}
          cover: {header: none, footer: none}
          toc: {header: none, footer: none}
        """;
}
