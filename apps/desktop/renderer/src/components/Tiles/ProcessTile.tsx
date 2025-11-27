import { useState, useEffect } from 'react';
import { useIpc } from '../../hooks/useIpc';
import { useAppStore } from '../../app/store';
import { useDvdStore } from '../../app/stores/dvd-store';
import type { ProcessStatus } from '@shared/types';

interface ProcessTileProps {
  runId: string;
  pid: number;
  exe: string;
  status: ProcessStatus;
  exitCode?: number;
  isRoot?: boolean;
}

interface ChildProcess {
  pid: number;
  name: string;
  parentPid: number;
  endTime?: string;
  isHung: boolean;
}

export function ProcessTile({
  runId,
  pid,
  exe,
  status,
  exitCode,
  isRoot = false,
}: ProcessTileProps) {
  const { killTree, rpcRequest } = useIpc();
  const setSelectedRun = useAppStore((state) => state.setSelectedRun);
  const updateRun = useAppStore((state) => state.updateRun);
  const progress = useAppStore((state) => state.progress.get(runId));
  const error = useAppStore((state) => state.errors.get(runId));
  const driveLetter = useAppStore((state) => state.driveMappings.get(runId));
  const { ejectDrive } = useDvdStore();
  const [expanded, setExpanded] = useState(false);
  const [childProcesses, setChildProcesses] = useState<ChildProcess[]>([]);
  const [isRootHung, setIsRootHung] = useState(false);

  // Helper function to determine if this is a MakeMKV rip process
  const isMakeMKVProcess = (exePath: string): boolean => {
    const lowerExe = exePath.toLowerCase();
    return lowerExe.includes('makemkvcon') || lowerExe.includes('makemkv');
  };

  // Helper function to determine rip status colors for MakeMKV processes
  const getRipStatusColor = (): string => {
    if (!isMakeMKVProcess(exe)) {
      // Not a MakeMKV process, use default color scheme
      return '';
    }

    // MakeMKV process - apply status-based color coding
    // Check for errors first (takes priority even if still running)
    if (error) {
      return 'border-red-500 bg-red-500/10';
    }

    if (status === 'running') {
      // Ripping in progress
      return 'border-green-500 bg-green-500/10';
    } else if (status === 'exited') {
      if (exitCode === 0) {
        // Success
        return 'border-blue-500 bg-blue-500/10';
      } else {
        // Error
        return 'border-red-500 bg-red-500/10';
      }
    } else if (status === 'killed') {
      // Killed - treat as error
      return 'border-red-500 bg-red-500/10';
    }

    // Default fallback
    return '';
  };

  const statusColors = {
    running: 'border-green-600 bg-green-900/10',
    exited: 'border-gray-600 bg-gray-800/50',
    hung: 'border-yellow-600 bg-yellow-900/10',
    killed: 'border-red-600 bg-red-900/10',
  };

  const statusText = {
    running: 'Running',
    exited: `Exited (${exitCode ?? '?'})`,
    hung: 'Hung',
    killed: 'Killed',
  };

  // Fetch real process tree from ETW
  useEffect(() => {
    const fetchProcessTree = async () => {
      try {
        const response = await rpcRequest('Runner.GetProcessTree', { runId });

        if (response && response.nodes && Array.isArray(response.nodes)) {
          // Check if root process is hung
          const rootNode = response.nodes.find((node: any) => node.pid === pid);
          if (rootNode && rootNode.isHung) {
            setIsRootHung(true);
          } else {
            setIsRootHung(false);
          }

          // Filter out root node and build child list
          const children = response.nodes
            .filter((node: any) => node.pid !== pid) // Exclude root
            .map((node: any) => ({
              pid: node.pid,
              name: node.imageFileName || 'unknown',
              parentPid: node.parentPid,
              endTime: node.endTime,
              isHung: node.isHung || false
            }));

          setChildProcesses(children);
        }
      } catch (err) {
        console.error('Failed to fetch process tree:', err);
      }
    };

    if (isRoot) {
      fetchProcessTree();

      // Poll for updates every 3 seconds while process is running
      // Reduced from 1s to 3s because hang detection can be slow (5s per hung window)
      if (status === 'running') {
        const interval = setInterval(fetchProcessTree, 3000);
        return () => clearInterval(interval);
      }
    }
  }, [runId, pid, isRoot, status, rpcRequest]);

  const handleKill = async () => {
    if (isRoot) {
      await killTree(runId);
      // Update the run status to killed
      updateRun(runId, {
        status: 'killed',
        exitCode: -1,
        endTs: new Date().toISOString()
      });
    }
  };

  const handleSelect = () => {
    setSelectedRun(runId);
  };

  // Determine border color based on rip status, hung status, or default status
  const ripStatusColor = getRipStatusColor();
  const borderColorClass = ripStatusColor
    ? ripStatusColor // MakeMKV rip status takes priority
    : isRootHung && status === 'running'
    ? 'border-yellow-500 bg-yellow-900/10'
    : statusColors[status];

  return (
    <div
      className={`border rounded-lg p-3 cursor-pointer transition-colors ${borderColorClass} hover:border-blue-500`}
      onClick={handleSelect}
    >
      <div className="flex items-start justify-between">
        <div className="flex-1 min-w-0">
          <div className="flex items-center gap-2 mb-1">
            {isRoot && (
              <span className="px-2 py-0.5 bg-blue-600 text-xs rounded">ROOT</span>
            )}
            <span className="font-mono text-sm text-gray-400">PID {pid}</span>
            {isRootHung && status === 'running' && (
              <span className="px-2 py-0.5 text-xs rounded bg-yellow-600 text-yellow-100 font-semibold">
                HUNG
              </span>
            )}
            <span
              className={`px-2 py-0.5 text-xs rounded font-semibold ${
                status === 'running'
                  ? 'bg-green-700 text-green-100'
                  : status === 'exited'
                  ? exitCode === 0 && isMakeMKVProcess(exe)
                    ? 'bg-green-700 text-green-100'
                    : 'bg-gray-700 text-gray-300'
                  : 'bg-red-700 text-red-100'
              }`}
            >
              {status === 'exited' && exitCode === 0 && isMakeMKVProcess(exe) ? '✓ Success' : statusText[status]}
            </span>
            {isRoot && childProcesses.length > 0 && (
              <button
                className="text-xs text-gray-400 hover:text-gray-200"
                onClick={(e) => {
                  e.stopPropagation();
                  setExpanded(!expanded);
                }}
              >
                {expanded ? '▼' : '▶'} {childProcesses.length} child{childProcesses.length > 1 ? 'ren' : ''}
              </button>
            )}
          </div>
          <p className="text-sm truncate" title={exe}>
            {exe}
          </p>

          {/* Progress bar for MakeMKV processes */}
          {isMakeMKVProcess(exe) && status === 'running' && progress !== undefined && (
            <div className="mt-2">
              <div className="flex items-center gap-2 text-xs text-gray-400 mb-1">
                <span>Progress:</span>
                <span className="font-mono">{progress.toFixed(1)}%</span>
              </div>
              <div className="w-full bg-gray-700 rounded-full h-2">
                <div
                  className="bg-green-500 h-2 rounded-full transition-all duration-300"
                  style={{ width: `${progress}%` }}
                />
              </div>
            </div>
          )}

          {/* Error banner for MakeMKV processes */}
          {isMakeMKVProcess(exe) && error && (
            <div className="mt-2 p-2 bg-red-900/30 border border-red-600 rounded text-xs">
              <div className="flex items-center justify-between gap-2">
                <div className="flex-1">
                  <div className="font-semibold text-red-200 mb-0.5">⚠️ Disc Error</div>
                  <div className="text-red-300">{error}</div>
                </div>
                {driveLetter && (
                  <button
                    onClick={(e) => {
                      e.stopPropagation();
                      ejectDrive(driveLetter);
                    }}
                    className="px-2 py-1 bg-red-700 hover:bg-red-600 rounded text-xs font-medium transition-colors whitespace-nowrap"
                    title={`Eject drive ${driveLetter}:`}
                  >
                    ⏏ Eject {driveLetter}:
                  </button>
                )}
              </div>
            </div>
          )}
        </div>

        {isRoot && status === 'running' && (
          <button
            className="btn-danger px-3 py-1 text-sm ml-3"
            onClick={(e) => {
              e.stopPropagation();
              handleKill();
            }}
          >
            Kill Tree
          </button>
        )}
      </div>

      {/* Child processes (expandable) */}
      {isRoot && expanded && childProcesses.length > 0 && (
        <div className="mt-3 ml-4 border-l-2 border-gray-700 pl-3 space-y-2">
          {childProcesses.map((child) => {
            // Determine process type based on image filename
            const getProcessType = (imageName: string): { type: string; color: string } => {
              const lower = imageName.toLowerCase();
              if (lower.includes('cmd.exe')) return { type: 'shell', color: 'bg-yellow-600' };
              if (lower.includes('powershell') || lower.includes('pwsh')) return { type: 'script', color: 'bg-purple-600' };
              if (lower.includes('git.exe')) return { type: 'vcs', color: 'bg-orange-600' };
              if (lower.includes('.exe') && lower.includes('processharness')) return { type: 'recursive', color: 'bg-pink-600' };
              if (lower.includes('conhost.exe')) return { type: 'console', color: 'bg-gray-600' };
              if (lower.includes('node') || lower.includes('npm')) return { type: 'runtime', color: 'bg-green-600' };
              if (lower.includes('.exe')) return { type: 'native', color: 'bg-blue-600' };
              return { type: 'unknown', color: 'bg-gray-500' };
            };

            const processType = getProcessType(child.name);
            const isAlive = !child.endTime;

            return (
              <div
                key={child.pid}
                className={`flex items-center gap-2 text-sm ${child.isHung ? 'border-l-2 border-yellow-500 pl-2' : ''}`}
              >
                <span className="text-gray-500">└─</span>
                <span className="font-mono text-gray-400">PID {child.pid}</span>
                <span className={`px-1.5 py-0.5 text-xs rounded ${processType.color} text-white`}>
                  {processType.type}
                </span>
                {child.isHung && (
                  <span className="px-1.5 py-0.5 text-xs rounded bg-yellow-600 text-yellow-100 font-semibold">
                    HUNG
                  </span>
                )}
                <span className="text-gray-500 truncate" title={child.name}>
                  {child.name.split('\\').pop() || child.name}
                </span>
                {!isAlive && (
                  <span className="text-xs text-gray-600">(exited)</span>
                )}
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}
