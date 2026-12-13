## Utilities

![Utilities Structure](UtilitiesView.svg)

### Overview

The `Utilities` subsystem provides shared utility functions for the PrintMark tool. It supplies reusable,
independently testable helpers consumed by other subsystems. Its primary responsibility is safe file-path
manipulation, protecting callers from path-traversal vulnerabilities when constructing paths from caller-supplied
inputs, and preparing the folder of an output file. The `Utilities` subsystem contains one unit: `PathHelpers`.

### Interfaces

**PathHelpers.SafePathCombine**: Combines a base path and a relative path, rejecting any result that escapes the base
directory.

- *Type*: In-process .NET static method.
- *Role*: Provider.
- *Contract*: Accepts `string basePath` and `string relativePath`. Returns the combined path produced by
  `Path.Join(basePath, relativePath)` after verifying that the resolved result remains within `basePath`. Preserves
  the caller's relative/absolute style and the relative components exactly as supplied (no normalization): a `..`
  segment is accepted when the resolved path stays inside `basePath` (for example `sub/../file.txt`), and rejected
  when it resolves outside (for example `../x` or `a/../../x`); a name that only begins with dots (`..data`) is an
  ordinary name.
- *Constraints*: Throws `ArgumentNullException` for null inputs; throws `ArgumentException` when `relativePath` is
  rooted (absolute, drive-relative, or root-relative) or the combined path escapes the base directory; may propagate
  `NotSupportedException` or `PathTooLongException` from underlying BCL path operations.

**PathHelpers.CreateParentDirectory**: Creates the folder that will hold an output file.

- *Type*: In-process .NET static method.
- *Role*: Provider.
- *Contract*: Accepts `string filePath`. Creates every missing folder of the file's path; an existing folder is left
  unchanged. Does not create the file.
- *Constraints*: Throws `ArgumentNullException` for a null path and `ArgumentException` for an empty, blank, or
  invalid path; propagates `IOException` and `UnauthorizedAccessException` when a folder cannot be created. Callers
  report these as errors.

### Design

The `Utilities` subsystem contains only the `PathHelpers` unit. It has no dependencies on other tool units or
subsystems; it uses only .NET BCL types (`Path`, `Directory`, `ArgumentNullException`).

`PathHelpers.SafePathCombine` is a pure utility method: it performs no file-system I/O, holds no state, and throws
immediately on invalid input. It is the helper for joining a caller-supplied path component under a base directory;
code that joins fixed, known-relative names (such as the `SelfTest` subsystem's log and temporary directory paths)
uses `Path.Join` directly. No other unit of the tool calls `SafePathCombine`; it is a tested helper of the subsystem.

`PathHelpers.CreateParentDirectory` is the one place that prepares an output file path: every output file the tool
writes (the `--log` file opened by `Context`, the `--results` file written by `Validation`, and the PDF file written
by `CompileCommand`) passes through it first, so a missing folder is created the same way everywhere.
