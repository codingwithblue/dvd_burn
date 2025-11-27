import { useEffect } from 'react';
import { useDvdStore } from '../app/stores/dvd-store';
import { Dvd } from '@dvd-runner/shared';

export function DvdTab() {
  const { drives, isLoading, error, refreshInventory, ejectDrive } = useDvdStore();

  useEffect(() => {
    // Load drives on mount
    refreshInventory();
  }, [refreshInventory]);

  const handleEject = async (drive: Dvd) => {
    if (drive.letter) {
      const success = await ejectDrive(drive.letter);
      if (success) {
        console.log(`Ejected drive ${drive.letter}`);
      }
    }
  };

  return (
    <div className="flex flex-col h-full bg-gray-900 text-gray-100">
      {/* Toolbar */}
      <div className="flex items-center justify-between px-6 py-4 bg-gray-800 border-b border-gray-700">
        <div className="flex items-center gap-4">
          <h1 className="text-xl font-semibold">DVD Drives</h1>
          <div className="text-sm text-gray-400">
            {drives.length} drive{drives.length !== 1 ? 's' : ''}
          </div>
        </div>
        <div className="flex items-center gap-2">
          <button
            onClick={() => refreshInventory()}
            disabled={isLoading}
            className="px-4 py-2 bg-blue-600 hover:bg-blue-700 disabled:bg-gray-600 disabled:cursor-not-allowed rounded text-sm transition-colors"
          >
            {isLoading ? 'Refreshing...' : 'Refresh'}
          </button>
        </div>
      </div>

      {/* Error message */}
      {error && (
        <div className="mx-6 mt-4 p-3 bg-red-900/30 border border-red-800 rounded text-sm text-red-200">
          {error}
        </div>
      )}

      {/* Drive grid */}
      <div className="flex-1 overflow-auto p-6">
        {drives.length === 0 && !isLoading ? (
          <div className="flex items-center justify-center h-full text-gray-500">
            No optical drives detected
          </div>
        ) : (
          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
            {drives.map((drive) => (
              <DriveCard key={drive.letter} drive={drive} onEject={handleEject} />
            ))}
          </div>
        )}
      </div>
    </div>
  );
}

interface DriveCardProps {
  drive: Dvd;
  onEject: (drive: Dvd) => void;
}

function DriveCard({ drive, onEject }: DriveCardProps) {
  const isReady = drive.isReadyForRip;
  const statusColor = isReady
    ? 'bg-green-900/30 border-green-800'
    : drive.mediaPresent
    ? 'bg-yellow-900/30 border-yellow-800'
    : 'bg-gray-800 border-gray-700';

  return (
    <div className={`rounded-lg border ${statusColor} p-4 transition-colors`}>
      {/* Header */}
      <div className="flex items-center justify-between mb-3">
        <div className="flex items-center gap-2">
          <div className="text-2xl font-mono font-bold">{drive.letter}:</div>
          <div className="text-sm text-gray-400">{drive.name}</div>
        </div>
        {drive.status && (
          <div className="px-2 py-1 bg-gray-700 rounded text-xs">{drive.status}</div>
        )}
      </div>

      {/* Media info */}
      {drive.label && (
        <div className="mb-2">
          <div className="text-sm font-medium">{drive.label}</div>
          <div className="text-xs text-gray-400">{drive.fs || 'Unknown format'}</div>
        </div>
      )}

      {/* Size info */}
      {drive.sizeGB != null && drive.sizeGB > 0 && (
        <div className="mb-3 text-sm text-gray-300">
          {drive.sizeGB.toFixed(2)} GB
          {drive.freeGB != null && ` (${drive.freeGB.toFixed(2)} GB free)`}
        </div>
      )}

      {/* Status indicators */}
      <div className="flex flex-wrap gap-2 mb-3 text-xs">
        <StatusBadge
          label="Media"
          value={drive.mediaPresent ? 'Present' : 'Empty'}
          variant={drive.mediaPresent ? 'success' : 'neutral'}
        />
        <StatusBadge
          label="Volume"
          value={drive.volumeMounted ? 'Mounted' : 'Not mounted'}
          variant={drive.volumeMounted ? 'success' : 'neutral'}
        />
        {drive.trayOpen && <StatusBadge label="Tray" value="Open" variant="warning" />}
      </div>

      {/* Ready indicator */}
      {isReady && (
        <div className="mb-3 px-2 py-1 bg-green-900/50 border border-green-700 rounded text-xs text-green-200">
          ✓ Ready for rip
        </div>
      )}

      {/* Diagnostics Warning */}
      {(drive.isHealthy === false || drive.isPioMode || drive.warningMessage) && (
        <div className="mb-3 px-3 py-2 bg-red-900/40 border border-red-700 rounded">
          <div className="flex items-start gap-2">
            <span className="text-red-400 text-lg">⚠</span>
            <div className="flex-1">
              <div className="text-sm font-semibold text-red-200 mb-1">Performance Warning</div>
              {drive.isPioMode && (
                <div className="text-xs text-red-300 mb-1">
                  <strong>PIO Mode Detected!</strong> Drive will rip at ~1-2 MB/s (very slow)
                </div>
              )}
              {drive.warningMessage && (
                <div className="text-xs text-red-300 mb-1">{drive.warningMessage}</div>
              )}
              {drive.transferMode && (
                <div className="text-xs text-gray-400">Transfer Mode: {drive.transferMode}</div>
              )}
              {drive.estimatedSpeedMBps != null && (
                <div className="text-xs text-gray-400">
                  Estimated Speed: {drive.estimatedSpeedMBps.toFixed(1)} MB/s
                  {drive.isPioMode && ' (VERY SLOW - Fix PIO mode!)'}
                </div>
              )}
            </div>
          </div>
        </div>
      )}

      {/* Performance Info (when healthy) */}
      {drive.isHealthy === true && drive.estimatedSpeedMBps != null && (
        <div className="mb-3 px-2 py-1 bg-blue-900/30 border border-blue-800 rounded text-xs text-blue-200">
          <div className="flex justify-between items-center">
            <span>Estimated Speed:</span>
            <span className="font-semibold">{drive.estimatedSpeedMBps.toFixed(1)} MB/s</span>
          </div>
          {drive.transferMode && (
            <div className="text-gray-400 mt-0.5">Mode: {drive.transferMode}</div>
          )}
        </div>
      )}

      {/* Actions */}
      <div className="flex gap-2">
        <button
          onClick={() => onEject(drive)}
          disabled={!drive.mediaPresent}
          className="flex-1 px-3 py-1.5 bg-gray-700 hover:bg-gray-600 disabled:bg-gray-800 disabled:cursor-not-allowed rounded text-sm transition-colors"
        >
          Eject
        </button>
      </div>
    </div>
  );
}

interface StatusBadgeProps {
  label: string;
  value: string;
  variant: 'success' | 'warning' | 'neutral';
}

function StatusBadge({ label, value, variant }: StatusBadgeProps) {
  const colors = {
    success: 'bg-green-900/30 text-green-200',
    warning: 'bg-yellow-900/30 text-yellow-200',
    neutral: 'bg-gray-700 text-gray-300',
  };

  return (
    <div className={`px-2 py-0.5 rounded ${colors[variant]}`}>
      {label}: {value}
    </div>
  );
}
