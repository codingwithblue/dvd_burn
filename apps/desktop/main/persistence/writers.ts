import * as fs from 'fs';
import * as path from 'path';
import log from 'electron-log';
import { getLogsDir } from '../system/paths';
import { insertLogFts } from './db';

/**
 * Appends events to NDJSON log files
 */
export class NdjsonLogger {
  private stream: fs.WriteStream | null = null;
  private filePath: string;

  constructor(public runId: string) {
    const logsDir = getLogsDir();
    this.filePath = path.join(logsDir, `${runId}.ndjson`);

    this.stream = fs.createWriteStream(this.filePath, {
      flags: 'a',
      encoding: 'utf8',
    });
  }

  write(event: unknown) {
    if (!this.stream) return;

    const json = JSON.stringify(event);
    this.stream.write(json + '\n');

    // Index in FTS if it's a log line
    const evt = event as { type?: string; runId?: string; pid?: number; msg?: string };
    if (evt.type === 'log.line' && evt.msg) {
      try {
        insertLogFts(evt.runId || this.runId, evt.pid || 0, evt.msg);
      } catch (error) {
        log.error('Failed to index log in FTS:', error);
      }
    }
  }

  flush() {
    // Write streams auto-flush, but we can call this for explicit flush
    // In Node.js, fs.WriteStream doesn't have a flush method, data is written immediately
  }

  close() {
    if (this.stream) {
      this.stream.end();
      this.stream = null;
    }
  }
}

// Logger registry
const loggers = new Map<string, NdjsonLogger>();

export function getLogger(runId: string): NdjsonLogger {
  let logger = loggers.get(runId);
  if (!logger) {
    logger = new NdjsonLogger(runId);
    loggers.set(runId, logger);
  }
  return logger;
}

export function closeLogger(runId: string) {
  const logger = loggers.get(runId);
  if (logger) {
    logger.close();
    loggers.delete(runId);
  }
}
