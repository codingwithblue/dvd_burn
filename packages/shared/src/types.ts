import { z } from 'zod';
import {
  EventSchema,
  LogLineEventSchema,
  ProcStartEventSchema,
  ProcExitEventSchema,
  ProcSpawnEventSchema,
  TreeUpdateEventSchema,
  DiagResultEventSchema,
  ErrorEventSchema,
  LogOmittedEventSchema,
  StartRequestSchema,
  StartResponseSchema,
  KillTreeRequestSchema,
  KillTreeResponseSchema,
  ResizePtyRequestSchema,
  ResizePtyResponseSchema,
  ListRunsResponseSchema,
  GetRangeRequestSchema,
  GetRangeResponseSchema,
  DiagnosticInvokeRequestSchema,
  DiagnosticInvokeResponseSchema,
} from './schemas';

// Event types
export type Event = z.infer<typeof EventSchema>;
export type LogLineEvent = z.infer<typeof LogLineEventSchema>;
export type ProcStartEvent = z.infer<typeof ProcStartEventSchema>;
export type ProcExitEvent = z.infer<typeof ProcExitEventSchema>;
export type ProcSpawnEvent = z.infer<typeof ProcSpawnEventSchema>;
export type TreeUpdateEvent = z.infer<typeof TreeUpdateEventSchema>;
export type DiagResultEvent = z.infer<typeof DiagResultEventSchema>;
export type ErrorEvent = z.infer<typeof ErrorEventSchema>;
export type LogOmittedEvent = z.infer<typeof LogOmittedEventSchema>;

// RPC Request/Response types
export type StartRequest = z.infer<typeof StartRequestSchema>;
export type StartResponse = z.infer<typeof StartResponseSchema>;
export type KillTreeRequest = z.infer<typeof KillTreeRequestSchema>;
export type KillTreeResponse = z.infer<typeof KillTreeResponseSchema>;
export type ResizePtyRequest = z.infer<typeof ResizePtyRequestSchema>;
export type ResizePtyResponse = z.infer<typeof ResizePtyResponseSchema>;
export type ListRunsResponse = z.infer<typeof ListRunsResponseSchema>;
export type GetRangeRequest = z.infer<typeof GetRangeRequestSchema>;
export type GetRangeResponse = z.infer<typeof GetRangeResponseSchema>;
export type DiagnosticInvokeRequest = z.infer<typeof DiagnosticInvokeRequestSchema>;
export type DiagnosticInvokeResponse = z.infer<typeof DiagnosticInvokeResponseSchema>;

// Process mode
export type ProcessMode = 'conpty' | 'pipes' | 'auto';

// Process status
export type ProcessStatus = 'running' | 'exited' | 'hung' | 'killed';

// Diagnostic action types
export type DiagnosticAction =
  | 'proc.inspect'
  | 'proc.children'
  | 'proc.killTree'
  | 'proc.dump'
  | 'proc.priority'
  | 'proc.affinity'
  | 'hang.check'
  | 'hang.waitchain'
  | 'perf.sample';

// Run metadata
export interface RunMetadata {
  runId: string;
  rootPid: number;
  exe: string;
  args: string[];
  cwd: string;
  mode: ProcessMode;
  startTs: string;
  endTs?: string;
  exitCode?: number;
}

// Process info
export interface ProcessInfo {
  pid: number;
  runId: string;
  ppid: number;
  exe: string;
  args: string[];
  startTs: string;
  endTs?: string;
  exitCode?: number;
  status: ProcessStatus;
  inJob: boolean;
}

// Diagnostic result data types
export interface ProcInspectResult {
  pid: number;
  imagePath: string;
  commandLine: string;
  creationTime: string;
  exitTime?: string;
  kernelTime: number;
  userTime: number;
  workingSetSize: number;
  peakWorkingSetSize: number;
  pagefileUsage: number;
}

export interface ProcChildrenResult {
  children: Array<{
    pid: number;
    ppid: number;
    name: string;
    exe: string;
  }>;
}

export interface ProcDumpResult {
  path: string;
  size: number;
  dumpType: string;
}

export interface HangCheckResult {
  isHung: boolean;
  hwnd?: number;
  timeout: number;
}

export interface WaitChainResult {
  nodes: Array<{
    type: string;
    name: string;
    status: string;
  }>;
}

export interface PerfSampleResult {
  pid: number;
  cpuPercent: number;
  memoryMB: number;
  handleCount: number;
  threadCount: number;
}
