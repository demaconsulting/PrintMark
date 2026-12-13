### PathHelpers

![Utilities Structure](UtilitiesView.svg)

#### Purpose

`PathHelpers` is a static utility class for file paths. Its responsibility is to create the missing folder of an output
file before the file is written.

#### Data Model

`PathHelpers` holds no instance state. The class is `internal static` with no fields or properties.
`CreateParentDirectory` creates folders on the file system.

#### Key Methods

**CreateParentDirectory**: Creates the folder that will hold an output file.

- *Parameters*: `string filePath` — path of the output file, absolute or relative to the current directory.
- *Returns*: `void`.
- *Preconditions*: `filePath` is non-null and not empty or blank.
- *Postconditions*: The folder of `filePath` exists; the file itself is not created.

Steps: (1) reject a null, empty, or blank path via `ArgumentException.ThrowIfNullOrWhiteSpace`; (2) resolve the path
with `Path.GetFullPath` and take its folder with `Path.GetDirectoryName`, returning when there is none (a root path);
(3) call `Directory.CreateDirectory`, which creates every missing folder and leaves an existing folder unchanged. Every
output path the tool writes passes through this method, so a missing output folder is handled in one place.

#### Error Handling

`CreateParentDirectory` throws `ArgumentNullException` for a null path and `ArgumentException` for an empty or blank
path, and propagates `ArgumentException` (a malformed path, such as one with a NUL character), `NotSupportedException`
(an unsupported path format), `IOException` (for example, a file has the folder's name, or `PathTooLongException`), and
`UnauthorizedAccessException` from the BCL. It does not report errors itself; callers turn these exceptions into an
`Error:` message and exit code 1.

#### Dependencies

- **.NET BCL** — `Path`, `Directory`, `ArgumentNullException`, and related types are the only dependencies. No other
  tool units or subsystems are used.

#### Callers

- **Validation** — calls `PathHelpers.CreateParentDirectory` before writing the results file.
- **Context** — calls `PathHelpers.CreateParentDirectory` before opening the log file.
- **CompileCommand** — calls `PathHelpers.CreateParentDirectory` before writing the PDF file.
