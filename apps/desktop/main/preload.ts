import { contextBridge, ipcRenderer } from 'electron';

console.log('[Preload] Starting preload script execution');

try {
  // Expose safe IPC methods to renderer
  contextBridge.exposeInMainWorld('electronAPI', {
    // RPC request/response
    rpcRequest: (method: string, params: unknown) =>
      ipcRenderer.invoke('rpc:request', { method, params }),

    // Stream events
    onStreamEvent: (callback: (event: unknown) => void) => {
      const listener = (_: unknown, event: unknown) => callback(event);
      ipcRenderer.on('stream:event', listener);
      return () => ipcRenderer.removeListener('stream:event', listener);
    },

    onStreamBatch: (callback: (batch: unknown[]) => void) => {
      const listener = (_: unknown, batch: unknown[]) => callback(batch);
      ipcRenderer.on('stream:batch', listener);
      return () => ipcRenderer.removeListener('stream:batch', listener);
    },

    // Debug logging control
    setDebugLogging: (enabled: boolean) =>
      ipcRenderer.invoke('debug:set-logging', enabled),

    // DVD operations
    dvdGetDrives: () => ipcRenderer.invoke('dvd:get-drives'),
    dvdRefreshInventory: () => ipcRenderer.invoke('dvd:refresh-inventory'),
    dvdEjectDrive: (driveLetter: string) =>
      ipcRenderer.invoke('dvd:eject-drive', driveLetter),
    onDvdInventoryUpdate: (callback: (drives: unknown[]) => void) => {
      const listener = (_: unknown, drives: unknown[]) => callback(drives);
      ipcRenderer.on('dvd:inventory-update', listener);
      return () => ipcRenderer.removeListener('dvd:inventory-update', listener);
    },

    // MakeMKV operations
    makemkvStartRip: (request: unknown) =>
      ipcRenderer.invoke('makemkv:start-rip', request),
    makemkvStartRipWithIndex: (drive: string, index: number) =>
      ipcRenderer.invoke('makemkv:start-rip-with-index', drive, index),
    makemkvGetSettings: () => ipcRenderer.invoke('makemkv:get-settings'),
    makemkvDiscoverDisc: (driveLetter: string) =>
      ipcRenderer.invoke('makemkv:discover-disc', driveLetter),
    makemkvGetAutomationState: () =>
      ipcRenderer.invoke('makemkv:get-automation-state'),
    makemkvSetDestination: (destination: string) =>
      ipcRenderer.invoke('makemkv:set-destination', destination),

    // MakeMKV automation events
    onMakemkvDuplicateDetected: (callback: (data: unknown) => void) => {
      const listener = (_: unknown, data: unknown) => callback(data);
      ipcRenderer.on('makemkv:duplicate-detected', listener);
      return () => ipcRenderer.removeListener('makemkv:duplicate-detected', listener);
    },
    onMakemkvAutoRipStarted: (callback: (data: unknown) => void) => {
      const listener = (_: unknown, data: unknown) => callback(data);
      ipcRenderer.on('makemkv:auto-rip-started', listener);
      return () => ipcRenderer.removeListener('makemkv:auto-rip-started', listener);
    },
    onMakemkvAutoRipComplete: (callback: (data: unknown) => void) => {
      const listener = (_: unknown, data: unknown) => callback(data);
      ipcRenderer.on('makemkv:auto-rip-complete', listener);
      return () => ipcRenderer.removeListener('makemkv:auto-rip-complete', listener);
    },
    onMakemkvAutoEjected: (callback: (data: unknown) => void) => {
      const listener = (_: unknown, data: unknown) => callback(data);
      ipcRenderer.on('makemkv:auto-ejected', listener);
      return () => ipcRenderer.removeListener('makemkv:auto-ejected', listener);
    },
    onMakemkvAutoRipError: (callback: (data: unknown) => void) => {
      const listener = (_: unknown, data: unknown) => callback(data);
      ipcRenderer.on('makemkv:auto-rip-error', listener);
      return () => ipcRenderer.removeListener('makemkv:auto-rip-error', listener);
    },
  });

  console.log('[Preload] electronAPI exposed successfully');
} catch (error) {
  console.error('[Preload] Failed to expose electronAPI:', error);
}

// Type definitions for window.electronAPI
export interface ElectronAPI {
  rpcRequest: (method: string, params: unknown) => Promise<unknown>;
  onStreamEvent: (callback: (event: unknown) => void) => () => void;
  onStreamBatch: (callback: (batch: unknown[]) => void) => () => void;
  setDebugLogging: (enabled: boolean) => Promise<unknown>;

  // DVD operations
  dvdGetDrives: () => Promise<unknown>;
  dvdRefreshInventory: () => Promise<unknown>;
  dvdEjectDrive: (driveLetter: string) => Promise<unknown>;
  onDvdInventoryUpdate: (callback: (drives: unknown[]) => void) => () => void;

  // MakeMKV operations
  makemkvStartRip: (request: unknown) => Promise<unknown>;
  makemkvStartRipWithIndex: (drive: string, index: number) => Promise<unknown>;
  makemkvGetSettings: () => Promise<unknown>;
  makemkvDiscoverDisc: (driveLetter: string) => Promise<unknown>;
  makemkvGetAutomationState: () => Promise<unknown>;
  makemkvSetDestination: (destination: string) => Promise<unknown>;

  // MakeMKV automation events
  onMakemkvDuplicateDetected: (callback: (data: unknown) => void) => () => void;
  onMakemkvAutoRipStarted: (callback: (data: unknown) => void) => () => void;
  onMakemkvAutoRipComplete: (callback: (data: unknown) => void) => () => void;
  onMakemkvAutoEjected: (callback: (data: unknown) => void) => () => void;
  onMakemkvAutoRipError: (callback: (data: unknown) => void) => () => void;
}

declare global {
  interface Window {
    electronAPI: ElectronAPI;
  }
}
