import { useEffect } from 'react';
import { useAppStore } from '../app/store';
import { useIpc } from './useIpc';

/**
 * Hook to track MakeMKV progress and errors by monitoring log output
 * Parses PRGV (progress value) and MSG:2003 (error) messages from MakeMKV
 */
export function useMakeMkvProgress(runId: string | null, enabled: boolean = true) {
  const { rpcRequest } = useIpc();
  const setProgress = useAppStore((state) => state.setProgress);
  const setError = useAppStore((state) => state.setError);

  useEffect(() => {
    if (!runId || !enabled) return;

    let lastSeq = 0;
    let intervalId: NodeJS.Timeout;

    const pollLogs = async () => {
      try {
        const response: any = await rpcRequest('Logs.GetRange', {
          runId,
          fromSeq: lastSeq,
          toSeq: lastSeq + 1000, // Fetch up to 1000 lines at a time
        });

        if (response && response.lines && Array.isArray(response.lines)) {
          for (const line of response.lines) {
            // Update lastSeq to track where we left off
            if (line.seq > lastSeq) {
              lastSeq = line.seq;
            }

            if (line.data && typeof line.data === 'string') {
              // Parse MakeMKV progress: PRGV:current,0,total
              // Example: "PRGV:16384,0,65536" means 16384/65536 = 25% complete
              const progressMatch = line.data.match(/PRGV:(\d+),\d+,(\d+)/);
              if (progressMatch) {
                const current = parseInt(progressMatch[1], 10);
                const total = parseInt(progressMatch[2], 10);

                if (total > 0) {
                  const percentage = (current / total) * 100;
                  setProgress(runId, percentage);
                }
              }

              // Parse MakeMKV errors: MSG:2003,<num>,<num>,"Error '<error>' occurred..."
              // Example: MSG:2003,0,3,"Error 'Scsi error - NOT READY:MEDIUM NOT PRESENT - TRAY OPEN' occurred while reading..."
              const errorMatch = line.data.match(/MSG:2003[^"]*"([^"]+)"/);
              if (errorMatch) {
                const errorMessage = errorMatch[1];
                console.error('[useMakeMkvProgress] MakeMKV error detected:', errorMessage);

                // Extract just the core error type for display
                const shortError = errorMessage.match(/Error '([^']+)'/)?.[1] || errorMessage;
                setError(runId, shortError);
              }
            }
          }
        }
      } catch (err) {
        console.error('[useMakeMkvProgress] Error polling logs:', err);
      }
    };

    // Poll every 1 second for progress updates
    intervalId = setInterval(pollLogs, 1000);

    // Initial poll
    pollLogs();

    return () => {
      clearInterval(intervalId);
    };
  }, [runId, enabled, rpcRequest, setProgress, setError]);
}
