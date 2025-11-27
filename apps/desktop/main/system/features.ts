import * as fs from 'fs';
import * as path from 'path';
import log from 'electron-log';

/**
 * Feature flags configuration
 */
export interface Features {
  tabs: {
    dvd: boolean;
    makemkv: boolean;
  };
  makemkv: {
    autoRipOnInsert: boolean;
    minLengthSeconds: number;
    mode: 'auto' | 'conpty' | 'pipes';
  };
}

let featuresCache: Features | null = null;

/**
 * Get the features config file path
 */
function getFeaturesPath(): string {
  // In development: E:\projects\processhandler\configs\features.json
  // In production: <app-root>\configs\features.json
  const isDev = process.env.NODE_ENV === 'development' || !process.resourcesPath;

  if (isDev) {
    // Development: Go up from apps/desktop/main to project root
    return path.join(__dirname, '../../../../configs/features.json');
  } else {
    // Production: configs folder next to app executable
    return path.join(process.resourcesPath, 'configs', 'features.json');
  }
}

/**
 * Load and validate features configuration
 */
export function loadFeatures(): Features {
  if (featuresCache) {
    return featuresCache;
  }

  const featuresPath = getFeaturesPath();

  try {
    // Check if file exists
    if (!fs.existsSync(featuresPath)) {
      log.warn(`Features config not found at ${featuresPath}, using defaults`);
      return getDefaultFeatures();
    }

    // Read and parse
    const content = fs.readFileSync(featuresPath, 'utf-8');
    const features = JSON.parse(content) as Features;

    // Validate structure
    if (!features.tabs || typeof features.tabs.dvd !== 'boolean' || typeof features.tabs.makemkv !== 'boolean') {
      throw new Error('Invalid tabs configuration');
    }

    if (!features.makemkv || typeof features.makemkv.autoRipOnInsert !== 'boolean') {
      throw new Error('Invalid makemkv configuration');
    }

    log.info('Features loaded:', features);
    featuresCache = features;
    return features;
  } catch (error) {
    log.error('Failed to load features config:', error);
    log.warn('Using default features');
    return getDefaultFeatures();
  }
}

/**
 * Get default features (fallback)
 */
function getDefaultFeatures(): Features {
  return {
    tabs: {
      dvd: true,
      makemkv: true,
    },
    makemkv: {
      autoRipOnInsert: false,
      minLengthSeconds: 1200,
      mode: 'auto',
    },
  };
}

/**
 * Get a specific feature value using dot notation path
 * Example: getFeature<boolean>('tabs.dvd')
 */
export function getFeature<T>(path: string): T {
  const features = loadFeatures();
  const parts = path.split('.');
  let value: any = features;

  for (const part of parts) {
    if (value && typeof value === 'object' && part in value) {
      value = value[part];
    } else {
      throw new Error(`Feature path not found: ${path}`);
    }
  }

  return value as T;
}

/**
 * Check if a tab is enabled
 */
export function isTabEnabled(tabName: 'dvd' | 'makemkv'): boolean {
  try {
    return getFeature<boolean>(`tabs.${tabName}`);
  } catch {
    return false;
  }
}

/**
 * Reload features from disk (for hot-reload scenarios)
 */
export function reloadFeatures(): Features {
  featuresCache = null;
  return loadFeatures();
}
