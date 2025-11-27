#!/usr/bin/env node
/**
 * Setup script - Copies settings.sample.json to settings.json if it doesn't exist
 */

const fs = require('fs');
const path = require('path');

const rootDir = path.join(__dirname, '..');
const samplePath = path.join(rootDir, 'configs', 'settings.sample.json');
const targetPath = path.join(rootDir, 'configs', 'settings.json');

try {
  // Check if settings.json already exists
  if (fs.existsSync(targetPath)) {
    console.log('✓ configs/settings.json already exists');
    process.exit(0);
  }

  // Ensure configs directory exists
  const configsDir = path.join(rootDir, 'configs');
  if (!fs.existsSync(configsDir)) {
    fs.mkdirSync(configsDir, { recursive: true });
  }

  // Copy sample to settings.json
  if (fs.existsSync(samplePath)) {
    fs.copyFileSync(samplePath, targetPath);
    console.log('✓ Created configs/settings.json from sample');
    console.log('→ Edit configs/settings.json with your paths:');
    console.log('  - paths.baseRipFolder: Base directory for DVD rips');
    console.log('  - tools.makemkvcon: Path to makemkvcon64.exe');
  } else {
    console.warn('⚠ Warning: configs/settings.sample.json not found');
    console.warn('  The app will create default settings.json on first run');
  }
} catch (error) {
  console.error('Error setting up config:', error.message);
  process.exit(1);
}
