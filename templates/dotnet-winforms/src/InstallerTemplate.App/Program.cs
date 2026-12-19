using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace InstallerFirst
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            string profilePath = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "--profile", StringComparison.OrdinalIgnoreCase)) { profilePath = args[i + 1]; break; }
            }
            if (string.IsNullOrWhiteSpace(profilePath))
                profilePath = Path.Combine(AppContext.BaseDirectory, "game.profile.json");

            GameProfile profile;
            try
            {
                profile = GameProfile.Load(profilePath);
            }
            catch (Exception ex)
            {
                MessageBox.Show("读取游戏适配档案失败：\r\n" + ex.Message + "\r\n\r\n请把 game.profile.json 放在安装器 exe 同目录，或用 --profile <路径> 指定。",
                    "Installer-First 安装器模板");
                return;
            }

            string mutexName = "InstallerFirst_" + InstallerCore.Sha256Text(profile.installerName).Substring(0, 16);
            bool createdNew;
            using (var mutex = new Mutex(true, mutexName, out createdNew))
            {
                if (!createdNew) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                string dataDir = AppContext.BaseDirectory;
                try
                {
                    string probe = Path.Combine(dataDir, ".write_test_" + Guid.NewGuid().ToString("N"));
                    File.WriteAllText(probe, "ok");
                    File.Delete(probe);
                }
                catch
                {
                    // 安装器所在目录不可写（例如放进 Program Files）：数据改存到 %LOCALAPPDATA%
                    dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), profile.installerDataFallback);
                }

                try { InstallerCore.Init(dataDir, profile); }
                catch (Exception ex)
                {
                    MessageBox.Show("初始化安装器数据目录失败：" + ex.Message, profile.installerName);
                    return;
                }

                Application.ThreadException += (s, e) => Report(e.Exception, "UI", profile);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Report((Exception)e.ExceptionObject, "AppDomain", profile);

                Application.Run(new MainForm());
            }
        }

        private static void Report(Exception ex, string tag, GameProfile profile)
        {
            try
            {
                File.AppendAllText(Path.Combine(InstallerCore.DataDir, "安装器错误.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + tag + "] " + ex + "\r\n");
            }
            catch { }
            MessageBox.Show("安装器遇到异常，详情已记录到 安装器错误.log：\r\n" + ex.Message, profile.installerName);
        }
    }
}
