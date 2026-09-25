# Group 4 — Enterprise Systems Assignment

Distributed smart-meter prototype: a client that reports electricity readings, and a server that stores
them, prices them, pushes bills back, and broadcasts grid alerts when supply is stretched.

Module **55-609995-AF — Designing and Developing Enterprise Systems** (70% weighting).
**Submission deadline: 3 December 2026, 15:00.** Feedback: 6 January 2027.

## Where to start

| If you want to... | Read |
|---|---|
| know what the assessment actually asks for | the brief on Blackboard |
| know what *you* are building this week | [`docs/team-plan.md`](docs/team-plan.md) §5 — the nine piece-weeks |
| know how four people avoid blocking each other | [`docs/team-plan.md`](docs/team-plan.md) §3 — the four seams |
| log your own contribution and AI usage | [`docs/contributions/`](docs/contributions/) |
| open a task | the [Task issue template](.github/ISSUE_TEMPLATE/task.yml) |

## The four roles

Provisional until the first Friday meeting; see §8 of the team plan.

| Role | Scope | Handle |
|---|---|---|
| R1 | Contract and server core | `@Loganxgreaves` |
| R2 | Server edge and operations | `@Murrisk` |
| R3 | Client | `@Amin2408` |
| R4 | Test, delivery and specifications | `@Sommie6060` |

## Rules that are not optional

- **One folder, one writer.** `.github/CODEOWNERS` encodes this. If you need a change in someone else's
  folder, open a task; do not edit it.
- **No direct pushes to `main`.** Every change arrives as a pull request with one approval.
- **The seams are frozen on purpose.** Changing one is a conversation between everyone who consumes it,
  not a commit. Use the [Seam change template](.github/ISSUE_TEMPLATE/seam-change.yml).
- **Commit as yourself, on your own account.** The brief expects commits from all four members.

## An AI Transparency Declaration is required

The declaration is a submission requirement and a paper-trail problem, not a moral one. Keep
`docs/contributions/r<you>-ai-log.md` current as you work; see §12 of the team plan. Reconstructing it in
December produces a weak declaration.
