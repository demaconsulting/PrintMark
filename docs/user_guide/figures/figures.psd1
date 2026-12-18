# The figures of the user guide, built by build-figures.ps1.
#
# Figures: Name is the file name of the PNG picture (the user guide shows it as <Name>.png), and Renders are the
# pages that make it. A render has an Id (the name of its work files), the Project to compile (relative to this
# folder), optional Themes (variant theme files that are added after the themes of the project), the Page, the Dpi,
# and an optional Crop (x,y,width,height in percent of the page, as "dotnet canvasnet render --crop"). A figure of one
# render is that page. A figure with Compose is the SVG file of the compose/ folder that embeds the PNG files of its
# renders by their Id, drawn Width pixels wide (the width of the SVG file when Width is not given).
#
# Snippets: theme files that a chapter of the user guide shows as a fenced block; the build fails when the
# block differs from the file.
# Cards: theme files copied from the example of a built-in help card; the build fails when they differ.
@{
    Snippets = @(
        @{File = 'tutorial/02-page.theme.yaml'; Document = 'theme-tutorial.md'}
        @{File = 'tutorial/03-typography.theme.yaml'; Document = 'theme-tutorial.md'}
        @{File = 'tutorial/04-headings.theme.yaml'; Document = 'theme-tutorial.md'}
        @{File = 'tutorial/05-header-footer.theme.yaml'; Document = 'theme-tutorial.md'}
        @{File = 'tutorial/06-cover.theme.yaml'; Document = 'theme-tutorial.md'}
        @{File = 'tutorial/07-contents.theme.yaml'; Document = 'theme-tutorial.md'}
        @{File = 'tutorial/08-tables.theme.yaml'; Document = 'theme-tutorial.md'}
        @{File = 'tutorial/09-figures.theme.yaml'; Document = 'theme-tutorial.md'}
        @{File = 'tutorial/10-code.theme.yaml'; Document = 'theme-tutorial.md'}
        @{File = 'tutorial/11-signatories.theme.yaml'; Document = 'theme-tutorial.md'}
        @{File = 'tutorial/12-revisions.theme.yaml'; Document = 'theme-tutorial.md'}
        @{File = 'tutorial/13-background.theme.yaml'; Document = 'theme-tutorial.md'}
    )

    Cards = @(
        @{Topic = 'theme toc'; Example = 'line-connector'; File = 'gallery/contents/connector-line.theme.yaml'}
    )

    Figures = @(
        @{
            Name    = 'tutorial-01-default'
            Renders = @(
                @{Id = 'tutorial-01'; Project = 'tutorial/step-01.yaml'; Page = 1; Dpi = 160; Crop = '5.9%,2.7%,88.2%,43.6%'}
            )
        }
        @{
            Name    = 'tutorial-02-page'
            Renders = @(
                @{Id = 'tutorial-02'; Project = 'tutorial/step-02.yaml'; Page = 1; Dpi = 130}
            )
        }
        @{
            Name    = 'tutorial-03-typography'
            Renders = @(
                @{Id = 'tutorial-03'; Project = 'tutorial/step-03.yaml'; Page = 1; Dpi = 200; Crop = '11.5%,14.5%,77%,33%'}
            )
        }
        @{
            Name    = 'tutorial-04-headings'
            Renders = @(
                @{Id = 'tutorial-04'; Project = 'tutorial/step-04.yaml'; Page = 1; Dpi = 200; Crop = '11.5%,8.1%,77%,46.2%'}
            )
        }
        @{
            Name    = 'tutorial-05-header-footer'
            Renders = @(
                @{Id = 'tutorial-05-header'; Project = 'tutorial/step-05.yaml'; Page = 1; Dpi = 200; Crop = '11.5%,3%,77.5%,5.5%'}
                @{Id = 'tutorial-05-footer'; Project = 'tutorial/step-05.yaml'; Page = 1; Dpi = 200; Crop = '11.5%,92.7%,77.5%,4.2%'}
            )
            Compose = 'compose/tutorial-05-header-footer.svg'
            Width   = 1700
        }
        @{
            Name    = 'tutorial-06-cover'
            Renders = @(
                @{Id = 'tutorial-06'; Project = 'tutorial/step-06.yaml'; Page = 1; Dpi = 150; Crop = '0%,0%,72%,60%'}
            )
        }
        @{
            Name    = 'tutorial-07-contents'
            Renders = @(
                @{Id = 'tutorial-07'; Project = 'tutorial/step-07.yaml'; Page = 2; Dpi = 200; Crop = '11.5%,8.5%,77%,31%'}
            )
        }
        @{
            Name    = 'tutorial-08-table-rollover'
            Renders = @(
                @{Id = 'tutorial-08-end'; Project = 'tutorial/step-08.yaml'; Page = 4; Dpi = 200; Crop = '11.5%,76.9%,77.5%,20.1%'}
                @{Id = 'tutorial-08-next'; Project = 'tutorial/step-08.yaml'; Page = 5; Dpi = 200; Crop = '11.5%,2.6%,77.5%,17.8%'}
            )
            Compose = 'compose/tutorial-08-table-rollover.svg'
            Width   = 1700
        }
        @{
            Name    = 'tutorial-09-figure'
            Renders = @(
                @{Id = 'tutorial-09'; Project = 'tutorial/step-09.yaml'; Page = 6; Dpi = 200; Crop = '11.5%,25.6%,77.5%,30.3%'}
            )
        }
        @{
            Name    = 'tutorial-10-code'
            Renders = @(
                @{Id = 'tutorial-10'; Project = 'tutorial/step-10.yaml'; Page = 7; Dpi = 200; Crop = '11.5%,23.9%,77.5%,22.2%'}
            )
        }
        @{
            Name    = 'tutorial-11-signatories'
            Renders = @(
                @{Id = 'tutorial-11'; Project = 'tutorial/step-11.yaml'; Page = 8; Dpi = 200; Crop = '11.5%,8%,77.5%,28%'}
            )
        }
        @{
            Name    = 'tutorial-12-revisions'
            Renders = @(
                @{Id = 'tutorial-12'; Project = 'tutorial/step-12.yaml'; Page = 8; Dpi = 200; Crop = '11.5%,8.1%,77.5%,17.5%'}
            )
        }
        @{
            Name    = 'tutorial-13-background'
            Renders = @(
                @{Id = 'tutorial-13'; Project = 'tutorial/step-13.yaml'; Page = 3; Dpi = 130}
            )
        }

        # --- The settings of the theme chapters: one picture compares the variants of a key ---------------------------
        @{
            Name    = 'gallery-toc-leaders'
            Renders = @(
                @{Id = 'gallery-leader-dots'; Project = 'gallery/contents/printmark.yaml'; Themes = @('gallery/contents/leader-dots.theme.yaml'); Page = 1; Dpi = 150; Crop = '11.5%,14%,77.5%,11.5%'}
                @{Id = 'gallery-leader-spaced'; Project = 'gallery/contents/printmark.yaml'; Themes = @('gallery/contents/leader-spaced.theme.yaml'); Page = 1; Dpi = 150; Crop = '11.5%,14%,77.5%,11.5%'}
                @{Id = 'gallery-leader-none'; Project = 'gallery/contents/printmark.yaml'; Themes = @('gallery/contents/leader-none.theme.yaml'); Page = 1; Dpi = 150; Crop = '11.5%,14%,77.5%,11.5%'}
            )
            Compose = 'compose/gallery-toc-leaders.svg'
        }
        @{
            Name    = 'gallery-toc-connectors'
            Renders = @(
                @{Id = 'gallery-conn-none'; Project = 'gallery/contents/printmark.yaml'; Themes = @('gallery/contents/connector-none.theme.yaml'); Page = 1; Dpi = 150; Crop = '11.5%,14%,77.5%,11.5%'}
                @{Id = 'gallery-conn-glyph'; Project = 'gallery/contents/printmark.yaml'; Themes = @('gallery/contents/connector-glyph.theme.yaml'); Page = 1; Dpi = 150; Crop = '11.5%,14%,77.5%,11.5%'}
                @{Id = 'gallery-conn-line'; Project = 'gallery/contents/printmark.yaml'; Themes = @('gallery/contents/connector-line.theme.yaml'); Page = 1; Dpi = 150; Crop = '11.5%,14%,77.5%,11.5%'}
            )
            Compose = 'compose/gallery-toc-connectors.svg'
        }
        @{
            Name    = 'gallery-hf-valign'
            Renders = @(
                @{Id = 'gallery-valign-top'; Project = 'gallery/header/printmark.yaml'; Themes = @('gallery/header/valign-top.theme.yaml'); Page = 1; Dpi = 200; Crop = '11.5%,3.2%,77.5%,4.6%'}
                @{Id = 'gallery-valign-middle'; Project = 'gallery/header/printmark.yaml'; Themes = @('gallery/header/valign-middle.theme.yaml'); Page = 1; Dpi = 200; Crop = '11.5%,3.2%,77.5%,4.6%'}
                @{Id = 'gallery-valign-bottom'; Project = 'gallery/header/printmark.yaml'; Themes = @('gallery/header/valign-bottom.theme.yaml'); Page = 1; Dpi = 200; Crop = '11.5%,3.2%,77.5%,4.6%'}
            )
            Compose = 'compose/gallery-hf-valign.svg'
        }
        @{
            Name    = 'gallery-table-borders'
            Renders = @(
                @{Id = 'gallery-borders-none'; Project = 'gallery/tables/printmark.yaml'; Themes = @('gallery/tables/borders-none.theme.yaml'); Page = 1; Dpi = 200; Crop = '11.5%,16.5%,50%,14.5%'}
                @{Id = 'gallery-borders-horizontal'; Project = 'gallery/tables/printmark.yaml'; Themes = @('gallery/tables/borders-horizontal.theme.yaml'); Page = 1; Dpi = 200; Crop = '11.5%,16.5%,50%,14.5%'}
                @{Id = 'gallery-borders-grid'; Project = 'gallery/tables/printmark.yaml'; Themes = @('gallery/tables/borders-grid.theme.yaml'); Page = 1; Dpi = 200; Crop = '11.5%,16.5%,50%,14.5%'}
                @{Id = 'gallery-borders-striped'; Project = 'gallery/tables/printmark.yaml'; Themes = @('gallery/tables/striped.theme.yaml'); Page = 1; Dpi = 200; Crop = '11.5%,16.5%,50%,14.5%'}
            )
            Compose = 'compose/gallery-table-borders.svg'
        }
        @{
            Name    = 'gallery-caption-placement'
            Renders = @(
                @{Id = 'gallery-captions-default'; Project = 'gallery/captions/printmark.yaml'; Themes = @('gallery/captions/captions-default.theme.yaml'); Page = 1; Dpi = 200; Crop = '11.5%,14%,41%,22.5%'}
                @{Id = 'gallery-captions-swapped'; Project = 'gallery/captions/printmark.yaml'; Themes = @('gallery/captions/captions-swapped.theme.yaml'); Page = 1; Dpi = 200; Crop = '11.5%,14%,41%,22.5%'}
            )
            Compose = 'compose/gallery-caption-placement.svg'
        }
        @{
            Name    = 'gallery-heading-numbers'
            Renders = @(
                @{Id = 'gallery-numbers-off'; Project = 'gallery/headings/printmark.yaml'; Themes = @('gallery/headings/numbers-off.theme.yaml'); Page = 1; Dpi = 200; Crop = '11%,8.4%,36%,43%'}
                @{Id = 'gallery-numbers-dotted'; Project = 'gallery/headings/printmark.yaml'; Themes = @('gallery/headings/numbers-dotted.theme.yaml'); Page = 1; Dpi = 200; Crop = '11%,8.4%,36%,43%'}
                @{Id = 'gallery-numbers-gap'; Project = 'gallery/headings/printmark.yaml'; Themes = @('gallery/headings/numbers-gap.theme.yaml'); Page = 1; Dpi = 200; Crop = '11%,8.4%,36%,43%'}
            )
            Compose = 'compose/gallery-heading-numbers.svg'
        }
        @{
            Name    = 'gallery-small-caps'
            Renders = @(
                @{Id = 'gallery-caps-normal'; Project = 'gallery/type/printmark.yaml'; Themes = @('gallery/type/caps-normal.theme.yaml'); Page = 1; Dpi = 200; Crop = '11.5%,8.4%,45%,5.2%'}
                @{Id = 'gallery-caps-small'; Project = 'gallery/type/printmark.yaml'; Themes = @('gallery/type/caps-small.theme.yaml'); Page = 1; Dpi = 200; Crop = '11.5%,8.4%,45%,5.2%'}
                @{Id = 'gallery-caps-small-65'; Project = 'gallery/type/printmark.yaml'; Themes = @('gallery/type/caps-small-65.theme.yaml'); Page = 1; Dpi = 200; Crop = '11.5%,8.4%,45%,5.2%'}
                @{Id = 'gallery-caps-upper'; Project = 'gallery/type/printmark.yaml'; Themes = @('gallery/type/caps-upper.theme.yaml'); Page = 1; Dpi = 200; Crop = '11.5%,8.4%,45%,5.2%'}
            )
            Compose = 'compose/gallery-small-caps.svg'
        }
        @{
            Name    = 'gallery-justify'
            Renders = @(
                @{Id = 'gallery-justify-left'; Project = 'gallery/type/printmark.yaml'; Themes = @('gallery/type/justify-left.theme.yaml'); Page = 1; Dpi = 200; Crop = '11.5%,13%,77.5%,10.5%'}
                @{Id = 'gallery-justify-full'; Project = 'gallery/type/printmark.yaml'; Themes = @('gallery/type/justify-full.theme.yaml'); Page = 1; Dpi = 200; Crop = '11.5%,13%,77.5%,10.5%'}
            )
            Compose = 'compose/gallery-justify.svg'
        }
        @{
            Name    = 'header-anatomy'
            Renders = @(
                @{Id = 'anatomy-header'; Project = 'anatomy/printmark.yaml'; Themes = @('anatomy/header.theme.yaml'); Page = 1; Dpi = 100; Crop = '5%,0%,90%,15%'}
            )
            Compose = 'compose/header-anatomy.svg'
        }
    )
}
