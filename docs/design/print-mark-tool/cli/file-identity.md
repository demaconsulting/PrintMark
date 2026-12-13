### FileIdentity

![Cli Structure](CliView.svg)

#### Purpose

`FileIdentity` decides whether two file names reach the same file on this file system. The tool must never overwrite or
truncate one of its inputs with an output (the PDF file or the log file), and two names can reach one file in ways that
a comparison of the text misses: a symbolic link or junction on the file itself or on any folder of its path, and a
letter-case variant on a case-insensitive volume. The unit answers the question for `CompileCommand` and `Context`, so
that the rule exists once.

#### Data Model

`FileIdentity` holds no state. The class is `internal static` and thread-safe.

**MaxLinkDepth**: `int` constant — 40, the most links that are followed while one path is resolved. A longer chain, or
a loop of links, ends the resolution and leaves the rest of the path as it is.

#### Key Methods

**GetCanonicalPath**: Gets the canonical full path of a file.

- *Parameters*: `string path` — the path as typed; the file need not exist.
- *Returns*: `string` — the full path in which every existing link, in every folder of the path and in the file name,
  is replaced by its final target; the part of the path that does not exist is appended as typed.
- *Preconditions*: `path` is not null (`ArgumentNullException`) and is a valid, non-empty path (`ArgumentException`).
- *Postconditions*: The result is fully qualified and contains no link that could be resolved.

Steps: (1) make the path fully qualified with `Path.GetFullPath`, which also removes `.` and `..` segments; (2) walk the
path from its root, one name at a time, adding each name to the path built so far; (3) after each name, ask whether the
path built so far is a link (`FileSystemInfo.LinkTarget`) and, if so, replace it by its final target
(`FileSystemInfo.ResolveLinkTarget(returnFinalTarget: true)`); (4) because a target can itself lie below a link, the
target is canonicalized with the same walk, one link deeper; (5) the names after the last link are appended in the
same way, so a link in a folder is replaced before the names below it are looked at. This resolves every link on the
path, which resolving only the file name would not: `real/input.md` and `link-to-real/input.md` have the same canonical
path. A name that does not exist is not a link and is appended as typed, so the name of an output file that has not
been written yet has a canonical path too. A link that cannot be resolved (a loop, a broken link, or one that the user
may not read: `IOException` or `UnauthorizedAccessException`) is not followed, and the depth limit of 40 links ends a
chain of links that leads back to itself.

**IsSameFile**: Determines whether two paths name the same file.

- *Parameters*: `string first`, `string second` — the paths as typed; the files need not exist.
- *Returns*: `bool` — `true` when the canonical paths are equal, or differ only in letter case and the file system
  treats them as one file.

Computes the canonical path of each argument with `GetCanonicalPath`. Equal canonical paths are the same file. Paths
that differ in more than letter case are different files. Paths that differ only in letter case are the same file when
the file system treats them as one: both exist and have the same size, creation time, and last write time. Whether case
matters is a property of the volume (Windows and the default macOS volumes ignore it, Linux does not), so the unit asks
the file system and does not branch on the platform. On a case-sensitive volume a case-variant name that exists is a
different file; two such files with the same size and both time stamps would be taken for one, which is the safe side
because the tool then refuses to write instead of overwriting. Hard links are not detected: two hard-linked names are
taken for two files.

**Canonicalize**, **ResolveLink**: private helpers. `Canonicalize` is the walk described above, with the number of
links followed so far; `ResolveLink` returns the final target of a link, or `null` when the path is not a link or the
link cannot be resolved.

#### Error Handling

`GetCanonicalPath` and `IsSameFile` throw `ArgumentNullException` for a null path and `ArgumentException` for an empty
or malformed path, and propagate `NotSupportedException` and `PathTooLongException` from `Path.GetFullPath`; the callers
report these as an `Error:` line with exit code 1 (a malformed log path is wrapped by `Context` as a failure to open the
log file). A link that cannot be resolved is not an error: it is compared by its own path. The unit never modifies a
file.

#### Dependencies

- **.NET BCL** — `Path`, `File`, `FileInfo`, `DirectoryInfo`, and `FileSystemInfo` (`LinkTarget` and
  `ResolveLinkTarget`); no other tool unit or subsystem is used.

#### Callers

- **CompileCommand** — `CheckArguments` asks whether two input files are one file and whether an input file is the
  output file.
- **Context** — `OpenLogFile` asks whether the log file is an input file or the output file, before the log file is
  opened.
