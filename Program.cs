using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Right Click Changer")]
[assembly: AssemblyProduct("Right Click Changer")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace RightClickChanger
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "RightClickChanger_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    return; // 二重起動防止
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
        }
    }

    internal sealed class MainForm : Form
    {
        private const string Clsid1 = "{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
        private const string Clsid2 = "{51668040-5e31-4023-bbe3-149163bd80f1}";
        private const string KeyBase = @"HKCU\Software\Classes\CLSID\";

        private Label lblStatus;
        private Label lblHint;
        private Button btnNew;
        private Button btnOld;
        private Button btnApply;

        public MainForm()
        {
            InitializeUi();
            RefreshStatus();
        }

        // ------------------------------------------------------------
        // UI
        // ------------------------------------------------------------
        private void InitializeUi()
        {
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = SystemFonts.MessageBoxFont;

            Text = "Right Click Changer";
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch (Exception)
            {
                // アイコン取得に失敗しても動作には影響しない
            }
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(360, 180);

            lblStatus = new Label();
            lblStatus.Location = new Point(20, 16);
            lblStatus.Size = new Size(320, 24);
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;

            Font bigFont = new Font(Font.FontFamily, 14F, FontStyle.Bold);

            btnNew = new Button();
            btnNew.Text = "新";
            btnNew.Font = bigFont;
            btnNew.Location = new Point(20, 50);
            btnNew.Size = new Size(150, 52);
            btnNew.Click += BtnNew_Click;

            btnOld = new Button();
            btnOld.Text = "旧";
            btnOld.Font = bigFont;
            btnOld.Location = new Point(190, 50);
            btnOld.Size = new Size(150, 52);
            btnOld.Click += BtnOld_Click;

            lblHint = new Label();
            lblHint.Text = "変更後は「適用」で\r\nエクスプローラーを再起動します";
            lblHint.ForeColor = SystemColors.GrayText;
            lblHint.Location = new Point(20, 122);
            lblHint.Size = new Size(200, 40);

            btnApply = new Button();
            btnApply.Text = "適用";
            btnApply.Location = new Point(230, 126);
            btnApply.Size = new Size(110, 36);
            btnApply.Click += BtnApply_Click;

            Controls.Add(lblStatus);
            Controls.Add(btnNew);
            Controls.Add(btnOld);
            Controls.Add(lblHint);
            Controls.Add(btnApply);
        }

        private void SetBusy(bool busy)
        {
            btnNew.Enabled = !busy;
            btnOld.Enabled = !busy;
            btnApply.Enabled = !busy;
            UseWaitCursor = busy;
        }

        private void RefreshStatus()
        {
            lblStatus.Text = IsClassicMenu()
                ? "現在の設定： 旧（クラシックメニュー）"
                : "現在の設定： 新（Windows 11 標準メニュー）";
        }

        // ------------------------------------------------------------
        // ボタン処理
        // ------------------------------------------------------------
        private void BtnNew_Click(object sender, EventArgs e)
        {
            RunAsync(delegate
            {
                // reg delete ... を2本続けて実行（キーが無い場合のエラーは無視）
                RegDelete(Clsid1);
                RegDelete(Clsid2);

                if (IsClassicMenu())
                {
                    return "レジストリの削除に失敗しました。";
                }
                return null;
            });
        }

        private void BtnOld_Click(object sender, EventArgs e)
        {
            RunAsync(delegate
            {
                // reg add ... を2本続けて実行
                int r1 = RegAdd(Clsid1);
                int r2 = RegAdd(Clsid2);

                if (r1 != 0 || r2 != 0 || !IsClassicMenu())
                {
                    return "レジストリの書き込みに失敗しました。";
                }
                return null;
            });
        }

        private void BtnApply_Click(object sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show(
                this,
                "エクスプローラーを再起動します。\r\n開いているフォルダウィンドウは閉じられます。\r\nよろしいですか？",
                Text,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (result != DialogResult.Yes)
            {
                return;
            }

            RunAsync(delegate
            {
                RestartExplorer();
                return null;
            });
        }

        private void RunAsync(Func<string> work)
        {
            SetBusy(true);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string error = null;
                try
                {
                    error = work();
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }

                try
                {
                    BeginInvoke(new MethodInvoker(delegate { OnWorkDone(error); }));
                }
                catch (InvalidOperationException)
                {
                    // フォームが既に閉じられている場合は何もしない
                }
            });
        }

        private void OnWorkDone(string error)
        {
            SetBusy(false);
            RefreshStatus();

            if (error != null)
            {
                MessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ------------------------------------------------------------
        // レジストリ / プロセス操作
        // ------------------------------------------------------------
        private static bool IsClassicMenu()
        {
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
                using (RegistryKey key = baseKey.OpenSubKey(@"Software\Classes\CLSID\" + Clsid1 + @"\InprocServer32"))
                {
                    return key != null;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static int RegAdd(string clsid)
        {
            return RunHidden("reg.exe", "add \"" + KeyBase + clsid + "\\InprocServer32\" /ve /f");
        }

        private static int RegDelete(string clsid)
        {
            return RunHidden("reg.exe", "delete \"" + KeyBase + clsid + "\" /f");
        }

        private static void RestartExplorer()
        {
            RunHidden("taskkill.exe", "/f /im explorer.exe");

            // Windows が自動でシェルを再起動する場合があるため、最大約3秒待つ
            for (int i = 0; i < 6; i++)
            {
                Thread.Sleep(500);
                if (Process.GetProcessesByName("explorer").Length > 0)
                {
                    return;
                }
            }

            ProcessStartInfo psi = new ProcessStartInfo("explorer.exe");
            psi.UseShellExecute = true;
            Process.Start(psi);
        }

        // 32bitプロセスから起動された場合でも64bit版の reg.exe / taskkill.exe を使う
        private static string SystemDir()
        {
            if (Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess)
            {
                return Path.Combine(Environment.GetEnvironmentVariable("WINDIR"), "Sysnative");
            }
            return Environment.SystemDirectory;
        }

        private static int RunHidden(string exeName, string arguments)
        {
            ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(SystemDir(), exeName), arguments);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WindowStyle = ProcessWindowStyle.Hidden;

            using (Process p = Process.Start(psi))
            {
                p.WaitForExit();
                return p.ExitCode;
            }
        }
    }
}
