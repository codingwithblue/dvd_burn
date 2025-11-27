/**
 * IPC channel names
 */
export const IPC_CHANNELS = {
  RPC_REQUEST: 'rpc:request',
  RPC_RESPONSE: 'rpc:response',
  STREAM_EVENT: 'stream:event',
  STREAM_BATCH: 'stream:batch',
  SET_DEBUG_LOGGING: 'debug:set-logging',

  // DVD channels
  DVD_GET_DRIVES: 'dvd:get-drives',
  DVD_REFRESH_INVENTORY: 'dvd:refresh-inventory',
  DVD_EJECT_DRIVE: 'dvd:eject-drive',
  DVD_INVENTORY_UPDATE: 'dvd:inventory-update',

  // MakeMKV channels
  MAKEMKV_START_RIP: 'makemkv:start-rip',
  MAKEMKV_GET_SETTINGS: 'makemkv:get-settings',
  MAKEMKV_DISCOVER_DISC: 'makemkv:discover-disc',
  MAKEMKV_SET_DESTINATION: 'makemkv:set-destination',
} as const;

export type IpcChannels = typeof IPC_CHANNELS;
