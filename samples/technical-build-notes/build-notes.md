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

Table: Build matrix for release 3.4.0

| Artifact | Board | Toolchain | Size (KiB) | Signed |
| :----------- | :--------- | :-------- | -------: | :------: |
| `ocu-main-std.bin` | Standard | 12.2 | 812 | Yes |
| `ocu-main-ext.bin` | Extended temperature | 12.2 | 846 | Yes |
| `ocu-boot.bin` | Both | 12.2 | 64 | Yes |
| `ocu-defaults.cfg` | Both | None | 4 | No |
| `ocu-release.zip` | Both | Packaging script 77 | 1,402 | Yes |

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

| Component | Version | Purpose | Licence |
| :-------------------- | :------- | :----------------------------- | :-------- |
| Real-time kernel | 10.5.1 | Task scheduling and timers | MIT |
| Network stack | 2.8.0 | Ethernet and IPv4 services | BSD-3 |
| Filesystem driver | 1.4.2 | Wear-levelled flash storage | MIT |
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
| Network time client | 1.7.3 | Clock synchronisation | BSD-2 |
| Web interface | 6.1.0 | Status pages | Proprietary |
| Certificate store | 2.0.2 | Trusted certificates | Proprietary |
| Update agent | 3.3.0 | Field update installer | Proprietary |

## Source control

The release is built from a tagged commit. The tag name has the form `ocu-3.4.0`, and the commit it names must be on
the main line and must have passed the full test suite.

```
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

The compile stages take most of the time, as the chart shows.

![Build time per stage for a typical release build, in minutes](images/build-times.png){width=60%}

## Preparing the machine

Create the virtual machine from the approved image, install the pinned tools, and confirm their versions with the
version report script. The report is attached to the build record.

## Building the images

Run the build script once for each board. The script writes the images to the output folder and prints a checksum for
each of them.

```
./build.sh --board standard --release
./build.sh --board extended --release
```

> Never rebuild an image to "refresh" a checksum. A different checksum means a different build, and a different build
> needs a new record.

## Signing and packaging

The images are signed on the signing machine, which holds the key. The packaging script then collects the signed
images, the bootloader, and the release notes into one archive and prints its checksum for the build record.

# Known issues

The issues below were open when the release was approved. None of them affects safety, and each has a workaround.

## Slow start after a power dip

If the supply drops for less than a second, the unit can take up to forty seconds to restart its network interface.
Waiting is the workaround; the unit recovers by itself.

## Calibration prompt shown twice

On the extended-temperature board the calibration prompt is shown twice after a factory reset. Dismissing the second
prompt is harmless.

## Fault codes

A unit that detects a fault shows a code on the service console. The table lists every code of this release.

Table: Fault codes shown on the service console

| Code | Area | Meaning | Action |
| ------- | --------- | -------------------------------- | ------------------------ |
| E101 | Power | Supply below the operating limit | Check the supply and restart |
| E102 | Power | Supply dip shorter than one second | Wait for the unit to recover |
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

# Revision history

Revision A was the first issue for review. Revision B incorporates the comments of the change control board and adds
the known issues above.
