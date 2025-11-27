#!/usr/bin/env tsx

/**
 * Development launcher: Start Vite dev server + Electron
 */

import { spawn } from 'child_process';
import * as path from 'path';

const projectRoot = path.join(__dirname, '..');

async function main() {
  console.log('[dev] Starting development mode...');

  // Build C# runner
  console.log('[dev] Building C# runner...');
  await buildCSharpRunner();

  // Build main process (shared should already be built by setup-dev.ps1)
  console.log('[dev] Building main process...');
  await runCommand('pnpm', ['build:main']);

  // Start Vite dev server
  console.log('[dev] Starting Vite dev server...');
  const vite = spawn('pnpm', ['vite'], {
    cwd: projectRoot,
    stdio: 'inherit',
    shell: true,
  });

  // Wait a bit for Vite to start
  await new Promise((resolve) => setTimeout(resolve, 3000));

  // Start Electron
  console.log('[dev] Starting Electron...');
  const electron = spawn('electron', ['.'], {
    cwd: projectRoot,
    stdio: 'inherit',
    shell: true,
    env: {
      ...process.env,
      NODE_ENV: 'development',
      VITE_DEV_SERVER_URL: 'http://localhost:1333',
    },
  });

  // Handle cleanup
  const cleanup = () => {
    console.log('[dev] Cleaning up...');
    vite.kill();
    electron.kill();
    process.exit(0);
  };

  process.on('SIGINT', cleanup);
  process.on('SIGTERM', cleanup);

  electron.on('exit', () => {
    cleanup();
  });
}

async function runCommand(cmd: string, args: string[], cwd?: string): Promise<void> {
  return new Promise((resolve, reject) => {
    const proc = spawn(cmd, args, {
      cwd: cwd || projectRoot,
      stdio: 'inherit',
      shell: true,
    });

    proc.on('exit', (code) => {
      if (code === 0) {
        resolve();
      } else {
        reject(new Error(`Command failed with code ${code}`));
      }
    });
  });
}

async function buildCSharpRunner() {
  const runnerRoot = path.join(projectRoot, '..', '..', 'native', 'runner');
  const buildDir = path.join(runnerRoot, 'src', 'Runner.Service', 'bin', 'Release', 'net8.0-windows', 'win-x64');
  const resourcesDir = path.join(projectRoot, 'resources', 'runner');

  console.log('[dev] Building C# runner...');
  await runCommand('dotnet', [
    'build',
    'src/Runner.Service/Runner.Service.csproj',
    '-c', 'Release'
  ], runnerRoot);

  console.log('[dev] Copying runner to resources...');
  // Copy ALL files (not just exe/dll/pdb) - the runner needs all its dependencies
  const excludePatterns = 'testhost.*,xunit.*,*Test*,Microsoft.TestPlatform.*,Microsoft.VisualStudio.TestPlatform.*,Microsoft.CodeCoverage.*';
  await runCommand('powershell', [
    '-Command',
    `Copy-Item -Path '${buildDir}\\*' -Destination '${resourcesDir}\\' -Recurse -Force -Exclude ${excludePatterns}`
  ]);

  console.log('[dev] C# runner updated successfully');
}

main().catch((err) => {
  console.error('[dev] Error:', err);
  process.exit(1);
});
