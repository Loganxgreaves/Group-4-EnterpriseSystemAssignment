# How to use the integration test harness

Owner: R4. Everything described here is in `tests/SmartMeter.Integration.Tests/Support/`. Only R4 edits that folder, so if you need something added, ask R4.

## Start a real server in a test

```csharp
await using ServerHarness server = await ServerHarness.StartAsync();
```

- The server starts on a **free port**, so no test ever hard-codes a port and tests can run side by side.
- `await using` means the server is **always stopped**, even if the test fails. Never create one without it.
- `server.Port` is the port to connect to. `server.Sessions` shows which meters are connected.
- `await server.WaitForSessionCountAsync(n)` waits until exactly `n` meters are connected.

To check what the server passes on, give it a `RecordingHandler`:

```csharp
RecordingHandler readings = new RecordingHandler(MeterTopicKind.Reading);
await using ServerHarness server = await ServerHarness.StartAsync(new List<IInboundHandler> { readings });
// ...send something...
await readings.WaitForMessagesAsync(1);
```

## Test meters

The test server knows twelve meters, `MTR-0001` to `MTR-0012`. Use `TestMeters.KeyFor("MTR-0003")` to get a meter's key, and `TestMeters.AllIds()` for the full list.

## Send things a real meter never would

`RawMqttClient` is a plain MQTT connection with no meter rules on top:

```csharp
using RawMqttClient client = new RawMqttClient();
await client.TryConnectAsync(server.Port, "MTR-0001", TestMeters.KeyFor("MTR-0001"));
await client.ListenForErrorsAsync("MTR-0001");
await client.SendAsync("hello/world", "rubbish");
ErrorPayload error = await client.WaitForErrorAsync();
```

## Test a network that goes quiet

`SilentServer` accepts connections but never replies. Point a meter at `silentServer.Port` to check it times out and treats it as something worth retrying.

## Other helpers

- `PortFinder.GetFreePort()` gives a port nobody is using.
- `Wait.UntilAsync(condition, description)` waits up to 5 seconds for something to become true, then fails the test with the description.

## If a test passes alone but fails with the others

It is nearly always a leftover server or two tests sharing a port. Check the test uses `await using` and never a fixed port number.
