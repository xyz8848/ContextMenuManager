using BluePointLilac.Controls;
using BluePointLilac.Methods;
using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;

namespace ContextMenuManager.Methods
{
    sealed class Updater
    {
        /// <summary>定期检查更新</summary>
        public static void PeriodicUpdate()
        {
            int day = AppConfig.UpdateFrequency;
            if(day == -1) return;//自动检测更新频率为-1则从不自动检查更新
            //如果上次检测更新时间加上时间间隔早于或等于今天以前就进行更新操作
            DateTime time = AppConfig.LastCheckUpdateTime.AddDays(day);
            //time = DateTime.Today;//测试用
            if(time > DateTime.Today) return;
            AppConfig.LastCheckUpdateTime = DateTime.Today;
            Form owner = Application.OpenForms.Count > 0 ? Application.OpenForms[0] : null;
            _ = PeriodicUpdateAsync(owner);
        }

        private static async Task PeriodicUpdateAsync(Form owner)
        {
            try
            {
                UpdateCheckResult result = await CheckAsync();
                ShowResult(result, false, owner);
            }
            catch { }//后台自动检查失败时不打扰用户
        }

        /// <summary>在后台检查最新版本，不访问界面</summary>
        public static async Task<UpdateCheckResult> CheckAsync()
        {
            (string tagName, string body) = await Task.Run(() => FetchLatestRelease());
            UpdateCheckResult result = new UpdateCheckResult { Body = body };
            if(string.IsNullOrWhiteSpace(tagName)) return result;
            if(!Version.TryParse(tagName.Trim().TrimStart('v', 'V'), out Version webVer)) return result;
            Version appVer = new Version(Application.ProductVersion);
#if DEBUG
            appVer = new Version(0, 0, 0, 0);//测试用
#endif
            result.CurrentVersion = appVer;
            result.LatestVersion = webVer;
            return result;
        }

        private static (string tagName, string body) FetchLatestRelease()
        {
            using(UAWebClient client = new UAWebClient())
            {
                XmlDocument doc = client.GetWebJsonToXml(AppConfig.GithubLatestApi);
                XmlNode root = doc?.FirstChild;
                return (root?.SelectSingleNode("tag_name")?.InnerText,
                        root?.SelectSingleNode("body")?.InnerText);
            }
        }

        /// <summary>显示检查结果（检测到新版本后提醒用户前往浏览器下载）</summary>
        public static void ShowResult(UpdateCheckResult result, bool isManual, Form owner)
        {
            RunOnUi(owner, () =>
            {
                if(result?.LatestVersion == null)
                {
                    if(isManual) ShowUpdateDataInvalid(owner);
                    return;
                }

                if(result.CurrentVersion >= result.LatestVersion)
                {
                    if(isManual)
                    {
                        AppMessageBox.Show(AppString.Message.VersionIsLatest,
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    return;
                }

                string info = AppString.Message.UpdateInfo.Replace("%v1", result.CurrentVersion.ToString()).Replace("%v2", result.LatestVersion.ToString());
                if(!string.IsNullOrWhiteSpace(result.Body)) info += "\r\n\r\n" + MachinedInfo(result.Body);
                string choice = MessageBoxEx.Show(info, AppString.General.AppName,
                    new[] { ResourceString.Cancel, AppString.Message.GoToDownload },
                    MessageBoxImage.Information, owner);
                if(choice == AppString.Message.GoToDownload) ExternalProgram.OpenWebUrl(AppConfig.GithubLatest);
            });
        }

        private static void ShowUpdateDataInvalid(Form owner)
        {
            string msg = AppString.Message.UpdateDataInvalid + "\r\n" + AppString.Message.OpenWebUrl;
            if(AppMessageBox.Show(msg, MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            ExternalProgram.OpenWebUrl(AppConfig.GithubLatest);
        }

        /// <summary>显示网络错误（仅手动检查时提示）</summary>
        public static void ShowWebError(bool isManual, string detail, Form owner)
        {
            if(!isManual) return;
            RunOnUi(owner, () =>
            {
                string msg = AppString.Message.WebDataReadFailed;
                if(!string.IsNullOrWhiteSpace(detail)) msg += "\r\n" + detail;
                msg += "\r\n" + AppString.Message.OpenWebUrl;
                if(AppMessageBox.Show(msg, MessageBoxButtons.OKCancel) != DialogResult.OK) return;
                ExternalProgram.OpenWebUrl(AppConfig.GithubLatest);
            });
        }

        /// <summary>若当前不在UI线程则切换到UI线程执行</summary>
        private static void RunOnUi(Form owner, Action action)
        {
            if(owner != null && owner.IsDisposed) return;
            if(owner != null && owner.IsHandleCreated && owner.InvokeRequired) owner.Invoke(action);
            else action();
        }

        /// <summary>加工处理更新信息，去掉标题头</summary>
        private static string MachinedInfo(string info)
        {
            string str = string.Empty;
            string[] lines = info.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            for(int m = 0; m < lines.Length; m++)
            {
                string line = lines[m];
                for(int n = 1; n <= 6; n++)
                {
                    if(line.StartsWith(new string('#', n) + ' '))
                    {
                        line = line.Substring(n + 1);
                        break;
                    }
                }
                str += line + "\r\n";
            }
            return str;
        }
    }

    /// <summary>一次更新检查的结果</summary>
    sealed class UpdateCheckResult
    {
        public Version CurrentVersion { get; set; }
        public Version LatestVersion { get; set; }
        public string Body { get; set; }
    }
}
