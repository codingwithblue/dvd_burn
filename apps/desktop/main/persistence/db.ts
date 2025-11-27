import Database from 'better-sqlite3';
import log from 'electron-log';
import { getDatabasePath } from '../system/paths';

let db: Database.Database | null = null;

export async function initializeDatabase() {
  const dbPath = getDatabasePath();
  log.info('Initializing database:', dbPath);

  db = new Database(dbPath);

  // Enable WAL mode for better concurrency
  db.pragma('journal_mode = WAL');

  // Run migrations
  await runMigrations();

  log.info('Database initialized');
}

async function runMigrations() {
  if (!db) throw new Error('Database not initialized');

  // Create runs table
  db.exec(`
    CREATE TABLE IF NOT EXISTS runs (
      runId TEXT PRIMARY KEY,
      rootPid INTEGER NOT NULL,
      exe TEXT NOT NULL,
      startTs TEXT NOT NULL,
      endTs TEXT,
      mode TEXT NOT NULL,
      exitCode INTEGER
    )
  `);

  // Create procs table
  db.exec(`
    CREATE TABLE IF NOT EXISTS procs (
      pid INTEGER NOT NULL,
      runId TEXT NOT NULL,
      ppid INTEGER NOT NULL,
      startTs TEXT NOT NULL,
      endTs TEXT,
      exitCode INTEGER,
      PRIMARY KEY (pid, runId),
      FOREIGN KEY (runId) REFERENCES runs(runId) ON DELETE CASCADE
    )
  `);

  // Create log_index table
  db.exec(`
    CREATE TABLE IF NOT EXISTS log_index (
      runId TEXT NOT NULL,
      pid INTEGER NOT NULL,
      filePath TEXT NOT NULL,
      byteStart INTEGER NOT NULL,
      byteEnd INTEGER NOT NULL,
      lineStart INTEGER NOT NULL,
      lineEnd INTEGER NOT NULL,
      PRIMARY KEY (runId, pid)
    )
  `);

  // Create FTS5 virtual table for log search
  db.exec(`
    CREATE VIRTUAL TABLE IF NOT EXISTS logs_fts USING fts5(
      runId,
      pid,
      msg,
      content='',
      tokenize='porter'
    )
  `);

  // Indexes
  db.exec('CREATE INDEX IF NOT EXISTS idx_runs_startTs ON runs(startTs)');
  db.exec('CREATE INDEX IF NOT EXISTS idx_procs_runId ON procs(runId)');

  log.info('Database migrations complete');
}

export function getDatabase(): Database.Database {
  if (!db) {
    throw new Error('Database not initialized');
  }
  return db;
}

export function closeDatabase() {
  if (db) {
    db.close();
    db = null;
  }
}

// Run management
export function insertRun(run: {
  runId: string;
  rootPid: number;
  exe: string;
  startTs: string;
  mode: string;
}) {
  const db = getDatabase();
  const stmt = db.prepare(`
    INSERT INTO runs (runId, rootPid, exe, startTs, mode)
    VALUES (?, ?, ?, ?, ?)
  `);
  stmt.run(run.runId, run.rootPid, run.exe, run.startTs, run.mode);
}

export function updateRunExit(runId: string, endTs: string, exitCode: number) {
  const db = getDatabase();
  const stmt = db.prepare(`
    UPDATE runs
    SET endTs = ?, exitCode = ?
    WHERE runId = ?
  `);
  stmt.run(endTs, exitCode, runId);
}

export function listRuns(limit = 100) {
  const db = getDatabase();
  const stmt = db.prepare(`
    SELECT * FROM runs
    ORDER BY startTs DESC
    LIMIT ?
  `);
  return stmt.all(limit);
}

// FTS search
export function searchLogs(query: string, limit = 100) {
  const db = getDatabase();
  const stmt = db.prepare(`
    SELECT runId, pid, msg
    FROM logs_fts
    WHERE logs_fts MATCH ?
    LIMIT ?
  `);
  return stmt.all(query, limit);
}

export function insertLogFts(runId: string, pid: number, msg: string) {
  const db = getDatabase();
  const stmt = db.prepare(`
    INSERT INTO logs_fts (runId, pid, msg)
    VALUES (?, ?, ?)
  `);
  stmt.run(runId, pid, msg);
}
