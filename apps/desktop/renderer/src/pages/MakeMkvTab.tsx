import { useEffect, useState } from 'react';
import { useMakeMkvStore } from '../app/stores/makemkv-store';
import { useDvdStore } from '../app/stores/dvd-store';
import { useAppStore } from '../app/store';
import { useIpc } from '../hooks/useIpc';
import { TilesGrid } from '../components/Tiles/TilesGrid';
import { LogViewer } from '../components/LogViewer/LogViewer';
import { Dvd } from '@dvd-runner/shared';
import type { StartRequest } from '@shared/types';
import { useToastStore } from '../app/stores/toast-store';
import { useMakeMkvProgress } from '../hooks/useMakeMkvProgress';

interface DuplicatePrompt {
  drive: string;
  label: string;
  existingPath: string;
  nextIndex: number;
  nextPath: string;
}

export function MakeMkvTab() {
  const { drives } = useDvdStore();
  const { settings, loadSettings } = useMakeMkvStore();
  const addRun = useAppStore((state) => state.addRun);
  const setDriveMapping = useAppStore((state) => state.setDriveMapping);
  const selectedRunId = useAppStore((state) => state.selectedRunId);
  const { startProcess, listRuns } = useIpc();
  const addToast = useToastStore((state) => state.addToast);

  const [selectedDrive, setSelectedDrive] = useState<string>('');
  const [destination, setDestination] = useState<string>('');
  const [minLength, setMinLength] = useState<number>(1200);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [diagnosticWarning, setDiagnosticWarning] = useState<string | null>(null);
  const [duplicatePrompts, setDuplicatePrompts] = useState<DuplicatePrompt[]>([]);

  // Track progress for the selected run
  useMakeMkvProgress(selectedRunId, true);

  useEffect(() => {
    loadSettings();
  }, [loadSettings]);

  useEffect(() => {
    // Auto-select last-used MakeMKV destination when settings load
    // Falls back to baseRipFolder if lastMakemkvDestination not set
    if (settings?.baseRipFolder && !destination) {
      // Check if lastMakemkvDestination exists, otherwise use baseRipFolder
      const lastDest = (settings as any).lastMakemkvDestination || settings.baseRipFolder;
      setDestination(lastDest);
    }
  }, [settings, destination]);

  // Save destination whenever it changes (debounced)
  useEffect(() => {
    if (!destination || !settings?.baseRipFolder) return;

    // Don't save if this is the initial load (destination equals what we just loaded)
    const lastDest = (settings as any).lastMakemkvDestination || settings.baseRipFolder;
    if (destination === lastDest) return;

    // Debounce: wait 1 second after user stops typing
    const timeoutId = setTimeout(() => {
      console.log('[MakeMKV] Saving destination:', destination);
      window.electronAPI
        .makemkvSetDestination(destination)
        .then((result: any) => {
          if (result.success) {
            console.log('[MakeMKV] Destination saved successfully');
          } else {
            console.error('[MakeMKV] Failed to save destination:', result.error);
          }
        })
        .catch((err) => {
          console.error('[MakeMKV] Error saving destination:', err);
        });
    }, 1000);

    return () => clearTimeout(timeoutId);
  }, [destination, settings]);

  // Load existing runs from the C# runner on mount
  // This ensures that if MakeMKV was auto-started before the tab opened,
  // we still see the running process
  useEffect(() => {
    console.log('[MakeMKV] Loading existing runs from runner...');
    listRuns()
      .then((result: any) => {
        if (result?.runs) {
          console.log('[MakeMKV] Found existing runs:', result.runs);
          // Add all active runs to the store
          result.runs.forEach((run: any) => {
            // Only add if exitCode is undefined or null (still running)
            if (run.exitCode === undefined || run.exitCode === null) {
              console.log('[MakeMKV] Adding run to store:', run.runId, run.rootPid);
              addRun({
                runId: run.runId,
                rootPid: run.rootPid,
                exe: run.exe,
                args: [], // Args not provided by Runner.ListRuns, but not critical for display
                cwd: undefined,
                mode: run.mode,
                startTs: run.startTs,
              });
            } else {
              console.log('[MakeMKV] Skipping completed run:', run.runId, 'exitCode:', run.exitCode);
            }
          });
        }
      })
      .catch((err) => {
        console.error('[MakeMKV] Failed to load existing runs:', err);
      });
  }, [listRuns, addRun]);

  // Set up automation event listeners and check for existing ready drives on mount
  useEffect(() => {
    console.log('[MakeMKV] Setting up automation event listeners');

    const cleanupDuplicateDetected = window.electronAPI.onMakemkvDuplicateDetected((event) => {
      console.log('[MakeMKV] Duplicate detected:', event);
      setDuplicatePrompts((prev) => [
        ...prev.filter((p) => p.drive !== event.drive),
        {
          drive: event.drive,
          label: event.label,
          existingPath: event.existingPath,
          nextIndex: event.nextIndex,
          nextPath: event.nextPath,
        },
      ]);

      addToast({
        type: 'warning',
        title: 'Duplicate Disc Detected',
        message: `"${event.label}" already ripped. Suggesting _${event.nextIndex}`,
        duration: 5000,
      });
    });

    const cleanupAutoRipStarted = window.electronAPI.onMakemkvAutoRipStarted((event) => {
      console.log('[MakeMKV] Auto-rip started:', event);

      // Add to runs store so it appears in Active Rips
      const makemkvPath = settings?.makemkvPath || 'C:\\Program Files (x86)\\MakeMKV\\makemkvcon64.exe';
      addRun({
        runId: event.runId,
        rootPid: event.pid,
        exe: makemkvPath,
        args: [], // Args not included in event, but that's okay for display
        cwd: event.destination,
        mode: 'pipes',
        startTs: new Date().toISOString(),
      });

      // Track drive letter mapping for this rip so we can show eject button
      setDriveMapping(event.runId, event.drive);

      addToast({
        type: 'info',
        title: 'Auto-Rip Started',
        message: `Ripping "${event.label}" from drive ${event.drive}:`,
        duration: 4000,
      });
    });

    const cleanupAutoRipComplete = window.electronAPI.onMakemkvAutoRipComplete((event) => {
      console.log('[MakeMKV] Auto-rip complete:', event);
      // Remove from duplicate prompts if present
      setDuplicatePrompts((prev) => prev.filter((p) => p.drive !== event.drive));

      if (event.status === 'success') {
        addToast({
          type: 'success',
          title: 'Rip Completed Successfully',
          message: `Drive ${event.drive}: rip finished (exit code ${event.exitCode})`,
          duration: 5000,
        });
      } else {
        addToast({
          type: 'error',
          title: 'Rip Failed',
          message: `Drive ${event.drive}: rip failed with exit code ${event.exitCode}`,
          duration: 7000,
        });
      }
    });

    const cleanupAutoEjected = window.electronAPI.onMakemkvAutoEjected((event) => {
      console.log('[MakeMKV] Auto-ejected:', event);
      addToast({
        type: 'info',
        title: 'Disc Auto-Ejected',
        message: `Drive ${event.drive}: ejected`,
        duration: 3000,
      });
    });

    const cleanupAutoRipError = window.electronAPI.onMakemkvAutoRipError((event) => {
      console.error('[MakeMKV] Auto-rip error:', event);
      setError(`Auto-rip error on ${event.drive}: ${event.error}`);
      addToast({
        type: 'error',
        title: 'Auto-Rip Error',
        message: `Drive ${event.drive}: ${event.error}`,
        duration: 8000,
      });
    });

    // Check for existing automation state on mount (handles race condition)
    window.electronAPI.makemkvGetAutomationState().then((result: any) => {
      if (result.success && result.duplicates) {
        console.log('[MakeMKV] Found existing duplicates on mount:', result.duplicates);
        setDuplicatePrompts(result.duplicates);
      }
    }).catch((err) => {
      console.error('[MakeMKV] Error getting automation state:', err);
    });

    return () => {
      console.log('[MakeMKV] Cleaning up automation event listeners');
      if (cleanupDuplicateDetected) cleanupDuplicateDetected();
      if (cleanupAutoRipStarted) cleanupAutoRipStarted();
      if (cleanupAutoRipComplete) cleanupAutoRipComplete();
      if (cleanupAutoEjected) cleanupAutoEjected();
      if (cleanupAutoRipError) cleanupAutoRipError();
    };
  }, []);

  const readyDrives = drives.filter((d) => d.isReadyForRip);

  const handleStartDuplicateRip = async (drive: string, index: number) => {
    console.log('[MakeMKV] Starting duplicate rip:', { drive, index });
    try {
      await window.electronAPI.makemkvStartRipWithIndex(drive, index);
      setDuplicatePrompts((prev) => prev.filter((p) => p.drive !== drive));
    } catch (err) {
      console.error('[MakeMKV] Failed to start duplicate rip:', err);
      setError(err instanceof Error ? err.message : 'Failed to start duplicate rip');
    }
  };

  const handleStartRip = async () => {
    console.log('[MakeMKV] handleStartRip called', { selectedDrive, destination, minLength });
    if (!selectedDrive || !destination) return;

    setLoading(true);
    setError(null);

    try {
      const makemkvPath = settings?.makemkvPath || 'C:\\Program Files (x86)\\MakeMKV\\makemkvcon.exe';
      console.log('[MakeMKV] Using makemkvPath:', makemkvPath);

      // Step 1: Discover disc index for the selected drive letter
      // MakeMKV's mkv command requires disc:N where N is MakeMKV's internal disc index
      // Call backend to spawn makemkvcon --robot info dev:<letter>: and parse DRV: line
      console.log('[MakeMKV] Discovering disc index for drive:', selectedDrive);
      const discoverResult = await window.electronAPI.makemkvDiscoverDisc(selectedDrive) as {
        success: boolean;
        discIndex?: number;
        error?: string;
      };

      if (!discoverResult.success || discoverResult.discIndex === undefined) {
        throw new Error(discoverResult.error || 'Could not map drive to disc index');
      }

      const discIndex = discoverResult.discIndex;
      console.log('[MakeMKV] Drive', selectedDrive, 'maps to disc index:', discIndex);

      // Step 2: Build MakeMKV rip arguments using disc:N
      // Build args exactly once and reuse for both startProcess and addRun
      const source = `disc:${discIndex}`;
      const args = [
        '-r',
        '--progress=-stdout',
        'mkv',
        source,
        'all',
        destination,
        `--minlength=${minLength}`
      ];
      console.log('[MakeMKV] Built args:', args);

      // Use the same Process.Start path as the Run tab
      // Don't set cwd to destination (may not exist yet)
      const request: StartRequest = {
        exe: makemkvPath,
        args,
        // cwd omitted - will use process default
        mode: 'pipes', // Force pipes mode (same as Run tab) instead of conpty
      };
      console.log('[MakeMKV] StartRequest:', JSON.stringify(request, null, 2));

      console.log('[MakeMKV] Calling startProcess...');
      const response = await startProcess(request);
      console.log('[MakeMKV] StartProcess response:', response);

      // Check for diagnostic warnings from the C# runner
      if (response.diagnosticWarning) {
        console.warn('[MakeMKV] Drive diagnostic warning:', response.diagnosticWarning);
        setDiagnosticWarning(response.diagnosticWarning);

        // Show toast warning about slow rip
        addToast({
          type: 'warning',
          title: 'Drive Performance Warning',
          message: response.diagnosticWarning,
          duration: 15000,
        });
      }

      // Add to store with EXACT same args/exe/mode as we launched
      const runData = {
        runId: response.runId,
        rootPid: response.pid,
        exe: makemkvPath,
        args, // Same args array we used to start
        cwd: undefined,
        mode: response.mode,
        startTs: new Date().toISOString(),
      };
      console.log('[MakeMKV] Adding run to store:', runData);
      addRun(runData);

      console.log(`[MakeMKV] ✓ Started MakeMKV rip: ${response.runId} (disc:${discIndex}, PID:${response.pid})`);
    } catch (err) {
      console.error('[MakeMKV] ERROR:', err);
      setError(err instanceof Error ? err.message : 'Failed to start rip');
    } finally {
      setLoading(false);
    }
  };


  return (
    <div className="flex flex-col h-full">
      {/* Start rip form - compact top bar */}
      <div className="border-b border-gray-700 p-4 bg-gray-800">
        <div className="flex items-center gap-4 flex-wrap">
          <h1 className="text-lg font-semibold">MakeMKV Ripper</h1>

          {/* Drive selection */}
          <div className="flex items-center gap-2">
            <label className="text-sm font-medium">Drive:</label>
            {readyDrives.length === 0 ? (
              <span className="text-xs text-yellow-400">No drives ready</span>
            ) : (
              <select
                value={selectedDrive}
                onChange={(e) => setSelectedDrive(e.target.value)}
                className="px-2 py-1 bg-gray-700 border border-gray-600 rounded text-sm"
              >
                <option value="">Select...</option>
                {readyDrives.map((drive) => (
                  <option key={drive.letter} value={drive.letter}>
                    {drive.letter}: {drive.label || 'Untitled'}
                  </option>
                ))}
              </select>
            )}
          </div>

          {/* Destination */}
          <div className="flex items-center gap-2 flex-1 min-w-[200px]">
            <label className="text-sm font-medium">Dest:</label>
            <input
              type="text"
              value={destination}
              onChange={(e) => setDestination(e.target.value)}
              className="flex-1 px-2 py-1 bg-gray-700 border border-gray-600 rounded text-sm"
              placeholder={settings?.baseRipFolder || 'C:\\videos'}
            />
          </div>

          {/* Min length */}
          <div className="flex items-center gap-2">
            <label className="text-sm font-medium">Min:</label>
            <input
              type="number"
              value={minLength}
              onChange={(e) => setMinLength(parseInt(e.target.value) || 1200)}
              className="w-20 px-2 py-1 bg-gray-700 border border-gray-600 rounded text-sm"
              min="0"
              step="60"
            />
            <span className="text-xs text-gray-400">sec</span>
          </div>

          {/* Start button */}
          <button
            onClick={handleStartRip}
            disabled={!selectedDrive || !destination || loading}
            className="px-4 py-1 bg-blue-600 hover:bg-blue-700 disabled:bg-gray-600 disabled:cursor-not-allowed rounded text-sm font-medium transition-colors"
          >
            {loading ? 'Starting...' : 'Start Rip'}
          </button>
        </div>

        {/* Error message */}
        {error && (
          <div className="mt-2 p-2 bg-red-900/30 border border-red-800 rounded text-xs text-red-200">
            {error}
          </div>
        )}

        {/* Diagnostic warning banner */}
        {diagnosticWarning && (
          <div className="mt-2 p-3 bg-yellow-900/40 border border-yellow-600 rounded text-xs text-yellow-200">
            <div className="flex items-start gap-2">
              <span className="text-yellow-400 font-bold">⚠️</span>
              <div className="flex-1">
                <div className="font-semibold mb-1">Drive Performance Issue Detected</div>
                <div className="text-yellow-100">{diagnosticWarning}</div>
                <div className="mt-2 text-xs text-yellow-300">
                  <strong>Fix:</strong> Reboot Windows or open Device Manager → IDE ATA/ATAPI controllers →
                  Right-click channel → Uninstall → Reboot
                </div>
              </div>
              <button
                onClick={() => setDiagnosticWarning(null)}
                className="text-yellow-400 hover:text-yellow-200 text-lg leading-none"
                title="Dismiss"
              >
                ×
              </button>
            </div>
          </div>
        )}
      </div>

      {/* Duplicate detection banner */}
      {duplicatePrompts.length > 0 && (
        <div className="bg-yellow-900/30 border-b border-yellow-700 p-4">
          {duplicatePrompts.map((prompt) => (
            <div key={prompt.drive} className="flex items-center justify-between mb-2 last:mb-0">
              <div>
                <strong>
                  {prompt.drive}: {prompt.label}
                </strong>
                <p className="text-sm text-gray-300">
                  Already ripped to <code className="text-xs bg-gray-800 px-1 py-0.5 rounded">{prompt.existingPath}</code>
                </p>
              </div>
              <div className="flex gap-2">
                <button
                  onClick={() => handleStartDuplicateRip(prompt.drive, prompt.nextIndex)}
                  className="px-3 py-1 bg-yellow-600 hover:bg-yellow-700 rounded text-sm transition-colors"
                >
                  Burn _{prompt.nextIndex}
                </button>
                <button
                  onClick={() => setDuplicatePrompts((prev) => prev.filter((p) => p.drive !== prompt.drive))}
                  className="px-3 py-1 bg-gray-600 hover:bg-gray-700 rounded text-sm transition-colors"
                >
                  Ignore
                </button>
              </div>
            </div>
          ))}
        </div>
      )}

      {/* Main area: process tiles + logs (2-column grid like Run tab) */}
      <div className="flex-1 grid grid-cols-2 gap-4 p-4 overflow-hidden">
        {/* Left: Process tiles */}
        <div className="flex flex-col overflow-hidden">
          <h2 className="text-lg font-semibold mb-3">Active Rips</h2>
          <TilesGrid />
        </div>

        {/* Right: Log viewer */}
        <div className="flex flex-col overflow-hidden">
          <h2 className="text-lg font-semibold mb-3">Logs</h2>
          {selectedRunId ? (
            <LogViewer runId={selectedRunId} />
          ) : (
            <div className="flex items-center justify-center h-full text-gray-500">
              Select a process to view logs
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
