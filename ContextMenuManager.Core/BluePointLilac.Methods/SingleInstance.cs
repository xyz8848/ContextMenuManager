using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace BluePointLilac.Methods
{
    public static class SingleInstance
    {
        /// <summary>退出应用程序的回调，由UI层在启动时注入</summary>
        /// <remarks>WPF下为Application.Current.Shutdown()；WinForms的Application.Exit对WPF的Dispatcher循环无效</remarks>
        public static Action ExitApplication;

        [DllImport("user32.dll")]
        private static extern bool ShowWindowAsync(IntPtr hWnd, int cmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        /// <summary>判断单实例程序是否正在运行</summary>
        /// <remarks>若正在运行激活窗口</remarks>
        public static bool IsRunning()
        {
            using(Process current = Process.GetCurrentProcess())
            {
                string currentPath = GetProcessPath(current) ?? Environment.ProcessPath;
                if(string.IsNullOrEmpty(currentPath)) return false;
                foreach(Process process in Process.GetProcessesByName(current.ProcessName))
                {
                    using(process)
                    {
                        if(process.Id == current.Id) continue;
                        string path = GetProcessPath(process);
                        if(string.IsNullOrEmpty(path)) continue;
                        if(string.Equals(path, currentPath, StringComparison.OrdinalIgnoreCase))
                        {
                            const int SW_RESTORE = 9;
                            ShowWindowAsync(process.MainWindowHandle, SW_RESTORE);
                            SetForegroundWindow(process.MainWindowHandle);
                            return true;
                        }
                    }
                }
                return false;
            }
        }

        /// <summary>获取进程主模块路径，跨用户或无权限访问时返回 null</summary>
        private static string GetProcessPath(Process process)
        {
            try
            {
                return process.MainModule?.FileName;
            }
            catch(Exception ex) when(ex is System.ComponentModel.Win32Exception
                || ex is InvalidOperationException || ex is NotSupportedException)
            {
                return null;
            }
        }

        /// <summary>重启单实例程序</summary>
        /// <param name="args">重启程序时传入参数</param>
        /// <param name="updatePath">用于更新程序的新版本文件路径，为null则为普通重启</param>
        public static void Restart(string[] args = null, string updatePath = null)
        {
            string appPath = Application.ExecutablePath;
            string command = appPath;
            if(args != null && args.Length > 0) command += "," + string.Join(" ", args);
            List<string> contents = new List<string>();
            //vbs命令逐行执行不等待，故加些代码确定上一条命令执行是否完成
            contents.AddRange(new[]
            {
                "On Error Resume Next",
                "WScript.Sleep 1000",//等待程序结束
                "Dim wsh, fso",
                "Set wsh = CreateObject(\"WScript.Shell\")",
                "Set fso = CreateObject(\"Scripting.FileSystemObject\")",
            });

            if(File.Exists(updatePath))
            {
                contents.AddRange(new[]
                {
                    $"fso.DeleteFile \"{appPath}\"",
                    $"Do While fso.FileExists(\"{appPath}\")",
                        "WScript.Sleep 100",
                    "Loop",//确定文件删除完成
                    $"fso.MoveFile \"{updatePath}\",\"{appPath}\"",//更新文件
                    $"Do While fso.FileExists(\"{updatePath}\")",//确定文件已被移动
                        "WScript.Sleep 100",
                    $"Loop",
                });
            }
            contents.AddRange(new[]
            {
                $"wsh.Run \"{command}\"",
                "fso.DeleteFile(WScript.ScriptFullName)",//vbs自删命令
                "Set wsh = Nothing",
                "Set fso = Nothing",
            });

            string vbsPath = Path.GetTempPath() + Guid.NewGuid() + ".vbs";
            File.WriteAllLines(vbsPath, contents.ToArray(), Encoding.Unicode);
            //先启动重启脚本再退出本进程，确保本进程结束后新实例才会启动
            using(Process process = new Process())
            {
                process.StartInfo.FileName = "wscript.exe";
                process.StartInfo.Arguments = vbsPath;
                process.Start();
            }
            ExitApplication?.Invoke();
            if(ExitApplication == null) Application.Exit();//UI层未注入回调时的WinForms兼容退出
        }
    }
}