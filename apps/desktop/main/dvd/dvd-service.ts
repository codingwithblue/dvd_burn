import { EventEmitter } from 'events';
import log from 'electron-log';
import { Dvd } from '@dvd-runner/shared';
import { getRunnerClient } from '../runner/client';

/**
 * Drive DTO from C# runner
 */
interface DriveDto {
  letter?: string;
  name?: string;
  pnpId?: string;
  mediaLoaded?: boolean | null;
  mediaPresent: boolean;
  volumeMounted: boolean;
  trayOpen: boolean;
  devicePath?: string;
  fs?: string;
  label?: string;
  sizeGB?: number;
  freeGB?: number;
  status: string;
  epoch: number;
}

/**
 * DVD Service
 * Manages optical drive inventory, events, and state
 */
export class DvdService extends EventEmitter {
  private drives = new Map<string, Dvd>();
  private pollInterval: NodeJS.Timeout | null = null;
  private readonly POLL_INTERVAL_MS = 5000; // Poll every 5s for drive changes

  constructor() {
    super();
  }

  /**
   * Start the DVD service
   * - Performs initial inventory
   * - Starts polling for changes
   * - Listens for drive change events from C# runner
   */
  async start(): Promise<void> {
    log.info('Starting DVD service...');

    // Wait a bit for runner to connect, then do initial inventory
    setTimeout(() => {
      this.refreshInventory().catch((err) => {
        log.error('Error during initial inventory:', err);
      });
    }, 3000);

    // Start polling (fallback for when notifications don't fire)
    this.pollInterval = setInterval(() => {
      this.refreshInventory().catch((err) => {
        log.error('Error during inventory poll:', err);
      });
    }, this.POLL_INTERVAL_MS);

    log.info('DVD service started');
  }

  /**
   * Stop the DVD service
   */
  stop(): void {
    if (this.pollInterval) {
      clearInterval(this.pollInterval);
      this.pollInterval = null;
    }
    log.info('DVD service stopped');
  }

  /**
   * Refresh drive inventory from C# runner
   */
  async refreshInventory(): Promise<DriveDto[]> {
    try {
      const client = getRunnerClient();
      const response = await client.request(
        'Drives.Inventory',
        {}
      ) as { drives: DriveDto[] };

      const drives = response.drives || [];
      log.debug(`Inventory: ${drives.length} drive(s)`);

      // Update internal state
      this.updateDrives(drives);

      // Emit inventory event
      this.emit('inventory', drives);

      return drives;
    } catch (error) {
      log.error('Failed to get drive inventory:', error);
      throw error;
    }
  }

  /**
   * Eject a drive
   */
  async eject(driveLetter: string): Promise<{
    ok: boolean;
    error?: string;
    trayOpen: boolean;
    mediaPresent: boolean;
    volumeMounted: boolean;
  }> {
    try {
      const client = getRunnerClient();
      const response = await client.request(
        'Drives.Eject',
        { drive: driveLetter }
      ) as {
        ok: boolean;
        error?: string;
        trayOpen: boolean;
        mediaPresent: boolean;
        volumeMounted: boolean;
      };

      log.info(`Eject ${driveLetter}: ${response.ok ? 'success' : 'failed'}`);

      // Refresh inventory after eject
      await this.refreshInventory();

      return response;
    } catch (error) {
      log.error(`Failed to eject drive ${driveLetter}:`, error);
      throw error;
    }
  }

  /**
   * Get current drive state
   */
  getDrives(): Dvd[] {
    return Array.from(this.drives.values());
  }

  /**
   * Get a specific drive by letter
   */
  getDrive(letter: string): Dvd | undefined {
    return this.drives.get(letter.toUpperCase());
  }

  /**
   * Update internal drive state from inventory
   */
  private updateDrives(driveDtos: DriveDto[]): void {
    const currentLetters = new Set(driveDtos.map((d) => d.letter).filter(Boolean));

    // Remove drives that no longer exist
    for (const [letter, _] of this.drives) {
      if (!currentLetters.has(letter)) {
        this.drives.delete(letter);
        log.debug(`Drive ${letter}: removed from inventory`);
      }
    }

    // Update or create drives
    for (const dto of driveDtos) {
      if (!dto.letter) continue;

      const letter = dto.letter.toUpperCase();
      let dvd = this.drives.get(letter);

      if (!dvd) {
        // New drive
        dvd = new Dvd(letter);
        this.drives.set(letter, dvd);
        log.debug(`Drive ${letter}: added to inventory`);
      }

      // Apply inventory event to update state using mergeInventoryRecord
      dvd.mergeInventoryRecord({
        letter,
        name: dto.name,
        pnpId: dto.pnpId,
        mediaLoaded: dto.mediaLoaded,
        mediaPresent: dto.mediaPresent,
        volumeMounted: dto.volumeMounted,
        trayOpen: dto.trayOpen,
        devicePath: dto.devicePath,
        fs: dto.fs,
        label: dto.label,
        sizeGB: dto.sizeGB,
        freeGB: dto.freeGB,
        status: dto.status as any,
        epoch: dto.epoch,
      });
    }
  }

  /**
   * Handle drive change event from C# runner
   * (Called when DriveNotifications fires)
   */
  handleDriveChange(eventType: number, driveLetter?: string): void {
    log.debug(`Drive change event: ${eventType}, drive: ${driveLetter || 'unknown'}`);

    // Refresh inventory on any drive change
    this.refreshInventory().catch((err) => {
      log.error('Error refreshing inventory after drive change:', err);
    });
  }
}

// Singleton instance
let dvdService: DvdService | null = null;

export function getDvdService(): DvdService {
  if (!dvdService) {
    dvdService = new DvdService();
  }
  return dvdService;
}
