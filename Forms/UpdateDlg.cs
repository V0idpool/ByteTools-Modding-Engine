#nullable enable

using System.Windows.Forms;

namespace ByteTools_Modding_Engine
{
    public partial class UpdateDlg : Form
    {
        public UpdateDlg(string currentVersion, string latestVersion, string releaseNotes)
        {
            InitializeComponent();
            bdgVersion.Text = $"v{latestVersion}";
            txtNotes.Text = string.IsNullOrWhiteSpace(releaseNotes)
                ? "Performance improvements and bug fixes."
                : releaseNotes;

            btnDownload.Click += (_, _) =>
            {
                DialogResult = DialogResult.OK;
                Close();
            };

            btnLater.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
        }
    }
}