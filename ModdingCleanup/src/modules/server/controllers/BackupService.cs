using System;
using System.IO;
using ModdingCleanup.modules.common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.controllers;

public enum BackupState {
    None,
    Running,
    Done,
    Failed
}

/// <summary>
///     World backup before an autofire run. Uses the game's own "/genbackup" (injected as a console command), which
///     writes a copy of the save into the game's Backups folder on its own thread. The game gives no "finished" event, so
///     completion is detected from the file: it must exist, be larger than 0 and stay the same size for several seconds
///     and be readable. Poll() is called from the autofire tick; it only touches the file system about once per second.
/// </summary>
public sealed class BackupService {
    private const long PollIntervalMs = 1000;
    private const int StableChecksNeeded = 5;
    private const long AppearTimeoutMs = 60_000;

    private readonly ModLog _log;
    private readonly ICoreServerAPI _sapi;
    private long _lastPollMs;
    private long _lastSize = -1;
    private long _startedMs;
    private int _stableChecks;
    private long _timeoutMs;

    public BackupService(ICoreServerAPI sapi, ModLog log) {
        _sapi = sapi;
        _log = log;
    }

    public BackupState State {
        get;
        private set;
    } = BackupState.None;

    public string Message {
        get;
        private set;
    } = "";

    /// <summary>Full path of the backup file of the current / last backup.</summary>
    public string FilePath {
        get;
        private set;
    } = "";

    /// <summary>Starts a backup. nowMs is any steady clock in ms (the caller's stopwatch).</summary>
    public void Begin(long nowMs, int timeoutSeconds) {
        State = BackupState.Running;
        Message = "";
        _startedMs = nowMs;
        _lastPollMs = nowMs;
        _timeoutMs = Math.Max(10, timeoutSeconds) * 1000L;
        _lastSize = -1;
        _stableChecks = 0;

        try {
            string folder = GamePaths.Backups;
            Directory.CreateDirectory(folder);
            string name = $"mcl-before-autofire-{DateTime.UtcNow:yyyyMMdd-HHmmss}.vcdbs";
            FilePath = Path.Combine(folder, name);
            _log.Info($"Backup before autofire: starting /genbackup {name}");
            _sapi.InjectConsole("/genbackup " + name);
        } catch (Exception ex) {
            State = BackupState.Failed;
            Message = "Could not start the backup: " + ex.Message;
        }
    }

    public void Cancel() {
        if (State == BackupState.Running) {
            State = BackupState.None;
            Message = "";
        }
    }

    /// <summary>Checks the backup file. Returns the state after this check.</summary>
    public BackupState Poll(long nowMs) {
        if (State != BackupState.Running || nowMs - _lastPollMs < PollIntervalMs) return State;

        _lastPollMs = nowMs;
        long age = nowMs - _startedMs;
        try {
            var file = new FileInfo(FilePath);
            if (!file.Exists || file.Length == 0) {
                if (age > Math.Min(AppearTimeoutMs, _timeoutMs))
                    return Fail("No backup file appeared. /genbackup may be unavailable (hosted mode) or the backup did not start.");
                return Check(age);
            }

            if (file.Length == _lastSize) _stableChecks++;
            else {
                _stableChecks = 0;
                _lastSize = file.Length;
            }

            if (_stableChecks >= StableChecksNeeded && CanOpen(FilePath)) {
                State = BackupState.Done;
                Message = $"Backup done: {file.Name} ({file.Length / 1024 / 1024} MB).";
                _log.Info(Message);
                return State;
            }

            return Check(age);
        } catch (Exception ex) {
            return Fail("Backup check failed: " + ex.Message);
        }
    }

    private BackupState Check(long ageMs) {
        if (ageMs > _timeoutMs) return Fail($"The backup was not finished within {_timeoutMs / 1000} s.");
        return State;
    }

    private BackupState Fail(string message) {
        State = BackupState.Failed;
        Message = message;
        _log.Warn(message);
        return State;
    }

    private static bool CanOpen(string path) {
        try {
            using FileStream stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return stream.Length > 0;
        } catch (IOException) {
            return false;
        }
    }
}
