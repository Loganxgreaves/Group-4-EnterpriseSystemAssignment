# Using the test harness (R4)

All of this lives in `tests/SmartMeter.Integration.Tests/Support/`. Only I edit that folder, so just message me if you need something added.

## Starting a real server in a test

```csharp
await using ServerHarness server = await ServerHarness.StartAsync();
```

It picks a free port for you (`server.Port`) and shuts the server down at the end of the test, even if the test fails. Always use `await using` with it.

`server.Sessions` tells you which meters are connected, and `await server.WaitForSessionCountAsync(2)` waits until 2 meters are connected.

If you want to see what the server receives, pass in a `RecordingHandler`:

```csharp
RecordingHandler readings = new RecordingHandler(MeterTopicKind.Reading);
await using ServerHarness server = await ServerHarness.StartAsync(new List<IInboundHandler> { readings });
```

## Test meters

The test server knows MTR-0001 to MTR-0012. `TestMeters.KeyFor("MTR-0003")` gives you that meter's key.

## Sending rubbish on purpose

`RawMqttClient` lets you send anything, like broken JSON or the wrong topic, and catch the error the server sends back:

```csharp
using RawMqttClient client = new RawMqttClient();
await client.TryConnectAsync(server.Port, "MTR-0001", TestMeters.KeyFor("MTR-0001"));
await client.ListenForErrorsAsync("MTR-0001");
await client.SendAsync("hello/world", "rubbish");
ErrorPayload error = await client.WaitForErrorAsync();
```

## A server that never answers

`SilentServer` accepts the connection but never replies. Point a meter at `silentServer.Port` to test what happens when the network goes quiet.

## If a test passes on its own but fails with the others

It's almost always a server that wasn't shut down, or two tests using the same port. Check you've used `await using` and haven't typed a port number in.
