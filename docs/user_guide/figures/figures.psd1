# The figures of the user guide, built by build-figures.ps1.
#
# Figures: Name is the file name of the PNG picture (the user guide shows it as <Name>.png), and Renders are the
# pages that make it. A render has an Id (the name of its work files), the Project to compile (relative to this
# folder), optional Themes (variant theme files that are added after the themes of the project), the Page, the Dpi,
# and an optional Crop (x,y,width,height in percent of the page, as "dotnet canvasnet render --crop"). A figure of one
# render is that page. A figure with Compose is the SVG file of the compose/ folder that embeds the PNG files of its
# renders by their Id, drawn Width pixels wide.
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
                @{Id = 'tutorial-03'; Project = 'tutorial/step-03.yaml'; Page = 1; Dpi = 200; Crop = '11.5%,14.5%,77%,24%'}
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
                @{Id = 'tutorial-06'; Project = 'tutorial/step-06.yaml'; Page = 1; Dpi = 130}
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
    )
}
