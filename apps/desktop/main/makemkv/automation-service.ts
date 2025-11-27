import { EventEmitter } from 'events';
import { spawn } from 'child_process';
import log from 'electron-log';
import { getDvdService } from '../dvd/dvd-service';
import { getRunnerClient } from '../runner/client';

/**
 * Automated MakeMKV ripping service
 * Triggers rips automatically when disc is ready
 */
export class MakeMkvAutomationService extends EventEmitter {
  private baseRipFolder: string = '';
  private makemkvPath: string = 'C:\\Program Files (x86)\\MakeMKV\\makemkvcon.exe';
  private trackedDrives = new Map<string, TrackedDrive>();
  private enabled: boolean = false;

  constructor() {
    super();
  }

  async start(config: AutomationConfig): Promise<void> {
    this.baseRipFolder = config.baseRipFolder;
    this.makemkvPath = config.makemkvPath || this.makemkvPath;
    this.enabled = true;

    log.info('[MakeMKV Auto] Started automation service', { baseRipFolder: this.baseRipFolder });

    // Listen to DVD service inventory updates
    const dvdService = getDvdService();
    dvdService.on('inventory', (driveDtos) => {
      this.handleInventoryUpdate(driveDtos);
    });

    // Listen to runner stream events for rip completion
    const client = getRunnerClient();
    client.on('batch', (events: any[]) => {
      this.handleStreamEvents(events);
    });

    // Do initial check
    const drives = dvdService.getDrives();
    const driveDtos = drives.map(d => ({
      letter: d.letter,
      label: d.label,
      fs: d.fs,
      mediaPresent: d.mediaPresent,
      volumeMounted: d.volumeMounted,
      status: d.status
    }));
    this.handleInventoryUpdate(driveDtos);
  }

  stop(): void {
    this.enabled = false;
    this.trackedDrives.clear();
    log.info('[MakeMKV Auto] Stopped automation service');
  }

  private async handleInventoryUpdate(driveDtos: any[]): Promise<void> {
    if (!this.enabled) return;

    for (const driveDto of driveDtos) {
      const letter = driveDto.letter?.toUpperCase();
      if (!letter) continue;

      // Check if drive is ready for auto-rip
      const isReadyForRip =
        (driveDto.fs === 'CDFS' || driveDto.fs === 'UDF') &&
        driveDto.label &&
        driveDto.status !== 'ripping' &&
        driveDto.mediaPresent !== false;

      // Check if disc was swapped (label changed)
      const tracked = this.trackedDrives.get(letter);
      if (tracked && tracked.label !== driveDto.label) {
        log.info(`[MakeMKV Auto] Disc swap detected on ${letter}: ${tracked.label} → ${driveDto.label}`);
        this.trackedDrives.delete(letter);
      }

      if (isReadyForRip && !this.isTrackedAndProcessed(letter)) {
        await this.handleReadyDrive(letter, driveDto.label);
      }
    }
  }

  private async handleReadyDrive(drive: string, label: string): Promise<void> {
    log.info(`[MakeMKV Auto] Ready drive detected: ${drive}: ${label}`);

    // Immediately mark as processing to prevent duplicate triggers
    this.trackedDrives.set(drive, {
      letter: drive,
      label,
      status: 'duplicate-waiting', // Temporary status during check
    });

    try {
      // Check for duplicates
      const client = getRunnerClient();
      const duplicateCheck = await client.request('MakeMkv.CheckDuplicate', {
        baseRipFolder: this.baseRipFolder,
        discLabel: label
      }) as DuplicateCheckResult;

      if (duplicateCheck.isDuplicate) {
        // Duplicate found - emit event for UI to show options
        log.info(`[MakeMKV Auto] Duplicate detected for ${label}, suggesting _${duplicateCheck.nextIndex}`);

        this.trackedDrives.set(drive, {
          letter: drive,
          label,
          status: 'duplicate-waiting',
          duplicateCheck
        });

        this.emit('duplicate-detected', {
          drive,
          label,
          existingPath: duplicateCheck.existingPath,
          nextIndex: duplicateCheck.nextIndex,
          nextPath: duplicateCheck.destinationPath
        });
      } else {
        // New disc - auto-start rip
        log.info(`[MakeMKV Auto] New disc detected, auto-starting rip: ${label}`);
        await this.startAutoRip(drive, label, duplicateCheck.destinationPath);
      }
    } catch (error) {
      log.error(`[MakeMKV Auto] Error handling ready drive ${drive}:`, error);
      // Remove from tracked drives on error so it can be retried
      this.trackedDrives.delete(drive);
    }
  }

  private async startAutoRip(drive: string, label: string, destination: string): Promise<void> {
    try {
      // Ensure destination folder exists (MakeMKV doesn't create it automatically)
      const fs = await import('fs/promises');
      await fs.mkdir(destination, { recursive: true });
      log.info(`[MakeMKV Auto] Ensured destination exists: ${destination}`);

      // Discover disc index using the existing disc discovery logic
      // This needs to be called via the main process helper since it spawns makemkvcon
      const discIndex = await this.discoverDiscIndex(drive);

      if (discIndex === null) {
        throw new Error('Could not discover disc index');
      }

      log.info(`[MakeMKV Auto] Disc ${drive} mapped to index ${discIndex}`);

      // Build args
      const args = [
        '-r',
        '--progress=-stdout',
        'mkv',
        `disc:${discIndex}`,
        'all',
        destination,
        '--minlength=1200'
      ];

      // Start rip via Runner.Start
      const client = getRunnerClient();
      const response = await client.request('Runner.Start', {
        exe: this.makemkvPath,
        args,
        mode: 'pipes'
      }) as { runId: string; pid: number; mode: string };

      this.trackedDrives.set(drive, {
        letter: drive,
        label,
        status: 'ripping',
        runId: response.runId,
        pid: response.pid,
        destination
      });

      log.info(`[MakeMKV Auto] Auto-rip started: ${drive} → ${destination} (runId: ${response.runId})`);

      this.emit('auto-rip-started', {
        drive,
        label,
        runId: response.runId,
        pid: response.pid,
        destination
      });
    } catch (error) {
      log.error(`[MakeMKV Auto] Failed to start auto-rip for ${drive}:`, error);
      // Remove from tracked drives on error so it can be retried
      this.trackedDrives.delete(drive);
      this.emit('auto-rip-error', { drive, label, error: String(error) });
    }
  }

  private handleStreamEvents(events: any[]): void {
    for (const event of events) {
      // Look for proc.exit events matching our tracked rips
      if (event.type === 'proc.exit' && event.runId) {
        this.handleRipComplete(event.runId, event.exitCode);
      }
    }
  }

  private async handleRipComplete(runId: string, exitCode: number): Promise<void> {
    // Find the drive associated with this runId
    let trackedDrive: TrackedDrive | undefined;
    let driveLetter: string | undefined;

    for (const [letter, drive] of this.trackedDrives.entries()) {
      if (drive.runId === runId) {
        trackedDrive = drive;
        driveLetter = letter;
        break;
      }
    }

    if (!trackedDrive || !driveLetter) {
      return; // Not our rip
    }

    log.info(`[MakeMKV Auto] Rip completed for ${driveLetter}: exitCode=${exitCode}`);

    if (exitCode === 0) {
      // Success
      trackedDrive.status = 'success';

      this.emit('auto-rip-complete', {
        drive: driveLetter,
        runId,
        status: 'success',
        exitCode
      });

      // Auto-eject after 2 seconds
      setTimeout(async () => {
        await this.autoEject(driveLetter!);
      }, 2000);
    } else {
      // Error
      trackedDrive.status = 'error';

      this.emit('auto-rip-complete', {
        drive: driveLetter,
        runId,
        status: 'error',
        exitCode
      });
    }
  }

  private async autoEject(drive: string): Promise<void> {
    try {
      log.info(`[MakeMKV Auto] Auto-ejecting ${drive}...`);

      const dvdService = getDvdService();
      const result = await dvdService.eject(drive);

      if (result.ok) {
        log.info(`[MakeMKV Auto] Auto-ejected ${drive}`);
        this.emit('auto-ejected', { drive });

        // Remove from tracked drives after eject
        this.trackedDrives.delete(drive);
      } else {
        log.warn(`[MakeMKV Auto] Auto-eject failed for ${drive}: ${result.error}`);
      }
    } catch (error) {
      log.error(`[MakeMKV Auto] Error auto-ejecting ${drive}:`, error);
    }
  }

  async startManualRipWithIndex(drive: string, index: number): Promise<void> {
    const tracked = this.trackedDrives.get(drive);
    if (!tracked || !tracked.duplicateCheck) {
      throw new Error('No duplicate info for drive');
    }

    const label = tracked.label;
    const destination = tracked.duplicateCheck.destinationPath;

    log.info(`[MakeMKV Auto] Manual rip with index ${index}: ${drive} → ${destination}`);

    // Update tracked drive to ripping status
    tracked.status = 'ripping';

    await this.startAutoRip(drive, label, destination);
  }

  private isTrackedAndProcessed(letter: string): boolean {
    const tracked = this.trackedDrives.get(letter);
    if (!tracked) return false;

    // If already ripping, success, or waiting for duplicate decision, consider it tracked
    return tracked.status === 'ripping' ||
           tracked.status === 'success' ||
           tracked.status === 'duplicate-waiting';
  }

  getTrackedDrives(): Map<string, TrackedDrive> {
    return new Map(this.trackedDrives);
  }

  /**
   * Discover disc index by calling makemkvcon --robot info dev:<letter>:
   * Returns the disc index (0-based) or null on failure
   */
  private async discoverDiscIndex(driveLetter: string): Promise<number | null> {
    return new Promise((resolve) => {
      const proc = spawn(this.makemkvPath, [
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

      // 20-second timeout
      const timeout = setTimeout(() => {
        log.warn('[MakeMKV Auto] Disc discovery timed out, using heuristic');
        proc.kill();
        const driveCode = driveLetter.toUpperCase().charCodeAt(0);
        const estimatedIndex = Math.max(0, driveCode - 68); // D=0, E=1, F=2
        safeResolve(estimatedIndex);
      }, 20000);

      let output = '';

      proc.stdout?.on('data', (data) => {
        output += data.toString();
        const chunk = data.toString();

        // Parse DRV lines as they arrive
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
            log.info(`[MakeMKV Auto] Drive ${driveLetter}: = disc:${idx}`);
            clearTimeout(timeout);
            proc.kill();
            safeResolve(idx);
            return;
          }
        }
      });

      proc.stderr?.on('data', (data) => {
        log.warn('[MakeMKV Auto] MakeMKV stderr:', data.toString());
      });

      proc.on('close', () => {
        clearTimeout(timeout);

        // Parse final output if not already resolved
        const lines = output.split('\n');
        for (const line of lines) {
          if (!line.startsWith('DRV:')) continue;

          const indexPart = line.substring(4).split(',')[0];
          const idx = parseInt(indexPart, 10);
          if (Number.isNaN(idx)) continue;

          const quoted = [...line.matchAll(/"([^"]*)"/g)].map(m => m[1]);
          const lastQuoted = quoted[quoted.length - 1];

          if (lastQuoted && lastQuoted.replace(':', '').toUpperCase() === driveLetter.toUpperCase()) {
            safeResolve(idx);
            return;
          }
        }

        // Fallback: use first valid DRV
        for (const line of lines) {
          if (!line.startsWith('DRV:')) continue;
          const indexPart = line.substring(4).split(',')[0];
          const idx = parseInt(indexPart, 10);
          if (!Number.isNaN(idx)) {
            log.warn(`[MakeMKV Auto] Using first DRV: disc:${idx}`);
            safeResolve(idx);
            return;
          }
        }

        // Final heuristic
        const driveCode = driveLetter.toUpperCase().charCodeAt(0);
        const estimatedIndex = Math.max(0, driveCode - 68);
        safeResolve(estimatedIndex);
      });

      proc.on('error', (err) => {
        clearTimeout(timeout);
        log.error('[MakeMKV Auto] Failed to spawn makemkvcon:', err);
        safeResolve(null);
      });
    });
  }
}

interface AutomationConfig {
  baseRipFolder: string;
  makemkvPath?: string;
}

interface TrackedDrive {
  letter: string;
  label: string;
  status: 'duplicate-waiting' | 'ripping' | 'success' | 'error';
  runId?: string;
  pid?: number;
  destination?: string;
  duplicateCheck?: DuplicateCheckResult;
}

interface DuplicateCheckResult {
  isDuplicate: boolean;
  destinationPath: string;
  nextIndex: number;
  existingMkvCount: number;
  existingPath?: string;
}

// Singleton
let instance: MakeMkvAutomationService | null = null;

export function getMakeMkvAutomationService(): MakeMkvAutomationService {
  if (!instance) {
    instance = new MakeMkvAutomationService();
  }
  return instance;
}
