// packages/shared/models/dvd.ts
// Unified DVD drive + rip lifecycle model for Windows+MakeMKV

export const FileSystem = { CDFS: "CDFS", UDF: "UDF" } as const;
export type FileSystem = typeof FileSystem[keyof typeof FileSystem];

export const DriveStatus = {
  Idle: "idle",
  Waiting: "waiting",
  Ripping: "ripping",
  Ejecting: "ejecting",
  Duplicate: "duplicate",
  Error: "error",
} as const;
export type DriveStatus = typeof DriveStatus[keyof typeof DriveStatus];

export const ValidationStatus = {
  Pass: "pass",
  Fail: "fail",
  Warning: "warning",
  Unknown: "unknown",
} as const;
export type ValidationStatus = typeof ValidationStatus[keyof typeof ValidationStatus];

export const RipOutcomeStatus = {
  Success: "success",
  Error: "error",
  Unknown: "unknown",
  NoLog: "no_log",
  NoOutputDir: "no_output_dir",
} as const;
export type RipOutcomeStatus = typeof RipOutcomeStatus[keyof typeof RipOutcomeStatus];

export const EventType = {
  DriveInventory: "drive.inventory",
  DriveSnapshot: "drive.snapshot",
  DriveState: "drive.state",
  DriveReady: "drive.ready",
  MediaChange: "drive.media_change",
  RipStart: "rip.start",
  RipProgress: "rip.progress",
  RipComplete: "rip.complete",
  RipSuccess: "rip.success",
  RipDuplicate: "rip.duplicate",
  RipOrphaned: "rip.orphaned",
  RipError: "rip.error",
  AutoEjected: "drive.auto-ejected",
  EjectAttempt: "drive.eject_attempt",
  Ejected: "drive.ejected",
  EjectFailed: "drive.eject_failed",
  EjectGiveup: "drive.eject_giveup",
  EjectBegin: "eject.begin",
  EjectVerified: "eject.verified",
  EjectFail: "eject.fail",
  SystemStartup: "system.startup",
  SystemShutdown: "system.shutdown",
  ProcwrapStart: "procwrap.start",
  ProcwrapStdout: "procwrap.stdout",
  ProcwrapStderr: "procwrap.stderr",
  ProcwrapNewProc: "procwrap.new_process",
  ProcwrapExitProc: "procwrap.exit_process",
  ProcwrapAllDone: "procwrap.all_done",
  ProcwrapCancel: "procwrap.cancel",
  ProcwrapError: "procwrap.error",
} as const;
export type EventType = typeof EventType[keyof typeof EventType];

export const EjectMethod = {
  ShellApplication: "Shell.Application",
  EjectorExe: "Ejector.exe",
} as const;
export type EjectMethod = typeof EjectMethod[keyof typeof EjectMethod] | string;

export interface ValidationResult {
  status: ValidationStatus;
  value: string | number | boolean;
  message: string;
}

export interface Validation {
  exitCode?: ValidationResult;
  processTerminated?: ValidationResult;
  filesFound?: ValidationResult;
  validFiles?: ValidationResult;
  totalSize?: ValidationResult;
  logAnalysis?: ValidationResult;
  mkvVerification?: ValidationResult;
  autoEject?: ValidationResult;
}

export interface RipSuccessMetrics {
  pid: number;
  exitCode: number;
  validFiles: number;
  totalFiles: number;
  validBytesTotal: number;
  allBytesTotal: number;
  validSizeGB: number;
  allSizeGB: number;
  validation?: Validation;
}

export interface RipCompleteMetrics {
  pid: number;
  exitCode: number;
  files: number;
  bytesTotal: number;
}

export interface BaseEvent { type: EventType; ts?: string; seq?: number; }

export interface DriveInventoryEvent extends BaseEvent {
  type: typeof EventType.DriveInventory | typeof EventType.DriveSnapshot;
  reason?: string;
  drives: Array<{
    letter: string | null; name?: string; pnpId?: string;
    mediaLoaded?: boolean | null; mediaPresent?: boolean; volumeMounted?: boolean; trayOpen?: boolean;
    deviceNumber?: number; devicePath?: string; fs?: string; label?: string; sizeGB?: number | null; freeGB?: number | null;
    status?: DriveStatus; epoch?: number; activeRipId?: string; pid?: number; ejectBarrierUntil?: number;
    // Diagnostics
    isHealthy?: boolean; warningMessage?: string; transferMode?: string; isPioMode?: boolean; estimatedSpeedMBps?: number;
  }>;
}

export interface DriveReadyEvent extends BaseEvent {
  type: typeof EventType.DriveReady;
  drive: string; epoch?: number; fs?: FileSystem | string; label?: string; discId?: string; sizeGB?: number | null;
  mediaPresent?: boolean; mediaLoaded?: boolean; volumeMounted?: boolean;
}

export interface DriveStateEvent extends BaseEvent {
  type: typeof EventType.DriveState;
  drive: string; status: DriveStatus; ripId?: string; mediaLoaded?: boolean; fs?: FileSystem | string; label?: string; reason?: string;
}

export interface RipStartEvent extends BaseEvent {
  type: typeof EventType.RipStart;
  drive: string; label: string; ripId?: string; dest: string; pid: number; source?: string; minlength?: number; logOut?: string; logErr?: string; numbered?: boolean;
}

export interface RipProgressEvent extends BaseEvent {
  type: typeof EventType.RipProgress;
  drive: string; label: string; ripId?: string; pid?: number; percent: number; rateMbps?: number; etaSec?: number;
}

export interface RipCompleteEvent extends BaseEvent {
  type: typeof EventType.RipComplete;
  drive: string; label: string; ripId?: string; pid: number; exitCode: number; files: number; bytesTotal: number;
}

export interface RipSuccessEvent extends BaseEvent {
  type: typeof EventType.RipSuccess;
  drive: string; label: string; ripId?: string; pid: number; exitCode: number;
  validFiles: number; totalFiles: number; validBytesTotal: number; allBytesTotal: number; validSizeGB: number; allSizeGB: number; validation?: Validation;
}

export interface RipDuplicateEvent extends BaseEvent {
  type: typeof EventType.RipDuplicate;
  drive: string; label: string; reason: string; mkvCount?: number; suggestedLabel?: string | null; ripId?: string;
}

export interface RipOrphanedEvent extends BaseEvent {
  type: typeof EventType.RipOrphaned;
  drive: string; label: string | null; ripId?: string; status: RipOutcomeStatus; reason: string; validation?: Validation;
}

export interface RipErrorEvent extends BaseEvent {
  type: typeof EventType.RipError;
  drive: string; label: string; ripId?: string; error: string; message?: string; pid?: number; exitCode?: number; files?: number; validation?: Validation; details?: string; logErrPath?: string; logOutPath?: string;
}

export interface AutoEjectedEvent extends BaseEvent { type: typeof EventType.AutoEjected; drive: string; label: string; attempt: number; success: boolean; ripId?: string; }
export interface EjectAttemptEvent extends BaseEvent { type: typeof EventType.EjectAttempt; drive: string; attempt: number; method: EjectMethod; ripId?: string; }
export interface EjectedEvent extends BaseEvent { type: typeof EventType.Ejected; drive: string; attempt: number; method: EjectMethod; ripId?: string; }
export interface EjectFailedEvent extends BaseEvent { type: typeof EventType.EjectFailed; drive: string; attempt: number; method: EjectMethod; error: string; ripId?: string; }
export interface EjectGiveupEvent extends BaseEvent { type: typeof EventType.EjectGiveup; drive: string; attempts: number; ripId?: string; }
export interface EjectBeginEvent extends BaseEvent { type: typeof EventType.EjectBegin; drive: string; epoch?: number; ripId?: string; }

export interface EjectVerifiedEvent extends BaseEvent {
  type: typeof EventType.EjectVerified; drive: string; epoch?: number; trayOpen?: boolean; mediaPresent?: boolean; volumeMounted?: boolean; method?: EjectMethod; ripId?: string;
}

export interface EjectFailEvent extends BaseEvent { type: typeof EventType.EjectFail; drive: string; epoch?: number; code?: string; message?: string; ripId?: string; }
export interface MediaChangeEvent extends BaseEvent { type: typeof EventType.MediaChange; eventType: number; driveRaw: string; drive: string; labelHint?: string | null; }

export type AnyDvdEvent =
  | DriveInventoryEvent | DriveReadyEvent | DriveStateEvent
  | RipStartEvent | RipProgressEvent | RipCompleteEvent | RipSuccessEvent | RipDuplicateEvent | RipOrphanedEvent | RipErrorEvent
  | AutoEjectedEvent | EjectAttemptEvent | EjectedEvent | EjectFailedEvent | EjectGiveupEvent | EjectBeginEvent | EjectVerifiedEvent | EjectFailEvent
  | MediaChangeEvent | BaseEvent;

export class Dvd {
  letter!: string; name?: string; pnpId?: string; deviceNumber?: number; devicePath?: string;
  mediaLoaded?: boolean | null; mediaPresent?: boolean; volumeMounted?: boolean; trayOpen?: boolean;
  fs?: FileSystem | string; label?: string; discId?: string | null; sizeGB?: number | null; freeGB?: number | null; epoch?: number;
  status: DriveStatus = DriveStatus.Idle; activeRipId?: string; pid?: number; ejectBarrierUntil?: number;
  // Diagnostics
  isHealthy?: boolean; warningMessage?: string; transferMode?: string; isPioMode?: boolean; estimatedSpeedMBps?: number;
  rip?: {
    id?: string; label?: string; dest?: string; pid?: number; source?: string; minlength?: number; logOut?: string; logErr?: string; numbered?: boolean;
    percent?: number; rateMbps?: number; etaSec?: number;
    complete?: RipCompleteMetrics; success?: RipSuccessMetrics; error?: Omit<RipErrorEvent,"type"|"drive">; orphaned?: Omit<RipOrphanedEvent,"type"|"drive">;
    duplicate?: Omit<RipDuplicateEvent,"type"|"drive">;
    autoEject?: { attempt: number; success: boolean };
    ejectAttempts?: Array<Omit<EjectAttemptEvent,"type"> | Omit<EjectedEvent,"type"> | Omit<EjectFailedEvent,"type"> | Omit<EjectGiveupEvent,"type">>;
  };

  constructor(letter: string) { this.letter = letter.toUpperCase(); }

  mergeInventoryRecord(rec: DriveInventoryEvent["drives"][number]) {
    if (!rec.letter) return;
    this.letter = rec.letter.toUpperCase(); this.name ??= rec.name; this.pnpId ??= rec.pnpId;
    this.mediaLoaded = rec.mediaLoaded ?? this.mediaLoaded; this.mediaPresent = rec.mediaPresent ?? this.mediaPresent;
    this.volumeMounted = rec.volumeMounted ?? this.volumeMounted; this.trayOpen = rec.trayOpen ?? this.trayOpen;
    this.deviceNumber = rec.deviceNumber ?? this.deviceNumber; this.devicePath = rec.devicePath ?? this.devicePath;
    this.fs = (rec.fs as FileSystem) ?? this.fs; this.label = rec.label ?? this.label;
    this.sizeGB = rec.sizeGB ?? this.sizeGB; this.freeGB = rec.freeGB ?? this.freeGB; this.epoch = rec.epoch ?? this.epoch;
    this.status = (rec.status as DriveStatus) ?? this.status; this.activeRipId = rec.activeRipId ?? this.activeRipId;
    this.pid = rec.pid ?? this.pid; this.ejectBarrierUntil = rec.ejectBarrierUntil ?? this.ejectBarrierUntil;
    // Merge diagnostics
    this.isHealthy = rec.isHealthy ?? this.isHealthy; this.warningMessage = rec.warningMessage ?? this.warningMessage;
    this.transferMode = rec.transferMode ?? this.transferMode; this.isPioMode = rec.isPioMode ?? this.isPioMode;
    this.estimatedSpeedMBps = rec.estimatedSpeedMBps ?? this.estimatedSpeedMBps;
  }

  applyDriveState(evt: DriveStateEvent) {
    if (this.letter !== evt.drive.toUpperCase()) return;
    this.status = evt.status ?? this.status; if (evt.mediaLoaded !== undefined) this.mediaLoaded = evt.mediaLoaded;
    if (evt.fs) this.fs = evt.fs as FileSystem; if (evt.label) this.label = evt.label; if (evt.ripId) this.activeRipId = evt.ripId;
  }

  applyDriveReady(evt: DriveReadyEvent) {
    if (this.letter !== evt.drive.toUpperCase()) return;
    this.epoch = evt.epoch ?? this.epoch; if (evt.fs) this.fs = evt.fs as FileSystem;
    this.label = evt.label ?? this.label; this.discId = evt.discId ?? this.discId; this.sizeGB = evt.sizeGB ?? this.sizeGB;
    if (evt.mediaPresent !== undefined) this.mediaPresent = evt.mediaPresent;
    if (evt.mediaLoaded !== undefined) this.mediaLoaded = evt.mediaLoaded;
    if (evt.volumeMounted !== undefined) this.volumeMounted = evt.volumeMounted;
  }

  applyRipStart(evt: RipStartEvent) {
    if (this.letter !== evt.drive.toUpperCase()) return;
    this.activeRipId = evt.ripId ?? this.activeRipId; this.status = DriveStatus.Ripping; this.pid = evt.pid > 0 ? evt.pid : this.pid;
    this.rip ??= {}; this.rip.id = evt.ripId ?? this.rip.id; this.rip.label = evt.label ?? this.rip.label; this.rip.dest = evt.dest ?? this.rip.dest;
    if (evt.pid > 0) this.rip.pid = evt.pid; this.rip.source = evt.source ?? this.rip.source; this.rip.minlength = evt.minlength ?? this.rip.minlength;
    this.rip.logOut = evt.logOut ?? this.rip.logOut; this.rip.logErr = evt.logErr ?? this.rip.logErr; this.rip.numbered = evt.numbered ?? this.rip.numbered;
  }

  applyRipProgress(evt: RipProgressEvent) {
    if (this.letter !== evt.drive.toUpperCase()) return;
    this.rip ??= {}; if (evt.pid) this.rip.pid = evt.pid; this.rip.percent = evt.percent;
    this.rip.rateMbps = evt.rateMbps ?? this.rip.rateMbps; this.rip.etaSec = evt.etaSec ?? this.rip.etaSec;
  }

  applyRipComplete(evt: RipCompleteEvent) {
    if (this.letter !== evt.drive.toUpperCase()) return;
    this.rip ??= {}; this.rip.complete = { pid: evt.pid, exitCode: evt.exitCode, files: evt.files, bytesTotal: evt.bytesTotal };
  }

  applyRipSuccess(evt: RipSuccessEvent) {
    if (this.letter !== evt.drive.toUpperCase()) return;
    this.status = DriveStatus.Idle; this.rip ??= {}; this.rip.success = {
      pid: evt.pid, exitCode: evt.exitCode, validFiles: evt.validFiles, totalFiles: evt.totalFiles,
      validBytesTotal: evt.validBytesTotal, allBytesTotal: evt.allBytesTotal, validSizeGB: evt.validSizeGB, allSizeGB: evt.allSizeGB, validation: evt.validation
    };
  }

  applyRipDuplicate(evt: RipDuplicateEvent) {
    if (this.letter !== evt.drive.toUpperCase()) return;
    this.status = DriveStatus.Duplicate; this.rip ??= {}; this.rip.duplicate = { ...evt };
  }

  applyRipOrphaned(evt: RipOrphanedEvent) {
    if (this.letter !== evt.drive.toUpperCase()) return;
    this.status = DriveStatus.Idle; this.rip ??= {}; this.rip.orphaned = { ...evt };
  }

  applyRipError(evt: RipErrorEvent) {
    if (this.letter !== evt.drive.toUpperCase()) return;
    this.status = DriveStatus.Error; this.rip ??= {}; this.rip.error = { ...evt };
  }

  applyAutoEjected(evt: AutoEjectedEvent) {
    if (this.letter !== evt.drive.toUpperCase()) return;
    this.rip ??= {}; this.rip.autoEject = { attempt: evt.attempt, success: evt.success };
  }

  applyEjectAttempt(evt: EjectAttemptEvent | EjectedEvent | EjectFailedEvent | EjectGiveupEvent) {
    if (this.letter !== evt.drive.toUpperCase()) return;
    this.rip ??= {}; this.rip.ejectAttempts ??= []; this.rip.ejectAttempts.push({ ...evt } as any);
  }

  applyEjectVerified(evt: EjectVerifiedEvent) {
    if (this.letter !== evt.drive.toUpperCase()) return;
    if (evt.trayOpen !== undefined) this.trayOpen = evt.trayOpen;
    if (evt.mediaPresent !== undefined) this.mediaPresent = evt.mediaPresent;
    if (evt.volumeMounted !== undefined) this.volumeMounted = evt.volumeMounted;
    this.status = DriveStatus.Idle;
  }

  applyEvent(e: AnyDvdEvent) {
    switch (e.type) {
      case EventType.DriveInventory:
      case EventType.DriveSnapshot: {
        const inv = e as DriveInventoryEvent;
        const self = inv.drives.find(d => d.letter?.toUpperCase() === this.letter);
        if (self) this.mergeInventoryRecord(self);
        break;
      }
      case EventType.DriveReady: this.applyDriveReady(e as DriveReadyEvent); break;
      case EventType.DriveState: this.applyDriveState(e as DriveStateEvent); break;
      case EventType.RipStart: this.applyRipStart(e as RipStartEvent); break;
      case EventType.RipProgress: this.applyRipProgress(e as RipProgressEvent); break;
      case EventType.RipComplete: this.applyRipComplete(e as RipCompleteEvent); break;
      case EventType.RipSuccess: this.applyRipSuccess(e as RipSuccessEvent); break;
      case EventType.RipDuplicate: this.applyRipDuplicate(e as RipDuplicateEvent); break;
      case EventType.RipOrphaned: this.applyRipOrphaned(e as RipOrphanedEvent); break;
      case EventType.RipError: this.applyRipError(e as RipErrorEvent); break;
      case EventType.AutoEjected: this.applyAutoEjected(e as AutoEjectedEvent); break;
      case EventType.EjectAttempt:
      case EventType.Ejected:
      case EventType.EjectFailed:
      case EventType.EjectGiveup: this.applyEjectAttempt(e as any); break;
      case EventType.EjectVerified: this.applyEjectVerified(e as EjectVerifiedEvent); break;
      default: break;
    }
  }

  get isReadyForRip() {
    return ((this.fs === FileSystem.CDFS || this.fs === FileSystem.UDF) && !!this.label && this.status !== DriveStatus.Ripping && this.mediaPresent !== false);
  }
}
