## Why a pipeline at all

A build that works only on one machine is a rumor, not a build. The pipeline exists to turn the rumor into a fact:
every change is built the same way, on a clean machine, with the same tools, and the result is kept so that anyone can
examine it later.

The pipeline is deliberately plain. It is a list of stages, each of which either succeeds or fails, and a failure
stops everything behind it.

- One command builds everything from a clean checkout.
- Every tool is pinned to an exact version.
- Nothing depends on a developer's home directory.

## The shape of a change

A change begins as a branch and ends as a merged commit. Between those two points it passes through review and through
the pipeline, and it must satisfy both before it is allowed to join the main line.

1. Create a branch from the latest main line.
2. Make the change in small, reviewable commits.
3. Open a pull request and wait for the pipeline.
4. Merge when the review is complete and the pipeline is green.

> Review the change, not the author. A good review comment names a line and says what would make it better.

## Local checks

Run the same commands the pipeline runs before you push. A failure on your own machine costs seconds; a failure in the
pipeline costs a queue slot and everyone's patience.

```text
./build.ps1
./test.ps1 --quick
```

The quick test run skips the slow integration suite. The pipeline runs the full suite, so a green quick run is a good
sign but not a promise.

## Keeping the main line green

The main line is always releasable. A commit that breaks it is reverted first and fixed afterwards, without discussion,
because a broken main line blocks everyone at once.
