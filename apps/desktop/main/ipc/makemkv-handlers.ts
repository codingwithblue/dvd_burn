import { ipcMain, BrowserWindow } from 'electron';
import log from 'electron-log';
import { spawn } from 'child_process';
import { getRunnerClient } from '../runner/client';
import { loadSettings, setLastMakemkvDestination } from '../system/settings';
import { getMakeMkvAutomationService } from '../makemkv/automation-service';
import { IPC_CHANNELS } from './channels';

/**
 * MakeMKV IPC Handlers
 * Handle renderer requests for MakeMKV rip operations
 */
export function registerMakeMkvHandlers(): void {
  /**
   * Start a MakeMKV rip
   */
  ipcMain.handle(
    IPC_CHANNELS.MAKEMKV_START_RIP,
    async (_event, request: {
      runId: string;
      drive: string;
      destination?: string;
      minLengthSeconds?: number;
      mode?: string;
      makemkvPath?: string;
    }) => {
      try {
        const settings = loadSettings();
        const client = getRunnerClient();

        // Use provided destination or settings base folder
        const destination = request.destination || settings.paths.baseRipFolder;

        // Build request to C# runner
        const ripRequest = {
          runId: request.runId,
          drive: request.drive,
          destination,
          minLengthSeconds: request.minLengthSeconds || 1200,
          mode: request.mode || 'auto',
          makemkvPath: request.makemkvPath || settings.tools.makemkvcon,
        };

        log.info(`Starting MakeMKV rip: ${request.drive} -> ${destination}`);

        const response = await client.request(
          'MakeMkv.StartRip',
          ripRequest
        ) as {
          ok: boolean;
          runId?: string;
          pid?: number;
          mode?: string;
          error?: string;
          diagnosticWarning?: string;
        };

        if (response.ok) {
          log.info(`MakeMKV rip started: PID ${response.pid}, RunId ${response.runId}`);
          return {
            success: true,
            runId: response.runId,
            pid: response.pid,
            mode: response.mode,
            diagnosticWarning: response.diagnosticWarning,
          };
        } else {
          log.error(`MakeMKV rip failed: ${response.error}`);

          // Check if this is a drive health warning
          if (response.diagnosticWarning) {
            log.warn(`Drive health warning: ${response.diagnosticWarning}`);
          }

          return {
            success: false,
            error: response.error,
            diagnosticWarning: response.diagnosticWarning,
          };
        }
      } catch (error) {
        log.error('Error starting MakeMKV rip:', error);
        return { success: false, error: String(error) };
      }
    }
  );

  /**
   * Get MakeMKV settings
   */
  ipcMain.handle(IPC_CHANNELS.MAKEMKV_GET_SETTINGS, async () => {
    try {
      const settings = loadSettings();
      return {
        success: true,
        settings: {
          baseRipFolder: settings.paths.baseRipFolder,
          makemkvPath: settings.tools.makemkvcon,
        },
      };
    } catch (error) {
      log.error('Error getting MakeMKV settings:', error);
      return { success: false, error: String(error) };
    }
  });

  /**
   * Discover disc index for a drive letter
   * Calls makemkvcon --robot info dev:<letter>: and parses output
   */
  ipcMain.handle(
    IPC_CHANNELS.MAKEMKV_DISCOVER_DISC,
    async (_event, driveLetter: string) => {
      try {
        const settings = loadSettings();
        const makemkvPath = settings.tools.makemkvcon;

        log.info(`Discovering disc index for drive ${driveLetter}:`);

        const discIndex = await discoverDiscIndex(makemkvPath, driveLetter);

        if (discIndex !== null) {
          log.info(`Drive ${driveLetter}: maps to disc:${discIndex}`);
          return {
            success: true,
            discIndex,
          };
        } else {
          return {
            success: false,
            error: `Could not discover disc index for ${driveLetter}:`,
          };
        }
      } catch (error) {
        log.error('Error discovering disc index:', error);
        return { success: false, error: String(error) };
      }
    }
  );

  /**
   * Start manual rip with specific index (for duplicates)
   */
  ipcMain.handle(
    'makemkv:start-rip-with-index',
    async (_event, drive: string, index: number) => {
      try {
        const automationService = getMakeMkvAutomationService();
        await automationService.startManualRipWithIndex(drive, index);

        return { success: true };
      } catch (error) {
        log.error('Error starting manual rip with index:', error);
        return { success: false, error: String(error) };
      }
    }
  );

  /**
   * Get current automation state (pending duplicates)
   */
  ipcMain.handle('makemkv:get-automation-state', async () => {
    try {
      const automationService = getMakeMkvAutomationService();
      const trackedDrives = automationService.getTrackedDrives();

      // Filter for duplicate-waiting drives
      const duplicates = Array.from(trackedDrives.values())
        .filter((drive) => drive.status === 'duplicate-waiting')
        .map((drive) => ({
          drive: drive.letter,
          label: drive.label,
          existingPath: drive.duplicateCheck?.existingPath,
          nextIndex: drive.duplicateCheck?.nextIndex,
          nextPath: drive.duplicateCheck?.destinationPath,
        }));

      return { success: true, duplicates };
    } catch (error) {
      log.error('Error getting automation state:', error);
      return { success: false, error: String(error) };
    }
  });

  /**
   * Save MakeMKV destination path
   */
  ipcMain.handle(
    IPC_CHANNELS.MAKEMKV_SET_DESTINATION,
    async (_event, destination: string) => {
      try {
        setLastMakemkvDestination(destination);
        log.info(`MakeMKV destination saved: ${destination}`);
        return { success: true };
      } catch (error) {
        log.error('Error saving MakeMKV destination:', error);
        return { success: false, error: String(error) };
      }
    }
  );

  log.info('MakeMKV IPC handlers registered');
}

/**
 * Initialize automation service and forward events to renderer
 */
export async function initializeMakeMkvAutomation(mainWindow: BrowserWindow): Promise<void> {
  try {
    const settings = loadSettings();
    const automationService = getMakeMkvAutomationService();

    // Start automation service
    await automationService.start({
      baseRipFolder: settings.paths.baseRipFolder,
      makemkvPath: settings.tools.makemkvcon,
    });

    // Forward automation events to renderer
    automationService.on('duplicate-detected', (data) => {
      log.info('[MakeMKV Auto] Forwarding duplicate-detected event to renderer');
      mainWindow.webContents.send('makemkv:duplicate-detected', data);
    });

    automationService.on('auto-rip-started', (data) => {
      log.info('[MakeMKV Auto] Forwarding auto-rip-started event to renderer');
      mainWindow.webContents.send('makemkv:auto-rip-started', data);
    });

    automationService.on('auto-rip-complete', (data) => {
      log.info('[MakeMKV Auto] Forwarding auto-rip-complete event to renderer');
      mainWindow.webContents.send('makemkv:auto-rip-complete', data);
    });

    automationService.on('auto-ejected', (data) => {
      log.info('[MakeMKV Auto] Forwarding auto-ejected event to renderer');
      mainWindow.webContents.send('makemkv:auto-ejected', data);
    });

    automationService.on('auto-rip-error', (data) => {
      log.error('[MakeMKV Auto] Forwarding auto-rip-error event to renderer');
      mainWindow.webContents.send('makemkv:auto-rip-error', data);
    });

    log.info('[MakeMKV Auto] Automation service initialized');
  } catch (error) {
    log.error('[MakeMKV Auto] Failed to initialize automation service:', error);
  }
}

/**
 * Helper: Discover disc index by calling makemkvcon --robot info dev:<letter>:
 * Parses the DRV:index line to get the disc index
 */
async function discoverDiscIndex(
  makemkvPath: string,
  driveLetter: string
): Promise<number | null> {
  return new Promise((resolve) => {
    const proc = spawn(makemkvPath, [
      '--robot',
      'info',
      `dev:${driveLetter}:`,
    ]);

    let resolved = false;
    const safeResolve = (value: number | null) => {
      if (!resolved) {
        resolved = true;
        resolve(value);
      }
    };

    // Set a 20-second timeout (increased from 10s)
    const timeout = setTimeout(() => {
      log.warn('MakeMKV disc discovery timed out after 20s, using heuristic');
      proc.kill();
      const driveCode = driveLetter.toUpperCase().charCodeAt(0);
      const estimatedIndex = Math.max(0, driveCode - 68); // D=0, E=1, F=2
      log.info(`Using heuristic: Drive ${driveLetter}: = disc:${estimatedIndex}`);
      safeResolve(estimatedIndex);
    }, 20000);

    let output = '';

    proc.stdout.on('data', (data) => {
      output += data.toString();
      const chunk = data.toString();
      log.info('MakeMKV stdout:', chunk);

      // Parse DRV lines as they arrive instead of waiting for close event
      const lines = chunk.split('\n');
      for (const line of lines) {
        if (!line.startsWith('DRV:')) continue;

        const indexPart = line.substring(4).split(',')[0];
        const idx = parseInt(indexPart, 10);
        if (Number.isNaN(idx)) continue;

        // Extract quoted fields
        const quoted = [...line.matchAll(/"([^"]*)"/g)].map(m => m[1]);
        const lastQuoted = quoted[quoted.length - 1];

        // Check if this DRV matches our drive letter
        if (lastQuoted && lastQuoted.replace(':', '').toUpperCase() === driveLetter.toUpperCase()) {
          log.info(`Found exact match in streaming: Drive ${driveLetter}: = disc:${idx}`);
          clearTimeout(timeout);
          proc.kill();
          safeResolve(idx);
          return;
        }
      }
    });

    proc.stderr.on('data', (data) => {
      log.warn('MakeMKV stderr:', data.toString());
    });

    proc.on('close', (code) => {
      clearTimeout(timeout);

      log.info(`MakeMKV info command exited with code ${code}`);
      log.info(`Full output:\n${output}`);

      // Parse robot output for the DRV line that matches our drive letter
      // Format: DRV:index,visible,enabled,flags,"drive_name","disc_label","F:"
      // Example: DRV:0,2,999,1,"BD-RE  HL-DT-ST BD-RE  WH16NS58","DEADPOOL_2","F:"

      const lines = output.split('\n');
      let bestMatch: number | null = null;

      for (const line of lines) {
        if (!line.startsWith('DRV:')) continue;

        const indexPart = line.substring(4).split(',')[0];
        const idx = parseInt(indexPart, 10);
        if (Number.isNaN(idx)) continue;

        // Extract quoted fields; last quoted field should be the drive letter like "F:"
        const quoted = [...line.matchAll(/"([^"]*)"/g)].map(m => m[1]);
        const lastQuoted = quoted[quoted.length - 1];

        log.info(`DRV:${idx} - Quoted fields: [${quoted.join(', ')}] - Last: "${lastQuoted}"`);

        if (lastQuoted && lastQuoted.replace(':', '').toUpperCase() === driveLetter.toUpperCase()) {
          log.info(`Found exact match: Drive ${driveLetter}: = disc:${idx}`);
          safeResolve(idx);
          return;
        }

        // Keep first valid DRV as fallback (only if it has non-empty quoted fields)
        if (bestMatch === null && quoted.length > 0 && quoted.some(q => q.length > 0)) {
          bestMatch = idx;
        }
      }

      // If we didn't find exact letter match, use bestMatch (first DRV found)
      if (bestMatch !== null) {
        log.warn(`No exact match for drive ${driveLetter}:, using first DRV: disc:${bestMatch}`);
        safeResolve(bestMatch);
        return;
      }

      // Final fallback heuristic if no DRV lines at all
      log.warn('Could not parse any DRV lines from MakeMKV output, using heuristic');
      const driveCode = driveLetter.toUpperCase().charCodeAt(0);
      const estimatedIndex = Math.max(0, driveCode - 68); // D=0, E=1, F=2
      log.info(`Using heuristic: Drive ${driveLetter}: = disc:${estimatedIndex}`);
      safeResolve(estimatedIndex);
    });

    proc.on('error', (err) => {
      clearTimeout(timeout);
      log.error('Failed to spawn makemkvcon:', err);
      safeResolve(null);
    });
  });
}
