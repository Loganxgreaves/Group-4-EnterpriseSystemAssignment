# `.github/workflows/` — continuous integration

Empty until piece P0. [Issue #4](../../issues/4) puts one file here:

| File | What it does |
|---|---|
| `ci.yml` | On every push and pull request: restore packages, build with warnings treated as errors, run the tests, and publish the coverage report as a downloadable artefact. |

This is the piece of the assignment that catches the most people out. The brief asks for evidence that the
tests actually run and actually pass, and "it worked on my machine" is not evidence. A CI run is: a
stranger's fresh machine checks out your commit, restores from scratch, builds, and runs the tests, and
the result is a public green tick against that commit hash.

Two things worth knowing early:

- **`-warnaserror`.** Building with warnings as errors means a nullability warning fails the build. That is
  annoying on purpose: it stops four people from each leaving a small pile of warnings that nobody reads.
  If it fires on your branch, fix it — do not add a `#pragma` to silence it.
- **It will go red on someone else's branch.** When that happens the rule is the simplest one in the
  course: whoever broke it fixes it, before starting anything new. A red `main` means nobody can tell
  whether their own change is good.

The workflow belongs to R4, and so does the `.gitignore` and `.gitattributes` that go with it — see
[issue #4](../../issues/4). Note that a `.gitignore` already exists at the repository root and it is the
wrong one (it is a C/C++ template, so it does not ignore .NET's `bin/` and `obj/`). Part of issue #4 is
replacing it.
