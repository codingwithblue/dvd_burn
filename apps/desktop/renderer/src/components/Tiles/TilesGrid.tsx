import { useAppStore } from '../../app/store';
import { ProcessTile } from './ProcessTile';

export function TilesGrid() {
  const runs = useAppStore((state) => state.runs);
  const processes = useAppStore((state) => state.processes);

  // Filter to only show runs that are still running (no exit code and not killed)
  const runList = Array.from(runs.values()).filter(
    (run) => run.exitCode === undefined && run.status !== 'killed'
  );

  if (runList.length === 0) {
    return (
      <div className="flex items-center justify-center h-full text-gray-500">
        No processes running
      </div>
    );
  }

  return (
    <div className="overflow-auto">
      <div className="grid grid-cols-1 gap-3">
        {runList.map((run) => {
          const procs = processes.get(run.runId) || [];
          return (
            <div key={run.runId}>
              {/* Root process */}
              <ProcessTile
                runId={run.runId}
                pid={run.rootPid}
                exe={run.exe}
                status={run.exitCode !== undefined ? 'exited' : 'running'}
                exitCode={run.exitCode}
                isRoot
              />

              {/* Child processes */}
              {procs.map((proc) => (
                <div key={proc.pid} className="ml-6 mt-2">
                  <ProcessTile
                    runId={run.runId}
                    pid={proc.pid}
                    exe={proc.exe}
                    status={proc.status}
                    exitCode={proc.exitCode}
                  />
                </div>
              ))}
            </div>
          );
        })}
      </div>
    </div>
  );
}
