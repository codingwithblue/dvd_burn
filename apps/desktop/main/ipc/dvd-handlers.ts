import { ipcMain } from 'electron';
import log from 'electron-log';
import { getDvdService } from '../dvd/dvd-service';
import { IPC_CHANNELS } from './channels';

/**
 * DVD IPC Handlers
 * Handle renderer requests for DVD operations
 */
export function registerDvdHandlers(): void {
  const dvdService = getDvdService();

  /**
   * Get current drive inventory
   */
  ipcMain.handle(IPC_CHANNELS.DVD_GET_DRIVES, async () => {
    try {
      const drives = dvdService.getDrives();
      return { success: true, drives };
    } catch (error) {
      log.error('Error getting drives:', error);
      return { success: false, error: String(error) };
    }
  });

  /**
   * Refresh drive inventory
   */
  ipcMain.handle(IPC_CHANNELS.DVD_REFRESH_INVENTORY, async () => {
    try {
      const drives = await dvdService.refreshInventory();
      return { success: true, drives };
    } catch (error) {
      log.error('Error refreshing inventory:', error);
      return { success: false, error: String(error) };
    }
  });

  /**
   * Eject a drive
   */
  ipcMain.handle(IPC_CHANNELS.DVD_EJECT_DRIVE, async (_event, driveLetter: string) => {
    try {
      const result = await dvdService.eject(driveLetter);
      return { success: result.ok, ...result };
    } catch (error) {
      log.error(`Error ejecting drive ${driveLetter}:`, error);
      return { success: false, error: String(error) };
    }
  });

  /**
   * Listen for drive inventory updates
   * Forward DVD service events to renderer
   */
  dvdService.on('inventory', (drives) => {
    // Broadcast to all windows
    const { BrowserWindow } = require('electron');
    const windows = BrowserWindow.getAllWindows();
    windows.forEach((win: typeof BrowserWindow.prototype) => {
      win.webContents.send(IPC_CHANNELS.DVD_INVENTORY_UPDATE, drives);
    });
  });

  log.info('DVD IPC handlers registered');
}
