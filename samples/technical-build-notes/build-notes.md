# Purpose

These notes describe how release 3.4.0 of the Orchid control unit firmware is built, what it contains, and what is
known to be wrong with it. They are written for the production engineers who prepare the images and for the support
staff who answer questions about a unit in the field.

The document is a sample. The company, the product, and every identifier in it are fictitious.

# Scope

The notes cover the main controller firmware and the bootloader. They do not cover the operator panel firmware, which
is released on its own schedule and has its own notes.

## Included components

- The main controller image, built for the standard and the extended-temperature board.
- The bootloader, built once and shared by both boards.
- The configuration defaults, which are compiled into the main image.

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

# Revision history

Revision A was the first issue for review. Revision B incorporates the comments of the change control board and adds
the known issues above.
