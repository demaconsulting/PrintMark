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
- **Files on another volume** (`PrintMark-Shared-FileScope-OtherVolume`, FileScope 0.4.1) — on Windows, `Scope.TryOpen`
  opens a rooted path on another drive than the base folder of the scope, decided by the roots and the link mode like
  any file (the identity of the opened file decides, never the text of the path), and gives the resource an *anchored*
  location, whose path is the file as written with its drive (`X:/docs/build.log`). Only a resolver makes such a
  location: `ContentLocation.Parse` and `TryParse` refuse that text as rooted, so PrintMark never turns the location of
  a resource back into a relative one; the name of a source that `MarkdownSource.FromResource` reads from another drive
  is the anchored path, and the files that the document names are looked for next to it as text in the folder of the
  name, through the same resolver. On Linux and macOS no location is anchored.
- **Link policy** (`PrintMark-Shared-FileScope-LinkPolicy`) — the creator of a scope chooses with
  `ScopeOptions.LinkMode` how symbolic links and junctions are treated: `Follow` (followed wherever they lead, no
  roots), `Within` (followed only when the final target is under an allowed root), or `Block` (refused). `Scope.Create`
  requires at least one root for `Within` and `Block`, refuses roots for `Follow`, and refuses a root that does not
  exist. In the contained modes a path outside the roots is refused for reading and writing, and the decision is made on
  the opened file, so a link planted between a check and an open cannot redirect it.
- **Scope options** (`PrintMark-Shared-FileScope-ScopeOptions`) — `Scope.Create` requires at least one root for `Within`
  and `Block`, refuses roots for `Follow`, and refuses a root that is not an existing regular file or folder, each with
  a stable fault (`InvalidOption` or `NotFound`), when the scope is created.
- **File roots** (`PrintMark-Shared-FileScope-FileRoots`) — a root may be one regular file: the scope allows exactly
  that file (by its identity, so a file that replaces it is refused), read-only; a pattern that names the file selects
  it, and the files that it names need their folder as a root.
- **Nested roots** (`PrintMark-Shared-FileScope-NestedRoots`) — a root inside another root is placed by the identity of
  the folder it names, in either order; a nested root that is reached through a link that the link mode does not allow
  is refused when the scope is created, so the caller names the real path.
- **Hard links in the contained modes** (`PrintMark-Shared-FileScope-HardLinkPolicy`) — files with more than one hard
  link are refused in the contained modes (fault `HardLinkRefused`), for a read and for a write, unless
  `ScopeOptions.AllowHardLinks` is set.
- **Name validation** (`PrintMark-Shared-FileScope-NameValidation`) — a file name component that is too long
  (`TooLong`) or not a valid name (`InvalidName`) is refused in every scope, also when links are followed.
- **The command line of the file access options** (`PrintMark-Shared-FileScope-CommandLineContract`) —
  `FileAccessCommandLine` parses `--file-access` and `--allow-root`, gives their help lines and messages, refuses the
  legacy values with their replacement, and creates the content scope with the default roots of a contained run
  (`CreateContentScope`), so every tool of the program reads the options the same way.
- **Whole-file reads** (`PrintMark-Shared-FileScope-ReadFile`) — `Scope.ReadAllText` (UTF-8, a byte order mark honored)
  and `Scope.ReadAllBytes` read a regular file; a missing file is a `FileNotFoundException` that names the path.
- **Reads without exceptions** (`PrintMark-Shared-FileScope-TryRead`) — `Scope.TryReadAllText` and
  `Scope.TryReadAllBytes` give the content, or answer `false` with the decision (a message and a stable fault,
  `NotFound` for a missing file) for a missing file or a path that the scope refuses. The project and theme readers use
  them so that a file that cannot be read becomes a diagnostic that names the file and the reason.
- **Resolver of resources** (`PrintMark-Shared-FileScope-ResourceResolver`) — `IResourceResolver.TryOpen(reference,
  referrer, out resource, out decision)` opens a reference relative to the `ContentLocation` of the file that names it,
  and answers without throwing, with the decision and its reason; a missing file is a miss (`PathDecision.IsMissing()`),
  and anything else (outside the roots, a link that is not followed, a reference that is never local such as a remote
  address, a network path, or a device) is a refusal. `Scope` is a resolver; the content of a compilation (pictures, the
  files that pictures name, theme fonts and images) is read through one.
- **Layering resolvers** (`PrintMark-Shared-FileScope-ResourceOverlay`) — `Overlay` makes a resolver that asks the upper
  layer first and goes on to the lower layer for a miss. A reference by an absolute path, or through the parent folder,
  goes on to the lower layer only when the upper layer holds files in memory (such a layer has no absolute namespace); a
  scope above a lower layer is final, so its refusal stands and the lower layer is never asked. PrintMark never builds
  an overlay itself: a host that wants memory over disk passes `memory.Overlay(scope)`.
- **Limits** (`PrintMark-Shared-FileScope-ResourceLimits`) — `WithLimits(ResourceLimits)` refuses a resource over the
  size limit before it is read (`TooLarge`) and a resource over the limit on the number of distinct resources
  (`TooMany`), without counting a repeat or a miss, and rejects a negative limit. The default of PrintMark is 16 MiB for
  each resource and no limit on the number.
- **Files in memory** (`PrintMark-Shared-FileScope-MemoryResources`) — `MemoryResources` holds files under logical paths
  and serves them through the same resolver interface, so a document and everything it names can be compiled with no
  file; `Recording()` lists what was asked, which the tests use to prove that a compilation asks only for the files that
  the document names.
- **Glob matching** (`PrintMark-Shared-FileScope-Glob`) — `Scope.Glob(PatternList, GlobOptions)` lists the files that
  match a pattern below the base folder of the scope in a fixed order, and returns the diagnostics of the walk. A folder
  link is reported and not entered unless the options say so, so a pattern does not reach files that the link policy
  of the scope does not allow. The project loader expands the file patterns of a part with it (`GlobOptions.Default`).
- **Atomic output writes** (`PrintMark-Shared-FileScope-AtomicWrite`, `-AtomicWrite-Folders`, `-AtomicWrite-Links`, and
  `-AtomicWrite-Failure`) — `Scope.WriteFile`, `Scope.WriteAllText`, and `Scope.Write(path, Action<Stream>)` write a
  temporary file in the folder of the destination and rename it over the destination in one step, create the missing
  folders, and leave no partial or temporary file when the write fails. A link or hard link at the destination follows
  the link mode of the scope: a scope that follows links (the trusted scope, which every output that the invoker chose
  uses) replaces the link as a name and never writes through it; in the contained modes `Block` refuses a link at the
  name, `Within` writes through a symbolic link to a target under a folder root (the link stays, the temporary file is
  made in the folder of the target), and a hard-linked name is refused unless `AllowHardLinks` is set; the file of a
  file root is never replaced. The streaming form hands the callback the stream of the temporary file, so no content is
  buffered a second time (a design property that no requirement states, because it is not observable): the tool saves
  the PDF file with it, and writes its results file with the text form; the library writes the bytes of a compiled file
  with the byte form.
- **Staged write stream** (`PrintMark-Shared-FileScope-CrashSafeLog`) — `Scope.OpenWriteAtomic` writes into a temporary
  file in the folder of the destination (named `.fs-` and twelve lowercase hexadecimal digits and `.tmp`, a stable
  pattern that `Scope.IsTemporaryName` recognizes), creates the missing folders, refuses a folder at the destination,
  and replaces the destination in one step only when the stream is committed; a stream that is disposed without a commit
  removes the temporary file and leaves the destination as it was. A link or hard link at the destination is decided as
  for the other writes (see *Atomic output writes*). The stream is write-only and not seekable, and a flush writes the
  content to the temporary file (and makes it durable unless the scope is relaxed), so entries flushed one by one are
  readable from a new handle while the stream is open. On Windows the folder of the destination stays open until the
  stream is committed or disposed, so a test that deletes the folder disposes the stream first; a commit over a file
  that has an open read handle fails there, which is why all reads of a run are over before any output is committed. The
  tool writes every output this way and decides at the commit whether the destination is a file that the run read.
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

FileScope also offers listing, metadata queries, deletion, moving, exclusive creation, and a read-only scope.
PrintMark does not use these features and does not claim them.

### Integration Pattern

- **The library takes the scope and the resolver from the caller.** `MarkdownSource.FromFile(Scope, path)` and
  `PrintMarkCompiler.Compile(sources, Scope, path)` read and write the Markdown and PDF files, and the content of a
  document (the pictures of the Markdown, the files that the pictures name, the fonts and images of themes) is read
  through the content resolver of the compilation, `CompileOptions.Resources` (a `Scope`, files held in memory, an
  overlay of the two, or a resolver of the caller's own; the older `CompileOptions.ImageScope` is superseded by it),
  limited by `CompileOptions.ResourceLimits`; everything that a project loads goes through its `Scope`. Every file goes
  through the scope or the resolver that the caller creates, owns, and disposes. The library never creates a scope of
  its own and never uses the working directory, so the base folder, the link mode, and the roots of the caller govern
  every file, and the library has no file access of its own: a diagram is drawn in memory, so no scratch folder or
  temporary file is made, and with Markdown given as text, files in memory, and the PDF as a stream or bytes a
  compilation touches no file at all. `Scope` is part of the public API of the library, so FileScope is a package
  dependency of the library.
- **The order of an overlay is the policy.** A host that serves some files from memory and the rest from disk passes
  `memory.Overlay(scope)`: memory serves what it holds and the scope judges the rest, including an absolute path or a
  path through the parent folder, by its roots and links. `scope.Overlay(memory)` would let the scope refuse such a path
  with no chance for memory. The library tests prove both orders.
- **Two scopes per run in the tool.** `Context` creates the content scope from the command line (`--file-access` and
  `--allow-root`, see below), exposes it as `Context.Files`, and disposes it with the context; it also creates a trusted
  host scope with the same base folder, exposed as `Context.Host`, for the files that the invoker chose (`--theme`, the
  root project file, `--output`, `--log`, and `--results`), which those options do not confine. That is the one
  deliberate relaxation of confinement: a document cannot name a host input, a theme can read only the folder of its own
  file, and the content scope is unchanged (see *Host inputs* below). Every later path is resolved by a scope, so the
  tool never depends on hidden process state. The commands receive the scopes through the context.
- **Host inputs in the library.** `ThemeSource.FromHostFile(hostScope, path)` and
  `PrintMarkProject.Load(hostScope, contentScope, path, overrides)` take a host scope next to the content scope that the
  caller already gives (they must share the base folder). The host scope reads the theme file, the themes that it
  extends, and the root project file; the fonts and the layer images of a theme are read from the folder of its own file
  through `ThemeAssets`, an `IResourceResolver` over the host scope that opens only the references that the theme named
  and only files that lie in the folder of that theme (the real path of the opened handle decides,
  `Scope.TryGetRealPath` gives the folder, and a refusal is a `PathFault.Denied`), and is layered over the content
  resolver with `Overlay` for the fonts and the layer images only. Everything else that a document names goes through
  the content resolver as before.
- **The file access options.** The tool hands `--file-access` and `--allow-root` to `FileAccessCommandLine` (`Consume`,
  which takes the next argument as the value), so the values, the messages, the refusal of the legacy values (`any`,
  `roots`, `no-symlinks`, and both spellings of the combination, `roots,no-symlinks` and `no-symlinks,roots`, whose
  replacement is `block`), and the help lines are FileScope's, and the error envelope (`Error: {message}`, exit code 1)
  is the tool's. `Context` creates the trusted host scope first (`Scope.Trusted()`: follow, no roots, base folder the
  working directory taken once) and then the content scope with `CreateContentScope(host.BaseDirectory, sourceFiles)`,
  where the source files are the documents and configuration files of the command line: the project or Pandoc defaults
  file (given with `--project` or as an argument) and each Markdown input. Without options the content scope is
  `Scope.Trusted(baseDirectory)`. `--file-access within|block` selects the link mode (values in any letter case, the
  last one wins, default `follow`), and `--allow-root <folder or file>` (repeatable) names the roots; `--allow-root`
  alone implies `within`, and `--allow-root` with `--file-access follow` is an error in either order. With no root,
  `within` and `block` use the working directory and the folder of each source file; with roots, exactly those roots (a
  root is a regular file or a folder; nested roots are placed by file identity, and an explicit nested root through a
  link is refused when the scope is created). The tool never sets `AcceptReducedGuarantees` or `AllowHardLinks`, so a
  contained run refuses a network share and a hard-linked file, and there is no switch for either. The command-line
  paths are trusted (the host scope) and the files that documents name are confined (the content scope). The options,
  values, default, and messages follow the command-line contract of FileScope for every tool of DEMA Consulting;
  PdfKit.Tool, the other tool of the program that adopts FileScope, uses the trusted scope only and offers no option
  yet.
- **Units that use the package.** `Context` owns the scopes, opens the log through the host scope (`OpenWriteAtomic`, as
  a staged output), and decides with the host scope whether two paths name one file (`TryGetRealPath`, `Resolve`,
  `PathIdentity.Comparer`, and `TryIsSameFile`); it also keeps the read set, which asks for the identity of a file
  (`TryGetInfo`, `FileId`) and records the files that a watched resolver opened (`Resource.Identity`). `CompileCommand`
  asks whether the inputs exist (`TryFileExists`) and reads them through `MarkdownSource.FromFile` with the content
  scope; the PDF file is staged and committed by `Context.WriteOutputFile` (`OpenWriteAtomic`) through the host scope
  for `--output`. `Validation` writes the results file through the same method and creates a `ScratchDirectory` for each
  self-test. The `Compiler` unit of the library reads and writes through the scope of the caller. The project loader
  reads the project, theme, metadata, and attachment files (`TryFileExists`, `TryReadAllText`, `TryReadAllBytes`),
  expands file patterns (`Glob`), and writes a matched path relative to the base folder (`BaseDirectory`); the font and
  picture readers read through the content resolver (`TryOpen`, with the limits); and the link targets resolve a linked
  file to its real path (`TryGetRealPath`) when the content resolver is a scope.
- **The log file.** `Context.OpenLogFile` opens the log with `Scope.OpenWriteAtomic` through `StagedOutput` and wraps
  the stream in a `StreamWriter` with `AutoFlush`. The destination is untouched while the run goes on, the missing
  folder is created at once, and a link or hard link at the log path is replaced as a name when the log is committed and
  never written through. The tool needs no stream of its own and no suppression of the banned-API rule for the log.
- **File identity and its limits.** FileScope identifies a file by the operating system's file index (volume serial
  number and file index on Windows, device and inode on Linux and macOS), the same for every hard link of a file. The
  tool's scopes follow links and never accept reduced guarantees, so on a network or FAT volume the identity is whatever
  the file system reports; where it reports none, or an index that two hard links do not share, the read set falls back
  to the real path, which does not recognize a hard link there (best effort). An existing file whose identity and real
  path cannot be found is refused (fail closed). In a contained scope a file with more than one hard link is refused for
  queries, so the read set takes its identity from the real path of the file.
- **The banned-API rule.** The library project and the tool project set
  `<FileScopeBannedApis>true</FileScopeBannedApis>`, which adds the list that FileScope ships
  (`BannedSymbols.FileScope.txt`) to the Microsoft.CodeAnalysis.BannedApiAnalyzers package (rule RS0030, an error in the
  build). The list bans the System.IO file-system access that bypasses a scope, so every file and path operation goes
  through a scope. Since 0.3.0 the projects also keep a list of their own, `src/BannedSymbols.Text.txt`, that bans the
  reads that decode text without `TextDecoder` (`StreamReader`, `Scope.ReadAllText`, `Scope.TryReadAllText`,
  `Scope.ReadText`, and `Encoding.GetString`), so that no text input can skip the check for a file that is not valid
  UTF-8; the only suppressions are in `TextDecoder.cs` and in the self-test, which reads the log that the tool wrote
  itself. The test projects do not enable the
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
  has no runtime dependencies. A release of PrintMark uses released versions of FileScope, PdfKit, and CanvasNet, so
  none of them forces PrintMark to be a prerelease version (see *Shared Package Integration Design*); the project files
  reference each package by a plain minimum version.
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
  links are refused for reads, queries, and writes unless the options allow them, so such a file is reported as an error
  when it is an input; the tool then falls back to the real-path
  comparison for the other decisions.
- `Write`, `WriteFile`, and `WriteAllText` replace the destination with one rename, so a link or hard link at the
  destination of a scope that follows links is replaced and the file it pointed to is never changed; the contained
  modes decide a link at the destination by the link mode (refused, or written through to a target under a folder root)
  and refuse a hard-linked name. A failed write leaves the destination and no temporary file. `OpenWriteAtomic` does
  the same when the stream is committed.
- Path failures derive from the base exception types that the tool reports as expected failures (see
  `Program.IsExpectedError`), so no code of the tool catches the package types by name.
- A resolver that refuses a reference says so with a decision and a reason and never throws for an ordinary refusal; a
  miss is told from a refusal (`PathDecision.IsMissing()`), and a layer of files in memory is the only kind that lets an
  absolute path or a parent path fall through to a lower layer.
- The package does not use the working directory of the process after the scope was created, and a disposed scope is not
  used again.
