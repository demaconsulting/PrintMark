# Release checklist

The checklist is completed by the build owner for every release and attached to the build record. The steps follow the
[build procedure](build-notes.md#build-procedure); the known problems are listed in
[the known issues](build-notes.md#known-issues).

Table: Checklist items and their evidence

| Item | Evidence | Owner |
| :------------------------- | :---------------------------- | :----------- |
| Tag is on the main line | Output of the describe command | Build owner |
| Tests passed | Test report of the build | Build owner |
| Images signed | Signature log | Signing lead |
| Checksums recorded | Package script output | Build owner |

## Tasks before the release

The build owner ticks each task when it is done:

- [x] The tag `ocu-3.4.0` is on the main line
- [x] The full test suite passed on the clean machine
- [ ] The images are signed on the signing machine
- [ ] The checksums are recorded in the build record

## Approval

The change control board approves the release after it has seen the completed checklist. Return to the
[purpose of these notes](build-notes.md) or to the [list of tools](build-notes.md#tools) if a step is unclear.

The approval follows the path below, written as a Pandoc fence with the language as a class.

```{.mermaid caption="Approval path" width=80% imageClass="mermaid" format=svg}
flowchart LR
  A[Checklist complete] --> B{Board agrees?}
  B -- yes --> C[Release approved]
  B -- no --> D[Back to the build owner]
```
