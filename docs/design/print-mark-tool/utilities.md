## Utilities

![Utilities Structure](UtilitiesView.svg)

### Overview

The `Utilities` subsystem provides shared utility functions for the PrintMark tool. It supplies reusable,
independently testable helpers consumed by other subsystems. Its responsibility is preparing the folder of an output
file. The `Utilities` subsystem contains one unit: `PathHelpers`.

### Interfaces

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

`PathHelpers.CreateParentDirectory` is the one place that prepares an output file path: every output file the tool
writes (the `--log` file opened by `Context`, the `--results` file written by `Validation`, and the PDF file written
by `CompileCommand`) passes through it first, so a missing folder is created the same way everywhere.
