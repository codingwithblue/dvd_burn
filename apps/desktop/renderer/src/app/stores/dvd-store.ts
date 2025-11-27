import { create } from 'zustand';
import { Dvd } from '@dvd-runner/shared';

interface DvdState {
  drives: Dvd[];
  isLoading: boolean;
  error: string | null;

  // Actions
  setDrives: (drives: Dvd[]) => void;
  setLoading: (loading: boolean) => void;
  setError: (error: string | null) => void;
  refreshInventory: () => Promise<void>;
  ejectDrive: (driveLetter: string) => Promise<boolean>;
}

export const useDvdStore = create<DvdState>((set, get) => ({
  drives: [],
  isLoading: false,
  error: null,

  setDrives: (drives) => set({ drives }),
  setLoading: (loading) => set({ isLoading: loading }),
  setError: (error) => set({ error }),

  refreshInventory: async () => {
    set({ isLoading: true, error: null });
    try {
      const result = await window.electronAPI.dvdRefreshInventory();
      if (result && typeof result === 'object' && 'success' in result) {
        const response = result as { success: boolean; drives?: unknown[]; error?: string };
        if (response.success && response.drives) {
          // Convert plain objects to Dvd instances
          const dvds = response.drives.map((d: any) => {
            const dvd = new Dvd(d.letter);
            Object.assign(dvd, d);
            return dvd;
          });
          set({ drives: dvds, isLoading: false });
        } else {
          set({ error: response.error || 'Failed to refresh inventory', isLoading: false });
        }
      }
    } catch (error) {
      set({ error: String(error), isLoading: false });
    }
  },

  ejectDrive: async (driveLetter: string) => {
    try {
      const result = await window.electronAPI.dvdEjectDrive(driveLetter);
      if (result && typeof result === 'object' && 'success' in result) {
        const response = result as { success: boolean; error?: string };
        if (!response.success) {
          set({ error: response.error || 'Eject failed' });
          return false;
        }
        // Refresh inventory after eject
        await get().refreshInventory();
        return true;
      }
      return false;
    } catch (error) {
      set({ error: String(error) });
      return false;
    }
  },
}));

// Set up listener for inventory updates from main process
if (typeof window !== 'undefined' && window.electronAPI) {
  window.electronAPI.onDvdInventoryUpdate((drives: unknown[]) => {
    // Convert plain objects to Dvd instances
    const dvds = drives.map((d: any) => {
      const dvd = new Dvd(d.letter);
      Object.assign(dvd, d);
      return dvd;
    });
    useDvdStore.getState().setDrives(dvds);
  });
}
