import { useState, useEffect } from 'react';

interface Process {
  pid: number;
  name: string;
  exe: string;
}

interface PickPidModalProps {
  isOpen: boolean;
  onClose: () => void;
  onSelect: (pid: number) => void;
}

export function PickPidModal({ isOpen, onClose, onSelect }: PickPidModalProps) {
  const [processes, setProcesses] = useState<Process[]>([]);
  const [search, setSearch] = useState('');
  const [loading, setLoading] = useState(false);

  useEffect(() => {
    if (isOpen) {
      loadProcesses();
    }
  }, [isOpen]);

  const loadProcesses = async () => {
    setLoading(true);
    try {
      // Get list of all running processes from system
      const result = await window.electronAPI.rpcRequest('Diagnostics.Invoke', {
        action: 'sys.listProcesses',
        pid: 0, // Not used for this action
      });

      if (result && Array.isArray((result as any).data?.processes)) {
        setProcesses((result as any).data.processes);
      }
    } catch (error) {
      console.error('Failed to load processes:', error);
      setProcesses([]);
    } finally {
      setLoading(false);
    }
  };

  const filteredProcesses = processes.filter((p) => {
    const searchLower = search.toLowerCase();
    return (
      p.pid.toString().includes(search) ||
      p.name.toLowerCase().includes(searchLower) ||
      p.exe.toLowerCase().includes(searchLower)
    );
  });

  const handleSelect = (pid: number) => {
    onSelect(pid);
    onClose();
    setSearch('');
  };

  if (!isOpen) return null;

  return (
    <div className="fixed inset-0 bg-black/50 flex items-center justify-center z-50">
      <div className="bg-gray-800 rounded-lg border border-gray-700 w-full max-w-2xl max-h-[80vh] flex flex-col">
        {/* Header */}
        <div className="p-4 border-b border-gray-700">
          <div className="flex items-center justify-between mb-3">
            <h2 className="text-xl font-semibold">Select Process (PID)</h2>
            <button
              onClick={onClose}
              className="text-gray-400 hover:text-gray-200 text-2xl leading-none"
            >
              ×
            </button>
          </div>

          {/* Search */}
          <input
            type="text"
            className="input w-full"
            placeholder="Search by PID, name, or path..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            autoFocus
          />
        </div>

        {/* Process list */}
        <div className="flex-1 overflow-auto p-4">
          {loading ? (
            <div className="text-center text-gray-500 py-8">Loading processes...</div>
          ) : filteredProcesses.length === 0 ? (
            <div className="text-center text-gray-500 py-8">
              {search ? 'No processes match your search' : 'No processes found'}
            </div>
          ) : (
            <div className="space-y-2">
              {filteredProcesses.map((proc) => (
                <button
                  key={proc.pid}
                  onClick={() => handleSelect(proc.pid)}
                  className="w-full text-left p-3 rounded bg-gray-900 hover:bg-gray-700 border border-gray-700 hover:border-blue-500 transition-colors"
                >
                  <div className="flex items-center justify-between mb-1">
                    <span className="font-mono text-blue-400">PID {proc.pid}</span>
                    <span className="text-sm text-gray-400">{proc.name}</span>
                  </div>
                  <div className="text-xs text-gray-500 truncate">{proc.exe}</div>
                </button>
              ))}
            </div>
          )}
        </div>

        {/* Footer */}
        <div className="p-4 border-t border-gray-700 text-sm text-gray-500">
          {filteredProcesses.length} process(es) found
        </div>
      </div>
    </div>
  );
}
