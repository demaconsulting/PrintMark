## Stages and their promises

Each stage takes an input, produces an output, and promises something about it. The compile stage promises that the
code builds; the test stage promises that the behavior is unchanged; the package stage promises that the artifact can
be installed on a clean machine.

When a stage cannot keep its promise it fails loudly and names the reason. A pipeline that fails quietly is worse than
one that does not run at all.

### Compile

The compile stage runs with warnings treated as errors. A warning that is allowed to stay soon becomes a hundred
warnings, and the one that matters is lost among them.

### Test

Tests run in parallel and must not share state. A test that needs another test to run first is really one test that has
been cut in two.

### Package

The package stage builds the installable artifact from the compiled output and nothing else. It never recompiles.

## Caching

Caches make pipelines fast and make failures mysterious. Cache only what is expensive to produce and cheap to verify,
and always key the cache on the content of the inputs, never on the date.

- Cache downloaded dependencies, keyed on the lock file.
- Cache compiled output only within one run.
- Never cache test results.

```text
cache-key = hash(lock-file) + tool-version
```

## Artifacts

Every successful run keeps its artifacts for ninety days. The artifact set holds the packages, the test results, and a
short report that records the tool versions used. With these three, a build can be reproduced or at least explained.

> An artifact that cannot be traced to a commit is not an artifact; it is a file.

## Slow stages

When a stage becomes the slowest, measure before changing it. Split it only if the parts are independent, and move the
parts that rarely fail to the end of the line so that failures arrive early.
