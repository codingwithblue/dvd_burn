// Named pipe names
export const PIPE_NAMES = {
    CONTROL: 'DvdrRunnerCtl',
    STREAM: 'DvdrRunnerStream',
};
// Performance budgets
export const PERF = {
    BATCH_MAX_LINES: 250,
    BATCH_MAX_MS: 200,
    UI_UPDATE_FPS: 20,
    VISIBLE_LOG_BUFFER: 10000,
    SPAWN_TO_FIRST_LINE_MS: 150,
    KILL_TIMEOUT_MS: 2000,
};
// Retention settings
export const RETENTION = {
    MAX_RUNS: 100,
    MAX_LOG_SIZE_MB: 100,
    FLUSH_INTERVAL_MS: 200,
};
// RPC method names
export const RPC_METHODS = {
    START: 'Runner.Start',
    KILL_TREE: 'Runner.KillTree',
    RESIZE_PTY: 'Runner.ResizePty',
    LIST_RUNS: 'Runner.ListRuns',
    GET_RANGE: 'Logs.GetRange',
    SUBSCRIBE: 'Logs.Subscribe',
    DIAG_INVOKE: 'Diagnostics.Invoke',
};
// IPC channel names
export const IPC_CHANNELS = {
    RPC_REQUEST: 'rpc:request',
    RPC_RESPONSE: 'rpc:response',
    STREAM_EVENT: 'stream:event',
    STREAM_BATCH: 'stream:batch',
};
// Diagnostic actions
export const DIAG_ACTIONS = {
    PROC_INSPECT: 'proc.inspect',
    PROC_CHILDREN: 'proc.children',
    PROC_KILL_TREE: 'proc.killTree',
    PROC_DUMP: 'proc.dump',
    PROC_PRIORITY: 'proc.priority',
    PROC_AFFINITY: 'proc.affinity',
    HANG_CHECK: 'hang.check',
    HANG_WAITCHAIN: 'hang.waitchain',
    PERF_SAMPLE: 'perf.sample',
};
