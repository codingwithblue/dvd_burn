import { useState } from 'react';
import { StartProcessForm } from '../components/Forms/StartProcessForm';
import { TilesGrid } from '../components/Tiles/TilesGrid';
import { LogViewer } from '../components/LogViewer/LogViewer';
import { useAppStore } from '../app/store';

export function RunTab() {
  const selectedRunId = useAppStore((state) => state.selectedRunId);

  return (
    <div className="flex flex-col h-full">
      {/* Start process form */}
      <div className="border-b border-gray-700 p-4">
        <StartProcessForm />
      </div>

      {/* Main area: tiles + logs */}
      <div className="flex-1 grid grid-cols-2 gap-4 p-4 overflow-hidden">
        {/* Left: Process tiles */}
        <div className="flex flex-col overflow-hidden">
          <h2 className="text-lg font-semibold mb-3">Active Processes</h2>
          <TilesGrid />
        </div>

        {/* Right: Log viewer */}
        <div className="flex flex-col overflow-hidden">
          <h2 className="text-lg font-semibold mb-3">Logs</h2>
          {selectedRunId ? (
            <LogViewer runId={selectedRunId} />
          ) : (
            <div className="flex items-center justify-center h-full text-gray-500">
              Select a process to view logs
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
