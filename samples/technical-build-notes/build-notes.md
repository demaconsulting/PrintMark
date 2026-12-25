# Purpose

These notes describe how release 3.4.0 of the Orchid control unit firmware is built, what it contains, and what is
known to be wrong with it. They are written for the production engineers who prepare the images and for the support
staff who answer questions about a unit in the field.

The document is a sample. The company, the product, and every identifier in it are fictitious.

# Scope

The notes cover the main controller firmware and the bootloader. They do not cover the operator panel firmware, which
is released on its own schedule and has its own notes. The [release checklist](release-checklist.md) at the end lists
the evidence to keep, and the [known issues](#known-issues) are described below.

## Included components

- The main controller image, built for the standard and the extended-temperature board.
- The bootloader, built once and shared by both boards.
- The configuration defaults, which are compiled into the main image.

Table: Build matrix for release 3.4.0 {#tbl:matrix}

| Artifact | Board | Toolchain | Size (KiB) | Signed |
| :----------- | :--------- | :-------- | -------: | :------: |
| `ocu-main-std.bin` | Standard | 12.2 | 812 | Yes |
| `ocu-main-ext.bin` | Extended temperature | 12.2 | 846 | Yes |
| `ocu-boot.bin` | Both | 12.2 | 64 | Yes |
| `ocu-defaults.cfg` | Both | None | 4 | No |
| `ocu-release.zip` | Both | Packaging script 77 | 1,402 | Yes |

@Tbl:matrix lists the artifacts. The faults that a unit can show are in @sec:faults, and the calibration limits that
stop a release are in @sec:limits (see [@sec:limits, page]).

## Excluded components

The operator panel firmware and the factory test fixtures are excluded. Where a fixture depends on a feature of this
release, the dependency is stated in the section on known issues.

# Build environment

The build runs on a clean virtual machine created from the approved image. No developer workstation is used for a
release build, so that the result does not depend on a particular person's tools.

## Tools

Every tool is pinned to an exact version. The list below is the complete set; a tool that is not listed is not used.

1. Cross compiler, release 12.2.
2. Linker and image tools, release 2.40.
3. Packaging script, revision 77.
4. Signing utility, release 5.1.

Table: Pinned third-party components and their versions

| Component | Version | Purpose | License |
| :-------------------- | :------- | :----------------------------- | :-------- |
| Real-time kernel | 10.5.1 | Task scheduling and timers | MIT |
| Network stack | 2.8.0 | Ethernet and IPv4 services | BSD-3 |
| Filesystem driver | 1.4.2 | Wear-leveled flash storage | MIT |
| Crypto library | 3.9.1 | Image verification | Apache-2.0 |
| Command shell | 0.9.7 | Serial service console | MIT |
| JSON parser | 4.2.0 | Configuration import | MIT |
| Compression library | 1.3.1 | Archive and update payloads | Zlib |
| Time library | 5.0.3 | Real-time clock handling | MIT |
| Hash library | 2.1.0 | Checksums for images | BSD-2 |
| Logging library | 1.12.4 | Event log ring buffer | MIT |
| Board support package | 7.2.0 | Drivers for both boards | Proprietary |
| Boot protocol | 1.1.0 | Update handshake | Proprietary |
| Test harness | 3.0.4 | Unit tests in the build | MIT |
| Memory allocator | 2.6.2 | Fixed-block pools | MIT |
| Watchdog service | 1.5.0 | Supervised restart | Proprietary |
| Diagnostics module | 4.4.1 | Self-test and fault codes | Proprietary |
| Network time client | 1.7.3 | Clock synchronization | BSD-2 |
| Web interface | 6.1.0 | Status pages | Proprietary |
| Certificate store | 2.0.2 | Trusted certificates | Proprietary |
| Update agent | 3.3.0 | Field update installer | Proprietary |

## Service connector

The service console is reached through the service connector, which is described in the data sheet of the unit. Page 2
of the data sheet lists the pins, and @fig:pins shows that page.

![Service connector pins, page 2 of the data sheet](images/ocu-sheet.pdf#page=2){#fig:pins width=60%}

## Source control

The release is built from a tagged commit. The tag name has the form `ocu-3.4.0`, and the commit it names must be on
the main line and must have passed the full test suite.

```text
git checkout ocu-3.4.0
git describe --tags --exact-match
```

# Build procedure

The procedure is the same for every release. A step that fails is reported to the build owner and the build is started
again from the first step on a fresh machine.

The stages run in a fixed order. A failure in any stage stops the run, as the flow below shows.

```mermaid {caption="Build and release flow" width=100%}
flowchart LR
  A[Prepare] --> B[Compile] --> C[Link] --> D{Tests pass?}
  D -- yes --> E[Sign] --> F[Package]
  D -- no --> G[Report]
```

The compile stages take most of the time, as @fig:times shows.

![Build time per stage for a typical release build, in minutes](images/build-times.png){#fig:times width=60%}

## Expected run time $E[T]$

The elapsed time $T$ of one run is the sum of the times $t_i$ of its $n$ stages, and the compile stage is the largest
term. A failed run starts again from the first step, so when a run fails with the probability $p$, the expected time is
longer by the factor $1/(1-p)$:

$$E[T] = \frac{1}{1-p} \sum_{i=1}^{n} t_i$$ {#eq:expected}

A build that fails once in ten runs therefore takes about $1.11$ times as long as a single run. For the four stages of
a release the sum reads

$$T = t_{\mathrm{compile}} + t_{\mathrm{link}} + t_{\mathrm{sign}} + t_{\mathrm{package}}$$

and @eq:expected multiplies it by the expected number of runs. @tbl:expected gives the factor for three failure
probabilities, for a run of 20 minutes.

Table: Expected time of a run for the failure probability $p$ {#tbl:expected}

| Failure probability $p$ | Factor $\frac{1}{1-p}$ | Expected time (min) |
| :---------------------- | ---------------------: | ------------------: |
| 0.05 | $1.05$ | 21.1 |
| 0.10 | $1.11$ | 22.2 |
| 0.25 | $1.33$ | 26.7 |

A signed image goes through the boot sequence in @fig:boot before it runs. The sequence was drawn in Visio and is
shown as it is saved.

![Boot sequence of a signed image](images/boot-sequence.vsdx){#fig:boot width=90%}

The evidence for a build is kept on one sheet, shown in @fig:evidence. The sheet is a small SVG file that has its own
style sheet and gradients, and it links the build-time chart and the data-sheet page above. PrintMark draws the sheet as
vector graphics with real text, and it draws the linked chart and page as images inside it. The soft shadow under the
blue bar is an SVG filter, so PrintMark draws that one bar as an image with a transparent background.

![Build evidence sheet: the data-sheet page and the build-time chart](images/build-evidence.svg){#fig:evidence width=90%}

## Preparing the machine

Create the virtual machine from the approved image, install the pinned tools, and confirm their versions with the
version report script. The report is attached to the build record.

## Building the images

Run the build script once for each board. The script writes the images to the output folder and prints a checksum for
each of them.

```text
./build.sh --board standard --release
./build.sh --board extended --release
```

> Never rebuild an image to "refresh" a checksum. A different checksum means a different build, and a different build
> needs a new record.

## Signing and packaging

The images are signed on the signing machine, which holds the key. The packaging script then collects the signed
images, the bootloader, and the release notes into one archive and prints its checksum for the build record.

# Release automation

The release build is driven by scripts so that two people following the procedure produce the same files. This chapter
shows the parts of the automation that production engineers most often need to read or adjust.

::: note
The scripts are kept in the `tools/release` folder of the firmware repository. Change them only through a reviewed
change request, because the checksums in the release record depend on their exact behavior.
:::

## Image verification

The verification step reads the manifest that the build writes next to each image and checks every entry. The first
listing shows the core of the checker, with the lines that decide the exit status marked.

```{.csharp line-numbers highlight=14-17 caption="Manifest checker (excerpt)"}
using System.Security.Cryptography;

namespace Orchid.Release;

/// <summary>Checks the files of a release against the manifest written by the build.</summary>
public static class ManifestChecker
{
    // Returns the number of files that do not match their recorded checksum.
    public static int Check(string folder, IReadOnlyDictionary<string, string> manifest)
    {
        var failures = 0;
        foreach (var (name, expected) in manifest)
        {
            var actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(folder, name))));
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            {
                failures++;
                Console.Error.WriteLine($"MISMATCH {name}: expected {expected}, found {actual}");
            }
        }

        return failures;
    }
}
```

::: warning
A checksum that does not match is never a reason to edit the manifest. Rebuild the image on a fresh machine and start
the record again.
:::

## Release script

The release script runs the build for both boards, verifies the result, and packages the files. It is written for
PowerShell 7 and is shown at a smaller size so that its longest lines stay on one line.

```{.powershell font-size=8.5pt wrap=false caption="Release script (excerpt)"}
#requires -Version 7
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('standard', 'extended')][string[]] $Board,
    [string] $Output = './out',
    [switch] $Sign
)

$ErrorActionPreference = 'Stop'
<# Every board gets its own folder, so that a failed run never mixes images. #>
foreach ($name in $Board) {
    $target = Join-Path $Output $name
    New-Item -ItemType Directory -Path $target -Force | Out-Null
    Write-Host "Building $name image into $target ..."
    & ./build.sh --board $name --release --output $target
    if ($LASTEXITCODE -ne 0) { throw "Build of the $name image failed with exit code $LASTEXITCODE" }
}

$files = Get-ChildItem -Path $Output -Recurse -File | Where-Object { $_.Extension -in '.bin', '.cfg' }
$lines = $files | ForEach-Object { '{0}  {1}' -f (Get-FileHash $_.FullName).Hash, $_.Name }
$lines | Set-Content "$Output/manifest.txt"
if ($Sign -and (Test-Path env:SIGNING_KEY)) { & ./sign.sh --key $env:SIGNING_KEY "$Output/manifest.txt" }
```

## Configuration

The build is described by one file. The values below are the ones used for release 3.4.0.

```yaml
# release.yaml: inputs of the release build
release: 3.4.0
boards:
  - name: standard
    flash-kib: 1024
    signed: true
  - name: extended
    flash-kib: 1024
    signed: true
toolchain: &toolchain
  version: "12.2"
  options: [-O2, -Wall]
notes: |
  Built from tag ocu-3.4.0
  on a clean virtual machine.
verify: {checksums: true, retries: 0}
```

The same values are published to the support portal as a JSON document, and the project file lists the stages that
the build runs.

```json
{
  "release": "3.4.0",
  "boards": ["standard", "extended"],
  "signed": true,
  "flashKib": 1024,
  "known": null,
  "toolchain": { "version": "12.2", "options": ["-O2", "-Wall"] }
}
```

```{.xml caption="Stage list of the build project"}
<?xml version="1.0" encoding="utf-8"?>
<!-- Stages run in the order written; a failure stops the run. -->
<Project Name="ocu-release" DefaultStage="package">
  <Stage Id="compile" Parallel="true">
    <Input Include="src/**/*.c" />
  </Stage>
  <Stage Id="link" DependsOn="compile" Image="$(Board)" />
  <Stage Id="package" DependsOn="link"><![CDATA[zip -r ocu-release.zip out/]]></Stage>
</Project>
```

::: {custom-style="Warning" title="Keep the signing key private"}
The signing key must never be written to a build log. The release script reads it from the environment and passes it
only to the signing utility.

- Do not echo the variable.
- Do not store the key in the repository.
:::

# Known issues

The issues below were open when the release was approved. None of them affects safety, and each has a workaround.

## Slow start after a power dip

If the supply drops for less than a second, the unit can take up to forty seconds to restart its network interface.
Waiting is the workaround; the unit recovers by itself.

## Calibration prompt shown twice

On the extended-temperature board the calibration prompt is shown twice after a factory reset. Dismissing the second
prompt is harmless.

## Fault codes {#sec:faults}

A unit that detects a fault shows a code on the service console. @Tbl:faults lists every code of this release.

Table: Fault codes shown on the service console {#tbl:faults}

| Code | Area | Meaning | Action |
| ------- | --------- | -------------------------------- | ------------------------ |
| E101 | Power | Supply below the operating limit | Check the supply and restart |
| E102 | Power | Supply dip shorter than one second[^dip] | Wait for the unit to recover |
| E103 | Power | Brown-out reset during start | Replace the power module |
| E110 | Clock | Real-time clock lost its time | Set the time again |
| E111 | Clock | Time source not reachable | Check the network cable |
| E120 | Storage | Flash block wear above 80 percent | Plan a board exchange |
| E121 | Storage | Configuration file damaged | Restore the defaults |
| E122 | Storage | Log area full | Export and clear the log |
| E130 | Network | Link down | Check the cable and the switch |
| E131 | Network | Address conflict | Assign a different address |
| E132 | Network | Gateway not reachable | Check the gateway setting |
| E133 | Network | Certificate expired | Install a new certificate |
| E140 | Sensor | Temperature sensor open circuit | Check the sensor wiring |
| E141 | Sensor | Temperature outside range | Let the unit reach room temperature |
| E142 | Sensor | Calibration data missing | Run the calibration |
| E150 | Update | Image signature invalid | Download the image again |
| E151 | Update | Image for the wrong board | Select the correct image |
| E152 | Update | Update interrupted | Repeat the update |
| E160 | Panel | Operator panel not answering | Reseat the panel cable |
| E161 | Panel | Panel firmware too old | Update the panel firmware |
| E170 | Process | Watchdog restart | Read the log and report it |
| E171 | Process | Task overrun | Report it with the log |
| E172 | Process | Out of memory | Restart and report it |
| E180 | Safety | Output stuck on | Switch off at the supply |
| E181 | Safety | Interlock open | Close the cover |
| E190 | Factory | Test mode left on | Switch the test mode off |

[^dip]: The limit of one second is the hold-up time of the supply, measured at the power connector with the
    standard board fitted.

    The same dip on the extended-temperature board is covered by the known issue "Slow start after a power dip".

# Terms and units

## Terms and abbreviations

CCB
: The change control board, which approves every release.

OCU
: The Orchid control unit, the product that the firmware runs on.

Toolchain
: The compiler, linker, and image tools that are pinned for a release.
: A change to any of them needs a new build record.

## Units and values

The standard board has 1024 KiB of flash and 256 KiB of RAM.[^kib] The unit draws at most 12 W from a 24 V supply, and
the board measures 85 cm^2^. The extended-temperature board runs from -40 to 85 °C, and its sensor is calibrated against
H~2~O at 0 °C and CO~2~ at 400 ppm.^[Both reference points are those of the calibration procedure of the sensor maker.]
A checksum is a SHA-256 value, which can take 2^256^ different values.

[^kib]: One KiB is 1024 bytes. The sizes in the build matrix use the same unit.

## Test traceability

The requirement ids and the names of the tests are long and have no spaces, so a narrow column breaks them after an
underscore, a dot or a hyphen and before a capital letter, without a hyphen of its own; copying the text still gives the
name whole, such as `Firmware_PowerSupply_DipShorterThanOneSecond_UnitRecoversWithoutRestart`.

Table: Requirements and the tests that verify them

| Requirement | Verified by | Result |
| ----------- | ----------- | ------ |
| OCU-Firmware-PowerDipRecovery | Firmware_PowerSupply_DipShorterThanOneSecond_UnitRecoversWithoutRestart | Passed |
| OCU-Firmware-ClockSetAfterOutage | Firmware_RealTimeClock_LostTime_IsSetAgainFromTheNetworkTimeSource | Passed |
| OCU-Update-SignatureCheck | Update_ImageSignature_InvalidImage_IsRejectedAndTheOldImageStaysActive | Passed |

# Review history

Revision A was the first issue for review. Revision B incorporates the comments of the change control board and adds
the known issues above.
