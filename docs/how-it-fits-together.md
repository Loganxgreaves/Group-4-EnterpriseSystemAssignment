# How it all fits together

You already write `if`, `while` and classes. This document is about the step after that: how separate
pieces of code combine into a program large enough that four people can build it at once without
constantly breaking each other.

That step is not a bigger version of writing a function. It is a different skill, and almost nobody is
taught it directly. If the plan's terms - *seam*, *interface*, *handler*, *composition* - have felt like
words you could repeat but not quite use, this is the page to fix that.

Read this once properly. Every issue on the board assumes it.

---

## 1. What the system actually does

Ignore the code entirely for a moment. The whole product is this:

```
   a meter                the server                the client
   (pretend or real)      (prices things)           (a window)
        |                       |                        |
        |  1. "here is a reading"                        |
        +---------------------->|                        |
                                |  2. works out the      |
                                |     price              |
                                |                        |
                                |  3. "here is your bill"|
                                +----------------------->|
                                |                        |
                                |                 4. shows it
```

A reading goes in, a number comes out, a person looks at it. Everything else in the project exists to
support one of those four steps.

**Twelve of these run at once**, each with its own connection, all in one window. That is the brief's
headline requirement and it explains most of the awkward constraints: the retries have to be staggered,
the messages have to carry a meter id, the bills have to be per-meter.

---

## 2. Why there are four parts and not one

The naive version of this program is one big file. It would work. It would also be impossible for four
people to edit at once, impossible to test without a live server, and impossible for the assessor to
award architecture marks to.

So the code is split into four parts:

| Part | What it knows about | What it must never know about |
|---|---|---|
| **Contracts** | the shape of messages | anything that runs |
| **Server** | pricing, storage, connections | what the screen looks like |
| **Client** | screens, connection state | how storage works |
| **Tests** | all three, from the outside | nothing - it is allowed everything |

The rule that makes this work is a single sentence:

> **Dependencies point inward, and the Contracts folder is the only thing everyone shares.**

Or in plain terms: the *server* is allowed to use the *contracts*; the *contracts* are not allowed to use
the server. If you ever find yourself editing a file in `Contracts/` because of something the server
needs, stop - you have found a design problem worth raising, not a file to edit.

### Why this is worth real marks

The **Architecture and patterns** row is 20 of 100. It is not awarded for having four folders. It is
awarded for being able to explain *why* the boundary is where it is, and for naming the pattern. "The
contracts have no dependencies, so the client and server can be tested without each other" is that
explanation, and it is what the ADRs are for.

---

## 3. What a "seam" is

A **seam** is a boundary in the code where you can swap one thing for another without touching anything
else. That is the whole idea. The word is borrowed from sewing: a seam is where two pieces join, and it is
also where you can unpick without cutting the fabric.

This project has exactly four, and each one exists to solve a specific problem:

| Seam | The boundary | The problem it solves |
|---|---|---|
| **1. Contracts** | the shape of every message | four people inventing four formats |
| **2. Storage interfaces** | what you can ask storage to do | the database not being decided yet |
| **3. The meter connection** | how the client talks to a meter | needing a real meter to build a screen |
| **4. Test fakes** | stand-ins for real components | needing a server running to run a test |

Notice that seams 2, 3 and 4 are all the same trick applied three times: **put a boundary where the
uncertainty is, then build against one side of it.** You do not need the database to write the code that
saves things - you need the *list of promises* about saving.

The single most useful habit from this whole document: when you are blocked waiting for someone else's
work, do not wait. Ask what the *boundary* is, write your side of it, and let theirs catch up.

### An interface is a promise, not an implementation

```csharp
// The runner can connect, send readings, and receive bills without knowing
// whether this is the real MQTT transport or a predictable test/demo fake.
public interface IMeterConnection
{
    event Action<BillPayload>? BillReceived;
    Task ConnectAsync(CancellationToken cancellationToken = default);
    Task DisconnectAsync(CancellationToken cancellationToken = default);
    Task SendReadingAsync(MeterReadingDraft reading, CancellationToken cancellationToken = default);
}
```

```csharp
// This is the real one. It talks to the network.
public class MeterMqttConnection : IMeterConnection { ... }

// This is the fake. It answers instantly and never fails.
public class FakeMeterConnection : IMeterConnection { ... }
```

The client's main loop is written against `IMeterConnection`. It cannot tell which one it is holding, and
that is the point: it means the client can be tested with no network, and a real MQTT connection can be
swapped for a predictable fake without editing the loop.

If that felt like an obvious restatement rather than a revelation, you already understand it. If it felt
like a trick, look again at the two classes - neither of them references the other, and the loop
references neither.

---

## 4. The journey of one reading

This is the bit that is genuinely hard to see from any single file. Follow one reading from end to end.

**Step 1 - the meter decides to send.**
`ReadingGenerator` produces a number. It has been told to produce something in a plausible range, on a
timer, with the meter's total only ever going up.

**Step 2 - the client sends it.**
`MeterRunner` is the loop. It asks its `IMeterConnection` to send the reading. The connection turns the
object into text using the shared JSON settings from `MeterJson` and publishes it to a topic name from
`MeterTopics`. *The loop never sees the text; it hands over an object and trusts the contract.*

**Step 3 - the relay moves it.**
The broker receives it. It knows nothing about meters or bills - it just matches the topic name to
whoever subscribed. This is why the topic names have to be exactly right: a typo is not an error, it is
silence.

**Step 4 - the server receives it.**
`TopicRouter` looks at the topic name and decides which `IInboundHandler` should deal with it. For a
reading, that is `MeterReadingHandler`. *The router does not price anything; it only routes.* Learning to
keep those two jobs separate is most of what "separation of concerns" means in practice.

**Step 5 - the reading is checked.**
`MeterReadingValidator` decides whether the reading is believable. If not, it does not throw an exception
- it returns an outcome saying which rule failed. The plan is deliberate about this: an outcome is
data that can be logged, shown and tested; an exception is a crash.

**Step 6 - it is stored.**
`MeterReadingHandler` asks the repository interface to save it. It does not know or care that the
implementation is currently a dictionary in memory. *This is Seam 2 doing its job.*

**Step 7 - it is priced.**
`BillingService` applies the tariff: each unit at the rate for its band, plus the daily standing charge,
plus VAT. Pure arithmetic, no network, no database - which is why it can be tested exhaustively and why
that work was scheduled while other people were busy.

**Step 8 - the bill is pushed.**
The server publishes the new bill to the meter's bill topic. It does **not** wait to be asked, and it does
not wait for the client to acknowledge. A client that is offline will collect the latest bill when it
reconnects.

**Step 9 - the client is interrupted or is not.**
If the client is connected, it receives the bill and the screen updates. If it is not connected, the bill
is retained by the broker and collected on reconnect. Meanwhile the client's own state machine has moved
to *disconnected* and the last bill stays on screen **marked out of date** - it is not cleared, because a
slightly stale number is more useful than a blank panel.

**Step 10 - a person looks at it.**
`MeterPanelViewModel` holds the values; `MeterPanelView` draws them. The view has no idea where the numbers
came from. Twelve panels means twelve of these, each with its own connection.

### What to notice

Every step above hands work to the *next* component and then forgets about it. No step reaches back and
does another step's job. That is not tidiness for its own sake - it is what makes it possible for one
person to work on pricing (step 7) while another works on the screen (step 10) and never once need the
other's code to compile.

**When you are lost in this project, ask which of the ten steps you are on.** It is surprising how often
that is the whole answer.

---

## 5. The words this project uses, in plain terms

You will meet these on the board, in the plan and in code review. None of them are as complicated as they
sound, and most of them are one idea wearing different hats.

| Word | What it actually means |
|---|---|
| **Interface** | A list of promises with no code. "Anything claiming to be this must be able to do these things." |
| **Implementation** | The class that actually keeps those promises. |
| **Seam** | A boundary where you can swap one implementation for another without touching anything else. |
| **Contract** | The agreed shape of a message, or the promise an interface makes. Frozen contracts stop arguments. |
| **DTO** | Data Transfer Object - a plain object that carries values between parts. No behaviour, just fields. |
| **Handler** | A function that decides what to do with one kind of incoming message. One handler per message type. |
| **Repository** | Code that saves and loads things. Named after the idea that it is the store room, not the thing stored. |
| **Fake** | A stand-in used in tests that behaves predictably instead of realistically. |
| **Composition** | The place where you assemble the parts. One file that says "use the real connection with the real store". |
| **Dependency injection** | A fancy name for "pass the parts in rather than building them inside". It is what lets tests swap in fakes. |
| **Layer** | A level of the program that may only talk to levels below it. Here: client and server both sit above contracts. |
| **Coupling** | How much one part has to know about another. Less is better, and interfaces are how you get less. |
| **ADR** | Architecture Decision Record - a short note saying what you decided, and **what you rejected**. |
| **CI** | The automatic checker that builds and tests the project every time someone uploads code. |

Two of these are worth extra attention because they carry marks.

**Composition** is the file you will be tempted to skip. It is the only place in the project allowed to
know about every concrete class, and because of that it is also the place that makes the rest of the code
testable. If you are ever unsure where a new part should be created, it goes here.

**ADR** is the lowest-effort marks in the project. One paragraph: the decision, the alternative you
rejected, and why. The rejected alternative is the part that shows you thought about it.

---

## 6. Where everything lives

You will spend a lot of time looking for files. This is the map.

| Folder | Holds | Talks to |
|---|---|---|
| `src/SmartMeter.Contracts/` | message shapes, topic names, error codes | nobody - it has no dependencies |
| `src/SmartMeter.Server/` | pricing, storage, connections, handlers | contracts |
| `src/SmartMeter.Client/` | screens, connection state, the main loop | contracts |
| `tests/` | tests, plus the shared fakes in `Support/` | all three |

Two rules about these folders are worth memorising, because breaking either one is what causes a
four-person project to collapse into a fight:

1. **`Contracts/` depends on nothing.** If you need it to depend on something, that is a design problem
   to raise rather than a reference to add.
2. **`tests/*/Support/` has exactly one author at a time.** Those fakes are used by everyone, so a change
   there breaks three other people at once. It is one of the four seams for that reason.

---

## 7. How to make a change without breaking three other people

This is the loop the whole project runs on. It is the same every single time.

1. **Work out which of the ten steps you are changing.** If you cannot place it, you probably have the
   wrong file open.
2. **Find the seam that protects it.** Changing what the screen shows? You should be behind Seam 3, so you
   never need a live server. Changing pricing? That is pure arithmetic, so you need nothing at all.
3. **Write the test first if the rule is written down anywhere.** Pricing rules and validation rules are
   written in the brief and in `architecture.md` - so the expected answer already exists, and writing the
   test first is both easier and worth marks.
4. **Make the change behind the seam.** If you find yourself editing a file you do not own, stop and say
   so rather than editing it. That is what the seam rules are for.
5. **Run the tests locally, then let CI confirm.** `dotnet test` before you push, because CI takes minutes
   and will tell you the same thing.
6. **Open a pull request and let one other person look at it.** A five-minute look catches most of what
   goes wrong.

### The question that solves most problems

When you are stuck, it is nearly always one of these four, and they have different answers:

| If you are stuck because... | The answer is... |
|---|---|
| you do not know what to build | read the ten steps and find your place in the flow |
| you are waiting for someone else's code | find the seam, write your side against the interface |
| the build is broken | run `dotnet build` and read the *first* error, not the last |
| the test fails and the code looks right | check the topic names character by character, then ask |

### One honest warning

Four people writing code against interfaces will, at least once, discover that the interface they agreed
does not quite do what one of them needed. That is normal and it is not a sign the plan failed.

What matters is what you do next. **Do not quietly edit the frozen file** - that is how four people end
up with code that no longer compiles together three weeks before the deadline. Raise a seam-change issue,
say what you need and why, and change it in the open so everyone sees it happen.
