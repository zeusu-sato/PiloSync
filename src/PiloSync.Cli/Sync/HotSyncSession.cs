using System.Diagnostics;
using System.Collections.Concurrent;
using System.Text;
using PiloSync.Core;
using PiloSync.Protocol;

namespace PiloSync.Cli;

public sealed record RestoreRequest(string AccountName, bool DryRun = false);
public enum SyncOutcome { Success, Warning, Failed, UnregisteredDevice }
public static class HotSyncSession
{
    public const string UnregisteredDeviceMessage = "未登録の端末です。pilosync-cli.exe listen --assign <名前> で既存のアカウントに結びつけてください";
    private static readonly ConcurrentDictionary<string, object> AccountLocks = new(StringComparer.OrdinalIgnoreCase);
    public static bool Run(DlpClient dlp, IPalmRegistry registry, Action<string> log, Action abort, string? assign = null, Action<string>? userKnown = null, Action<bool, string, SyncOutcome>? completed = null, Action<SyncProgress>? progress = null, RestoreRequest? restore = null, string? connection = null, string? schedulePath = null)
    {
        ScheduleSettings? settings = null;
        schedulePath ??= HotSyncSchedule.DefaultPath;
        bool succeeded = false, restoreWarning = false, unregistered = false;
        string failure = Strings.Notify.ReasonDefault;
        var timer = Stopwatch.StartNew();
        long requests = dlp.RequestCount, sent = dlp.SentBytes, received = dlp.ReceivedBytes;
        StreamWriter? file = null;
        object? accountLock = null;
        var pending = new List<string>();
        string? deviceName = connection;
        void Log(string message)
        {
            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}";
            log(connection is null ? line : $"[{deviceName}] {line}");
            if (file is null) pending.Add(line); else file.WriteLine(line);
        }
        void Statistics()
        {
            double seconds = timer.Elapsed.TotalSeconds;
            long tx = dlp.SentBytes - sent, rx = dlp.ReceivedBytes - received;
            Log($"所要時間 {seconds:F1} 秒 / DLP 要求 {dlp.RequestCount - requests:N0} 件 / 送信 {tx:N0} バイト / 受信 {rx:N0} バイト / 平均 {(seconds > 0 ? (tx + rx) / 1024.0 / seconds : 0):F1} KB/秒");
        }
        void Stop(string message, string? notice = null)
        {
            failure = notice ?? message;
            Log(message);
            dlp.AddSyncLogEntry("PiloSync: account unavailable. Check PC log.\n");
            dlp.EndOfSync(0);
            Statistics();
            Log("終了");
        }
        try
        {
            Log("HotSync 開始");
            var sys = dlp.ReadSysInfo();
            uint? feature = dlp.ReadFeature("psys", 11);
            dlp.TextEncoding = PalmText.PalmLatin;
            var user = dlp.ReadUserInfo();
            byte[] nameBytes = PalmText.Encode(user.Name, PalmText.PalmLatin);
            dlp.TextEncoding = PalmText.Encoding;
            var detection = DeviceEncoding.Detect(dlp, feature, nameBytes);
            user = user with { Name = PalmText.Decode(nameBytes, PalmText.Encoding) };
            if (user.Name.Length != 0) deviceName = user.Name;
            userKnown?.Invoke(user.Name);
            Log($"端末名：{user.Name} / ID={user.UserId} / Palm OS {sys.OsVersion}");
            string? path = registry.DataPath;
            if (string.IsNullOrWhiteSpace(path)) { Stop("失敗：Pilot Desktop の Core\\Path が設定されていません。", Strings.Notify.ReasonCorePath); return false; }
            if (!File.Exists(Path.Combine(path, "users.dat"))) { Stop($"失敗：users.dat がありません：{path}", string.Format(Strings.Notify.ReasonUsersDat, path)); return false; }
            var store = new AccountStore(path);
            settings = HotSyncSchedule.LoadSettings(schedulePath);
            if (settings.Legacy) settings = HotSyncSchedule.Update(schedulePath, current => current.MigrateLegacy(store.Data.Users.Select(u => u.Name)));
            AccountResolution resolution;
            if (restore is not null)
            {
                var target = store.Data.Users.FirstOrDefault(a => a.Name == restore.AccountName);
                if (target is null) { Stop("失敗：指定したアカウントがありません", Strings.Notify.ReasonNoAccount); return false; }
                resolution = new(AccountResolutionKind.Assigned, target, false);
                if (user.Name.Length != 0 && user.Name != target.Name) Log($"端末の名前 {user.Name} をアカウント {target.Name} で上書きします");
            }
            else resolution = store.Resolve(nameBytes, user.UserId, detection.Detected);
            if (resolution.Kind == AccountResolutionKind.Unregistered)
            {
                if (assign is null) { unregistered = true; Stop(UnregisteredDeviceMessage); return false; }
                if (!store.Data.Users.Any(a => a.Name == assign)) { Stop($"失敗：指定した既存のアカウントがありません：{assign}", string.Format(Strings.Notify.ReasonNoAssign, assign)); return false; }
                resolution = store.Assign(assign);
            }
            var account = resolution.Account!;
            dlp.TextEncoding = AccountEncoding.Read(store, account);
            user = user with { Name = PalmText.Decode(nameBytes, dlp.TextEncoding) };
            string folder = store.GetUserFolder(account);
            accountLock = AccountLocks.GetOrAdd(folder, _ => new object());
            Monitor.Enter(accountLock);
            {
                Directory.CreateDirectory(folder);
                file = new StreamWriter(Path.Combine(folder, "HotSync.log"), true, new UTF8Encoding(true)) { AutoFlush = true };
                foreach (string line in pending) file.WriteLine(line);
                pending.Clear();
                string reason = resolution.Kind switch
                {
                    AccountResolutionKind.IdMatch => "端末の ID で照合",
                    AccountResolutionKind.NameMatch => "名前で照合し ID を修正",
                    AccountResolutionKind.Created => "新しいアカウントを作成",
                    AccountResolutionKind.Assigned => "--assign で既存アカウントに登録",
                    _ => "未登録"
                };
                if (restore is not null) reason = "復元先の指定アカウント";
                Log($"アカウント：{account.Name} / {reason} / 保存先：{folder}");
                string detectedName = PalmText.NameOf(detection.Detected) == "palmlatin" ? "PalmLatin" : "CP932";
                string usedName = PalmText.NameOf(dlp.TextEncoding) == "palmlatin" ? "PalmLatin" : "CP932";
                Log($"文字コード：sysFtrNumEncoding={detection.FeatureValue?.ToString() ?? "なし"} / 日本語化の手がかり={detection.Hint} / 判別={detectedName} / 使用={usedName}（{(resolution.Kind == AccountResolutionKind.Created ? "新しいアカウント" : "既存アカウント")}）");
                if (resolution.Warning is not null) Log(resolution.Warning);
                user = user with { Name = account.Name, UserId = account.Id };
                if (resolution.WriteDeviceUserId) dlp.WriteUserInfo(user, UserInfoChanges.UserId | UserInfoChanges.Name);
                dlp.OpenConduit();
                Action<SyncProgress>? report = progress is null ? null : p => { try { progress(p); } catch { /* Progress failure must not stop HotSync. */ } };
                if (restore is not null)
                {
                    var plan = DeviceRestore.Plan(dlp, store.GetBackupFolder(account), Log);
                    if (restore.DryRun)
                    {
                        failure = plan.StopNotice ?? (plan.Failed.Count > 0 ? Strings.Notify.ReasonPlan : "");
                        dlp.AddSyncLogEntry("PiloSync: restore dry-run; no databases written. Check PC log.\n");
                    }
                    else
                    {
                        var restored = DeviceRestore.Run(dlp, plan, Log, report);
                        Log($"復元：書き込み {restored.Succeeded.Count}、書かない {restored.Skipped.Count}、失敗 {restored.Failed.Count}（{string.Join("、", restored.Failed.Select(f => f.Name + ": " + f.Reason))}）");
                        failure = restored.StopReason is null ? restored.Failed.Count > 0 ? Strings.Notify.ReasonRestore : "" : plan.StopNotice ?? restored.StopReason;
                        restoreWarning = restored.StopReason is null && restored.Failed.Count == 0 && restored.InUse.Count > 0;
                        if (restored.InUse.Count > 0) Log($"書けなかったシステム DB（使用中）：{string.Join("、", restored.InUse.Select(f => f.Name))}");
                        if (restoreWarning) failure = string.Format(Strings.Notify.ReasonInUse, string.Join(", ", restored.InUse.Select(f => f.Name)));
                        if (restored.StopReason is null)
                            dlp.WriteUserInfo(user with { LastSyncPc = PalmRegistryOperations.GetOrCreatePcId(registry), LastSync = DateTime.Now }, UserInfoChanges.UserId | UserInfoChanges.Name | UserInfoChanges.LastSyncPc | UserInfoChanges.SyncDate);
                        dlp.AddSyncLogEntry(restored.StopReason is not null ? "PiloSync: restore stopped: insufficient free memory.\n" : $"PiloSync: restore {restored.Succeeded.Count} OK, {restored.Skipped.Count} skipped, {restored.Failed.Count} failed, {restored.InUse.Count} in use (not written).\n");
                        if (restored.ResetRequired)
                        {
                            try { dlp.ResetSystem(); Log("端末のリセットを要求しました"); }
                            catch (Exception ex) { restoreWarning = false; failure = string.Format(Strings.Notify.ReasonReset, ex.Message); Log($"リセット失敗：{ex.Message}"); }
                        }
                    }
                    dlp.EndOfSync(0); Statistics(); succeeded = failure.Length == 0 || restoreWarning;
                    Log(succeeded ? restoreWarning ? "終了（正常・一部書けず）" : "終了（正常）" : "終了（失敗）"); return succeeded;
                }
                string installFolder = store.GetInstallFolder(account);
                var installed = DeviceInstaller.Run(dlp, installFolder, Log, report);
                PalmRegistryOperations.CompleteInstall(registry, account.Id, installFolder);
                {
                    var resolved = ScheduleSync.Apply(dlp, settings!, settings!.StateFor(account.Name), Log);
                    if (resolved is not null) HotSyncSchedule.Update(schedulePath, current => current.StateFor(account.Name) != ScheduleDeviceState.Inherit ? current : current with { Devices = current.Devices.Select(d => d.Name == account.Name ? d with { State = resolved.Value } : d).ToArray() });
                }
                var dbs = dlp.ReadDBList();
                var backup = DeviceBackup.Run(dlp, dbs, store.GetBackupFolder(account), Log, report);
                Log($"インストール：成功 {installed.Succeeded.Count}{(installed.Skipped!.Count > 0 ? $"、見送り {installed.Skipped.Count}" : "")}、失敗 {installed.Failed.Count} / バックアップ：保存 {backup.SavedCount}、変化なし {backup.SkippedCount}{(backup.InUse.Count > 0 ? $"、使用中で読めず {backup.InUse.Count}" : "")}、失敗 {backup.FailedCount}");
                IReadOnlyList<PalmDatabase>? rom = null;
                try { rom = dlp.ReadRomDBList(); } catch (DlpException) { }
                string? tidyStop = rom is null ? "ROM 一覧が取れなかった" : backup.FailedCount > 0 ? "バックアップに失敗した DB があります" : dbs.Count == 0 ? "RAM の DB 一覧が 0 件" : null;
                if (backup.InUse.Count > 0) Log($"整理：使用中で読めなかったシステム DB（{string.Join("、", backup.InUse)}）は整理を止める理由に数えません");
                if (tidyStop is not null) Log($"整理：端末にない DB の整理は行いません（{tidyStop}）");
                try
                {
                    BackupTidy.Run(store.GetBackupFolder(account), store.GetBackupArchiveFolder(account), Log, confirmed: backup.ConfirmedFiles,
                        deviceNames: tidyStop is null ? dbs.Concat(rom!).Select(d => d.Name).ToHashSet(StringComparer.Ordinal) : null, encoding: dlp.TextEncoding);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log($"整理失敗：{ex.Message}"); }
                var memory = dlp.ReadStorageInfo();
                if (memory is not null) Log($"空きメモリー：{memory.FreeRam:N0} バイト");
                dlp.WriteUserInfo(user with { LastSyncPc = PalmRegistryOperations.GetOrCreatePcId(registry), LastSync = DateTime.Now }, UserInfoChanges.UserId | UserInfoChanges.Name | UserInfoChanges.LastSyncPc | UserInfoChanges.SyncDate);
                dlp.AddSyncLogEntry($"PiloSync: install {installed.Succeeded.Count} OK{(installed.Skipped!.Count > 0 ? $", {installed.Skipped.Count} skipped (no space)" : "")}, {installed.Failed.Count} failed; backup {backup.SavedCount} saved, {backup.SkippedCount} unchanged{(backup.InUse.Count > 0 ? $", {backup.InUse.Count} skipped (in use)" : "")}, {backup.FailedCount} failed.\n");
                if (installed.ResetRequired)
                {
                    try { dlp.ResetSystem(); Log("端末のリセットを要求しました"); }
                    catch (Exception ex) { Log($"リセット失敗：{ex.Message}"); }
                }
                dlp.EndOfSync(0);
                Statistics();
                failure = installed.Failed.Count > 0 || backup.FailedCount > 0 ? Strings.Notify.ReasonInstallBackup : "";
                Log("終了（正常）");
                file.Dispose(); file = null;
            }
            succeeded = true;
            return true;
        }
        catch (Exception ex)
        {
            failure = ex.Message;
            try { Log($"失敗：{ex.Message}"); } catch { /* Logging failure must not stop the listener. */ }
            try { abort(); } catch { }
            try { Statistics(); Log("終了（失敗）"); } catch { }
            return false;
        }
        finally
        {
            try
            {
                bool ok = succeeded && (failure.Length == 0 || restoreWarning);
                completed?.Invoke(ok, failure, unregistered ? SyncOutcome.UnregisteredDevice : !ok ? SyncOutcome.Failed : failure.Length == 0 ? SyncOutcome.Success : SyncOutcome.Warning);
            }
            catch { }
            try { file?.Dispose(); } catch { }
            if (accountLock is not null) Monitor.Exit(accountLock);
        }
    }
}
