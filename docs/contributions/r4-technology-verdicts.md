# Why we picked our tech (issue \#8)

We had already agreed on the tech before I wrote this. We’re using MQTT for the messages, Avalonia for the meter app, no proper database (just storing everything in memory) and JSON for the message format. Below I’ve written why each one made sense and what we could have used instead, as the marking states that we need to explain our choices.

For each one I’ve essentially asked, “does it do what the brief wants?” The main things the brief wants are:

- The meters log in to the server securely
- The meters send readings every 15 to 60 seconds
- The server sends bills and grid alerts back without the meter asking
- At least 12 meters connected at the same time
- Messages in JSON, XML or YAML
- Try not to use a web server or browser
- Fake the database instead of using a real one, and use proper testing tools

## 1. How the meters talk to the server: MQTT

**What we went with:** MQTT, using a library called MQTTnet. The server runs the MQTT “broker” itself, so there’s only one thing to start up.

**What else we could have used:** SignalR, gRPC, or just writing our own connection code over plain TCP.

**Why MQTT:**

- It’s practically made for loads of small devices sending little bits of data, which is exactly what smart meters are. Real smart meters actually use it.
- The server can push a bill back to a meter whenever it wants, and it can send a grid alert to every meter at once with a single message. With the others we’d have to loop through every connection ourselves.
- It already knows when a meter has dropped off and it already has logging in with a username and password, so we don’t have to build those.
- It doesn’t need a web server, which the brief asks us to avoid.

**Why not the others:**

- SignalR runs on a web server (ASP.NET), and the brief says to avoid that if we can. Also, it’s generally meant for websites.
- gRPC also needs a web server.
- Plain TCP means writing everything ourselves: reconnecting, checking who’s still connected, logging in etc. That’s a lot of extra work and a lot more things that can go wrong.

**The downside:** MQTT uses text names for its channels, so if someone spells one wrong it’ll only break when you run it. To stop that, all the channel names are made in one place, and my tests check them.

## 2. The meter app: Avalonia

**What we went with:** We decided to go with Avalonia as it is a way of making desktop apps in C#. All 12 meters show up as little panels in one window.

**What else we could have used:** WPF, or just a command line app.

**Why Avalonia:**

- It works on both Windows/Mac. Some of us are on Macs and some are on Windows, so it has to run on both.
- The marking criteria asks for something “suitable for platform-independent desktop UIs” and this fits that.
- It’s way easier to see 12 bills updating at once in a window than in a terminal.

**Why not the others:**

- **WPF** - is solid, but it only works on Windows, so the Mac people couldn’t run it.
- **Command line –** arguably the easiest option, but 12 meters printing out text would just be messy to read and of course UI is really important in this project.

**The downside:** Avalonia’s tools aren’t as polished as WPF’s. To get round that, we’ve kept all the actual logic in a separate project that doesn’t touch the screen at all, so we can test it properly without opening the app.

## 3. Storing the data: in memory (no database)

**What we went with:** we keep the meters, readings and bills in memory while the server’s running. Each meter starts with some old readings already loaded in.

**What else we could have used:** SQLite or LiteDB, which are both small databases.

**Why in memory:**

- There’s nothing to install, so it works straight away on everyone’s laptop and on GitHub.
- Tests run quite fast, and each test gets a fresh empty store, so they don’t mess each other up.

**Why not the others:**

- **SQLite** - would save the data, but it’s marked lower and it’s one more thing that has to work on Mac, Windows and GitHub.
- **LiteDB** - has the same marking problem, and none of us have really used it.

**The downside:** if the server stops, all the data’s gone. That’s fine for this project. We’ve also put the storage behind an “interface”, so if we ever wanted a real database we could swap it in without changing the rest of the code.

## 4. Message format: JSON

**What we went with:** JSON, using the one that’s built into .NET (System.Text.Json).

**What else we could have used:** XML or YAML.

**Why JSON:**

- It’s built into .NET, so we don’t need any extra libraries.
- The messages are small. That matters a bit when 12 meters are sending readings every 15 to 60 seconds.
- It’s easy to read when you’re debugging.
- It works nicely with the way we’ve written our message classes in C#.

**Why not the others:**

- **XML** - is built in too, but it’s much longer because of all the opening and closing tags, and it’s more annoying to use with our message classes.
- **YAML** - needs an extra library, and it’s fussy about spaces, which is a bad idea for messages going between programs. It’s better for config files.

**The downside:** JSON doesn’t stop someone renaming a field, which would quietly break the other side. My tests catch that by turning every message into JSON and back and checking nothing’s changed.

## Testing tools

We’re using xUnit for tests and NSubstitute for making fake versions of things. The marking asks us to “use testing and mocking frameworks”, so we needed both. xUnit is the default in .NET and starts each test fresh. NSubstitute is simple to use. “coverlet” tells us how much of the code the tests actually cover, and that runs on GitHub every time someone pushes.

## How I did this

I compared each option against what the brief and the marking criteria ask for. I researched the differences between the technologies we’d discussed as a group, and I agreed with the choices we made for the reasons above.
