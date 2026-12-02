#pragma warning disable WFO1000
#nullable enable

using System.Drawing;
using System.Windows.Forms;
using ByteTools_Modding_Engine.UI;

namespace ByteTools_Modding_Engine
{
    partial class AboutForm
    {
        private System.ComponentModel.IContainer? components = null;
        private BTWindowFrame frameAbout = null!;
        private BTPanel pnlBrand = null!;
        private PictureBox picLogo = null!;
        private Label lblTitle = null!;
        private Label lblStudio = null!;
        private Label lblTagline = null!;
        private BTPanel pnlDetails = null!;
        private BTPanel pnlSupport = null!;
        private BTButton btnDonate = null!;
        private BTButton btnPatreon = null!;
        private BTButton btnSourceCode = null!;
        private BTButton btnClose = null!;
        private BTNotesView txtAboutInfo;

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
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(AboutForm));
            frameAbout = new BTWindowFrame();
            pnlSupport = new BTPanel();
            btnDocs = new BTButton();
            btnClose = new BTButton();
            btnSourceCode = new BTButton();
            btnDonate = new BTButton();
            pnlDetails = new BTPanel();
            txtAboutInfo = new BTNotesView();
            pnlBrand = new BTPanel();
            lblTagline = new Label();
            lblStudio = new Label();
            lblTitle = new Label();
            picLogo = new PictureBox();
            frameAbout.SuspendLayout();
            pnlSupport.SuspendLayout();
            pnlDetails.SuspendLayout();
            pnlBrand.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)picLogo).BeginInit();
            SuspendLayout();
            // 
            // frameAbout
            // 
            frameAbout.AllowMaximize = false;
            frameAbout.AppIcon = Properties.Resources.btlogo1;
            frameAbout.AppIconSize = 28;
            frameAbout.AppTitle = "ABOUT BYTETOOLS";
            frameAbout.BackColor = Color.FromArgb(9, 9, 12);
            frameAbout.Controls.Add(pnlSupport);
            frameAbout.Controls.Add(pnlDetails);
            frameAbout.Controls.Add(pnlBrand);
            frameAbout.Dock = DockStyle.Fill;
            frameAbout.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            frameAbout.ForeColor = Color.FromArgb(238, 238, 242);
            frameAbout.Location = new Point(0, 0);
            frameAbout.Name = "frameAbout";
            frameAbout.Padding = new Padding(1, 45, 1, 1);
            frameAbout.Size = new Size(560, 517);
            frameAbout.StatusBadge = "V2.2.0";
            frameAbout.StatusColor = Color.FromArgb(52, 204, 126);
            frameAbout.TabIndex = 0;
            // 
            // pnlSupport
            // 
            pnlSupport.BackColor = Color.Transparent;
            pnlSupport.ChamferSize = 8;
            pnlSupport.Controls.Add(btnDocs);
            pnlSupport.Controls.Add(btnClose);
            pnlSupport.Controls.Add(btnSourceCode);
            pnlSupport.Controls.Add(btnDonate);
            pnlSupport.Font = new Font("Segoe UI", 9F);
            pnlSupport.ForeColor = Color.FromArgb(238, 238, 242);
            pnlSupport.HeaderMeta = "";
            pnlSupport.HeaderTitle = "SUPPORT DEVELOPMENT";
            pnlSupport.Location = new Point(14, 390);
            pnlSupport.Name = "pnlSupport";
            pnlSupport.Padding = new Padding(12, 38, 12, 12);
            pnlSupport.ShowHeader = true;
            pnlSupport.Size = new Size(532, 92);
            pnlSupport.TabIndex = 2;
            // 
            // btnDocs
            // 
            btnDocs.BackColor = Color.Transparent;
            btnDocs.ChamferSize = 6;
            btnDocs.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDocs.Icon = BTIcon.Pin;
            btnDocs.Location = new Point(298, 43);
            btnDocs.Name = "btnDocs";
            btnDocs.Size = new Size(110, 34);
            btnDocs.TabIndex = 4;
            btnDocs.Text = "DOCS";
            btnDocs.Tone = BTButtonTone.Secondary;
            btnDocs.Click += btnDocs_Click;
            // 
            // btnClose
            // 
            btnClose.BackColor = Color.Transparent;
            btnClose.ChamferSize = 6;
            btnClose.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnClose.Location = new Point(414, 44);
            btnClose.Name = "btnClose";
            btnClose.Size = new Size(106, 34);
            btnClose.TabIndex = 3;
            btnClose.Text = "CLOSE";
            btnClose.Tone = BTButtonTone.Ghost;
            btnClose.Click += btnClose_Click;
            // 
            // btnSourceCode
            // 
            btnSourceCode.BackColor = Color.Transparent;
            btnSourceCode.ChamferSize = 6;
            btnSourceCode.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnSourceCode.Icon = BTIcon.Code;
            btnSourceCode.Location = new Point(155, 44);
            btnSourceCode.Name = "btnSourceCode";
            btnSourceCode.Size = new Size(137, 34);
            btnSourceCode.TabIndex = 2;
            btnSourceCode.Text = "SOURCE CODE";
            btnSourceCode.Tone = BTButtonTone.Secondary;
            btnSourceCode.Click += btnSourceCode_Click;
            // 
            // btnDonate
            // 
            btnDonate.BackColor = Color.Transparent;
            btnDonate.ChamferSize = 6;
            btnDonate.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDonate.Icon = BTIcon.Heart;
            btnDonate.Location = new Point(12, 44);
            btnDonate.Name = "btnDonate";
            btnDonate.Size = new Size(137, 34);
            btnDonate.TabIndex = 0;
            btnDonate.Text = "DONATE";
            btnDonate.Tone = BTButtonTone.Primary;
            btnDonate.Click += btnDonate_Click;
            // 
            // pnlDetails
            // 
            pnlDetails.BackColor = Color.Transparent;
            pnlDetails.ChamferSize = 8;
            pnlDetails.Controls.Add(txtAboutInfo);
            pnlDetails.Font = new Font("Segoe UI", 9F);
            pnlDetails.ForeColor = Color.FromArgb(238, 238, 242);
            pnlDetails.HeaderMeta = "SINGLE-PLAYER ONLY  |  GPLv3";
            pnlDetails.HeaderTitle = "ABOUT BYTETOOLS";
            pnlDetails.Location = new Point(14, 206);
            pnlDetails.Name = "pnlDetails";
            pnlDetails.Padding = new Padding(12, 38, 12, 12);
            pnlDetails.ShowHeader = true;
            pnlDetails.Size = new Size(532, 176);
            pnlDetails.TabIndex = 1;
            // 
            // txtAboutInfo
            // 
            txtAboutInfo.BackColor = Color.FromArgb(11, 11, 15);
            txtAboutInfo.Font = new Font("Segoe UI", 8.75F);
            txtAboutInfo.ForeColor = Color.FromArgb(240, 241, 246);
            txtAboutInfo.Location = new Point(12, 41);
            txtAboutInfo.Name = "txtAboutInfo";
            txtAboutInfo.Size = new Size(508, 120);
            txtAboutInfo.TabIndex = 0;
            // 
            // pnlBrand
            // 
            pnlBrand.BackColor = Color.Transparent;
            pnlBrand.ChamferSize = 8;
            pnlBrand.Controls.Add(lblTagline);
            pnlBrand.Controls.Add(lblStudio);
            pnlBrand.Controls.Add(lblTitle);
            pnlBrand.Controls.Add(picLogo);
            pnlBrand.Font = new Font("Segoe UI", 9F);
            pnlBrand.ForeColor = Color.FromArgb(238, 238, 242);
            pnlBrand.HeaderMeta = "";
            pnlBrand.HeaderTitle = "";
            pnlBrand.Location = new Point(14, 56);
            pnlBrand.Name = "pnlBrand";
            pnlBrand.Padding = new Padding(12);
            pnlBrand.ShowHeader = false;
            pnlBrand.Size = new Size(532, 144);
            pnlBrand.TabIndex = 0;
            // 
            // lblTagline
            // 
            lblTagline.Font = new Font("Segoe UI", 8.5F);
            lblTagline.ForeColor = Color.FromArgb(168, 172, 186);
            lblTagline.Location = new Point(96, 66);
            lblTagline.Name = "lblTagline";
            lblTagline.Size = new Size(422, 59);
            lblTagline.TabIndex = 4;
            lblTagline.Text = resources.GetString("lblTagline.Text");
            // 
            // lblStudio
            // 
            lblStudio.Font = new Font("Consolas", 8.25F, FontStyle.Bold);
            lblStudio.ForeColor = Color.FromArgb(228, 56, 72);
            lblStudio.Location = new Point(96, 44);
            lblStudio.Name = "lblStudio";
            lblStudio.Size = new Size(422, 18);
            lblStudio.TabIndex = 3;
            lblStudio.Text = "GAME MODDING TOOL";
            lblStudio.UseMnemonic = false;
            // 
            // lblTitle
            // 
            lblTitle.Font = new Font("Segoe UI", 13.5F, FontStyle.Bold);
            lblTitle.ForeColor = Color.FromArgb(240, 241, 246);
            lblTitle.Location = new Point(94, 14);
            lblTitle.Name = "lblTitle";
            lblTitle.Size = new Size(314, 28);
            lblTitle.TabIndex = 1;
            lblTitle.Text = "ByteTools Modding Engine";
            // 
            // picLogo
            // 
            picLogo.BackColor = Color.Transparent;
            picLogo.Image = Properties.Resources.btlogo1;
            picLogo.Location = new Point(8, 16);
            picLogo.Name = "picLogo";
            picLogo.Size = new Size(80, 80);
            picLogo.SizeMode = PictureBoxSizeMode.Zoom;
            picLogo.TabIndex = 0;
            picLogo.TabStop = false;
            // 
            // AboutForm
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(9, 9, 12);
            ClientSize = new Size(560, 517);
            Controls.Add(frameAbout);
            FormBorderStyle = FormBorderStyle.None;
            Icon = (Icon)resources.GetObject("$this.Icon");
            Name = "AboutForm";
            StartPosition = FormStartPosition.CenterParent;
            Text = "About ByteTools";
            frameAbout.ResumeLayout(false);
            pnlSupport.ResumeLayout(false);
            pnlDetails.ResumeLayout(false);
            pnlBrand.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)picLogo).EndInit();
            ResumeLayout(false);
        }

        private BTButton btnDocs;
    }
}