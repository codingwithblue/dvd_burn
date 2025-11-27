import { useState } from 'react';
import { useIpc } from '../hooks/useIpc';
import { PickPidModal } from '../components/Modals/PickPidModal';

export function PinvokeTab() {
  const { invokeDiagnostic } = useIpc();
  const [pid, setPid] = useState('');
  const [result, setResult] = useState<unknown>(null);
  const [error, setError] = useState<string | null>(null);
  const [showPidPicker, setShowPidPicker] = useState(false);

  const handleInspect = async () => {
    if (!pid) return;

    setError(null);
    try {
      const res = await invokeDiagnostic('proc.inspect', parseInt(pid));
      setResult(res);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unknown error');
    }
  };

  const handleChildren = async () => {
    if (!pid) return;

    setError(null);
    try {
      const res = await invokeDiagnostic('proc.children', parseInt(pid));
      setResult(res);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unknown error');
    }
  };

  const handleDump = async () => {
    if (!pid) return;

    setError(null);
    try {
      const res = await invokeDiagnostic('proc.dump', parseInt(pid));
      setResult(res);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unknown error');
    }
  };

  return (
    <div className="p-6 max-w-4xl mx-auto">
      <h2 className="text-2xl font-bold mb-6">P/Invoke Diagnostics Lab</h2>

      <div className="card mb-6">
        <label className="block mb-2 font-medium">Target PID</label>
        <div className="flex gap-2">
          <input
            type="number"
            className="input flex-1"
            placeholder="Enter process ID"
            value={pid}
            onChange={(e) => setPid(e.target.value)}
          />
          <button
            className="btn btn-secondary"
            onClick={() => setShowPidPicker(true)}
          >
            Browse Processes
          </button>
        </div>
      </div>

      <div className="flex gap-3 mb-6">
        <button className="btn btn-primary" onClick={handleInspect}>
          Inspect Process
        </button>
        <button className="btn btn-secondary" onClick={handleChildren}>
          List Children
        </button>
        <button className="btn btn-secondary" onClick={handleDump}>
          Create Dump
        </button>
      </div>

      {error && (
        <div className="card bg-red-900/20 border-red-700 mb-6">
          <p className="text-red-400">{error}</p>
        </div>
      )}

      {result && (
        <div className="card">
          <h3 className="font-semibold mb-3">Result:</h3>
          <pre className="bg-gray-900 rounded p-4 overflow-auto text-sm">
            {JSON.stringify(result, null, 2)}
          </pre>
        </div>
      )}

      <PickPidModal
        isOpen={showPidPicker}
        onClose={() => setShowPidPicker(false)}
        onSelect={(selectedPid) => setPid(selectedPid.toString())}
      />
    </div>
  );
}
