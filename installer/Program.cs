using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GangModInstaller
{
    internal static class Program
    {
        public const string BundledVersion = "0.3.0";
        public const string VersionJsonUrl =
            "https://raw.githubusercontent.com/Jordan123456789097654/ScheduleI-GangMod/main/version.json";
        public const string AddonsJsonUrl =
            "https://raw.githubusercontent.com/Jordan123456789097654/ScheduleI-GangMod/main/Addons/addons.json";
        public const string AddonsRawBaseUrl =
            "https://raw.githubusercontent.com/Jordan123456789097654/ScheduleI-GangMod/main/Addons/";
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
            var updates = new List<string>();
            try
            {
                if (!string.IsNullOrEmpty(gameDir) && Directory.Exists(gameDir))
                {
                    string modsDir = Path.Combine(gameDir, "Mods");
                    string modConfigDir = Path.Combine(modsDir, "GangMod");
                    string verFile = Path.Combine(modConfigDir, "installed_version.txt");
                    string currentVer = File.Exists(verFile) ? File.ReadAllText(verFile).Trim() : BundledVersion;

                    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("ScheduleI-GangMod-Launcher/" + currentVer);

                    // 1. Check core GangMod.dll update
                    try
                    {
                        string json = await http.GetStringAsync(VersionJsonUrl);
                        using var doc = JsonDocument.Parse(json);
                        string remoteVer = doc.RootElement.TryGetProperty("version", out var v) ? v.GetString() : null;
                        string downloadUrl = doc.RootElement.TryGetProperty("downloadUrl", out var u) ? u.GetString() : null;
                        string changelog = doc.RootElement.TryGetProperty("changelog", out var cl) ? cl.GetString() : null;

                        if (!string.IsNullOrEmpty(remoteVer) &&
                            !string.IsNullOrEmpty(downloadUrl) &&
                            Version.TryParse(remoteVer, out var remote) &&
                            Version.TryParse(currentVer, out var current) &&
                            remote > current)
                        {
                            byte[] bytes = await http.GetByteArrayAsync(downloadUrl);
                            if (bytes.Length > 1024)
                            {
                                string dllPath = Path.Combine(modsDir, "GangMod.dll");
                                Directory.CreateDirectory(modsDir);
                                if (File.Exists(dllPath))
                                    File.Copy(dllPath, dllPath + ".bak", overwrite: true);
                                File.WriteAllBytes(dllPath, bytes);
                                Directory.CreateDirectory(modConfigDir);
                                File.WriteAllText(verFile, remoteVer);
                                updates.Add("GangMod updated: v" + currentVer + " -> v" + remoteVer +
                                            (string.IsNullOrEmpty(changelog) ? "" : "\n  Changelog: " + changelog));
                            }
                        }
                    }
                    catch { }

                    // 2. Check installed Community Addons against Addons/addons.json
                    try
                    {
                        string addonVerFile = Path.Combine(modConfigDir, "addon_versions.json");
                        var localAddonVers = File.Exists(addonVerFile)
                            ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(addonVerFile)) ?? new Dictionary<string, string>()
                            : new Dictionary<string, string>();

                        string addonsJson = await http.GetStringAsync(AddonsJsonUrl);
                        using var adoc = JsonDocument.Parse(addonsJson);
                        if (adoc.RootElement.ValueKind == JsonValueKind.Array)
                        {
                            bool changed = false;
                            foreach (var item in adoc.RootElement.EnumerateArray())
                            {
                                string file = item.TryGetProperty("file", out var f) ? f.GetString() : null;
                                string ver = item.TryGetProperty("version", out var v) ? v.GetString() : null;
                                if (string.IsNullOrEmpty(file) || string.IsNullOrEmpty(ver)) continue;

                                string installedPath = Path.Combine(modsDir, file);
                                if (!File.Exists(installedPath)) continue;

                                string curAddonVer = localAddonVers.TryGetValue(file, out var lv) ? lv : "0.0.0";
                                if (Version.TryParse(ver, out var rVer) &&
                                    Version.TryParse(curAddonVer, out var lVer) &&
                                    rVer > lVer)
                                {
                                    byte[] abytes = await http.GetByteArrayAsync(AddonsRawBaseUrl + Uri.EscapeDataString(file));
                                    if (abytes.Length > 512)
                                    {
                                        File.WriteAllBytes(installedPath, abytes);
                                        localAddonVers[file] = ver;
                                        changed = true;
                                        updates.Add("Addon updated: " + file + " -> v" + ver);
                                    }
                                }
                            }
                            if (changed)
                            {
                                Directory.CreateDirectory(modConfigDir);
                                File.WriteAllText(addonVerFile, JsonSerializer.Serialize(localAddonVers, new JsonSerializerOptions { WriteIndented = true }));
                            }
                        }
                    }
                    catch { }

                    if (updates.Count > 0)
                    {
                        WizardForm.WriteIntegrityManifest(gameDir);
                        MessageBox.Show(
                            string.Join("\n\n", updates),
                            "Schedule I Gang Mod — Updated",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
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
        public string File;
        public string Category;
        public string Version;
        public string Author;
        public string Description;
        public string DownloadUrl;
        public bool IsInstalled;

        public override string ToString()
        {
            string cat = string.IsNullOrEmpty(Category) ? "" : "[" + Category + "] ";
            string ver = string.IsNullOrEmpty(Version) ? "" : " v" + Version;
            string inst = IsInstalled ? " [INSTALLED]" : "";
            return cat + (Name ?? File) + ver + inst;
        }
    }

    internal enum SetupMode
    {
        InstallOrUpdate,
        RestoreBackup,
        Uninstall
    }

    internal sealed class WizardForm : Form
    {
        private const string MelonLoaderVersion = "v0.7.3";
        private const string MelonLoaderUrl = "https://github.com/LavaGang/MelonLoader/releases/download/v0.7.3/MelonLoader.x64.zip";
        private const string DotNet6DesktopUrl = "https://aka.ms/dotnet/6.0/windowsdesktop-runtime-win-x64.exe";

        private int _step;
        private SetupMode _mode = SetupMode.InstallOrUpdate;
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
        private RadioButton _rbRestore;
        private RadioButton _rbUninstall;
        private CheckBox _chkRemoveMelonLoader;

        // Step 1: Terms of Service & Credits
        private CheckBox _chkAcceptTerms;

        // Step 2: Game folder (and backup folder in Restore mode)
        private TextBox _gameDirBox;
        private Label _detectStatusLabel;
        private TextBox _backupDirBox;

        // Step 3: Options, Config & Addons
        private CheckBox _chkMelonLoader;
        private CheckBox _chkGangMod;
        private CheckBox _chkDesktopShortcut;
        private CheckBox _chkBackupSaves;
        private CheckBox _chkBackupGame;
        private CheckedListBox _addonsList;
        private Label _addonDescLabel;
        private Label _addonsStatus;
        private Button _btnInstallDotNet6;

        // Custom config values from Config Editor
        private float _cfgUnlockCash = 200f;
        private int _cfgRivals = 3;
        private int _cfgMembersCap = 30;
        private int _cfgWarEveryDays = 3;
        private float _cfgWarChance = 0.15f;
        private bool _hasCustomConfig;

        // Step 4: Progress
        private ProgressBar _progressBar;
        private TextBox _logBox;

        // Step 5: Finish
        private CheckBox _chkLaunchNow;
        private Label _finishSummary;

        private string _installedGameDir;

        public WizardForm()
        {
            Text = "Schedule I Gang Mod Setup";
            Size = new Size(760, 500);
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
                Width = 700,
                Height = 26,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold)
            };
            _subtitleLabel = new Label
            {
                Left = 20,
                Top = 38,
                Width = 700,
                Height = 20,
                ForeColor = Color.FromArgb(190, 205, 220)
            };
            _headerPanel.Controls.Add(_titleLabel);
            _headerPanel.Controls.Add(_subtitleLabel);

            _sidebarPanel = new Panel
            {
                Dock = DockStyle.Left,
                Width = 170,
                BackColor = Color.FromArgb(32, 44, 62),
                Padding = new Padding(12, 18, 8, 12)
            };
            string[] stepNames =
            {
                "1. Welcome",
                "2. Terms & Credits",
                "3. Game Folder",
                "4. Options & Addons",
                "5. Progress",
                "6. Finish"
            };
            for (int i = 0; i < stepNames.Length; i++)
            {
                _stepLabels[i] = new Label
                {
                    Left = 14,
                    Top = 22 + i * 32,
                    Width = 146,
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
            _backBtn = new Button { Text = "< Back", Width = 88, Height = 28, Left = 456, Top = 12 };
            _nextBtn = new Button { Text = "Next >", Width = 88, Height = 28, Left = 552, Top = 12 };
            _cancelBtn = new Button { Text = "Cancel", Width = 88, Height = 28, Left = 648, Top = 12 };

            _backBtn.Click += (_, _) =>
            {
                if (_step == 4 && _mode != SetupMode.InstallOrUpdate) ShowStep(2);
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
            _ = CheckInstallerSelfUpdateAsync();
        }

        private async Task CheckInstallerSelfUpdateAsync()
        {
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd("ScheduleI-GangMod-Installer/" + Program.BundledVersion);
                string json = await http.GetStringAsync(Program.VersionJsonUrl);
                using var doc = JsonDocument.Parse(json);
                string remoteVer = doc.RootElement.TryGetProperty("version", out var v) ? v.GetString() : null;
                string instUrl = doc.RootElement.TryGetProperty("installerUrl", out var iu) ? iu.GetString() : null;
                string changelog = doc.RootElement.TryGetProperty("changelog", out var cl) ? cl.GetString() : null;

                if (!string.IsNullOrEmpty(remoteVer) &&
                    Version.TryParse(remoteVer, out var rVer) &&
                    Version.TryParse(Program.BundledVersion, out var lVer) &&
                    rVer > lVer && !string.IsNullOrEmpty(instUrl))
                {
                    var res = MessageBox.Show(
                        this,
                        "A newer installer version (v" + remoteVer + ") is available!\n\n" +
                        (string.IsNullOrEmpty(changelog) ? "" : "Changelog: " + changelog + "\n\n") +
                        "Open download in your browser?",
                        "Installer Update Available",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Information);
                    if (res == DialogResult.Yes)
                    {
                        Process.Start(new ProcessStartInfo { FileName = instUrl, UseShellExecute = true });
                    }
                }
            }
            catch { }
        }

        private void ShowStep(int step)
        {
            _step = step;
            for (int i = 0; i < _stepLabels.Length; i++)
            {
                bool active = i == step;
                _stepLabels[i].ForeColor = active
                    ? Color.FromArgb(110, 230, 140)
                    : (i < step ? Color.White : Color.FromArgb(150, 165, 185));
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
            _subtitleLabel.Text = "Version " + Program.BundledVersion + " — Installer, Backup, Addon Manager & Uninstaller";

            var lbl = new Label
            {
                Left = 22,
                Top = 18,
                Width = 540,
                Height = 110,
                Text =
                    "This wizard installs, updates, restores, or uninstalls the Schedule I Gang Mod.\r\n\r\n" +
                    "Included features:\r\n" +
                    "  • Gang Board (F8), Territory Map (F9), Member Roles, Heat & Bribes, Rival AI\r\n" +
                    "  • Community Addons (GTA5-style Mod Menu, Vehicle Menu, Instant Grow/Mix, etc.)\r\n" +
                    "  • Integrity / tamper protection, full backups, & pre-launch auto-updater"
            };

            _rbInstall = new RadioButton
            {
                Left = 28,
                Top = 142,
                Width = 520,
                Height = 24,
                Checked = _mode == SetupMode.InstallOrUpdate,
                Text = "Install / Repair / Manage Addons & Config"
            };
            _rbRestore = new RadioButton
            {
                Left = 28,
                Top = 174,
                Width = 520,
                Height = 24,
                Checked = _mode == SetupMode.RestoreBackup,
                Text = "Restore Schedule I & Saves from a Backup (ScheduleI_Backup_*)"
            };
            _rbUninstall = new RadioButton
            {
                Left = 28,
                Top = 206,
                Width = 520,
                Height = 24,
                Checked = _mode == SetupMode.Uninstall,
                Text = "Uninstall Schedule I Gang Mod (removes GangMod.dll, launcher, and shortcut)"
            };

            _chkRemoveMelonLoader = new CheckBox
            {
                Left = 50,
                Top = 234,
                Width = 500,
                Height = 22,
                Enabled = _mode == SetupMode.Uninstall,
                Checked = false,
                Text = "Also remove MelonLoader (version.dll + MelonLoader\\) for 100% stock game"
            };

            _rbInstall.CheckedChanged += (_, _) =>
            {
                if (_rbInstall.Checked) { _mode = SetupMode.InstallOrUpdate; _chkRemoveMelonLoader.Enabled = false; }
            };
            _rbRestore.CheckedChanged += (_, _) =>
            {
                if (_rbRestore.Checked) { _mode = SetupMode.RestoreBackup; _chkRemoveMelonLoader.Enabled = false; }
            };
            _rbUninstall.CheckedChanged += (_, _) =>
            {
                if (_rbUninstall.Checked) { _mode = SetupMode.Uninstall; _chkRemoveMelonLoader.Enabled = true; }
            };

            _contentPanel.Controls.Add(lbl);
            _contentPanel.Controls.Add(_rbInstall);
            _contentPanel.Controls.Add(_rbRestore);
            _contentPanel.Controls.Add(_rbUninstall);
            _contentPanel.Controls.Add(_chkRemoveMelonLoader);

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
                Width = 540,
                Height = 230,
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
                    "2. RESTRICTIONS & ANTI-TAMPER POLICY\r\n" +
                    "--------------------------------------------------------------------\r\n" +
                    "You may NOT:\r\n" +
                    "  a) Sell, rent, lease, or monetize this Software or any bundled\r\n" +
                    "     runtime/loader (MelonLoader, Harmony, Il2CppInterop).\r\n" +
                    "  b) Tamper with, patch, or redistribute modified builds of\r\n" +
                    "     GangMod.dll or official addons. IntegrityGuard verifies file\r\n" +
                    "     hashes at startup against Mods\\GangMod\\integrity.json.\r\n" +
                    "  c) Remove or alter copyright, attribution, or license notices.\r\n" +
                    "  d) Use this Software in multiplayer lobbies without consent from\r\n" +
                    "     the host and participating players.\r\n\r\n" +
                    "3. COMMUNITY ADDONS DISCLAIMER\r\n" +
                    "--------------------------------------------------------------------\r\n" +
                    "Optional Community Addons listed in this installer are fetched from\r\n" +
                    "the repository's Addons/ directory and installed at your discretion.\r\n\r\n" +
                    "4. SAVE DATA, BACKUPS & GAME UPDATES\r\n" +
                    "--------------------------------------------------------------------\r\n" +
                    "GangMod stores per-save gang state in GangMod_Saves\\ and crash\r\n" +
                    "diagnostics in GangMod_CrashDumps\\latest-crash.txt. Always keep\r\n" +
                    "backups of your saves before installing or updating.\r\n\r\n" +
                    "5. DISCLAIMER OF WARRANTIES & LIMITATION OF LIABILITY\r\n" +
                    "--------------------------------------------------------------------\r\n" +
                    "THE SOFTWARE IS PROVIDED \"AS IS\", WITHOUT WARRANTY OF ANY KIND.\r\n" +
                    "IN NO EVENT SHALL THE AUTHORS OR CONTRIBUTORS BE LIABLE FOR ANY\r\n" +
                    "DAMAGES, SAVE LOSS, OR CRASHES ARISING FROM USE.\r\n\r\n" +
                    "6. TRADEMARKS & PRIVACY\r\n" +
                    "--------------------------------------------------------------------\r\n" +
                    "Schedule I is a trademark of TVGS. This mod is unofficial and not\r\n" +
                    "affiliated with TVGS, Valve, or Steam. Network requests are strictly\r\n" +
                    "limited to checking GitHub for updates/addons and downloading\r\n" +
                    "MelonLoader or .NET 6 when requested.\r\n\r\n" +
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
                Top = 254,
                Width = 540,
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
            _titleLabel.Text = _mode == SetupMode.RestoreBackup
                ? "Select Schedule I & Backup Folders"
                : "Select Schedule I Game Folder";
            _subtitleLabel.Text = "Choose the folder containing Schedule I.exe";

            string detected = _gameDirBox != null && !string.IsNullOrWhiteSpace(_gameDirBox.Text)
                ? _gameDirBox.Text
                : FindScheduleIDirectory() ?? "";

            var prompt = new Label
            {
                Left = 22,
                Top = 20,
                Width = 540,
                Height = 22,
                Text = "Schedule I installation folder:"
            };

            _gameDirBox = new TextBox
            {
                Left = 22,
                Top = 46,
                Width = 445,
                Text = detected
            };

            var browseBtn = new Button
            {
                Left = 475,
                Top = 44,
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
                Top = 80,
                Width = 540,
                Height = 36
            };

            _contentPanel.Controls.Add(prompt);
            _contentPanel.Controls.Add(_gameDirBox);
            _contentPanel.Controls.Add(browseBtn);
            _contentPanel.Controls.Add(_detectStatusLabel);

            if (_mode == SetupMode.RestoreBackup)
            {
                var bLbl = new Label
                {
                    Left = 22,
                    Top = 128,
                    Width = 540,
                    Height = 22,
                    Text = "Backup folder to restore (ScheduleI_Backup_*):"
                };

                string latestBackup = FindLatestBackupFolder(detected);
                _backupDirBox = new TextBox
                {
                    Left = 22,
                    Top = 154,
                    Width = 445,
                    Text = latestBackup ?? ""
                };

                var bBtn = new Button
                {
                    Left = 475,
                    Top = 152,
                    Width = 86,
                    Height = 25,
                    Text = "Browse..."
                };
                bBtn.Click += (_, _) =>
                {
                    using var dlg = new FolderBrowserDialog
                    {
                        Description = "Select a ScheduleI_Backup_* folder",
                        SelectedPath = Directory.Exists(_backupDirBox.Text) ? _backupDirBox.Text : ""
                    };
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                        _backupDirBox.Text = dlg.SelectedPath;
                };

                _backupDirBox.TextChanged += (_, _) => UpdateFolderStatus();
                _contentPanel.Controls.Add(bLbl);
                _contentPanel.Controls.Add(_backupDirBox);
                _contentPanel.Controls.Add(bBtn);
            }

            _gameDirBox.TextChanged += (_, _) => UpdateFolderStatus();
            UpdateFolderStatus();

            _backBtn.Enabled = true;
            _nextBtn.Text = _mode == SetupMode.Uninstall ? "Uninstall" : (_mode == SetupMode.RestoreBackup ? "Restore" : "Next >");
            _cancelBtn.Enabled = true;
        }

        private void UpdateFolderStatus()
        {
            string dir = (_gameDirBox.Text ?? "").Trim().Trim('"');
            bool valid = Directory.Exists(dir) && File.Exists(Path.Combine(dir, "Schedule I.exe"));

            if (_mode == SetupMode.RestoreBackup && _backupDirBox != null)
            {
                string bDir = (_backupDirBox.Text ?? "").Trim().Trim('"');
                bool bValid = Directory.Exists(bDir) &&
                              (Directory.Exists(Path.Combine(bDir, "GameFiles")) ||
                               Directory.Exists(Path.Combine(bDir, "ScheduleI_Saves")));
                _detectStatusLabel.ForeColor = (valid && bValid) ? Color.DarkGreen : Color.DarkRed;
                _detectStatusLabel.Text = !valid
                    ? "Schedule I.exe was not found in the game folder."
                    : (!bValid ? "Select a valid ScheduleI_Backup_* folder." : "Ready to restore backup.");
                _nextBtn.Enabled = valid && bValid;
                return;
            }

            _detectStatusLabel.ForeColor = valid ? Color.DarkGreen : Color.DarkRed;
            _detectStatusLabel.Text = valid
                ? "Schedule I.exe found! Ready to proceed."
                : "Schedule I.exe was not found in this folder. Please select the correct folder.";
            _nextBtn.Enabled = valid;
        }

        private void BuildOptionsAndAddonsStep()
        {
            _titleLabel.Text = "Options, Config & Community Addons";
            _subtitleLabel.Text = "Customize installation, tweak gangmod.json, and manage addons";

            _chkMelonLoader = new CheckBox
            {
                Left = 22,
                Top = 8,
                Width = 340,
                Height = 20,
                Checked = true,
                Text = "Install / Repair MelonLoader " + MelonLoaderVersion
            };

            _chkGangMod = new CheckBox
            {
                Left = 22,
                Top = 32,
                Width = 340,
                Height = 20,
                Checked = true,
                Text = "Install / Update GangMod.dll & config"
            };

            _chkDesktopShortcut = new CheckBox
            {
                Left = 22,
                Top = 56,
                Width = 360,
                Height = 20,
                Checked = true,
                Text = "Create Desktop shortcut (auto-updates & launches)"
            };

            _chkBackupSaves = new CheckBox
            {
                Left = 22,
                Top = 80,
                Width = 360,
                Height = 20,
                Checked = true,
                Text = "Back up GangMod_Saves before updating"
            };

            _chkBackupGame = new CheckBox
            {
                Left = 22,
                Top = 104,
                Width = 360,
                Height = 20,
                Checked = false,
                Text = "Back up current Schedule I files & game saves"
            };

            bool hasNet6 = HasDotNet6Runtime();
            _btnInstallDotNet6 = new Button
            {
                Left = 392,
                Top = 10,
                Width = 170,
                Height = 28,
                Enabled = !hasNet6,
                Text = hasNet6 ? ".NET 6 Runtime: OK" : "Install .NET 6 Runtime"
            };
            _btnInstallDotNet6.Click += async (_, _) => await InstallDotNet6Async();

            var btnConfig = new Button
            {
                Left = 392,
                Top = 44,
                Width = 170,
                Height = 28,
                Text = "Edit gangmod.json..."
            };
            btnConfig.Click += (_, _) => OpenConfigEditor();

            var btnUninstallAddons = new Button
            {
                Left = 392,
                Top = 78,
                Width = 170,
                Height = 24,
                Text = "Uninstall Checked Addons"
            };
            btnUninstallAddons.Click += (_, _) => UninstallCheckedAddons();

            string curGameDir = (_gameDirBox?.Text ?? "").Trim().Trim('"');
            bool hasBak = File.Exists(Path.Combine(curGameDir, "Mods", "GangMod.dll.bak"));
            var btnRollback = new Button
            {
                Left = 392,
                Top = 104,
                Width = 170,
                Height = 24,
                Enabled = hasBak,
                Text = "Rollback GangMod.dll"
            };
            btnRollback.Click += (_, _) => RollbackGangMod(curGameDir, btnRollback);

            var addonsLbl = new Label
            {
                Left = 22,
                Top = 132,
                Width = 380,
                Height = 20,
                Text = "Community Addons (select to install, click to view details):"
            };

            var refreshBtn = new Button
            {
                Left = 476,
                Top = 128,
                Width = 86,
                Height = 22,
                Text = "Refresh"
            };
            refreshBtn.Click += async (_, _) => await LoadCommunityAddonsAsync();

            _addonsList = new CheckedListBox
            {
                Left = 22,
                Top = 154,
                Width = 540,
                Height = 82,
                CheckOnClick = false
            };
            _addonsList.SelectedIndexChanged += (_, _) =>
            {
                if (_addonsList.SelectedItem is AddonEntry entry)
                {
                    _addonDescLabel.Text =
                        (string.IsNullOrEmpty(entry.Author) ? "" : "By " + entry.Author + " — ") +
                        (string.IsNullOrEmpty(entry.Description) ? entry.File : entry.Description);
                }
            };

            _addonDescLabel = new Label
            {
                Left = 22,
                Top = 240,
                Width = 540,
                Height = 32,
                ForeColor = Color.FromArgb(40, 60, 90),
                Text = "Click an addon above to view its description."
            };

            _addonsStatus = new Label
            {
                Left = 22,
                Top = 274,
                Width = 540,
                Height = 20,
                ForeColor = Color.DimGray,
                Text = "Checking GitHub Addons/..."
            };

            _contentPanel.Controls.Add(_chkMelonLoader);
            _contentPanel.Controls.Add(_chkGangMod);
            _contentPanel.Controls.Add(_chkDesktopShortcut);
            _contentPanel.Controls.Add(_chkBackupSaves);
            _contentPanel.Controls.Add(_chkBackupGame);
            _contentPanel.Controls.Add(_btnInstallDotNet6);
            _contentPanel.Controls.Add(btnConfig);
            _contentPanel.Controls.Add(btnUninstallAddons);
            _contentPanel.Controls.Add(btnRollback);
            _contentPanel.Controls.Add(addonsLbl);
            _contentPanel.Controls.Add(refreshBtn);
            _contentPanel.Controls.Add(_addonsList);
            _contentPanel.Controls.Add(_addonDescLabel);
            _contentPanel.Controls.Add(_addonsStatus);

            _backBtn.Enabled = true;
            _nextBtn.Enabled = true;
            _nextBtn.Text = "Install";
            _cancelBtn.Enabled = true;

            _ = LoadCommunityAddonsAsync();
        }

        private void OpenConfigEditor()
        {
            using var dlg = new Form
            {
                Text = "Edit gangmod.json Settings",
                Size = new Size(360, 270),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false
            };

            var nUnlock = new NumericUpDown { Left = 200, Top = 20, Width = 120, Minimum = 0, Maximum = 100000, Value = (decimal)_cfgUnlockCash };
            var nRivals = new NumericUpDown { Left = 200, Top = 54, Width = 120, Minimum = 1, Maximum = 15, Value = _cfgRivals };
            var nCap = new NumericUpDown { Left = 200, Top = 88, Width = 120, Minimum = 5, Maximum = 200, Value = _cfgMembersCap };
            var nDays = new NumericUpDown { Left = 200, Top = 122, Width = 120, Minimum = 1, Maximum = 30, Value = _cfgWarEveryDays };
            var nChance = new NumericUpDown { Left = 200, Top = 156, Width = 120, DecimalPlaces = 2, Increment = 0.05m, Minimum = 0, Maximum = 1, Value = (decimal)_cfgWarChance };

            dlg.Controls.Add(new Label { Left = 20, Top = 22, Width = 170, Text = "Unlock Cash Threshold ($):" });
            dlg.Controls.Add(new Label { Left = 20, Top = 56, Width = 170, Text = "Rival Gang Count:" });
            dlg.Controls.Add(new Label { Left = 20, Top = 90, Width = 170, Text = "Members Cap:" });
            dlg.Controls.Add(new Label { Left = 20, Top = 124, Width = 170, Text = "Turf War Every (Days):" });
            dlg.Controls.Add(new Label { Left = 20, Top = 158, Width = 170, Text = "Random War Chance (0-1):" });
            dlg.Controls.AddRange(new Control[] { nUnlock, nRivals, nCap, nDays, nChance });

            var okBtn = new Button { Text = "Save", Left = 160, Top = 195, Width = 75, DialogResult = DialogResult.OK };
            var cancelBtn = new Button { Text = "Cancel", Left = 245, Top = 195, Width = 75, DialogResult = DialogResult.Cancel };
            dlg.Controls.Add(okBtn);
            dlg.Controls.Add(cancelBtn);
            dlg.AcceptButton = okBtn;

            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _cfgUnlockCash = (float)nUnlock.Value;
                _cfgRivals = (int)nRivals.Value;
                _cfgMembersCap = (int)nCap.Value;
                _cfgWarEveryDays = (int)nDays.Value;
                _cfgWarChance = (float)nChance.Value;
                _hasCustomConfig = true;
            }
        }

        private void RollbackGangMod(string gameDir, Button btn)
        {
            string dllPath = Path.Combine(gameDir, "Mods", "GangMod.dll");
            string bakPath = dllPath + ".bak";
            if (!File.Exists(bakPath))
            {
                MessageBox.Show(this, "No GangMod.dll.bak found to roll back.", "Rollback", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            File.Copy(bakPath, dllPath, overwrite: true);
            WriteIntegrityManifest(gameDir);
            btn.Enabled = false;
            MessageBox.Show(this, "Restored previous GangMod.dll from GangMod.dll.bak.", "Rollback Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void UninstallCheckedAddons()
        {
            if (_addonsList == null) return;
            string gameDir = (_gameDirBox.Text ?? "").Trim().Trim('"');
            string modsDir = Path.Combine(gameDir, "Mods");
            int removed = 0;

            foreach (var obj in _addonsList.CheckedItems)
            {
                if (obj is not AddonEntry addon || string.IsNullOrEmpty(addon.File)) continue;
                string path = Path.Combine(modsDir, addon.File);
                if (File.Exists(path))
                {
                    File.Delete(path);
                    addon.IsInstalled = false;
                    removed++;
                }
            }

            if (removed > 0)
            {
                WriteIntegrityManifest(gameDir);
                _addonsList.Refresh();
                MessageBox.Show(this, "Removed " + removed + " addon(s) from Mods\\.", "Addons Uninstalled",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(this, "Check one or more [INSTALLED] addons first.", "Nothing Removed",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private async Task LoadCommunityAddonsAsync()
        {
            if (_addonsList == null || _addonsStatus == null) return;
            _addonsList.Items.Clear();
            _addonsStatus.Text = "Loading addons from GitHub...";

            string gameDir = (_gameDirBox?.Text ?? "").Trim().Trim('"');
            string modsDir = Path.Combine(gameDir, "Mods");

            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd("ScheduleI-GangMod-Installer/1.0");

                try
                {
                    string manifestJson = await http.GetStringAsync(Program.AddonsJsonUrl);
                    using var doc = JsonDocument.Parse(manifestJson);
                    if (doc.RootElement.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in doc.RootElement.EnumerateArray())
                        {
                            string file = item.TryGetProperty("file", out var f) ? f.GetString() : null;
                            if (string.IsNullOrEmpty(file)) continue;
                            bool installed = File.Exists(Path.Combine(modsDir, file));
                            _addonsList.Items.Add(new AddonEntry
                            {
                                Name = item.TryGetProperty("name", out var n) ? n.GetString() : file,
                                File = file,
                                Category = item.TryGetProperty("category", out var c) ? c.GetString() : "",
                                Version = item.TryGetProperty("version", out var v) ? v.GetString() : "",
                                Author = item.TryGetProperty("author", out var a) ? a.GetString() : "",
                                Description = item.TryGetProperty("description", out var d) ? d.GetString() : "",
                                DownloadUrl = Program.AddonsRawBaseUrl + Uri.EscapeDataString(file),
                                IsInstalled = installed
                            }, false);
                        }
                    }
                }
                catch
                {
                    // Fallback to GitHub Contents API if addons.json isn't present
                    string json = await http.GetStringAsync(Program.AddonsApiUrl);
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in doc.RootElement.EnumerateArray())
                        {
                            string name = item.TryGetProperty("name", out var n) ? n.GetString() : null;
                            string url = item.TryGetProperty("download_url", out var d) ? d.GetString() : null;
                            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(url)) continue;
                            if (name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                                name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                            {
                                bool installed = File.Exists(Path.Combine(modsDir, name));
                                _addonsList.Items.Add(new AddonEntry
                                {
                                    Name = name,
                                    File = name,
                                    DownloadUrl = url,
                                    IsInstalled = installed
                                }, false);
                            }
                        }
                    }
                }

                _addonsStatus.Text = _addonsList.Items.Count > 0
                    ? "Found " + _addonsList.Items.Count + " community addon(s). Check boxes to install."
                    : "No community addons found in Addons/.";
            }
            catch
            {
                _addonsStatus.Text = "Could not reach GitHub Addons/ (check internet connection).";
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
            _titleLabel.Text = _mode == SetupMode.Uninstall ? "Uninstalling..." :
                (_mode == SetupMode.RestoreBackup ? "Restoring Backup..." : "Installing...");
            _subtitleLabel.Text = "Please wait while operations complete";

            _progressBar = new ProgressBar
            {
                Left = 22,
                Top = 20,
                Width = 540,
                Height = 24,
                Minimum = 0,
                Maximum = 100
            };

            _logBox = new TextBox
            {
                Left = 22,
                Top = 56,
                Width = 540,
                Height = 215,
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

            if (_mode == SetupMode.Uninstall) _ = RunUninstallAsync();
            else if (_mode == SetupMode.RestoreBackup) _ = RunRestoreAsync();
            else _ = RunInstallAsync();
        }

        private void BuildFinishStep()
        {
            _titleLabel.Text = _mode == SetupMode.Uninstall ? "Uninstall Complete" :
                (_mode == SetupMode.RestoreBackup ? "Backup Restored" : "Installation Complete");
            _subtitleLabel.Text = "Operation finished successfully";

            _finishSummary = new Label
            {
                Left = 22,
                Top = 24,
                Width = 540,
                Height = 100,
                Text = _mode == SetupMode.Uninstall
                    ? "Schedule I Gang Mod was removed from:\r\n" + _installedGameDir + "\r\n\r\nYour save backups in GangMod_Saves\\ were kept."
                    : (_mode == SetupMode.RestoreBackup
                        ? "Backup restored to:\r\n" + _installedGameDir + "\r\n\r\nGame files and saves have been restored."
                        : "Schedule I Gang Mod has been installed to:\r\n" + _installedGameDir + "\r\n\r\nControls: F8 = Gang Board | F9 = Territory Map | F5 = Mod Menu (if installed).")
            };

            _contentPanel.Controls.Add(_finishSummary);

            if (_mode != SetupMode.Uninstall)
            {
                _chkLaunchNow = new CheckBox
                {
                    Left = 22,
                    Top = 138,
                    Width = 540,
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
                Width = 185,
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
                if (_mode != SetupMode.Uninstall && _chkLaunchNow != null && _chkLaunchNow.Checked)
                    LaunchScheduleI();
                Close();
                return;
            }

            if (_step == 2 && _mode != SetupMode.InstallOrUpdate)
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

        private async Task RunRestoreAsync()
        {
            try
            {
                string gameDir = _gameDirBox.Text.Trim().Trim('"');
                string backupDir = _backupDirBox.Text.Trim().Trim('"');
                _installedGameDir = gameDir;

                string gameFiles = Path.Combine(backupDir, "GameFiles");
                if (Directory.Exists(gameFiles))
                {
                    Log("Restoring game files from " + gameFiles + "...");
                    await Task.Run(() => CopyDirectory(gameFiles, gameDir));
                }
                SetProgress(60);

                string saves = Path.Combine(backupDir, "ScheduleI_Saves");
                if (Directory.Exists(saves))
                {
                    string appDataSaves = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                        "AppData", "LocalLow", "TVGS", "Schedule I");
                    Log("Restoring Schedule I saves...");
                    await Task.Run(() => CopyDirectory(saves, appDataSaves));
                }
                SetProgress(100);
                Log("Restore complete.");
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

        private async Task RunUninstallAsync()
        {
            try
            {
                string gameDir = _gameDirBox.Text.Trim().Trim('"');
                _installedGameDir = gameDir;

                Log("Removing GangMod.dll...");
                string dll = Path.Combine(gameDir, "Mods", "GangMod.dll");
                if (File.Exists(dll)) File.Delete(dll);
                SetProgress(35);

                Log("Removing Mods\\GangMod\\...");
                string modDir = Path.Combine(gameDir, "Mods", "GangMod");
                if (Directory.Exists(modDir)) Directory.Delete(modDir, recursive: true);
                SetProgress(55);

                if (_chkRemoveMelonLoader != null && _chkRemoveMelonLoader.Checked)
                {
                    Log("Removing MelonLoader (version.dll + MelonLoader\\)...");
                    string vDll = Path.Combine(gameDir, "version.dll");
                    if (File.Exists(vDll)) File.Delete(vDll);
                    string mlDir = Path.Combine(gameDir, "MelonLoader");
                    if (Directory.Exists(mlDir)) Directory.Delete(mlDir, recursive: true);
                }
                SetProgress(75);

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
                        if (File.Exists(src)) File.Copy(src, Path.Combine(gameFilesOut, fname), true);
                    }
                    foreach (string sub in new[] { "Mods", "UserData" })
                    {
                        string srcSub = Path.Combine(gameDir, sub);
                        if (Directory.Exists(srcSub)) CopyDirectory(srcSub, Path.Combine(gameFilesOut, sub));
                    }

                    string appDataSaves = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                        "AppData", "LocalLow", "TVGS", "Schedule I");
                    if (Directory.Exists(appDataSaves))
                        CopyDirectory(appDataSaves, Path.Combine(fullBackup, "ScheduleI_Saves"));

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
                    if (_hasCustomConfig)
                    {
                        string customJson = JsonSerializer.Serialize(new
                        {
                            unlockCashThreshold = _cfgUnlockCash,
                            rivalGangCount = _cfgRivals,
                            membersCap = _cfgMembersCap,
                            raidFailure = new { loseMembersChance = 0.4, loseCashChance = 0.4, loseTurfChance = 0.2 },
                            turfWars = new { scheduledEveryDays = _cfgWarEveryDays, randomChancePerDay = _cfgWarChance },
                            ambush = new { chancePerTrip = 0.05, avoidChance = 0.3 },
                            backdoorDeal = new { exposureChance = 0.25, exposedBy = "rival" },
                            randomEvents = new { chancePerDay = 0.2 },
                            safehouse = new { defenseBonus = 0.15 }
                        }, new JsonSerializerOptions { WriteIndented = true });
                        File.WriteAllText(userConfigPath, customJson);
                        Log("Saved custom gangmod.json settings.");
                    }
                    else if (!File.Exists(userConfigPath))
                    {
                        ExtractResource("gangmod.json", userConfigPath, overwrite: false);
                    }

                    Log("GangMod.dll installed.");
                }
                SetProgress(65);

                if (_addonsList != null && _addonsList.CheckedItems.Count > 0)
                {
                    string modsDir = Path.Combine(gameDir, "Mods");
                    Directory.CreateDirectory(modsDir);
                    using var http = new HttpClient();
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("ScheduleI-GangMod-Installer/1.0");

                    string modConfigDir = Path.Combine(modsDir, "GangMod");
                    string addonVerFile = Path.Combine(modConfigDir, "addon_versions.json");
                    var addonVers = File.Exists(addonVerFile)
                        ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(addonVerFile)) ?? new Dictionary<string, string>()
                        : new Dictionary<string, string>();

                    foreach (var obj in _addonsList.CheckedItems)
                    {
                        if (obj is not AddonEntry addon) continue;
                        string fileName = addon.File ?? addon.Name;
                        Log("Downloading addon: " + fileName + "...");
                        byte[] data = await http.GetByteArrayAsync(addon.DownloadUrl);
                        if (fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                        {
                            string tmpZip = Path.Combine(Path.GetTempPath(), fileName);
                            File.WriteAllBytes(tmpZip, data);
                            ZipFile.ExtractToDirectory(tmpZip, modsDir, overwriteFiles: true);
                            try { File.Delete(tmpZip); } catch { }
                        }
                        else
                        {
                            File.WriteAllBytes(Path.Combine(modsDir, fileName), data);
                        }
                        addonVers[fileName] = string.IsNullOrEmpty(addon.Version) ? "1.0.0" : addon.Version;
                        Log("Installed addon: " + fileName);
                    }
                    Directory.CreateDirectory(modConfigDir);
                    File.WriteAllText(addonVerFile, JsonSerializer.Serialize(addonVers, new JsonSerializerOptions { WriteIndented = true }));
                }
                SetProgress(85);

                WriteIntegrityManifest(gameDir);
                Log("Integrity manifest written (anti-tamper active).");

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

        public static void WriteIntegrityManifest(string gameDir)
        {
            string modsDir = Path.Combine(gameDir, "Mods");
            string modConfigDir = Path.Combine(modsDir, "GangMod");
            Directory.CreateDirectory(modConfigDir);

            var files = new Dictionary<string, string>();
            string coreDll = Path.Combine(modsDir, "GangMod.dll");
            if (File.Exists(coreDll))
                files["GangMod.dll"] = ComputeSha256(coreDll);

            foreach (string file in Directory.GetFiles(modsDir, "*.dll"))
            {
                string name = Path.GetFileName(file);
                if (!files.ContainsKey(name))
                    files[name] = ComputeSha256(file);
            }

            string json = JsonSerializer.Serialize(new
            {
                generatedAt = DateTime.UtcNow.ToString("o"),
                files
            }, new JsonSerializerOptions { WriteIndented = true });

            File.WriteAllText(Path.Combine(modConfigDir, "integrity.json"), json);
        }

        private static string ComputeSha256(string filePath)
        {
            using var sha = SHA256.Create();
            using var stream = File.OpenRead(filePath);
            byte[] hash = sha.ComputeHash(stream);
            var sb = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash)
                sb.Append(b.ToString("x2"));
            return sb.ToString();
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
                        libraryPaths.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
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

        private static string FindLatestBackupFolder(string gameDir)
        {
            if (string.IsNullOrEmpty(gameDir) || !Directory.Exists(gameDir)) return null;
            string parent = Directory.GetParent(gameDir)?.FullName;
            if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent)) return null;

            string latest = null;
            foreach (string dir in Directory.GetDirectories(parent, "ScheduleI_Backup_*"))
                latest = dir;
            return latest;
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
