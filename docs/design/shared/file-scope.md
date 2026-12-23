## FileScope

This document describes the integration and usage design for the `FileScope` Shared Package (the
`DemaConsulting.FileScope` NuGet package). FileScope is produced by another repository of the same program, so this
document records the advertised features that PrintMark relies on and how PrintMark consumes them, not the design of the
package.

### Advertised Features Consumed

Each feature has one requirement in `docs/reqstream/shared/file-scope.yaml`.

- **Trusted scope** (`PrintMark-Shared-FileScope-TrustedScope`) — `Scope.Trusted()` creates a scope that follows links,
  enforces no roots, and takes the working directory at that moment as its base folder.
- **Paths against an explicit base folder** (`PrintMark-Shared-FileScope-BaseFolder`) — `Scope.Resolve` and every read
  or write resolve a relative path against the base folder of the scope, never against the working directory of the
  process after the scope was created.
- **Link policy** (`PrintMark-Shared-FileScope-LinkPolicy`) — the creator of a scope chooses with
  `ScopeOptions.LinkMode` how symbolic links and junctions are treated: `Follow` (followed wherever they lead, no
  roots), `Within` (followed only when the final target is under an allowed root), or `Block` (refused). `Scope.Create`
  requires at least one root for `Within` and `Block`, refuses roots for `Follow`, and refuses a root that does not
  exist. In the contained modes a path outside the roots is refused for reading and writing, and the decision is made on
  the opened file, so a link planted between a check and an open cannot redirect it.
- **Scope options** (`PrintMark-Shared-FileScope-ScopeOptions`) — `Scope.Create` requires at least one root for `Within`
  and `Block`, refuses roots for `Follow`, and refuses a root that does not exist, each with a stable fault
  (`InvalidOption` or `NotFound`), when the scope is created.
- **Hard links in the contained modes** (`PrintMark-Shared-FileScope-HardLinkPolicy`) — files with more than one hard
  link are refused in the contained modes (fault `HardLinkRefused`) unless `ScopeOptions.AllowHardLinks` is set.
- **Whole-file reads** (`PrintMark-Shared-FileScope-ReadFile`) — `Scope.ReadAllText` (UTF-8, a byte order mark honored)
  and `Scope.ReadAllBytes` read a regular file; a missing file is a `FileNotFoundException` that names the path.
- **Reads without exceptions** (`PrintMark-Shared-FileScope-TryRead`) — `Scope.TryReadAllText` and
  `Scope.TryReadAllBytes` give the content, or answer `false` with the decision (a message and a stable fault,
  `NotFound` for a missing file) for a missing file or a path that the scope refuses. The project, theme, font, and
  picture readers use them so that a file that cannot be read becomes a diagnostic that names the file and the reason.
- **Glob matching** (`PrintMark-Shared-FileScope-Glob`) — `Scope.Glob(PatternList, GlobOptions)` lists the files that
  match a pattern below the base folder of the scope in a fixed order, and returns the diagnostics of the walk. A folder
  link is reported and not entered unless the options say so, so a pattern does not reach files that the link policy
  of the scope does not allow. The project loader expands the file patterns of a part with it (`GlobOptions.Default`).
- **Atomic output writes** (`PrintMark-Shared-FileScope-AtomicWrite`, `-AtomicWrite-Folders`, `-AtomicWrite-Links`, and
  `-AtomicWrite-Failure`) — `Scope.WriteFile`, `Scope.WriteAllText`, and `Scope.Write(path, Action<Stream>)` write a
  temporary file in the folder of the destination and rename it over the destination in one step, create the missing
  folders, replace a symbolic link or hard link at the destination instead of writing through it, and leave no partial
  or temporary file when the write fails. The streaming form hands the callback the stream of the temporary file, so no
  content is buffered a second time (a design property that no requirement states, because it is not observable): the
  tool saves the PDF file with it, and writes its results file with the text form; the library writes the bytes of a
  compiled file with the byte form.
- **Crash-safe log stream** (`PrintMark-Shared-FileScope-CrashSafeLog`) — `Scope.CreateOrReplace` replaces the
  destination with a new, empty file when it is opened, creates the missing folders, keeps the previous file when the
  open fails, replaces a symbolic link or hard link at the destination as a name and never writes through it, and
  returns an ordinary write stream, so that entries flushed one by one are readable from a new handle after the writer
  is abandoned (the durability of a flushed write to an ordinary stream; a guarantee of the storage device is not
  claimed). On Windows the handle holds delete access, so another process (and a read through the same scope) can open
  the file while it is open only when its share mode includes `FileShare.Delete`; that is a platform note, and the tool
  reads the log only after it was closed.
- **Real-path reporting** (`PrintMark-Shared-FileScope-RealPath`) — `Scope.TryGetRealPath` reports the real path of an
  existing entry, or of a missing entry below an existing folder, with symbolic links, junctions, and the on-disk letter
  case resolved, and `PathIdentity.Comparer` compares paths with the rules of the platform.
- **File identity** (`PrintMark-Shared-FileScope-FileIdentity`) — `Scope.TryIsSameFile` tells whether two existing paths
  name one file by the identity of the file, which also recognizes two hard links of it.
- **Existence checks** (`PrintMark-Shared-FileScope-ExistenceCheck`) — `Scope.TryFileExists` answers whether a path
  names an existing regular file, and answers `false` with the decision (a message and a stable fault) instead of
  throwing for a path that the scope refuses.
- **Scratch workspaces** (`PrintMark-Shared-FileScope-ScratchWorkspace`) — `ScratchDirectory.Create(prefix)` creates a
  uniquely named folder with a trusted scope over it (`Path`, `Scope`, and `PathOf`) and deletes it with everything in
  it when it is disposed, through a link-safe tree deletion that never enters a link or touches its target.
- **Scratch fixture helpers** (`PrintMark-Shared-FileScope-ScratchFixtures`, tests only) — `ScratchDirectory.Write`
  (bytes), `WriteText`, and `CreateFolder` create a fixture or folder below the scratch workspace, creating the missing
  folders, and return the full path.
- **Link creation** (`PrintMark-Shared-FileScope-LinkCreation`, tests only) — `LinkKind` (`HardLink`, `Junction`,
  `SymbolicLinkFile`, `SymbolicLinkFolder`), `ScratchDirectory.TryCreateLink`, and `ScratchDirectory.CanCreateLink`
  create a link inside the scratch workspace with operating-system calls and answer a refusal of the machine to create
  the kind of link with a reason instead of throwing. A link name or target that is rooted or leaves the workspace is
  an invalid argument, not a capability of the machine: `TryCreateLink` throws a `PathException` (fault `Escapes`) for
  it before it creates anything.
- **Required links** (`PrintMark-Shared-FileScope-RequiredLinks`, tests only) — with the environment variable
  `FILESCOPE_REQUIRE_LINKS=1`, `ScratchDirectory.IsLinkRequired(kind)` is true for each kind the operating system can
  create, so a test fails instead of skipping on a machine that lacks it. The CI test step sets the variable on every
  operating system.
- **Exception contract** (`PrintMark-Shared-FileScope-ErrorContract`) — `PathException` derives from
  `ArgumentException`, `PathAccessException` derives from `UnauthorizedAccessException`, and a missing file is a
  `FileNotFoundException`.
- **Banned-API list** — the package ships `BannedSymbols.FileScope.txt` in its build-transitive assets; the project
  property `FileScopeBannedApis` enables it for the Roslyn banned-API analyzer. It has no requirement of its own,
  because it has no behavior to test: the build fails (rule RS0030) when the library or the tool uses a banned API.

FileScope also offers listing, metadata queries, deletion, exclusive creation, and a read-only scope.
PrintMark does not use these features and does not claim them. The shared command-line helper for the file access
options (`FileAccessCommandLine`) is planned in FileScope and is not part of the release that PrintMark uses, so the
tool parses `--file-access` and `--allow-root` itself, following the command-line contract of FileScope.

### Integration Pattern

- **The library takes the scope from the caller.** `MarkdownSource.FromFile(Scope, path)` and
  `PrintMarkCompiler.Compile(sources, Scope, path)` read and write the Markdown and PDF files, and the other reads
  (the pictures of the Markdown, the fonts and images of in-memory themes through `CompileOptions.ImageScope`, and
  everything that a project loads) go through a `Scope` as well: every file goes through the `Scope` that the caller
  creates, owns, and disposes. The library never creates a scope of its own and
  never uses the working directory, so the base folder, the link mode, and the roots of the caller govern every file,
  now and for the files that later versions resolve relative to the Markdown files. The one exception is the private
  scratch folder that the library makes (with `ScratchDirectory`, a random name, and confinement to itself) to export a
  diagram to vector graphics. The folder is part of the tool and not content of the document, so the library always has
  access to it, whatever the caller's scope (none, confining, or trusted), and neither consults nor widens the scope.
  `Scope` is part of the public
  API of the library, so FileScope is a package dependency of the library.
- **One scope per run in the tool.** `Context` creates one scope from the command line (`--file-access` and
  `--allow-root`, see below), exposes it as `Context.Files`, and disposes it with the context. Every later path is
  resolved by the scope, so the tool never depends on hidden process state. The commands receive the scope through the
  context.
- **The file access options.** Without options the scope is trusted (`Scope.Trusted()`: follow, no roots, base folder
  the working directory taken once). `--file-access follow|within|block` selects the link mode (values in any letter
  case, the last one wins, default `follow`), and `--allow-root <folder>` (repeatable) names the roots; `--allow-root`
  alone implies `within`, and `--allow-root` with `--file-access follow` is an error. Without a root, `within` and
  `block` use the working directory as the only root. A contained scope is created with
  `Scope.Create(new ScopeOptions { BaseDirectory, LinkMode, Roots })`, with the base folder taken from the trusted scope
  (`Scope.BaseDirectory`), so the tool reads the working directory in one place only. The options, values, default, and
  messages follow the command-line contract of FileScope for every tool of DEMA Consulting; PdfKit.Tool, the other tool
  of the program that adopts FileScope, uses the trusted scope only and offers no option yet.
- **Units that use the package.** `Context` owns the scope, opens the log (`CreateOrReplace`), and decides whether two
  paths name one file (`TryGetRealPath`, `Resolve`, `PathIdentity.Comparer`, and `TryIsSameFile`). `CompileCommand` asks
  whether the inputs exist (`TryFileExists`), reads them through `MarkdownSource.FromFile`, and saves the PDF file
  (`Write` with a stream callback). `Validation` writes the results file (`WriteAllText`) and creates a
  `ScratchDirectory` for each self-test. The `Compiler` unit of the library reads and writes through the scope of the
  caller. The project loader reads the project, theme, metadata, and attachment files (`TryFileExists`,
  `TryReadAllText`, `TryReadAllBytes`), expands file patterns (`Glob`), and writes a matched path relative to the base
  folder (`BaseDirectory`); the font and picture readers read through `TryReadAllBytes`; and the link targets resolve
  a linked file to its real path (`TryGetRealPath`).
- **The log file.** `Context.OpenLogFile` opens the log with `Scope.CreateOrReplace` and wraps the stream in a
  `StreamWriter` with `AutoFlush`. The destination is replaced when the stream is opened, so the previous log is kept
  when the open fails, the missing folder is created, and a link or hard link at the log path is replaced as a name and
  never written through. The tool needs no stream of its own and no suppression of the banned-API rule for the log. On
  Windows the open log cannot be queried through its path, so `Context` finds the real path of the log before it opens
  it and compares a later path with that.
- **The banned-API rule.** The library project and the tool project set
  `<FileScopeBannedApis>true</FileScopeBannedApis>`, which adds the list that FileScope ships
  (`BannedSymbols.FileScope.txt`) to the Microsoft.CodeAnalysis.BannedApiAnalyzers package (rule RS0030, an error in the
  build). The list bans the System.IO file-system access that bypasses a scope, so the projects keep no list of their
  own and have no suppression: every file and path operation goes through a scope. The test projects do not enable the
  list; they use `ScratchDirectory` and the other helpers where practical, and the System.IO APIs for reading back what
  the code under test wrote.
- **Test helpers.** The tests use `ScratchDirectory.Create` for their temporary folders and its `Write`, `WriteText`,
  and `CreateFolder` helpers for fixtures. The tool tests add one small helper, `LinkGate`
  (`test/DemaConsulting.PrintMark.Tool.Tests/LinkGate.cs`), which creates a link with `ScratchDirectory.TryCreateLink`
  and, when `CanCreateLink` says that the machine cannot create the kind, skips the test with the reason of FileScope
  or, when `ScratchDirectory.IsLinkRequired` says that the run requires the kind (CI sets `FILESCOPE_REQUIRE_LINKS=1`),
  fails it. The library tests and the direct tests of the package do the same with a private helper. The tests that back
  a requirement through a hard link or a junction need no privilege on Windows and run everywhere; the symbolic link
  tests are additional evidence where the machine allows them.
- **Framework and release status.** FileScope targets `net10.0` and `net11.0` among others, the same as PrintMark, and
  has no runtime dependencies. The package is a stable release, as are PdfKit and CanvasNet, so none of them
  forces PrintMark to be a prerelease version (see *Shared Package Integration Design*).
- **Package references.** The library project, the tool project, the library and tool test projects, and the OTS test
  project reference the package directly.

### Assumptions

- A trusted scope follows symbolic links and junctions and enforces no roots; that is how the tool behaves for the
  person who runs it, who is allowed to read and write what the account can.
- A contained scope in the `within` mode follows a link only when its final target is under a root, and in the `block`
  mode refuses every link; both refuse a path outside the roots. The decision is made on the opened file.
- `TryGetRealPath` reports the real path for any existing file or folder reachable through a link, and
  `PathIdentity.Comparer` treats two real paths as equal exactly when the platform treats them as the same entry
  (ignoring letter case on Windows and macOS, ordinal elsewhere).
- `TryIsSameFile` compares the identity of two existing files, so two hard links of one file are the same file. In the
  contained modes a file with more than one hard link is refused for reads and queries unless the options allow hard
  links, so such a file is reported as an error when it is an input; the tool then falls back to the real-path
  comparison for the other decisions. A write replaces a hard link at the destination as a name in every mode.
- `Write`, `WriteFile`, and `WriteAllText` replace the destination with one rename, so a link or hard link at the
  destination is replaced and the file it pointed to is never changed, and a failed write leaves the destination and no
  temporary file. `CreateOrReplace` does the same when the stream is opened.
- Path failures derive from the base exception types that the tool reports as expected failures (see
  `Program.IsExpectedError`), so no code of the tool catches the package types by name.
- The package does not use the working directory of the process after the scope was created, and a disposed scope is not
  used again.
