# `scripts/` — the one-command demo

Empty until piece P5. [Issue #24](../issues/24) puts two files here:

| File | What it does |
|---|---|
| `run-demo.sh` | macOS and Linux |
| `run-demo.ps1` | Windows |

Both do the same thing: start the broker and the server, start the client with twelve simulated meters,
and leave a working demo on screen. One command, no arguments, no "have you started the broker first" —
the point is that during the video recording nobody wants to be typing four terminal commands and hoping.

They belong to R4 because they are a delivery concern rather than a feature: they only need to know *how
to launch* the system, not how it works inside.

Keep them short. If a script is doing real logic, that logic belongs in the code it is launching, where it
can be tested.
