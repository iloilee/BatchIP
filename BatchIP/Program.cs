using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyVersion("2.6.0.0")]
[assembly: AssemblyFileVersion("2.6.0.0")]

namespace BatchIP
{
    internal static class Program
    {
        private const int SW_RESTORE = 9;
        private const string GlobalMutexName = @"Global\BatchIP_SingleInstance_Mutex";
        private const string LocalMutexName = @"Local\BatchIP_SingleInstance_Mutex";

        [DllImport("user32.dll")]
        private static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool BringWindowToTop(IntPtr hWnd);

        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool createdNew;
            Mutex mutex = null;
            try
            {
                mutex = new Mutex(true, GlobalMutexName, out createdNew);
            }
            catch (UnauthorizedAccessException)
            {
                mutex = new Mutex(true, LocalMutexName, out createdNew);
            }
            catch
            {
                mutex = new Mutex(true, LocalMutexName, out createdNew);
            }

            using (mutex)
            {
                if (!createdNew)
                {
                    LoadSavedLanguageForNotice();
                    ActivateExistingInstance();
                    MessageBox.Show(
                        L.T(
                            "BatchIP hiện đang chạy!\r\nCửa sổ đang mở đã được đưa lên phía trước.",
                            "BatchIP is already running!\r\nThe active window has been brought to the front."),
                        "BatchIP v2.6",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                Application.Run(new MainForm());
                GC.KeepAlive(mutex);
            }
        }

        private static void LoadSavedLanguageForNotice()
        {
            try
            {
                string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
                string cfgPath = Path.Combine(exeDir ?? "", "BatchIP_Config.json");
                if (!File.Exists(cfgPath))
                {
                    string localDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "BatchIP");
                    cfgPath = Path.Combine(localDir, "BatchIP_Config.json");
                }
                if (File.Exists(cfgPath))
                {
                    var net = new NetworkService();
                    var cfg = net.LoadConfig(cfgPath);
                    L.SetLang(cfg.Language);
                }
            }
            catch { }
        }

        private static void ActivateExistingInstance()
        {
            try
            {
                using (var current = Process.GetCurrentProcess())
                {
                    foreach (var proc in Process.GetProcessesByName(current.ProcessName))
                    {
                        using (proc)
                        {
                            if (proc.Id == current.Id) continue;
                            IntPtr hWnd = proc.MainWindowHandle;
                            if (hWnd == IntPtr.Zero) continue;

                            if (IsIconic(hWnd))
                                ShowWindowAsync(hWnd, SW_RESTORE);
                            BringWindowToTop(hWnd);
                            SetForegroundWindow(hWnd);
                            return;
                        }
                    }
                }
            }
            catch { }
        }
    }
}
