## SbomMark

This document describes the integration and usage design for the `SbomMark` OTS software item.

### Purpose

SbomMark (`DemaConsulting.SbomMark.MSBuild` and `DemaConsulting.SbomMark.Tool`) is chosen to give the library
package and the tool package their software bill of materials (SBOM): a CycloneDX 1.6 and an SPDX 2.3 document that
describe the package, the components it contains, and the files it ships. Consumers of the packages can use them to
inventory the dependencies and match them against vulnerability data. SbomMark replaces Microsoft.Sbom.Targets, which
does not follow project references: the SBOM of the tool listed only the direct references of the tool project, not the
assemblies that the tool ships through the library.

### Features Used

- Generation of the SBOMs during `dotnet pack`, embedded in the package at
  `_manifest/cyclonedx_1.6/manifest.cdx.json` and `_manifest/spdx_2.3/manifest.spdx.json`
- Reading of the restore graph (`project.assets.json`) of the packed project, including the packages that come through
  a project reference, so that the SBOM of the tool lists every assembly that the tool bundles
- Package verification (`sbommark verify`), which compares every file of the package with the files
  that the SBOM lists
- Conformance checking (`sbommark check --profile ntia-2021`), which evaluates the SBOM against the
  NTIA 2021 minimum elements
- Reviewed license conclusions (`SbomMarkConclude`)
- Built-in self-validation suite (`--validate`)

### Integration Pattern

The MSBuild extension is a build-time package reference of both projects (`PrivateAssets="All"`), so it never becomes
a dependency of a package. The projects set no SBOM identity or supplier properties: the identity of the SBOM comes
from the nuspec of the package, and its supplier defaults to the package authors. `src/Directory.Build.props` sets
`SbomMarkConformance` to `ntia-2021`, so that `dotnet pack` evaluates the same conformance profile as the CI gate, and
lists the reviewed license conclusions (`SbomMarkConclude`) of the third-party and DEMA Consulting packages that the
library and the tool ship, so that each of them carries a concluded license in the SBOM. An item names the package and
the license that it declared at review, and no version: it covers every resolved version of the package (the CanvasNet
packages, for one, carry an older FileScope in their own SBOMs), and it applies only while the package still declares
that license, so a package that declares another one is reported (`SBM3049`) and reviewed again. The tool project lists
the one conclusion that only the tool needs (TestResults). A stale
review (`SBM3046`, `SBM3049`) is a warning that does not fail the pack.

The tool project references the library project, so its SBOM lists the library and every package that the library
brings in: Markdig, SharpYaml, PdfKit, FileScope, CanvasNet, and the Fonts packages. Build-only packages (analyzers,
SourceLink, ApiMark, and SbomMark itself) stay in the SBOM as excluded components and are not evaluated as shipped
components.

The `sbommark` command is also consumed as a dotnet tool restored from the tool manifest. The CI
build job runs `dotnet sbommark --validate --results artifacts/sbommark-self-validation-{os}.trx`
before the build. After `dotnet pack` it loops over the packages in
`src/DemaConsulting.PrintMark/bin/Release/*.nupkg` and `src/DemaConsulting.PrintMark.Tool/bin/Release/*.nupkg` and,
for each one, runs `dotnet sbommark verify <package>` and `dotnet sbommark check <package> --profile ntia-2021`, which
fail the build on any finding. A further informational step runs
`dotnet sbommark check <package> --profile bsi-tr-03183-2` for each package and never fails the job.
The build job also runs
`dotnet fileassert --results artifacts/fileassert-sbommark-{os}.trx sbommark`, which asserts that each
package contains both SBOMs, that the tool SBOM names the components behind the assemblies that the tool ships, and
stores the results as OTS evidence. Each invocation is a single process call with no persistent state.
