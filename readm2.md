# DVD Runner Electron App Guide

Field guide to every tab in the desktop app, how to use them, and how to build/run the stack.

## Tabs — who/what/where/when/why/how

### Run tab
- Who: Operators needing ad-hoc process control or log capture.
- What: Launch any Windows executable with ConPTY or pipe capture, watch active runs, stream logs.
- Where: Starts processes via the C# runner (named pipe RPC); logs flow into the SQLite/NDJSON pipeline and render in the right-hand log viewer.
- When: Use for quick experiments, custom commands, or verifying the runner plumbing.
- Why: Provides a generic process harness so you can manage anything, not just DVD tooling.
- How: Fill Executable/Arguments/Working Directory, choose mode (auto/conpty/pipes), hit Start Process; select a tile to see live logs.

### DVD Drives tab
- Who: Anyone monitoring physical optical drives before ripping.
- What: Shows current drives, media presence, health flags (PIO mode, speed estimates), and lets you eject.
- Where: Inventory comes from the runner via `dvdRefreshInventory` and live `onDvdInventoryUpdate` events.
- When: Before or during ripping to confirm the right disc is mounted and drive health is good.
- Why: Prevents bad rips by catching slow/PIO drives and empty trays early.
- How: Open tab, hit Refresh to rescan; review badges and warnings; click Eject on a populated drive if needed.

### MakeMKV tab
- Who: Operators automating DVD-to-MKV rips.
- What: Discovers MakeMKV disc index, starts `makemkvcon` with proper args, tracks duplicate discs, and streams rip progress/logs.
- Where: Uses runner `startProcess` for MakeMKV, stores drive-to-run mapping to enable ejects; duplicate and auto-rip events are delivered from the main process.
- When: Whenever you need to rip a disc to a destination folder, or re-rip detected duplicates with an incremented suffix.
- Why: Wraps the fragile CLI flow with guardrails (ready drive detection, duplicate prompts, diagnostic warnings).
- How: Select a ready drive, set destination and minimum title length, click Start Rip; monitor Active Rips tiles and Logs; accept or ignore duplicate prompts when shown.

### P/Invoke Lab tab
- Who: Developers diagnosing Windows processes (inspection, children, dumps).
- What: Calls runner diagnostics (`proc.inspect`, `proc.children`, `proc.dump`) against a target PID and shows structured results.
- Where: Functions reach into the C# interop layer (kernel32/user32/dbghelp) via named pipe RPC.
- When: Use during incident response or development to grab process state without leaving the app.
- Why: Centralizes low-level diagnostics alongside the rest of the tooling.
- How: Enter or browse for a PID, then choose Inspect, List Children, or Create Dump; results render in JSON for quick review.

## Tech stack (high level)
- Electron main: TypeScript/Node 18, IPC router, better-sqlite3 persistence, named pipe client to the runner, packaged via electron-builder.
- Renderer: React 18 + Vite + Tailwind, Zustand stores, tabs/pages under `apps/desktop/renderer/src/pages`.
- Native runner: .NET 8 (self-contained, single-file) using ConPTY, Job Objects, ETW hooks, and P/Invoke (kernel32/user32/psapi/dbghelp) for diagnostics.
- Shared types: `packages/shared` for IPC contracts and DVD models.
- Resources: `apps/desktop/resources/runner/Runner.Service.exe` is copied in postinstall so Electron can spawn it.

## Build and run
Prereqs (Windows 10/11 x64): Node 18+, pnpm 8+, .NET 8 SDK, VS 2022 Build Tools (C++ for better-sqlite3), MakeMKV installed if you plan to rip discs.

1) Install deps (on an NTFS volume; pnpm needs junctions/symlinks): `pnpm install`
2) Configure: copy `configs/settings.sample.json` to `configs/settings.json` and set `paths.baseRipFolder`, `tools.makemkvcon` (full path to makemkvcon64.exe), and optionally `paths.lastMakemkvDestination`.
3) Build runner: `pnpm build:native` (publishes self-contained exe under `native/runner/src/Runner.Service/bin/Release/.../publish/`)
4) Copy runner into Electron (if postinstall did not run): `cd apps/desktop && pnpm postinstall`
5) Dev run: from repo root `pnpm dev` (starts Vite + Electron with hot reload)
6) Production build: `pnpm build:all`; package Windows installer: `pnpm package` (output in `apps/desktop/build/`)

## Windows DLL/runtime dependencies
- Runtime: Runner is published self-contained, so no separate .NET runtime is required at run time; .NET 8 SDK is required only to build.
- Native modules: better-sqlite3 needs the MSVC toolchain to build; the packaged app ships the compiled binary.
- System DLLs: Diagnostics rely on built-in Windows libraries (kernel32.dll, user32.dll, psapi.dll, dbghelp.dll); no extra downloads needed on supported Windows versions.
- External tools: MakeMKV CLI (`makemkvcon64.exe`) must be installed and its path set in `configs/settings.json` for the MakeMKV tab to operate.
