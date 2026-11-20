# Group 4 — Enterprise Systems Assignment

Distributed smart-meter prototype: a client that reports electricity readings, and a server that stores
them, prices them, pushes bills back, and broadcasts grid alerts when supply is stretched.

Module **55-609995-AF — Designing and Developing Enterprise Systems** (70% weighting).
**Submission deadline: 3 December 2026, 15:00.** Feedback: 6 January 2027.

## Run it

Requires the **.NET 10 SDK**. From the repository root:

```bash
dotnet build SmartMeter.sln
dotnet run --project src/SmartMeter.Server                        # broker on 127.0.0.1:5061
dotnet run --project src/SmartMeter.Client -- --meters 12          # twelve panels
```

Twelve meters are already registered. Their ids and keys are in
[`docs/demo-credentials.md`](docs/demo-credentials.md).

Or with containers — one command, same configuration file:

```bash
docker compose up --build
```

Tests:

```bash
dotnet test SmartMeter.sln
```

## Where to start

| If you want to... | Read |
|---|---|
| **see what needs doing and take something** | **[the task board](https://github.com/Loganxgreaves/Group-4-EnterpriseSystemAssignment/projects)** (or the **Projects** tab above) |
| **know how the pieces fit together** | **[`docs/how-it-fits-together.md`](docs/how-it-fits-together.md)** |
| know what the assessment actually asks for | the brief on Blackboard |
| know what *you* are building this week | [`docs/team-plan.md`](docs/team-plan.md) §5 — the nine piece-weeks |
| know how four people avoid blocking each other | [`docs/team-plan.md`](docs/team-plan.md) §3 — the four seams |
| know **which folder a file goes in** | [`src/README.md`](src/README.md) · [`tests/README.md`](tests/README.md) |
| log your own contribution and AI usage | [`docs/contributions/`](docs/contributions/) |
| open a task | the [Task issue template](.github/ISSUE_TEMPLATE/task.yml) |

The board is the working list, and it was cut down on 20 November to what the brief actually asks for —
[#58](https://github.com/Loganxgreaves/Group-4-EnterpriseSystemAssignment/issues/58) says what is left and
why. Every row carries **Piece** (which decides order), **Role** (which decides the stream) and **Size**
(S/M/L). The board is linked to this repository, so it also opens from the **Projects** tab above, and every
issue on it is one of this repository's issues.

Every issue opens with a **Where this fits** paragraph that locates it in the flow, and then says what it is,
why it matters, what to do step by step, how you know you are done, and what to do when you are stuck. If the
opening paragraph assumes something you have not met — a seam, a composition root, a test double — read
[`docs/how-it-fits-together.md`](docs/how-it-fits-together.md) first. It is ten minutes and it explains the
machinery every task depends on.

## The four roles

A role is a **stream of work, not a person**. Every issue on the board is assigned; `Piece` decides the order,
so take your next assigned row in sequence. See §5 of the team plan, "How work is claimed".

| Role | Scope | Who holds it |
|---|---|---|
| R1 | Contract and server core | Murrisk |
| R2 | Server edge and operations | Loganxgreaves |
| R3 | Client | Sommie6060 |
| R4 | Test, delivery and specifications | Amin2408 |

## Rules that are not optional

- **One folder, one writer** — once streams are claimed. `.github/CODEOWNERS` is committed but inert until
  then, so nothing is enforced yet. Read that file's header before you rely on it.
- **Claim a whole issue, not half of one.** A row is sized as one unit of work.
- **The seams are frozen on purpose.** Changing one is a conversation between everyone who consumes it,
  not a commit. Use the [Seam change template](.github/ISSUE_TEMPLATE/seam-change.yml).
- **Commit as yourself, on your own account.** The brief expects commits from all four members, and
  `git shortlog` is not arguable.
- **No direct pushes to `main`** once branch protection is on. Every change arrives as a PR with one approval.

## An AI Transparency Declaration is required

The declaration is a submission requirement and a paper-trail problem, not a moral one. Keep
`docs/contributions/r<you>-ai-log.md` current as you work; see §12 of the team plan. Reconstructing it in
December produces a weak declaration.
