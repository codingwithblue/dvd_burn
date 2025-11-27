#!/usr/bin/env tsx

/**
 * Post-install script: Copy C# runner to resources
 */

import * as fs from 'fs';
import * as path from 'path';

const projectRoot = path.join(__dirname, '..');
const runnerSrc = path.join(projectRoot, '../../native/runner/src/Runner.Service/bin/Release/net8.0-windows/win-x64/publish');
const runnerDest = path.join(projectRoot, 'resources/runner');

async function main() {
  console.log('[postinstall] Checking for C# runner build...');

  if (!fs.existsSync(runnerSrc)) {
    console.log('[postinstall] C# runner not built yet. Run "pnpm build:native" first.');
    console.log('[postinstall] Creating placeholder directory...');
    fs.mkdirSync(runnerDest, { recursive: true });
    return;
  }

  console.log('[postinstall] Copying runner from:', runnerSrc);
  console.log('[postinstall] Copying runner to:', runnerDest);

  // Clean dest
  if (fs.existsSync(runnerDest)) {
    fs.rmSync(runnerDest, { recursive: true });
  }

  // Copy
  fs.mkdirSync(runnerDest, { recursive: true });
  copyRecursive(runnerSrc, runnerDest);

  console.log('[postinstall] Runner copied successfully');
}

function copyRecursive(src: string, dest: string) {
  if (!fs.existsSync(src)) return;

  const stat = fs.statSync(src);

  if (stat.isDirectory()) {
    fs.mkdirSync(dest, { recursive: true });
    for (const file of fs.readdirSync(src)) {
      copyRecursive(path.join(src, file), path.join(dest, file));
    }
  } else {
    fs.copyFileSync(src, dest);
  }
}

main().catch((err) => {
  console.error('[postinstall] Error:', err);
  process.exit(1);
});
