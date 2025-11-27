#!/usr/bin/env tsx

/**
 * Production build script
 */

import { spawn } from 'child_process';
import * as path from 'path';

const projectRoot = path.join(__dirname, '..');

async function main() {
  console.log('[build] Building for production...');

  // Build C# runner
  console.log('[build] Building C# runner...');
  await buildCSharpRunner();

  // Build main process
  console.log('[build] Building main process...');
  await runCommand('pnpm', ['build:main']);

  // Build renderer
  console.log('[build] Building renderer...');
  await runCommand('pnpm', ['build:renderer']);

  console.log('[build] Build complete!');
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

  console.log('[build] Building C# runner...');
  await runCommand('dotnet', [
    'build',
    'src/Runner.Service/Runner.Service.csproj',
    '-c', 'Release'
  ], runnerRoot);

  console.log('[build] Copying runner to resources...');
  // Copy ALL files (not just exe/dll/pdb) - the runner needs all its dependencies
  const excludePatterns = 'testhost.*,xunit.*,*Test*,Microsoft.TestPlatform.*,Microsoft.VisualStudio.TestPlatform.*,Microsoft.CodeCoverage.*';
  await runCommand('powershell', [
    '-Command',
    `Copy-Item -Path '${buildDir}\\*' -Destination '${resourcesDir}\\' -Recurse -Force -Exclude ${excludePatterns}`
  ]);

  console.log('[build] C# runner updated successfully');
}

main().catch((err) => {
  console.error('[build] Error:', err);
  process.exit(1);
});
