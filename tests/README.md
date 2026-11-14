# `tests/` — the test projects

Three empty test projects. **`docs/team-plan.md` §8 is the authority**; if this page and §8 disagree,
§8 wins. The `.csproj` files for these are [issue #1](../issues/1).

## What each one is for

| Project | What it proves | Support folder |
|---|---|---|
| `SmartMeter.Server.Tests/` | The billing rules are right and the server's own classes behave: validation outcomes, tariff maths, the meter actor, the grid alert path. No network, no broker. | `Support/` — R4 only |
| `SmartMeter.Client.Core.Tests/` | The client's logic works with no window and no broker: the connection state machine, retry policy, reading generation, meter runner, stale-bill recovery and panel view model. | `Support/` — R4 only |
| `SmartMeter.Integration.Tests/` | The whole journey works end to end: a real broker on a test port, a simulated meter dialling in, a reading routed, a bill pushed back. Slower, and the one that catches wiring mistakes. | every file is R4's |

## Two rules that are easy to get wrong

**1. `Support/` belongs to R4 and nobody else.**

`Support/` holds the test doubles — the fake objects that stand in for the real ones. They are shared by
many tests, so if two people edit them independently, one person's change silently breaks the other's
tests and neither of them did anything wrong. So: only R4 writes in `Support/`.

The point of a fake is that it replaces a real dependency at a seam. The set the team needs is fixed
already — do not invent a sixth without asking:

| Fake | Replaces | Lives in |
|---|---|---|
| `BillingFixtures`, `TestLogger`, `TestTimeProvider` | the clock and the log | `Server.Tests/Support/` |
| `TestBroker` | a real MQTT broker | `Server.Tests/Support/` |
| `FakeMeterConnection` | the meter's network connection | `Client.Core.Tests/Support/` |
| `ScriptedReadingGenerator` | the random reading generator | `Client.Core.Tests/Support/` |
| `ServerHarness`, `RawMqttClient`, `MqttProbe` | the whole running system, for integration tests | `Integration.Tests/Support/` |

If you need something added to a fake — a knob to make it fail, a way to control the clock — you ask R4
rather than editing it yourself. That is not bureaucracy: it is the only thing keeping four people's test
runs deterministic.

**2. The person who wrote the class writes its tests.**

Outside `Support/`, the tests for a class are the responsibility of whoever wrote the class: the author of
`BillingService.cs` writes `BillingServiceTests.cs`, and R4 reviews every one and owns the coverage number.
This is deliberate. Nobody can test someone else's class well, because only the author knows which edge
case was the awkward one.

## `TestTimeProvider` deserves a word

Billing is full of time: "how much did this meter use in the last half hour". If a test reads the real
clock, it passes on your laptop at 4pm and fails at midnight, and you will spend an evening on it. So
every test that involves time goes through a `TestTimeProvider` you control. If you find yourself writing
`DateTime.UtcNow` inside `Domain/`, that is the bug the fake exists to prevent.
