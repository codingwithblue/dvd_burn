import { BrowserRouter, Routes, Route, NavLink } from 'react-router-dom';
import { useEffect } from 'react';
import { RunTab } from '../pages/RunTab';
import { PinvokeTab } from '../pages/PinvokeTab';
import { DvdTab } from '../pages/DvdTab';
import { MakeMkvTab } from '../pages/MakeMkvTab';
import { useAppStore } from './store';
import { ToastContainer } from '../components/Toast/ToastContainer';
import { useIpc } from '../hooks/useIpc';

export function App() {
  const debugLogging = useAppStore((state) => state.debugLogging);
  const setDebugLogging = useAppStore((state) => state.setDebugLogging);
  const addRun = useAppStore((state) => state.addRun);
  const { listRuns } = useIpc();

  useEffect(() => {
    console.log('[App] Component mounted');
    console.log('[App] window.electronAPI available:', !!window.electronAPI);
    console.log('[App] window.electronAPI:', window.electronAPI);
  }, []);

  // Global: Load all existing runs from C# runner on app startup
  // This ensures that processes started before the UI was opened (e.g., automation)
  // are visible in all tabs immediately
  useEffect(() => {
    console.log('[App] Loading existing runs from C# runner...');
    listRuns()
      .then((result: any) => {
        if (result?.runs) {
          console.log('[App] Found', result.runs.length, 'existing run(s)');
          result.runs.forEach((run: any) => {
            // Only add active runs (no exit code)
            if (run.exitCode === undefined || run.exitCode === null) {
              console.log('[App] Adding active run to store:', run.runId, run.exe);
              addRun({
                runId: run.runId,
                rootPid: run.rootPid,
                exe: run.exe,
                args: [],
                cwd: undefined,
                mode: run.mode,
                startTs: run.startTs,
              });
            }
          });
        }
      })
      .catch((err) => {
        console.error('[App] Failed to load existing runs:', err);
      });
  }, [listRuns, addRun]);

  const handleToggleDebug = async () => {
    const newValue = !debugLogging;
    setDebugLogging(newValue);

    try {
      await window.electronAPI.setDebugLogging(newValue);
      console.log('Debug logging', newValue ? 'enabled' : 'disabled');
    } catch (error) {
      console.error('Failed to set debug logging:', error);
    }
  };

  return (
    <BrowserRouter>
      <div className="flex flex-col h-screen">
        {/* Toast notifications */}
        <ToastContainer />

        {/* Header */}
        <header className="bg-gray-800 border-b border-gray-700 px-6 py-3">
          <div className="flex items-center justify-between">
            <h1 className="text-xl font-bold text-blue-400">DVD Runner</h1>
            <div className="flex items-center gap-6">
              <nav className="flex gap-4">
                <NavLink
                  to="/"
                  className={({ isActive }) =>
                    `px-4 py-2 rounded transition-colors ${
                      isActive
                        ? 'bg-blue-600 text-white'
                        : 'text-gray-300 hover:bg-gray-700'
                    }`
                  }
                >
                  Run
                </NavLink>
                <NavLink
                  to="/dvd"
                  className={({ isActive }) =>
                    `px-4 py-2 rounded transition-colors ${
                      isActive
                        ? 'bg-blue-600 text-white'
                        : 'text-gray-300 hover:bg-gray-700'
                    }`
                  }
                >
                  DVD Drives
                </NavLink>
                <NavLink
                  to="/makemkv"
                  className={({ isActive }) =>
                    `px-4 py-2 rounded transition-colors ${
                      isActive
                        ? 'bg-blue-600 text-white'
                        : 'text-gray-300 hover:bg-gray-700'
                    }`
                  }
                >
                  MakeMKV
                </NavLink>
                <NavLink
                  to="/pinvoke"
                  className={({ isActive }) =>
                    `px-4 py-2 rounded transition-colors ${
                      isActive
                        ? 'bg-blue-600 text-white'
                        : 'text-gray-300 hover:bg-gray-700'
                    }`
                  }
                >
                  P/Invoke Lab
                </NavLink>
              </nav>

              {/* Debug logging toggle */}
              <button
                onClick={handleToggleDebug}
                className={`px-3 py-1.5 text-xs rounded transition-colors ${
                  debugLogging
                    ? 'bg-yellow-600 text-yellow-100 hover:bg-yellow-700'
                    : 'bg-gray-700 text-gray-400 hover:bg-gray-600'
                }`}
                title={debugLogging ? 'Debug logging ON (verbose console)' : 'Debug logging OFF (clean console)'}
              >
                {debugLogging ? '🔍 Debug: ON' : '🔍 Debug: OFF'}
              </button>
            </div>
          </div>
        </header>

        {/* Main content */}
        <main className="flex-1 overflow-hidden">
          <Routes>
            <Route path="/" element={<RunTab />} />
            <Route path="/dvd" element={<DvdTab />} />
            <Route path="/makemkv" element={<MakeMkvTab />} />
            <Route path="/pinvoke" element={<PinvokeTab />} />
          </Routes>
        </main>
      </div>
    </BrowserRouter>
  );
}
