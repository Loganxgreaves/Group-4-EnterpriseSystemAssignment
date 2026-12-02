# R2 — AI usage log (Logan)

Running log of AI assistance. One row per use, recorded as the **general question** I asked — the reusable
"how do I do this in this tool or language" — with the project-specific work in the three columns on the
right. That split is the point: the questions are generic, the decisions and the verification are not.

Reconstructed from the commit history on **2 December 2026**, so dates are commit dates rather than prompt
dates. See `docs/team-plan.md` §12 for the level definitions and how the declaration is assembled from
these logs.

| Date | What I asked (general) | What I took | What I changed for this project | How I verified it |
|---|---|---|---|---|
| 2026-09-25 | How do you split a multi-person project into workstreams that can run in parallel, and how do you derive task-board fields from issue labels instead of maintaining them by hand? | A piece/stream structure, the idea of a frozen interface as a gate, and label-to-field projection | Applied it to this assessment's actual rubric, sized every row S/M/L myself, wrote the work-balance table, made `CODEOWNERS` inert until roles had holders, cut the board to 36 issues | Mapped every rubric row to a primary and secondary owner; walked the nine-piece plan against the board three times |
| 2026-10-09 | How do you publish and subscribe to a topic with the MQTTnet client package, and how do you read the connect and publish results? | Factory and options-builder call shapes, and the connect result code to check | Two console apps of my own, credentials and topic read from one shared `appsettings.json`, non-zero exit on refusal | Ran the publisher against a running broker and read back the publish result; this became the evidence cited by ADR-001 |
| 2026-10-16 | What is a sensible convention for naming MQTT topics, and how do you share one `JsonSerializerOptions` profile across a solution? | A builder/parser pairing convention, and `JsonSerializerDefaults.Web` as the shared profile | Chose the grammar (`meters/{id}/{section}` plus the four-segment `bill/get`), wrote the `MTR-` + four-digit id rule, made deserialisation return `false` instead of throwing | Wrote the cases that became `MeterTopicsTests` and `ContractBoundaryTests`; the strict-parse reasoning is mine (§10) |
| 2026-10-31 | How does MQTTnet's server validate credentials at connect, and how do you reject a connection with a reason code? | `ValidatingConnectionAsync` and the `ReasonCode` mechanism | Decided the client-id-equals-username rule, the PBKDF2 parameters, the salt length and the constant-time compare | `ApiKeyAuthenticatorTests`, `MeterBrokerHostTests`, `MeterSessionTrackerTests`, then a live refusal with the client (shown in the video) |
| 2026-11-17 | How do you inject a message into an in-process MQTTnet broker rather than connecting to it as a client? | `InjectApplicationMessage` | Decided retain semantics per message type myself: bills retained, errors and alerts not | `MeterReadingHandlerTests`, `BillGetHandlerTests`, `BillPayloadMapperTests` |
| 2026-11-20 | How do you write a multi-stage Dockerfile for a .NET service so the restore layer caches, and why does a containerised server need a non-loopback bind address? | Multi-stage layout with restore-before-copy, the `APP_UID` non-root convention, and the loopback explanation | Chose the single-service compose shape and the one `Server__BindAddress=0.0.0.0` override myself | Built the image and ran the client against it; boot lines identical to `dotnet run` |
| 2026-11-25 | How do you run recurring background work in a .NET hosted service, and how do you keep the clock injectable so tests do not sleep? | `PeriodicTimer` inside `ExecuteAsync`, and injecting `TimeProvider` | Wrote the three-message rotation, the enable flag and the registration-order comment myself | `GridAlertPublisherTests`, and observed a live alert reaching twelve clients |
| 2026-11-28 | How do you draw a sequence diagram and a state diagram in Markdown with Mermaid? | Mermaid syntax for both diagram types | Supplied every message, participant and transition from my own code, and limited diagrams to the two sections that need them | Read each diagram back against `MeterBrokerHost`, `TopicRouter` and `ConnectionStateMachine` |
| 2026-12-01 | How do you structure and time a short technical presentation segment for a marked assessment? | A running order and a timing shape | Wrote all narration myself from my own code, kept the honest-limits section and the "rejected alternative" framing for each ADR | Rehearsed against the running system; every claim in the video is something I ran or read in the repository that day |

**What was not AI-assisted:** the transport, messaging, security, alerting, configuration and composition
code; the container and compose files; my test classes; the twelve-meter configuration; the demo; and the
video narration. I can explain any line of the code I am presenting, which is what the video demonstrates.
