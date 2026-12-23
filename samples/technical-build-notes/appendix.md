# Pinned toolchain {#sec:toolchain}

The build uses exactly the versions listed here. A different version is a deviation and needs the approval of the
change control board.

## Compiler and libraries

The firmware compiles with the pinned compiler release. The libraries come from the vendor archive that is recorded in
the build record.

### Verification of the archive

The checksum of the archive is compared with the value in the build record before the first build of a release.

## Flashing tools

The programming tool of the signing machine is pinned the same way; its version is printed on the label of the
checklist.

# Calibration limits {#sec:limits}

The limits below apply to the sensor calibration page. A value outside a limit stops the release. The fault codes that a
unit shows are in @sec:faults, and @sec:toolchain gives the pinned versions.

## Temperature channel

The temperature channel holds its calibration within the stated tolerance between 5 °C and 45 °C.

## Pressure channel

The pressure channel is calibrated at three set points and verified at a fourth.
