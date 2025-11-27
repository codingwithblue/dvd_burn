# DVD Runner Desktop App

Electron-based UI for the DVD Runner process management system.

## Architecture

```
Desktop App
├─ Main Process (Node)
│  ├─ IPC Router
│  ├─ Runner Client (Named Pipe JSON-RPC)
│  ├─ SQLite Database (better-sqlite3)
│  └─ System Security
│
└─ Renderer Process (React)
   ├─ Run Tab (StartProcessForm, TilesGrid, LogViewer)
   ├─ P/Invoke Lab Tab
   └─ Dark Theme UI (Tailwind)
```

## Development

```bash
# From project root
pnpm dev

# Or from this directory
pnpm dev
```

## Build

```bash
# Build main + renderer
pnpm build

# Package for distribution
pnpm package
```

## File Structure

```
apps/desktop/
├─ main/                  # Electron main process (Node/TS)
│  ├─ index.ts           # Entry point
│  ├─ preload.ts         # Context bridge
│  ├─ ipc/               # IPC handlers
│  ├─ runner/            # Runner client (Named Pipe)
│  ├─ persistence/       # SQLite + NDJSON writers
│  └─ system/            # Paths, security
│
├─ renderer/             # React UI (Vite)
│  ├─ src/
│  │  ├─ app/           # App root, routing, state
│  │  ├─ pages/         # RunTab, PinvokeTab
│  │  ├─ components/    # LogViewer, Tiles, Forms
│  │  ├─ hooks/         # useIpc, useStreamEvents
│  │  └─ theme/         # Tailwind dark theme
│  └─ index.html
│
├─ resources/            # Shipped with app
│  ├─ runner/           # C# runner exe (copied via postinstall)
│  └─ icons/
│
└─ scripts/             # Build orchestration
   ├─ dev.ts
   ├─ build.ts
   └─ postinstall.ts
```

## Key Features

- **Dark Theme**: Tailwind-based dark UI
- **Real-time Streaming**: Event batching with backpressure handling
- **SQLite FTS5**: Full-text search across logs
- **Process Tiles**: Visual tree representation with status
- **Diagnostics Lab**: P/Invoke toolkit integration
