# Architecture

*Purpose:* record the shared wire contract, the decisions that determine the project boundaries, and the
evidence that each requirement is met.
*Audience:* the project team, and an assessor reading the submission without the repository open beside them.
*Scope:* architecture, contracts, domain and billing rules, storage, concurrency, deployment and traceability.
Implementation detail stays in the code.
*Status:* current as at 2026-12-02; the limitations in §15 are deliberate and unfinished, not oversights.

This document is structured after ISO/IEC/IEEE 15289:2019 for its header and ISO/IEC/IEEE 42010:2022 for its
views — each view says which concern it answers. It does not claim conformance to either. Reference list:
[`references.md`](references.md).

## 1. Purpose

The system accepts readings from simulated meters and sends each meter its latest bill. This document records the shared wire contract and the decisions that determine the project boundaries.

## 2. Scope

The current contract defines meter readings, bill requests and responses, errors, and grid alerts. Billing rules are in §8, storage in §9, concurrency in §11, deployment in §13, and the requirement-to-evidence mapping in §15.

## 3. Constraints

The agreed stack is C# on .NET 10, MQTT 5 through MQTTnet, JSON through `System.Text.Json`, a cross-platform Avalonia desktop client, and in-memory repositories. The broker is embedded in `SmartMeter.Server` and uses plain TCP port 5061 by default.

## 4. Component view

```text
SmartMeter.Client (Avalonia UI)
          |
          v
SmartMeter.Client.Core (generation, connection, state)
          |                         SmartMeter.Server (broker, routing, billing, storage)
          +------------+------------+
                       v
             SmartMeter.Contracts (topics, payloads, JSON, errors)
```

### 4.1 Assembly dependencies

`SmartMeter.Contracts` has no project or package references. The server and client core reference it; it cannot call into either. The UI references client core. This direction lets each side compile against the same message definitions without depending on the other's implementation.

`Configuration/PathResolver.cs` is a dependency-free file locator for configuration assets. It checks the working directory and application base directory for a relative path, or accepts an existing absolute path.

## 5. Class diagrams

The server stores domain data through three repository promises in `Storage/Repositories.cs`.
`InMemoryRepositories` implements all three over one shared, synchronised store. Handlers can
receive only the interfaces, so a later database implementation can replace the store without
changing their calls.

```mermaid
classDiagram
    class IMeterRepository {
        <<interface>>
        GetByIdAsync(meterId) Meter?
        SaveAsync(meter)
    }
    class IMeterReadingRepository {
        <<interface>>
        SaveAsync(reading)
        GetLatestAsync(meterId) MeterReading?
        GetByMeterAsync(meterId) IReadOnlyList~MeterReading~
    }
    class IReadingOutcomeRepository {
        <<interface>>
        SaveAsync(outcome)
        GetLatestOutcomeAsync(meterId) ReadingOutcome?
        GetLatestBillAsync(meterId) Bill?
    }
    class InMemoryRepositories
    class Meter {
        MeterId
        TariffPlanId
    }
    class MeterReading {
        MeterId
        Sequence
        RegisterKwh
        InstantaneousWatts
        ReadAtUtc
    }
    class ReadingOutcome {
        MeterId
        Sequence
        Accepted
        ErrorCode
        Bill
    }
    class Bill {
        MeterId
        TariffPlanId
        AmountDue
        Bands
        GeneratedAtUtc
    }
    class BillBand
    InMemoryRepositories ..|> IMeterRepository
    InMemoryRepositories ..|> IMeterReadingRepository
    InMemoryRepositories ..|> IReadingOutcomeRepository
    IMeterRepository --> Meter
    IMeterReadingRepository --> MeterReading
    IReadingOutcomeRepository --> ReadingOutcome
    IReadingOutcomeRepository --> Bill
    ReadingOutcome --> Bill : produced bill, if accepted
    Bill *-- BillBand : pricing breakdown
```

The methods return domain objects or read-only lists, never a dictionary, collection cursor,
or database type. A missing meter, reading, outcome, or bill returns `null`. Readings are stored
in insertion order with a unique `(meterId, sequence)` pair. A rejected outcome can be the latest
result while `GetLatestBillAsync` still returns the last successful bill. The in-memory store
copies bill band lists at its boundary so caller mutation cannot alter a saved result.

**Seam 2 freeze candidate (F2).** The interface is ready for review. The Friday meeting must
announce the freeze; after that, a change requires a seam-change issue and one PR containing
the interface, its call sites, and the in-memory implementation. No meeting announcement is
claimed by this document.

## 6. Sequence diagrams

The three views below answer, in order, the concerns of a meter establishing itself and resynchronising its
bill, of a reading becoming a bill, and of one alert reaching every meter without being asked for (ISO, 2022).

### 6.1 A meter connects, then asks for its last bill

```mermaid
sequenceDiagram
    autonumber
    participant Host as ClientHost
    participant Runner as MeterRunner
    participant Conn as MeterMqttConnection
    participant Broker as MeterBrokerHost
    participant Auth as ApiKeyAuthenticator
    participant Ses as MeterSessionTracker
    participant Pub as MqttMessagePublisher

    Host->>Host: create one connection and one runner per meter, MTR-0001 to MTR-0012
    Host->>Runner: RunAsync()
    Runner->>Runner: StartConnecting()
    Runner->>Conn: ConnectAsync()
    Conn->>Broker: CONNECT clientId = meterId, username = meterId, password = API key
    Broker->>Auth: Authenticate(meterId, key)
    alt the key is wrong, or id and username disagree
        Auth-->>Broker: false
        Broker-->>Conn: CONNACK BadUserNameOrPassword
        Conn-->>Runner: PermanentConnectionRefusedException
        Note over Runner: reported and not retried, because a wrong key does not fix itself
    else the meter is known
        Auth-->>Broker: true
        Broker->>Ses: Open(meterId, endpoint)
        Broker-->>Conn: CONNACK Success
        Conn->>Broker: SUBSCRIBE MTR-nnnn/bill, QoS 1
        Conn->>Broker: SUBSCRIBE grid/alerts, QoS 1
        Conn->>Broker: PUBLISH MTR-nnnn/bill/get
        Broker->>Pub: PublishBillAsync(latest stored bill)
        alt this meter has been billed before
            Pub-->>Conn: MTR-nnnn/bill, retained
            Note over Conn: the panel opens on the last known amount due
        else first time this meter connects
            Note over Pub: no stored bill, so nothing is published and nothing arrives
        end
        Runner->>Runner: ConnectionSucceeded()
    end
```

### 6.2 A reading becomes a bill

```mermaid
sequenceDiagram
    autonumber
    participant Gen as ReadingGenerator
    participant Runner as MeterRunner
    participant Conn as MeterMqttConnection
    participant Broker as MeterBrokerHost
    participant Router as TopicRouter
    participant H as MeterReadingHandler
    participant Store as InMemoryRepositories
    participant Bill as BillingService
    participant Pub as MqttMessagePublisher

    Note over Gen: the next reading arrives after a random 15 to 60 seconds
    Gen-->>Runner: MeterReadingDraft
    Runner->>Conn: SendReadingAsync(draft)
    Conn->>Broker: PUBLISH MTR-0001/reading, JSON
    Broker->>Router: RouteAsync(clientId, topic, payload)
    Router->>Router: TopicContext.TryParse(topic)
    alt the topic is unknown, or belongs to another meter
        Router->>Pub: PublishErrorAsync(UNKNOWN_TOPIC or NOT_AUTHORISED)
        Pub-->>Conn: MTR-0001/error
    else the topic belongs to this meter
        Router->>H: HandleAsync(context, payload)
        H->>H: MeterJson.TryDeserialize ReadingSubmit
        alt the payload is not readable JSON
            H->>Pub: PublishErrorAsync(MALFORMED_MESSAGE)
            Pub-->>Conn: MTR-0001/error
        else the payload parses
            H->>Store: GetByIdAsync(meterId), GetLatestAsync(meterId)
            H->>H: MeterReadingValidator.GetErrorCode(reading, previous)
            alt the sequence did not increase, or the register fell
                H->>Store: SaveAsync(outcome, Accepted = false)
                H->>Pub: PublishErrorAsync(STALE_REGISTER)
                Pub-->>Conn: MTR-0001/error
            else this is the meter's first reading
                H->>Store: SaveAsync(reading), SaveAsync(outcome, Bill = null)
                Note over H: there is no previous register to subtract, so nothing is priced yet
            else the reading is accepted
                H->>Bill: CreateBill(meter, previous, current)
                Bill-->>H: Bill, energy plus standing charge plus VAT
                H->>Store: SaveAsync(reading), SaveAsync(outcome, Bill)
                H->>Pub: PublishBillAsync(BillPayloadMapper.ToBillPayload(bill))
                Pub->>Broker: PUBLISH MTR-0001/bill, retained
                Broker-->>Conn: delivered on the bill subscription
                Conn-->>Runner: BillReceived(payload)
                Note over Runner: MeterPanelViewModel shows the new amount due
            end
        end
    end
```

### 6.3 A grid alert reaches all twelve meters

```mermaid
sequenceDiagram
    autonumber
    participant Timer as GridAlertPublisher
    participant Pub as MqttMessagePublisher
    participant Broker as MeterBrokerHost
    participant Meters as MTR-0001 to MTR-0012

    Timer->>Timer: next tick of the 20 second PeriodicTimer
    Timer->>Timer: take the next severity in the rotation: Advisory, Warning, Critical
    Timer->>Pub: PublishGridAlertAsync(alert)
    Pub->>Broker: PUBLISH grid/alerts, not retained
    Broker-->>Meters: one publication, delivered to every subscriber
    Note over Meters: twelve independent subscriptions, one message
```

## 7. State diagram

One view, answering the client's concern about what a single meter's connection can do next: the states it can
be in, the transitions it is allowed, and the one that must be refused (ISO, 2022).

```mermaid
stateDiagram-v2
    [*] --> Disconnected
    Disconnected --> Connecting: start
    Connecting --> Connected: accepted
    Connecting --> WaitingToRetry: temporary failure
    Connecting --> Disconnected: refused or cancelled
    Connected --> Degraded: readings stop
    Connected --> Disconnected: connection lost
    Degraded --> WaitingToRetry: recover
    Degraded --> Disconnected: connection lost
    WaitingToRetry --> Connecting: backoff elapsed
    WaitingToRetry --> Disconnected: cancelled
```

## 8. Domain and billing rules

### 8.1 Reference data types

`ReadingSubmit` contains a sequence number, cumulative energy register in kWh, instantaneous watts, and reading time. It identifies the meter through its topic. `BillPayload` identifies the meter and tariff and carries the register interval, totals, VAT, currency, time period, and band breakdown. Each `BillBandPayload` names a band and its window, price, consumption, and energy charge. These are wire values, not the server's domain entities.

### 8.2 Validation

The topic builder accepts only `MTR-` followed by four ASCII digits. The parser also rejects unknown topic suffixes and extra path segments. JSON deserialization checks syntax, field types, and presence of `required` properties. Business rules such as monotonic register values belong to server validation.

### 8.3 Tariff calculation

A tariff is three numbers, read from configuration (`Billing` in `src/SmartMeter.Server/appsettings.json`) into `BillingOptions`: `PricePencePerKWh` (default 28.5), `StandingChargePencePerDay` (default 53) and `VatRate` (default 0.05). `BillingService` is given the options and nothing else, so a different tariff is a configuration change, not a code change.

- **Energy** for a billing interval is `periodKwh × PricePencePerKWh`, rounded to pence.
- **Standing charge** is `StandingChargePencePerDay × days`, where
  `days = Math.Max(1, ceil((current.ReadAtUtc − previous.ReadAtUtc).TotalDays))`. A partial day is charged as a whole day, and there is always at least one day.
- **Bands.** Every bill carries exactly one band, `Standard`, with window `00:00-24:00`, because the tariff is single-rate. The `bands` array in `BillPayload` exists so a multi-band tariff would be a data change rather than a wire change. A time-of-use split (Economy 7) is **not implemented**; see the gaps in §15.

### 8.4 Billing calculation

All amounts are pence, held as `decimal`, rounded once per line to two places with `MidpointRounding.AwayFromZero`. The order matters because each published line has to add up to the published total:

```text
periodKwh   = current.RegisterKwh − previous.RegisterKwh      (≥ 0, validated in §8.2)
days        = max(1, ceil((current.ReadAtUtc − previous.ReadAtUtc).TotalDays))
energyPence = round(periodKwh × PricePencePerKWh)
standing    = round(StandingChargePencePerDay × days)
netAmount   = energyPence + standing
vatPence    = round(netAmount × VatRate)                      (VAT on the net, not on energy alone)
amountDue   = netAmount + vatPence
```

`effectivePencePerKwh` is `round(energyPence ÷ periodKwh)` when `periodKwh > 0` and `0` otherwise. It is derived for display only; it is never used to recompute a charge.

**Worked example.** Register 100.0 kWh to 112.5 kWh over exactly 7 days, at 28.5p/kWh, 53p/day and 5% VAT:

| Line | Working | Pence |
|---|---|---|
| period | 112.5 − 100.0 | 12.5 kWh |
| energy | 12.5 × 28.5 | 356.25 |
| standing charge | 53 × 7 days | 371.00 |
| net | 356.25 + 371.00 | 727.25 |
| VAT | 5% of 727.25 = 36.3625 | 36.36 |
| **amount due** | 727.25 + 36.36 | **763.61** |

**Zero-energy example.** 100.0 kWh to 100.0 kWh over one day: energy 0.00, standing charge 53.00, VAT 2.65, amount due 55.65. A meter that reports but does not consume still owes the standing charge, which is why the first bill in a fresh demo is mostly standing charge.

A register that moves backwards reaches `BillingService` as an `InvalidOperationException` guard, not as a bill. `MeterReadingValidator` (§8.2) is expected to have rejected it first; the throw exists so a future caller cannot silently bill negative energy.

Both worked examples are asserted in `tests/SmartMeter.Server.Tests/Domain/BillingServiceTests.cs` (`BillsTheWorkedExampleFromTheArchitectureDoc`, `ChargesStandingAndVatWhenNothingWasUsed`), and the rounding and day-boundary rules in `BillingRulesTests.cs`.

## 9. Storage

The repository promises and in-memory implementation are shown in §5. Server handlers can
look up meters, save readings, and retrieve the most recent processing result or bill without
depending on the store's dictionary representation. Persistence across server restarts is not
part of the in-memory implementation.

## 10. Protocol and contracts

MQTT 5 carries UTF-8 JSON payloads. `MeterJson` uses `JsonSerializerDefaults.Web`: property names are camel case, property-name reads are case insensitive, numbers are written as JSON numbers, and `AlertSeverity` is a number (`Advisory = 0`, `Warning = 1`, `Critical = 2`). Dates use `DateTimeOffset` JSON strings. Every payload property shown below is required; `BillGet` is an empty object (`{}`). `TryDeserialize` returns `false` for blank, null, malformed, or type-invalid input. It does not apply domain validation.

| Topic | Sender → receiver | Payload | Use |
|---|---|---|---|
| `meters/{id}/reading` | meter → server | `ReadingSubmit` | Submit one reading. |
| `meters/{id}/bill/get` | meter → server | `BillGet` | Ask for the latest bill. |
| `meters/{id}/bill` | server → meter | `BillPayload` | Push the latest bill. |
| `meters/{id}/error` | server → meter | `ErrorPayload` | Report a protocol or processing failure. |
| `meters/{id}/status` | meter/server status channel | No status DTO defined yet | Reserved topic; no status payload contract is frozen. |
| `grid/alerts` | server → all meters | `GridAlertPayload` | Broadcast an alert. |

`{id}` is exactly `MTR-` plus four ASCII digits. `MeterTopics` builds the five meter topics and parses only those five. `grid/alerts` is a fixed constant and is not parsed as a meter topic. Topics are case sensitive. The client currently publishes readings and bill requests at QoS 1 and subscribes to bills at QoS 1. A bill is pushed when produced; the planned broker retains the latest bill so a reconnecting meter can retrieve it. Retention is a server behavior, not a property of a payload DTO.

| Message | Required JSON properties (types) |
|---|---|
| `ReadingSubmit` | `sequence` (64-bit integer), `registerKwh` (decimal), `instantaneousWatts` (decimal), `readAtUtc` (date-time with offset) |
| `BillGet` | none |
| `BillBandPayload` | `displayName` (string), `window` (string), `pricePencePerKwh` (decimal), `periodKwh` (decimal), `energyPence` (decimal) |
| `BillPayload` | `meterId` (string), `tariffPlanId` (string), `openingRegisterKwh` (decimal), `closingRegisterKwh` (decimal), `periodKwh` (decimal), `effectivePencePerKwh` (decimal), `energyPence` (decimal), `standingChargePence` (decimal), `netAmountPence` (decimal), `vatRate` (decimal), `vatPence` (decimal), `amountDue` (decimal), `currency` (string), `bands` (array of `BillBandPayload`), `periodStartUtc` (date-time with offset), `generatedAtUtc` (date-time with offset) |
| `ErrorPayload` | `code` (string), `message` (string) |
| `GridAlertPayload` | `alertId` (string), `severity` (numeric `AlertSeverity`), `message` (string), `raisedAtUtc` (date-time with offset) |

The `ErrorPayload.code` values in `ErrorCodes` are `AUTH_FAILED`, `NOT_AUTHORISED`, `MALFORMED_MESSAGE`, `UNKNOWN_TOPIC`, `STALE_REGISTER`, `INTERNAL`, and `SERVER_SHUTDOWN`. They are strings; no numeric error-code scheme exists in the current contract.

The meter sends a `ReadingSubmit` after connecting. The server routes and validates it, stores accepted readings, calculates a bill, and publishes `BillPayload` to that meter's bill topic. On connection the client also sends `BillGet`; the server may answer with the latest bill. Errors use the error topic; grid alerts use the shared alert topic. Server handlers for these paths are separate work, so this section defines their wire agreement rather than claiming they are all implemented.

### ADR-004 — JSON for message serialization

**Decision.** Use `System.Text.Json` with one shared `MeterJson` profile. It ships with .NET, handles these small typed payloads directly, and produces readable wire messages. XML was rejected because its tags make these short MQTT payloads longer and more cumbersome to inspect. YAML was rejected because it adds a serializer dependency and whitespace-sensitive syntax. XML would be preferable if an external integration required an XML schema; that is not a current requirement.

**Evidence and limit.** R4's contract test commit `e5cdfe8` exercises the agreed JSON shapes. No XML or YAML benchmark result is recorded in the repository.

## 11. Concurrency model

**There is no thread per meter.** The threads that matter are: the host thread, the MQTTnet broker's own I/O and dispatch threads, one background thread for `GridAlertPublisher`, and — on the client — one task per meter plus the Avalonia UI thread.

### Server

`MeterBrokerHost` subscribes to four broker events. MQTTnet raises them on its own threads, and it may raise them **concurrently for different meters**. Every handler is therefore written to be:

- **thread-safe**, holding no mutable state of its own — the mutable state lives in `MeterSessionTracker` (a `ConcurrentDictionary`) and in the repositories;
- **non-blocking**, so a slow handler cannot stall the broker's dispatch loop for other meters;
- **exception-safe**, because an exception escaping into MQTTnet's internals would surface as a broker fault rather than a meter error. `TopicRouter.RouteAsync` catches everything except `OperationCanceledException` and converts it into an `INTERNAL` error payload.

`InMemoryRepositories` is registered once and shared behind all three repository interfaces (`Program.cs`), and every operation takes the same `lock (_gate)`. Each individual read or write is therefore atomic and visible to every other meter. Reads and writes are short dictionary and list operations, so contention between twelve meters is not measurable.

The **known limit** is that a handler's *sequence* of operations is not one transaction. `MeterReadingHandler` reads the latest reading, validates against it, then saves — three separately-locked calls. Two readings arriving concurrently *for the same meter* could both see the same previous reading and both produce a bill. In the shipped system this cannot happen: each meter's `MeterRunner` sends one reading at a time and waits, and the sequence check in `MeterReadingValidator` rejects the second of any pair. It is a protectable assumption rather than an enforced invariant; a per-meter actor or queue (the plan's `MeterActor`) would enforce it, and is not implemented.

**Startup order** is part of this model. Hosted services start in registration order in `Program.cs`, so `ServerComposition` — which starts the broker — is registered before `GridAlertPublisher`. The first alert therefore cannot be published into a broker that is not listening yet.

**Shutdown.** `Ctrl+C` stops the host, which calls `ServerComposition.StopAsync` → `MeterBrokerHost.StopAsync` → the broker stops, raising disconnect events for every connected meter, then the log reports how many were still connected. The client sees an unclean disconnect, moves to `Degraded`, marks the last bill stale and retries with backoff.

### Client

Each of the twelve meters has its own `MeterMqttConnection`, its own socket and its own `MeterRunner`, which owns a `ConnectionStateMachine`. Twelve meters are twelve independent state machines; there is no shared mutable state between panels except the dashboard's alert collection.

Nothing on a view model is mutated off the UI thread. `MeterRunner` raises events on whichever thread the connection used, and `MeterPanelViewModel` and `DashboardViewModel` immediately hand the update to `IUiDispatcher.Post`. In tests that seam is substituted with a dispatcher that runs inline, which is why view-model behaviour is testable without a window.

## 12. Pattern catalogue

Patterns this repository **authors**, with the file that carries each one and the reason it earns its place:

| Pattern | Where | Why it is there |
|---|---|---|
| **Adapter** | `Client.Core/Transport/MeterMqttConnection` behind `IMeterConnection` | MQTTnet's client API is confined to one file; the rest of the client — and every client test — depends on a five-member interface instead |
| **Repository** | `Server/Storage/Repositories.cs` + `InMemoryRepositories` | Handlers talk to an interface, so storage can change without touching a handler, and tests get a fresh store per test |
| **Composition root** | `Server/ServerComposition.cs`, `Program.cs`, `Client/Composition/ClientHost` | Every concrete type is constructed in one place; nothing news up its own dependencies |
| **State machine** | `Client.Core/Runtime/ConnectionStateMachine` | Connect, degrade, retry and disconnect are transitions with legal moves, not a set of booleans that can contradict each other |
| **Observer** | `BillReceived`, `GridAlertReceived`, `StateChanged` events | The server pushes; the client reacts. No polling anywhere in the system |
| **Command / dispatch table** | `Messaging/TopicRouter` — `Dictionary<MeterTopicKind, IInboundHandler>` | One handler object per message kind, looked up at runtime. Adding a message type does not edit the router, and a duplicate registration throws at startup |
| **Template method** | `Alerts/GridAlertPublisher : BackgroundService` | The host owns start, stop and cancellation; the subclass supplies only `ExecuteAsync` |
| **Strategy** | `IBillingService`, `IMeterPublisher` | Behaviour is swappable at the seam — notably by tests, and by the alert publisher, which only needs a publisher |
| **Guard clauses / fail-fast boundary** | `MeterJson.TryDeserialize` returning `false`, `ServerConfiguration.Load` validating the whole configuration, `MeterTopics` validating the meter id | Invalid input stops at the edge. Configuration errors are startup failures, not 3am failures |

Patterns this repository **consumes rather than authors** — named here so nobody claims authorship of a library's design: the **Builder** pattern in MQTTnet's `MqttServerOptionsBuilder`, `MqttClientOptionsBuilder`, `MqttSubscribeOptionsBuilder` and `MqttApplicationMessageBuilder` (fluent, optional parts, terminal `Build()`), and the **Factory** pattern in `MqttServerFactory` / `MqttClientFactory`, which are the supported construction points for the broker and client objects.

Deliberately **not** used: an ORM (the store is two dictionaries), a DI framework beyond `Microsoft.Extensions.DependencyInjection`'s own container, and any messaging abstraction above MQTTnet. Each would add a layer without a second implementation to justify it.

## 13. Deployment

Locally the system is two processes: `dotnet run --project src/SmartMeter.Server` binds the broker on `127.0.0.1:5061`, and `dotnet run --project src/SmartMeter.Client -- --meters 12` opens twelve panels against it. The twelve meters and their keys are in `src/SmartMeter.Server/appsettings.json`, listed in `docs/demo-credentials.md`.

`docker compose up --build` is the container path. The image is built from that same configuration file; the compose file overrides one setting, `Server__BindAddress=0.0.0.0`, because a container bound to its own loopback cannot be reached from the host. There is one service, not two - the broker runs inside the server process, so there is no start-order problem to solve.

Containers over "install the broker yourself", because the port, the address and the twelve keys are then identical on every machine. Rejected: a separately hosted broker, which is a second thing to configure and a second place for the keys to drift.

## 14. Testing

Contract tests cover topic construction and parsing, malformed IDs, and DTO JSON round trips. Server and client
tests exercise their own behavior behind the shared contract. Test names are used as the evidence column in
§15, in the form ISO/IEC/IEEE 29119-3:2021 describes: an identifier, the input, the expected result, and the
result actually observed (ISO, 2021). Full suite: 243 tests, 124 server, 55 client core, 64 integration.

## 15. Traceability matrix

Every requirement from the brief's list, one row each, with the code that satisfies it and the test or recording that proves it. Rows are identified as `R-01` to `R-19` so the Word document and the video can cite the same number, and each row traces backwards to its source and forwards to evidence (ISO, 2018). Where the evidence is a demonstration rather than an automated test, the row says so and says why. Rows with no evidence are listed as gaps at the end rather than quietly dropped.

| ID | Requirement | Code | Evidence |
|---|---|---|---|
| R-01 | Client requires no user input; it is a display | `Client/Views/MeterPanelView.axaml`, `MainWindow.axaml` (no interactive controls) | Demonstrated on video; `DashboardViewModelTests.DashboardCanHoldTwelveDistinctMeterPanels` covers the twelve-panel model |
| R-02 | Meters authenticate securely | `Server/Security/ApiKeyHasher` (PBKDF2, SHA-256, 100k, per-meter salt), `ApiKeyAuthenticator`, `MeterBrokerHost.OnValidatingConnectionAsync` | `ApiKeyAuthenticatorTests.RefusesTheWrongKey`; `MeterConnectionTests.MeterWithTheWrongKeyIsRefusedForGoodAndGetsNoSession`; `MeterBrokerHostTests` (F2 gate) |
| R-03 | A refused meter gets no session | `MeterBrokerHost.OnValidatingConnectionAsync` sets `BadUserNameOrPassword` during CONNECT | `MeterConnectionTests.MeterWithTheWrongKeyIsRefusedForGoodAndGetsNoSession`, `MeterTheServerDoesNotKnowIsRefusedForGood` |
| R-04 | Each meter sends a reading every 15–60 seconds | `Client.Core/Generation/ReadingGenerator` | `ReadingGeneratorTests.GeneratedIntervalsAreBetweenFifteenAndSixtySeconds`, `ReadingStreamEmitsAfterTimerAndRegisterKeepsIncreasing` |
| R-05 | The client shows a live bill that updates | `Client.Core/ViewModels/MeterPanelViewModel.ApplyBill`, `Client.Core/Transport/MeterMqttConnection` | `DashboardViewModelTests.ApplyBillUpdatesTheMatchingMeter`, `MeterPanelExposesP4BillDisplayValuesWithoutChangingPenceAmounts`; demonstrated on video |
| R-06 | The client shows error messages rather than crashing | `MeterPanelViewModel.SetError`, `TransportExceptions` terminal-vs-retryable split | `MeterPanelRecoveryTests.KeepsBillStaleAfterDropUntilReconnectBillArrives`, `MeterRunnerTests.PermanentConnectionRefusalStopsWithoutRetrying`, `MeterMqttConnectionTests.UnavailableBrokerIsReportedAsTemporaryTransportFailure` |
| R-07 | The server serves many clients at once | `MeterBrokerHost`, `MeterSessionTracker`, broker options in `ServerComposition` | `AlertAndChurnTests.TwelveMetersCanConnectAndDisconnectRepeatedlyWithNoSessionsLeftOver`; demonstrated on video with twelve panels |
| R-08 | The server stores readings | `Server/Storage/Repositories.cs`, `InMemoryRepositories` | `InMemoryRepositoriesTests`, `MeterReadingHandlerTests.StoresTheReadingAndAnAcceptedOutcome` |
| R-09 | The server logs communication problems | `MeterBrokerHost` disconnect warnings, `TopicRouter` drop warnings, client `Console` retry logging | `TopicRouterTests.AnswersUnknownTopicsWithUnknownTopic`, `MalformedMessageTests.UnknownTopicGetsAnUnknownTopicErrorBack`, `MeterRunnerSessionTests.TimeoutIsRetriedAndLoggedAsAWarning` |
| R-10 | The server calculates a bill | `Domain/BillingService` with `BillingOptions` | `BillingServiceTests.BillsTheWorkedExampleFromTheArchitectureDoc`, `BillingRulesTests.VatIsChargedOnEnergyPlusStandingChargeNotJustEnergy`, `HalfPenniesRoundUp` |
| R-11 | The server pushes grid alerts to every client | `Alerts/GridAlertPublisher`, `Messaging/MqttMessagePublisher.PublishGridAlertAsync` | `AlertAndChurnTests.AGridAlertReachesAllTwelveMetersExactlyOnce`, `GridAlertPublisherTests.RotatesSeverityOnEachAlert`; demonstrated on video |
| R-12 | Clients start with existing readings | `ServerComposition.StartAsync` seeds a baseline reading per configured meter | `StartupReadingsTests.StartupSeedsEveryMeterAndTheFirstLiveReadingProducesABill`, `MeterReadingHandlerTests.StoresTheFirstReadingWithoutBillingIt` |
| R-13 | Twelve clients at once | `Client/Composition/ClientHost`, `--meters 12`, `appsettings.json` | `DashboardViewModelTests.DashboardCanHoldTwelveDistinctMeterPanels`, `AlertAndChurnTests`; demonstrated on video |
| R-14 | Messages are JSON, carried over MQTT | `Contracts/MeterJson`, `MeterTopics`, `Messages/*`; broker in `MeterBrokerHost` | `ProtocolContractTests` (one round-trip test per DTO plus `FieldNamesInTheJsonStartWithALowercaseLetter`), `ContractBoundaryTests.EveryMessageRoundTripsThroughSharedJson`, `MeterTopicsTests` |
| R-15 | A meter cannot read or write another meter's topic | `Messaging/TopicRouter.RouteAsync` (client id vs topic id) | `TopicRouterTests.AnswersAnotherMetersTopicWithNotAuthorisedOnTheSender` |
| R-16 | Malformed input does not take the server down | `MeterJson.TryDeserialize`, `TopicRouter` catch-all, `MeterReadingHandler` malformed branch | `MalformedMessageTests.BrokenJsonIsPassedToTheHandlerWithoutCrashingTheServer`, `ServerKeepsWorkingAfterReceivingRubbish`, `MeterReadingHandlerTests.AnswersAMalformedPayloadWithMalformedMessage` |
| R-17 | The client recovers when the server restarts, keeping the last bill marked stale | `MeterRunner` state machine + retry, `MeterPanelViewModel.MarkStale`, `BillGetHandler` resync on connect | `MeterRunnerSessionTests.RepeatedFailuresWaitOneThenTwoThenFourSeconds`, `MeterPanelRecoveryTests.KeepsBillStaleAfterDropUntilReconnectBillArrives`, `BillGetHandlerTests.PublishesTheStoredBill`; demonstrated on video |
| R-18 | A platform-independent desktop UI | `Client` (Avalonia) | Demonstrated on macOS; **Windows build and tests run in CI, but the UI has not been verified by eye on Windows** — see gaps |
| R-19 | Documented build and run instructions | `README.md`, `compose.yaml`, `src/SmartMeter.Server/Dockerfile` | Verified against a fresh clone on 2 December 2026: restore, `dotnet build`, 243 tests passing. Container path provided; see gaps |

### Gaps, stated rather than smoothed over

| Gap | Effect | What would close it |
|---|---|---|
| No TLS on the broker | The meter key crosses the wire in clear text inside CONNECT. Acceptable on loopback for a demo; not acceptable on a real network | TLS on the MQTT endpoint plus certificate validation on the client |
| Single-rate tariff only | `bands` always contains one `Standard` entry; time-of-use pricing is unimplemented | Tariff bands as data plus a band-splitting calculator; `BillingRulesTests` already covers the day-boundary arithmetic |
| Grid alerts are simulated | The alert *path* is real and tested; the *source* is a 20-second rotation of three canned messages | A monitor that counts meters whose last reading is older than a few cadence cycles and raises an alert past a threshold |
| No UI verification on Windows | CI proves the client builds and its tests pass on `windows-latest`; nobody has looked at the window there | Screenshots of the same dashboard on both operating systems |
| Storage is in memory | Readings, bills and retained messages are lost on restart; a reconnecting meter re-syncs only from what the store still holds | A durable repository behind the existing interfaces (§9) |
| No per-meter serialisation of handler work | Two concurrent readings for one meter could both be billed (§11) | A per-meter actor or queue |

## 16. Technology decisions

### ADR-001 — MQTT transport

**Decision.** Use MQTT 5 through MQTTnet, with a broker embedded in the server on plain TCP port 5061 by default. Topics address individual meters, while `grid/alerts` fans out to all subscribers; retained bills support reconnection. SignalR and gRPC were rejected because they bring an HTTP server into a desktop meter simulation that does not need one. Raw TCP was rejected because the team would have to implement subscriptions, connection handling, and message framing itself. SignalR would be a better fit if browser clients became the main requirement.

**Evidence and limit.** Commit `da96ca2` contains a publish/subscribe broker echo spike. It demonstrates the MQTT path, but the repository has no recorded comparative measurements for SignalR, gRPC, or raw TCP.

### ADR-002 — Avalonia desktop UI

**Decision.** Use Avalonia for a desktop client that can run on the team's Windows and macOS machines and display multiple meter panels. WPF was rejected because it is Windows-only; a console app was rejected because concurrent bills and alerts need a readable visual display. WPF would be reasonable for a Windows-only deployment.

**Evidence and limit.** The existing client project demonstrates an Avalonia window. The repository does not contain the planned side-by-side macOS and Windows screenshots of all three options.

### ADR-003 — In-memory repositories

**Decision.** Keep readings and bills in memory behind repository interfaces. This matches the current simulation and gives tests fresh, isolated storage without setup. SQLite and LiteDB were rejected because persistence and database setup add complexity without serving the current demo's requirements. A durable deployment would require revisiting this decision.

**Evidence and limit.** The repository interface and two-implementation spike described in the plan are not yet present; no performance comparison is claimed.

ADR-004 is recorded in §10 alongside the wire format it governs. These rationales are consistent with R4's technology verdict in commit `e5cdfe8`. The repository does not contain a record of a four-person vote.

## 17. Architecture decision records

| ADR | Decision | Status | Record |
|---|---|---|---|
| ADR-001 | MQTT 5 via MQTTnet over SignalR, gRPC, and raw TCP | Agreed stack | §16 |
| ADR-002 | Avalonia over WPF and console | Agreed stack | §16 |
| ADR-003 | In-memory repositories over SQLite and LiteDB | Agreed stack | §16 |
| ADR-004 | `System.Text.Json` over XML and YAML | Agreed stack | §10 |
| ADR-005 | Containers for running the system, over installing the broker by hand | Agreed | §13 |

After the contract freeze is announced, any wire change requires a seam-change issue, a short record here, the code change, and an extended conformance test in the same PR, reviewed by two people other than the author. No Friday announcement is recorded here until meeting notes confirm it.

