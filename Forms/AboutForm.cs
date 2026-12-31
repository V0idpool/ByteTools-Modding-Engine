#nullable enable

using ByteTools_Modding_Engine.Helpers;
using ByteTools_Modding_Engine.UI;
using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace ByteTools_Modding_Engine
{
    public partial class AboutForm : Form
    {
        public const string DonateUrl = "https://buymeacoffee.com/bytetoolsmodengine";
        public const string SourceCodeUrl = "https://github.com/V0idpool/ByteTools-Modding-Engine";
        public const string DocsUrl = "https://v0idpool.github.io/ByteTools-Modding-Engine/";

        public AboutForm()
        {
            InitializeComponent();
            BTPalette.ApplyDarkScrollbars(this, recursive: true);

            string ver = Updates.CurrentVersion is not null
                ? $"v{Updates.CurrentVersion.Major}.{Updates.CurrentVersion.Minor}.{Updates.CurrentVersion.Build}"
                : "v2.2.0";

            frameAbout.StatusBadge = ver;
            txtAboutInfo.Text =
     "Making mods and basic stat editing stays fast and simple (attach, scan, verify, freeze, save), with reverse-engineering tools built in for games:\r\n\r\n" +
     "- Easy Finder: Multi-type scanning, custom formulas (scaled, Big-Endian, linear, XOR), uncapped disk snapshots, HUD mirror filtering, and Smart Bisect.\r\n" +
     "- Overlay & Hotkeys: Borderless overlay mode with an opacity bar plus customizable global hotkeys for scanning and stats.\r\n" +
     "- Dissector & UE Tree: Raw struct spy, 2nd-struct compare, C++/C# struct export, and a native C# UE4/UE5 object browser with bitfield editing.\r\n" +
     "- Code Lab: Live x86/x64 writes/accesses tracking (Iced), 1-click NOP and override caves, native .CT Auto Assembler scripts, and optional opt-in VEH debugging.\r\n" +
     "- Pointers, AOB & Dumper: Multi-restart .btptr pointermaps, root anchor caves, AOB scanning, PE/string dumps, and external UE SDK (.h) + .usmap dumping.\r\n" +
      "- Cheat Table: Safe watchdog freezing, undo/restore write history, Auto Persist, and shareable .btt + Cheat Engine .CT import/export.\r\n\r\n" +
     "SINGLE-PLAYER ONLY:\r\n" +
     "Do not attach ByteTools to online multiplayer games or leave it running while anti-cheat is active. Always close it completely before playing online.";
        }

        public static void OpenExternalUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not open link:\n{url}\n\n{ex.Message}", "ByteTools", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnDonate_Click(object? sender, EventArgs e)
        {
            OpenExternalUrl(DonateUrl);
        }

        private void btnSourceCode_Click(object? sender, EventArgs e)
        {
            OpenExternalUrl(SourceCodeUrl);
        }

        private void btnClose_Click(object? sender, EventArgs e)
        {
            Close();
        }

        private void btnDocs_Click(object sender, EventArgs e)
        {
            OpenExternalUrl(DocsUrl);
        }
    }
}