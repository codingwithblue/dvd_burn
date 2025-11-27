import { z } from 'zod';
// Base event schema
const BaseEventSchema = z.object({
    ts: z.string(), // ISO 8601 timestamp
    type: z.string(),
    runId: z.string(),
    pid: z.number().int(),
    level: z.enum(['info', 'warn', 'error', 'debug']),
    msg: z.string(),
});
// Log line event
export const LogLineEventSchema = BaseEventSchema.extend({
    type: z.literal('log.line'),
    stream: z.enum(['stdout', 'stderr']),
    bytes: z.number().int(),
    seq: z.number().int(),
});
// Process start event
export const ProcStartEventSchema = BaseEventSchema.extend({
    type: z.literal('proc.start'),
    exe: z.string(),
    args: z.array(z.string()),
    cwd: z.string(),
    job: z.boolean(),
    mode: z.enum(['conpty', 'pipes']),
});
// Process exit event
export const ProcExitEventSchema = BaseEventSchema.extend({
    type: z.literal('proc.exit'),
    exitCode: z.number().int(),
    durationMs: z.number().int(),
});
// Process spawn event (child discovered via ETW)
export const ProcSpawnEventSchema = BaseEventSchema.extend({
    type: z.literal('proc.spawn'),
    childPid: z.number().int(),
    ppid: z.number().int(),
    exe: z.string().optional(),
});
// Tree update event
export const TreeUpdateEventSchema = BaseEventSchema.extend({
    type: z.literal('tree.update'),
    procs: z.array(z.object({
        pid: z.number().int(),
        ppid: z.number().int(),
        inJob: z.boolean(),
    })),
});
// Diagnostic result event
export const DiagResultEventSchema = BaseEventSchema.extend({
    type: z.literal('diag.result'),
    action: z.string(),
    status: z.enum(['ok', 'error']),
    data: z.unknown().optional(),
    error: z.string().optional(),
});
// Error event
export const ErrorEventSchema = BaseEventSchema.extend({
    type: z.literal('error'),
    code: z.string(),
    detail: z.string(),
});
// Log omitted event (sparse marker)
export const LogOmittedEventSchema = BaseEventSchema.extend({
    type: z.literal('log.omitted'),
    omitted: z.number().int(),
    range: z.object({
        fromSeq: z.number().int(),
        toSeq: z.number().int(),
    }),
});
// Union of all event types
export const EventSchema = z.discriminatedUnion('type', [
    LogLineEventSchema,
    ProcStartEventSchema,
    ProcExitEventSchema,
    ProcSpawnEventSchema,
    TreeUpdateEventSchema,
    DiagResultEventSchema,
    ErrorEventSchema,
    LogOmittedEventSchema,
]);
// RPC Request/Response schemas
// Runner.Start
export const StartRequestSchema = z.object({
    exe: z.string(),
    args: z.array(z.string()).default([]),
    cwd: z.string().optional(),
    env: z.record(z.string()).optional(),
    mode: z.enum(['conpty', 'pipes', 'auto']).default('auto'),
    timeLimits: z
        .object({
        graceMs: z.number().int().default(5000),
        killMs: z.number().int().default(15000),
    })
        .optional(),
});
export const StartResponseSchema = z.object({
    runId: z.string(),
    pid: z.number().int(),
    mode: z.enum(['conpty', 'pipes']),
});
// Runner.KillTree
export const KillTreeRequestSchema = z.object({
    runId: z.string().optional(),
    pid: z.number().int().optional(),
});
export const KillTreeResponseSchema = z.object({
    ok: z.boolean(),
    killedPids: z.array(z.number().int()).optional(),
    error: z.string().optional(),
});
// Runner.ResizePty
export const ResizePtyRequestSchema = z.object({
    runId: z.string(),
    cols: z.number().int(),
    rows: z.number().int(),
});
export const ResizePtyResponseSchema = z.object({
    ok: z.boolean(),
});
// Runner.ListRuns
export const ListRunsResponseSchema = z.object({
    runs: z.array(z.object({
        runId: z.string(),
        rootPid: z.number().int(),
        exe: z.string(),
        startTs: z.string(),
        endTs: z.string().optional(),
        mode: z.enum(['conpty', 'pipes']),
        exitCode: z.number().int().optional(),
    })),
});
// Logs.GetRange
export const GetRangeRequestSchema = z.object({
    runId: z.string(),
    pid: z.number().int().optional(),
    fromSeq: z.number().int(),
    toSeq: z.number().int(),
});
export const GetRangeResponseSchema = z.object({
    lines: z.array(EventSchema),
});
// Diagnostics.Invoke
export const DiagnosticInvokeRequestSchema = z.object({
    action: z.string(),
    pid: z.number().int(),
    params: z.record(z.unknown()).optional(),
});
export const DiagnosticInvokeResponseSchema = z.object({
    status: z.enum(['ok', 'error']),
    data: z.unknown().optional(),
    error: z.string().optional(),
});
