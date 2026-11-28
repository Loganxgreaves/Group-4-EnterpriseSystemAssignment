# Architecture

## 1. Purpose

The system accepts readings from simulated meters and sends each meter its latest bill. This document records the shared wire contract and the decisions that determine the project boundaries.

## 2. Scope

The current contract defines meter readings, bill requests and responses, errors, and grid alerts. Billing rules, persistence behavior, and deployment details are specified as their implementations land.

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

Three interactions carry the system: a meter joining, a reading being priced, and an alert reaching every
meter at once. The steps are numbered to match `how-it-fits-together.md`, so this document and the primer
describe the same flow.

### 6.1 A meter connects, then asks for its last bill

`ClientHost` builds one `MeterMqttConnection` and one `MeterRunner` per configured meter, so twelve
independent connections are opened, one per meter, before any reading is sent. Each authenticates with its
own id and key.
`MeterBrokerHost.OnValidatingConnectionAsync` refuses any client whose `clientId` and `username` disagree,
so meter 7 cannot connect holding meter 3's key.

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

The distinction between the two failures is the whole point of seam 3. A refused key is permanent: the
runner reports it, the connection closes, the state settles at `Disconnected`, and no further attempt is
made. A broker that is simply not running raises `TemporaryTransportException` instead, and the runner
moves to `WaitingToRetry`, backs off, and tries again. §7 draws both paths.

### 6.2 A reading becomes a bill

A reading is checked at two different boundaries, by two different owners. `TopicRouter` asks whether this
meter may publish on this topic at all. `MeterReadingHandler` asks whether the number itself is believable.
Neither re-implements the other, and both answer with an `ErrorPayload` on the meter's own error topic.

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

The two inner branches are the requirement, not an edge case. A meter that has never been billed gets an
acknowledgement and no bill, because there is no previous register to subtract; the first bill therefore
arrives on the second reading, which is why a demo needs a minute of patience rather than an instant
number. The pricing steps are also the only place money is calculated, and `BillingService` is the only
class that does it, so the billing rules can be tested without a broker and the handler can be tested with
a stub `IBillingService`.

### 6.3 A grid alert reaches all twelve meters

`GridAlertPublisher` is a hosted service on a twenty-second timer. It rotates one fixed array of three
alerts, so every severity is seen inside a minute and nothing random decides what the demo shows. The
alert is published once, to `grid/alerts`, and the broker fans it out; the server never loops over its own
sessions.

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

One publication reaching twelve connections is the property that makes this cheap, and it is the concrete
reason MQTT won over a request and response transport (ADR-001). It is also why the alert is not
retained: a meter connecting afterwards should not open on a grid fault that has already passed.

## 7. State diagram

`ConnectionStateMachine` is the only thing that decides what a valid connection state is, and `MeterRunner`
is the only thing that calls it. Any transition not drawn below throws `InvalidOperationException`, which
is what stops a lost connection from being reported as an established one.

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

The labels are the behaviour, not the method names. `StartConnecting`, `ConnectionSucceeded`,
`ConnectionFailed`, `ConnectionDegraded` and `ConnectionDisconnected` are the calls `MeterRunner` makes;
which state admits which call is the switch in `ConnectionStateMachine.TransitionTo`.

`Degraded` exists for one case: readings were flowing and then stopped. `MeterRunner` moves `Connected` to
`Degraded` and immediately on to `WaitingToRetry`, but the intermediate state is what lets the panel keep
showing the last bill and call it stale, instead of blanking the screen (issue #27).

The delay before `WaitingToRetry` becomes `Connecting` again comes from `RetryPolicy`: `2 ^ attempt`
seconds plus up to one second of jitter, with the attempt number capped at 39. Without the jitter all
twelve meters would retry in lockstep and hit a recovering broker with the same burst that knocked it
over. A refused key never reaches `WaitingToRetry`, because it is not temporary, so a wrong credential
produces one line in the log rather than a retry loop.

## 8. Domain and billing rules

### 8.1 Reference data types

`ReadingSubmit` contains a sequence number, cumulative energy register in kWh, instantaneous watts, and reading time. It identifies the meter through its topic. `BillPayload` identifies the meter and tariff and carries the register interval, totals, VAT, currency, time period, and band breakdown. Each `BillBandPayload` names a band and its window, price, consumption, and energy charge. These are wire values, not the server's domain entities.

### 8.2 Validation

The topic builder accepts only `MTR-` followed by four ASCII digits. The parser also rejects unknown topic suffixes and extra path segments. JSON deserialization checks syntax, field types, and presence of `required` properties. Business rules such as monotonic register values belong to server validation.

### 8.3 Tariff calculation

To be completed with the billing implementation.

### 8.4 Billing calculation

To be completed with the billing implementation.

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

To be completed with the server implementation.

## 12. Pattern catalogue

To be completed as the domain and transport boundaries are implemented.

## 13. Deployment

Locally the system is two processes: `dotnet run --project src/SmartMeter.Server` binds the broker on `127.0.0.1:5061`, and `dotnet run --project src/SmartMeter.Client -- --meters 12` opens twelve panels against it. The twelve meters and their keys are in `src/SmartMeter.Server/appsettings.json`, listed in `docs/demo-credentials.md`.

`docker compose up --build` is the container path. The image is built from that same configuration file; the compose file overrides one setting, `Server__BindAddress=0.0.0.0`, because a container bound to its own loopback cannot be reached from the host. There is one service, not two - the broker runs inside the server process, so there is no start-order problem to solve.

Containers over "install the broker yourself", because the port, the address and the twelve keys are then identical on every machine. Rejected: a separately hosted broker, which is a second thing to configure and a second place for the keys to drift.

## 14. Testing

Contract tests cover topic construction and parsing, malformed IDs, and DTO JSON round trips. Server and client tests exercise their own behavior behind the shared contract.

## 15. Traceability matrix

To be completed against the final requirements.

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
