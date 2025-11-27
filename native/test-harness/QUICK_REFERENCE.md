# ProcessHarness Quick Reference

## How to Run All Test Scenarios

### Option 1: Built-in `--all` Flag (Simplest)
```bash
ProcessHarness.exe --scenario all
```

**What it does:**
- Runs all 10 scenarios sequentially
- Shows progress (e.g., "[3/10] Starting: detached")
- Displays PASS/FAIL status after each scenario
- Provides summary with detailed results table
- Exit code: 0 if all pass, 1 if any fail

**Output:**
```
=== Running All Scenarios ===
Total scenarios: 10

============================================================
[1/10] Starting: wow64
============================================================
...
✓ PASSED: wow64 (2.45s)

============================================================
[2/10] Starting: spinner
============================================================
...
✓ PASSED: spinner (8.12s)

...

=== All Scenarios Complete ===
============================================================
Total:  10
Passed: 10
Failed: 0

Detailed Results:
------------------------------------------------------------
  PASS   wow64                  2.45s  (exit: 0)
  PASS   spinner                8.12s  (exit: 0)
  PASS   long-args              1.98s  (exit: 0)
  ...
------------------------------------------------------------
```

---

### Option 2: PowerShell Test Runner (Advanced)
```powershell
cd native\test-harness
.\run-all-scenarios.ps1
```

**What it does:**
- Runs all scenarios on **both x64 and x86** builds
- Color-coded output (green=PASS, red=FAIL)
- Duration tracking per scenario
- Detailed results table at the end

**Options:**
```powershell
.\run-all-scenarios.ps1 -x64Only              # Skip x86 tests
.\run-all-scenarios.ps1 -SingleScenario loud  # Run only one scenario
```

---

## Running Individual Scenarios

```bash
# WOW64 (32-bit/64-bit mixing)
ProcessHarness.exe --scenario wow64

# GUI app (notepad.exe)
ProcessHarness.exe --scenario gui

# Interactive spinner
ProcessHarness.exe --scenario spinner

# Stress test (200k lines)
ProcessHarness.exe --scenario loud

# Binary output
ProcessHarness.exe --scenario binary-stdout

# Long arguments
ProcessHarness.exe --scenario long-args

# Detached process
ProcessHarness.exe --scenario detached

# New console window
ProcessHarness.exe --scenario new-console

# Job breakaway attempt
ProcessHarness.exe --scenario breakaway

# Multi-level tree
ProcessHarness.exe --scenario nested
```

---

## Running in DVD Runner UI

### Test All Scenarios in UI
1. Start DVD Runner as **Administrator** (for full ETW)
2. Set exe: `E:\projects\processhandler\native\test-harness\bin\publish\x64\ProcessHarness.exe`
3. Set args: `--scenario all`
4. Click "Start"
5. Watch logs stream in real-time with PID badges

### Test Single Scenario in UI
Same as above, but use args: `--scenario spinner` (or any other scenario name)

---

## Comparison: Built-in `--all` vs PowerShell Runner

| Feature | `--scenario all` | `run-all-scenarios.ps1` |
|---------|------------------|-------------------------|
| **Ease of use** | ✅ Simplest (single command) | Requires PowerShell |
| **x64 tests** | ✅ Yes | ✅ Yes |
| **x86 tests** | ❌ No (run separately) | ✅ Yes (both builds) |
| **Color output** | ❌ No | ✅ Yes (PASS=green, FAIL=red) |
| **Works in DVD Runner UI** | ✅ Yes | ❌ No (external script) |
| **Duration tracking** | ✅ Yes | ✅ Yes |
| **Summary table** | ✅ Yes | ✅ Yes |
| **Single scenario mode** | Use `--scenario <name>` | Use `-SingleScenario <name>` |

---

## Recommended Workflows

### Quick Validation (Fastest)
```bash
ProcessHarness.exe --scenario all
```
**Time**: ~1-2 minutes (x64 only)

### Full Test Matrix (Most Thorough)
```powershell
.\run-all-scenarios.ps1
```
**Time**: ~2-3 minutes (x64 + x86 subset)

### Test in DVD Runner (Real-world Usage)
```
UI: Set exe + args: --scenario all
```
**Validates**: ETW tracking, log streaming, PID badges, process tree

### Debug Single Scenario
```bash
ProcessHarness.exe --scenario loud
```
**Time**: ~5-10 seconds per scenario

---

## Expected Results

### All Scenarios Should PASS (Exit Code 0)
- ✅ wow64: Successfully launches 32-bit child
- ✅ gui: Notepad.exe starts and gets killed after 3s
- ✅ detached: Process starts (no output visible)
- ✅ new-console: New window appears briefly
- ✅ breakaway: May fail with Access Denied (expected)
- ✅ spinner: 8-second progress animation
- ✅ loud: 200,000 lines in ~5-10s
- ✅ binary-stdout: 1 MB binary data written
- ✅ long-args: 500 arguments (~25 KB)
- ✅ nested: Multi-level tree created

### Total Runtime
- **`--scenario all`**: ~40-60 seconds (x64)
- **PowerShell runner**: ~2-3 minutes (x64 + x86 subset)

---

## Quick Troubleshooting

**Problem**: "Unknown scenario: all"
→ **Solution**: Rebuild with latest code (`dotnet publish -c Release -r win-x64 -o bin/publish/x64`)

**Problem**: "WOW64 scenario skipped"
→ **Solution**: Not on 64-bit Windows (expected on 32-bit systems)

**Problem**: "BREAKAWAY scenario failed with Access Denied"
→ **Solution**: Expected behavior if parent job doesn't allow breakaway

**Problem**: "LOUD scenario takes too long"
→ **Solution**: Expected - writing 200k lines takes 5-10 seconds

**Problem**: "Binary output looks garbled"
→ **Solution**: Expected - binary data can't be displayed as text

---

## Summary

### **Simplest Way to Run All Scenarios:**
```bash
ProcessHarness.exe --scenario all
```

### **Most Thorough Test:**
```powershell
.\run-all-scenarios.ps1
```

### **Best for DVD Runner Testing:**
```
UI → Set args: --scenario all
```

**All three methods are fully supported and documented!**
