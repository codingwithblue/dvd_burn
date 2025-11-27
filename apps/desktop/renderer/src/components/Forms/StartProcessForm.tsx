import { useState } from 'react';
import { useIpc } from '../../hooks/useIpc';
import { useAppStore } from '../../app/store';
import type { StartRequest } from '@shared/types';

export function StartProcessForm() {
  const { startProcess } = useIpc();
  const addRun = useAppStore((state) => state.addRun);

  const [exe, setExe] = useState('C:\\Program Files (x86)\\MakeMKV\\makemkvcon.exe');
  const [args, setArgs] = useState('-r --progress=-stdout mkv disc:0 all "C:\\videos" --minlength=1200');
  const [cwd, setCwd] = useState('');
  const [mode, setMode] = useState<'auto' | 'conpty' | 'pipes'>('auto');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleStart = async () => {
    if (!exe.trim()) {
      setError('Executable path is required');
      return;
    }

    setLoading(true);
    setError(null);

    try {
      // Parse arguments respecting quotes
      const parseArgs = (argString: string): string[] => {
        const result: string[] = [];
        let current = '';
        let inQuotes = false;

        for (let i = 0; i < argString.length; i++) {
          const char = argString[i];

          if (char === '"') {
            inQuotes = !inQuotes;
          } else if (char === ' ' && !inQuotes) {
            if (current) {
              result.push(current);
              current = '';
            }
          } else {
            current += char;
          }
        }

        if (current) {
          result.push(current);
        }

        return result;
      };

      const request: StartRequest = {
        exe: exe.trim(),
        args: parseArgs(args.trim()),
        cwd: cwd.trim() || undefined,
        mode,
      };

      const response = await startProcess(request);

      // Add to store
      addRun({
        runId: response.runId,
        rootPid: response.pid,
        exe: request.exe,
        args: request.args,
        cwd: request.cwd || '',
        mode: response.mode,
        startTs: new Date().toISOString(),
      });

      // Clear form
      setArgs('');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to start process');
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="card">
      <h3 className="font-semibold mb-4">Start Process</h3>

      <div className="grid grid-cols-2 gap-4 mb-4">
        <div>
          <label className="block text-sm font-medium mb-1">Executable</label>
          <input
            type="text"
            className="input w-full"
            placeholder="cmd.exe"
            value={exe}
            onChange={(e) => setExe(e.target.value)}
            disabled={loading}
          />
        </div>

        <div>
          <label className="block text-sm font-medium mb-1">Working Directory</label>
          <input
            type="text"
            className="input w-full"
            placeholder="(current directory)"
            value={cwd}
            onChange={(e) => setCwd(e.target.value)}
            disabled={loading}
          />
        </div>
      </div>

      <div className="mb-4">
        <label className="block text-sm font-medium mb-1">Arguments</label>
        <input
          type="text"
          className="input w-full"
          placeholder="/c echo Hello"
          value={args}
          onChange={(e) => setArgs(e.target.value)}
          disabled={loading}
        />
      </div>

      <div className="flex items-center gap-4 mb-4">
        <label className="block text-sm font-medium">Mode:</label>
        <label className="flex items-center gap-2">
          <input
            type="radio"
            value="auto"
            checked={mode === 'auto'}
            onChange={() => setMode('auto')}
            disabled={loading}
          />
          <span className="text-sm">Auto</span>
        </label>
        <label className="flex items-center gap-2">
          <input
            type="radio"
            value="conpty"
            checked={mode === 'conpty'}
            onChange={() => setMode('conpty')}
            disabled={loading}
          />
          <span className="text-sm">ConPTY</span>
        </label>
        <label className="flex items-center gap-2">
          <input
            type="radio"
            value="pipes"
            checked={mode === 'pipes'}
            onChange={() => setMode('pipes')}
            disabled={loading}
          />
          <span className="text-sm">Pipes</span>
        </label>
      </div>

      {error && (
        <div className="bg-red-900/20 border border-red-700 rounded px-3 py-2 mb-4 text-red-400 text-sm">
          {error}
        </div>
      )}

      <button
        className="btn btn-primary"
        onClick={handleStart}
        disabled={loading}
      >
        {loading ? 'Starting...' : 'Start Process'}
      </button>
    </div>
  );
}
