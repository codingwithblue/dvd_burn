import { app, BrowserWindow } from 'electron';
import * as path from 'path';
import log from 'electron-log';
import { setupIpc } from './ipc/router';
import { initializePaths } from './system/paths';
import { initializeDatabase } from './persistence/db';
import { getDvdService } from './dvd/dvd-service';
import { initializeMakeMkvAutomation } from './ipc/makemkv-handlers';

// Configure logging
log.transports.file.level = 'info';
log.info('Application starting...');

let mainWindow: BrowserWindow | null = null;

async function createWindow() {
  // Initialize app directories and database
  initializePaths();
  await initializeDatabase();

  const isDev = process.env.NODE_ENV === 'development';
  const preloadPath = isDev
    ? path.join(__dirname, 'preload.js')
    : path.join(__dirname, '../main/preload.js');

  log.info('Preload path:', preloadPath, 'exists:', require('fs').existsSync(preloadPath));

  mainWindow = new BrowserWindow({
    width: 1400,
    height: 900,
    backgroundColor: '#1a1a1a',
    webPreferences: {
      nodeIntegration: false,
      contextIsolation: true,
      preload: preloadPath,
    },
    show: false,
  });

  // Set up IPC handlers
  setupIpc();

  // Start DVD service
  const dvdService = getDvdService();
  await dvdService.start();

  // Initialize MakeMKV automation (must happen after mainWindow is created)
  await initializeMakeMkvAutomation(mainWindow);

  // Load renderer
  const url = isDev
    ? process.env.VITE_DEV_SERVER_URL || 'http://localhost:1333'
    : `file://${path.join(__dirname, '../renderer/index.html')}`;

  await mainWindow.loadURL(url);

  // Show window when ready
  mainWindow.once('ready-to-show', () => {
    log.info('Window ready to show, displaying...');
    mainWindow?.show();
    if (isDev) {
      mainWindow?.webContents.openDevTools();
    }
  });

  // Fallback: show window after 2 seconds even if not ready
  setTimeout(() => {
    if (mainWindow && !mainWindow.isVisible()) {
      log.warn('Window not shown by ready-to-show event, forcing show...');
      mainWindow.show();
      if (isDev) {
        mainWindow.webContents.openDevTools();
      }
    }
  }, 2000);

  mainWindow.on('closed', () => {
    mainWindow = null;
  });

  log.info('Main window created');
}

app.whenReady().then(createWindow);

app.on('window-all-closed', () => {
  if (process.platform !== 'darwin') {
    app.quit();
  }
});

app.on('activate', () => {
  if (BrowserWindow.getAllWindows().length === 0) {
    createWindow();
  }
});

// Handle crashes
process.on('uncaughtException', (error) => {
  log.error('Uncaught exception:', error);
});

process.on('unhandledRejection', (reason) => {
  log.error('Unhandled rejection:', reason);
});
