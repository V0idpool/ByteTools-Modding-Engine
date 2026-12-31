#nullable enable

using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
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

        private const int MaxResponseBytes = 64 * 1024;

        private static readonly HttpClient SharedHttpClient = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            string ver = CurrentVersion is not null
                ? $"{CurrentVersion.Major}.{CurrentVersion.Minor}.{CurrentVersion.Build}"
                : "2.0.0";
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ByteTools", ver));
            return client;
        }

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

                using HttpResponseMessage response = await SharedHttpClient.GetAsync(
                    VersionUrl, HttpCompletionOption.ResponseHeadersRead);
                if (!response.IsSuccessStatusCode) return;

                if (response.Content.Headers.ContentLength is long cl && cl > MaxResponseBytes)
                    return;

                string rawContent;
                await using (Stream stream = await response.Content.ReadAsStreamAsync())
                {
                    byte[] buf = new byte[MaxResponseBytes + 1];
                    int total = 0;
                    while (total < buf.Length)
                    {
                        int n = await stream.ReadAsync(buf.AsMemory(total, buf.Length - total));
                        if (n <= 0) break;
                        total += n;
                    }
                    if (total > MaxResponseBytes) return;
                    rawContent = Encoding.UTF8.GetString(buf, 0, total).Trim();
                }

                Interlocked.Exchange(ref _lastCheckTicks, nowTicks);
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
            Form? main = MainForm.Instance;
            if (main is not null && (main.IsDisposed || !main.IsHandleCreated))
                return;

            void OpenDialog()
            {
                if (main is not null && main.IsDisposed) return;

                using var dlg = new UpdateDlg(currentVer, latestVer, releaseNotes);
                DialogResult result = main is not null
                    ? dlg.ShowDialog(main)
                    : dlg.ShowDialog();

                if (result == DialogResult.OK)
                    AboutForm.OpenExternalUrl(DownloadUrl);
            }

            if (main is not null && main.InvokeRequired)
                main.BeginInvoke((Action)OpenDialog);
            else
                OpenDialog();
        }
    }
}