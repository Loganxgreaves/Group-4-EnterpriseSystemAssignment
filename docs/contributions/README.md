# Contribution notes

Each person keeps their own files here. They are the written evidence behind the peer review, and the
material the AI Transparency Declaration in §12 of [`../team-plan.md`](../team-plan.md) is assembled
from.

**One writer per file, and you own your own.** Nobody edits anyone else's file in this folder. The owner
of the destination document merges content out of here when a section needs to appear in
`architecture.md`, `README.md` or `roadmap.md`.

## What goes here

| File | Written by | Contents |
|---|---|---|
| `r1-<topic>.md` | R1 | Protocol, domain model, billing rules, architecture sections |
| `r2-<topic>.md` | R2 | Transport, security, alerting, container, operations |
| `r3-<topic>.md` | R3 | Client patterns, UI and usability decisions, Windows verification |
| `r4-<topic>.md` | R4 | Testing strategy, technology verdicts, coverage, CI |
| `r<you>-ai-log.md` | everyone | The running AI usage log — see below |

`<topic>` should be short and lower-case, e.g. `r1-billing-rules.md`, `r3-usability-notes.md`.

## The AI usage log

Keep it current as you go. Reconstructing it in December from memory produces a weak declaration, and the
declaration is a submission requirement.

One row per use:

| Date | What I asked | What I took | What I changed | How I verified it |
|---|---|---|---|---|
| 2026-10-03 | How to model Economy 7 tariff bands as a data type rather than a branch | A suggestion to model each band as a rate + a time window | Rewrote it to carry an explicit unit rate and standing charge, so VAT could be applied to the net | Wrote the boundary-split test myself and checked the arithmetic against my own energy bill |

**Be honest in this log.** It is not read as a confession; it is the evidence that shows which parts of the
work are yours. A log that says "used AI to draft this, rewrote most of it" is worth more to you than one
that says nothing happened, because the second one is not believed.
