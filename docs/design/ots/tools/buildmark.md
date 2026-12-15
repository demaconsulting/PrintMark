## BuildMark

### Purpose

DemaConsulting.BuildMark is used to generate build-notes documentation from the Git history of the
repository and the issues and pull requests of its GitHub origin. It was chosen because it reads the
history and queries the GitHub API directly, giving the pipeline a single source of truth for the
changes of a build (commits, issues, pull requests) without requiring hand-maintained release notes.
It does not read GitHub Actions workflow-run metadata.

### Features Used

- Markdown build-notes report generation for a build version
- Git integration for reading the origin remote URL, the current commit, version tags, and commit
  history
- Issue tracking integration for including linked GitHub issues and pull requests
- Rules-based routing of items into report sections

Known-issues reporting (`--include-known-issues`, inclusion of open bugs in the generated report) is
a BuildMark capability that its self-validation exercises. The CI invocation does not pass the option
and the repository has no `.buildmark.yaml`, so known issues are available but not used by the CI
pipeline.

### Integration Pattern

BuildMark is invoked as a `dotnet tool` (`dotnet buildmark`) from the `.github/workflows/build.yaml`
CI workflow during the build-docs job to produce
`docs/build_notes/generated/build_notes.md`. It is a stateless CLI invocation — each run reads
its inputs, writes its markdown output, and exits; there is no initialization, configuration
object, or disposal step beyond the command-line arguments supplied on each invocation.

The CI invocation supplies these inputs:

- **Repository and connector**: BuildMark runs `git` in the checked-out clone to read the URL of the
  `origin` remote and the current commit, so the job needs a clone with an `origin` remote and full
  history. Under GitHub Actions (the `GITHUB_ACTIONS` environment variable is set) the GitHub
  connector is used.
- **Authentication**: the job passes its token in the `GH_TOKEN` environment variable; BuildMark
  uses it for the GitHub API calls that fetch the issues and pull requests.
- **`--build-version`**: the version of the build (the workflow input), which BuildMark compares with
  the previous release to decide which changes belong in the report.
- **`--report`**: the path of the Markdown report to write
  (`docs/build_notes/generated/build_notes.md`). A missing folder is created and an existing file is
  overwritten.
- **`--depth`**: the heading depth of the report (`1`), so the report can be embedded as a chapter
  of the Build Notes document.

On failure (for example an invalid version, no `origin` remote, a missing or rejected token, or a
report that cannot be written) BuildMark prints an error message and exits with code 1. The CI step
fails and the pipeline stops, so no Build Notes document is built from a missing or partial report.
