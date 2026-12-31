using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using System;
using System.Threading.Tasks;
using System.Windows;

namespace ContextMenuManager.UI.Services
{
    /// <summary>更新检查，结果使用 WPF 对话框展示</summary>
    public static class UpdateService
    {
        /// <summary>按设置的频率在启动后自动检查一次更新</summary>
        public static void PeriodicCheck()
        {
            int day = AppConfig.UpdateFrequency;
            if(day == -1) return;//从不自动检查更新
            DateTime time = AppConfig.LastCheckUpdateTime.AddDays(day);
            if(time > DateTime.Today) return;
            AppConfig.LastCheckUpdateTime = DateTime.Today;
            _ = PeriodicCheckAsync();
        }

        private static async Task PeriodicCheckAsync()
        {
            try
            {
                UpdateCheckResult result = await Updater.CheckAsync();
                if(result?.LatestVersion == null) return;
                if(result.CurrentVersion >= result.LatestVersion) return;
                Task show = await Application.Current.Dispatcher.InvokeAsync(() => ShowResultAsync(result, false));
                await show;
            }
            catch { }//后台自动检查失败时不打扰用户
        }

        /// <summary>手动检查更新，网络或数据异常时给出提示</summary>
        public static async Task CheckManuallyAsync()
        {
            UpdateCheckResult result;
            try
            {
                result = await Updater.CheckAsync();
            }
            catch(Exception ex)
            {
                string msg = AppString.Message.WebDataReadFailed;
                if(!string.IsNullOrWhiteSpace(ex.Message)) msg += "\n" + ex.Message;
                msg += "\n" + AppString.Message.OpenWebUrl;
                if(await AppDialog.ConfirmExAsync(msg, AppString.Dialog.Ok, AppString.Dialog.Cancel))
                {
                    ExternalProgram.OpenWebUrl(AppConfig.GithubLatest);
                }
                return;
            }
            await ShowResultAsync(result, true);
        }

        private static async Task ShowResultAsync(UpdateCheckResult result, bool isManual)
        {
            if(result?.LatestVersion == null)
            {
                if(!isManual) return;
                string msg = AppString.Message.UpdateDataInvalid + "\n" + AppString.Message.OpenWebUrl;
                if(await AppDialog.ConfirmExAsync(msg, AppString.Dialog.Ok, AppString.Dialog.Cancel))
                {
                    ExternalProgram.OpenWebUrl(AppConfig.GithubLatest);
                }
                return;
            }
            if(result.CurrentVersion >= result.LatestVersion)
            {
                if(isManual) await AppDialog.AlertAsync(AppString.Message.VersionIsLatest);
                return;
            }
            string info = AppString.Message.UpdateInfo
                .Replace("%v1", result.CurrentVersion.ToString())
                .Replace("%v2", result.LatestVersion.ToString());
            if(!string.IsNullOrWhiteSpace(result.Body)) info += "\n\n" + MachinedInfo(result.Body);
            if(await AppDialog.ConfirmExAsync(info, AppString.Message.GoToDownload, AppString.Dialog.Cancel))
            {
                ExternalProgram.OpenWebUrl(AppConfig.GithubLatest);
            }
        }

        /// <summary>去掉 Markdown 标题头</summary>
        private static string MachinedInfo(string info)
        {
            string str = string.Empty;
            string[] lines = info.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            foreach(string raw in lines)
            {
                string line = raw;
                for(int n = 1; n <= 6; n++)
                {
                    if(line.StartsWith(new string('#', n) + ' '))
                    {
                        line = line.Substring(n + 1);
                        break;
                    }
                }
                str += line + "\n";
            }
            return str.TrimEnd('\n');
        }
    }
}
