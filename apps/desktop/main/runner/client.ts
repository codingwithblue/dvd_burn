import { EventEmitter } from 'events';
import * as net from 'net';
import * as path from 'path';
import { spawn, ChildProcess } from 'child_process';
import log from 'electron-log';
import { getRunnerExePath } from '../system/paths';
import { PIPE_NAMES } from '@dvd-runner/shared';

/**
 * Method-specific timeouts (in milliseconds)
 * These are realistic timeouts based on expected operation duration
 */
const METHOD_TIMEOUTS: Record<string, number> = {
  'Runner.Start': 10000,        // Starting a process should be quick (10s max)
  'Runner.KillTree': 30000,     // Killing can take time if processes are hung
  'Runner.GetLogs': 10000,      // Log retrieval should be fast
  'Runner.GetProcessTree': 15000, // Hang detection can be slow (5s per hung window)
  'Logs.Subscribe': 5000,       // Subscription should be instant
  'MakeMkv.Discover': 30000,    // Disc discovery can take time
  'MakeMkv.Info': 60000,        // Getting disc info can be slow
  'Drives.List': 5000,          // Drive enumeration should be fast
  'Drives.Inventory': 45000,    // Drive inventory (20s WMI + 10s per drive for volume info)
  // Default for any other methods
  'default': 30000,
};

/**
 * Named Pipe JSON-RPC client for C# runner service
 */
class RunnerClient extends EventEmitter {
  private socket: net.Socket | null = null;
  private streamSocket: net.Socket | null = null;
  private runnerProcess: ChildProcess | null = null;
  private requestId = 0;
  private pendingRequests = new Map<number, { resolve: (value: unknown) => void; reject: (error: Error) => void; timer: NodeJS.Timeout }>();
  private buffer = '';
  private streamBuffer = '';
  private debugLogging = false;
  private lastResponseTime = Date.now();
  private healthCheckInterval: NodeJS.Timeout | null = null;

  async start() {
    log.info('Starting runner service...');

    // Start runner process
    const exePath = getRunnerExePath();
    log.info('Runner exe path:', exePath);

    // Set cwd to the runner directory so it can find its DLL dependencies
    const runnerDir = path.dirname(exePath);

    this.runnerProcess = spawn(exePath, [], {
      cwd: runnerDir,
      stdio: ['ignore', 'pipe', 'pipe'],
      windowsHide: true,
    });

    this.runnerProcess.stdout?.on('data', (data) => {
      log.info('[Runner stdout]', data.toString());
    });

    this.runnerProcess.stderr?.on('data', (data) => {
      log.error('[Runner stderr]', data.toString());
    });

    this.runnerProcess.on('exit', (code) => {
      log.info('Runner process exited with code:', code);
      this.socket?.destroy();
      this.socket = null;
    });

    // Connect to named pipe with retry logic (runner takes 5+ seconds to start)
    await this.connectWithRetry();

    // Subscribe to event stream (non-blocking, continues in background)
    this.subscribeToStream().catch((error) => {
      log.error('Failed to subscribe to event stream:', error);
    });

    // Start health check monitoring
    this.startHealthCheck();

    log.info('Runner client started');
  }

  /**
   * Native Windows health check using named pipe status
   * Monitors if the runner process is responsive
   */
  private startHealthCheck() {
    this.healthCheckInterval = setInterval(() => {
      // Check if we haven't received any response in 60 seconds
      const timeSinceLastResponse = Date.now() - this.lastResponseTime;
      if (timeSinceLastResponse > 60000) {
        log.warn(`Runner appears unresponsive (no response in ${Math.round(timeSinceLastResponse / 1000)}s)`);

        // Check if the runner process is still alive
        if (this.runnerProcess && this.runnerProcess.exitCode !== null) {
          log.error('Runner process has exited unexpectedly');
          this.emit('error', new Error('Runner process died'));
        }
      }

      // Check if socket is still writable (native Node.js check)
      if (this.socket && !this.socket.writable) {
        log.error('Named pipe is no longer writable');
        this.emit('error', new Error('Named pipe connection lost'));
      }
    }, 10000); // Check every 10 seconds
  }

  private async connectWithRetry() {
    const maxRetries = 15; // 15 retries = 15 seconds max wait
    const retryDelay = 1000; // 1 second between retries

    for (let attempt = 1; attempt <= maxRetries; attempt++) {
      try {
        log.info(`Attempting to connect to runner (attempt ${attempt}/${maxRetries})...`);
        await this.connect();
        log.info('Successfully connected to runner');
        return;
      } catch (error) {
        if (attempt === maxRetries) {
          log.error('Failed to connect to runner after maximum retries');
          throw error;
        }
        log.warn(`Connection attempt ${attempt} failed, retrying in ${retryDelay}ms...`);
        await new Promise((resolve) => setTimeout(resolve, retryDelay));
      }
    }
  }

  private async connect() {
    const pipeName = `\\\\.\\pipe\\${PIPE_NAMES.CONTROL}`;

    return new Promise<void>((resolve, reject) => {
      this.socket = net.connect(pipeName, () => {
        resolve();
      });

      this.socket.on('data', (data) => {
        this.handleData(data);
      });

      this.socket.on('error', (error) => {
        reject(error);
      });

      this.socket.on('close', () => {
        log.warn('Pipe closed');
      });
    });
  }

  private handleData(data: Buffer) {
    this.buffer += data.toString('utf8');

    // Process complete lines
    const lines = this.buffer.split('\n');
    this.buffer = lines.pop() || '';

    for (const line of lines) {
      if (!line.trim()) continue;

      try {
        if (this.debugLogging) {
          log.info('Received line from runner:', line);
        }
        const response = JSON.parse(line);
        if (this.debugLogging) {
          log.info('Parsed response:', response);
        }
        this.handleResponse(response);
      } catch (error) {
        log.error('Failed to parse response:', line, error);
      }
    }
  }

  private async subscribeToStream() {
    // Call Logs.Subscribe RPC
    await this.request('Logs.Subscribe', {});
    log.info('Subscribed to event stream');

    // Connect to stream pipe
    const streamPipeName = `\\\\.\\pipe\\${PIPE_NAMES.STREAM}`;
    log.info('Connecting to stream pipe:', streamPipeName);

    return new Promise<void>((resolve, reject) => {
      this.streamSocket = net.connect(streamPipeName, () => {
        log.info('Connected to stream pipe');
        resolve();
      });

      this.streamSocket.on('data', (data) => {
        this.handleStreamData(data);
      });

      this.streamSocket.on('error', (error) => {
        log.error('Stream pipe error:', error);
        reject(error);
      });

      this.streamSocket.on('close', () => {
        log.warn('Stream pipe closed');
      });
    });
  }

  private handleStreamData(data: Buffer) {
    this.streamBuffer += data.toString('utf8');

    // Process complete lines (NDJSON)
    const lines = this.streamBuffer.split('\n');
    this.streamBuffer = lines.pop() || '';

    for (const line of lines) {
      if (!line.trim()) continue;

      try {
        const event = JSON.parse(line);

        // Handle batch vs single event
        if (event.type === 'batch' && Array.isArray(event.lines)) {
          this.emit('batch', event.lines);
        } else {
          this.emit('event', event);
        }
      } catch (error) {
        log.error('Failed to parse stream event:', line, error);
      }
    }
  }

  private handleResponse(response: { id?: number; result?: unknown; error?: unknown }) {
    // Update last response time for health monitoring
    this.lastResponseTime = Date.now();

    if (this.debugLogging) {
      log.info('Handling response, id:', response.id, 'pending count:', this.pendingRequests.size);
    }
    if (response.id !== undefined) {
      // RPC response
      const pending = this.pendingRequests.get(response.id);
      if (this.debugLogging) {
        log.info('Found pending request for id', response.id, ':', !!pending);
      }
      if (pending) {
        // Clear the timeout timer
        clearTimeout(pending.timer);
        this.pendingRequests.delete(response.id);

        if (response.error) {
          pending.reject(new Error(JSON.stringify(response.error)));
        } else {
          if (this.debugLogging) {
            log.info('Resolving with result:', response.result);
          }
          pending.resolve(response.result);
        }
      }
    } else {
      // Event notification (shouldn't happen on control pipe, but keep for compatibility)
      this.emit('event', response);
    }
  }

  async request(method: string, params: unknown): Promise<unknown> {
    if (!this.socket) {
      throw new Error('Not connected to runner');
    }

    const id = ++this.requestId;

    const request = {
      jsonrpc: '2.0',
      id,
      method,
      params: params || {},
    };

    // Get method-specific timeout, or use default
    const timeoutMs = METHOD_TIMEOUTS[method] || METHOD_TIMEOUTS['default'];

    return new Promise((resolve, reject) => {
      // Create timeout timer
      const timer = setTimeout(() => {
        if (this.pendingRequests.has(id)) {
          this.pendingRequests.delete(id);
          log.error(`RPC timeout for ${method} after ${timeoutMs}ms`);
          reject(new Error(`Request timeout for ${method} (${timeoutMs}ms)`));
        }
      }, timeoutMs);

      // Store pending request with timer
      this.pendingRequests.set(id, { resolve, reject, timer });

      const json = JSON.stringify(request) + '\n';
      this.socket!.write(json, 'utf8', (error) => {
        if (error) {
          clearTimeout(timer);
          this.pendingRequests.delete(id);
          reject(error);
        }
      });
    });
  }

  setDebugLogging(enabled: boolean) {
    this.debugLogging = enabled;
    log.info('Debug logging', enabled ? 'enabled' : 'disabled');
  }

  getDebugLogging(): boolean {
    return this.debugLogging;
  }

  stop() {
    log.info('Stopping runner client...');

    // Clear health check interval
    if (this.healthCheckInterval) {
      clearInterval(this.healthCheckInterval);
      this.healthCheckInterval = null;
    }

    // Clear all pending request timers
    for (const pending of this.pendingRequests.values()) {
      clearTimeout(pending.timer);
      pending.reject(new Error('Client stopped'));
    }
    this.pendingRequests.clear();

    this.socket?.destroy();
    this.socket = null;

    this.streamSocket?.destroy();
    this.streamSocket = null;

    this.runnerProcess?.kill();
    this.runnerProcess = null;
  }
}

// Singleton instance
let clientInstance: RunnerClient | null = null;

export function getRunnerClient(): RunnerClient {
  if (!clientInstance) {
    clientInstance = new RunnerClient();
    clientInstance.start().catch((error) => {
      log.error('Failed to start runner client:', error);
    });
  }
  return clientInstance;
}

export function stopRunnerClient() {
  if (clientInstance) {
    clientInstance.stop();
    clientInstance = null;
  }
}
