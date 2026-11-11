# Support folder: shared test fakes

Everything in here is shared by all the client tests, so **only R4 edits this folder**. If you need a fake to do something new, ask R4 instead of changing it yourself, because a change here can break other people's tests.

| File | What it pretends to be |
|---|---|
| `FakeMeterConnection` | The real connection to the server. You can tell it to connect, fail, time out or refuse, and it keeps every reading sent to it |
| `TestTimeProvider` | The clock. Time only moves when a test calls `Advance`, so no test waits for real seconds |
| `ScriptedRandom` | `Random`. It returns the numbers the test picks, so the results are the same every run |
| `ScriptedReadingGenerator` | Makes a real `ReadingGenerator` where the test picks the gap between readings and the power used |
| `TestLogger` | A logger that keeps every message so a test can check what was logged |
| `Fixtures` | Ready-made meter ids, readings and bills |
| `Wait` | Waits a short time for something happening on another thread, and fails the test if it never happens |
