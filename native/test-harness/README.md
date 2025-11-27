# ProcessHarness.exe - DVD Runner Test Suite

Comprehensive test executable for validating process spawning, tracking, and output capture across various Windows process creation patterns.

## Quick Start

### Standard Test Run (Original 8 Tests)
```bash
ProcessHarness.exe
```
Runs all 8 original tests sequentially.

### Extended Scenario Mode (New 10 Scenarios)

**Run all scenarios sequentially:**
```bash
ProcessHarness.exe --scenario all
```

**Run individual scenario:**
```bash
ProcessHarness.exe --scenario <name>
```

### Run All Scenarios (PowerShell)
```powershell
.\run-all-scenarios.ps1           # Run all scenarios on both x64 and x86
.\run-all-scenarios.ps1 -x64Only  # Run only x64 scenarios
.\run-all-scenarios.ps1 -SingleScenario spinner  # Run specific scenario
```

---

## Original Test Scenarios (Baseline)

### TEST 1: Simple Synchronous Process
**Type**: `native` - Direct executable spawn
**Method**: .NET `Process.Start()` with `UseShellExecute = false`
**Spawns**: `git.exe --version`
**Tests**: Basic process creation without shell involvement
**ETW Tree**: `ProcessHarness.exe → git.exe`

---

### TEST 2: Multiple Concurrent Children
**Type**: `shell` - Parallel shell processes
**Method**: 3 parallel tasks each spawning cmd.exe
**Spawns**: 3x `cmd.exe /c echo Child-{N}`
**Tests**: Simultaneous child process tracking
**ETW Tree**:
```
ProcessHarness.exe
  ├─ cmd.exe (Child-0)
  ├─ cmd.exe (Child-1)
  └─ cmd.exe (Child-2)
```

---

### TEST 3: Nested Process Tree
**Type**: `recursive` - Multi-level hierarchy
**Method**: ProcessHarness spawns itself with `--child` flag
**Spawns**: `ProcessHarness.exe --child nested-child`
**Tests**: 3-level deep process tree (grandchild tracking)
**ETW Tree**:
```
ProcessHarness.exe (root, PID 25168)
  └─ ProcessHarness.exe (child, PID 14312)
       └─ cmd.exe (grandchild)
```

---

### TEST 4: Output Streams
**Type**: `shell` - Multi-stream process
**Method**: cmd.exe with stderr redirection
**Spawns**: `cmd.exe /c echo STDOUT && echo STDERR 1>&2`
**Tests**: Capturing both stdout and stderr separately
**ETW Tree**: `ProcessHarness.exe → cmd.exe`

---

### TEST 5: Long-Running Process
**Type**: `shell` - Streaming output
**Method**: cmd.exe with loop (5 ticks, 1 second each)
**Spawns**: `cmd.exe /c for /L %i in (1,1,5) do @echo Tick %i`
**Tests**: Real-time log streaming and process duration tracking
**ETW Tree**: `ProcessHarness.exe → cmd.exe`

---

### TEST 6: Shell-Invoked Process
**Type**: `shell` + `vcs` - Wrapped execution
**Method**: cmd.exe as intermediary to launch another process
**Spawns**: `cmd.exe /c git.exe --version`
**Tests**: Tracking processes launched through cmd.exe
**ETW Tree**: `ProcessHarness.exe → cmd.exe → git.exe`

---

### TEST 7: Start Command (Detached)
**Type**: `shell` - Orphaned process
**Method**: Windows `start` command with `/wait`
**Spawns**: `cmd.exe /c start /wait cmd.exe ...`
**Tests**: Tracking processes that detach from parent
**ETW Tree**: `ProcessHarness.exe → cmd.exe → (detached cmd.exe)`

---

### TEST 8: PowerShell Invocation
**Type**: `script` - Interpreter-based
**Method**: PowerShell.exe with inline script
**Spawns**: `powershell.exe -Command "Write-Host 'Hello'; Get-Date"`
**Tests**: Tracking interpreter-based processes
**ETW Tree**: `ProcessHarness.exe → powershell.exe`

---

---

## Extended Test Scenarios (Edge Cases & Stress Tests)

### SCENARIO: WOW64
**Purpose**: Validate 32-bit/64-bit process mixing
**Method**: Launch 32-bit cmd.exe from x64 harness
**Tests**: Architecture independence, ETW parent/child mapping across bitness
**Command**: `ProcessHarness.exe --scenario wow64`
**Validates**:
- ✅ ETW correctly links 32-bit children to 64-bit parent
- ✅ Pipe capture works across architecture boundaries
- ✅ Job object controls apply to WOW64 processes

---

### SCENARIO: GUI
**Purpose**: Test GUI applications with no console output
**Method**: Launch notepad.exe, wait 3 seconds, then kill
**Tests**: Non-console process handling
**Command**: `ProcessHarness.exe --scenario gui`
**Validates**:
- ✅ ETW sees process start/stop for GUI apps
- ✅ Job kill works on windowed applications
- ✅ No hang waiting for non-existent console output

---

### SCENARIO: DETACHED
**Purpose**: Test detached processes (DETACHED_PROCESS flag)
**Method**: CreateProcessW with DETACHED_PROCESS + NEW_PROCESS_GROUP
**Tests**: Processes that don't share parent's console
**Command**: `ProcessHarness.exe --scenario detached`
**Validates**:
- ✅ ETW tracks detached processes
- ✅ No console output visible (expected)
- ✅ Process lifecycle tracked despite detachment

---

### SCENARIO: NEW_CONSOLE
**Purpose**: Test CREATE_NEW_CONSOLE flag
**Method**: CreateProcessW with CREATE_NEW_CONSOLE
**Tests**: Child process in separate console window
**Command**: `ProcessHarness.exe --scenario new-console`
**Validates**:
- ✅ New console window appears
- ✅ ETW tracks process despite separate console
- ✅ Job object still controls child

---

### SCENARIO: BREAKAWAY
**Purpose**: Test CREATE_BREAKAWAY_FROM_JOB flag
**Method**: Child attempts to escape job object
**Tests**: Job adoption failure handling
**Command**: `ProcessHarness.exe --scenario breakaway`
**Validates**:
- ⚠️ Log shows "adoption failed" or "foreign job" event
- ✅ ETW still sees process even if not in job
- ✅ Graceful failure handling (no crash)

---

### SCENARIO: SPINNER
**Purpose**: Test interactive progress with carriage returns (\r)
**Method**: 8-second spinner animation using \r updates
**Tests**: ConPTY incremental output handling
**Command**: `ProcessHarness.exe --scenario spinner`
**Validates**:
- ✅ ConPTY shows smooth updates (not burst-buffered)
- ✅ Pipe mode normalizes \r to line events
- ✅ No "flashing" or lag in UI

---

### SCENARIO: LOUD
**Purpose**: Stress test with extreme output volume
**Method**: 200,000 lines rapidly to stdout/stderr (~10 MB/s)
**Tests**: Back-pressure, batching, omission markers
**Command**: `ProcessHarness.exe --scenario loud`
**Validates**:
- ✅ No deadlocks under sustained high volume
- ✅ UI batching prevents lag
- ✅ "N lines omitted" markers appear (if enabled)
- ✅ Sequence numbers remain consistent

---

### SCENARIO: BINARY_STDOUT
**Purpose**: Test binary/non-UTF8 output
**Method**: Write 1 MB of random bytes to stdout
**Tests**: UTF-8 normalization, no crashes on invalid bytes
**Command**: `ProcessHarness.exe --scenario binary-stdout`
**Validates**:
- ✅ No crashes on binary data
- ✅ Output transcoded to UTF-8 (or marked as binary)
- ✅ Stderr remains separate and readable

---

### SCENARIO: LONG_ARGS
**Purpose**: Test extremely long command-line arguments
**Method**: ~500 arguments totaling ~25 KB
**Tests**: CreateProcessW arg builder, quoting, no overflow
**Command**: `ProcessHarness.exe --scenario long-args`
**Validates**:
- ✅ All arguments passed correctly
- ✅ No truncation or corruption
- ✅ Nested quotes handled properly

---

### SCENARIO: NESTED
**Purpose**: Multi-level process tree
**Method**: Parent → Child (new console) → Grandchild (cmd)
**Tests**: Deep tree visualization, grandchild tracking
**Command**: `ProcessHarness.exe --scenario nested`
**Validates**:
- ✅ ETW sees all levels of hierarchy
- ✅ Process tree UI shows proper nesting
- ✅ Mixed process types (GUI + console) work together

---

## UI Process Type Tags

When processes appear in the DVD Runner UI, they're automatically tagged by type:

| Tag | Color | Description |
|-----|-------|-------------|
| **shell** | Yellow | cmd.exe, batch files |
| **script** | Purple | PowerShell, pwsh.exe |
| **vcs** | Orange | git.exe, version control |
| **recursive** | Pink | ProcessHarness spawning itself |
| **console** | Gray | conhost.exe, console host |
| **runtime** | Green | node.exe, npm, interpreters |
| **native** | Blue | Standard .exe executables |
| **unknown** | Gray | Unrecognized process types |

## Usage

### Standard Test Run
```bash
ProcessHarness.exe
```
Runs all 8 tests sequentially.

### Child Process Mode
```bash
ProcessHarness.exe --child nested-child
```
Used by TEST 3 for nested process tree testing.

## Requirements

- **Windows 10/11** (uses Windows-specific APIs)
- **.NET 8.0 Runtime**
- **Administrator privileges** (optional, for full ETW tracking)
- **Git** installed (for TEST 1 and TEST 6)
- **PowerShell** (for TEST 8)

## Expected Output

Without Administrator:
- ✅ All tests execute successfully
- ✅ Logs are captured in real-time
- ⚠️ Child processes only visible in logs (no ETW tree)

With Administrator:
- ✅ All tests execute successfully
- ✅ Logs are captured in real-time
- ✅ Full ETW process tree with all children visible in UI

## Testing the UI

1. **Start DVD Runner as Administrator** (for full ETW tracking)
2. **Start a process**: Set executable to full path of ProcessHarness.exe
3. **Click on the process tile** to select it
4. **Observe**:
   - Real-time logs streaming in right panel (updates every 200ms)
   - "▶ X children" button appears (click to expand)
   - Process tree shows all spawned children with type tags
   - "(exited)" tag appears when processes complete

## Build Instructions

### Build Both x64 and x86
```powershell
# x64 build
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o bin/publish/x64

# x86 build
dotnet publish -c Release -r win-x86 --self-contained true -p:PublishSingleFile=true -o bin/publish/x86
```

### Quick Build (x64 only)
```powershell
dotnet publish -c Release -r win-x64 -o bin/publish/x64
```

## What Each Scenario Tests

| Scenario | Edge Case | Why It Matters |
|----------|-----------|----------------|
| **wow64** | 32-bit child from 64-bit parent | Validates architecture-agnostic ETW tracking and job control |
| **gui** | GUI app with no console | Ensures no hangs waiting for non-existent stdout/stderr |
| **detached** | DETACHED_PROCESS flag | Tests processes that don't share console handles |
| **new-console** | CREATE_NEW_CONSOLE flag | Validates separate console window handling |
| **breakaway** | Escape job attempt | Tests foreign job/adoption failure logging |
| **spinner** | \r carriage returns | Validates ConPTY incremental output (no burst buffering) |
| **loud** | 200k lines ~10 MB/s | Stress test for deadlocks, back-pressure, batching |
| **binary-stdout** | Non-UTF8 bytes | Tests UTF-8 normalization, no crashes on invalid data |
| **long-args** | ~25 KB argument string | Validates CreateProcessW arg builder, no truncation |
| **nested** | Multi-level tree | Tests deep hierarchy tracking and visualization |

## Architecture Notes

### Original Tests (Baseline)
- **ProcessHarness** uses .NET `Process.Start()` for all spawns
- **DVD Runner** uses Windows ETW (Event Tracing for Windows) for tracking
- **ETW captures**: ProcessStart, ProcessStop events with PID, ParentPID, ImageFileName
- **Log streaming**: Polls every 200ms using sequence numbers (no UI lag)
- **Process tree**: Polls every 1 second via `Runner.GetProcessTree` RPC

### Extended Scenarios (Advanced)
- **P/Invoke CreateProcessW**: Used for special process flags (DETACHED, NEW_CONSOLE, BREAKAWAY)
- **Direct stdout binary write**: Tests runner's binary data handling and UTF-8 transcoding
- **Mixed architectures**: x86 harness can spawn x64 children and vice versa
- **Job object breakaway**: Tests cases where child can't be adopted (foreign job)
- **ConPTY vs Pipes**: Spinner tests ConPTY incremental updates; other tests use pipes

## Troubleshooting

### Original Tests

**"ETW requires Administrator privileges"**
→ Restart DVD Runner as Admin to enable full process tree tracking

**"No children shown in process tree"**
→ Either running without Admin, or processes exited before UI updated

**"Logs not updating in real-time"**
→ Check that LogViewer is polling (should see RPC requests every 200ms)

### Extended Scenarios

**"WOW64 scenario skipped"**
→ Not on 64-bit Windows, or SysWOW64 folder doesn't exist

**"GUI scenario: Process killed after 3 seconds"**
→ Expected behavior - validates kill works on GUI apps

**"DETACHED/NEW_CONSOLE: No output visible"**
→ Expected - these processes don't share the parent's console

**"BREAKAWAY scenario: CreateProcessW failed with error 5 (Access Denied)"**
→ Parent job doesn't allow breakaway (JOB_OBJECT_LIMIT_BREAKAWAY_OK not set)
→ This is expected and validates proper error handling

**"LOUD scenario: UI shows 'N lines omitted'"**
→ Expected - UI batching prevents lag under high volume

**"BINARY_STDOUT: Logs show garbled text"**
→ Expected - binary data can't be displayed as text
→ Validate: No crashes, runner continues processing

**"LONG_ARGS: Command line too long error"**
→ Windows has ~32KB limit for command line
→ If exceeded, validates proper error handling

**"NESTED scenario: Child console window flashes briefly"**
→ Expected - child uses CREATE_NEW_CONSOLE flag

## Test Coverage Summary

### ✅ Covered by Original Tests (8 scenarios)
- Basic process spawning (.NET Process.Start)
- Concurrent children (parallel tasks)
- Nested process trees (3 levels deep)
- Stdout/stderr separation
- Long-running processes with streaming output
- Cmd.exe wrapping
- Start command (detached via cmd)
- PowerShell invocation

### ✅ Covered by Extended Scenarios (10 scenarios)
- WOW64 (32-bit/64-bit mixing)
- GUI applications (no console)
- Special process flags (DETACHED, NEW_CONSOLE, BREAKAWAY)
- Interactive progress (carriage returns)
- High-volume stress testing (200k lines)
- Binary/non-UTF8 data
- Extremely long arguments
- Complex multi-level trees with mixed types

### ⚠️ Nice-to-Have (Future Work)
- UAC elevation prompt handling
- Service-spawned children (different session)
- OutputDebugString capture (for GUI app diagnostics)
- Hung process detection with WCT (Wait Chain Traversal)
- UNC paths and network shares
- Non-ASCII paths (Unicode)
- Multiple simultaneous harness instances

## Performance Expectations

| Scenario | Expected Duration | Output Volume |
|----------|-------------------|---------------|
| wow64 | ~3 seconds | ~10 lines |
| gui | ~3 seconds | ~5 lines (no child output) |
| detached | ~3 seconds | ~5 lines (detached, no output) |
| new-console | ~3 seconds | ~5 lines (separate window) |
| breakaway | ~2-3 seconds | ~5 lines |
| spinner | ~8 seconds | ~100 updates |
| loud | ~5-10 seconds | 200,000 lines (~50 MB) |
| binary-stdout | ~2-3 seconds | 1 MB binary data |
| long-args | ~2 seconds | ~500 arguments |
| nested | ~5 seconds | Mixed output |

**Total test matrix runtime**: ~2-3 minutes for all scenarios (x64 + x86 subset)
