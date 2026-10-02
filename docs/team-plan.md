# Team plan — four people, nine pieces, one Friday at a time

**Module:** 55-609995-AF *Designing and Developing Enterprise Systems* — Prototype implementation
**Deadline:** 3 December 2026, 15:00 · **Weighting:** 70% · **Format:** source code + video (≤30 min)
**Group:** 4 · **Sprint window:** Friday 25 September → Friday 20 November (nine weekly gates)
**Deadline slack:** F8 lands 20 November, thirteen days before the 3 December deadline. Spend it on the
video and the declaration, not on features.

> `roadmap.md` says **what to build and in what order**. This document says **who builds which part, and
> how four people work at the same time without waiting for each other**.

---

## 0. What this document is, and what changed

This plan started life as a three-person plan. It has been re-cut for four. Two things changed, and only
two:

1. **The server was split in half** — the transport-agnostic core (contracts, domain, storage, billing)
   and the transport edge (broker, routing, security, alerts, containers). In the three-person plan one
   person owned both, which made them the single biggest load in the project.
2. **`architecture.md` moved off the server owner and onto the contracts owner**, because the architecture
   document is mostly a description of the protocol and the pattern catalogue, and the person who freezes
   the wire is the person who can write it truthfully.

Everything else — freeze the contract, one writer per folder, fakes instead of waiting — is unchanged. It
was the right idea for three people and it is the right idea for four.

**A warning about inheriting a plan.** This document describes a *shape*, not a set of decisions. §5 in
particular exists to stop the team inheriting technology choices it did not make. Read §5 before the first
Friday.

---

## 1. The one idea that makes four people independent

**Freeze the wire format in week one, then never let it change without a ceremony.**

The brief asks for a client and a server that talk to each other. Everything either side needs to know
about the other is a *message*. Once the message set is written down and unchangeable, the two sides
cannot block each other: the client builds against recorded bills, the server builds against recorded
readings, and neither needs the other to exist.

| If we freeze… | …then this person stops waiting |
|---|---|
| The DTOs and topics (`SmartMeter.Contracts`) | Server core and server edge develop in parallel from week 2 |
| The `IMeterConnection` interface | The client core and the client UI develop in parallel |
| The repository interfaces in `Server/Storage/Repositories.cs` | The transport edge and the domain layer develop in parallel |
| The test fakes and fixtures | All four people can verify without launching anything |

Four of these are **seams** — the only places where two people must agree before they can proceed. They are
listed in §3. Everywhere else, a person can work for a whole week without speaking to anyone.

**The rule that makes it work:** *never wait for a person, wait for an interface.* If the thing you need
does not exist yet, write the fake version of it and keep going. The fake is not wasted work — it becomes
the test double, and the brief explicitly rewards mocking.

---

## 2. The four roles

Each role owns **folders, not tasks**. Folders mean no two people edit the same file, which means no merge
conflicts and no coordination overhead. The file-by-file map is §8.

The split is **hybrid**, and that word is doing real work:

- **Primary axis — folder ownership.** What you are allowed to write. This is how conflicts are avoided.
- **Secondary axis — a rubric row you champion.** A row of the marking criteria you are responsible for
  *evidencing*, whether or not you wrote the code that satisfies it.

The second axis exists because the marks are **not** evenly distributed across the artefacts and no
roster can make them so. The brief awards 20 for the server, 20 for the client, 20 for architecture, 10
for technologies, 10 for testing, 20 for the video. Assign those literally and one person gets 40 and
another gets 10. The brief does not ask for equal *marks*; it asks for equal *contribution*. So work is
balanced by size (§9) and the marks are redistributed by making every row have a primary **and** a
secondary owner.

### R1 — Contract and server core

**Owns** `src/SmartMeter.Contracts/`, `src/SmartMeter.Server/{Domain,Storage,Configuration}/`,
`seed-data.json`, and `architecture.md`.

**Champions:** *Architecture and patterns* (20 marks).

Covers: topics, DTOs, the shared JSON profile, error codes, the domain model, the reading validator, the
tariff model, the billing service, the repository interfaces and their in-memory implementations, the seed
loader, the per-meter actors, and the architecture document.

**Can start on day one.** The whole of `SmartMeter.Contracts` is a closed-box exercise: topics, DTOs, one
JSON profile, error codes. It needs no server and no client to exist. The domain model and the tariff
arithmetic are likewise pure logic with no transport — they need `TimeProvider` and nothing else.

### R2 — Server edge and operations

**Owns** `src/SmartMeter.Server/{Transport,Messaging,Security,Alerts}/`, `Program.cs`,
`ServerComposition.cs`, and the container files.

**Champions:** *Choice of technologies* (10 marks).

Covers: the embedded broker, session tracking, authentication and hashing, topic routing and the handlers,
the bill push publisher, the grid monitor and the alert fan-out, keep-alive and Last Will, and the
`Dockerfile` / `docker-compose.yml`.

**Can start on day one.** A broker serves whoever connects to it. R2 can drive the whole edge with a raw
MQTT client — no client application, no domain implementation, no billing. And the container work depends
on nothing at all.

### R3 — Client

**Owns** `src/SmartMeter.Client.Core/`, `src/SmartMeter.Client/`.

**Champions:** *Completeness of the client* (20 marks).

Covers: the MQTT connection, the connection state machine, retry with backoff, the reading generator, the
session runner, the view models, the Avalonia views, the twelve-panel dashboard, the command-line options,
and the UI dispatcher seam.

**Can start on day one.** `ReadingGenerator`, `RetryPolicy`, `ConnectionState` / `ConnectionStateMachine`
are pure logic with no I/O and no knowledge of MQTT. They depend on nothing but `TimeProvider` and a seeded
`Random`. That is roughly a week of work available before the contract is even frozen.

> **R3 carries the largest single build load in the project** — two people's worth of concern sit inside it:
> the client's engine and the client's presentation, worth 20 marks on their own. Its total in §9 is among
> the highest. If the balance drifts, the re-cut is to lift `Client.Core/ViewModels/` and
> `src/SmartMeter.Client/` out to a second person — the `IMeterConnection` seam already exists to make that
> split clean, and this plan already assumes it as the standing fallback.

### R4 — Test, delivery and specifications

**Owns** all three test projects, `.github/`, `scripts/`, `README.md`, `roadmap.md`, `docs/`, and the
solution/build files.

**Champions:** *Specifications and unit testing* (10 marks), secondary on *choice of technologies*.

Covers: the test harness, all fakes and fixtures, the integration suite that drives a real broker, the
contract conformance suite, the CI pipeline, the coverage gate, the demo scripts, the technology spikes
and their ADRs, the traceability matrix, and the AI-usage log.

**Can start on day one.** Two things need nobody: the `ci.yml` pipeline (it runs against an empty
solution) and the **technology spikes** (§5). A spike is a throwaway branch with a small program and a
short written verdict; it is entirely independent.

### One refinement to the split, and why

This is the single most important paragraph in the document.

The roles above give **all three test projects** to R4. That is a trap. On this project it is roughly 400
tests, plus the integration harness, plus the CI pipeline, plus the spikes, plus the traceability matrix —
and it also concentrates the *unit testing* marks in one person while the other three have no test evidence
of their own.

**Default rule:** R4 owns the test projects *and their methodology*; within them, **each person writes the
unit tests for their own classes inside R4's harness**, and **R4 reviews every test file and is the only
person who may edit `Support/`.** That keeps R4's ownership real — nothing merges without R4's review —
gives R1, R2 and R3 test evidence for their own contribution, and matches how the rubric is written:
"good test coverage of the back end" and "tests that exercise a variety of aspects of the server" reward
tests written next to the code.

**If you prefer R4 to write every test**, say so at F0: R4's size grows and the other three drop one size
each, and the balance table in §9 changes accordingly. Decide it once, at F0, and do not revisit it.

---

## 3. The seams — and the honest cost of the fourth person

A **seam** is the only kind of thing that two people must agree on. Everything else in the project is one
person's private business.

**Be clear-eyed about this: going from three people to four did not just divide the work more finely, it
created two new seams.** Splitting the server in half means the transport edge and the domain layer now
have to agree on an interface where previously one person held both halves in their head. That is a real
cost, and it is the reason §5 and §6 exist. The plan is still worth it — a smaller load per person is worth
more than a smaller number of handshakes — but a team that thinks four people is a free win will discover
otherwise around week four.

### Seam 1 — `SmartMeter.Contracts`

*Between R1 and everyone else. Frozen at F1.*

| | |
|---|---|
| **Content** | Topic builders, payload DTOs, the shared JSON profile, error codes |
| **Writer** | R1, alone, during Piece 1 |
| **Consumers** | R2 (`Server` edge), R3 (`Client.Core`), R4 (`Integration.Tests`) |
| **Change protocol** | A change needs **all three**: (1) a two-line ADR in `architecture.md` §17, (2) the change itself, (3) an extended conformance test in `tests/SmartMeter.Integration.Tests/ProtocolContractTests.cs` — in **one PR**, reviewed by two non-authors |
| **Why so strict** | A silent rename here breaks three people's working code without breaking their build. It is the one failure mode that costs a week |

### Seam 2 — the repository interfaces

*Between R1's domain layer and R2's messaging handlers. **New in the four-person split.** Frozen at F2.*

| | |
|---|---|
| **Content** | The interfaces in `src/SmartMeter.Server/Storage/Repositories.cs` — how a reading is stored, how a meter is looked up, how a bill is retrieved |
| **Writer** | R1, alone |
| **Consumers** | R2's `MeterReadingHandler`, `BillGetHandler`, `MeterStatusHandler` |
| **Change protocol** | Treat as immutable after F2. A change is one PR containing the interface, both call sites and the in-memory implementation |
| **Why it matters** | This is the seam that the three-person plan did not have, because one person sat on both sides of it. R2 must be able to write a handler against an interface whose implementation does not exist yet — and R1 must be able to change the implementation without telling anyone |

### Seam 3 — `IMeterConnection`

*Between R3's client core and R3's own UI. Frozen at F3.*

| | |
|---|---|
| **Content** | The four members the client core offers to the view layer: connect, disconnect, submit a reading, and the receive events |
| **Writer** | R3, alone |
| **Consumers** | R3's Avalonia project, R4's `FakeMeterConnection` |
| **Change protocol** | Treat it as immutable after F3. If it must change, the fake changes in the same PR |
| **Why it matters** | It is what lets the UI be built and demonstrated before a single server exists, and it is the pre-agreed cut line if R3's load needs relieving (see §2) |

### Seam 4 — test fakes and fixtures

*Between R4 and the other three. Frozen at F3.*

| | |
|---|---|
| **Content** | `SmartMeter.Client.Core.Tests/Support/*`, `SmartMeter.Server.Tests/Support/*`, `SmartMeter.Integration.Tests/Support/*` — the fakes, fixtures, harnesses, port allocator, raw MQTT client and broker recorder |
| **Writer** | R4 alone |
| **Consumers** | Everyone |
| **Change protocol** | Anyone may **ask** for a change; only R4 edits `Support/`. R4 lands the change and tells the others at the next stand-up |
| **Why it matters** | This is the shared foundation of every test in the repository. Two writers here is a guaranteed conflict on every branch |

### Rule for documents

Documents are single-writer too, for the same reason. `architecture.md` belongs to R1. `roadmap.md`,
`README.md` and `docs/` belong to R4. R2 and R3 write their own sections as standalone files under
`docs/contributions/` and the owner merges them. The contribution files are kept — they are the evidence
for the peer review.

---

## 4. The technology decision gate — do not skip this

**This is the section to read before the first Friday.**

The rubric awards **10 marks for "choice of technologies"**, and the first-class descriptor is explicit
about what earns them:

> *"Chosen an appropriate server language. Choose a front-end technology that is suitable for
> platform-independent desktop UIs. Use testing and mocking frameworks."*

Those are marks for a **decision that the team can defend**, with evidence. Not for a technology that
happens to be present in the repository. A marker who asks "why MQTT and not SignalR?" and hears "it was
already there" has just seen those 10 marks evaporate — and worse, it is the single most likely way for
this project to look like something the team did not write.

So the stack is a **deliverable of Piece 0 and Piece 1**, produced by R4's spikes and published as ADRs.
Four decisions, each needing a spike, a verdict and a rejected alternative:

| # | Decision | Spike | Verdict lives in |
|---|---|---|---|
| ADR-001 | Transport: MQTT vs SignalR vs gRPC vs raw TCP | A throwaway program that connects, publishes and receives a message in each | `architecture.md` §16 |
| ADR-002 | Client UI: Avalonia vs WPF vs console | The same trivial window in each, screenshotted on macOS **and** Windows | `architecture.md` §16 |
| ADR-003 | Storage: in-memory vs SQLite vs LiteDB | The repository interface implemented twice | `architecture.md` §16 |
| ADR-004 | Serialisation and contracts: JSON vs XML vs YAML | One DTO round-tripped in each | `architecture.md` §10 |

**Rules for the gate.**

1. **Every ADR names the alternative that lost and why.** "We chose X" is not an ADR; "we chose X over Y
   because Z, and Y would have won if W" is.
2. **The spike is throwaway.** It is deleted after the verdict is written. `main` never contains it.
3. **The decision is taken at F1 and not reopened**, except by a new ADR that supersedes the old one. The
   whole point of §1 is that the wire stops moving; the stack has to stop moving with it.
4. **All four people vote.** Three of the four will have to live inside these choices for nine weeks.

**The question you will be asked in the video is "why this stack".** The ADRs are the answer, and they are
worth roughly 10 marks and a chunk of the architecture marks. They are the cheapest marks in the project —
a day of spikes in week one.

---

## 5. The nine pieces

Nine pieces, nine Fridays, nine gates. A **gate** is the thing that must be demonstrably true before the
piece is called done — it comes from the roadmap's exit criteria, so this section and `roadmap.md` cannot
disagree about what "done" means.

**Sizes** are `S` (1), `M` (2) and `L` (3). They are not hours; they are a coarse feel for how much of a
person's week the work fills. The running totals are in §9, and the point of them is to catch a runaway
imbalance early rather than discover it in the peer review.

### Piece 0 — Green skeleton · *the team can build before it can build anything*

**Goal.** A repository all four people can clone, build and test, with a CI gate already running. Nothing is
built yet; the point is that nothing is *broken* either.

**Gate F0.** `dotnet build` and `dotnet test` succeed from a clean clone **on all four machines** — macOS and
Windows. CI is green and blocking. **All four people have a commit on `main`.** The group contract, the
agreed AITS level, the per-member AI-usage log and the role assignment (§8) exist. **The stack decisions of
§4 are scheduled.**

| Person | Deliverable this piece | Independent because | Size |
|---|---|---|---|
| **R1** | The solution and every project file; `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`; the `architecture.md` skeleton with the §17 ADR table empty and waiting | Pure scaffolding: project files and compiler settings, no behaviour | `M` |
| **R2** | A throwaway broker that starts, accepts a connection and echoes a payload; it is deleted at F1. Ports, hosts and credentials read from configuration | A broker needs no client and no domain model | `M` |
| **R3** | The Avalonia project scaffolded and a window that opens; screenshots of the same window on macOS and Windows. `ClientOptions` and the `IUiDispatcher` seam defined | A window needs no server | `M` |
| **R4** | `ci.yml` (restore → build `-warnaserror` → test → coverage artefact) on Ubuntu **and** Windows; `.gitignore`, `.gitattributes` with `* text=auto eol=lf`; the inert `.github/CODEOWNERS` template of §7; branch protection; empty-but-green test projects; the AI-usage log template | CI runs against an empty solution; every other item is configuration | `L` |

**One structural decision taken here, not later: the Windows verification at F0, not F8.** The group work
means not everyone is on a Mac, and `run-demo.sh` uses `/dev/tcp`, which does not exist on Windows.
Discovering that at F8 is the classic version of this mistake.

**One decision deliberately deferred: `CODEOWNERS` stays inert until the streams are claimed.** The file
lands at F0 so the structure is in place, but every rule is commented out, because the roles have no
holders yet and a guessed owner is worse than none. The reasoning is in §7.

---

### Piece 1 — Frozen wire · *the keystone*

**Goal.** The message contract exists and stops moving. From F1 onwards the four tracks are genuinely
independent, because the thing they were all going to argue about is written down.

**Gate F1 — "the wire is frozen".** Every topic round-trips through its builder and rejects a malformed
meter id; every DTO survives serialise → deserialise through the shared JSON profile; the protocol in
`architecture.md` §10 matches the code exactly; the conformance suite is green. **ADR-001 to ADR-004 are
written, each with a rejected alternative.** Announced in the Friday meeting and written in the stand-up
notes, because it is a promise to three other people.

| Person | Deliverable this piece | Independent because | Size |
|---|---|---|---|
| **R1** | All of `SmartMeter.Contracts`: `MeterTopics`, `MeterJson`, `ErrorCodes`, the four `Messages/` files, `PathResolver`. Then `architecture.md` §10 (protocol), §8 (reference data types), §4.1 (assembly dependencies) | A closed box: it defines messages, it does not send them | `L` |
| **R2** | Protocol-driven broker wiring against the *draft* contract: session tracking, publish/subscribe plumbing, logging. Kept on a branch until F1, merged the day the contract lands | The draft is enough to code against; the merge is mechanical because the shapes were agreed | `M` |
| **R3** | `ConnectionState` + `ConnectionStateMachine`; `RetryPolicy` with exponential backoff and jitter; `ReadingGenerator` with the 15–60 s cadence, the 150–900 W draw and a monotonic register; `IMeterConnection` and `MeterReadingDraft` | All pure logic: no MQTT, no server, no UI. They need only `TimeProvider` and a seeded `Random` | `L` |
| **R4** | `MeterTopicsTests`; `ProtocolContractTests` covering every DTO in both directions; **the four technology spikes** with a written verdict each | Spikes are throwaway branches; conformance tests need only the frozen contract | `L` |

**Note for R3.** The `IMeterConnection` interface written here is Seam 3 in §3. Design it as if the server
will never exist, because for the next two pieces it does not — and design it as if it may need to be
handed to someone else, because §9 says it might.

---

### Piece 2 — Hello, meter · *first contact*

**Goal.** A real client process opens a real connection to a real broker and authenticates — or is refused
at CONNECT and gives up permanently.

**Gate F2.** An integration test drives a real MQTT client on loopback: the meter id as client id and the
key as password are admitted; a bad key is refused **during CONNECT**, so the meter serves zero connections.
Ctrl+C stops the broker cleanly. **Seam 2 (the repository interfaces) is frozen here.**
`MeterConnectionTests`, `ApiKeyAuthenticatorTests`, `TopicRouterTests`, `MeterSessionTrackerTests` are green.

| Person | Deliverable this piece | Independent because | Size |
|---|---|---|---|
| **R1** | `Repositories.cs` — the interface set that freezes Seam 2 — plus `Meter`, `MeterReading`, `ReadingOutcome` and the in-memory implementation. `architecture.md` §5 (class diagrams) | All of it is in-process and transport-agnostic | `L` |
| **R2** | `MeterBrokerHost`, `MeterSessionTracker`, `IMeterPublisher` / `MqttMessagePublisher`, `TopicRouter` + `TopicContext` + `IInboundHandler`, `ApiKeyHasher` / `ApiKeyAuthenticator`, `ServerComposition`, `Program`, `ServerOptions` | The domain's absence is irrelevant — a broker serves whoever connects, and the handlers talk to the interface, not the implementation | `L` |
| **R3** | `MeterMqttConnection` against the frozen contract; `TransportExceptions` splitting terminal refusal from retryable failure; the UI-bound bill panel reading from a fake connection | The contract is frozen, so the wire format is already decided | `M` |
| **R4** | The integration harness: `ServerHarness`, `RawMqttClient`, `MqttProbe`, `PortAllocator`, `SilentBroker`, `MqttIntegrationCollection`; `MeterConnectionTests`, `ApiKeyAuthenticatorTests`, `TopicRouterTests`, `MeterSessionTrackerTests` | A harness can be written against a documented interface before the implementation is finished | `L` |

**First cross-track demo.** Someone runs the real client against the real server for the first time. It
does nothing useful yet — it connects and sits there. **Film it anyway.** The video is 20 of 100 marks and
cannot be reshot; the rule is that `main` is always filmable.

**Note for R2.** `MeterReadingHandler` cannot be finished this piece, because R1's repositories are only
just freezing. Write the handler against the interface and let it fail its tests until F4. That is the
intended shape of Seam 2, not a problem with the plan.

---

### Piece 3 — The fake is real · *the pivot of the whole plan*

**Goal.** The client's session loop — connect, resynchronise the bill, submit, reconnect — proven against a
fake, with no UI and no server. This is the piece that makes everyone independent for the rest of the
project, because from here on nobody needs anybody else's process to be running.

**Gate F3.** Against a fake connection, a test connects, submits a reading, receives a bill, is
disconnected, **keeps the bill marked stale**, reconnects and resynchronises via `bill/get`.
`ReadingGeneratorTests`, `RetryPolicyTests`, `ConnectionStateMachineTests` and `MeterRunnerTests` are green.
**Seam 3 and Seam 4 are frozen here.**

| Person | Deliverable this piece | Independent because | Size |
|---|---|---|---|
| **R1** | The domain model that needs no transport: `MeterReadingValidator`, `GridAlert`, `TariffPlan` with the band model, `UkTime`, `Bill` + `BillBand`. `architecture.md` §8.3–§8.4 (the billing rules, written *before* the implementation) | All of it is in-process and transport-agnostic | `L` |
| **R2** | `TopicRouter` handlers completed against Seam 2: `MeterStatusHandler`, `BillGetHandler`, the routing error paths, and the logging of communication problems | The handlers consume R1's interface, which is frozen | `L` |
| **R3** | `MeterRunner`, `MeterRunnerFactory`, `IMeterRunner`; `MeterPanelViewModel`, `DashboardViewModel`, `GridAlertEntry` | The fake connection exists by the end of this piece, so no server is needed | `L` |
| **R4** | The fakes and fixtures themselves — `FakeMeterConnection`, `FakeMeterRunner`, `ScriptedReadingGenerator`, `TestTimeProvider`, `BillingFixtures`, `TestBroker`, `TestLogger` — plus `MeterRunnerTests` and the state-machine suite | The fakes are written from the *interface*, which is the whole point of a fake | `L` |

**This is the pivot.** From F3 onwards: R1 can build any domain behaviour against fixtures, R2 can build
any edge behaviour against a fake broker, R3 can build any screen against a fake connection, and R4 can
test all three without any of them being launched. Four people can work in one room, or in four, with no
blocking.

**A caution learned from the real build.** These fixtures are shared by everyone, so changing one is a
breaking change for three other people. That is exactly why `Support/` has a single writer (Seam 4).

---

### Piece 4 — First bill · *a reading becomes money*

**Goal.** The reading is accepted, stored, priced and pushed back, and a number appears on a screen.

**Gate F4.** One reading produces a push on `meters/{id}/bill`. `BillingServiceTests` cover a single rate,
an Economy 7 boundary split, 5% VAT on the net and a gross total, the standing charge, a zero-energy
period, a plan whose bands do not tile the day, and a malformed reading. `MeterActorTests` prove parallel
readings on one meter lose no updates. `SeedDataTests` and `InMemoryRepositoryTests` prove every meter
starts with prior readings. **And a human watches a bill change on screen after a real reading.**

| Person | Deliverable this piece | Independent because | Size |
|---|---|---|---|
| **R1** | `SeedDataLoader` / `SeedDataInstaller` / `SeedReadingGenerator` / `seed-data.json`; `BillingService` with per-band pricing and VAT; `MeterActor` + `MeterActorPool`; the in-memory repositories completed | The client cannot block a domain layer that is driven by recorded traffic | `L` |
| **R2** | `MeterReadingHandler` completed against Seam 2; `BillPushPublisher`; `IMeterPublisher` retained-message semantics so a reconnecting meter gets its latest bill | The handler talks to the repository interface, which is frozen at F2 | `L` |
| **R3** | The bill panel end to end: binding the view model to the pushed bill, the UK line items (energy, standing charge, net, VAT, gross) and the per-band split, all driven by the fake connection | The fake produces bills; the server need not exist | `M` |
| **R4** | `BillingServiceTests` covering the whole gate list, `MeterActorTests`, `SeedDataTests`, `InMemoryRepositoryTests`; `BillingFixtures` extended with the banded plan | The billing rules are arithmetic, so the tests can be written from the rules rather than from the code | `L` |

**R4's best move here:** write the billing tests **before** R1 finishes the implementation, from the
formula in `architecture.md` §8.3–§8.4, and hand R1 the failing test names. That is the *specifications*
rubric row done as a process rather than as a claim, and it is the one piece where the tester is genuinely
ahead rather than behind. It is also the cleanest possible answer to "how did you work as a team".

**A caution learned from the real build.** `Bill` and `BillPayload` are records, but they carry a **list**
of bands, and a record compares a list member **by reference**. Two structurally identical bills compare
unequal while printing identically — a test failure with no visible difference. Sequence-compare the list,
or mask it with a shared empty instance, or compare serialised bytes. Any new test asserting equality of
these types must handle it.

---

### Piece 5 — Twelve panels · *the brief's headline requirement*

**Goal.** Twelve independent meters in one window, each with its own connection, all live, and no
interactive controls anywhere.

**Gate F5.** `--meters 12` shows twelve panels, each maintaining its own broker session and updating its
bill on every reading. Verified **by eye on both macOS and Windows**. Bad credentials and a stopped server
produce the error banner rather than an exception. **Zero interactive controls.**

| Person | Deliverable this piece | Independent because | Size |
|---|---|---|---|
| **R1** | `architecture.md` populated: §4 component view, §5 class diagrams, §6 sequence diagrams, §7 state diagrams, §11 concurrency model, §12 pattern catalogue | Drawing the design from frozen interfaces is independent work | `L` |
| **R2** | `Dockerfile` + `docker-compose.yml` (ADR-005); the server's own health endpoint; configuration for twelve concurrent sessions | Containers and configuration need no client | `M` |
| **R3** | `ClientHost`, `ClientApplication`, `AvaloniaUiDispatcher`, `MainWindow`, `MeterPanelView`, the demand-bar converter, `CommandLineOptions`, `Program`, `app.manifest`, `appsettings.json` | The view layer sits entirely on `IMeterConnection`, which is frozen | `L` |
| **R4** | `scripts/run-demo.sh` **and** `scripts/run-demo.ps1`; integration coverage on `Messaging` and `Security`; the first `docs/contributions/r4-*.md` on the testing strategy | Tools, not features | `M` |

**This is the client-heavy piece**, and the balance table knows it: R1 and R2 are on documentation and
operations here deliberately, to leave R3 room to land the twelve-panel dashboard in one week.

**This is the Friday to check §9.** If R3 has been more than three points adrift for two weeks running,
this is the piece to trigger the `Client.Core/ViewModels/` split described in §2. Do it now, not at F7.

**Windows is a first-class target**, not an afterthought: at least one of the four is on a Windows machine.
`run-demo.sh` uses `/dev/tcp`, which does not exist there — this is exactly the slot where a bash-only
demo script quietly becomes "it works on my machine". `run-demo.ps1` is not optional.

---

### Piece 6 — Break it · *robustness*

**Goal.** Nothing crashes, everything degrades, and an alert nobody asked for reaches everyone.

**Gate F6.** An alert raised by the background service reaches all twelve clients **with none of them asking
for it**. Killing the server makes every panel report a communication error, keep its last bill marked
stale, and recover automatically on restart. A client that stops speaking is dropped by keep-alive while a
live one is left alone. No leaked sessions after churn.

| Person | Deliverable this piece | Independent because | Size |
|---|---|---|---|
| **R1** | The domain-level error and validation outcomes: `ErrorCodes` extended, `ReadingOutcome` covering every rejection path, and the §9 failure-row review of the domain | Error paths are in-process | `M` |
| **R2** | `GridMonitorService` on a `PeriodicTimer`, `GridAlertPublisher` fanning out without awaiting a client, MQTT keep-alive and Last Will, server-side logging of communication problems | Alerts are the server's own traffic; a broker can be killed by its own tests | `L` |
| **R3** | Error banner, retained stale bill, automatic reconnect, the rolling alert feed, and the `Degraded` state surfaced in the UI | Every one of these is a fake-driven scenario | `L` |
| **R4** | `AlertBroadcastTests`, `ConcurrentSessionTests`, failure-injection tests over `SilentBroker`, `ClientHarness` completed for the twelve-meter run | Failure injection needs only a broker it can kill | `L` |

**The honest framing for the video:** this is the piece where a demonstration is more convincing than a
test. Record "kill the server, watch twelve panels degrade, restart it, watch them recover" **once**, while
it works. Do not plan to reproduce it later.

---

### Piece 7 — Prove it · *evidence*

**Goal.** Every rubric row evidenced by a file and a test, not by a sentence.

**Gate F7.** The traceability matrix in `architecture.md` §15 is filled with real file and test names; every
failure row in §9 is confirmed against the code; the coverage pass on `Billing`, `Security` and `Messaging`
is done; no wall-clock or unseeded randomness remains in a test; **a clean machine clones, builds, tests
and runs the twelve-meter demo with no undocumented steps.**

| Person | Deliverable this piece | Independent because | Size |
|---|---|---|---|
| **R1** | The architecture and server-core half of the matrix (§15.1, §15.4), the §17 ADR summary, and `docs/contributions/r1-*.md` | Evidence for work already done | `M` |
| **R2** | Re-read every §9 failure row and fix the untested edge paths it finds; the transport, security and alerting half of the matrix | Code review of the edge by its own author | `M` |
| **R3** | The client half of the matrix (§15.2), plus `docs/contributions/r3-*.md` on the client patterns and the Windows verification | Evidence for work already done | `M` |
| **R4** | The coverage pass, the determinism sweep, the clean-machine run, and the specification half of the matrix (§15.5) together with the technology verdicts (§15.3) | This is R4's own rubric row, and the clean-machine run needs nobody else | `M` |

**Why the authors review their own code here.** It is the one place where self-review is correct: the
question is not "is this good", it is "does the code do what §9 claims it does", and only the author can
answer that quickly. R4 independently checks the *claims* in the matrix against a passing test, which is
the real control.

---

### Piece 8 — Ship it · *assembly*

**Goal.** Everything the brief asks for, assembled **before** the deadline.

**Gate F8.** A Word document, a repository link and a video link are ready ahead of the deadline; the video
is under 30 minutes and **contains a contribution from every member**; the AITS declaration is complete;
the peer review is written; **the repository is public** and **all four members have commits in it** (see
the warning below).

| Person | Deliverable this piece | Independent because | Size |
|---|---|---|---|
| **R1** | The server-core architecture and key-code segments; the rejected-alternatives write-up (raw TCP, SignalR, gRPC); the final `architecture.md` consistency pass | Recording your own work | `M` |
| **R2** | The server-edge and operations segments, including the container and the alert path | Recording your own work | `M` |
| **R3** | The live-demo segments: twelve meters reporting, a bill updating per reading, the client's architecture and key code — **plus the usability narrative** (why the dashboard looks like that) | Recording your own work | `M` |
| **R4** | The testing and technology segments; the traceability and coverage narrative; the AITS declaration assembled from the AI-usage log; the peer-review forms circulated | Recording your own work | `M` |

### How work is claimed

The 36 issues on the board are **unassigned on purpose**. There is no standing "Logan does the server"
rule. You claim work by assigning yourself to the issue, and the `role:` label tells you which of the four
streams it belongs to.

The board itself is at **<https://github.com/Loganxgreaves/Group-4-EnterpriseSystemAssignment/projects>**,
with **Piece**, **Role** and **Size** set on every item and a *Board by status* view for the weekly meeting.
It is linked to this repository, so it also opens from the **Projects** tab at the top of the repository
page, and every item on it is one of this repository's own issues.

The board's fields are derived from the issue labels, never hand-maintained, so if the board ever has to be
rebuilt — or moved to another owner — nothing here is lost: recreate the items from the issues and set the
three fields from `piece:`, `role:` and `size:` again.

**A role is a stream, not a person.** R1–R4 classify work; they do not name anyone. The same person can
hold items from two streams in the same piece, and a stream can change hands between pieces. What must not
happen is a stream going unclaimed.

**Read the issue, not this plan, before starting.** Each of the 36 issues carries its own brief: where the
task sits in the journey of one reading, what it is, why it earns the marks it earns, numbered steps, a
definition of done, and what to try when stuck. Where a step assumes something you have not met — a seam, a
composition root, a test double — [`how-it-fits-together.md`](how-it-fits-together.md) explains it. This
plan is the design record; the issues are the work.

**One rule makes self-service safe.** Nothing downstream can be built until the thing upstream is frozen.
So the keystone is the P1 contract issue: if it is not claimed in week one, everybody else stalls at P2 with
nothing to code against. Claim it first, or agree explicitly that it slips — but do not let it quietly
become nobody's job.

**Claim a whole row, not half of it.** A row is sized as one unit of work. Half a row is how the sizes in §9
stop meaning anything.

**The unglamorous items are the ones that go unclaimed.** Windows CI, the fakes and fixtures, the demo
scripts, the traceability matrix, the AITS declaration — none of it is fun, all of it is marks. Five of the
eight rubric rows are only evidenced by this kind of work. If the board still shows them unclaimed at F5,
that is the imbalance §9 exists to catch, and it is caught late.

**What the Friday meeting must produce:** the next piece's four rows claimed by name before anyone leaves.
That is the whole ceremony. Self-service works right up until the week everyone assumes someone else took
the tests.

---

### Two brief requirements that are pass/fail and are checked here

**Line 59: *"you will be asked to give a link to your shared Github repository and we will expect to see
commits made by all members of the team."*** A member with one commit at F8 is visible in `git shortlog`
and there is no way to argue with it. This is the strongest argument for the "everyone lands a commit in
every piece" rule in §7.

**The repository must be public.** The brief says *"public links to your Github repository"*. A private
repository cannot be marked. Verify this at F8 — do not assume it, because it starts private.

**Line 60: all members must contribute to the video.** Twenty marks, and it is not divisible after the
fact.

---

## 6. The Friday meeting

Ninety minutes, five items, no slides. The point of the meeting is not status; it is **noticing imbalance
and blockage while it is still cheap to fix**.

| # | Item | How it is done |
|---|---|---|
| 1 | **Demo what runs** | Each person runs their own code from `main` — not a branch, not a screenshot. Five minutes each. If it does not run from `main`, that is the item |
| 2 | **Gate check** | Read the piece's gate criterion aloud and mark it met or unmet, with the evidence. An unmet gate is not a crisis; an unmet gate that nobody noticed is |
| 3 | **Balance check** | `git shortlog -sn --no-merges` and `git diff --shortstat` for the week. Compare against §9. Anyone more than three points adrift gets re-cut in item 4 |
| 4 | **Divide the next piece** | Assign the four workstreams from §5. Confirm the sizes. Confirm whether anyone needs a **seam** to change, and if so, schedule it into one PR |
| 5 | **Name the blocker** | Each person names the single thing most likely to stop them this week, and who or what unblocks it. Anything unblockable by a fake is unblocked by writing the fake |

**Written down, every week.** The output of item 4 is four sentences and goes in the stand-up notes, not in
anyone's memory. "We agreed you'd do X" is not recoverable three weeks later without it, and it is the
first thing that goes wrong in group work.

**The rule that keeps item 1 honest:** `main` must always be filmable. The video is 20 of 100 marks and
cannot be reshot. A week where the demo does not run is a week that was spent on a branch.

**With four people, item 4 has a new failure mode.** Four people is enough for two of them to quietly pair
up on the same interesting problem while the fourth does documentation alone. Watch for it in item 3, and
if `architecture.md` is the only thing anyone can point at for one name three weeks running, that is the
signal.

---

## 7. Git mechanics

Independence is enforced by the repository, not by trust. These go in at F0, in `docs/` and in the GitHub
settings, and they are the mechanism behind everything above.

### Branches and PRs

| Rule | Why |
|---|---|
| Never commit to `main`. Branch per piece: `feat/p<piece>-<role>-<slug>` — e.g. `feat/p4-r1-billing-service` | `main` stays green and filmable; the branch prefix makes who-did-what obvious at a glance |
| One PR per workstream, **never consolidated across roles** | A PR per person per week is the peer-review evidence, and it is what makes the balance check possible |
| Every PR needs **one approval from someone who is not the author** | The brief rewards this; it also catches seam breaks |
| CODEOWNERS routes the review automatically, once the streams have holders | Removes the "who reviews this?" conversation. Inert until then — see below |
| Squash merge, linear history, no force-push to `main` | One commit per PR keeps `shortlog` meaningful for the contribution check |
| A PR is under ~400 changed lines, or it is split | Large PRs get rubber-stamped, and a rubber stamp is worse than no review |

### Commits

`type(scope): subject` — `feat`, `fix`, `test`, `docs`, `refactor`, `chore`, `ci`, `build`. Scope is one of
`contracts`, `server`, `client`, `client-core`, `tests`, `ci`, `docs`. Examples:
`feat(billing): price readings from UK tariff bands with VAT`,
`test(server): cover the Economy 7 boundary split`.

Body: what changed, why, and the evidence. If the change contradicts `architecture.md`, the PR adds the
ADR in the same commit — a document that contradicts the code scores worse than a simpler one that does
not.

### The commit rule that protects the peer review

**Every person lands at least one commit in every piece.** The brief says the repository will be inspected
for commits by all members, and the peer review asks the others to judge your contribution. A person who
works for three weeks on one branch looks, in the evidence, exactly like a person who did nothing — which
is the same reason the rule exists as "keep `main` filmable".

### Branch protection (GitHub → Settings → Branches → `main`)

- Require a pull request before merging, with **1 approval** and **dismiss stale approvals**
- Require review from **Code Owners**
- Require status checks: **`build and test (ubuntu-latest)`** and **`build and test (windows-latest)`**
- Require conversation resolution, require linear history, do not allow bypassing

### `.github/CODEOWNERS`

The file is committed but **inert** — every rule is commented out. It assigns no owners today.

That is not laziness, it is the honest state of the project. The four roles are streams rather than
appointments, and the team claims work from the board. A `CODEOWNERS` naming people before those streams
have holders would route review requests to whoever was guessed, and a wrong reviewer is worse than none,
because it looks like the change was reviewed.

Activate it when the streams get claimed:

1. Agree who holds each of R1–R4. It need not be the same person every piece, but it has to be stable
   enough to write down.
2. Replace `ROLE_R1`…`ROLE_R4` with the four GitHub handles and uncomment the block.
3. Update the handles table in §8 to match. Do not let the file and the document disagree.
4. **Only then** turn on *Require review from Code Owners* in branch protection.

Step 4 without step 2 is the trap: the setting reads as "reviews are required" while no review is actually
required.

The mapping the file preserves:

```gitignore
# --- R1: contract and server core ---
/src/SmartMeter.Contracts/                    ROLE_R1
/src/SmartMeter.Server/Domain/                ROLE_R1
/src/SmartMeter.Server/Storage/               ROLE_R1
/src/SmartMeter.Server/Configuration/         ROLE_R1
/architecture.md                              ROLE_R1

# --- R2: server edge and operations ---
/src/SmartMeter.Server/Transport/             ROLE_R2
/src/SmartMeter.Server/Messaging/             ROLE_R2
/src/SmartMeter.Server/Security/              ROLE_R2
/src/SmartMeter.Server/Alerts/                ROLE_R2
/src/SmartMeter.Server/Program.cs             ROLE_R2
/src/SmartMeter.Server/ServerComposition.cs   ROLE_R2
/Dockerfile                                   ROLE_R2
/docker-compose.yml                           ROLE_R2

# --- R3: client ---
/src/SmartMeter.Client.Core/                  ROLE_R3
/src/SmartMeter.Client/                       ROLE_R3

# --- R4: test, delivery and specifications ---
/tests/*/Support/                             ROLE_R4
/tests/SmartMeter.Integration.Tests/          ROLE_R4
/.github/                                     ROLE_R4
/scripts/                                     ROLE_R4
/SmartMeter.sln                               ROLE_R4
/Directory.Build.props                        ROLE_R4
/Directory.Packages.props                     ROLE_R4
/roadmap.md                                   ROLE_R4
/README.md                                    ROLE_R4
/docs/                                        ROLE_R4
```

Note the deliberate omission: `tests/**/*Tests.cs` outside `Support/` is **not** owned by R4 — that is the
§2 refinement, expressed where it actually binds. Each author writes the tests for their own classes.

### CI gates (`ci.yml`)

| Job | Runs on | Blocks merge |
|---|---|---|
| `build and test` | `ubuntu-latest`, `windows-latest` | Yes — restore, `build -warnaserror`, `test`, coverage artefact |
| `container image` | `ubuntu-latest` | Yes — build the image, start it, confirm it becomes healthy |

Two operating systems from F0. Adding Windows later means discovering the CRLF and path-separator problems
late, which is the classic version of this mistake.

---

## 8. File ownership map

The rule: **one file, one writer**. Where a file belongs to someone else and you need it changed, you ask.

### Folders

| Path | Contents | Owner |
|---|---|---|
| `src/SmartMeter.Contracts/` | `MeterTopics.cs`, `MeterJson.cs`, `ErrorCodes.cs`, `Messages/*.cs`, `Configuration/PathResolver.cs` | **R1** — frozen at F1, then change only by the §3 ceremony |
| `src/SmartMeter.Server/Domain/` | domain model, `MeterReadingValidator`, `TariffPlan`, `BillingService`, `Bill`, `MeterActor(Pool)`, `UkTime` | **R1** |
| `src/SmartMeter.Server/Storage/` | `Repositories.cs` (**Seam 2**), `InMemoryRepositories`, seed loader/generator, `seed-data.json` | **R1** |
| `src/SmartMeter.Server/Configuration/` | `ServerOptions` | **R1** |
| `architecture.md` | the architecture document, including §15 traceability and §17 ADRs | **R1** |
| `src/SmartMeter.Server/Transport/` | `MeterBrokerHost`, `MeterSessionTracker`, `IMeterPublisher`, `MqttMessagePublisher` | **R2** |
| `src/SmartMeter.Server/Messaging/` | `TopicRouter`, `TopicContext`, `IInboundHandler`, handlers, `BillPushPublisher` | **R2** |
| `src/SmartMeter.Server/Security/` | `ApiKeyHasher`, `ApiKeyAuthenticator` | **R2** |
| `src/SmartMeter.Server/Alerts/` | `GridMonitorService`, `GridAlertPublisher` | **R2** |
| `src/SmartMeter.Server/Program.cs`, `ServerComposition.cs` | composition root | **R2** |
| `Dockerfile`, `docker-compose.yml` | the container | **R2** |
| `src/SmartMeter.Client.Core/` | `Transport/`, `Generation/`, `Resilience/`, `Runtime/`, `ViewModels/`, `Configuration/`, `Threading/` | **R3** |
| `src/SmartMeter.Client/` | `Composition/`, `Startup/`, `Threading/`, `Views/`, `App.axaml(.cs)`, `Program.cs`, `app.manifest`, `appsettings.json` | **R3** |
| `src/SmartMeter.Client*/*.csproj` | project files | **R3** |
| `tests/SmartMeter.Server.Tests/Support/` | `BillingFixtures`, `TestBroker`, `TestLogger`, `TestTimeProvider` | **R4 only** |
| `tests/SmartMeter.Client.Core.Tests/Support/` | `FakeMeterConnection`, `FakeMeterRunner`, `ScriptedReadingGenerator`, `TestTimeProvider` | **R4 only** |
| `tests/SmartMeter.Integration.Tests/` | every file, including `Support/` | **R4** |
| `tests/*/**/*Tests.cs` (outside `Support/`) | unit and integration test classes | **R4 reviews every one**; the author of the class under test writes it (§2) |
| `.github/` | `workflows/ci.yml`, `CODEOWNERS`, `ISSUE_TEMPLATE/` | **R4** |
| Build and tooling | `SmartMeter.sln`, `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `.editorconfig`, `.gitignore`, `.gitattributes`, `.dockerignore` | **R4** |
| `scripts/` | `run-demo.sh`, `run-demo.ps1` | **R4** |
| `roadmap.md`, `README.md`, `docs/team-plan.md` | the prose | **R4** |
| `docs/contributions/r1-*.md`, `r2-*.md`, `r3-*.md` | each person's own sections, merged by the owner of the destination document | **R1 / R2 / R3** |

### Handles — still blank, on purpose

| Role | Who holds it | GitHub handle |
|---|---|---|
| R1 — Contract and server core | *unclaimed* | — |
| R2 — Server edge and operations | *unclaimed* | — |
| R3 — Client | *unclaimed* | — |
| R4 — Test, delivery and specifications | *unclaimed* | — |

Work is claimed per piece, not appointed per role, so this table fills in as the board is claimed rather
than at a meeting. Update it when the first piece's rows are taken, and keep `.github/CODEOWNERS` in step —
those two drifting apart is how a change ends up merged by the person who wrote it.

**Four accounts, all of which must push.** `Loganxgreaves`, `Sommie6060`, `Amin2408` and `Murrisk` exist on
GitHub. This repository is owned by `Loganxgreaves`, so `Loganxgreaves` invites the other three with **write**
access — anyone not added cannot be assigned issues, and the brief expects commits from all four members. An
account that exists but never commits is not evidence of contribution.

A GitHub Projects board belongs to one owner, and GitHub only lets a user-owned board link to a repository
that same user owns. This repository and the board share the owner `Loganxgreaves`, which is why the board
opens from the **Projects** tab here. Keep it that way: if the board is ever recreated, create it under
`Loganxgreaves` again, not under another member's account, or it will detach from the repository.

---

## 9. Work balance

Sizes are `S`=1, `M`=2, `L`=3, assigned per person per piece in §5. This table is the arithmetic, and it is
the reason to fill in the sizes honestly each Friday rather than generously.

| Piece | R1 | R2 | R3 | R4 | Cumulative R1 | R2 | R3 | R4 |
|---|---|---|---|---|---|---|---|---|
| 0 — Green skeleton | M | M | M | L | 2 | 2 | 2 | 3 |
| 1 — Frozen wire | L | M | L | L | 5 | 4 | 5 | 6 |
| 2 — Hello, meter | L | L | M | L | 8 | 7 | 7 | 9 |
| 3 — The fake is real | L | L | L | L | 11 | 10 | 10 | 12 |
| 4 — First bill | L | L | M | L | 14 | 13 | 12 | 15 |
| 5 — Twelve panels | L | M | L | M | 17 | 15 | 15 | 17 |
| 6 — Break it | M | L | L | L | 19 | 18 | 18 | 20 |
| 7 — Prove it | M | M | M | M | 21 | 20 | 20 | 22 |
| 8 — Ship it | M | M | M | M | **23** | **22** | **22** | **24** |

**23 / 22 / 22 / 24.** A spread of two points across the whole project, and the imbalance is deliberate:
R4 carries the harness, the CI and the documents that nobody else wants to write, and R1 carries the two
largest *thinking* jobs (the contract and the architecture document), which do not show up in line counts.

**The rule that uses this table:** if at any Friday a person is **more than three points adrift**, the next
piece is re-cut in item 4 of the meeting. Three points is one `L` — small enough that fixing it is
invisible, large enough that ignoring it twice is a peer review problem.

**Why the rubric marks and the sizes disagree, and which one is right.** Owned literally by rubric row,
the marks are server 20, client 20, technologies 10, architecture 20, testing 10, video 20 — and no roster
can make those even. The brief asks for **equal contribution**, not equal marks (line 60: "all members of
the team must contribute equally to the video"; line 65: peer review against "your individual
contribution"). So the sizes, which measure *work*, are the right control, and the marks are redistributed
by **secondary ownership**:

| Rubric row | Marks | Primary | Secondary |
|---|---|---|---|
| Completeness of the server | 20 | R2 (edge) | R1 (core: model, billing, storage) |
| Completeness of the client | 20 | R3 | R4 owns its integration coverage; R3 carries the usability narrative |
| Choice of technologies | 10 | R2 | R4 runs the spikes and writes the ADRs; R1 and R3 supply the evidence for the frameworks they use |
| Architecture and patterns | 20 | R1 (editor) | R2 writes the server views; R3 writes the client patterns; R4 verifies the traceability |
| Specifications and unit testing | 10 | R4 | R1, R2 and R3 write their own unit tests (§2) |
| Video | 20 | equal quarters | each person presents their own work |

Every person has a primary row and a named secondary role in someone else's row. That is what makes "equal
contribution" defensible in the peer review: not an assertion, but a table with names and folders.

---

## 10. When you are blocked

Blocking is normal; *waiting* is the failure. Every entry below is a real dependency in this project and
the move that removes it.

| Blocked on | The move that unblocks you today |
|---|---|
| The server cannot bill yet | Write the fake bill generator. Build the whole client against it |
| The client cannot connect yet | Drive the server with a raw MQTT client, or with `MqttProbe`. The client's absence is not the server's problem |
| The repository interfaces are not frozen | Write the handler against the interface you *expect* and keep it compiling. Raise the change at the Friday meeting. Do not edit `Storage/` |
| `SmartMeter.Contracts` is not written | Write the DTO you need in your own project, keep it out of `Contracts/`, and raise the change at the Friday meeting. Do not edit `Contracts/` |
| A test fixture does not exist | Write the fixture in your own test file. Ask R4 to promote it into `Support/` |
| `architecture.md` is out of date | Write `docs/contributions/r<you>-<topic>.md`. R1 merges it. Never edit R1's documents directly |
| Someone is not answering | Look at their branch. If it is behind, you are blocked on a person — write the fake and carry on. If it is ahead, read the diff and you are unblocked |
| You need an interface changed | Propose it in the PR that needs it. One PR: interface, both call sites, the fake. Never a change with no consumer |
| The build is broken on `main` | Fixing it is everyone's job and takes priority over your branch. Whoever breaks it fixes it, and the rule against committing to `main` is what keeps this rare |

**The one thing you may not do: build on an unmerged branch of someone else's work.** If you need their
code, wait for the merge — or write the fake. Branches that depend on branches are how a green `main`
becomes a two-hour merge.

---

## 11. Risk register for the team model

These are the risks of the four-person split itself, which a technical risk register never catches.

| Risk | Likelihood | Impact | Mitigation |
|---|---|---|---|
| **Unequal contribution shows up in the peer review** | High — it is the default outcome of any group project | High — it is explicitly marked | The size table (§9) checked every Friday; one commit and one PR per person per piece; `docs/contributions/` as written evidence |
| **Seam 1 changes late and breaks three people** | Medium | High — can cost a week | The strict change protocol in §3; the conformance suite fails loudly on any drift |
| **Seam 2 (repository interfaces) drifts because nobody owns both sides** | **Medium — new in the four-person split** | High — R2's handlers fail for reasons R1 cannot see | Freeze it at F2 with a written interface and an in-memory implementation; a change is one PR containing interface, call sites and implementation |
| **The contract owner becomes a bottleneck** — everyone needs the DTOs | Medium | High | It is one piece of work, in week one, with nothing else in the piece. It is deliberately front-loaded and deliberately `L` |
| **R4 becomes the bottleneck** (the harness, CI, the spikes, the coverage, the documents) | High | Medium | The §2 refinement: authors write their own unit tests; R4 owns the harness, the review and the integration suite. §9 gives R4 the smallest server load for the same reason |
| **The client and server are never actually tested together until the end** | Medium | High | The cross-track demo at F2 and the end-to-end bill at F4. Integration tests run from F2, not from F7 |
| **Two people quietly pair up and the fourth works alone** | **Medium — new in the four-person split** | Medium | Item 4 of the Friday meeting assigns four separate workstreams; the item 3 balance check names anyone who appears in no PR |
| **Someone works three weeks on one branch; `main` stops being filmable** | Medium | High — the video cannot be reshot | "`main` is always filmable" as a standing rule; item 1 of the Friday meeting runs from `main` only |
| **A merge conflict in `Support/` or `architecture.md` wastes a session** | Medium | Low if the rule holds, High if it does not | One writer per file (§8), with `docs/contributions/` as the escape valve |
| **Windows-only breakage found at the end** | Medium | Medium | CI on `ubuntu` **and** `windows` from F0; `run-demo.ps1` at F5; the F5 by-eye check on both operating systems |
| **The contract is "frozen" on paper only and drifts anyway** | Medium | High | `ProtocolContractTests` is the enforcement. A drift that passes it is not a drift the others can see either |
| **The stack is inherited rather than chosen, and the technology marks are lost** | **High if §4 is skipped** | Medium — 10 marks plus the architecture narrative | The four ADRs of §4, written at F1, each naming the alternative that lost |
| **The repository is still private at submission** | Medium | **Fatal — the work cannot be marked** | Check it at F8. It is a one-click fix that is worth zero marks if missed and everything if it is |
| **One person is unavailable for a piece** | Medium | Medium | Sizes, not dates: the plan survives a missed week. The gate moves, the order does not |
| **Everyone does the interesting work and the documents rot** | High | Medium — 20 marks plus traceability | Document work is a *sized* line in every piece, not an afterthought at F8 |

---

## 12. AI usage, and the declaration you will actually sign

The brief requires an **AI Transparency Declaration** as an appendix, stating the AITS level and describing
how AI was used. Two things follow, and the second is the important one.

### The mechanism

Each person keeps a running log, in `docs/contributions/r<you>-ai-log.md`: date, what you asked, what you
took from the answer, what you changed about it, and what you verified yourself. The declaration at F8 is
assembled from these four logs. This is not busywork — a level 2 or 3 declaration is *much* more credible
with dated evidence than without, and the logs are also contribution evidence in the peer review.

### The straight answer on the level

**Level 2 (*AI for Shaping*) requires that "most of the activity is human developed/generated" and that "AI
outputs are used for discrete and specific goals/outcomes".**

That is a real constraint, not a label. It means AI shaped the *approach* — the outline, the structure, the
questions you asked — while the design decisions, the code and the tests are yours, written and understood
by you.

**Level 3 (*AI for Developing*) is what you have to declare if AI produced "detailed development of many or
most aspects" of the work, even if you then reviewed and refined it.** Reviewing AI code critically is a
human contribution; it does not by itself return you to level 2.

So the test is not how you *feel* about the work. It is this single question:

> **If the AI had produced nothing, would most of what you are submitting still exist?**

If yes, level 2 is honest. If AI-generated code, design or documents are a substantial part of what you
submit, the honest declaration is level 3 — and level 3 is permitted, and is not a penalty. **What is a
breach is declaring 2 while the work is 3.** The brief's own misconduct clause is aimed at passing off AI
work as your own; a truthful level 3 declaration is not that, and an untruthful level 2 is.

**Three practical consequences for this project.**

1. **Do not copy code from any other repository into this one.** Read it, understand it, close it, then
   write your own. If you cannot explain a line in the video, it should not be in the repository — and the
   video is 20 marks where each member explains *their own* code.
2. **Do not copy file history across.** If code is carried over wholesale, the commit history is evidence
   either way, and an imported history is the single most obvious tell. Start clean and commit your own
   work as you write it.
3. **Everything in §4 must genuinely be your decision.** The ADRs are the artefact that demonstrates the
   design is yours. Inheriting a stack without evaluating it is both a marks loss and the easiest way to
   end up declaring the wrong level.

**Decide the level as a group at F0, write it down, and revisit it honestly at F8.** If the answer at F8 is
3, declare 3. It costs nothing and protects everything.

### The documents this plan cites do not exist in this repository yet

This plan refers to `architecture.md` 21 times and `roadmap.md` six times, at specific section numbers —
§10 for the protocol, §8.3–§8.4 for the billing rules, §15 for the traceability matrix. **Neither file is in
this repository.** The only versions that exist were AI-generated, in the reference repository.

That creates a quiet trap. The first person to follow a reference finds nothing, and the obvious fix is to
copy the file across. That single act is what converts the whole submission to level 3, and it will feel
like a small convenience at the time.

There are two defensible paths, and they are both fine — what is not fine is drifting into the second
without noticing:

**Write them yourselves.** F0 already schedules the `architecture.md` skeleton with the ADR table waiting.
The protocol section gets written at F1 by whoever holds the contract issue, and the billing rules at P3 by
whoever holds the domain issue — in both cases *before* the implementation, as the piece tables already say.
This is slower and it keeps level 2 genuinely available, because the reasoning is demonstrably yours.

**Port them, and declare level 3.** The ported document is AI-generated content in your submission, so it
belongs in the logs and in the declaration. Perfectly legitimate, and much faster — but say so.

The references themselves survive either way: they are by section number, so if you write to the same
section numbers, nothing in this plan needs editing.

---

## 13. Summary — what each person can do with no help at all

| | R1 — Contract & server core | R2 — Server edge | R3 — Client | R4 — Test & delivery |
|---|---|---|---|---|
| **Day one, before anything is frozen** | The entire `SmartMeter.Contracts` project; the domain model and tariff arithmetic | A throwaway broker; container scaffolding; configuration | Reading generator, retry policy, connection state machine, Avalonia window | `ci.yml`, branch protection, `CODEOWNERS`, the four technology spikes |
| **Once the wire is frozen (F1)** | The protocol document and the storage layer | Routing, handlers, authentication against the draft contract | Everything in `Client.Core`'s transport layer, against a fake | The conformance suite, which needs neither implementation |
| **Once the fakes exist (F3)** | Any domain behaviour, tested in-process | Any edge behaviour, against a fake broker | Any screen, against a fake connection | Anything, without launching anything |
| **At the end** | The architecture document and the ADRs | The container and the alert path | The twelve-panel demo | The traceability matrix and the clean-machine run |

**The single sentence version.** Freeze the messages in week one, write the fakes in week three, and from
then on four people can work in the same repository without ever waiting for each other — which is the
thing this document exists to make true.
