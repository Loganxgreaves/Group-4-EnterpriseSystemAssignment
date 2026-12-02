# R2 — AI usage log (Logan)

Running log of AI assistance, one row per use. Reconstructed from the commit history on **2 December 2026**,
so the dates are commit dates rather than prompt dates; where a use spanned several days the commit that
landed the result is used.

The purpose of this log is evidence, not confession. It records which parts of my work were shaped with
help and which were written and verified by me. See `docs/team-plan.md` §12 for the level definitions and
how the declaration is assembled.

| Date | What I asked | What I took | What I changed | How I verified it |
|---|---|---|---|---|
| 2026-09-25 | How to decompose a nine-week, four-person project so nobody blocks anyone else, and how to split marks that are not evenly distributed | A structure of "pieces" and "streams", and the idea of freezing interfaces at gates | Rewrote it around this assessment's real rubric rows, sized every row S/M/L myself, set the work-balance table, made `CODEOWNERS` inert until roles had holders, and cut the board to 36 issues | Checked every rubric row had a primary and a secondary owner; ran the Friday-meeting agenda against the board three times |
| 2026-10-09 | How to prove an MQTT publish/subscribe round trip in .NET before committing the team to MQTT | MQTTnet client factory and options-builder usage | Wrote the two console apps myself, kept credentials and topic in one shared `appsettings.json`, added the connect-result check and a non-zero exit on refusal | Ran publisher against a running broker and read back the publish result; recorded it as the evidence cited by ADR-001 |
| 2026-10-16 | Shape of a topic grammar and a JSON profile that both ends can compile against | Confirmation that a static builder/parser pair with a shared `JsonSerializerOptions` is the conventional approach | Chose the grammar (`meters/{id}/{section}`, plus the four-segment `bill/get`), wrote the id rule, made deserialisation return `false` instead of throwing | Ran it as the basis for what became `MeterTopicsTests` and `ContractBoundaryTests`; the strict-parse reasoning is mine (§10) |
| 2026-10-31 | How the MQTTnet broker validates credentials at CONNECT, and how to reject without creating a session | `ValidatingConnectionAsync` and the `ReasonCode` mechanism | Decided the client-id-equals-username rule myself, chose PBKDF2 parameters, salt length and `FixedTimeEquals` | Wrote `ApiKeyAuthenticatorTests`, `MeterBrokerHostTests` and `MeterSessionTrackerTests`; then demonstrated a live refusal with the client (see the video) |
| 2026-11-17 | How to inject a message into an in-process MQTTnet broker rather than dialling out as a client | `InjectApplicationMessage` | Decided retain semantics per message type myself (bills retained; errors and alerts not) | `MeterReadingHandlerTests`, `BillGetHandlerTests`, `BillPayloadMapperTests` |
| 2026-11-20 | Structure of a multi-stage Dockerfile for a .NET 10 server, and how a containerised broker is reached from the host | Multi-stage layout with restore-before-copy layer caching; the `APP_UID` non-root convention | Added the compose file myself, chose the single-service shape and the one `Server__BindAddress=0.0.0.0` override | Built the image and ran the client against it; the boot lines are identical to `dotnet run` |
| 2026-11-25 | How a `BackgroundService` should schedule recurring work on .NET 10 | `PeriodicTimer` in `ExecuteAsync` with the host's cancellation token | Kept the clock injectable (`TimeProvider`) so tests do not sleep; wrote the three-message rotation and the registration-order comment myself | `GridAlertPublisherTests`, and observed a live alert reaching twelve clients |
| 2026-11-28 | How to render sequence and state diagrams in a Markdown architecture document | Mermaid syntax for the diagrams in §6 and §7 | Supplied every message, participant and transition from my own code; trimmed the diagrams so they only appear in the two sections that need them | Read each diagram back against `MeterBrokerHost`, `TopicRouter` and `ConnectionStateMachine` |
| 2026-12-01 | How to structure an eight-minute technical video segment for a marked presentation | A running order and timing shape | Wrote all narration myself from my own code; kept the honest-limits section and the ADR "rejected alternative" framing | Rehearsed against the running system; every claim in the video is something I ran or read in the repo that day |

**What was not AI-assisted:** the transport, messaging, security, alerting, configuration and composition
code; the container and compose files; my test classes; the twelve-meter configuration; the demo and the
video narration. I can explain any line of the code I am presenting, and the video exists to demonstrate
that rather than to claim it.
