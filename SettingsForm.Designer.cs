namespace FileInfoViewer
{
	partial class SettingsForm
	{
		/// <summary>
		/// Required designer variable.
		/// </summary>
		private System.ComponentModel.IContainer components = null;

		/// <summary>
		/// Clean up any resources being used.
		/// </summary>
		/// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
		protected override void Dispose(bool disposing)
		{
			if (disposing && (components != null))
			{
				components.Dispose();
			}
			base.Dispose(disposing);
		}

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(SettingsForm));
            grpFileDate = new GroupBox();
            cboTimeZone = new ComboBox();
            label1 = new Label();
            chkShowSeconds = new CheckBox();
            grpShow = new GroupBox();
            lblHashHint = new Label();
            lblHashMb = new Label();
            numHashMaxSizeMb = new NumericUpDown();
            lblHashSkip = new Label();
            cboFileHashes = new ComboBox();
            lblFileHashes = new Label();
            chkMarkOfTheWeb = new CheckBox();
            chkFileAttributes = new CheckBox();
            chkOwner = new CheckBox();
            cboTextualData = new ComboBox();
            label3 = new Label();
            cboShowCopyButton = new ComboBox();
            label2 = new Label();
            grpLayout = new GroupBox();
            optCustContWidthPerc = new RadioButton();
            optCustContWidthPx = new RadioButton();
            txtCustomContentWidth = new TextBox();
            cboContentWidth = new ComboBox();
            label4 = new Label();
            cboReportStyle = new ComboBox();
            label6 = new Label();
            groupBox1 = new GroupBox();
            chkWebLinksClickable = new CheckBox();
            groupBox2 = new GroupBox();
            cboStyle = new ComboBox();
            label5 = new Label();
            grpWarnings = new GroupBox();
            chkWarnWrongExtension = new CheckBox();
            grpUpdates = new GroupBox();
            chkCheckForUpdates = new CheckBox();
            grpFileDate.SuspendLayout();
            grpShow.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numHashMaxSizeMb).BeginInit();
            grpLayout.SuspendLayout();
            groupBox1.SuspendLayout();
            groupBox2.SuspendLayout();
            grpWarnings.SuspendLayout();
            grpUpdates.SuspendLayout();
            SuspendLayout();
            // 
            // grpFileDate
            // 
            grpFileDate.Controls.Add(cboTimeZone);
            grpFileDate.Controls.Add(label1);
            grpFileDate.Controls.Add(chkShowSeconds);
            grpFileDate.Location = new Point(12, 97);
            grpFileDate.Name = "grpFileDate";
            grpFileDate.Size = new Size(360, 101);
            grpFileDate.TabIndex = 1;
            grpFileDate.TabStop = false;
            grpFileDate.Text = "File date";
            // 
            // cboTimeZone
            // 
            cboTimeZone.DropDownStyle = ComboBoxStyle.DropDownList;
            cboTimeZone.FormattingEnabled = true;
            cboTimeZone.Items.AddRange(new object[] { "Local", "UTC", "Both" });
            cboTimeZone.Location = new Point(108, 26);
            cboTimeZone.Name = "cboTimeZone";
            cboTimeZone.Size = new Size(200, 23);
            cboTimeZone.TabIndex = 0;
            cboTimeZone.SelectedIndexChanged += cboTimeZone_SelectedIndexChanged;
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(20, 29);
            label1.Name = "label1";
            label1.Size = new Size(62, 15);
            label1.TabIndex = 1;
            label1.Text = "Time zone";
            // 
            // chkShowSeconds
            // 
            chkShowSeconds.AutoSize = true;
            chkShowSeconds.Location = new Point(108, 69);
            chkShowSeconds.Name = "chkShowSeconds";
            chkShowSeconds.Size = new Size(102, 19);
            chkShowSeconds.TabIndex = 1;
            chkShowSeconds.Text = "Show seconds";
            chkShowSeconds.UseVisualStyleBackColor = true;
            chkShowSeconds.CheckedChanged += chkShowSeconds_CheckedChanged;
            // 
            // grpShow
            // 
            grpShow.Controls.Add(lblHashHint);
            grpShow.Controls.Add(lblHashMb);
            grpShow.Controls.Add(numHashMaxSizeMb);
            grpShow.Controls.Add(lblHashSkip);
            grpShow.Controls.Add(lblFileHashes);
            grpShow.Controls.Add(cboFileHashes);
            grpShow.Controls.Add(chkMarkOfTheWeb);
            grpShow.Controls.Add(chkFileAttributes);
            grpShow.Controls.Add(chkOwner);
            grpShow.Controls.Add(cboTextualData);
            grpShow.Controls.Add(label3);
            grpShow.Controls.Add(cboShowCopyButton);
            grpShow.Controls.Add(label2);
            grpShow.Location = new Point(12, 213);
            grpShow.Name = "grpShow";
            grpShow.Size = new Size(360, 262);
            grpShow.TabIndex = 2;
            grpShow.TabStop = false;
            grpShow.Text = "Show";
            // 
            // lblHashHint
            // 
            lblHashHint.AutoSize = true;
            lblHashHint.Location = new Point(126, 193);
            lblHashHint.Name = "lblHashHint";
            lblHashHint.Size = new Size(114, 15);
            lblHashHint.TabIndex = 11;
            lblHashHint.Text = "(0 = hash every file)";
            // 
            // lblHashMb
            // 
            lblHashMb.AutoSize = true;
            lblHashMb.Location = new Point(270, 169);
            lblHashMb.Name = "lblHashMb";
            lblHashMb.Size = new Size(25, 15);
            lblHashMb.TabIndex = 10;
            lblHashMb.Text = "MB";
            // 
            // numHashMaxSizeMb
            // 
            numHashMaxSizeMb.Location = new Point(196, 166);
            numHashMaxSizeMb.Maximum = new decimal(new int[] { 1000000, 0, 0, 0 });
            numHashMaxSizeMb.Name = "numHashMaxSizeMb";
            numHashMaxSizeMb.Size = new Size(70, 23);
            numHashMaxSizeMb.TabIndex = 5;
            numHashMaxSizeMb.TextAlign = HorizontalAlignment.Right;
            numHashMaxSizeMb.Value = new decimal(new int[] { 500, 0, 0, 0 });
            numHashMaxSizeMb.ValueChanged += numHashMaxSizeMb_ValueChanged;
            // 
            // lblHashSkip
            // 
            lblHashSkip.AutoSize = true;
            lblHashSkip.Location = new Point(126, 169);
            lblHashSkip.Name = "lblHashSkip";
            lblHashSkip.Size = new Size(66, 15);
            lblHashSkip.TabIndex = 9;
            lblHashSkip.Text = "Skip above";
            // 
            // chkShowFileHashes
            // 
            cboFileHashes.DropDownStyle = ComboBoxStyle.DropDownList;
            cboFileHashes.FormattingEnabled = true;
            cboFileHashes.Items.AddRange(new object[] { "No", "Yes", "Only on executables" });
            cboFileHashes.Location = new Point(108, 137);
            cboFileHashes.Name = "cboFileHashes";
            cboFileHashes.Size = new Size(200, 23);
            cboFileHashes.TabIndex = 4;
            cboFileHashes.SelectedIndexChanged += cboFileHashes_SelectedIndexChanged;
            //
            // lblFileHashes
            //
            lblFileHashes.AutoSize = true;
            lblFileHashes.Location = new Point(20, 140);
            lblFileHashes.Name = "lblFileHashes";
            lblFileHashes.Size = new Size(66, 15);
            lblFileHashes.TabIndex = 12;
            lblFileHashes.Text = "File hashes";
            // 
            // chkMarkOfTheWeb
            // 
            chkMarkOfTheWeb.AutoSize = true;
            chkMarkOfTheWeb.Checked = true;
            chkMarkOfTheWeb.CheckState = CheckState.Checked;
            chkMarkOfTheWeb.Location = new Point(108, 115);
            chkMarkOfTheWeb.Name = "chkMarkOfTheWeb";
            chkMarkOfTheWeb.Size = new Size(114, 19);
            chkMarkOfTheWeb.TabIndex = 3;
            chkMarkOfTheWeb.Text = "Mark of the Web";
            chkMarkOfTheWeb.UseVisualStyleBackColor = true;
            chkMarkOfTheWeb.CheckedChanged += chkMarkOfTheWeb_CheckedChanged;
            // 
            // chkFileAttributes
            // 
            chkFileAttributes.AutoSize = true;
            chkFileAttributes.Location = new Point(108, 90);
            chkFileAttributes.Name = "chkFileAttributes";
            chkFileAttributes.Size = new Size(99, 19);
            chkFileAttributes.TabIndex = 2;
            chkFileAttributes.Text = "File attributes";
            chkFileAttributes.UseVisualStyleBackColor = true;
            chkFileAttributes.CheckedChanged += chkFileAttributes_CheckedChanged;
            // 
            // chkOwner
            // 
            chkOwner.AutoSize = true;
            chkOwner.Location = new Point(108, 65);
            chkOwner.Name = "chkOwner";
            chkOwner.Size = new Size(61, 19);
            chkOwner.TabIndex = 1;
            chkOwner.Text = "Owner";
            chkOwner.UseVisualStyleBackColor = true;
            chkOwner.CheckedChanged += chkOwner_CheckedChanged;
            // 
            // cboTextualData
            // 
            cboTextualData.DropDownStyle = ComboBoxStyle.DropDownList;
            cboTextualData.FormattingEnabled = true;
            cboTextualData.Items.AddRange(new object[] { "None", "Formatted", "Raw data", "Both formatted and raw data" });
            cboTextualData.Location = new Point(108, 225);
            cboTextualData.Name = "cboTextualData";
            cboTextualData.Size = new Size(200, 23);
            cboTextualData.TabIndex = 6;
            cboTextualData.SelectedIndexChanged += cboTextualData_SelectedIndexChanged;
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Location = new Point(20, 228);
            label3.Name = "label3";
            label3.Size = new Size(71, 15);
            label3.TabIndex = 1;
            label3.Text = "Textual data";
            // 
            // cboShowCopyButton
            // 
            cboShowCopyButton.DropDownStyle = ComboBoxStyle.DropDownList;
            cboShowCopyButton.FormattingEnabled = true;
            cboShowCopyButton.Items.AddRange(new object[] { "No", "Yes", "Yes on hover over" });
            cboShowCopyButton.Location = new Point(128, 26);
            cboShowCopyButton.Name = "cboShowCopyButton";
            cboShowCopyButton.Size = new Size(180, 23);
            cboShowCopyButton.TabIndex = 0;
            cboShowCopyButton.SelectedIndexChanged += cboShowCopyButton_SelectedIndexChanged;
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(20, 29);
            label2.Name = "label2";
            label2.Size = new Size(74, 15);
            label2.TabIndex = 1;
            label2.Text = "Copy/open button";
            // 
            // grpLayout
            // 
            grpLayout.Controls.Add(cboReportStyle);
            grpLayout.Controls.Add(label6);
            grpLayout.Controls.Add(optCustContWidthPerc);
            grpLayout.Controls.Add(optCustContWidthPx);
            grpLayout.Controls.Add(txtCustomContentWidth);
            grpLayout.Controls.Add(cboContentWidth);
            grpLayout.Controls.Add(label4);
            grpLayout.Location = new Point(14, 556);
            grpLayout.Name = "grpLayout";
            grpLayout.Size = new Size(360, 152);
            grpLayout.TabIndex = 4;
            grpLayout.TabStop = false;
            grpLayout.Text = "Layout";
            // 
            // cboReportStyle
            // 
            cboReportStyle.DropDownStyle = ComboBoxStyle.DropDownList;
            cboReportStyle.FormattingEnabled = true;
            cboReportStyle.Items.AddRange(new object[] { "Light", "Dark", "System" });
            cboReportStyle.Location = new Point(106, 117);
            cboReportStyle.Name = "cboReportStyle";
            cboReportStyle.Size = new Size(202, 23);
            cboReportStyle.TabIndex = 5;
            cboReportStyle.SelectedIndexChanged += cboReportStyle_SelectedIndexChanged;
            // 
            // label6
            // 
            label6.AutoSize = true;
            label6.Location = new Point(20, 120);
            label6.Name = "label6";
            label6.Size = new Size(70, 15);
            label6.TabIndex = 4;
            label6.Text = "Report style";
            // 
            // optCustContWidthPerc
            // 
            optCustContWidthPerc.AutoSize = true;
            optCustContWidthPerc.Location = new Point(188, 86);
            optCustContWidthPerc.Name = "optCustContWidthPerc";
            optCustContWidthPerc.Size = new Size(65, 19);
            optCustContWidthPerc.TabIndex = 3;
            optCustContWidthPerc.Text = "Percent";
            optCustContWidthPerc.UseVisualStyleBackColor = true;
            optCustContWidthPerc.Visible = false;
            optCustContWidthPerc.CheckedChanged += optCustContWidthUnit_CheckedChanged;
            // 
            // optCustContWidthPx
            // 
            optCustContWidthPx.AutoSize = true;
            optCustContWidthPx.Checked = true;
            optCustContWidthPx.Location = new Point(111, 86);
            optCustContWidthPx.Name = "optCustContWidthPx";
            optCustContWidthPx.Size = new Size(54, 19);
            optCustContWidthPx.TabIndex = 3;
            optCustContWidthPx.TabStop = true;
            optCustContWidthPx.Text = "Pixels";
            optCustContWidthPx.UseVisualStyleBackColor = true;
            optCustContWidthPx.Visible = false;
            optCustContWidthPx.CheckedChanged += optCustContWidthUnit_CheckedChanged;
            // 
            // txtCustomContentWidth
            // 
            txtCustomContentWidth.Location = new Point(106, 57);
            txtCustomContentWidth.Name = "txtCustomContentWidth";
            txtCustomContentWidth.Size = new Size(202, 23);
            txtCustomContentWidth.TabIndex = 2;
            txtCustomContentWidth.Visible = false;
            txtCustomContentWidth.TextChanged += txtCustomContentWidth_TextChanged;
            // 
            // cboContentWidth
            // 
            cboContentWidth.DropDownStyle = ComboBoxStyle.DropDownList;
            cboContentWidth.FormattingEnabled = true;
            cboContentWidth.Items.AddRange(new object[] { "Narrow (800px)", "Normal (1100px)", "Wide (1400px)", "Very wide (1800px)", "Full width", "Custom" });
            cboContentWidth.Location = new Point(106, 19);
            cboContentWidth.Name = "cboContentWidth";
            cboContentWidth.Size = new Size(202, 23);
            cboContentWidth.TabIndex = 0;
            cboContentWidth.SelectedIndexChanged += cboContentWidth_SelectedIndexChanged;
            // 
            // label4
            // 
            label4.AutoSize = true;
            label4.Location = new Point(20, 22);
            label4.Name = "label4";
            label4.Size = new Size(85, 15);
            label4.TabIndex = 1;
            label4.Text = "Content width";
            // 
            // groupBox1
            // 
            groupBox1.Controls.Add(chkWebLinksClickable);
            groupBox1.Location = new Point(14, 490);
            groupBox1.Name = "groupBox1";
            groupBox1.Size = new Size(362, 54);
            groupBox1.TabIndex = 3;
            groupBox1.TabStop = false;
            groupBox1.Text = "Web links";
            // 
            // chkWebLinksClickable
            // 
            chkWebLinksClickable.AutoSize = true;
            chkWebLinksClickable.Checked = true;
            chkWebLinksClickable.CheckState = CheckState.Checked;
            chkWebLinksClickable.Location = new Point(110, 22);
            chkWebLinksClickable.Name = "chkWebLinksClickable";
            chkWebLinksClickable.Size = new Size(74, 19);
            chkWebLinksClickable.TabIndex = 0;
            chkWebLinksClickable.Text = "Clickable";
            chkWebLinksClickable.UseVisualStyleBackColor = true;
            chkWebLinksClickable.CheckedChanged += chkWebLinksClickable_CheckedChanged;
            // 
            // groupBox2
            // 
            groupBox2.Controls.Add(cboStyle);
            groupBox2.Controls.Add(label5);
            groupBox2.Location = new Point(12, 5);
            groupBox2.Name = "groupBox2";
            groupBox2.Size = new Size(359, 88);
            groupBox2.TabIndex = 0;
            groupBox2.TabStop = false;
            groupBox2.Text = "Appearance";
            // 
            // cboStyle
            // 
            cboStyle.DropDownStyle = ComboBoxStyle.DropDownList;
            cboStyle.FormattingEnabled = true;
            cboStyle.Items.AddRange(new object[] { "Light", "Dark", "System" });
            cboStyle.Location = new Point(108, 25);
            cboStyle.Name = "cboStyle";
            cboStyle.Size = new Size(200, 23);
            cboStyle.TabIndex = 0;
            cboStyle.SelectedIndexChanged += cboStyle_SelectedIndexChanged;
            // 
            // label5
            // 
            label5.AutoSize = true;
            label5.Location = new Point(12, 28);
            label5.Name = "label5";
            label5.Size = new Size(32, 15);
            label5.TabIndex = 0;
            label5.Text = "Style";
            // 
            // grpWarnings
            // 
            grpWarnings.Controls.Add(chkWarnWrongExtension);
            grpWarnings.Location = new Point(14, 720);
            grpWarnings.Name = "grpWarnings";
            grpWarnings.Size = new Size(360, 54);
            grpWarnings.TabIndex = 5;
            grpWarnings.TabStop = false;
            grpWarnings.Text = "Warnings";
            // 
            // chkWarnWrongExtension
            // 
            chkWarnWrongExtension.AutoSize = true;
            chkWarnWrongExtension.Checked = true;
            chkWarnWrongExtension.CheckState = CheckState.Checked;
            chkWarnWrongExtension.Location = new Point(110, 22);
            chkWarnWrongExtension.Name = "chkWarnWrongExtension";
            chkWarnWrongExtension.Size = new Size(136, 19);
            chkWarnWrongExtension.TabIndex = 0;
            chkWarnWrongExtension.Text = "Wrong file extension";
            chkWarnWrongExtension.UseVisualStyleBackColor = true;
            chkWarnWrongExtension.CheckedChanged += chkWarnWrongExtension_CheckedChanged;
            // 
            // grpUpdates
            // 
            grpUpdates.Controls.Add(chkCheckForUpdates);
            grpUpdates.Location = new Point(14, 786);
            grpUpdates.Name = "grpUpdates";
            grpUpdates.Size = new Size(360, 54);
            grpUpdates.TabIndex = 0;
            grpUpdates.TabStop = false;
            grpUpdates.Text = "Updates";
            // 
            // chkCheckForUpdates
            // 
            chkCheckForUpdates.AutoSize = true;
            chkCheckForUpdates.Checked = true;
            chkCheckForUpdates.CheckState = CheckState.Checked;
            chkCheckForUpdates.Location = new Point(110, 22);
            chkCheckForUpdates.Name = "chkCheckForUpdates";
            chkCheckForUpdates.Size = new Size(181, 19);
            chkCheckForUpdates.TabIndex = 0;
            chkCheckForUpdates.Text = "Check for updates on startup";
            chkCheckForUpdates.UseVisualStyleBackColor = true;
            chkCheckForUpdates.CheckedChanged += chkCheckForUpdates_CheckedChanged;
            // 
            // SettingsForm
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(388, 852);
            Controls.Add(grpUpdates);
            Controls.Add(grpWarnings);
            Controls.Add(groupBox2);
            Controls.Add(groupBox1);
            Controls.Add(grpLayout);
            Controls.Add(grpShow);
            Controls.Add(grpFileDate);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Icon = (Icon)resources.GetObject("$this.Icon");
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "SettingsForm";
            StartPosition = FormStartPosition.CenterParent;
            Text = "Settings";
            grpFileDate.ResumeLayout(false);
            grpFileDate.PerformLayout();
            grpShow.ResumeLayout(false);
            grpShow.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numHashMaxSizeMb).EndInit();
            grpLayout.ResumeLayout(false);
            grpLayout.PerformLayout();
            groupBox1.ResumeLayout(false);
            groupBox1.PerformLayout();
            groupBox2.ResumeLayout(false);
            groupBox2.PerformLayout();
            grpWarnings.ResumeLayout(false);
            grpWarnings.PerformLayout();
            grpUpdates.ResumeLayout(false);
            grpUpdates.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private GroupBox grpFileDate;
		private CheckBox chkShowSeconds;
		private ComboBox cboTimeZone;
		private Label label1;
        private GroupBox grpShow;
        private ComboBox cboShowCopyButton;
        private Label label2;
        private CheckBox chkFileAttributes;
        private CheckBox chkOwner;
        private CheckBox chkMarkOfTheWeb;
        private ComboBox cboFileHashes;
        private Label lblFileHashes;
        private Label lblHashSkip;
        private NumericUpDown numHashMaxSizeMb;
        private Label lblHashMb;
        private Label lblHashHint;
        private ComboBox cboTextualData;
        private Label label3;
        private GroupBox grpLayout;
        private ComboBox cboContentWidth;
        private Label label4;
        private ComboBox cboReportStyle;
        private Label label6;
        private GroupBox groupBox1;
        private CheckBox chkWebLinksClickable;
        private RadioButton optCustContWidthPx;
        private TextBox txtCustomContentWidth;
        private RadioButton optCustContWidthPerc;
        private GroupBox groupBox2;
        private ComboBox cboStyle;
        private Label label5;
        private GroupBox grpWarnings;
        private CheckBox chkWarnWrongExtension;
        private GroupBox grpUpdates;
        private CheckBox chkCheckForUpdates;
    }
}
