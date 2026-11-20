# `src/` — the code

These folders are empty on purpose. They are the shape the code will take, created ahead of time so
nobody has to guess where a file goes.

**`docs/team-plan.md` §8 is the authority.** If this page and §8 ever disagree, §8 wins.

The `.sln` that ties the projects together, the `.csproj` files, `Directory.Build.props`, `global.json`
and `docs/architecture.md` are **not** here — they are [issue #1](../issues/1). This page is only the
map.

## The four projects

| Project | What goes in it | Owner |
|---|---|---|
| `SmartMeter.Contracts/` | The vocabulary the other projects agree on: topic names (`MeterTopics.cs`), the JSON shape of every message (`MeterJson.cs`, `Messages/`), error codes (`ErrorCodes.cs`). **References nothing at all.** | **R1** — frozen after piece P1, then change only by a seam-change issue |
| `SmartMeter.Server/` | The headless server. `Domain/` and `Storage/` are R1; `Transport/`, `Messaging/`, `Security/`, `Alerts/` and the composition root are R2. | R1 / R2 |
| `SmartMeter.Client.Core/` | Everything the client does that is *not* a window: transport, generation, resilience, runtime, view models, threading. | **R3** |
| `SmartMeter.Client/` | The Avalonia app itself: composition, startup, views, `App.axaml`, `Program.cs`, `appsettings.json`. | **R3** |

## The folders inside them

| Folder | First thing that lands there | Issue |
|---|---|---|
| `Contracts/Messages/` | one class per message the meters and the server exchange | #5 |
| `Contracts/Configuration/` | `PathResolver.cs` — finds files whether running from `dotnet run` or a container | #5 |
| `Server/Domain/` | the billing rules: validation, tariff plans, `BillingService` | #13, #20 |
| `Server/Storage/` | the repository interfaces (**seam 2**) and the in-memory implementation | #9, #17 |
| `Server/Configuration/` | `ServerOptions` | #9 |
| `Server/Transport/` | the MQTT broker host and the session tracker | #10 |
| `Server/Messaging/` | the topic router and one handler per message type | #14, #18 |
| `Server/Security/` | API-key hashing and authentication | #6 |
| `Server/Alerts/` | the grid monitor that spots a cluster of meters going dark | #26 |
| `Server/` (root) | `Program.cs` and `ServerComposition.cs` — the composition root | #10 |
| `Client.Core/Transport/` | the MQTT connection the simulated meter uses | #11 |
| `Client.Core/Generation/` | The reading draft and simulated reading generator | #15 |
| `Client.Core/Resilience/` | `RetryPolicy`, the connection state machine | #7 |
| `Client.Core/Runtime/` | `MeterRunner`, its factory and interface, and the connection lifecycle | #15, #23 |
| `Client.Core/ViewModels/` | The meter panel, dashboard and alert-feed models | #19 |
| `Client.Core/Configuration/` | where the client reads its broker address from | #19 |
| `Client.Core/Threading/` | the abstraction that lets view models be tested with no UI thread | #23 |
| `Client/Composition/` | `ClientHost` — creates one MQTT connection and runner per meter | #23 |
| `Client/Startup/` | the boot sequence and `--meters` / broker command-line options | #23 |
| `Client/Threading/` | the Avalonia implementation of `Client.Core/Threading/` | #23 |
| `Client/Views/` | `MainWindow` and the reusable meter bill panel | #19, #23 |

## The one rule

Dependencies point **inwards at `Contracts` and never back out**.

```text
SmartMeter.Contracts    referenced by everything, references nothing

SmartMeter.Server       -> Contracts
SmartMeter.Client.Core  -> Contracts
SmartMeter.Client       -> Contracts, Client.Core
```

Why it matters: `SmartMeter.Client.Core` must **not** reference `SmartMeter.Server`, and the server must
not reference the client. If those arrows are respected, R3 can build and test the whole client while the
server is still half-written, because the only thing they have to agree on is `Contracts`. The moment one
of them references the other, the four streams collapse back into one queue and everything has to be
finished in order.

The compiler enforces this for free — if the server project is not in the client's reference list, the
client physically cannot call it. That is why the folder layout *is* the architecture, and why it is worth
getting right in week one.

Run the client with `dotnet run --project src/SmartMeter.Client`. Broker settings and the 12 public demo
meter keys are in `src/SmartMeter.Client/appsettings.json`; replace these demo keys for any non-demo use.
`--broker-host`, `--broker-port` and `--api-key` can override the configured defaults. Per-meter
`SMARTMETER_API_KEY_MTR_0001` through `SMARTMETER_API_KEY_MTR_0012` environment variables take precedence
over both the shared `--api-key` and the configured demo keys.
