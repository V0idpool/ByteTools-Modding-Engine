#pragma warning disable WFO1000
#nullable enable

using System.Drawing;
using System.Windows.Forms;
using ByteTools_Modding_Engine.UI;

namespace ByteTools_Modding_Engine
{
    partial class UpdateDlg
    {
        private System.ComponentModel.IContainer? components = null;
        private BTWindowFrame frameDlg = null!;
        private BTPanel pnlInfo = null!;
        private BTBadge bdgVersion = null!;
        private Label lblHeader = null!;
        private BTNotesView txtNotes = null!;
        private BTButton btnDownload = null!;
        private BTButton btnLater = null!;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(UpdateDlg));
            frameDlg = new BTWindowFrame();
            btnLater = new BTButton();
            btnDownload = new BTButton();
            pnlInfo = new BTPanel();
            txtNotes = new BTNotesView();
            bdgVersion = new BTBadge();
            lblHeader = new Label();
            frameDlg.SuspendLayout();
            pnlInfo.SuspendLayout();
            SuspendLayout();
            // 
            // frameDlg
            // 
            frameDlg.AllowMaximize = false;
            frameDlg.AppIcon = Properties.Resources.btlogo1;
            frameDlg.AppIconSize = 30;
            frameDlg.AppTitle = "ByteTools UPDATE";
            frameDlg.BackColor = Color.FromArgb(9, 9, 12);
            frameDlg.Controls.Add(btnLater);
            frameDlg.Controls.Add(btnDownload);
            frameDlg.Controls.Add(pnlInfo);
            frameDlg.Dock = DockStyle.Fill;
            frameDlg.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            frameDlg.ForeColor = Color.FromArgb(238, 238, 242);
            frameDlg.Location = new Point(0, 0);
            frameDlg.Name = "frameDlg";
            frameDlg.Padding = new Padding(1, 45, 1, 1);
            frameDlg.Size = new Size(480, 320);
            frameDlg.StatusBadge = "NEW RELEASE";
            frameDlg.StatusColor = Color.FromArgb(224, 52, 68);
            frameDlg.TabIndex = 0;
            // 
            // btnLater
            // 
            btnLater.BackColor = Color.Transparent;
            btnLater.ChamferSize = 6;
            btnLater.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnLater.Location = new Point(196, 272);
            btnLater.Name = "btnLater";
            btnLater.Size = new Size(112, 34);
            btnLater.TabIndex = 0;
            btnLater.Text = "LATER";
            btnLater.Tone = BTButtonTone.Ghost;
            // 
            // btnDownload
            // 
            btnDownload.BackColor = Color.Transparent;
            btnDownload.ChamferSize = 6;
            btnDownload.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDownload.Location = new Point(316, 272);
            btnDownload.Name = "btnDownload";
            btnDownload.Size = new Size(150, 34);
            btnDownload.TabIndex = 1;
            btnDownload.Text = "DOWNLOAD";
            btnDownload.Tone = BTButtonTone.Primary;
            // 
            // pnlInfo
            // 
            pnlInfo.BackColor = Color.Transparent;
            pnlInfo.ChamferSize = 8;
            pnlInfo.Controls.Add(txtNotes);
            pnlInfo.Controls.Add(bdgVersion);
            pnlInfo.Controls.Add(lblHeader);
            pnlInfo.Font = new Font("Segoe UI", 9F);
            pnlInfo.ForeColor = Color.FromArgb(238, 238, 242);
            pnlInfo.HeaderMeta = "CHANGELOG";
            pnlInfo.HeaderTitle = "UPDATE AVAILABLE";
            pnlInfo.Location = new Point(14, 56);
            pnlInfo.Name = "pnlInfo";
            pnlInfo.Padding = new Padding(12, 38, 12, 12);
            pnlInfo.ShowHeader = true;
            pnlInfo.Size = new Size(452, 204);
            pnlInfo.TabIndex = 2;
            // 
            // txtNotes
            // 
            txtNotes.BackColor = Color.FromArgb(11, 11, 15);
            txtNotes.Font = new Font("Consolas", 8.75F);
            txtNotes.ForeColor = Color.FromArgb(164, 166, 178);
            txtNotes.Location = new Point(12, 68);
            txtNotes.Name = "txtNotes";
            txtNotes.Size = new Size(428, 124);
            txtNotes.TabIndex = 0;
            // 
            // bdgVersion
            // 
            bdgVersion.BackColor = Color.Transparent;
            bdgVersion.Font = new Font("Consolas", 8F, FontStyle.Bold);
            bdgVersion.Location = new Point(286, 37);
            bdgVersion.Name = "bdgVersion";
            bdgVersion.Size = new Size(154, 24);
            bdgVersion.TabIndex = 1;
            bdgVersion.Text = "V2.0";
            bdgVersion.Tone = BTBadgeTone.Emerald;
            // 
            // lblHeader
            // 
            lblHeader.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            lblHeader.ForeColor = Color.FromArgb(238, 238, 242);
            lblHeader.Location = new Point(12, 38);
            lblHeader.Name = "lblHeader";
            lblHeader.Size = new Size(265, 22);
            lblHeader.TabIndex = 2;
            lblHeader.Text = "A newer version of ByteTools is ready.";
            // 
            // UpdateDlg
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(9, 9, 12);
            ClientSize = new Size(480, 320);
            Controls.Add(frameDlg);
            FormBorderStyle = FormBorderStyle.None;
            Icon = (Icon)resources.GetObject("$this.Icon");
            Name = "UpdateDlg";
            StartPosition = FormStartPosition.CenterParent;
            Text = "ByteTools Update";
            frameDlg.ResumeLayout(false);
            pnlInfo.ResumeLayout(false);
            ResumeLayout(false);
        }
    }
}