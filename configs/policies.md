# Security Policies

## Execution Policy

### Allowed

- Launch any executable via user-initiated action in UI
- Pass arguments as array (no shell quoting vulnerabilities)
- Set working directory (validated against path traversal)
- Set environment variables (sensitive keys masked in logs)

### Restricted

- No automatic/background process launches
- No credential harvesting (SSH keys, cookies, wallets)
- No bulk scanning of sensitive files
- Sensitive env vars (PASSWORD, SECRET, TOKEN, etc.) are redacted in logs

## Diagnostics Actions

### User-Level (No Elevation)

- `proc.inspect` - Read process times, memory info
- `proc.children` - Enumerate child processes
- `proc.dump` (MiniDumpNormal) - Create mini dump
- `hang.check` - Check if window is hung
- `perf.sample` - CPU/memory snapshot

### Admin-Level (Requires Elevation)

- `proc.dump` (MiniDumpWithFullMemory) - Full memory dump
- Service control operations
- SMART disk queries

## Data Retention

- Process logs stored in `%AppData%\DvdRunner\logs\runs\`
- Last 100 runs kept by default (configurable)
- Logs rotated at 100 MB (configurable)
- SQLite database auto-vacuums on close

## Elevation

- Runner starts **user-level** by default
- Admin actions trigger UAC prompt via `ShellExecuteEx(runas)`
- No persistent elevation

## Log Masking

Automatically redacted in logs:

- Environment variables containing: PASSWORD, SECRET, TOKEN, KEY, API_KEY
- Replaced with `[REDACTED]` in NDJSON logs

## Network Policy

- **No network access** required or used by runner
- All communication via local Named Pipes
- No telemetry, no external connections
