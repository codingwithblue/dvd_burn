# DVD Runner - Setup Guide

Complete setup instructions for the DVD Runner process management system.

## Prerequisites

### Required

- **Windows 10/11** (x64)
- **Node.js 18+** ([Download](https://nodejs.org/))
- **pnpm 8+** (Install: `npm install -g pnpm`)
- **.NET 8 SDK** ([Download](https://dotnet.microsoft.com/download/dotnet/8.0))
- **Visual Studio 2022** or **Build Tools** (for C++ compiler needed by better-sqlite3)

### Optional

- **Git** for version control
- **VS Code** for development

## Installation

### 1. Clone and Install Dependencies

```bash
# Clone repository
git clone <your-repo-url>
cd dvd-runner

# Install all dependencies
pnpm install
```

### 2. Build Native Runner

```bash
# Build C# runner service (Release mode, single-file)
pnpm build:native

# Or use PowerShell script directly
pwsh scripts/build-native.ps1
```

This will:
- Restore NuGet packages
- Compile Runner.Service project
- Publish as single-file executable
- Output to `native/runner/src/Runner.Service/bin/Release/net8.0-windows/win-x64/publish/`

### 3. Copy Runner to Resources

The postinstall script automatically copies the runner, but you can run it manually:

```bash
cd apps/desktop
pnpm postinstall
```

### 4. Verify Setup

Check that the runner was copied:

```bash
ls apps/desktop/resources/runner/Runner.Service.exe
```

## Running in Development

### Option 1: Use Dev Script (Recommended)

```bash
# From project root
pnpm dev

# Or
pwsh scripts/dev.ps1
```

This will:
1. Build main process (TypeScript → JavaScript)
2. Start Vite dev server (port 5173)
3. Launch Electron with hot reload

### Option 2: Manual Steps

```bash
# Terminal 1: Start Vite dev server
cd apps/desktop
pnpm vite

# Terminal 2: Build main process and start Electron
pnpm build:main
electron .
```

## Building for Production

### Full Build

```bash
# Build everything (C# + TypeScript + React)
pnpm build:all

# Or
pwsh scripts/build-all.ps1
```

### Package for Distribution

```bash
# Create Windows installer
pnpm package

# Or
pwsh scripts/pack-win.ps1
```

Output: `apps/desktop/build/`

## Project Structure

```
dvd-runner/
├─ apps/
│  └─ desktop/              # Electron app
│     ├─ main/              # Main process (Node/TS)
│     ├─ renderer/          # React UI
│     └─ resources/runner/  # C# runner exe
│
├─ packages/
│  └─ shared/               # Shared TypeScript types
│
├─ native/
│  └─ runner/               # C# .NET 8 service
│     ├─ src/Runner.Service/
│     └─ src/Runner.Tests/
│
└─ scripts/                 # Build automation
   ├─ build-native.ps1
   ├─ build-all.ps1
   ├─ pack-win.ps1
   └─ dev.ps1
```

## Troubleshooting

### Runner not found

If you see "Runner not found" errors:

1. Ensure .NET 8 SDK is installed: `dotnet --version`
2. Build runner: `pnpm build:native`
3. Run postinstall: `cd apps/desktop && pnpm postinstall`

### better-sqlite3 compilation errors

Install Visual Studio Build Tools with C++ compiler:

```bash
# Using winget
winget install Microsoft.VisualStudio.2022.BuildTools

# Or download from:
# https://visualstudio.microsoft.com/downloads/#build-tools-for-visual-studio-2022
```

Select "Desktop development with C++" workload.

### Named pipe connection fails

Ensure no firewall is blocking local pipes. The app uses:
- `\\.\pipe\DvdrRunnerCtl` (control)
- `\\.\pipe\DvdrRunnerStream` (events)

### Port 5173 already in use

Change Vite port in `apps/desktop/vite.config.ts`:

```ts
server: {
  port: 5174, // Change this
}
```

## Next Steps

- Read [README.md](README.md) for architecture overview
- See [apps/desktop/README.md](apps/desktop/README.md) for app details
- Check [native/runner/README.md](native/runner/README.md) for C# service docs
- Explore the P/Invoke Lab for process diagnostics

## Support

For issues and questions:
- Check GitHub Issues
- Review logs: `%AppData%\DvdRunner\logs\`
