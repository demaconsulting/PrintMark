### LinkTargets

![Navigation Structure](NavigationView.svg)

The LinkTargets unit knows which files make up the document. Its source file is `Navigation/LinkTargets.cs`.

#### Purpose

A link from one Markdown file to another can only become a jump inside the PDF file when the target is an input of the
document. The unit answers that question, makes the web address of a file that is not an input, and carries the
settings (base address, root folder, strict mode) that decide what a link whose target cannot be followed does.

#### Data Model

An instance holds the names of the inputs by a key made from the path, the function that makes a key from a path, and
the three settings, which are read as `BaseUrl`, `RootFolder`, and `Strict`. With a file scope the key is the real path
of the file (so `sub/../b.md`, another case on Windows, and a symbolic link name the same input); without a scope it is
the normalized name with forward slashes. Keys are compared by the path identity rule of the operating system
(`PathIdentity` of the file scope: ignoring case on Windows and macOS, exactly on Linux), the same rule that the file
scope uses. The static `None` is the set for a document without file knowledge: no inputs, no base address, not strict.
A fourth setting, `DocumentWide` (on by default), tells the parser whether a link `#anchor` that names no heading of its
own file may resolve to the one heading of another file that has the anchor (the Pandoc rule); the factories take it as
an optional last argument. A fifth setting, `FirstAnchorWins` (off by default), lets such a link resolve to the first of
several other files in document order, as Pandoc does, instead of being reported; the factories take it after
`documentWide`, and it has no effect when `DocumentWide` is off.

#### Key Methods

##### LinkTargets.ForScope(...) and LinkTargets.ForNames(...)

Create the targets from the sources, the base address, the root folder, and the strict setting (and the scope for
`ForScope`). `ForScope` keys by real path through the scope and falls back to the lexical name when the scope cannot
make sense of a path; `ForNames` keys by normalized name. The first source with a key wins when two sources have the
same key. Preconditions: the sources (and the scope) are not null. When the content resolver of a compilation is not a
scope (files held in memory, or a resolver of the caller), the compiler uses `ForNames`, so the names of the inputs are
compared lexically: a resolver has no real paths to compare.

##### LinkTargets.TryFindSource(path, out sourceName)

Finds the input that a path, already resolved against the folder of the linking file, names, and returns the name that
the input was given.

##### LinkTargets.MakeUrl(path, fragment)

Makes `base/relative#fragment` for a file that is not an input, whether or not the file exists and whether or not it
lies under the root folder. The path and the root folder are normalized first (dot segments removed, so a root folder
written `./` or `.` is the base folder) and split into segments. The leading segments that the two share (compared by
the path identity rule) are dropped; for each segment that remains of the root folder, one `..` is put in front of the
rest of the path, so the path is expressed relative to the root folder and may step up out of it. Each name is escaped
as one URI component (so a colon cannot turn a name into a scheme), the `..` steps stay as they are, and the result is
resolved as an RFC 3986 relative reference against the base address, which is taken as a folder (a trailing slash is
added when it has none, so `..` leaves its last name): `https://example.com/repo/docs/proj/` and `../other/README.md`
give `https://example.com/repo/docs/other/README.md`. A step above the host root stops at the host root (RFC 3986
section 5.2.4) and is not an error. The fragment (decoded Markdown text) is encoded as one URI component. Only the
address is made: the method reads no file, calls no scope, and the result is never fetched, so a `..` in a link cannot
read a file. It returns null when there is no usable base address (see `IsValidBaseUrl`), when nothing is left of the
path (the path is the root folder itself), or when no relative path from the root folder exists (the root folder is
above the base folder of the scope and the path is not under it).

##### LinkTargets.IsValidBaseUrl(text)

True only for an absolute address with the scheme `http` or `https` that has no query and no fragment, because a path
is appended to it.

#### Error Handling

Null sources or a null scope raise `ArgumentNullException`. A path that the scope cannot resolve (a path exception, no
access, a disposed scope) is not an error: the lexical name is used as the key. What to do with a link that cannot be
followed is not decided here: the unit only carries the `Strict` setting, and the parser reports the diagnostic
(PM0006 for a target that cannot be linked, such as an unsupported scheme or path or a file outside the document with
no address, and PM0028 for a heading or file of the document that is not found; each a warning or, when strict, an
error).

#### Dependencies

- **Compiler**: `MarkdownSource`, for the names of the inputs.
- **FileScope** (Shared packages): `Scope` for real paths, `FsPath` for normalized names, and `PathIdentity` for the
  path comparison rule of the operating system.

#### Callers

The compiler creates the targets for each compilation (from the project settings or options) and hands them to the
parser, which asks `TryFindSource` and `MakeUrl` for every link that is not a link to an anchor of its own file. The
project file reader (the ProjectFile unit) calls `IsValidBaseUrl` to check the base address of a project.
