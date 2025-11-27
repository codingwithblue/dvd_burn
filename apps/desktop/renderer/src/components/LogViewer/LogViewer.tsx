import { useState, useEffect, useRef } from 'react';
import { useIpc } from '../../hooks/useIpc';

interface LogViewerProps {
  runId: string;
  pid?: number;
}

interface LogLine {
  seq: number;
  ts: string;
  runId: string;
  pid: number;
  stream: string;
  data: string;
  bytes: number;
}

export function LogViewer({ runId, pid }: LogViewerProps) {
  const [logs, setLogs] = useState<LogLine[]>([]);
  const [mode, setMode] = useState<'raw' | 'json'>('raw');
  const scrollRef = useRef<HTMLDivElement>(null);
  const { getLogs } = useIpc();

  // Fetch initial logs and poll for updates (real-time streaming)
  useEffect(() => {
    let lastSeq = 0;

    const fetchLogs = async () => {
      try {
        const response = await getLogs(runId, 0, 10000);

        if (response && response.lines && Array.isArray(response.lines)) {
          const logLines = response.lines.map((line: LogLine) => {
            lastSeq = Math.max(lastSeq, line.seq);
            return line;
          });
          setLogs(logLines);
        }
      } catch (err) {
        console.error('Failed to fetch logs:', err);
      }
    };

    const fetchNewLogs = async () => {
      try {
        // Fetch logs since last known sequence
        const response = await getLogs(runId, lastSeq + 1, lastSeq + 1000);

        if (response && response.lines && Array.isArray(response.lines) && response.lines.length > 0) {
          const newLogLines = response.lines.map((line: LogLine) => {
            lastSeq = Math.max(lastSeq, line.seq);
            return line;
          });

          setLogs((prev) => [...prev, ...newLogLines].slice(-1000)); // Keep last 1000 lines
        }
      } catch (err) {
        // Silently ignore errors in polling (process might have exited)
      }
    };

    setLogs([]); // Clear logs when switching runs
    fetchLogs();

    // Poll for new logs every 200ms for smooth real-time updates
    const interval = setInterval(fetchNewLogs, 200);

    return () => clearInterval(interval);
  }, [runId, mode, getLogs]);

  // Auto-scroll to bottom
  useEffect(() => {
    if (scrollRef.current) {
      scrollRef.current.scrollTop = scrollRef.current.scrollHeight;
    }
  }, [logs]);

  return (
    <div className="flex flex-col h-full border border-gray-700 rounded-lg overflow-hidden">
      {/* Toolbar */}
      <div className="flex items-center justify-between bg-gray-800 px-3 py-2 border-b border-gray-700">
        <div className="flex gap-2">
          <button
            className={`px-3 py-1 text-sm rounded ${
              mode === 'raw' ? 'bg-blue-600 text-white' : 'bg-gray-700 text-gray-300'
            }`}
            onClick={() => setMode('raw')}
          >
            Raw
          </button>
          <button
            className={`px-3 py-1 text-sm rounded ${
              mode === 'json' ? 'bg-blue-600 text-white' : 'bg-gray-700 text-gray-300'
            }`}
            onClick={() => setMode('json')}
          >
            JSON
          </button>
        </div>

        <button
          className="text-sm text-gray-400 hover:text-gray-200"
          onClick={() => setLogs([])}
        >
          Clear
        </button>
      </div>

      {/* Log content */}
      <div
        ref={scrollRef}
        className="flex-1 overflow-auto bg-gray-900 p-3 font-mono text-sm"
      >
        {logs.length === 0 ? (
          <div className="text-gray-500 text-center mt-8">No logs yet</div>
        ) : (
          logs.map((line, i) => {
            // Determine stream color
            const streamColor = line.stream === 'stderr' ? 'text-red-400' : 'text-blue-400';
            const streamBg = line.stream === 'stderr' ? 'bg-red-900/20' : 'bg-blue-900/20';

            if (mode === 'json') {
              return (
                <div key={i} className="text-gray-300 hover:bg-gray-800 px-1">
                  {JSON.stringify(line)}
                </div>
              );
            }

            return (
              <div key={i} className="flex items-start gap-2 hover:bg-gray-800 px-1 py-0.5">
                <span className="text-gray-500 text-xs shrink-0">
                  {new Date(line.ts).toLocaleTimeString()}
                </span>
                <span className="text-gray-400 font-bold shrink-0" title="Process ID">
                  PID {line.pid}
                </span>
                <span className={`px-1.5 py-0.5 text-xs rounded shrink-0 ${streamBg} ${streamColor}`}>
                  {line.stream}
                </span>
                <span className="text-gray-300 break-all">
                  {line.data}
                </span>
              </div>
            );
          })
        )}
      </div>
    </div>
  );
}
