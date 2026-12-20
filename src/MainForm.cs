using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RdpUpnp
{
    internal sealed class RoundedPanel : Panel
    {
        public int CornerRadius { get; set; }
        public Color BorderColor { get; set; }
        public Color FillColor { get; set; }

        public RoundedPanel()
        {
            CornerRadius = 10;
            BorderColor = Color.FromArgb(226, 232, 240);
            FillColor = Color.White;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = CreateRoundRect(rect, CornerRadius))
            using (var fill = new SolidBrush(FillColor))
            using (var pen = new Pen(BorderColor, 1f))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(pen, path);
            }
        }

        public static GraphicsPath CreateRoundRect(Rectangle r, int radius)
        {
            int d = Math.Max(2, radius * 2);
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class FluentButton : Control
    {
        public int CornerRadius { get; set; }
        public Color NormalBack { get; set; }
        public Color HoverBack { get; set; }
        public Color PressedBack { get; set; }
        public Color DisabledBack { get; set; }
        public Color NormalFore { get; set; }
        public Color DisabledFore { get; set; }
        public Color BorderColor { get; set; }

        private bool _hover;
        private bool _pressed;

        public FluentButton()
        {
            CornerRadius = 8;
            NormalBack = Color.White;
            HoverBack = Color.FromArgb(241, 245, 249);
            PressedBack = Color.FromArgb(226, 232, 240);
            DisabledBack = Color.FromArgb(241, 245, 249);
            NormalFore = Color.FromArgb(30, 41, 59);
            DisabledFore = Color.FromArgb(148, 163, 184);
            BorderColor = Color.FromArgb(203, 213, 225);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg = !Enabled ? DisabledBack : (_pressed ? PressedBack : (_hover ? HoverBack : NormalBack));
            Color fg = !Enabled ? DisabledFore : NormalFore;

            using (var path = RoundedPanel.CreateRoundRect(rect, CornerRadius))
            using (var fill = new SolidBrush(bg))
            {
                e.Graphics.FillPath(fill, path);
                if (BorderColor.A > 0)
                {
                    using (var pen = new Pen(Enabled ? BorderColor : Color.FromArgb(226, 232, 240), 1f))
                    {
                        e.Graphics.DrawPath(pen, path);
                    }
                }
            }

            TextRenderer.DrawText(e.Graphics, Text, Font, rect, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    internal sealed class StatusPill : Control
    {
        public Color PillBack { get; set; }
        public Color PillFore { get; set; }
        public Color DotColor { get; set; }
        public float DpiScale { get; set; }

        public StatusPill()
        {
            DpiScale = 1f;
            PillBack = Color.FromArgb(241, 245, 249);
            PillFore = Color.FromArgb(100, 116, 139);
            DotColor = Color.FromArgb(148, 163, 184);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            int radius = Math.Max(4, (Height - 2) / 2);
            using (var path = RoundedPanel.CreateRoundRect(rect, radius))
            using (var fill = new SolidBrush(PillBack))
            {
                e.Graphics.FillPath(fill, path);
            }

            int dotSize = Math.Max(6, (int)Math.Round(8 * DpiScale));
            int dotX = (int)Math.Round(12 * DpiScale);
            int dotY = (Height - dotSize) / 2;
            using (var dotBrush = new SolidBrush(DotColor))
            {
                e.Graphics.FillEllipse(dotBrush, dotX, dotY, dotSize, dotSize);
            }

            int textX = dotX + dotSize + (int)Math.Round(6 * DpiScale);
            var textRect = new Rectangle(textX, 0, Width - textX - (int)Math.Round(8 * DpiScale), Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, textRect, PillFore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    public sealed class MainForm : Form
    {
        private const int RdpPort = 3389;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private readonly AppConfig _config;
        private readonly float _dpi;

        private ComboBox _cmbAdapter;
        private FluentButton _btnRefreshAdapters;
        private NumericUpDown _numExternalPort;
        private ComboBox _cmbLease;
        private NumericUpDown _numInterval;

        private FluentButton _btnStart;
        private FluentButton _btnStop;
        private FluentButton _btnCheckNow;
        private FluentButton _btnCopyAddr;
        private FluentButton _btnClearLog;
        private FluentButton _btnExit;

        private StatusPill _statusPill;
        private Label _lblGatewayValue;
        private Label _lblWanIpValue;
        private Label _lblMappingValue;
        private Label _lblLastCheckValue;

        private CheckBox _chkAutoStart;
        private CheckBox _chkAutoMapOnStart;

        private TextBox _txtLog;

        private System.Windows.Forms.Timer _keepAliveTimer;
        private readonly EventWaitHandle _showWindowEvent;
        private Thread _showWatcherThread;

        private UpnpGateway _gateway;
        private string _activeLocalIp;
        private int _activeExternalPort;
        private int _activeLeaseSeconds;
        private string _lastExternalIp;
        private bool _isActive;
        private bool _isBusy;
        private bool _allowExit;

        public MainForm(EventWaitHandle showWindowEvent)
        {
            _showWindowEvent = showWindowEvent;
            _config = AppConfig.Load();
            using (var g = CreateGraphics())
            {
                _dpi = g.DpiX / 96f;
            }
            if (_dpi < 1f) _dpi = 1f;

            InitializeUi();
            InitializeTimer();
            StartShowWatcher();
            LoadAdapters();
            ApplyConfigToUi();

            Load += MainForm_Load;
            FormClosing += MainForm_FormClosing;
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _dpi);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int cornerPref = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(Handle, 33, ref cornerPref, sizeof(int));
                int captionColor = ColorTranslator.ToWin32(Color.FromArgb(243, 246, 250));
                DwmSetWindowAttribute(Handle, 35, ref captionColor, sizeof(int));
            }
            catch { }
        }

        private void InitializeUi()
        {
            AutoScaleMode = AutoScaleMode.None;
            Text = "RDP-UPnP";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ClientSize = new Size(S(740), S(680));
            BackColor = Color.FromArgb(243, 246, 250);
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Shield; }
            catch { Icon = SystemIcons.Shield; }

            int pad = S(18);
            int cardW = ClientSize.Width - pad * 2;
            int colValX = S(116);
            int y = S(16);

            // Header Card
            var headerCard = new RoundedPanel
            {
                Location = new Point(pad, y),
                Size = new Size(cardW, S(78)),
                CornerRadius = S(12),
                FillColor = Color.White,
                BorderColor = Color.FromArgb(226, 232, 240)
            };
            var lblTitle = new Label
            {
                Text = "RDP-UPnP",
                Font = new Font("Microsoft YaHei UI", 13.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(S(20), S(12))
            };
            var lblSub = new Label
            {
                Text = "Windows 远程桌面 (3389) UPnP 映射与自动保活 · 关闭窗口后台静默运行",
                Font = new Font("Microsoft YaHei UI", 8.5f),
                ForeColor = Color.FromArgb(100, 116, 139),
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(S(20), S(46))
            };
            _statusPill = new StatusPill
            {
                Text = "未启动",
                DpiScale = _dpi,
                Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold),
                Size = new Size(S(116), S(30)),
                Location = new Point(cardW - S(134), S(24))
            };
            headerCard.Controls.AddRange(new Control[] { lblTitle, lblSub, _statusPill });
            Controls.Add(headerCard);
            y += headerCard.Height + S(12);

            // Config Card
            var cfgCard = new RoundedPanel
            {
                Location = new Point(pad, y),
                Size = new Size(cardW, S(148)),
                CornerRadius = S(12)
            };

            var lblAdapter = new Label { Text = "物理网卡", Location = new Point(S(20), S(21)), AutoSize = true, ForeColor = Color.FromArgb(71, 85, 105), BackColor = Color.Transparent };
            _cmbAdapter = new ComboBox
            {
                Location = new Point(colValX, S(17)),
                Size = new Size(cardW - colValX - S(104), S(28)),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat
            };
            _btnRefreshAdapters = new FluentButton
            {
                Text = "刷新",
                Location = new Point(cardW - S(92), S(16)),
                Size = new Size(S(74), S(30)),
                CornerRadius = S(7)
            };
            _btnRefreshAdapters.Click += (s, e) => LoadAdapters();

            var lblPort = new Label { Text = "外网端口", Location = new Point(S(20), S(64)), AutoSize = true, ForeColor = Color.FromArgb(71, 85, 105), BackColor = Color.Transparent };
            _numExternalPort = new NumericUpDown
            {
                Location = new Point(colValX, S(61)),
                Size = new Size(S(84), S(26)),
                Minimum = 1,
                Maximum = 65535,
                Value = RdpPort
            };
            var lblPortFixed = new Label
            {
                Text = "TCP+UDP  →  内网 :3389",
                Location = new Point(colValX + S(92), S(64)),
                AutoSize = true,
                Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(0, 103, 192),
                BackColor = Color.Transparent
            };

            var lblLease = new Label { Text = "租期模式", Location = new Point(S(418), S(64)), AutoSize = true, ForeColor = Color.FromArgb(71, 85, 105), BackColor = Color.Transparent };
            _cmbLease = new ComboBox
            {
                Location = new Point(S(506), S(60)),
                Size = new Size(cardW - S(524), S(28)),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat
            };
            _cmbLease.Items.AddRange(new object[] { "永久 (0s)", "1 小时 (3600s)", "24 小时 (86400s)" });

            var lblInterval = new Label { Text = "保活巡检", Location = new Point(S(20), S(106)), AutoSize = true, ForeColor = Color.FromArgb(71, 85, 105), BackColor = Color.Transparent };
            _numInterval = new NumericUpDown
            {
                Location = new Point(colValX, S(103)),
                Size = new Size(S(76), S(26)),
                Minimum = 1,
                Maximum = 1440,
                Value = 5
            };
            var lblIntervalUnit = new Label
            {
                Text = "分钟 / 次（检测到过期或光猫重启自动补上）",
                Location = new Point(colValX + S(86), S(106)),
                AutoSize = true,
                ForeColor = Color.FromArgb(100, 116, 139),
                BackColor = Color.Transparent
            };

            cfgCard.Controls.AddRange(new Control[]
            {
                lblAdapter, _cmbAdapter, _btnRefreshAdapters,
                lblPort, _numExternalPort, lblPortFixed,
                lblLease, _cmbLease,
                lblInterval, _numInterval, lblIntervalUnit
            });
            Controls.Add(cfgCard);
            y += cfgCard.Height + S(12);

            // Action Buttons Row
            int btnGap = S(10);
            int btnH = S(40);
            int w1 = S(214);
            int w2 = S(154);
            int w3 = S(160);
            int w4 = cardW - w1 - w2 - w3 - btnGap * 3;

            _btnStart = new FluentButton
            {
                Text = "开启 3389 映射并保活",
                Location = new Point(pad, y),
                Size = new Size(w1, btnH),
                CornerRadius = S(8),
                NormalBack = Color.FromArgb(0, 103, 192),
                HoverBack = Color.FromArgb(24, 119, 204),
                PressedBack = Color.FromArgb(0, 86, 160),
                DisabledBack = Color.FromArgb(147, 197, 253),
                NormalFore = Color.White,
                DisabledFore = Color.White,
                BorderColor = Color.Transparent,
                Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold)
            };
            _btnStart.Click += async (s, e) => await StartMappingAsync();

            _btnStop = new FluentButton
            {
                Text = "停止并移除映射",
                Location = new Point(pad + w1 + btnGap, y),
                Size = new Size(w2, btnH),
                CornerRadius = S(8),
                NormalBack = Color.White,
                HoverBack = Color.FromArgb(254, 242, 242),
                PressedBack = Color.FromArgb(254, 226, 226),
                NormalFore = Color.FromArgb(185, 28, 28),
                BorderColor = Color.FromArgb(252, 165, 165),
                Enabled = false
            };
            _btnStop.Click += async (s, e) => await StopMappingAsync(true);

            _btnCheckNow = new FluentButton
            {
                Text = "立即巡检 / 续期",
                Location = new Point(pad + w1 + w2 + btnGap * 2, y),
                Size = new Size(w3, btnH),
                CornerRadius = S(8),
                Enabled = false
            };
            _btnCheckNow.Click += async (s, e) => await CheckAndRenewAsync(true);

            _btnCopyAddr = new FluentButton
            {
                Text = "复制地址",
                Location = new Point(pad + w1 + w2 + w3 + btnGap * 3, y),
                Size = new Size(w4, btnH),
                CornerRadius = S(8),
                Enabled = false
            };
            _btnCopyAddr.Click += (s, e) => CopyConnectAddress();

            Controls.AddRange(new Control[] { _btnStart, _btnStop, _btnCheckNow, _btnCopyAddr });
            y += btnH + S(12);

            // Status Card
            var statusCard = new RoundedPanel
            {
                Location = new Point(pad, y),
                Size = new Size(cardW, S(130)),
                CornerRadius = S(12)
            };

            var l1 = new Label { Text = "UPnP 网关", Location = new Point(S(20), S(15)), AutoSize = true, ForeColor = Color.FromArgb(100, 116, 139), BackColor = Color.Transparent };
            _lblGatewayValue = new Label { Text = "-", Location = new Point(colValX, S(15)), AutoSize = true, ForeColor = Color.FromArgb(15, 23, 42), BackColor = Color.Transparent };

            var l2 = new Label { Text = "WAN IP", Location = new Point(S(20), S(44)), AutoSize = true, ForeColor = Color.FromArgb(100, 116, 139), BackColor = Color.Transparent };
            _lblWanIpValue = new Label { Text = "-", Location = new Point(colValX, S(44)), AutoSize = true, ForeColor = Color.FromArgb(15, 23, 42), BackColor = Color.Transparent };

            var l3 = new Label { Text = "当前映射", Location = new Point(S(20), S(73)), AutoSize = true, ForeColor = Color.FromArgb(100, 116, 139), BackColor = Color.Transparent };
            _lblMappingValue = new Label { Text = "-", Location = new Point(colValX, S(73)), AutoSize = true, ForeColor = Color.FromArgb(15, 23, 42), BackColor = Color.Transparent };

            var l4 = new Label { Text = "最近巡检", Location = new Point(S(20), S(102)), AutoSize = true, ForeColor = Color.FromArgb(100, 116, 139), BackColor = Color.Transparent };
            _lblLastCheckValue = new Label { Text = "-", Location = new Point(colValX, S(102)), AutoSize = true, ForeColor = Color.FromArgb(15, 23, 42), BackColor = Color.Transparent };

            statusCard.Controls.AddRange(new Control[]
            {
                l1, _lblGatewayValue, l2, _lblWanIpValue, l3, _lblMappingValue, l4, _lblLastCheckValue
            });
            Controls.Add(statusCard);
            y += statusCard.Height + S(12);

            // Options Row (FlowLayoutPanel avoids any DPI overlap between checkboxes)
            var optPanel = new FlowLayoutPanel
            {
                Location = new Point(pad, y + S(3)),
                Size = new Size(cardW - S(108), S(30)),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            _chkAutoStart = new CheckBox { Text = "开机自动启动", AutoSize = true, Margin = new Padding(0, 0, S(18), 0), ForeColor = Color.FromArgb(51, 65, 85) };
            _chkAutoMapOnStart = new CheckBox { Text = "启动自动映射", AutoSize = true, Margin = new Padding(0), ForeColor = Color.FromArgb(51, 65, 85) };

            _chkAutoStart.CheckedChanged += (s, e) => OnAutoStartChanged();
            _chkAutoMapOnStart.CheckedChanged += (s, e) => SaveUiConfig();

            optPanel.Controls.AddRange(new Control[] { _chkAutoStart, _chkAutoMapOnStart });

            _btnExit = new FluentButton
            {
                Text = "彻底退出",
                Location = new Point(pad + cardW - S(96), y),
                Size = new Size(S(96), S(32)),
                CornerRadius = S(7),
                NormalFore = Color.FromArgb(100, 116, 139)
            };
            _btnExit.Click += async (s, e) => await ExitApplicationAsync();

            Controls.AddRange(new Control[] { optPanel, _btnExit });
            y += S(40);

            // Dark Terminal Log Card
            var logCard = new RoundedPanel
            {
                Location = new Point(pad, y),
                Size = new Size(cardW, ClientSize.Height - y - pad),
                CornerRadius = S(12),
                FillColor = Color.FromArgb(22, 27, 34),
                BorderColor = Color.FromArgb(48, 54, 61)
            };

            var lblLogTitle = new Label
            {
                Text = "运行日志",
                Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(139, 148, 158),
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(S(16), S(10))
            };

            _btnClearLog = new FluentButton
            {
                Text = "清空",
                Location = new Point(cardW - S(68), S(7)),
                Size = new Size(S(54), S(24)),
                CornerRadius = S(5),
                Font = new Font("Microsoft YaHei UI", 8f),
                NormalBack = Color.FromArgb(33, 38, 45),
                HoverBack = Color.FromArgb(48, 54, 61),
                PressedBack = Color.FromArgb(60, 68, 76),
                NormalFore = Color.FromArgb(180, 190, 200),
                BorderColor = Color.FromArgb(48, 54, 61)
            };
            _btnClearLog.Click += (s, e) => _txtLog.Clear();

            _txtLog = new TextBox
            {
                Location = new Point(S(14), S(36)),
                Size = new Size(cardW - S(28), logCard.Height - S(48)),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.FromArgb(201, 209, 217),
                Font = new Font("Consolas", 9f),
                BorderStyle = BorderStyle.None
            };

            logCard.Controls.AddRange(new Control[] { lblLogTitle, _btnClearLog, _txtLog });
            Controls.Add(logCard);
        }

        private void InitializeTimer()
        {
            _keepAliveTimer = new System.Windows.Forms.Timer();
            _keepAliveTimer.Tick += async (s, e) => await CheckAndRenewAsync(false);
        }

        private void StartShowWatcher()
        {
            if (_showWindowEvent == null) return;
            _showWatcherThread = new Thread(() =>
            {
                while (!_allowExit)
                {
                    try
                    {
                        if (_showWindowEvent.WaitOne(500) && !_allowExit)
                        {
                            BeginInvoke(new Action(BringWindowToFront));
                        }
                    }
                    catch { break; }
                }
            }) { IsBackground = true };
            _showWatcherThread.Start();
        }

        private void BringWindowToFront()
        {
            ShowInTaskbar = true;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void LoadAdapters()
        {
            var adapters = UpnpClient.GetLocalAdapters();
            var prev = _cmbAdapter.SelectedItem as AdapterItem;
            string prevName = prev != null ? prev.Name : _config.AdapterName;

            _cmbAdapter.Items.Clear();
            foreach (var a in adapters) _cmbAdapter.Items.Add(a);

            if (_cmbAdapter.Items.Count > 0)
            {
                int idx = adapters.FindIndex(a => a.Name.Equals(prevName, StringComparison.OrdinalIgnoreCase));
                _cmbAdapter.SelectedIndex = idx >= 0 ? idx : 0;
            }
            Log("已扫描本机网卡，发现 " + adapters.Count + " 个可用 IPv4 接口。");
        }

        private void ApplyConfigToUi()
        {
            _numExternalPort.Value = Math.Max(1, Math.Min(65535, _config.ExternalPort));
            _numInterval.Value = Math.Max(1, Math.Min(1440, _config.CheckIntervalMinutes));
            if (_config.LeaseSeconds == 3600) _cmbLease.SelectedIndex = 1;
            else if (_config.LeaseSeconds == 86400) _cmbLease.SelectedIndex = 2;
            else _cmbLease.SelectedIndex = 0;

            _chkAutoStart.Checked = _config.AutoStart;
            _chkAutoMapOnStart.Checked = _config.AutoMapOnStart;
        }

        private int GetSelectedLeaseSeconds()
        {
            if (_cmbLease.SelectedIndex == 1) return 3600;
            if (_cmbLease.SelectedIndex == 2) return 86400;
            return 0;
        }

        private void SaveUiConfig()
        {
            var adapter = _cmbAdapter.SelectedItem as AdapterItem;
            if (adapter != null) _config.AdapterName = adapter.Name;
            _config.ExternalPort = (int)_numExternalPort.Value;
            _config.LeaseSeconds = GetSelectedLeaseSeconds();
            _config.CheckIntervalMinutes = (int)_numInterval.Value;
            _config.AutoStart = _chkAutoStart.Checked;
            _config.AutoMapOnStart = _chkAutoMapOnStart.Checked;
            _config.Save();
        }

        private void OnAutoStartChanged()
        {
            try
            {
                AppConfig.SetWindowsAutoStart(_chkAutoStart.Checked);
                SaveUiConfig();
                Log(_chkAutoStart.Checked ? "已开启 Windows 开机自启。" : "已关闭 Windows 开机自启。");
            }
            catch (Exception ex)
            {
                Log("设置开机自启失败: " + ex.Message);
            }
        }

        private async void MainForm_Load(object sender, EventArgs e)
        {
            string installMsg = await Task.Run(() => AppConfig.EnsureInstalledToProgramFiles());
            if (!string.IsNullOrEmpty(installMsg))
            {
                Log(installMsg);
            }

            string lnkMsg = await Task.Run(() => AppConfig.EnsureStartMenuShortcut());
            if (!string.IsNullOrEmpty(lnkMsg))
            {
                Log(lnkMsg);
            }

            if (_config.AutoMapOnStart && _cmbAdapter.Items.Count > 0)
            {
                await StartMappingAsync();
            }
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                ShowInTaskbar = false;
                return;
            }
            _keepAliveTimer.Stop();
        }

        private async Task ExitApplicationAsync()
        {
            _keepAliveTimer.Stop();
            _btnExit.Enabled = false;
            SetControlsBusy(true);
            try
            {
                if (_gateway == null)
                {
                    var adapter = _cmbAdapter.SelectedItem as AdapterItem;
                    if (adapter != null)
                    {
                        Log("正在退出，尝试探测网关并清理旧的 3389 映射...");
                        _gateway = await UpnpClient.DiscoverGatewayAsync(adapter.IpAddress, 1500);
                    }
                }
                if (_gateway != null)
                {
                    int portToClean = _activeExternalPort > 0 ? _activeExternalPort : (int)_numExternalPort.Value;
                    Log("正在强制清理网关上的 TCP+UDP :" + portToClean + " 映射...");
                    await UpnpClient.DeletePortMappingAsync(_gateway, "TCP", portToClean);
                    await UpnpClient.DeletePortMappingAsync(_gateway, "UDP", portToClean);
                    Log("旧映射已清理完成。");
                }
            }
            catch (Exception ex)
            {
                Log("退出清理映射时跳过: " + ex.Message);
            }
            _isActive = false;
            _allowExit = true;
            Close();
        }

        private async Task StartMappingAsync()
        {
            if (_isBusy) return;
            var adapter = _cmbAdapter.SelectedItem as AdapterItem;
            if (adapter == null)
            {
                Log("请先选择一个可用的局域网网卡。");
                return;
            }

            _isBusy = true;
            SaveUiConfig();
            SetControlsBusy(true);
            SetStatus("连接中...", Color.FromArgb(180, 83, 9), Color.FromArgb(254, 243, 199), Color.FromArgb(245, 158, 11));

            try
            {
                int extPort = (int)_numExternalPort.Value;
                int reqLease = GetSelectedLeaseSeconds();
                Log(string.Format("正在通过 {0} ({1}) 探测 UPnP 网关...", adapter.Name, adapter.IpAddress));

                _gateway = await UpnpClient.DiscoverGatewayAsync(adapter.IpAddress);
                Log(string.Format("发现网关: {0} ({1})", _gateway.FriendlyName, _gateway.ControlUrl));

                string wanIp = "";
                try
                {
                    wanIp = await UpnpClient.GetExternalIpAsync(_gateway);
                }
                catch (Exception ex)
                {
                    Log("查询 WAN IP 失败（不影响映射）: " + ex.Message);
                }

                int tcpLease = await UpnpClient.AddPortMappingWithFallbackAsync(
                    _gateway, "TCP", extPort, adapter.IpAddress, RdpPort, reqLease, "Windows-RDP-UPnP-TCP");
                int udpLease = await UpnpClient.AddPortMappingWithFallbackAsync(
                    _gateway, "UDP", extPort, adapter.IpAddress, RdpPort, reqLease, "Windows-RDP-UPnP-UDP");
                int actualLease = (tcpLease > 0 && udpLease > 0) ? Math.Min(tcpLease, udpLease) : Math.Max(tcpLease, udpLease);

                _activeLocalIp = adapter.IpAddress;
                _activeExternalPort = extPort;
                _activeLeaseSeconds = actualLease;
                _lastExternalIp = wanIp;
                _isActive = true;

                _lblGatewayValue.Text = string.Format("{0} ({1})", _gateway.FriendlyName, _gateway.GatewayIp);
                _lblWanIpValue.Text = UpnpClient.ClassifyWanIp(wanIp);
                _lblMappingValue.Text = string.Format("外网 TCP+UDP :{0}  →  {1}:{2}   (租期: {3})",
                    extPort, adapter.IpAddress, RdpPort, actualLease == 0 ? "永久" : actualLease + "s");
                _lblLastCheckValue.Text = DateTime.Now.ToString("HH:mm:ss") + "  (已生效)";

                SetStatus("保活运行中", Color.FromArgb(21, 128, 61), Color.FromArgb(220, 252, 231), Color.FromArgb(34, 197, 94));

                int intervalMs = Math.Max(60000, (int)_numInterval.Value * 60 * 1000);
                if (actualLease > 0 && actualLease * 500 < intervalMs)
                {
                    intervalMs = Math.Max(60000, actualLease * 500);
                }
                _keepAliveTimer.Interval = intervalMs;
                _keepAliveTimer.Start();

                Log(string.Format("映射成功: 外网 TCP+UDP :{0} -> {1}:3389，租期={2}，每 {3} 分钟巡检保活。",
                    extPort, adapter.IpAddress, actualLease == 0 ? "永久(0)" : actualLease + "s", intervalMs / 60000));
            }
            catch (Exception ex)
            {
                _isActive = false;
                SetStatus("启动失败", Color.FromArgb(185, 28, 28), Color.FromArgb(254, 226, 226), Color.FromArgb(239, 68, 68));
                Log("开启映射失败: " + ex.Message);
            }
            finally
            {
                _isBusy = false;
                SetControlsBusy(false);
            }
        }

        private async Task CheckAndRenewAsync(bool manual)
        {
            if (_isBusy || !_isActive) return;
            _isBusy = true;
            try
            {
                if (manual) Log("手动触发巡检...");
                if (_gateway == null)
                {
                    _gateway = await UpnpClient.DiscoverGatewayAsync(_activeLocalIp);
                }

                PortMappingEntry tcpEntry = null;
                PortMappingEntry udpEntry = null;
                bool needRediscover = false;
                try
                {
                    tcpEntry = await UpnpClient.GetSpecificPortMappingAsync(_gateway, "TCP", _activeExternalPort);
                    udpEntry = await UpnpClient.GetSpecificPortMappingAsync(_gateway, "UDP", _activeExternalPort);
                }
                catch
                {
                    needRediscover = true;
                }
                if (needRediscover)
                {
                    Log("网关无响应，尝试重新发现 UPnP 网关...");
                    _gateway = await UpnpClient.DiscoverGatewayAsync(_activeLocalIp);
                    tcpEntry = await UpnpClient.GetSpecificPortMappingAsync(_gateway, "TCP", _activeExternalPort);
                    udpEntry = await UpnpClient.GetSpecificPortMappingAsync(_gateway, "UDP", _activeExternalPort);
                }

                int renewThreshold = Math.Max(600, (int)_numInterval.Value * 120);
                bool tcpNeed = IsEntryExpiredOrInvalid(tcpEntry, renewThreshold);
                bool udpNeed = IsEntryExpiredOrInvalid(udpEntry, renewThreshold);

                if (tcpNeed || udpNeed)
                {
                    Log("检测到 TCP/UDP 映射过期、丢失或即将到期，正在自动续期...");
                    if (tcpNeed)
                    {
                        _activeLeaseSeconds = await UpnpClient.AddPortMappingWithFallbackAsync(
                            _gateway, "TCP", _activeExternalPort, _activeLocalIp, RdpPort, GetSelectedLeaseSeconds(), "Windows-RDP-UPnP-TCP");
                    }
                    if (udpNeed)
                    {
                        _activeLeaseSeconds = await UpnpClient.AddPortMappingWithFallbackAsync(
                            _gateway, "UDP", _activeExternalPort, _activeLocalIp, RdpPort, GetSelectedLeaseSeconds(), "Windows-RDP-UPnP-UDP");
                    }
                    _lblLastCheckValue.Text = DateTime.Now.ToString("HH:mm:ss") + "  (已自动续期)";
                    Log("自动续期成功，TCP+UDP 3389 映射已恢复。");
                }
                else
                {
                    _lblLastCheckValue.Text = DateTime.Now.ToString("HH:mm:ss") + "  (正常)";
                    if (manual) Log("巡检正常：TCP+UDP 3389 映射规则生效中。");
                }

                try
                {
                    string wanIp = await UpnpClient.GetExternalIpAsync(_gateway);
                    if (!string.IsNullOrEmpty(wanIp))
                    {
                        _lastExternalIp = wanIp;
                        _lblWanIpValue.Text = UpnpClient.ClassifyWanIp(wanIp);
                    }
                }
                catch { }
            }
            catch (Exception ex)
            {
                _lblLastCheckValue.Text = DateTime.Now.ToString("HH:mm:ss") + "  (巡检异常)";
                Log("巡检/续期异常（下个周期自动重试）: " + ex.Message);
            }
            finally
            {
                _isBusy = false;
            }
        }

        private async Task StopMappingAsync(bool removeRemote)
        {
            if (_isBusy) return;
            _isBusy = true;
            _keepAliveTimer.Stop();
            SetControlsBusy(true);

            try
            {
                if (removeRemote && _gateway != null && _activeExternalPort > 0)
                {
                    Log("正在从网关移除 UPnP 映射 TCP+UDP :" + _activeExternalPort + " ...");
                    await UpnpClient.DeletePortMappingAsync(_gateway, "TCP", _activeExternalPort);
                    await UpnpClient.DeletePortMappingAsync(_gateway, "UDP", _activeExternalPort);
                    Log("TCP+UDP 映射已移除。");
                }
            }
            catch (Exception ex)
            {
                Log("移除映射时出现警告: " + ex.Message);
            }
            finally
            {
                _isActive = false;
                _isBusy = false;
                SetStatus("已停止", Color.FromArgb(100, 116, 139), Color.FromArgb(241, 245, 249), Color.FromArgb(148, 163, 184));
                _lblMappingValue.Text = "-";
                SetControlsBusy(false);
            }
        }

        private bool IsEntryExpiredOrInvalid(PortMappingEntry entry, int renewThreshold)
        {
            return entry == null ||
                !entry.Enabled ||
                entry.InternalPort != RdpPort ||
                !string.Equals(entry.InternalClient, _activeLocalIp, StringComparison.OrdinalIgnoreCase) ||
                (entry.LeaseDuration > 0 && entry.LeaseDuration < renewThreshold);
        }

        private void CopyConnectAddress()
        {
            if (string.IsNullOrEmpty(_lastExternalIp) || _activeExternalPort <= 0) return;
            string addr = string.Format("{0}:{1}", _lastExternalIp, _activeExternalPort);
            Clipboard.SetText(addr);
            Log("已复制连接地址: " + addr);
        }

        private void SetControlsBusy(bool busy)
        {
            _cmbAdapter.Enabled = !busy && !_isActive;
            _btnRefreshAdapters.Enabled = !busy && !_isActive;
            _numExternalPort.Enabled = !busy && !_isActive;
            _cmbLease.Enabled = !busy && !_isActive;
            _numInterval.Enabled = !busy && !_isActive;

            _btnStart.Enabled = !busy && !_isActive;
            _btnStop.Enabled = !busy && _isActive;
            _btnCheckNow.Enabled = !busy && _isActive;
            _btnCopyAddr.Enabled = !busy && _isActive && !string.IsNullOrEmpty(_lastExternalIp);
        }

        private void SetStatus(string text, Color fg, Color bg, Color dot)
        {
            _statusPill.Text = text;
            _statusPill.PillFore = fg;
            _statusPill.PillBack = bg;
            _statusPill.DotColor = dot;
            _statusPill.Invalidate();
        }

        private void Log(string message)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(Log), message);
                return;
            }
            string line = string.Format("[{0}] {1}{2}", DateTime.Now.ToString("HH:mm:ss"), message, Environment.NewLine);
            _txtLog.AppendText(line);
        }
    }
}
