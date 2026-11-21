# Project scope

- Project Wild 2 is a C# game consumer of `RakuenSoftware/wol-engine`, whose binary release is vendored at `addons/wol_engine` (`tools/vendor_engine.py`, recorded in `VENDOR.json`). Runtime code is C# on Godot 4.7.2 .NET; no GDScript. Reusable engine behaviour belongs in wol-engine with one owner; game rules, content adapters and scenes belong here.
- Extracted game rules belong in `gameplay/Wild2.Gameplay.csproj`, an ordinary .NET library with no Godot or backend references; it may reference the plain .NET `WolEngine.Core` contracts. Retail catalog and installation rules live there; the catalog is an embedded .NET resource.
- Only players with their own US Wild Arms 2 discs (both discs) can play. There is one installation: both discs' files, verified against the retail digests and kept byte for byte (`disc1/`, `disc2/`, with `install.json` recording where each starts on its disc). It is never converted. The game decodes what it needs at runtime; what is slow to decode may be kept in `cache/`, which can always be made again.
- Every behaviour is implemented exactly once: one decoder per disc format, one handler per script opcode, one owner for each piece of logic. Never commit, ship, download or bundle anything from the discs, and never add fallback content that lets the game run without verified discs.
- This is not a decompilation project. Community format notes are reference material only: do not copy their code, tooling, data, tables or text. Write independent implementations.
- Roadmap order: disc verification and install (both discs), the title (logos, opening movie, title menu plus a Settings item), the opening scene after New Game, then gameplay after it. Verify each step before starting the next.
- Do not add helper, utility or wrapper layers; put behaviour in its owning type.
- Logic checks run headless. Rendering and UI checks run on an isolated display (`gamescope --backend headless …`), never on the user's desktop.
- Disc images, installations, captures and run output stay local and ignored.
- License: AGPL-3.0-only. New files carry `SPDX-License-Identifier: AGPL-3.0-only`.
