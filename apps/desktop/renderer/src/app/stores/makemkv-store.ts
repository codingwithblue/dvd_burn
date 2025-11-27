import { create } from 'zustand';

interface MakeMkvSettings {
  baseRipFolder: string;
  makemkvPath: string;
}

interface MakeMkvState {
  settings: MakeMkvSettings | null;
  error: string | null;

  // Actions
  setSettings: (settings: MakeMkvSettings) => void;
  setError: (error: string | null) => void;
  loadSettings: () => Promise<void>;
}

export const useMakeMkvStore = create<MakeMkvState>((set) => ({
  settings: null,
  error: null,

  setSettings: (settings) => set({ settings }),
  setError: (error) => set({ error }),

  loadSettings: async () => {
    try {
      const result = await window.electronAPI.makemkvGetSettings();
      if (result && typeof result === 'object' && 'success' in result) {
        const response = result as { success: boolean; settings?: MakeMkvSettings; error?: string };
        if (response.success && response.settings) {
          set({ settings: response.settings });
        } else {
          set({ error: response.error || 'Failed to load settings' });
        }
      }
    } catch (error) {
      set({ error: String(error) });
    }
  },
}));

// Load settings on init
if (typeof window !== 'undefined' && window.electronAPI) {
  useMakeMkvStore.getState().loadSettings();
}
