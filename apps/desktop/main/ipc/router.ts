import { ipcMain, BrowserWindow } from 'electron';
import log from 'electron-log';
import { IPC_CHANNELS } from './channels';
import { getRunnerClient } from '../runner/client';
import { validateExePath, validateArgs, sanitizeEnv } from '../system/security';
import { registerDvdHandlers } from './dvd-handlers';
import { registerMakeMkvHandlers } from './makemkv-handlers';

export function setupIpc() {
  log.info('Setting up IPC handlers');

  // Register DVD and MakeMKV handlers
  registerDvdHandlers();
  registerMakeMkvHandlers();

  // Handle RPC requests
  ipcMain.handle(IPC_CHANNELS.RPC_REQUEST, async (_event, payload) => {
    const { method, params } = payload;
    const client = getRunnerClient();

    // Only log if debug is enabled
    if (client.getDebugLogging()) {
      log.debug('IPC RPC request:', method);
    }

    try {
      // Validate request based on method
      if (method === 'Runner.Start') {
        validateStartRequest(params);
      }

      // Forward to runner client
      const result = await client.request(method, params);

      return { success: true, result };
    } catch (error) {
      log.error('IPC RPC error:', error);
      return {
        success: false,
        error: error instanceof Error ? error.message : 'Unknown error',
      };
    }
  });

  // Handle debug logging toggle
  ipcMain.handle(IPC_CHANNELS.SET_DEBUG_LOGGING, async (_event, enabled: boolean) => {
    log.info('Setting debug logging:', enabled);
    try {
      const client = getRunnerClient();
      client.setDebugLogging(enabled);
      return { success: true };
    } catch (error) {
      log.error('Failed to set debug logging:', error);
      return {
        success: false,
        error: error instanceof Error ? error.message : 'Unknown error',
      };
    }
  });

  // Set up stream event forwarding
  setupStreamForwarding();

  log.info('IPC handlers ready');
}

function validateStartRequest(params: unknown) {
  if (typeof params !== 'object' || params === null) {
    throw new Error('Invalid start request parameters');
  }

  const req = params as Record<string, unknown>;

  if (!validateExePath(req.exe as string)) {
    throw new Error('Invalid executable path');
  }

  if (req.args && !validateArgs(req.args)) {
    throw new Error('Invalid arguments');
  }

  // Sanitize env
  if (req.env) {
    req.env = sanitizeEnv(req.env as Record<string, string>);
  }
}

function setupStreamForwarding() {
  const client = getRunnerClient();

  client.on('event', (event) => {
    const windows = BrowserWindow.getAllWindows();
    for (const win of windows) {
      win.webContents.send(IPC_CHANNELS.STREAM_EVENT, event);
    }
  });

  client.on('batch', (batch) => {
    const windows = BrowserWindow.getAllWindows();
    for (const win of windows) {
      win.webContents.send(IPC_CHANNELS.STREAM_BATCH, batch);
    }
  });
}
