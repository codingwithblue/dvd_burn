import * as path from 'path';
import * as fs from 'fs';
import { app } from 'electron';
import log from 'electron-log';

let appDataDir: string;
let logsDir: string;
let dataDir: string;
let runnerExePath: string;

export function initializePaths() {
  const userDataPath = app.getPath('userData');
  appDataDir = path.join(userDataPath, 'DvdRunner');

  logsDir = path.join(appDataDir, 'logs', 'runs');
  dataDir = path.join(appDataDir, 'data');

  // Create directories
  fs.mkdirSync(logsDir, { recursive: true });
  fs.mkdirSync(dataDir, { recursive: true });

  // Locate runner executable
  const isDev = process.env.NODE_ENV === 'development';

  let resourcesPath: string;
  if (isDev) {
    // In dev: __dirname is apps/desktop/dist/main/system
    // Go up 3 levels to apps/desktop, then to resources
    const appRoot = path.join(__dirname, '../../..');
    resourcesPath = path.join(appRoot, 'resources');
  } else {
    // In production, use Electron's resource path
    resourcesPath = process.resourcesPath;
  }

  runnerExePath = path.join(resourcesPath, 'runner', 'Runner.Service.exe');

  log.info('Paths initialized:', {
    appDataDir,
    logsDir,
    dataDir,
    __dirname,
    resourcesPath,
    runnerExePath,
    exists: fs.existsSync(runnerExePath),
  });
}

export function getAppDataDir() {
  return appDataDir;
}

export function getLogsDir() {
  return logsDir;
}

export function getDataDir() {
  return dataDir;
}

export function getRunnerExePath() {
  return runnerExePath;
}

export function getDatabasePath() {
  return path.join(dataDir, 'events.db');
}
