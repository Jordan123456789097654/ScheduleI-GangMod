using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GangModInstaller
{
    internal static class Program
    {
        public const string BundledVersion = "0.1.0";
        public const string VersionJsonUrl =
            "https://raw.githubusercontent.com/Jordan123456789097654/ScheduleI-GangMod/main/version.json";
        public const string AddonsApiUrl =
            "https://api.github.com/repos/Jordan123456789097654/ScheduleI-GangMod/contents/Addons";

        [STAThread]
        private static void Main(string[] args)
        {
            if (args != null && args.Length >= 1 && args[0] == "--launch")
            {
                string gameDir = args.Length >= 2 ? args[1] : null;
                RunPreLaunchUpdateAsync(gameDir).GetAwaiter().GetResult();
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new WizardForm());
        }

        private static async Task RunPreLaunchUpdateAsync(string gameDir)
        {
            try
            {
                if (!string.IsNullOrEmpty(gameDir) && Directory.Exists(gameDir))
                {
                    string modConfigDir = Path.Combine(gameDir, "Mods", "GangMod");
                    string verFile = Path.Combine(modConfigDir, "installed_version.txt");
                    string currentVer = File.Exists(verFile) ? File.ReadAllText(verFile).Trim() : BundledVersion;

                    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("ScheduleI-GangMod-Launcher/" + currentVer);
                    string json = await http.GetStringAsync(VersionJsonUrl);

                    using var doc = JsonDocument.Parse(json);
                    string remoteVer = doc.RootElement.TryGetProperty("version", out var v) ? v.GetString() : null;
                    string downloadUrl = doc.RootElement.TryGetProperty("downloadUrl", out var u) ? u.GetString() : null;

                    if (!string.IsNullOrEmpty(remoteVer) &&
                        !string.IsNullOrEmpty(downloadUrl) &&
                        Version.TryParse(remoteVer, out var remote) &&
                        Version.TryParse(currentVer, out var current) &&
                        remote > current)
                    {
                        byte[] bytes = await http.GetByteArrayAsync(downloadUrl);
                        if (bytes.Length > 1024)
                        {
                            Directory.CreateDirectory(Path.Combine(gameDir, "Mods"));
                            File.WriteAllBytes(Path.Combine(gameDir, "Mods", "GangMod.dll"), bytes);
                            Directory.CreateDirectory(modConfigDir);
                            File.WriteAllText(verFile, remoteVer);
                        }
                    }
                }
            }
            catch
            {
                // Offline or repo not reachable; continue launching
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "steam://rungameid/3164500",
                    UseShellExecute = true
                });
            }
            catch { }
        }
    }

    internal sealed class AddonEntry
    {
        public string Name;
        public string DownloadUrl;
        public long SizeBytes;
        public override string ToString() =>
            SizeBytes > 0 ? Name + " (" + Math.Max(1, SizeBytes / 1024) + " KB)" : Name;
    }

    internal sealed class WizardForm : Form
    {
        private const string MelonLoaderVersion = "v0.7.3";
        private const string MelonLoaderUrl = "https://github.com/LavaGang/MelonLoader/releases/download/v0.7.3/MelonLoader.x64.zip";
        private const string DotNet6DesktopUrl = "https://aka.ms/dotnet/6.0/windowsdesktop-runtime-win-x64.exe";

        private int _step;
        private bool _uninstallMode;
        private readonly Panel _headerPanel;
        private readonly Panel _sidebarPanel;
        private readonly Label[] _stepLabels = new Label[6];
        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;
        private readonly Panel _contentPanel;
        private readonly Button _backBtn;
        private readonly Button _nextBtn;
        private readonly Button _cancelBtn;

        // Step 0: Mode
        private RadioButton _rbInstall;
        private RadioButton _rbUninstall;

        // Step 1: Terms of Service & Credits
        private CheckBox _chkAcceptTerms;

        // Step 2: Game folder
        private TextBox _gameDirBox;
        private Label _detectStatusLabel;

        // Step 3: Options & Addons
        private CheckBox _chkMelonLoader;
        private CheckBox _chkGangMod;
        private CheckBox _chkDesktopShortcut;
        private CheckBox _chkBackupSaves;
        private CheckBox _chkBackupGame;
        private CheckedListBox _addonsList;
        private Label _addonsStatus;
        private Button _btnInstallDotNet6;

        // Step 4: Installing / Uninstalling
        private ProgressBar _progressBar;
        private TextBox _logBox;

        // Step 5: Finish
        private CheckBox _chkLaunchNow;
        private Label _finishSummary;

        private string _installedGameDir;

        public WizardForm()
        {
            Text = "Schedule I Gang Mod Setup";
            Size = new Size(740, 480);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);

            _headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = Color.FromArgb(24, 34, 48)
            };
            _titleLabel = new Label
            {
                Left = 20,
                Top = 12,
                Width = 680,
                Height = 26,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold)
            };
            _subtitleLabel = new Label
            {
                Left = 20,
                Top = 38,
                Width = 680,
                Height = 20,
                ForeColor = Color.FromArgb(190, 205, 220)
            };
            _headerPanel.Controls.Add(_titleLabel);
            _headerPanel.Controls.Add(_subtitleLabel);

            _sidebarPanel = new Panel
            {
                Dock = DockStyle.Left,
                Width = 165,
                BackColor = Color.FromArgb(32, 44, 62),
                Padding = new Padding(12, 18, 8, 12)
            };
            string[] stepNames =
            {
                "1. Welcome",
                "2. Terms & Credits",
                "3. Game Folder",
                "4. Options & Addons",
                "5. Installing",
                "6. Finish"
            };
            for (int i = 0; i < stepNames.Length; i++)
            {
                _stepLabels[i] = new Label
                {
                    Left = 14,
                    Top = 22 + i * 32,
                    Width = 142,
                    Height = 24,
                    Text = stepNames[i],
                    ForeColor = Color.FromArgb(165, 180, 200)
                };
                _sidebarPanel.Controls.Add(_stepLabels[i]);
            }

            var footerPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 52,
                BackColor = SystemColors.Control
            };
            var sep = new Label
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = SystemColors.ControlDark
            };
            _backBtn = new Button { Text = "< Back", Width = 88, Height = 28, Left = 436, Top = 12 };
            _nextBtn = new Button { Text = "Next >", Width = 88, Height = 28, Left = 532, Top = 12 };
            _cancelBtn = new Button { Text = "Cancel", Width = 88, Height = 28, Left = 628, Top = 12 };

            _backBtn.Click += (_, _) =>
            {
                if (_step == 4 && _uninstallMode) ShowStep(2);
                else ShowStep(_step - 1);
            };
            _nextBtn.Click += OnNextClicked;
            _cancelBtn.Click += (_, _) => Close();

            footerPanel.Controls.Add(sep);
            footerPanel.Controls.Add(_backBtn);
            footerPanel.Controls.Add(_nextBtn);
            footerPanel.Controls.Add(_cancelBtn);

            _contentPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16)
            };

            Controls.Add(_contentPanel);
            Controls.Add(_sidebarPanel);
            Controls.Add(footerPanel);
            Controls.Add(_headerPanel);

            ShowStep(0);
        }

        private void ShowStep(int step)
        {
            _step = step;
            for (int i = 0; i < _stepLabels.Length; i++)
            {
                bool active = i == step;
                _stepLabels[i].ForeColor = active ? Color.FromArgb(110, 230, 140) : (i < step ? Color.White : Color.FromArgb(150, 165, 185));
                _stepLabels[i].Font = new Font("Segoe UI", 9.5f, active ? FontStyle.Bold : FontStyle.Regular);
            }
            _contentPanel.Controls.Clear();

            switch (step)
            {
                case 0: BuildWelcomeStep(); break;
                case 1: BuildTermsAndCreditsStep(); break;
                case 2: BuildFolderStep(); break;
                case 3: BuildOptionsAndAddonsStep(); break;
                case 4: BuildProgressStep(); break;
                case 5: BuildFinishStep(); break;
            }
        }

        private void BuildWelcomeStep()
        {
            _titleLabel.Text = "Welcome to Schedule I Gang Mod Setup";
            _subtitleLabel.Text = "Version " + Program.BundledVersion + " — Installer, Updater & Uninstaller";

            var lbl = new Label
            {
                Left = 22,
                Top = 18,
                Width = 535,
                Height = 115,
                Text =
                    "This wizard installs, repairs, updates, or uninstalls the Schedule I Gang Mod.\r\n\r\n" +
                    "Included features:\r\n" +
                    "  • Gang Board (F8), Territory Map (F9), Member Roles, Police Heat & Bribes\r\n" +
                    "  • Turf Wars, Ambushes, Backdoor Deals, Diplomacy, Safehouses, Side Quests, Rival AI\r\n" +
                    "  • Community Addons browser & pre-launch GitHub auto-updater"
            };

            _rbInstall = new RadioButton
            {
                Left = 28,
                Top = 150,
                Width = 500,
                Height = 24,
                Checked = !_uninstallMode,
                Text = "Install / Repair / Update Schedule I Gang Mod & MelonLoader"
            };
            _rbUninstall = new RadioButton
            {
                Left = 28,
                Top = 182,
                Width = 500,
                Height = 24,
                Checked = _uninstallMode,
                Text = "Uninstall Schedule I Gang Mod (removes GangMod.dll, launcher, and shortcut)"
            };
            _rbInstall.CheckedChanged += (_, _) => _uninstallMode = _rbUninstall.Checked;
            _rbUninstall.CheckedChanged += (_, _) => _uninstallMode = _rbUninstall.Checked;

            _contentPanel.Controls.Add(lbl);
            _contentPanel.Controls.Add(_rbInstall);
            _contentPanel.Controls.Add(_rbUninstall);

            _backBtn.Enabled = false;
            _nextBtn.Enabled = true;
            _nextBtn.Text = "Next >";
            _cancelBtn.Enabled = true;
        }

        private void BuildTermsAndCreditsStep()
        {
            _titleLabel.Text = "Terms of Service, License & Credits";
            _subtitleLabel.Text = "Please read and accept the terms before continuing";

            var termsBox = new TextBox
            {
                Left = 22,
                Top = 14,
                Width = 535,
                Height = 220,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.White,
                Text =
                    "====================================================================\r\n" +
                    "   SCHEDULE I GANG MOD — TERMS OF SERVICE, EULA & CREDITS\r\n" +
                    "====================================================================\r\n\r\n" +
                    "PLEASE READ THIS ENTIRE AGREEMENT CAREFULLY BEFORE INSTALLING OR\r\n" +
                    "USING THE SCHEDULE I GANG MOD (\"THE SOFTWARE\"). BY CHECKING\r\n" +
                    "\"I ACCEPT\" AND PROCEEDING, YOU AGREE TO ALL TERMS BELOW.\r\n\r\n" +
                    "1. GRANT OF LICENSE & PERMITTED USE\r\n" +
                    "--------------------------------------------------------------------\r\n" +
                    "This Software is licensed, not sold, for personal, non-commercial\r\n" +
                    "entertainment use with a legitimately owned copy of Schedule I.\r\n" +
                    "You may share the official installer with friends for private play.\r\n\r\n" +
                    "2. RESTRICTIONS & PROHIBITED CONDUCT\r\n" +
                    "--------------------------------------------------------------------\r\n" +
                    "You may NOT:\r\n" +
                    "  a) Sell, rent, lease, or monetize this Software or any bundled\r\n" +
                    "     runtime/loader (MelonLoader, Harmony, Il2CppInterop).\r\n" +
                    "  b) Re-upload or mirror modified/unmodified builds to third-party\r\n" +
                    "     mod sites without explicit permission from the author.\r\n" +
                    "  c) Remove or alter copyright, attribution, or license notices.\r\n" +
                    "  d) Use this Software in multiplayer lobbies without consent from\r\n" +
                    "     the host and participating players.\r\n\r\n" +
                    "3. COMMUNITY ADDONS DISCLAIMER\r\n" +
                    "--------------------------------------------------------------------\r\n" +
                    "Optional Community Addons listed in this installer are fetched from\r\n" +
                    "the repository's Addons/ directory. Third-party addons are installed\r\n" +
                    "at your own discretion and risk.\r\n\r\n" +
                    "4. SAVE DATA, BACKUPS & GAME UPDATES\r\n" +
                    "--------------------------------------------------------------------\r\n" +
                    "GangMod stores per-save gang state in GangMod_Saves\\ and error\r\n" +
                    "diagnostics in GangMod_CrashDumps\\. You are solely responsible for\r\n" +
                    "backing up your Schedule I saves before installing or updating.\r\n\r\n" +
                    "5. DISCLAIMER OF WARRANTIES & LIMITATION OF LIABILITY\r\n" +
                    "--------------------------------------------------------------------\r\n" +
                    "THE SOFTWARE IS PROVIDED \"AS IS\", WITHOUT WARRANTY OF ANY KIND,\r\n" +
                    "EXPRESS OR IMPLIED. IN NO EVENT SHALL THE AUTHORS OR CONTRIBUTORS\r\n" +
                    "BE LIABLE FOR ANY DAMAGES, SAVE LOSS, OR CRASHES ARISING FROM USE.\r\n\r\n" +
                    "6. TRADEMARKS & PRIVACY\r\n" +
                    "--------------------------------------------------------------------\r\n" +
                    "Schedule I is a trademark of TVGS. This mod is unofficial and not\r\n" +
                    "affiliated with TVGS, Valve, or Steam. GangMod collects NO personal\r\n" +
                    "data or telemetry; network requests are strictly limited to checking\r\n" +
                    "GitHub (Jordan123456789097654/ScheduleI-GangMod) for updates/addons\r\n" +
                    "and downloading MelonLoader / .NET 6 when requested.\r\n\r\n" +
                    "====================================================================\r\n" +
                    "   CREDITS & THIRD-PARTY OPEN SOURCE LICENSES\r\n" +
                    "====================================================================\r\n" +
                    "  • Schedule I Gang Mod : Created by Jordan & Contributors\r\n" +
                    "  • MelonLoader (" + MelonLoaderVersion + ")  : LavaGang (Apache-2.0)\r\n" +
                    "  • Harmony (0Harmony)  : Andreas Pardeike (MIT License)\r\n" +
                    "  • Il2CppInterop       : BepInEx & LavaGang (LGPL-2.1 / MIT)\r\n" +
                    "  • Schedule I          : TVGS"
            };

            _chkAcceptTerms = new CheckBox
            {
                Left = 22,
                Top = 244,
                Width = 535,
                Height = 24,
                Checked = false,
                Text = "I accept the Terms of Service and License Agreement"
            };
            _chkAcceptTerms.CheckedChanged += (_, _) => _nextBtn.Enabled = _chkAcceptTerms.Checked;

            _contentPanel.Controls.Add(termsBox);
            _contentPanel.Controls.Add(_chkAcceptTerms);

            _backBtn.Enabled = true;
            _nextBtn.Enabled = false;
            _nextBtn.Text = "Next >";
            _cancelBtn.Enabled = true;
        }

        private void BuildFolderStep()
        {
            _titleLabel.Text = "Select Schedule I Game Folder";
            _subtitleLabel.Text = "Choose the folder containing Schedule I.exe";

            string detected = _gameDirBox != null && !string.IsNullOrWhiteSpace(_gameDirBox.Text)
                ? _gameDirBox.Text
                : FindScheduleIDirectory() ?? "";

            var prompt = new Label
            {
                Left = 22,
                Top = 24,
                Width = 535,
                Height = 24,
                Text = "Schedule I installation folder:"
            };

            _gameDirBox = new TextBox
            {
                Left = 22,
                Top = 52,
                Width = 440,
                Text = detected
            };

            var browseBtn = new Button
            {
                Left = 470,
                Top = 50,
                Width = 86,
                Height = 25,
                Text = "Browse..."
            };
            browseBtn.Click += (_, _) =>
            {
                using var dlg = new FolderBrowserDialog
                {
                    Description = "Select your Schedule I game folder (containing Schedule I.exe)",
                    SelectedPath = Directory.Exists(_gameDirBox.Text) ? _gameDirBox.Text : ""
                };
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    _gameDirBox.Text = dlg.SelectedPath;
            };

            _detectStatusLabel = new Label
            {
                Left = 22,
                Top = 90,
                Width = 535,
                Height = 45
            };

            _gameDirBox.TextChanged += (_, _) => UpdateFolderStatus();
            UpdateFolderStatus();

            _contentPanel.Controls.Add(prompt);
            _contentPanel.Controls.Add(_gameDirBox);
            _contentPanel.Controls.Add(browseBtn);
            _contentPanel.Controls.Add(_detectStatusLabel);

            _backBtn.Enabled = true;
            _nextBtn.Text = _uninstallMode ? "Uninstall" : "Next >";
            _cancelBtn.Enabled = true;
        }

        private void UpdateFolderStatus()
        {
            string dir = (_gameDirBox.Text ?? "").Trim().Trim('"');
            bool valid = Directory.Exists(dir) && File.Exists(Path.Combine(dir, "Schedule I.exe"));
            _detectStatusLabel.ForeColor = valid ? Color.DarkGreen : Color.DarkRed;
            _detectStatusLabel.Text = valid
                ? "Schedule I.exe found! Ready to proceed."
                : "Schedule I.exe was not found in this folder. Please select the correct folder.";
            _nextBtn.Enabled = valid;
        }

        private void BuildOptionsAndAddonsStep()
        {
            _titleLabel.Text = "Components, .NET 6 & Community Addons";
            _subtitleLabel.Text = "Customize your installation";

            _chkMelonLoader = new CheckBox
            {
                Left = 22,
                Top = 10,
                Width = 340,
                Height = 22,
                Checked = true,
                Text = "Install / Repair MelonLoader " + MelonLoaderVersion
            };

            _chkGangMod = new CheckBox
            {
                Left = 22,
                Top = 36,
                Width = 340,
                Height = 22,
                Checked = true,
                Text = "Install / Update GangMod.dll & config"
            };

            _chkDesktopShortcut = new CheckBox
            {
                Left = 22,
                Top = 62,
                Width = 360,
                Height = 22,
                Checked = true,
                Text = "Create Desktop shortcut (auto-updates & launches)"
            };

            _chkBackupSaves = new CheckBox
            {
                Left = 22,
                Top = 88,
                Width = 360,
                Height = 22,
                Checked = true,
                Text = "Back up GangMod_Saves before updating"
            };

            _chkBackupGame = new CheckBox
            {
                Left = 22,
                Top = 114,
                Width = 420,
                Height = 22,
                Checked = false,
                Text = "Back up current Schedule I files & game saves"
            };

            bool hasNet6 = HasDotNet6Runtime();
            _btnInstallDotNet6 = new Button
            {
                Left = 390,
                Top = 14,
                Width = 165,
                Height = 32,
                Enabled = !hasNet6,
                Text = hasNet6 ? ".NET 6 Runtime: OK" : "Install .NET 6 Runtime"
            };
            _btnInstallDotNet6.Click += async (_, _) => await InstallDotNet6Async();

            var addonsLbl = new Label
            {
                Left = 22,
                Top = 142,
                Width = 380,
                Height = 20,
                Text = "Community Addons (from GitHub Addons/ folder):"
            };

            var refreshBtn = new Button
            {
                Left = 450,
                Top = 138,
                Width = 86,
                Height = 24,
                Text = "Refresh"
            };
            refreshBtn.Click += async (_, _) => await LoadCommunityAddonsAsync();

            _addonsList = new CheckedListBox
            {
                Left = 22,
                Top = 166,
                Width = 515,
                Height = 84,
                CheckOnClick = true
            };

            _addonsStatus = new Label
            {
                Left = 22,
                Top = 254,
                Width = 515,
                Height = 22,
                ForeColor = Color.DimGray,
                Text = "Checking GitHub Addons/..."
            };

            _contentPanel.Controls.Add(_chkMelonLoader);
            _contentPanel.Controls.Add(_chkGangMod);
            _contentPanel.Controls.Add(_chkDesktopShortcut);
            _contentPanel.Controls.Add(_chkBackupSaves);
            _contentPanel.Controls.Add(_chkBackupGame);
            _contentPanel.Controls.Add(_btnInstallDotNet6);
            _contentPanel.Controls.Add(addonsLbl);
            _contentPanel.Controls.Add(refreshBtn);
            _contentPanel.Controls.Add(_addonsList);
            _contentPanel.Controls.Add(_addonsStatus);

            _backBtn.Enabled = true;
            _nextBtn.Enabled = true;
            _nextBtn.Text = "Install";
            _cancelBtn.Enabled = true;

            _ = LoadCommunityAddonsAsync();
        }

        private async Task LoadCommunityAddonsAsync()
        {
            if (_addonsList == null || _addonsStatus == null) return;
            _addonsList.Items.Clear();
            _addonsStatus.Text = "Loading addons from GitHub...";

            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd("ScheduleI-GangMod-Installer/1.0");
                string json = await http.GetStringAsync(Program.AddonsApiUrl);

                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in doc.RootElement.EnumerateArray())
                    {
                        string name = item.TryGetProperty("name", out var n) ? n.GetString() : null;
                        string url = item.TryGetProperty("download_url", out var d) ? d.GetString() : null;
                        long size = item.TryGetProperty("size", out var s) && s.TryGetInt64(out long sz) ? sz : 0;
                        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(url)) continue;

                        if (name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                            name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                        {
                            _addonsList.Items.Add(new AddonEntry { Name = name, DownloadUrl = url, SizeBytes = size }, false);
                        }
                    }
                }

                _addonsStatus.Text = _addonsList.Items.Count > 0
                    ? "Found " + _addonsList.Items.Count + " community addon(s)."
                    : "No community addons (.dll/.zip) in Addons/ yet.";
            }
            catch
            {
                _addonsStatus.Text = "Could not reach GitHub Addons/ (offline or repo private/empty).";
            }
        }

        private async Task InstallDotNet6Async()
        {
            _btnInstallDotNet6.Enabled = false;
            _btnInstallDotNet6.Text = "Downloading...";
            try
            {
                string exePath = Path.Combine(Path.GetTempPath(), "windowsdesktop-runtime-6-win-x64.exe");
                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) })
                {
                    using var s = await http.GetStreamAsync(DotNet6DesktopUrl);
                    using var fs = new FileStream(exePath, FileMode.Create, FileAccess.Write, FileShare.None);
                    await s.CopyToAsync(fs);
                }

                _btnInstallDotNet6.Text = "Installing...";
                var proc = Process.Start(new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = "/install /passive /norestart",
                    UseShellExecute = true
                });
                if (proc != null) await proc.WaitForExitAsync();

                bool ok = HasDotNet6Runtime();
                _btnInstallDotNet6.Text = ok ? ".NET 6 Runtime: OK" : "Install .NET 6 Runtime";
                _btnInstallDotNet6.Enabled = !ok;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Failed to install .NET 6 Runtime:\n" + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                _btnInstallDotNet6.Text = "Install .NET 6 Runtime";
                _btnInstallDotNet6.Enabled = true;
            }
        }

        private void BuildProgressStep()
        {
            _titleLabel.Text = _uninstallMode ? "Uninstalling..." : "Installing...";
            _subtitleLabel.Text = _uninstallMode
                ? "Removing Schedule I Gang Mod files"
                : "Installing MelonLoader, GangMod, and selected addons";

            _progressBar = new ProgressBar
            {
                Left = 22,
                Top = 20,
                Width = 535,
                Height = 24,
                Minimum = 0,
                Maximum = 100
            };

            _logBox = new TextBox
            {
                Left = 22,
                Top = 56,
                Width = 535,
                Height = 205,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.White
            };

            _contentPanel.Controls.Add(_progressBar);
            _contentPanel.Controls.Add(_logBox);

            _backBtn.Enabled = false;
            _nextBtn.Enabled = false;
            _cancelBtn.Enabled = false;

            if (_uninstallMode)
                _ = RunUninstallAsync();
            else
                _ = RunInstallAsync();
        }

        private void BuildFinishStep()
        {
            _titleLabel.Text = _uninstallMode ? "Uninstall Complete" : "Installation Complete";
            _subtitleLabel.Text = _uninstallMode
                ? "Schedule I Gang Mod has been removed"
                : "Schedule I Gang Mod is ready to play";

            _finishSummary = new Label
            {
                Left = 22,
                Top = 24,
                Width = 535,
                Height = 100,
                Text = _uninstallMode
                    ? "Schedule I Gang Mod was removed from:\r\n" + _installedGameDir + "\r\n\r\nYour save backups in GangMod_Saves\\ were kept."
                    : "Schedule I Gang Mod has been installed to:\r\n" + _installedGameDir + "\r\n\r\nIn-game controls: F8 = Gang Board | F9 = Territory Map Overlay."
            };

            _contentPanel.Controls.Add(_finishSummary);

            if (!_uninstallMode)
            {
                _chkLaunchNow = new CheckBox
                {
                    Left = 22,
                    Top = 138,
                    Width = 515,
                    Height = 24,
                    Checked = true,
                    Text = "Launch Schedule I (Gang Mod) now"
                };
                _contentPanel.Controls.Add(_chkLaunchNow);
            }

            var openFolderBtn = new Button
            {
                Left = 22,
                Top = 178,
                Width = 180,
                Height = 28,
                Text = "Open Schedule I Folder"
            };
            openFolderBtn.Click += (_, _) =>
            {
                if (!string.IsNullOrEmpty(_installedGameDir) && Directory.Exists(_installedGameDir))
                    Process.Start(new ProcessStartInfo { FileName = _installedGameDir, UseShellExecute = true });
            };
            _contentPanel.Controls.Add(openFolderBtn);

            _backBtn.Enabled = false;
            _nextBtn.Enabled = true;
            _nextBtn.Text = "Finish";
            _cancelBtn.Enabled = false;
        }

        private void OnNextClicked(object sender, EventArgs e)
        {
            if (_step == 5)
            {
                if (!_uninstallMode && _chkLaunchNow != null && _chkLaunchNow.Checked)
                    LaunchScheduleI();
                Close();
                return;
            }

            if (_step == 2 && _uninstallMode)
            {
                if (IsGameRunning()) return;
                ShowStep(4);
                return;
            }

            if (_step == 3 && IsGameRunning()) return;

            ShowStep(_step + 1);
        }

        private bool IsGameRunning()
        {
            if (Process.GetProcessesByName("Schedule I").Length > 0)
            {
                MessageBox.Show(
                    this,
                    "Schedule I is currently running. Please close the game first.",
                    "Schedule I Running",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return true;
            }
            return false;
        }

        private async Task RunUninstallAsync()
        {
            try
            {
                string gameDir = _gameDirBox.Text.Trim().Trim('"');
                _installedGameDir = gameDir;

                if (_chkBackupSaves != null && _chkBackupSaves.Checked)
                {
                    string savesDir = Path.Combine(gameDir, "GangMod_Saves");
                    if (Directory.Exists(savesDir))
                    {
                        string backupDir = Path.Combine(gameDir, "GangMod_Saves_Backup_" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                        Directory.CreateDirectory(backupDir);
                        foreach (string f in Directory.GetFiles(savesDir))
                            File.Copy(f, Path.Combine(backupDir, Path.GetFileName(f)), true);
                        Log("Backed up GangMod_Saves to " + Path.GetFileName(backupDir));
                    }
                }

                if (_chkBackupGame != null && _chkBackupGame.Checked)
                {
                    Log("Backing up Schedule I game files & saves...");
                    string parent = Directory.GetParent(gameDir)?.FullName ?? gameDir;
                    string fullBackup = Path.Combine(parent, "ScheduleI_Backup_" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                    string gameFilesOut = Path.Combine(fullBackup, "GameFiles");
                    Directory.CreateDirectory(gameFilesOut);

                    foreach (string fname in new[] { "Schedule I.exe", "GameAssembly.dll", "UnityPlayer.dll", "version.dll" })
                    {
                        string src = Path.Combine(gameDir, fname);
                        if (File.Exists(src))
                            File.Copy(src, Path.Combine(gameFilesOut, fname), true);
                    }
                    foreach (string sub in new[] { "Mods", "UserData" })
                    {
                        string srcSub = Path.Combine(gameDir, sub);
                        if (Directory.Exists(srcSub))
                            CopyDirectory(srcSub, Path.Combine(gameFilesOut, sub));
                    }

                    string appDataSaves = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                        "AppData", "LocalLow", "TVGS", "Schedule I");
                    if (Directory.Exists(appDataSaves))
                    {
                        CopyDirectory(appDataSaves, Path.Combine(fullBackup, "ScheduleI_Saves"));
                    }
                    Log("Backup created at: " + fullBackup);
                }

                Log("Removing GangMod.dll...");
                string dll = Path.Combine(gameDir, "Mods", "GangMod.dll");
                if (File.Exists(dll)) File.Delete(dll);
                SetProgress(35);

                Log("Removing Mods\\GangMod\\...");
                string modDir = Path.Combine(gameDir, "Mods", "GangMod");
                if (Directory.Exists(modDir)) Directory.Delete(modDir, recursive: true);
                SetProgress(65);

                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                foreach (string file in new[] { "Play Schedule I (Gang Mod).lnk", "Play Schedule I (Gang Mod).url" })
                {
                    string p = Path.Combine(desktop, file);
                    if (File.Exists(p))
                    {
                        File.Delete(p);
                        Log("Removed Desktop shortcut: " + file);
                    }
                }

                SetProgress(100);
                await Task.Delay(300);
                ShowStep(5);
            }
            catch (Exception ex)
            {
                Log("ERROR: " + ex.Message);
                _backBtn.Enabled = true;
                _cancelBtn.Enabled = true;
            }
        }

        private async Task RunInstallAsync()
        {
            try
            {
                string gameDir = _gameDirBox.Text.Trim().Trim('"');
                _installedGameDir = gameDir;

                if (_chkBackupSaves != null && _chkBackupSaves.Checked)
                {
                    string savesDir = Path.Combine(gameDir, "GangMod_Saves");
                    if (Directory.Exists(savesDir))
                    {
                        string backupDir = Path.Combine(gameDir, "GangMod_Saves_Backup_" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                        Directory.CreateDirectory(backupDir);
                        foreach (string f in Directory.GetFiles(savesDir))
                            File.Copy(f, Path.Combine(backupDir, Path.GetFileName(f)), true);
                        Log("Backed up GangMod_Saves to " + Path.GetFileName(backupDir));
                    }
                }

                if (_chkBackupGame != null && _chkBackupGame.Checked)
                {
                    Log("Backing up Schedule I game files & saves...");
                    string parent = Directory.GetParent(gameDir)?.FullName ?? gameDir;
                    string fullBackup = Path.Combine(parent, "ScheduleI_Backup_" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                    string gameFilesOut = Path.Combine(fullBackup, "GameFiles");
                    Directory.CreateDirectory(gameFilesOut);

                    foreach (string fname in new[] { "Schedule I.exe", "GameAssembly.dll", "UnityPlayer.dll", "version.dll" })
                    {
                        string src = Path.Combine(gameDir, fname);
                        if (File.Exists(src))
                            File.Copy(src, Path.Combine(gameFilesOut, fname), true);
                    }
                    foreach (string sub in new[] { "Mods", "UserData" })
                    {
                        string srcSub = Path.Combine(gameDir, sub);
                        if (Directory.Exists(srcSub))
                            CopyDirectory(srcSub, Path.Combine(gameFilesOut, sub));
                    }

                    string appDataSaves = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                        "AppData", "LocalLow", "TVGS", "Schedule I");
                    if (Directory.Exists(appDataSaves))
                    {
                        CopyDirectory(appDataSaves, Path.Combine(fullBackup, "ScheduleI_Saves"));
                    }
                    Log("Backup created at: " + fullBackup);
                }

                if (_chkMelonLoader.Checked)
                {
                    string mlDll = Path.Combine(gameDir, "MelonLoader", "net6", "MelonLoader.dll");
                    string versionDll = Path.Combine(gameDir, "version.dll");
                    if (File.Exists(mlDll) && File.Exists(versionDll))
                    {
                        Log("MelonLoader is already installed.");
                        SetProgress(30);
                    }
                    else
                    {
                        Log("Downloading MelonLoader " + MelonLoaderVersion + "...");
                        SetProgress(10);
                        string zipPath = Path.Combine(Path.GetTempPath(), "MelonLoader.x64.zip");
                        using (var http = new HttpClient())
                        {
                            http.DefaultRequestHeaders.UserAgent.ParseAdd("ScheduleI-GangMod-Installer/1.0");
                            using var stream = await http.GetStreamAsync(MelonLoaderUrl);
                            using var fs = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None);
                            await stream.CopyToAsync(fs);
                        }
                        SetProgress(25);
                        Log("Extracting MelonLoader into Schedule I...");
                        await Task.Run(() => ZipFile.ExtractToDirectory(zipPath, gameDir, overwriteFiles: true));
                        try { File.Delete(zipPath); } catch { }
                        Log("MelonLoader " + MelonLoaderVersion + " installed.");
                    }
                }
                SetProgress(40);

                if (_chkGangMod.Checked)
                {
                    Log("Installing GangMod.dll, launcher, and config...");
                    string modsDir = Path.Combine(gameDir, "Mods");
                    string modConfigDir = Path.Combine(modsDir, "GangMod");
                    string userDataDir = Path.Combine(gameDir, "UserData");

                    Directory.CreateDirectory(modsDir);
                    Directory.CreateDirectory(modConfigDir);
                    Directory.CreateDirectory(userDataDir);

                    ExtractResource("GangMod.dll", Path.Combine(modsDir, "GangMod.dll"), overwrite: true);
                    ExtractResource("gangmod.json", Path.Combine(modConfigDir, "gangmod.json"), overwrite: true);
                    File.WriteAllText(Path.Combine(modConfigDir, "installed_version.txt"), Program.BundledVersion);

                    string selfPath = Environment.ProcessPath;
                    string launcherDest = Path.Combine(modConfigDir, "GangModLauncher.exe");
                    if (!string.IsNullOrEmpty(selfPath) && File.Exists(selfPath) &&
                        !string.Equals(selfPath, launcherDest, StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(selfPath, launcherDest, overwrite: true);
                    }

                    string userConfigPath = Path.Combine(userDataDir, "gangmod.json");
                    if (!File.Exists(userConfigPath))
                        ExtractResource("gangmod.json", userConfigPath, overwrite: false);

                    Log("GangMod.dll installed.");
                }
                SetProgress(65);

                if (_addonsList != null && _addonsList.CheckedItems.Count > 0)
                {
                    string modsDir = Path.Combine(gameDir, "Mods");
                    Directory.CreateDirectory(modsDir);
                    using var http = new HttpClient();
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("ScheduleI-GangMod-Installer/1.0");

                    foreach (var obj in _addonsList.CheckedItems)
                    {
                        if (obj is not AddonEntry addon) continue;
                        Log("Downloading addon: " + addon.Name + "...");
                        byte[] data = await http.GetByteArrayAsync(addon.DownloadUrl);
                        if (addon.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                        {
                            string tmpZip = Path.Combine(Path.GetTempPath(), addon.Name);
                            File.WriteAllBytes(tmpZip, data);
                            ZipFile.ExtractToDirectory(tmpZip, modsDir, overwriteFiles: true);
                            try { File.Delete(tmpZip); } catch { }
                        }
                        else
                        {
                            File.WriteAllBytes(Path.Combine(modsDir, addon.Name), data);
                        }
                        Log("Installed addon: " + addon.Name);
                    }
                }
                SetProgress(85);

                if (_chkDesktopShortcut.Checked)
                {
                    Log("Creating Desktop shortcut...");
                    CreateDesktopShortcut(gameDir);
                    Log("Created Desktop shortcut: Play Schedule I (Gang Mod)");
                }
                SetProgress(100);

                await Task.Delay(350);
                ShowStep(5);
            }
            catch (Exception ex)
            {
                Log("ERROR: " + ex.Message);
                MessageBox.Show(this, "Installation failed:\n" + ex.Message, "Setup Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                _backBtn.Enabled = true;
                _cancelBtn.Enabled = true;
            }
        }

        private void Log(string msg)
        {
            if (_logBox == null) return;
            _logBox.AppendText(msg + Environment.NewLine);
        }

        private void SetProgress(int value)
        {
            if (_progressBar == null) return;
            _progressBar.Value = Math.Max(0, Math.Min(100, value));
        }

        private static void ExtractResource(string resourceName, string destPath, bool overwrite)
        {
            if (!overwrite && File.Exists(destPath)) return;
            var asm = Assembly.GetExecutingAssembly();
            using Stream stream = asm.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException("Missing embedded resource: " + resourceName);
            using var fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None);
            stream.CopyTo(fs);
        }

        private static void CreateDesktopShortcut(string gameDir)
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string lnkPath = Path.Combine(desktop, "Play Schedule I (Gang Mod).lnk");
            string exeIcon = Path.Combine(gameDir, "Schedule I.exe") + ",0";
            string launcherExe = Path.Combine(gameDir, "Mods", "GangMod", "GangModLauncher.exe");

            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType != null && File.Exists(launcherExe))
            {
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(lnkPath);
                shortcut.TargetPath = launcherExe;
                shortcut.Arguments = "--launch \"" + gameDir + "\"";
                shortcut.WorkingDirectory = Path.GetDirectoryName(launcherExe);
                shortcut.Description = "Auto-update GangMod & launch Schedule I (Press F8 in-game)";
                shortcut.IconLocation = exeIcon;
                shortcut.Save();
                return;
            }

            string steamExe = FindSteamExe();
            if (shellType != null && !string.IsNullOrEmpty(steamExe))
            {
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(lnkPath);
                shortcut.TargetPath = steamExe;
                shortcut.Arguments = "-applaunch 3164500";
                shortcut.WorkingDirectory = Path.GetDirectoryName(steamExe);
                shortcut.Description = "Launch Schedule I with MelonLoader & Gang Mod (Press F8 in-game)";
                shortcut.IconLocation = exeIcon;
                shortcut.Save();
                return;
            }

            string urlPath = Path.Combine(desktop, "Play Schedule I (Gang Mod).url");
            File.WriteAllText(urlPath,
                "[InternetShortcut]\r\nURL=steam://rungameid/3164500\r\nIconIndex=0\r\nIconFile=" +
                Path.Combine(gameDir, "Schedule I.exe") + "\r\n");
        }

        private static void LaunchScheduleI()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "steam://rungameid/3164500",
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private static string FindSteamExe()
        {
            string steamPath = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamExe", null) as string;
            if (!string.IsNullOrEmpty(steamPath) && File.Exists(steamPath)) return steamPath;
            string p1 = @"C:\Program Files (x86)\Steam\steam.exe";
            if (File.Exists(p1)) return p1;
            string p2 = @"C:\Program Files\Steam\steam.exe";
            if (File.Exists(p2)) return p2;
            return null;
        }

        private static string FindScheduleIDirectory()
        {
            var candidates = new List<string>();
            string steamPath = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (!string.IsNullOrEmpty(steamPath))
                candidates.Add(steamPath.Replace('/', '\\'));

            candidates.Add(@"C:\Program Files (x86)\Steam");
            candidates.Add(@"C:\Program Files\Steam");

            var libraryPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string steamRoot in candidates)
            {
                if (!Directory.Exists(steamRoot)) continue;
                libraryPaths.Add(steamRoot);

                string vdf = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    string text = File.ReadAllText(vdf);
                    foreach (Match m in Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\""))
                    {
                        libraryPaths.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
                    }
                }
            }

            foreach (string lib in libraryPaths)
            {
                string gameDir = Path.Combine(lib, "steamapps", "common", "Schedule I");
                if (File.Exists(Path.Combine(gameDir, "Schedule I.exe")))
                    return gameDir;
            }
            return null;
        }

        private static void CopyDirectory(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);
            foreach (string file in Directory.GetFiles(sourceDir))
                File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), true);
            foreach (string dir in Directory.GetDirectories(sourceDir))
                CopyDirectory(dir, Path.Combine(destDir, Path.GetFileName(dir)));
        }

        private static bool HasDotNet6Runtime()
        {
            string baseDir = @"C:\Program Files\dotnet\shared\Microsoft.NETCore.App";
            if (!Directory.Exists(baseDir)) return false;
            foreach (string dir in Directory.GetDirectories(baseDir))
            {
                if (Path.GetFileName(dir).StartsWith("6.", StringComparison.Ordinal))
                    return true;
            }
            return false;
        }
    }
}
