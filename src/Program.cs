using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Leo
{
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

    public class SunControl : Control
    {
        private static readonly Color SunColor = Color.FromArgb(249, 226, 175);
        private static readonly Color RayColor = Color.FromArgb(250, 179, 135);
        private static readonly Color BgColor = Color.FromArgb(30, 30, 46);

        public SunControl()
        {
            this.Size = new Size(50, 50);
            this.DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var bg = new SolidBrush(BgColor))
                g.FillRectangle(bg, ClientRectangle);

            float cx = Width / 2f, cy = Height / 2f;
            float radius = Math.Min(Width, Height) * 0.32f;

            using (var rayPen = new Pen(RayColor, 3f))
            {
                rayPen.StartCap = LineCap.Round;
                rayPen.EndCap = LineCap.Round;
                for (int i = 0; i < 8; i++)
                {
                    double a = Math.PI * 2 * i / 8 - Math.PI / 2;
                    float x1 = cx + (radius + 3) * (float)Math.Cos(a);
                    float y1 = cy + (radius + 3) * (float)Math.Sin(a);
                    float x2 = cx + (radius + 11) * (float)Math.Cos(a);
                    float y2 = cy + (radius + 11) * (float)Math.Sin(a);
                    g.DrawLine(rayPen, x1, y1, x2, y2);
                }
            }

            using (var sunBrush = new SolidBrush(SunColor))
                g.FillEllipse(sunBrush, cx - radius, cy - radius, radius * 2, radius * 2);

            float eyeR = radius * 0.12f;
            float ex1 = cx - radius * 0.3f, ex2 = cx + radius * 0.3f, ey = cy - radius * 0.18f;
            using (var bgBrush = new SolidBrush(BgColor))
            {
                g.FillEllipse(bgBrush, ex1 - eyeR, ey - eyeR, eyeR * 2, eyeR * 2);
                g.FillEllipse(bgBrush, ex2 - eyeR, ey - eyeR, eyeR * 2, eyeR * 2);
            }

            using (var smilePen = new Pen(BgColor, 2f))
                g.DrawArc(smilePen, cx - radius * 0.45f, cy - radius * 0.05f,
                          radius * 0.9f, radius * 0.55f, 20, 140);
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

        // State
        private bool _isActive = false;
        private JigglerState _state = JigglerState.Idle;
        private int _timeLeft = 0;
        private Thread _jigglerThread;
        private System.Windows.Forms.Timer _pulseTimer;

        public MainForm()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.ClientSize = new Size(360, 480);
            this.BackColor = ColorBg;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.Text = "Leo - Connection Monitor";
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Icon = CreateSunIcon();

            // Sun icon
            var sunControl = new SunControl
            {
                Left = (360 - 50) / 2,
                Top = 10,
                Width = 50,
                Height = 50
            };
            this.Controls.Add(sunControl);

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

        private static Icon CreateSunIcon()
        {
            var bmp = new Bitmap(32, 32);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.FromArgb(30, 30, 46));
                float cx = 16, cy = 16, radius = 8f;
                var sunColor = Color.FromArgb(249, 226, 175);
                var rayColor = Color.FromArgb(250, 179, 135);
                using (var pen = new Pen(rayColor, 2f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    for (int i = 0; i < 8; i++)
                    {
                        double a = Math.PI * 2 * i / 8 - Math.PI / 2;
                        g.DrawLine(pen,
                            cx + (radius + 2) * (float)Math.Cos(a),
                            cy + (radius + 2) * (float)Math.Sin(a),
                            cx + (radius + 5) * (float)Math.Cos(a),
                            cy + (radius + 5) * (float)Math.Sin(a));
                    }
                }
                g.FillEllipse(new SolidBrush(sunColor), cx - radius, cy - radius, radius * 2, radius * 2);
            }
            return Icon.FromHandle(bmp.GetHicon());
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
