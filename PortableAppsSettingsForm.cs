using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Brave_Updater
{
    internal sealed class PortableAppsSettingsForm : Form
    {
        private readonly string appPath;
        private readonly CheckBox includeUpdaterApp;
        private readonly CheckBox includeLauncher;
        private readonly CheckBox includeUpdater;
        private readonly ComboBox updateIcon;
        private readonly CheckBox backupFiles;
        private readonly CheckBox installToPortableApps;
        private readonly TextBox targetName;
        private readonly Label locationLabel;
        private readonly Button detectButton;
        private readonly Button selectStartButton;
        private readonly Button writeButton;
        private PortableAppsLocation location;
        private string locationError;

        public PortableAppsSettingsForm(string appPath)
        {
            this.appPath = appPath;
            PortableAppsSettings settings = PortableAppsSettings.Load(appPath);

            location = PortableAppsLocator.Detect(null, null, out locationError);
            const string defaultTargetName = "BravePortable";
            if (location != null)
            {
                string targetPath = Path.Combine(location.AppsDir, defaultTargetName);
                string targetIni = Path.Combine(targetPath, "PortableBraveUpdater.ini");
                if (File.Exists(targetIni))
                {
                    settings = PortableAppsSettings.Load(targetPath);
                }
            }

            Text = "PortableApps Integration";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(600, 445);

            string edition = string.IsNullOrEmpty(settings.Edition) ? "stable:x64" : settings.Edition;
            string updateName = PortableAppsIntegration.FormatUpdateEntryName(settings);

            var intro = new Label
            {
                AutoSize = false,
                Location = new Point(12, 12),
                Size = new Size(576, 28),
                Text = "Write PortableApps metadata to App\\AppInfo, optionally into the detected PortableApps Apps folder."
            };

            includeUpdaterApp = new CheckBox
            {
                AutoSize = true,
                Location = new Point(12, 48),
                Text = "Portable Brave Updater",
                Checked = settings.IncludeUpdaterApp
            };

            var buildLabel = new Label
            {
                AutoSize = false,
                Location = new Point(12, 78),
                Size = new Size(300, 20),
                Text = "For the selected build: " + edition
            };

            includeLauncher = new CheckBox
            {
                AutoSize = true,
                Location = new Point(28, 102),
                Text = "Brave",
                Checked = settings.IncludeLauncher
            };

            includeUpdater = new CheckBox
            {
                AutoSize = true,
                Location = new Point(28, 130),
                Text = updateName,
                Checked = settings.IncludeUpdater
            };

            updateIcon = new ComboBox
            {
                Location = new Point(230, 127),
                Size = new Size(160, 24),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            updateIcon.Items.Add("Updater icon");
            updateIcon.Items.Add("Brave icon");
            updateIcon.SelectedIndex = string.Equals(settings.UpdateIcon, "brave", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

            var warning = new Label
            {
                AutoSize = false,
                Location = new Point(12, 166),
                Size = new Size(576, 50),
                Text = "PortableApps cannot reliably track Brave or close it with the Platform. '" + updateName + "' is experimental."
            };

            backupFiles = new CheckBox
            {
                AutoSize = true,
                Location = new Point(12, 222),
                Text = "Backup der bisherigen Dateien (nicht empfohlen)",
                Checked = false
            };

            var deploymentGroup = new GroupBox
            {
                Location = new Point(12, 250),
                Size = new Size(576, 132),
                Text = "Install to PortableApps"
            };

            locationLabel = new Label
            {
                AutoSize = false,
                Location = new Point(12, 22),
                Size = new Size(552, 42)
            };

            detectButton = new Button
            {
                Location = new Point(12, 64),
                Size = new Size(90, 25),
                Text = "Detect"
            };

            selectStartButton = new Button
            {
                Location = new Point(108, 64),
                Size = new Size(150, 25),
                Text = "Select Start.exe..."
            };

            installToPortableApps = new CheckBox
            {
                AutoSize = true,
                Location = new Point(270, 68),
                Text = "Copy updater files to this folder",
                Checked = location != null
            };

            var targetLabel = new Label
            {
                AutoSize = true,
                Location = new Point(12, 98),
                Text = "Target folder:"
            };

            targetName = new TextBox
            {
                Location = new Point(100, 95),
                Size = new Size(180, 24),
                Text = defaultTargetName
            };

            var targetHint = new Label
            {
                AutoSize = true,
                Location = new Point(290, 98),
                Text = "Folder under the PortableApps Apps directory"
            };

            deploymentGroup.Controls.Add(locationLabel);
            deploymentGroup.Controls.Add(detectButton);
            deploymentGroup.Controls.Add(selectStartButton);
            deploymentGroup.Controls.Add(installToPortableApps);
            deploymentGroup.Controls.Add(targetLabel);
            deploymentGroup.Controls.Add(targetName);
            deploymentGroup.Controls.Add(targetHint);

            writeButton = new Button
            {
                Location = new Point(12, 400),
                Size = new Size(300, 30),
                Text = "Write PortableApps files"
            };

            var closeButton = new Button
            {
                Location = new Point(470, 400),
                Size = new Size(100, 30),
                Text = "Close",
                DialogResult = DialogResult.Cancel
            };

            Controls.Add(intro);
            Controls.Add(includeUpdaterApp);
            Controls.Add(buildLabel);
            Controls.Add(includeLauncher);
            Controls.Add(includeUpdater);
            Controls.Add(updateIcon);
            Controls.Add(warning);
            Controls.Add(backupFiles);
            Controls.Add(deploymentGroup);
            Controls.Add(writeButton);
            Controls.Add(closeButton);

            includeUpdaterApp.CheckedChanged += delegate { UpdateWriteButton(); };
            includeLauncher.CheckedChanged += delegate { UpdateWriteButton(); };
            includeUpdater.CheckedChanged += delegate { UpdateWriteButton(); };
            installToPortableApps.CheckedChanged += delegate { UpdateWriteButton(); };
            detectButton.Click += DetectButton_Click;
            selectStartButton.Click += SelectStartButton_Click;
            writeButton.Click += WriteButton_Click;
            CancelButton = closeButton;

            UpdateLocationText();
            UpdateWriteButton();
        }

        private void UpdateLocationText()
        {
            if (location != null)
            {
                locationLabel.Text = "Detected platform: " + location.AppsDir + Environment.NewLine
                    + "Via " + location.DetectedBy;
                return;
            }

            locationLabel.Text = "No PortableApps platform detected. Start PortableApps and click Detect, or select Start.exe.";
            if (!string.IsNullOrEmpty(locationError))
            {
                locationLabel.Text += Environment.NewLine + locationError;
            }
        }

        private void DetectButton_Click(object sender, EventArgs e)
        {
            string error;
            PortableAppsLocation detected = PortableAppsLocator.Detect(null, null, out error);
            ApplyLocation(detected, error);
        }

        private void SelectStartButton_Click(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "Select PortableApps Start.exe";
                dialog.Filter = "PortableApps Start (Start.exe)|Start.exe|PortableApps Platform (PortableAppsPlatform.exe)|PortableAppsPlatform.exe|Executable (*.exe)|*.exe";
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                PortableAppsLocation detected;
                string error;
                if (!PortableAppsLocator.TryFromAnchor(dialog.FileName, out detected, out error))
                {
                    MessageBox.Show(
                        this,
                        error,
                        "PortableApps Integration",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                    return;
                }

                detected.DetectedBy = "selected start file";
                ApplyLocation(detected, null);
            }
        }

        private void ApplyLocation(PortableAppsLocation detected, string error)
        {
            location = detected;
            locationError = error;
            if (location != null)
            {
                installToPortableApps.Checked = true;
                PortableAppsSettings targetSettings = LoadTargetSettings();
                if (targetSettings != null)
                {
                    ApplySettingsToControls(targetSettings);
                }
            }

            UpdateLocationText();
            UpdateWriteButton();
        }

        private void ApplySettingsToControls(PortableAppsSettings settings)
        {
            includeUpdaterApp.Checked = settings.IncludeUpdaterApp;
            includeLauncher.Checked = settings.IncludeLauncher;
            includeUpdater.Checked = settings.IncludeUpdater;
            updateIcon.SelectedIndex = string.Equals(settings.UpdateIcon, "brave", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        }

        private string GetTargetPath()
        {
            if (location == null)
            {
                return null;
            }

            string name = targetName == null ? string.Empty : targetName.Text.Trim();
            if (name.Length == 0)
            {
                return null;
            }

            try
            {
                return Path.Combine(location.AppsDir, name);
            }
            catch
            {
                return null;
            }
        }

        private PortableAppsSettings LoadTargetSettings()
        {
            string targetPath = GetTargetPath();
            if (string.IsNullOrEmpty(targetPath))
            {
                return null;
            }

            string targetIni = Path.Combine(targetPath, "PortableBraveUpdater.ini");
            return File.Exists(targetIni) ? PortableAppsSettings.Load(targetPath) : null;
        }

        private PortableAppsSettings LoadSettingsForWrite()
        {
            string targetPath = installToPortableApps.Checked ? GetTargetPath() : null;
            if (!string.IsNullOrEmpty(targetPath))
            {
                string targetIni = Path.Combine(targetPath, "PortableBraveUpdater.ini");
                if (File.Exists(targetIni))
                {
                    return PortableAppsSettings.Load(targetPath);
                }
            }

            return PortableAppsSettings.Load(appPath);
        }

        private void UpdateWriteButton()
        {
            writeButton.Enabled = includeUpdaterApp.Checked || includeLauncher.Checked || includeUpdater.Checked;
            updateIcon.Enabled = includeUpdater.Checked;
            targetName.Enabled = installToPortableApps.Checked;
            detectButton.Enabled = true;
            selectStartButton.Enabled = true;
            writeButton.Text = installToPortableApps.Checked
                ? "Install and write PortableApps files"
                : "Write PortableApps files";
        }

        private void WriteButton_Click(object sender, EventArgs e)
        {
            PortableAppsSettings settings = LoadSettingsForWrite();
            settings.IncludeUpdaterApp = includeUpdaterApp.Checked;
            settings.IncludeLauncher = includeLauncher.Checked;
            settings.IncludeUpdater = includeUpdater.Checked;
            settings.Edition = "stable:x64";
            settings.UpdateIcon = updateIcon.SelectedIndex == 1 ? "brave" : "updater";

            try
            {
                if (installToPortableApps.Checked)
                {
                    PortableAppsLocation targetLocation = location;
                    if (targetLocation == null)
                    {
                        string detectError;
                        targetLocation = PortableAppsLocator.Detect(null, null, out detectError);
                        if (targetLocation == null)
                        {
                            MessageBox.Show(
                                this,
                                detectError,
                                "PortableApps Integration",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Error);
                            return;
                        }

                        location = targetLocation;
                        UpdateLocationText();
                    }

                    var options = new PortableAppsDeploymentOptions
                    {
                        SourceDir = appPath,
                        TargetName = targetName.Text.Trim(),
                        AppsDir = targetLocation.AppsDir,
                        Settings = settings,
                        Backup = backupFiles.Checked
                    };

                    PortableAppsDeploymentResult result = PortableAppsInstaller.Install(options, null);
                    if (!result.Success)
                    {
                        MessageBox.Show(
                            this,
                            result.Error,
                            "PortableApps Integration",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                        return;
                    }

                    MessageBox.Show(
                        this,
                        result.Report,
                        "PortableApps Integration",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                string report;
                PortableAppsIntegration.Write(appPath, settings, backupFiles.Checked, out report);
                MessageBox.Show(
                    this,
                    report + Environment.NewLine + Environment.NewLine + "Now run Apps > Refresh App Icons or restart the PortableApps Platform.",
                    "PortableApps Integration",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    ex.Message,
                    "PortableApps Integration",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
    }
}
