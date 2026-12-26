using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;

namespace CornerTodo
{
    internal sealed partial class MainWindow
    {
        private readonly DataLocationHistory locationHistory;
        private bool checkedDataLocation;
        private bool backupEnabled;
        private DateTime? backedUpDate;
        private DateTime nextBackupAttempt;

        private void EnsureDailyBackup()
        {
            DateTime now = DateTime.Now;
            if (!backupEnabled || disposed || preview || store.RecoveryRequired || backedUpDate == now.Date ||
                (nextBackupAttempt.Date == now.Date && now < nextBackupAttempt) ||
                (state.Items.Count == 0 && state.RecurringRules.Count == 0)) return;
            try {
                if (new DataMigrationService(ActiveDataDirectory).SaveDailyBackup(now)) backedUpDate = now.Date;
            }
            catch (Exception error) {
                nextBackupAttempt = now.AddMinutes(30);
                Diagnostics.Log("Daily backup: " + error);
                ShowStatus("每日备份未完成，稍后会重试。" + error.Message);
            }
        }

        private string ActiveDataDirectory { get { return Path.GetDirectoryName(store.DataFilePath); } }

        private void OfferExistingData()
        {
            if (checkedDataLocation || preview || (!store.RecoveryRequired && !String.IsNullOrEmpty(store.LoadWarning))) return;
            checkedDataLocation = true;
            OpenDataImport(true);
        }

        private void OpenDataImport(bool automatic, bool history = false)
        {
            if (disposed || preview || HostLost || applicationInteraction.IsBusy) return;
            string currentDirectory = ActiveDataDirectory;
            var migration = new DataMigrationService(currentDirectory);
            try {
                bool recovering = store.RecoveryRequired;
                List<MigrationDataInfo> localBackups = null;
                if (automatic && !recovering) {
                    // A known folder can lose both documents while retaining daily snapshots.
                    // Do not prompt for a deliberately cleared but valid empty document.
                    if (state.Items.Count == 0 && state.RecurringRules.Count == 0 &&
                        !File.Exists(store.DataFilePath) && !File.Exists(store.DataFilePath + ".bak") &&
                        Directory.Exists(Path.Combine(currentDirectory, "DailyBackups"))) {
                        localBackups = migration.FindDailyBackups();
                        history = localBackups.Count > 0;
                    }
                    if (!history) {
                        if (locationHistory == null) return;
                        if (locationHistory.WasOffered(currentDirectory)) {
                            RememberActiveLocation();
                            return;
                        }
                    }
                }
                var sources = new List<string>();
                if (!history && locationHistory != null) {
                    try { sources.Add(locationHistory.RecentDirectory()); }
                    catch (Exception error) { Diagnostics.Log("Import lookup of recent directory failed: " + error.Message); }
                    try { sources.Add(startupManager.Inspect().RegisteredDataDirectory); }
                    catch (Exception error) { Diagnostics.Log("Import lookup of startup directory failed: " + error.Message); }
                }
                // A disconnected network share can delay Shell startup. A user
                // can still explicitly select it or open the import menu later.
                if (automatic) sources.RemoveAll(IsNetworkLocation);
                List<MigrationDataInfo> candidates = migration.FindCandidates(sources);
                if (history || recovering) {
                    try { candidates.InsertRange(0, localBackups ?? migration.FindDailyBackups()); }
                    catch (Exception error) {
                        if (history) throw;
                        Diagnostics.Log("Daily backup lookup: " + error);
                    }
                }
                using (applicationInteraction.EnterModal()) {
                    // Commit pending geometry before taking the comparison snapshot. While
                    // the dialog is open timers must not save over the snapshot on display.
                    if (saveTimer.IsEnabled) { saveTimer.Stop(); SaveGeometry(); }
                    var current = recovering ? migration.InspectRecoveryTarget() : migration.Inspect(currentDirectory);
                    if (automatic && !recovering) {
                        candidates.RemoveAll(info => current.SameDataAs(info));
                        if (candidates.Count == 0) {
                            RememberLocation(state.Items.Count != 0 || state.RecurringRules.Count != 0);
                            return;
                        }
                    }
                    interaction.StopAnimation(); RevealFromEdge();
                    var dialog = new DataImportWindow(migration, current, candidates, history);
                    FitPanelDialog(dialog);
                    ShowChildDialog(dialog);
                    if (dialog.Imported == null) {
                        if (!history && !recovering && (automatic || dialog.UseCurrent)) RememberLocation(dialog.UseCurrent);
                        return;
                    }
                    string completion = (dialog.StartedEmpty ? "已新建空清单。" : (history || recovering ? "已恢复 " : "已导入 ") + dialog.Imported.State.Items.Count + " 条待办。")
                        + (recovering ? "原始文件已保存在以下目录的 BeforeImport 中：\n" : "备份位置：\n") + dialog.Imported.BackupDirectory;
                    string title = recovering ? "数据处理完成" : history ? "恢复完成" : "导入完成";
                    try { ApplyImportedState(dialog.Imported); }
                    catch (Exception error) {
                        Diagnostics.Log("Imported data committed; display refresh failed: " + error);
                        completion += "\n\n部分界面未能刷新，下次启动会读取已导入的数据。";
                    }
                    RememberLocation(true);
                    if (current.Exists) completion += "\n\n要恢复这次导入前的数据，请从“导入旧数据”选择此备份内的 BeforeImport 文件夹。";
                    if (locationHistory != null && HasOtherStartupLocation()) {
                        if (ShowModal(completion + "\n\n登录自启仍指向另一位置。是否改用当前程序和当前数据目录？",
                            title, MessageBoxButton.YesNo, MessageBoxImage.Information, MessageBoxResult.No) == MessageBoxResult.Yes)
                            TrySetStartup(true);
                    }
                    else ShowModal(completion, title, MessageBoxButton.OK, MessageBoxImage.Information, MessageBoxResult.OK);
                }
            }
            catch (Exception error) {
                Diagnostics.Log("Data import: " + error);
                ShowStatus("数据导入提示：" + error.Message);
            }
            finally { if (!automatic) ResumeAttention(); }
        }

        internal void ApplyImportedState(MigrationResult result)
        {
            // The service has already written the snapshot and made the recovery
            // copy. Adopt it in place so all bound task commands keep one session.
            session.AdoptSavedState(result.State);
            store.AcceptCommittedRecovery(result.CommittedDigest);
            panel.StatusText.Visibility = Visibility.Collapsed;
            state = session.Snapshot();
            EnsureDailyBackup();
            missedRecurrencesOffered = false;
            saveTimer.Stop();
            reminders.ClearPending();
            interaction.Initialize(state.Settings);
            savedBaseline = interaction.BaselineBounds;
            desktopAttachment.SetFloating(state.Settings.AlwaysOnTop);
            panel.UpdateCollapsed(state, DateTime.Now);
            Render();
            UpdateExpansion(true, true);
        }

        private bool HasOtherStartupLocation()
        {
            try {
                var registration = startupManager.Inspect();
                return registration.IsManaged && !registration.MatchesCurrent;
            }
            catch (Exception error) { Diagnostics.Log("Post-import startup inspection failed: " + error.Message); return false; }
        }

        private static bool IsNetworkLocation(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) return false;
            if (path.StartsWith(@"\\", StringComparison.Ordinal)) return true;
            try { return new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Network; }
            catch (ArgumentException) { return true; }
            catch (IOException) { return true; }
            catch (UnauthorizedAccessException) { return true; }
        }

        private void RememberActiveLocation()
        {
            if (state.Items.Count != 0 || state.RecurringRules.Count != 0) RememberLocation(true);
        }

        private void RememberLocation(bool useAsRecent)
        {
            if (locationHistory == null) return;
            try { locationHistory.Record(ActiveDataDirectory, useAsRecent); }
            catch (Exception error) { Diagnostics.Log("Could not remember data location: " + error.Message); }
        }
    }
}
