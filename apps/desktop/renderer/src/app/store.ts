import { create } from 'zustand';
import type { ProcessInfo, RunMetadata } from '@shared/types';

interface AppState {
  // Active runs
  runs: Map<string, RunMetadata>;
  processes: Map<string, ProcessInfo[]>; // runId -> processes
  progress: Map<string, number>; // runId -> progress percentage (0-100)
  errors: Map<string, string>; // runId -> error message
  driveMappings: Map<string, string>; // runId -> drive letter (for MakeMKV rips)

  // UI state
  selectedRunId: string | null;
  selectedPid: number | null;
  debugLogging: boolean;

  // Actions
  addRun: (run: RunMetadata) => void;
  updateRun: (runId: string, updates: Partial<RunMetadata>) => void;
  addProcess: (runId: string, process: ProcessInfo) => void;
  setProgress: (runId: string, percentage: number) => void;
  setError: (runId: string, error: string) => void;
  clearError: (runId: string) => void;
  setDriveMapping: (runId: string, driveLetter: string) => void;
  setSelectedRun: (runId: string | null) => void;
  setSelectedPid: (pid: number | null) => void;
  setDebugLogging: (enabled: boolean) => void;
}

export const useAppStore = create<AppState>((set) => ({
  runs: new Map(),
  processes: new Map(),
  progress: new Map(),
  errors: new Map(),
  driveMappings: new Map(),
  selectedRunId: null,
  selectedPid: null,
  debugLogging: false,

  addRun: (run) =>
    set((state) => {
      const newRuns = new Map(state.runs);
      newRuns.set(run.runId, run);
      return { runs: newRuns };
    }),

  updateRun: (runId, updates) =>
    set((state) => {
      const newRuns = new Map(state.runs);
      const existing = newRuns.get(runId);
      if (existing) {
        newRuns.set(runId, { ...existing, ...updates });
      }
      return { runs: newRuns };
    }),

  addProcess: (runId, process) =>
    set((state) => {
      const newProcs = new Map(state.processes);
      const existing = newProcs.get(runId) || [];
      newProcs.set(runId, [...existing, process]);
      return { processes: newProcs };
    }),

  setProgress: (runId, percentage) =>
    set((state) => {
      const newProgress = new Map(state.progress);
      newProgress.set(runId, Math.min(100, Math.max(0, percentage)));
      return { progress: newProgress };
    }),

  setError: (runId, error) =>
    set((state) => {
      const newErrors = new Map(state.errors);
      newErrors.set(runId, error);
      return { errors: newErrors };
    }),

  clearError: (runId) =>
    set((state) => {
      const newErrors = new Map(state.errors);
      newErrors.delete(runId);
      return { errors: newErrors };
    }),

  setDriveMapping: (runId, driveLetter) =>
    set((state) => {
      const newMappings = new Map(state.driveMappings);
      newMappings.set(runId, driveLetter);
      return { driveMappings: newMappings };
    }),

  setSelectedRun: (runId) => set({ selectedRunId: runId }),
  setSelectedPid: (pid) => set({ selectedPid: pid }),
  setDebugLogging: (enabled) => set({ debugLogging: enabled }),
}));
