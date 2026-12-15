## Version numbers

A version number is a message to the people who use the software. Increase the first number when something they rely
on stops working, the second when something new is added, and the third when only a defect is fixed.

Pre-release versions carry a suffix and are ordered before the release they lead up to. A package with a suffix is
never installed by accident, which is exactly the point.

1. Choose the next version from the list of changes since the last release.
2. Record the version in one place only.
3. Let the pipeline stamp every artifact with it.

## Signing

Every package is signed in the last stage of the pipeline, on a machine that does nothing else. The signing key never
leaves that machine and no developer holds a copy.

```text
sign --key release --input packages/ --timestamp
verify --input packages/
```

The verify step runs straight afterwards and again on the machine that publishes. Two checks in two places catch a
mistake in either one.

## Publishing

Publishing is the only step that cannot be undone, so it is the only step that waits for a person. The person confirms
the version, the change list, and the signature, and then presses one button.

> Releasing on a Friday is allowed. It is simply that nobody ever regrets waiting until Monday.

## After the release

Tag the commit, archive the artifacts, and read the first day's error reports with more attention than usual. If a
serious defect appears, withdraw the package first and investigate second.
