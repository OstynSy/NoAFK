using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Leo
{
    /// <summary>
    /// Persisted user settings, stored as simple key=value pairs in %APPDATA%\Leo\settings.cfg.
    /// </summary>
    internal static class Settings
    {
        public const bool DefaultAutoStartEnabled = true;
        public const int DefaultAutoStartHour = 8;
        public const int DefaultAutoStartMinute = 45;

        public static bool AutoStartEnabled = DefaultAutoStartEnabled;
        public static int AutoStartHour = DefaultAutoStartHour;
        public static int AutoStartMinute = DefaultAutoStartMinute;

        private static string GetPath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Leo");
            return Path.Combine(dir, "settings.cfg");
        }

        public static void Load()
        {
            try
            {
                string path = GetPath();
                if (!File.Exists(path)) return;

                foreach (string rawLine in File.ReadAllLines(path))
                {
                    string line = rawLine.Trim();
                    int separator = line.IndexOf('=');
                    if (line.Length == 0 || line.StartsWith("#") || separator < 0) continue;

                    string key = line.Substring(0, separator).Trim();
                    string value = line.Substring(separator + 1).Trim();

                    if (key == "auto_start_enabled")
                    {
                        string lowered = value.ToLowerInvariant();
                        AutoStartEnabled = lowered == "1" || lowered == "true"
                            || lowered == "yes" || lowered == "on";
                    }
                    else if (key == "auto_start_time")
                    {
                        int hour, minute;
                        if (TryParseTime(value, out hour, out minute))
                        {
                            AutoStartHour = hour;
                            AutoStartMinute = minute;
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Unreadable settings simply fall back to the defaults
            }
        }

        public static void Save()
        {
            try
            {
                string path = GetPath();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllLines(path, new string[]
                {
                    "# Leo settings",
                    "auto_start_enabled=" + (AutoStartEnabled ? "true" : "false"),
                    string.Format("auto_start_time={0:00}:{1:00}", AutoStartHour, AutoStartMinute)
                });
            }
            catch (Exception)
            {
                // Saving is best effort; the running session keeps its values
            }
        }

        public static bool TryParseTime(string value, out int hour, out int minute)
        {
            hour = 0;
            minute = 0;
            if (string.IsNullOrEmpty(value)) return false;

            string[] parts = value.Split(':');
            if (parts.Length != 2) return false;
            if (!int.TryParse(parts[0].Trim(), out hour)) return false;
            if (!int.TryParse(parts[1].Trim(), out minute)) return false;

            return hour >= 0 && hour <= 23 && minute >= 0 && minute <= 59;
        }
    }

    public enum JigglerState
    {
        Idle,
        Waiting,
        Jiggling
    }

    public class JigglerButton : Control
    {
        private bool _isHovered = false;
        private bool _isActive = false;
        private JigglerState _state = JigglerState.Idle;
        private int _pulsePhase = 0;
        private int _timeLeft = 0;

        public int TimeLeft
        {
            get { return _timeLeft; }
            set { _timeLeft = value; Invalidate(); }
        }

        // Catppuccin Mocha Colors
        private static readonly Color ColorBg = Color.FromArgb(30, 30, 46);
        private static readonly Color ColorTextMuted = Color.FromArgb(166, 173, 200);
        private static readonly Color ColorText = Color.FromArgb(205, 214, 244);
        private static readonly Color ColorPrimary = Color.FromArgb(180, 190, 254);
        private static readonly Color ColorSuccess = Color.FromArgb(166, 227, 161);
        private static readonly Color ColorSurface = Color.FromArgb(49, 50, 68);
        private static readonly Color ColorSurfaceHover = Color.FromArgb(69, 71, 90);

        public bool IsActive
        {
            get { return _isActive; }
            set { _isActive = value; Invalidate(); }
        }

        public JigglerState State
        {
            get { return _state; }
            set { _state = value; Invalidate(); }
        }

        public int PulsePhase
        {
            get { return _pulsePhase; }
            set { _pulsePhase = value; Invalidate(); }
        }

        public JigglerButton()
        {
            this.Size = new Size(160, 160);
            this.DoubleBuffered = true;
            this.Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _isHovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _isHovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            // Clear background
            using (var bgBrush = new SolidBrush(ColorBg))
            {
                g.FillRectangle(bgBrush, this.ClientRectangle);
            }

            Color baseColor = ColorPrimary;
            Color outlineColor = ColorSurface;
            Color textColor = ColorTextMuted;
            string textStr = "START";
            string subtextStr = "OFF";

            if (_isActive)
            {
                baseColor = _state == JigglerState.Jiggling ? ColorSuccess : ColorPrimary;
                outlineColor = baseColor;
                textColor = baseColor;
                if (_state == JigglerState.Waiting)
                {
                    textStr = string.Format("{0}s", _timeLeft);
                    subtextStr = "STOP";
                }
                else
                {
                    textStr = "SYNCING";
                    subtextStr = string.Format("{0}s", _timeLeft);
                }

                // Glow ring if hovered and active
                if (_isHovered)
                {
                    using (var glowPen = new Pen(outlineColor, 8))
                    {
                        g.DrawEllipse(glowPen, 12, 12, 136, 136);
                    }
                }

                // Pulsing ring
                double offset = Math.Abs(10 - _pulsePhase) / 2.0;
                float pulseOffset = (float)offset;
                using (var pulsePen = new Pen(baseColor, 2))
                {
                    g.DrawEllipse(pulsePen, 20 - pulseOffset, 20 - pulseOffset, 120 + 2 * pulseOffset, 120 + 2 * pulseOffset);
                }
            }
            else
            {
                outlineColor = _isHovered ? ColorSurfaceHover : ColorSurface;
                textColor = _isHovered ? ColorText : ColorTextMuted;
                textStr = "START";
                subtextStr = "OFF";

                if (_isHovered)
                {
                    using (var hoverBgBrush = new SolidBrush(ColorSurface))
                    {
                        g.FillEllipse(hoverBgBrush, 15, 15, 130, 130);
                    }
                }
            }

            // Draw main circle
            using (var outlinePen = new Pen(outlineColor, 4))
            {
                g.DrawEllipse(outlinePen, 20, 20, 120, 120);
            }

            // Draw texts
            using (var textFont = new Font("Segoe UI", 18, FontStyle.Bold))
            using (var subtextFont = new Font("Segoe UI", 8, FontStyle.Bold))
            using (var textBrush = new SolidBrush(textColor))
            using (var subtextBrush = new SolidBrush(_isActive ? outlineColor : ColorTextMuted))
            {
                SizeF textSize = g.MeasureString(textStr, textFont);
                SizeF subtextSize = g.MeasureString(subtextStr, subtextFont);

                g.DrawString(textStr, textFont, textBrush, (160 - textSize.Width) / 2, 72 - textSize.Height / 2);
                g.DrawString(subtextStr, subtextFont, subtextBrush, (160 - subtextSize.Width) / 2, 96 - subtextSize.Height / 2);
            }
        }
    }

    public class MainForm : Form
    {
        // Win32 API to simulate mouse movements
        [DllImport("user32.dll")]
        private static extern void mouse_event(int dwFlags, int dx, int dy, int dwData, int dwExtraInfo);

        private const int MOUSEEVENTF_MOVE = 0x0001;

        // Catppuccin Mocha Colors
        private static readonly Color ColorBg = Color.FromArgb(30, 30, 46);
        private static readonly Color ColorCard = Color.FromArgb(24, 24, 37);
        private static readonly Color ColorTextMuted = Color.FromArgb(166, 173, 200);
        private static readonly Color ColorText = Color.FromArgb(205, 214, 244);
        private static readonly Color ColorPrimary = Color.FromArgb(180, 190, 254);
        private static readonly Color ColorSuccess = Color.FromArgb(166, 227, 161);
        private static readonly Color ColorDanger = Color.FromArgb(243, 139, 168);
        private static readonly Color ColorSurface = Color.FromArgb(49, 50, 68);

        // GUI controls
        private Label titleLabel;
        private Label subtitleLabel;
        private JigglerButton jigglerButton;
        private Panel cardPanel;
        private Label statusTitleLabel;
        private Label statusValueLabel;
        private Panel dividerPanel;
        private Label infoLabel;
        private Label timerLabel;
        private Panel autoStartPanel;
        private Label autoStartTitleLabel;
        private CheckBox autoStartCheckBox;
        private Label autoStartTimeLabel;
        private NumericUpDown hourInput;
        private NumericUpDown minuteInput;
        private Label autoStartHintLabel;
        private Button updateButton;
        private Button settingsButton;
        private Label updateStatusLabel;

        // State
        private bool _isActive = false;
        private JigglerState _state = JigglerState.Idle;
        private int _timeLeft = 0;
        private Thread _jigglerThread;
        private System.Windows.Forms.Timer _pulseTimer;
        private System.Windows.Forms.Timer _scheduleTimer;
        private DateTime _lastScheduleCheck;
        private bool _autoStartPanelVisible = false;
        private bool _updateInProgress = false;

        public MainForm()
        {
            Settings.Load();
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.ClientSize = new Size(360, 535);
            this.BackColor = ColorBg;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.Text = "Leo - Connection Monitor";
            this.StartPosition = FormStartPosition.CenterScreen;
            // App icon from file
            string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "icon.png");
            if (File.Exists(iconPath))
            {
                try
                {
                    var bmp = new Bitmap(iconPath);
                    this.Icon = Icon.FromHandle(new Bitmap(bmp, new Size(32, 32)).GetHicon());

                    var picBox = new PictureBox
                    {
                        Image = new Bitmap(bmp, new Size(60, 60)),
                        Left = (360 - 60) / 2,
                        Top = 10,
                        Width = 60,
                        Height = 60,
                        BackColor = ColorBg,
                        SizeMode = PictureBoxSizeMode.StretchImage
                    };
                    picBox.DoubleClick += (s, e) => ToggleAutoStartPanel();
                    this.Controls.Add(picBox);
                }
                catch { }
            }

            // Title
            titleLabel = new Label
            {
                Text = "LEO",
                Font = new Font("Segoe UI", 18, FontStyle.Bold),
                ForeColor = ColorPrimary,
                TextAlign = ContentAlignment.MiddleCenter,
                Left = 0,
                Top = 65,
                Width = 360,
                Height = 30
            };
            // Double clicking the title reveals the hidden scheduled start settings
            titleLabel.DoubleClick += (s, e) => ToggleAutoStartPanel();
            this.Controls.Add(titleLabel);

            // Subtitle
            subtitleLabel = new Label
            {
                Text = "Real-time network connection monitoring",
                Font = new Font("Segoe UI", 9),
                ForeColor = ColorTextMuted,
                TextAlign = ContentAlignment.MiddleCenter,
                Left = 0,
                Top = 97,
                Width = 360,
                Height = 18
            };
            this.Controls.Add(subtitleLabel);

            // Jiggler Button
            jigglerButton = new JigglerButton
            {
                Left = (360 - 160) / 2,
                Top = 122,
                Width = 160,
                Height = 160
            };
            jigglerButton.Click += (s, e) => OnButtonClick();
            this.Controls.Add(jigglerButton);

            // Card Panel
            cardPanel = new Panel
            {
                BackColor = ColorCard,
                Left = 20,
                Top = 320,
                Width = 320,
                Height = 130
            };
            this.Controls.Add(cardPanel);

            // Status Title
            statusTitleLabel = new Label
            {
                Text = "CONNECTION STATUS",
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                ForeColor = ColorTextMuted,
                TextAlign = ContentAlignment.MiddleLeft,
                Left = 15,
                Top = 15,
                Width = 200,
                Height = 15
            };
            cardPanel.Controls.Add(statusTitleLabel);

            // Status Value
            statusValueLabel = new Label
            {
                Text = "Standby",
                Font = new Font("Segoe UI", 16, FontStyle.Bold),
                ForeColor = ColorDanger,
                TextAlign = ContentAlignment.MiddleLeft,
                Left = 15,
                Top = 32,
                Width = 290,
                Height = 30
            };
            cardPanel.Controls.Add(statusValueLabel);

            // Divider Line
            dividerPanel = new Panel
            {
                BackColor = ColorSurface,
                Left = 15,
                Top = 72,
                Width = 290,
                Height = 1
            };
            cardPanel.Controls.Add(dividerPanel);

            // Info Label
            infoLabel = new Label
            {
                Text = "Poll: 60s  |  Ping: 10s",
                Font = new Font("Segoe UI", 9),
                ForeColor = ColorTextMuted,
                TextAlign = ContentAlignment.MiddleLeft,
                Left = 15,
                Top = 82,
                Width = 200,
                Height = 20
            };
            cardPanel.Controls.Add(infoLabel);

            // Timer Label
            timerLabel = new Label
            {
                Text = "--",
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorPrimary,
                TextAlign = ContentAlignment.MiddleRight,
                Left = 200,
                Top = 82,
                Width = 105,
                Height = 20
            };
            cardPanel.Controls.Add(timerLabel);

            // Update Row
            updateButton = new Button
            {
                Text = "Check for updates",
                Font = new Font("Segoe UI", 9),
                ForeColor = ColorText,
                BackColor = ColorSurface,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Left = 20,
                Top = 465,
                Width = 150,
                Height = 30
            };
            updateButton.FlatAppearance.BorderSize = 0;
            updateButton.Click += (s, e) => CheckForUpdates();
            this.Controls.Add(updateButton);

            settingsButton = new Button
            {
                Text = "Settings",
                Font = new Font("Segoe UI", 9),
                ForeColor = ColorText,
                BackColor = ColorSurface,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Left = 178,
                Top = 465,
                Width = 110,
                Height = 30
            };
            settingsButton.FlatAppearance.BorderSize = 0;
            settingsButton.Click += (s, e) => ToggleAutoStartPanel();
            this.Controls.Add(settingsButton);

            updateStatusLabel = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 8),
                ForeColor = ColorTextMuted,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Left = 20,
                Top = 499,
                Width = 320,
                Height = 20
            };
            this.Controls.Add(updateStatusLabel);

            // Auto-Start Settings Panel (hidden until the title is double clicked)
            autoStartPanel = new Panel
            {
                BackColor = ColorCard,
                Left = 20,
                Top = 460,
                Width = 320,
                Height = 95,
                Visible = false
            };
            this.Controls.Add(autoStartPanel);

            autoStartTitleLabel = new Label
            {
                Text = "SCHEDULED START",
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                ForeColor = ColorTextMuted,
                TextAlign = ContentAlignment.MiddleLeft,
                Left = 15,
                Top = 12,
                Width = 180,
                Height = 18
            };
            autoStartPanel.Controls.Add(autoStartTitleLabel);

            autoStartCheckBox = new CheckBox
            {
                Text = "Enabled",
                Font = new Font("Segoe UI", 9),
                ForeColor = ColorText,
                BackColor = ColorCard,
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleRight,
                CheckAlign = ContentAlignment.MiddleRight,
                Cursor = Cursors.Hand,
                Left = 200,
                Top = 11,
                Width = 105,
                Height = 20,
                Checked = Settings.AutoStartEnabled
            };
            autoStartPanel.Controls.Add(autoStartCheckBox);

            autoStartTimeLabel = new Label
            {
                Text = "Start at",
                Font = new Font("Segoe UI", 9),
                ForeColor = ColorTextMuted,
                TextAlign = ContentAlignment.MiddleLeft,
                Left = 15,
                Top = 40,
                Width = 55,
                Height = 24
            };
            autoStartPanel.Controls.Add(autoStartTimeLabel);

            hourInput = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 23,
                Value = Settings.AutoStartHour,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                BackColor = ColorSurface,
                ForeColor = ColorText,
                BorderStyle = BorderStyle.FixedSingle,
                TextAlign = HorizontalAlignment.Center,
                Left = 72,
                Top = 40,
                Width = 50
            };
            autoStartPanel.Controls.Add(hourInput);

            Label colonLabel = new Label
            {
                Text = ":",
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorText,
                TextAlign = ContentAlignment.MiddleCenter,
                Left = 122,
                Top = 40,
                Width = 12,
                Height = 24
            };
            autoStartPanel.Controls.Add(colonLabel);

            minuteInput = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 59,
                Value = Settings.AutoStartMinute,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                BackColor = ColorSurface,
                ForeColor = ColorText,
                BorderStyle = BorderStyle.FixedSingle,
                TextAlign = HorizontalAlignment.Center,
                Left = 134,
                Top = 40,
                Width = 50
            };
            autoStartPanel.Controls.Add(minuteInput);

            Label formatLabel = new Label
            {
                Text = "(24h)",
                Font = new Font("Segoe UI", 8),
                ForeColor = ColorTextMuted,
                TextAlign = ContentAlignment.MiddleLeft,
                Left = 190,
                Top = 42,
                Width = 60,
                Height = 20
            };
            autoStartPanel.Controls.Add(formatLabel);

            autoStartHintLabel = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 9),
                ForeColor = ColorPrimary,
                TextAlign = ContentAlignment.MiddleLeft,
                Left = 15,
                Top = 68,
                Width = 290,
                Height = 20
            };
            autoStartPanel.Controls.Add(autoStartHintLabel);

            // Wired up after the initial values are applied so loading does not re-save
            autoStartCheckBox.CheckedChanged += (s, e) => OnAutoStartSettingsChanged();
            hourInput.ValueChanged += (s, e) => OnAutoStartSettingsChanged();
            minuteInput.ValueChanged += (s, e) => OnAutoStartSettingsChanged();

            // Schedule Timer: watches the clock for the configured automatic start
            _lastScheduleCheck = DateTime.Now;
            _scheduleTimer = new System.Windows.Forms.Timer();
            _scheduleTimer.Interval = 1000;
            _scheduleTimer.Tick += (s, e) => CheckAutoStart();
            _scheduleTimer.Start();

            ApplyAutoStartVisibility();
            UpdateAutoStartHint();

            // Pulse Timer
            _pulseTimer = new System.Windows.Forms.Timer();
            _pulseTimer.Interval = 50;
            _pulseTimer.Tick += (s, e) =>
            {
                if (_isActive)
                {
                    jigglerButton.PulsePhase = (jigglerButton.PulsePhase + 1) % 20;
                }
            };
            _pulseTimer.Start();
        }

        private void ToggleAutoStartPanel()
        {
            _autoStartPanelVisible = !_autoStartPanelVisible;
            ApplyAutoStartVisibility();
        }

        private void ApplyAutoStartVisibility()
        {
            autoStartPanel.Visible = _autoStartPanelVisible;
            settingsButton.Text = _autoStartPanelVisible ? "Hide settings" : "Settings";

            // The button row sits below the settings panel, so it shifts with it
            int rowTop = _autoStartPanelVisible ? 565 : 465;
            updateButton.Top = rowTop;
            settingsButton.Top = rowTop;
            updateStatusLabel.Top = rowTop + 34;

            this.ClientSize = new Size(360, _autoStartPanelVisible ? 635 : 535);
        }

        private static string FindRepoDir()
        {
            try
            {
                DirectoryInfo dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
                while (dir != null)
                {
                    if (Directory.Exists(Path.Combine(dir.FullName, ".git")))
                    {
                        return dir.FullName;
                    }
                    dir = dir.Parent;
                }
            }
            catch (Exception)
            {
                // Treated the same as not finding a repository
            }
            return null;
        }

        private static string FirstLine(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";

            foreach (string line in text.Split('\n'))
            {
                string trimmed = line.Trim();
                if (trimmed.Length > 0)
                {
                    return trimmed.Length > 80 ? trimmed.Substring(0, 80) : trimmed;
                }
            }
            return "";
        }

        private void CheckForUpdates()
        {
            if (_updateInProgress) return;

            _updateInProgress = true;
            updateButton.Enabled = false;
            updateButton.Text = "Checking...";
            updateStatusLabel.Text = "Contacting remote...";
            updateStatusLabel.ForeColor = ColorTextMuted;

            Thread updateThread = new Thread(RunUpdate);
            updateThread.IsBackground = true;
            updateThread.Start();
        }

        private void RunUpdate()
        {
            string repoDir = FindRepoDir();
            if (repoDir == null)
            {
                FinishUpdate("No repository found", ColorDanger);
                return;
            }

            try
            {
                var startInfo = new ProcessStartInfo("git", "pull --ff-only")
                {
                    WorkingDirectory = repoDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using (Process process = Process.Start(startInfo))
                {
                    // Read both pipes asynchronously so neither can fill up and deadlock
                    StringBuilder outputBuilder = new StringBuilder();
                    StringBuilder errorBuilder = new StringBuilder();
                    process.OutputDataReceived += (s, e) =>
                    {
                        if (e.Data != null) outputBuilder.AppendLine(e.Data);
                    };
                    process.ErrorDataReceived += (s, e) =>
                    {
                        if (e.Data != null) errorBuilder.AppendLine(e.Data);
                    };
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();

                    if (!process.WaitForExit(120000))
                    {
                        try { process.Kill(); } catch (Exception) { }
                        FinishUpdate("Update timed out", ColorDanger);
                        return;
                    }

                    // Second call without a timeout lets the async readers finish flushing
                    process.WaitForExit();
                    string output = outputBuilder.ToString();

                    if (process.ExitCode != 0)
                    {
                        string message = FirstLine(errorBuilder.ToString());
                        if (message.Length == 0) message = FirstLine(output);
                        if (message.Length == 0) message = "Update failed";
                        FinishUpdate(message, ColorDanger);
                    }
                    else if (output.ToLowerInvariant().Contains("up to date"))
                    {
                        FinishUpdate("Already up to date", ColorSuccess);
                    }
                    else
                    {
                        FinishUpdate("Updated - restart to apply", ColorSuccess);
                    }
                }
            }
            catch (Exception ex)
            {
                FinishUpdate("Update failed: " + FirstLine(ex.Message), ColorDanger);
            }
        }

        private void FinishUpdate(string message, Color color)
        {
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action<string, Color>(FinishUpdate), message, color);
                return;
            }

            _updateInProgress = false;
            updateButton.Enabled = true;
            updateButton.Text = "Check for updates";
            updateStatusLabel.Text = message;
            updateStatusLabel.ForeColor = color;
        }

        private void OnAutoStartSettingsChanged()
        {
            Settings.AutoStartEnabled = autoStartCheckBox.Checked;
            Settings.AutoStartHour = (int)hourInput.Value;
            Settings.AutoStartMinute = (int)minuteInput.Value;
            Settings.Save();
            UpdateAutoStartHint();
        }

        private void UpdateAutoStartHint()
        {
            if (autoStartHintLabel == null) return;

            if (!Settings.AutoStartEnabled)
            {
                autoStartHintLabel.Text = "Automatic start is off";
                autoStartHintLabel.ForeColor = ColorTextMuted;
                return;
            }

            if (_isActive)
            {
                autoStartHintLabel.Text = "Already running";
                autoStartHintLabel.ForeColor = ColorSuccess;
                return;
            }

            DateTime now = DateTime.Now;
            DateTime scheduled = now.Date.AddHours(Settings.AutoStartHour).AddMinutes(Settings.AutoStartMinute);
            string when = scheduled > now ? "today" : "tomorrow";
            autoStartHintLabel.Text = string.Format("Starts automatically {0} at {1:00}:{2:00}",
                when, Settings.AutoStartHour, Settings.AutoStartMinute);
            autoStartHintLabel.ForeColor = ColorPrimary;
        }

        private void CheckAutoStart()
        {
            DateTime now = DateTime.Now;
            DateTime lastCheck = _lastScheduleCheck;
            _lastScheduleCheck = now;

            if (Settings.AutoStartEnabled && !_isActive)
            {
                DateTime scheduled = now.Date.AddHours(Settings.AutoStartHour).AddMinutes(Settings.AutoStartMinute);
                // Fire only when this tick crosses the scheduled moment, so a manual
                // stop right after an automatic start is not immediately undone.
                if (lastCheck < scheduled && scheduled <= now)
                {
                    StartPrevention();
                }
            }

            UpdateAutoStartHint();
        }

        private void OnButtonClick()
        {
            if (_isActive)
            {
                StopPrevention();
            }
            else
            {
                StartPrevention();
            }
        }

        private void StartPrevention()
        {
            _isActive = true;
            jigglerButton.IsActive = true;
            _state = JigglerState.Waiting;
            _timeLeft = 60;

            jigglerButton.State = _state;
            UpdateUI();
            UpdateAutoStartHint();

            _jigglerThread = new Thread(JigglerLoop);
            _jigglerThread.IsBackground = true;
            _jigglerThread.Start();
        }

        private void StopPrevention()
        {
            _isActive = false;
            jigglerButton.IsActive = false;
            _state = JigglerState.Idle;
            _timeLeft = 0;

            jigglerButton.State = _state;
            UpdateUI();
            UpdateAutoStartHint();
        }

        private void UpdateUI()
        {
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action(UpdateUI));
                return;
            }

            if (_isActive)
            {
                jigglerButton.TimeLeft = _timeLeft;
                jigglerButton.State = _state;
                if (_state == JigglerState.Waiting)
                {
                    statusValueLabel.Text = "Monitoring";
                    statusValueLabel.ForeColor = ColorPrimary;
                    timerLabel.Text = string.Format("Next poll in {0}s", _timeLeft);
                    timerLabel.ForeColor = ColorPrimary;
                }
                else if (_state == JigglerState.Jiggling)
                {
                    statusValueLabel.Text = "Syncing...";
                    statusValueLabel.ForeColor = ColorSuccess;
                    timerLabel.Text = string.Format("Pinging ({0}s)", _timeLeft);
                    timerLabel.ForeColor = ColorSuccess;
                }
            }
            else
            {
                jigglerButton.TimeLeft = 0;
                statusValueLabel.Text = "Standby";
                statusValueLabel.ForeColor = ColorDanger;
                timerLabel.Text = "--";
                timerLabel.ForeColor = ColorPrimary;
            }
        }

        private void JigglerLoop()
        {
            try
            {
                while (_isActive)
                {
                    // Phase 1: Wait 60 seconds
                    _state = JigglerState.Waiting;
                    _timeLeft = 60;

                    while (_timeLeft > 0)
                    {
                        if (!_isActive) return;
                        UpdateUI();

                        for (int i = 0; i < 10; i++)
                        {
                            if (!_isActive) return;
                            Thread.Sleep(100);
                        }
                        _timeLeft--;
                    }

                    // Phase 2: Jiggle for 10 seconds
                    _state = JigglerState.Jiggling;
                    _timeLeft = 10;
                    UpdateUI();

                    double R = 15;
                    double f = 1.0;
                    double dt = 0.02;
                    int stepsPerSec = (int)(1.0 / dt);
                    int accumulatedX = 0;
                    int accumulatedY = 0;

                    try
                    {
                        for (int sec = 0; sec < 10; sec++)
                        {
                            if (!_isActive) break;

                            _timeLeft = 10 - sec;
                            UpdateUI();

                            for (int step = 0; step < stepsPerSec; step++)
                            {
                                if (!_isActive) break;

                                double elapsed = (sec * stepsPerSec + step) * dt;
                                double desiredX = R * (Math.Cos(2 * Math.PI * f * elapsed) - 1);
                                double desiredY = R * Math.Sin(2 * Math.PI * f * elapsed);

                                int stepX = (int)Math.Round(desiredX) - accumulatedX;
                                int stepY = (int)Math.Round(desiredY) - accumulatedY;

                                if (stepX != 0 || stepY != 0)
                                {
                                    mouse_event(MOUSEEVENTF_MOVE, stepX, stepY, 0, 0);
                                    accumulatedX += stepX;
                                    accumulatedY += stepY;
                                }

                                Thread.Sleep((int)(dt * 1000));
                            }
                        }
                    }
                    finally
                    {
                        if (accumulatedX != 0 || accumulatedY != 0)
                        {
                            mouse_event(MOUSEEVENTF_MOVE, -accumulatedX, -accumulatedY, 0, 0);
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Clean exit
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            StopPrevention();
            base.OnFormClosing(e);
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
