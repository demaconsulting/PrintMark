# Contributing to PrintMark

Thank you for your interest in contributing to PrintMark! We welcome contributions from the community and
appreciate your help in making this project better.

## Code of Conduct

This project adheres to a [Code of Conduct][code-of-conduct]. By participating, you are expected to uphold this code.
Please report unacceptable behavior through GitHub.

## How to Contribute

### Reporting Bugs

If you find a bug, please create an issue on GitHub with the following information:

- **Description**: Clear description of the bug
- **Steps to Reproduce**: Detailed steps to reproduce the issue
- **Expected Behavior**: What you expected to happen
- **Actual Behavior**: What actually happened
- **Environment**: Operating system, .NET version, PrintMark version
- **Logs**: Any relevant error messages or logs

### Suggesting Features

We welcome feature suggestions! Please create an issue on GitHub with:

- **Feature Description**: Clear description of the proposed feature
- **Use Case**: Why this feature would be useful
- **Proposed Solution**: Your ideas on how to implement it (optional)
- **Alternatives**: Any alternative solutions you've considered (optional)

### Submitting Pull Requests

We follow a standard GitHub workflow for contributions:

1. **Fork** the repository
2. **Clone** your fork locally
3. **Create a branch** for your changes (`git checkout -b feature/my-feature`)
4. **Make your changes** following our coding standards
5. **Test your changes** thoroughly
6. **Commit your changes** with clear commit messages
7. **Push** to your fork
8. **Create a Pull Request** to the main repository

## Development Setup

### Prerequisites

- [.NET SDK][dotnet-download] 11.0 (required to build every target framework)
- .NET 10.0 runtime (or SDK) to run the tests on every .NET target
- Git
- A code editor (Visual Studio, VS Code, or Rider recommended)

### Getting Started

1. Clone the repository:

   ```bash
   git clone https://github.com/demaconsulting/PrintMark.git
   cd PrintMark
   ```

2. Restore dependencies:

   ```bash
   dotnet tool restore
   dotnet restore
   ```

3. Build the project:

   ```bash
   dotnet build --configuration Release
   ```

4. Run unit tests:

   ```bash
   dotnet test --configuration Release
   ```

### Project Layout

PrintMark is one repository with two software systems that are packaged separately:

- `src/DemaConsulting.PrintMark/`: the library (NuGet package `DemaConsulting.PrintMark`)
- `src/DemaConsulting.PrintMark.Tool/`: the `printmark` command-line tool (NuGet package
  `DemaConsulting.PrintMark.Tool`), which uses the public API of the library
- `test/DemaConsulting.PrintMark.Tests/`: tests of the library
- `test/DemaConsulting.PrintMark.Tool.Tests/`: tests of the tool
- `test/OtsSoftwareTests/`: tests of the runtime OTS items (Markdig, YamlDotNet, the Liberation Fonts, TestResults, and
  HelpCards) and of the Shared Packages (PdfKit, FileScope, and CanvasNet)
- `docs/`: user guide, design and verification documents, requirements, the SysML2 architecture model, and the project
  files (`docs/*/printmark.yaml`) with the theme (`docs/theme/`) that PrintMark itself builds the documents with
- `samples/`: sample projects and themes that show what a document can look like

`docs/design/introduction.md` describes the structure and the companion artifact folders in detail. The architecture
model in `docs/sysml2/` is the authoritative description of the software structure.

## Coding Standards

### General Guidelines

- Follow the [C# Coding Conventions][csharp-conventions]
- Use clear, descriptive names for variables, methods, and classes
- Write XML documentation comments for all public, internal, and private members
- Keep methods focused and single-purpose
- Write tests for new functionality

### Code Style

This project enforces code style through `.editorconfig`. Key requirements:

- **Indentation**: 4 spaces for C#, 2 spaces for YAML/JSON/XML
- **Line Endings**: LF (Unix-style)
- **Encoding**: UTF-8
- **Namespaces**: Use file-scoped namespace declarations
- **Braces**: Required for all control statements
- **Naming Conventions**:
  - Interfaces: `IInterfaceName`
  - Classes/Structs/Enums: `PascalCase`
  - Methods/Properties: `PascalCase`
  - Parameters/Local Variables: `camelCase`

### XML Documentation

All members require XML documentation with proper indentation:

```csharp
/// <summary>
///     Brief description of what this does.
/// </summary>
/// <param name="parameter">Description of the parameter.</param>
/// <returns>Description of the return value.</returns>
public int ExampleMethod(string parameter)
{
    // Implementation
}
```

Note the spaces after `///` for proper indentation in summary blocks.

## Testing Guidelines

### Test Framework

We use xUnit v3 on Microsoft.Testing.Platform for unit and integration tests.

### Test Naming Convention

Use the pattern: `{Prefix}_{Functionality}_{Scenario}_{ExpectedBehavior}`, where the prefix is the class name for a
unit, `{Subsystem}Subsystem` for a subsystem, and `PrintMarkLibrary` or `PrintMarkTool` for a system.

Examples:

- `LineBreaker_Break_LongWord_SplitsAtWidth`
- `Context_Create_WithInvalidFlag_ThrowsArgumentException`
- `PrintMarkLibrary_Deterministic_SameInputTwice_GivesIdenticalBytes`

### Writing Tests

- Write tests that are clear and focused, and mark the arrange, act, and assert parts with comments
- Use the xUnit v3 assertions (`Assert.Equal`, `Assert.Empty`, `Assert.Contains`, `Assert.Throws`)
- Always clean up resources (use `try/finally` for console redirection)
- Never read the clock, depend on timing, or read files of the repository in a test
- Link tests to requirements in `docs/reqstream/` when applicable

### Running Tests

#### Unit Tests

```bash
# Run all tests
dotnet test --configuration Release

# Run only the test projects that your changes affect
pwsh ./build.ps1 -Changed
```

### Validating PDF/A and PDF/UA Output

The build validates the PDF/A-3 and PDF/UA-1 output of the sample documents and of the documents of the project with
the independent validator [veraPDF][verapdf], which runs as a Docker image that is pinned by version and digest in
`.github/verapdf/Dockerfile`. To run the same validation on your machine, install Docker or Podman and PowerShell 7,
then build the image and validate a compiled sample (the CI jobs and the VersionMark capture of the veraPDF version use
Docker; add `-Engine podman` to the helper commands to use Podman locally, and run
`podman run --rm printmark-verapdf --version` to show the version of a local image):

```bash
# Build the pinned veraPDF image (tagged printmark-verapdf)
pwsh .github/verapdf/validate.ps1 -Prepare

# Compile a sample as PDF/A-3u, then validate it against PDF/A-3u and PDF/UA-1
dotnet run --project src/DemaConsulting.PrintMark.Tool --configuration Release -- \
  --project samples/formal-report/printmark.yaml --pdfa a3u --output artifacts/pdfa-local/formal-report.pdf
pwsh .github/verapdf/validate.ps1 -Flavor 3u -Path artifacts/pdfa-local/formal-report.pdf \
  -ReportDir artifacts/verapdf/local
pwsh .github/verapdf/validate.ps1 -Flavor ua1 -Path artifacts/pdfa-local/formal-report.pdf \
  -ReportDir artifacts/verapdf/local
```

The helper writes an XML report for each file and profile, and a readable summary that lists the failed rules, to the
report folder. It fails when a file is not compliant, and when a report is malformed or contradictory. The
`pdfa-validation` and `validate-documents` jobs of
`.github/workflows/build.yaml` run it; a new sample needs an entry in the level table of the workflow and a new count in
the `verapdf` tests of `.fileassert.yaml`, and a new or removed project document needs an update of the list of
document names in the `validate-documents` job and of the counts in `.fileassert.yaml`.

## Documentation

### Markdown Guidelines

All markdown files must follow these rules (enforced by LintMark):

- Maximum line length: 120 characters
- Use ATX-style headers (`# Header`)
- Lists must be surrounded by blank lines
- Use reference-style links: `[text][ref]` with `[ref]: url` at document end
- **Exceptions**:
  - `README.md` uses absolute URLs (it's included in the NuGet package)
  - AI agent markdown files (`.github/agents/*.agent.md`) use inline links
    `[text](url)` so URLs are visible in agent context

### Spell Checking

All files are spell-checked using TextLint. **Never** add a word to the `.textlint.yaml` word list in order to silence a
spell-checking failure. Doing so defeats the purpose of spell-checking and reduces the quality of the repository.

- If TextLint flags a word that is **misspelled**, fix the spelling in the source file.
- If TextLint flags a word that is a **genuine technical term** (tool name, project identifier, etc.) and is spelled
  correctly, raise a **proposal** (e.g. comment in a pull request) explaining why the word should be added. The
  proposal must be reviewed and approved before the word is added to the list.

### Help Cards

PrintMark ships help cards: Markdown files with a small block of front matter that people and AI tools read, embedded in
the assemblies by the HelpCards package. The cards of the library are in `src/DemaConsulting.PrintMark/Help/Cards/`
(`_source.md` names the source `printmark-library` and lists the root topics), and the cards of the tool are in
`src/DemaConsulting.PrintMark.Tool/Help/` (the source `printmark-tool`). The unit is described in
`docs/design/print-mark-library/print-mark-help.md`; read it before you add a card.

- **One card, one file.** The path is the id: `markdown/tables.md` is the card `markdown/tables`, a child of `markdown`.
  File names are lower-case letters, digits, and single hyphens. A root card that has children lists them in `children`,
  and a root card is also added to `PrintMarkHelp.RootIds` and to `children` of `_source.md` (the test compares them).
- **Front matter.** `title`, a `summary` (at most 100 characters; 80 for a root card), `tags`, `see-also` (every id must
  exist), and `examples`. Tags come from the closed vocabulary in `HelpTags`: every card needs a scope tag (`authoring`,
  `design`, `diagnostics`, `limits`, `hosting`, `file-access`), and the cards of a tree carry the area tag of their root
  (`markdown`, `project`, `theme`).
- **Body.** No level-one heading, a language on every fenced block, and lines of at most 120 columns after the links
  have been expanded (leave room: a link prints as the words that name its target). A card has at most 6000 characters,
  and a root card with children at most 3500, because it is an index page; the overlay of the tool counts too. Use US
  spelling, and write the sections in the order purpose, keys or syntax, defaults, diagnostics, and links.
- **No command line in a library card.** The cards of the library never use the name of the tool as a command, never
  write an option such as `--strict`, and never have an example of the kind `command`; a test enforces it. The file
  names `printmark.yaml`, the key `printmark: 1`, and `printmark-theme` are allowed. Commands belong to the overlay
  cards of the tool (`extends: <library card id>` with `command` examples that state their `exit` and `expect`, and a
  `## Command line` section), which the test of the tool runs against the built tool.
- **Examples compile.** A card that shows files has examples of the kind `source` with inline `content` and a `save-as`
  name: the complete project, theme, and Markdown files of the card, which must compile in strict mode with no warning
  (the test compiles every card). A fragment is a `snippet`. A saved file cannot end in `.md`, so name Markdown files
  `.markdown`. Do not use `{{` in an example without `tokens: false`; write `\{{` in a body for a literal `{{`.
- **Numbers come from the code.** A limit that a card states is a token (`{{yamlMaxChars}}`) whose value is read from
  the constant in `PrintMarkHelp.Tokens`; add the token there (and make the constant `internal`) instead of typing the
  number.
- **Keep the cards true.** A change to a key, a default, or a limit changes the card that describes it in the same pull
  request. A new diagnostic code needs a row in the card `errors/codes` (a test compares the card with the codes of the
  compiler), and a card that names a code must name a code that exists.

Run the help tests with `dotnet test --project test/DemaConsulting.PrintMark.Tests --filter-namespace "*Tests.Help"` and
the tests of the tool for the overlays; both are part of `pwsh ./build.ps1 -All`.

## Quality Checks

Before submitting a pull request, ensure all quality checks pass.

While developing, the scripts can limit themselves to what your change affects (compared with `origin/main`,
including uncommitted files). Each script requires a scope and prints its usage with `-Help`; run the full
`-All` checks below before submitting:

```pwsh
pwsh ./build.ps1 -Changed    # build and test only the test projects the changes affect
pwsh ./fix.ps1 -Changed      # auto-fix only the changed file types
pwsh ./lint.ps1 -Changed     # run only the lint checks whose inputs changed
```

### 1. Build and Test

```bash
# Build the project
dotnet build --configuration Release

# Run unit tests
dotnet test --configuration Release
```

All tests must pass with zero warnings. The script equivalent is `pwsh ./build.ps1 -All`.

### 2. Linting

```pwsh
# After making changes: applies dotnet format, markdown, and YAML fixes silently
pwsh ./fix.ps1 -All

# Before submitting a pull request: all linters must pass
pwsh ./lint.ps1 -All
```

### 3. Code Coverage

Maintain or improve code coverage. Run the tests with coverage using the options that CI uses:

```bash
dotnet test --configuration Release --coverlet --coverlet-output-format opencover
```

## Commit Messages

Write clear, concise commit messages:

- Use present tense ("Add feature" not "Added feature")
- Use imperative mood ("Move cursor to..." not "Moves cursor to...")
- Limit first line to 72 characters
- Reference issues and pull requests when applicable

Examples:

- `Add support for custom page margins`
- `Fix crash when an input file is empty`
- `Update documentation for the --number-headings option`
- `Refactor line breaking for better testability`

## Pull Request Process

1. **Update Documentation**: Update relevant documentation for your changes
2. **Add Tests**: Include tests that cover your changes
3. **Run Quality Checks**: Ensure all linters, tests, and builds pass
4. **Submit PR**: Create a pull request with a clear description
5. **Code Review**: Address feedback from maintainers
6. **Merge**: Once approved, a maintainer will merge your PR

### Pull Request Template

When creating a pull request, include:

- **Description**: What changes does this PR introduce?
- **Motivation**: Why are these changes needed?
- **Related Issues**: Link to any related issues
- **Testing**: How have you tested these changes?
- **Checklist**:
  - [ ] Tests added/updated
  - [ ] Documentation updated
  - [ ] All tests pass
  - [ ] Code follows style guidelines
  - [ ] No new warnings introduced

## Requirements Management

PrintMark uses [DemaConsulting.ReqStream][reqstream] for requirements traceability:

- The root `requirements.yaml` includes the requirements files under `docs/reqstream/`, which mirror the software
  structure (`print-mark-library`, `print-mark-tool`, `ots`, and `shared`)
- Each requirement should be linked to test cases
- Run `dotnet reqstream` to generate requirements documentation
- Use the `--enforce` flag to ensure all requirements have test coverage

## Release Process

Releases are managed by project maintainers. The process includes:

1. Run the **Release** workflow with the version to release
2. The workflow builds and tests across all supported platforms and generates the documents
3. It packs both NuGet packages (the library and the tool) with that version
4. It creates the GitHub release with artifacts and release notes
5. It publishes the packages to NuGet using Trusted Publishing

Every dependency of both packages is a stable release (`DemaConsulting.PdfKit.Core`, `DemaConsulting.PdfKit.Signing`,
`DemaConsulting.CanvasNet.Viewer`, and `DemaConsulting.FileScope` among them), so a stable version such as `0.1.0` can
be released. Keep it that way: NuGet refuses to pack a stable version of a package that has a prerelease dependency
(warning NU5104, an error in this repository), so a prerelease dependency must not be added to either package.
A version with a suffix, such as `0.2.0-beta.1`, is published as a prerelease. Builds on push use versions such as
`0.0.0-run.123`, which are prerelease versions.

## Getting Help

- **Questions**: Use [GitHub Discussions][discussions]
- **Bugs**: Report via [GitHub Issues][issues]
- **Security**: See [SECURITY.md][security] for vulnerability reporting

## License

By contributing to PrintMark, you agree that your contributions will be licensed under the MIT License.

Thank you for contributing to PrintMark!

[code-of-conduct]: https://github.com/demaconsulting/PrintMark/blob/main/CODE_OF_CONDUCT.md
[dotnet-download]: https://dotnet.microsoft.com/download
[csharp-conventions]: https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions
[reqstream]: https://github.com/demaconsulting/ReqStream
[discussions]: https://github.com/demaconsulting/PrintMark/discussions
[issues]: https://github.com/demaconsulting/PrintMark/issues
[security]: https://github.com/demaconsulting/PrintMark/blob/main/SECURITY.md
[verapdf]: https://verapdf.org
