import * as path from 'path';
import log from 'electron-log';

/**
 * Validates and sanitizes executable paths
 */
export function validateExePath(exePath: string): boolean {
  // Basic validation
  if (!exePath || typeof exePath !== 'string') {
    return false;
  }

  // Must be absolute or in PATH
  if (!path.isAbsolute(exePath) && !exePath.includes(path.sep)) {
    // Treat as command name (e.g., "cmd.exe", "notepad")
    return true;
  }

  // Check for suspicious patterns
  const suspicious = ['..', '\x00', '\r', '\n'];
  if (suspicious.some((pattern) => exePath.includes(pattern))) {
    log.warn('Suspicious exe path rejected:', exePath);
    return false;
  }

  return true;
}

/**
 * Sanitizes environment variables
 */
export function sanitizeEnv(env?: Record<string, string>): Record<string, string> | undefined {
  if (!env) return undefined;

  const sanitized: Record<string, string> = {};
  const sensitiveKeys = ['PASSWORD', 'SECRET', 'TOKEN', 'KEY', 'API_KEY'];

  for (const [key, value] of Object.entries(env)) {
    // Skip sensitive keys
    const keyUpper = key.toUpperCase();
    if (sensitiveKeys.some((pattern) => keyUpper.includes(pattern))) {
      log.warn('Sensitive env var masked:', key);
      sanitized[key] = '[REDACTED]';
      continue;
    }

    sanitized[key] = value;
  }

  return sanitized;
}

/**
 * Validates arguments array
 */
export function validateArgs(args: unknown): args is string[] {
  if (!Array.isArray(args)) {
    return false;
  }

  return args.every((arg) => typeof arg === 'string');
}
