# ![PrintMark: Print-ready PDF publishing from Markdown][hero]

[![GitHub forks][badge-forks]][link-forks]
[![GitHub stars][badge-stars]][link-stars]
[![GitHub contributors][badge-contributors]][link-contributors]
[![License][badge-license]][link-license]
[![Build][badge-build]][link-build]
[![Quality Gate][badge-quality]][link-quality]
[![Security][badge-security]][link-security]
[![NuGet][badge-nuget]][link-nuget]

<!-- IMPORTANT: All links in this file must be absolute URLs.
     This file is distributed in packages and relative links will not resolve. -->

PrintMark compiles Markdown files into print-ready, tagged PDF documents in pure C#, without Pandoc, a headless
browser, or WeasyPrint. It is a .NET library (`DemaConsulting.PrintMark`) and a command-line tool (`printmark`) built
on [DemaConsulting.PdfKit][link-pdfkit] and [Markdig][link-markdig], for automated documentation builds and regulated
compliance workflows.

The diagram below shows how the tool or your application calls the library, which turns Markdown files and options into
a tagged PDF file and diagnostics.

![Architecture of PrintMark: the printmark tool or an application calls the Compiler of the library, which runs the
Markdown parser, the layout engine, and the PDF renderer, and returns a tagged PDF file, the page count, and
diagnostics][architecture]

## Features

PrintMark provides:

- 📄 **Markdown to PDF**: Turns Markdown into paginated PDF files on US Letter or A4 pages
- 📚 **Several Files, One Document**: Joins Markdown files in the order you give them
- ✍️ **Rich Text**: Headings, emphasis, strikethrough, code, lists, quotations, code blocks, and horizontal rules
- 🔗 **Clickable Links**: Writes `http`, `https`, and `mailto` links as links in the PDF file
- 🏷️ **Tagged PDF**: Records headings, paragraphs, lists, quotations, code, and links as PDF structure that the
  PdfKit PDF/UA checker accepts
- 🔤 **Embedded Fonts**: Bundles and embeds Liberation fonts, so the output does not depend on installed fonts
- 🧾 **Header, Footer, and Metadata**: Prints the title and "Page N of M" and records title, author, subject, keywords,
  and language
- 🔢 **Numbered Headings and Justified Text**: Optional, with one option each
- ♻️ **Reproducible Output**: The same input and options give the same bytes on the same .NET runtime
- ⚠️ **Diagnostics, Not Failures**: Tables, images, HTML, and footnotes fall back to readable text and are reported with
  stable `PM` codes
- 🖥️ **Command-Line Tool**: `printmark book.md -o book.pdf`, with built-in help cards for people and AI agents
- ✅ **Self-Validation**: `printmark --validate` compiles a sample document and saves TRX or JUnit results for CI
- 💬 **IntelliSense and API Reference**: XML documentation and a Markdown API reference ship in the library package
- 🔄 **Modern .NET**: Works with .NET 10 and .NET 11 on Windows, Linux, and macOS
- 🛡️ **Continuous Compliance**: CI generates evidence using [Continuous Compliance][link-continuous-compliance]

## Installation

Requires .NET 10 or later. Install the command-line tool globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.PrintMark.Tool
```

Or add the library to a project:

```bash
dotnet add package DemaConsulting.PrintMark
```

## Getting Started

Compile one or more Markdown files into a PDF file:

```bash
# One file
printmark guide.md --output guide.pdf

# Several files, in this order, on A4 pages with a title and numbered headings
printmark intro.md usage.md -o manual.pdf --title "User Manual" --page-size a4 --number-headings

# Check that the tool works on this machine
printmark --validate
```

The tool prints diagnostics for Markdown it cannot render, such as tables and images, and exits `0` unless there is
an error such as a missing input file, which exits `1`.

Choose how the tool treats symbolic links and junctions with `--file-access` (`follow`, the default, `within`, or
`block`) and the folders that files may be in with `--allow-root`, for example when you compile a tree that you do not
fully trust:

```bash
# Read and write only below the working folder, and follow only links that stay inside it
printmark guide.md -o guide.pdf --file-access within

# Allow two folders, and refuse every link
printmark docs/guide.md -o build/guide.pdf --file-access block --allow-root docs --allow-root build
```

Use the library from C#. The library reads and writes files only through a [FileScope][link-filescope] `Scope` that you
create, so you choose the base folder, the link mode, and the roots for every file it touches:

```csharp
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

using var scope = Scope.Trusted();
var compiler = new PrintMarkCompiler(new CompileOptions { Title = "User Guide", PageSize = PageSize.A4 });
CompileResult result = compiler.Compile([MarkdownSource.FromFile(scope, "guide.md")], scope, "guide.pdf");

Console.WriteLine($"{result.PageCount} pages");
foreach (Diagnostic diagnostic in result.Diagnostics)
{
    Console.WriteLine($"{diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}");
}
```

## API Reference

The library NuGet package includes a Markdown API reference, generated by [ApiMark][link-apimark] from the XML
documentation comments. It is in the `api/` folder at the root of the package: start at `api/api.md` (the
index), open a namespace page for an overview and a usage example, then follow the links to the type and
member pages you need. After a restore, the files are in the NuGet global-packages folder, for example
`~/.nuget/packages/demaconsulting.printmark/<version>/api/api.md` (run
`dotnet nuget locals global-packages --list` to find the folder), so an IDE or a coding agent can read them
without network access. For example, the `PrintMarkCompiler` page lists the constructor and the `Compile`
overloads.

## Learn More

The [User Guide][link-guide] covers everything else:

- [Command-line usage and options][link-guide-cli]
- [Library usage][link-guide-library]
- [Supported Markdown][link-guide-markdown]
- [Diagnostics and their codes][link-guide-diagnostics]
- [Accessibility][link-guide-accessibility]
- [Reproducible output][link-guide-reproducible]

## Documentation

Generated documentation includes:

- **Build Notes**: Release information and changes
- **User Guide**: Comprehensive usage documentation
- **Code Quality Report**: CodeQL and SonarCloud analysis results
- **Requirements**: Functional and non-functional requirements
- **Requirements Justifications**: Detailed requirement rationale
- **Trace Matrix**: Requirements to test traceability

## Contributing

Contributions are welcome. See [CONTRIBUTING.md][link-contributing] for development setup, coding
standards, and the pull request process.

## License

Copyright (c) DEMA Consulting. Licensed under the MIT License. See [LICENSE][link-license] for details.

By contributing to this project, you agree that your contributions will be licensed under the MIT License.

PrintMark bundles the [Liberation Fonts][link-liberation] 2.1.5, which are licensed under the SIL Open Font License,
Version 1.1. The license text ships in both NuGet packages, and the PDF files embed only subsets of the fonts.

<!-- Image References -->
[hero]: https://raw.githubusercontent.com/demaconsulting/PrintMark/main/docs/images/hero.png
[architecture]: https://raw.githubusercontent.com/demaconsulting/PrintMark/main/docs/images/architecture.png

<!-- Badge References -->
[badge-forks]: https://img.shields.io/github/forks/demaconsulting/PrintMark?style=plastic
[badge-stars]: https://img.shields.io/github/stars/demaconsulting/PrintMark?style=plastic
[badge-contributors]: https://img.shields.io/github/contributors/demaconsulting/PrintMark?style=plastic
[badge-license]: https://img.shields.io/github/license/demaconsulting/PrintMark?style=plastic
[badge-build]: https://img.shields.io/github/actions/workflow/status/demaconsulting/PrintMark/build_on_push.yaml?style=plastic
[badge-quality]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_PrintMark&metric=alert_status
[badge-security]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_PrintMark&metric=security_rating
[badge-nuget]: https://img.shields.io/nuget/v/DemaConsulting.PrintMark?style=plastic

<!-- Link References -->
[link-filescope]: https://github.com/demaconsulting/FileScope
[link-forks]: https://github.com/demaconsulting/PrintMark/network/members
[link-stars]: https://github.com/demaconsulting/PrintMark/stargazers
[link-contributors]: https://github.com/demaconsulting/PrintMark/graphs/contributors
[link-license]: https://github.com/demaconsulting/PrintMark/blob/main/LICENSE
[link-build]: https://github.com/demaconsulting/PrintMark/actions/workflows/build_on_push.yaml
[link-quality]: https://sonarcloud.io/dashboard?id=demaconsulting_PrintMark
[link-security]: https://sonarcloud.io/dashboard?id=demaconsulting_PrintMark
[link-nuget]: https://www.nuget.org/packages/DemaConsulting.PrintMark
[link-continuous-compliance]: https://github.com/demaconsulting/ContinuousCompliance
[link-apimark]: https://github.com/demaconsulting/ApiMark
[link-pdfkit]: https://github.com/demaconsulting/PdfKit
[link-markdig]: https://github.com/xoofx/markdig
[link-liberation]: https://github.com/liberationfonts/liberation-fonts
[link-contributing]: https://github.com/demaconsulting/PrintMark/blob/main/CONTRIBUTING.md
[link-guide]: https://github.com/demaconsulting/PrintMark/blob/main/docs/user_guide/introduction.md
[link-guide-cli]: https://github.com/demaconsulting/PrintMark/blob/main/docs/user_guide/introduction.md#command-line-usage
[link-guide-library]: https://github.com/demaconsulting/PrintMark/blob/main/docs/user_guide/introduction.md#library-usage
[link-guide-markdown]: https://github.com/demaconsulting/PrintMark/blob/main/docs/user_guide/introduction.md#supported-markdown
[link-guide-diagnostics]: https://github.com/demaconsulting/PrintMark/blob/main/docs/user_guide/introduction.md#diagnostics
[link-guide-accessibility]: https://github.com/demaconsulting/PrintMark/blob/main/docs/user_guide/introduction.md#accessibility
[link-guide-reproducible]: https://github.com/demaconsulting/PrintMark/blob/main/docs/user_guide/introduction.md#reproducible-output
