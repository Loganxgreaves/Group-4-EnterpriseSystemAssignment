# R2 — server edge and operations (Logan)

What I owned, what I decided, and what I would do differently. Written from my own commits, and lifted into
`architecture.md` §10–§15 where it belongs there rather than here.

## Scope

`Server/Transport/`, `Server/Messaging/`, `Server/Security/`, `Server/Alerts/`, `Server/ServerComposition.cs`,
`Server/Program.cs`, `Server/Configuration/`, `src/SmartMeter.Server/Dockerfile` and `compose.yaml`.

Also mine, earlier: the frozen wire on 16 October (`9f19e21` — topic grammar, JSON profile, error codes,
DTO shapes). R1 restructured those files on 30 October and added the protocol documentation and the
round-trip tests; the grammar and the shapes are from the first commit.

## Decisions I made, and the alternative that lost

| Decision | Alternative rejected | Why |
|---|---|---|
| Broker embedded in the server process (MQTTnet) | Install Mosquitto / EMQX separately | One process to start, one configuration file, one place the twelve keys live. A separate broker is a second thing to configure and a second place for keys to drift. Cost: the broker dies with the server, no clustering, no retained messages across a restart — stated in §11 and §15 |
| Refuse bad credentials during CONNECT | Accept, then reject on first publish | A refused meter never gets a session, so there is nothing to clean up and nothing to leak. The client can also tell "refused" from "unreachable" and stop retrying instead of hammering |
| PBKDF2 + per-meter salt + `FixedTimeEquals` | Plaintext keys, single SHA-256, symmetric encryption, bcrypt/Argon2id | Config stores a hash, so a leaked file is not a working credential; a slow KDF makes a guess expensive; the constant-time compare closes the timing channel. Argon2id is stronger and would be the upgrade; PBKDF2 is in the BCL with no dependency |
| Client id must equal username | Independent username | The router authorises a publish by comparing the topic's meter id with the client id. Binding the credential to the id at CONNECT is what makes that check trustworthy |
| `ProcessPublish = false` and route ourselves | Let the broker forward and subscribe server-side | The broker is a transport; policy belongs in one place. It also stops a meter's message being re-delivered by the broker to other subscribers |
| Router refuses cross-meter publishes | Rely on topics being unguessable | A topic is a string. Without the check, any authenticated meter can write into any other meter's topic |
| Retain bills, do not retain errors or alerts | Retain everything | A bill is state and a reconnecting meter wants it immediately. An error or an alert is an event; retaining it makes a stale event look new |
| Rotation of three alerts on a 20-second timer | No alert path at all | It exercises the broadcast requirement end to end: one publish, twelve recipients, none of whom asked. The *detection* is the gap, named in §15 |
| Containers over "install the broker yourself" | Docker Compose of a separate broker + server | The port, address and keys are then identical on every machine. One service, because the broker is in-process |
| Fail the whole host on bad configuration | Start anyway and fail per message | A truncated salt makes every key fail, which looks like a wrong password. `ServerConfiguration.Load` validates address, port, meter ids, tariff plans, salt (16 bytes), hash (32 bytes) and duplicate ids before the broker binds |

## Things I would do differently

1. **`TopicRouter` is not transactional with the store.** Read, validate, write are three locked calls
   (§11). A per-meter actor would make it one. It cannot bite today because a meter sends one reading at a
   time, but it is an assumption rather than an invariant.
2. **The client never subscribes to its own error topic**, so `ErrorPayload` is proved only by integration
   tests with a raw client. A rejected reading is invisible in the dashboard.
3. **`/status` has no frozen payload** and `MeterStatusHandler` logs the payload as text. Reserved and
   half-built, which §10 admits.
4. **Alerts have no source.** `GridAlertPublisher` exists; the monitor that would raise a real alert does
   not.
5. **No container healthcheck**, and no container job in CI — the image is built and run by hand.

## Evidence

Twelve commits from 9 October to 28 November, last on `feat/p6-r2-grid-alerts`. My own test classes hold
77 cases; the suite is 243. `dotnet build` and `dotnet test` pass from a fresh clone on 2 December 2026.
