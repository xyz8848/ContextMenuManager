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
            Task.Run(() =>
            {
                try { CheckUpdate(false, owner); }
                catch { }//后台自动检查失败时不打扰用户
            });
        }

        /// <summary>检查程序更新，检测到新版本后提醒用户前往浏览器下载</summary>
        /// <param name="isManual">是否为手动点击检查更新</param>
        public static void Update(bool isManual)
        {
            AppConfig.LastCheckUpdateTime = DateTime.Today;
            CheckUpdate(isManual, null);
        }

        /// <summary>检查程序更新</summary>
        /// <param name="isManual">是否为手动点击检查更新</param>
        /// <param name="owner">用于在UI线程弹出提醒的主窗体</param>
        private static void CheckUpdate(bool isManual, Form owner)
        {
            try
            {
                CheckUpdateCore(isManual, owner);
            }
            catch(Exception ex)
            {
                ShowWebError(owner, isManual, ex.Message);
            }
        }

        private static void CheckUpdateCore(bool isManual, Form owner)
        {
            string tagName;
            string body;
            using(UAWebClient client = new UAWebClient())
            {
                XmlDocument doc = client.GetWebJsonToXml(AppConfig.GithubLatestApi);
                XmlNode root = doc?.FirstChild;
                tagName = root?.SelectSingleNode("tag_name")?.InnerText;
                body = root?.SelectSingleNode("body")?.InnerText;
            }

            if(string.IsNullOrWhiteSpace(tagName))
            {
                if(isManual) ShowUpdateDataInvalid(owner);
                return;
            }

            if(!Version.TryParse(tagName.Trim().TrimStart('v', 'V'), out Version webVer))
            {
                if(isManual) ShowUpdateDataInvalid(owner);
                return;
            }

            Version appVer = new Version(Application.ProductVersion);
#if DEBUG
            appVer = new Version(0, 0, 0, 0);//测试用
#endif
            if(appVer >= webVer)
            {
                if(isManual)
                {
                    RunOnUi(owner, () => AppMessageBox.Show(AppString.Message.VersionIsLatest,
                        MessageBoxButtons.OK, MessageBoxIcon.Information));
                }
                return;
            }

            string info = AppString.Message.UpdateInfo.Replace("%v1", appVer.ToString()).Replace("%v2", webVer.ToString());
            if(!string.IsNullOrWhiteSpace(body)) info += "\r\n\r\n" + MachinedInfo(body);
            RunOnUi(owner, () =>
            {
                string result = MessageBoxEx.Show(info, AppString.General.AppName,
                    new[] { ResourceString.Cancel, AppString.Message.GoToDownload },
                    MessageBoxImage.Information, owner);
                if(result == AppString.Message.GoToDownload) ExternalProgram.OpenWebUrl(AppConfig.GithubLatest);
            });
        }

        private static void ShowUpdateDataInvalid(Form owner)
        {
            RunOnUi(owner, () =>
            {
                string msg = AppString.Message.UpdateDataInvalid + "\r\n" + AppString.Message.OpenWebUrl;
                if(AppMessageBox.Show(msg, MessageBoxButtons.OKCancel) != DialogResult.OK) return;
                ExternalProgram.OpenWebUrl(AppConfig.GithubLatest);
            });
        }

        private static void ShowWebError(Form owner, bool isManual, string detail)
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
}
