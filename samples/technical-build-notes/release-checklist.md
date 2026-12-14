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

## Approval

The change control board approves the release after it has seen the completed checklist. Return to the
[purpose of these notes](build-notes.md) or to the [list of tools](build-notes.md#tools) if a step is unclear.
