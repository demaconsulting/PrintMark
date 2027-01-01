## HelpCards

This document describes the integration and usage design for the `HelpCards` OTS software item (the
`DemaConsulting.HelpCards` NuGet package).

### Purpose

HelpCards provides the built-in help of the library and of the tool. It turns Markdown help cards embedded in an
assembly into a validated catalog, merges the cards of the library with the overlays and the cards of the tool, serves
`printmark help` from that catalog for people and AI agents, and supplies the test helpers that prove the cards are
valid and that their examples work. Like the other DEMA Consulting packages that this repository uses, it is produced by
another repository and is treated as an OTS item.

### Features Used

- **`HelpSource.FromAssembly`** — exposes the cards folder that the package build targets embed in an assembly (`Help`
  in the tool, `Help\Cards` in the library through `HelpCardsDirectory`), and **`WithTokens`** gives the cards of the
  library the numbers of the code constants.
- **`HelpSource.Imports`** and overlay cards (`extends`) — the source of the tool imports the source of the library, so
  that an overlay of the tool adds command examples and a command-line section to a library card, and a card of the tool
  links to a library card by its local id.
- **`HelpCli`** and **`HelpCliOptions`** — the command-line helper that answers the `help` command, and the pointer
  sentence (`Footer`) for the usage text. `GetCatalogConfiguration` gives the tests the composition that the tool
  ships.
- **`HelpCatalogBuilder`** — `AddSource`, `TagVocabulary`, and `ExpectedRoots` fix the cards, the allowed tags, and the
  set of topics; the library applies its vocabulary of tags to the builder of a host.
- **`HelpCardValidator`** and **`HelpExampleRunner`** — test helpers: the validator reports defects in the cards (with a
  rule of the library that forbids command-line text in its cards), and the runner runs every command example against
  the built tool and reports differences between the stated and the actual exit code and output.
- **MSBuild targets** shipped in the package — embed the cards folder as resources of the assembly.

### Integration Pattern

`PrintMarkHelp` (library) and `HelpCommand` (tool) are the only units that use the package at run time; creating their
`HelpSource` values and the `HelpCli` performs no I/O and needs no disposal. `Program.Main` calls
`HelpCommand.Default.TryRun` before `Context.Create`, and the package builds the catalog only when the first argument is
`help`.

The library and the tool project reference the package directly, because only a project with its own package reference
embeds cards; the library keeps the reference as an ordinary dependency (its public API exposes `HelpSource` and
`HelpCatalog`), and the resources are named by the assembly (`DemaConsulting.PrintMark.Help/...` and
`DemaConsulting.PrintMark.Tool.Help/...`), so the two sets do not collide. The test projects receive the test helpers
through their project references, and the OTS test project (`test/OtsSoftwareTests`) references the package directly to
prove the help command, the validator, the example runner, and the composition of an imported source with an overlay,
with cards held in memory. The package is stable, so the project files reference it by a plain minimum version;
upgrading it requires re-running the help tests and a review of this design.

The root topic index prints the header `Help topics (printmark help <topic>):` followed by one `id  description` row
per root topic, so the help tests assert the header and match each root topic id at the start of a row, not a
`printmark help <id>` line.
