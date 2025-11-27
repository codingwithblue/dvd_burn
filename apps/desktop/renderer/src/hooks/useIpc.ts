import { useEffect, useCallback } from 'react';
import type { StartRequest, StartResponse } from '@shared/types';

/**
 * Hook for interacting with Electron IPC
 */
export function useIpc() {
  const rpcRequest = useCallback(async (method: string, params: unknown) => {
    const api = (window as { electronAPI?: { rpcRequest: (method: string, params: unknown) => Promise<{ success: boolean; result?: unknown; error?: string }> } }).electronAPI;
    if (!api) {
      throw new Error('Electron API not available');
    }

    const response = await api.rpcRequest(method, params);

    if (!response.success) {
      throw new Error(response.error || 'Unknown error');
    }

    return response.result;
  }, []);

  return {
    startProcess: useCallback(
      async (request: StartRequest): Promise<StartResponse> => {
        return (await rpcRequest('Runner.Start', request)) as StartResponse;
      },
      [rpcRequest]
    ),

    killTree: useCallback(
      async (runId: string) => {
        return await rpcRequest('Runner.KillTree', { runId });
      },
      [rpcRequest]
    ),

    invokeDiagnostic: useCallback(
      async (action: string, pid: number, params?: Record<string, unknown>) => {
        return await rpcRequest('Diagnostics.Invoke', { action, pid, params });
      },
      [rpcRequest]
    ),

    listRuns: useCallback(async () => {
      return await rpcRequest('Runner.ListRuns', {});
    }, [rpcRequest]),

    getLogs: useCallback(async (runId: string, fromSeq: number, toSeq: number) => {
      return await rpcRequest('Logs.GetRange', { runId, fromSeq, toSeq });
    }, [rpcRequest]),

    rpcRequest,
  };
}

/**
 * Hook for subscribing to stream events
 */
export function useStreamEvents(onEvent: (event: unknown) => void) {
  useEffect(() => {
    const api = (window as { electronAPI?: { onStreamEvent: (callback: (event: unknown) => void) => () => void } }).electronAPI;
    if (!api) return;

    const unsubscribe = api.onStreamEvent(onEvent);
    return () => unsubscribe();
  }, [onEvent]);
}

/**
 * Hook for subscribing to stream batches
 */
export function useStreamBatch(onBatch: (batch: unknown[]) => void) {
  useEffect(() => {
    const api = (window as { electronAPI?: { onStreamBatch: (callback: (batch: unknown[]) => void) => () => void } }).electronAPI;
    if (!api) return;

    const unsubscribe = api.onStreamBatch(onBatch);
    return () => unsubscribe();
  }, [onBatch]);
}
