import * as fs from 'fs';
import * as path from 'path';
import log from 'electron-log';

/**
 * User settings configuration
 */
export interface Settings {
  paths: {
    baseRipFolder: string;
    lastMakemkvDestination?: string; // User's last-used destination in MakeMKV tab
  };
  tools: {
    makemkvcon: string;
  };
  retention: {
    keepRuns: number;
  };
}

let settingsCache: Settings | null = null;

/**
 * Get the settings config file path
 */
function getSettingsPath(): string {
  // In development: E:\projects\processhandler\configs\settings.json
  // In production: <app-root>\configs\settings.json
  const isDev = process.env.NODE_ENV === 'development' || !process.resourcesPath;

  if (isDev) {
    // Development: Go up from apps/desktop/dist/main/system to project root
    // __dirname = E:\projects\processhandler\apps\desktop\dist\main\system
    // Need to go up 5 levels: system -> main -> dist -> desktop -> apps -> root
    return path.join(__dirname, '../../../../../configs/settings.json');
  } else {
    // Production: configs folder next to app executable
    return path.join(process.resourcesPath, 'configs', 'settings.json');
  }
}

/**
 * Get default settings (fallback)
 */
function getDefaultSettings(): Settings {
  return {
    paths: {
      baseRipFolder: 'C:\\videos',
    },
    tools: {
      makemkvcon: 'C:\\Program Files (x86)\\MakeMKV\\makemkvcon64.exe',
    },
    retention: {
      keepRuns: 200,
    },
  };
}

/**
 * Load and validate settings configuration
 */
export function loadSettings(): Settings {
  if (settingsCache) {
    return settingsCache;
  }

  const settingsPath = getSettingsPath();

  try {
    // Check if file exists
    if (!fs.existsSync(settingsPath)) {
      log.warn(`Settings config not found at ${settingsPath}, creating with defaults`);
      const defaults = getDefaultSettings();
      saveSettings(defaults);
      return defaults;
    }

    // Read and parse
    const content = fs.readFileSync(settingsPath, 'utf-8');
    const settings = JSON.parse(content) as Settings;

    // Validate structure
    if (!settings.paths || typeof settings.paths.baseRipFolder !== 'string') {
      throw new Error('Invalid paths configuration');
    }

    if (!settings.tools || typeof settings.tools.makemkvcon !== 'string') {
      throw new Error('Invalid tools configuration');
    }

    if (!settings.retention || typeof settings.retention.keepRuns !== 'number') {
      throw new Error('Invalid retention configuration');
    }

    log.info('Settings loaded:', settings);
    settingsCache = settings;
    return settings;
  } catch (error) {
    log.error('Failed to load settings config:', error);
    log.warn('Using default settings');
    const defaults = getDefaultSettings();
    settingsCache = defaults;
    return defaults;
  }
}

/**
 * Save settings to disk
 */
export function saveSettings(settings: Settings): void {
  const settingsPath = getSettingsPath();

  try {
    // Ensure directory exists
    const dir = path.dirname(settingsPath);
    if (!fs.existsSync(dir)) {
      fs.mkdirSync(dir, { recursive: true });
    }

    // Write with pretty formatting
    const content = JSON.stringify(settings, null, 2);
    fs.writeFileSync(settingsPath, content, 'utf-8');

    // Update cache
    settingsCache = settings;

    log.info('Settings saved:', settings);
  } catch (error) {
    log.error('Failed to save settings:', error);
    throw error;
  }
}

/**
 * Get a specific setting value using dot notation path
 * Example: getSetting<string>('paths.baseRipFolder')
 */
export function getSetting<T>(path: string): T {
  const settings = loadSettings();
  const parts = path.split('.');
  let value: any = settings;

  for (const part of parts) {
    if (value && typeof value === 'object' && part in value) {
      value = value[part];
    } else {
      throw new Error(`Setting path not found: ${path}`);
    }
  }

  return value as T;
}

/**
 * Update a specific setting value
 */
export function updateSetting(path: string, value: any): void {
  const settings = loadSettings();
  const parts = path.split('.');
  let current: any = settings;

  // Navigate to parent
  for (let i = 0; i < parts.length - 1; i++) {
    const part = parts[i];
    if (!current[part] || typeof current[part] !== 'object') {
      current[part] = {};
    }
    current = current[part];
  }

  // Set value
  const lastPart = parts[parts.length - 1];
  current[lastPart] = value;

  // Save
  saveSettings(settings);
}

/**
 * Validate and normalize a path for use as base rip folder
 */
export function validateBaseRipFolder(folderPath: string): {
  valid: boolean;
  normalized?: string;
  error?: string;
} {
  try {
    // Normalize path
    const normalized = path.normalize(folderPath);

    // Check if it's an absolute path
    if (!path.isAbsolute(normalized)) {
      return { valid: false, error: 'Path must be absolute' };
    }

    // Check if it's a local drive (not network)
    if (normalized.startsWith('\\\\')) {
      return { valid: false, error: 'Network paths are not supported' };
    }

    // Check if it's not a system path
    const systemPaths = [
      'C:\\Windows',
      'C:\\Program Files',
      'C:\\Program Files (x86)',
      'C:\\ProgramData',
    ];

    for (const sysPath of systemPaths) {
      if (normalized.toLowerCase().startsWith(sysPath.toLowerCase())) {
        return { valid: false, error: 'System paths are not allowed' };
      }
    }

    // Check if directory exists or can be created
    if (!fs.existsSync(normalized)) {
      try {
        fs.mkdirSync(normalized, { recursive: true });
      } catch (err) {
        return { valid: false, error: `Cannot create directory: ${err}` };
      }
    }

    // Check if writable
    try {
      const testFile = path.join(normalized, '.write-test');
      fs.writeFileSync(testFile, 'test', 'utf-8');
      fs.unlinkSync(testFile);
    } catch (err) {
      return { valid: false, error: 'Directory is not writable' };
    }

    return { valid: true, normalized };
  } catch (error) {
    return { valid: false, error: `Invalid path: ${error}` };
  }
}

/**
 * Set the base rip folder with validation
 */
export function setBaseRipFolder(folderPath: string): {
  success: boolean;
  path?: string;
  error?: string;
} {
  const validation = validateBaseRipFolder(folderPath);

  if (!validation.valid) {
    return { success: false, error: validation.error };
  }

  try {
    updateSetting('paths.baseRipFolder', validation.normalized);
    return { success: true, path: validation.normalized };
  } catch (error) {
    return { success: false, error: `Failed to save: ${error}` };
  }
}

/**
 * Get the base rip folder
 */
export function getBaseRipFolder(): string {
  return getSetting<string>('paths.baseRipFolder');
}

/**
 * Set the last-used MakeMKV destination
 */
export function setLastMakemkvDestination(destination: string): void {
  try {
    updateSetting('paths.lastMakemkvDestination', destination);
    log.info('Last MakeMKV destination saved:', destination);
  } catch (error) {
    log.error('Failed to save last MakeMKV destination:', error);
  }
}

/**
 * Get the last-used MakeMKV destination (falls back to baseRipFolder)
 */
export function getLastMakemkvDestination(): string {
  const settings = loadSettings();
  return settings.paths.lastMakemkvDestination || settings.paths.baseRipFolder;
}

/**
 * Reload settings from disk (for hot-reload scenarios)
 */
export function reloadSettings(): Settings {
  settingsCache = null;
  return loadSettings();
}
