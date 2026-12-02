#nullable enable

using System;
using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ByteTools_Modding_Engine.Helpers
{
    public static class Updates
    {
        public static readonly Version? CurrentVersion = Assembly.GetExecutingAssembly().GetName().Version;

        private const string VersionUrl = "https://raw.githubusercontent.com/V0idpool/ByteTools-Modding-Engine/refs/heads/main/version.txt";
        private const string DownloadUrl = "https://github.com/V0idpool/ByteTools-Modding-Engine/releases";

        private static readonly HttpClient SharedHttpClient = new()
        {
            Timeout = TimeSpan.FromSeconds(5)
        };

        private static readonly TimeSpan CheckCooldown = TimeSpan.FromSeconds(60);
        private static long _lastCheckTicks;
        private static int _isChecking;

        public static async Task CheckForUpdates()
        {
            if (Interlocked.CompareExchange(ref _isChecking, 1, 0) != 0)
                return;

            try
            {
                long nowTicks = DateTime.UtcNow.Ticks;
                long lastTicks = Interlocked.Read(ref _lastCheckTicks);

                if (lastTicks > 0 && (nowTicks - lastTicks) < CheckCooldown.Ticks)
                    return;

                Interlocked.Exchange(ref _lastCheckTicks, nowTicks);

                using HttpResponseMessage response = await SharedHttpClient.GetAsync(VersionUrl);
                if (!response.IsSuccessStatusCode) return;

                string rawContent = (await response.Content.ReadAsStringAsync()).Trim();
                if (string.IsNullOrWhiteSpace(rawContent)) return;

                string[] lines = rawContent.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                string latestVersionTxt = lines[0].Trim().TrimStart('v', 'V');
                string releaseNotes = lines.Length > 1
                    ? string.Join(Environment.NewLine + Environment.NewLine, lines[1..]).Trim()
                    : string.Empty;

                if (CurrentVersion is not null && Version.TryParse(latestVersionTxt, out Version? onlineVersion) && onlineVersion > CurrentVersion)
                {
                    ShowUpdateAvailableDialog(CurrentVersion.ToString(), onlineVersion.ToString(), releaseNotes);
                }
            }
            catch (HttpRequestException)
            {
            }
            catch (TaskCanceledException)
            {
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
            }
            finally
            {
                Interlocked.Exchange(ref _isChecking, 0);
            }
        }

        private static void ShowUpdateAvailableDialog(string currentVer, string latestVer, string releaseNotes)
        {
            void OpenDialog()
            {
                using var dlg = new UpdateDlg(currentVer, latestVer, releaseNotes);
                DialogResult result = MainForm.Instance is not null
                    ? dlg.ShowDialog(MainForm.Instance)
                    : dlg.ShowDialog();

                if (result == DialogResult.OK)
                {
                    Process.Start(new ProcessStartInfo(DownloadUrl) { UseShellExecute = true });
                }
            }

            if (MainForm.Instance is not null && MainForm.Instance.InvokeRequired)
            {
                MainForm.Instance.BeginInvoke((Action)OpenDialog);
            }
            else
            {
                OpenDialog();
            }
        }
    }
}