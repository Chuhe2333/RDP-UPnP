using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RdpUpnp
{
    public sealed class MainForm : Form
    {
        private const int RdpInternalPort = 3389;

        private readonly AppConfig _config;

        private ComboBox _cmbAdapter;
        private Button _btnRefreshAdapters;
        private NumericUpDown _numExternalPort;
        private ComboBox _cmbLease;
        private NumericUpDown _numInterval;

        private Button _btnStart;
        private Button _btnStop;
        private Button _btnCheckNow;
        private Button _btnCopyAddr;

        private Label _lblStatusBadge;
        private Label _lblGatewayValue;
        private Label _lblWanIpValue;
        private Label _lblMappingValue;
        private Label _lblLastCheckValue;

        private CheckBox _chkAutoStart;
        private CheckBox _chkAutoMapOnStart;
        private CheckBox _chkDeleteOnExit;
        private Button _btnExit;

        private TextBox _txtLog;

        private System.Windows.Forms.Timer _keepAliveTimer;
        private EventWaitHandle _showWindowEvent;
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
            InitializeUi();
            InitializeTimer();
            StartShowWatcher();
            LoadAdapters();
            ApplyConfigToUi();

            Load += MainForm_Load;
            FormClosing += MainForm_FormClosing;
        }

        private void InitializeUi()
        {
            Text = "RDP-UPnP  |  Windows 3389 远程桌面 UPnP 保活工具";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ClientSize = new Size(640, 620);
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
            Icon = SystemIcons.Shield;

            int pad = 16;
            int cardW = ClientSize.Width - pad * 2;
            int y = pad;

            // Header bar
            var headerPanel = new Panel
            {
                Location = new Point(pad, y),
                Size = new Size(cardW, 56),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            var lblTitle = new Label
            {
                Text = "RDP 3389 UPnP 映射与自动保活",
                Font = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(24, 34, 51),
                AutoSize = true,
                Location = new Point(14, 14)
            };
            _lblStatusBadge = new Label
            {
                Text = "  未启动  ",
                Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(90, 100, 115),
                BackColor = Color.FromArgb(232, 236, 242),
                AutoSize = true,
                Padding = new Padding(6, 4, 6, 4),
                Location = new Point(cardW - 110, 15)
            };
            headerPanel.Controls.Add(lblTitle);
            headerPanel.Controls.Add(_lblStatusBadge);
            Controls.Add(headerPanel);
            y += headerPanel.Height + 12;

            // Settings card
            var cfgCard = new Panel
            {
                Location = new Point(pad, y),
                Size = new Size(cardW, 142),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            var lblAdapter = new Label { Text = "物理网卡", Location = new Point(14, 18), AutoSize = true, ForeColor = Color.FromArgb(60, 70, 85) };
            _cmbAdapter = new ComboBox
            {
                Location = new Point(92, 14),
                Size = new Size(cardW - 186, 28),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _btnRefreshAdapters = new Button
            {
                Text = "刷新",
                Location = new Point(cardW - 86, 13),
                Size = new Size(72, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(240, 243, 248)
            };
            _btnRefreshAdapters.FlatAppearance.BorderColor = Color.FromArgb(205, 212, 222);
            _btnRefreshAdapters.Click += (s, e) => LoadAdapters();

            var lblPort = new Label { Text = "外网端口", Location = new Point(14, 58), AutoSize = true, ForeColor = Color.FromArgb(60, 70, 85) };
            _numExternalPort = new NumericUpDown
            {
                Location = new Point(92, 54),
                Size = new Size(92, 26),
                Minimum = 1,
                Maximum = 65535,
                Value = 53389
            };
            var lblInternal = new Label
            {
                Text = "-> 内网 TCP :3389 (RDP)",
                Location = new Point(192, 58),
                AutoSize = true,
                ForeColor = Color.FromArgb(95, 108, 125)
            };

            var lblLease = new Label { Text = "租期模式", Location = new Point(386, 58), AutoSize = true, ForeColor = Color.FromArgb(60, 70, 85) };
            _cmbLease = new ComboBox
            {
                Location = new Point(458, 54),
                Size = new Size(136, 26),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbLease.Items.AddRange(new object[] { "永久 (0s)", "1 小时 (3600s)", "24 小时 (86400s)" });

            var lblInterval = new Label { Text = "保活巡检", Location = new Point(14, 98), AutoSize = true, ForeColor = Color.FromArgb(60, 70, 85) };
            _numInterval = new NumericUpDown
            {
                Location = new Point(92, 94),
                Size = new Size(68, 26),
                Minimum = 1,
                Maximum = 1440,
                Value = 5
            };
            var lblIntervalUnit = new Label
            {
                Text = "分钟 / 次（检测到过期或光猫重启自动补上映射）",
                Location = new Point(168, 98),
                AutoSize = true,
                ForeColor = Color.FromArgb(95, 108, 125)
            };

            cfgCard.Controls.AddRange(new Control[]
            {
                lblAdapter, _cmbAdapter, _btnRefreshAdapters,
                lblPort, _numExternalPort, lblInternal,
                lblLease, _cmbLease,
                lblInterval, _numInterval, lblIntervalUnit
            });
            Controls.Add(cfgCard);
            y += cfgCard.Height + 12;

            // Action buttons row
            _btnStart = new Button
            {
                Text = "开启 3389 映射并保活",
                Location = new Point(pad, y),
                Size = new Size(196, 38),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(0, 120, 212),
                ForeColor = Color.White,
                Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold)
            };
            _btnStart.FlatAppearance.BorderSize = 0;
            _btnStart.Click += async (s, e) => await StartMappingAsync();

            _btnStop = new Button
            {
                Text = "停止并移除映射",
                Location = new Point(pad + 206, y),
                Size = new Size(146, 38),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(196, 43, 28),
                Enabled = false
            };
            _btnStop.FlatAppearance.BorderColor = Color.FromArgb(225, 180, 175);
            _btnStop.Click += async (s, e) => await StopMappingAsync(true);

            _btnCheckNow = new Button
            {
                Text = "立即巡检 / 续期",
                Location = new Point(pad + 362, y),
                Size = new Size(134, 38),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                Enabled = false
            };
            _btnCheckNow.FlatAppearance.BorderColor = Color.FromArgb(205, 212, 222);
            _btnCheckNow.Click += async (s, e) => await CheckAndRenewAsync(true);

            _btnCopyAddr = new Button
            {
                Text = "复制连接地址",
                Location = new Point(pad + 506, y),
                Size = new Size(102, 38),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                Enabled = false
            };
            _btnCopyAddr.FlatAppearance.BorderColor = Color.FromArgb(205, 212, 222);
            _btnCopyAddr.Click += (s, e) => CopyConnectAddress();

            Controls.AddRange(new Control[] { _btnStart, _btnStop, _btnCheckNow, _btnCopyAddr });
            y += 48;

            // Status card
            var statusCard = new Panel
            {
                Location = new Point(pad, y),
                Size = new Size(cardW, 118),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            var l1 = new Label { Text = "UPnP 网关:", Location = new Point(14, 12), AutoSize = true, ForeColor = Color.FromArgb(100, 110, 125) };
            _lblGatewayValue = new Label { Text = "-", Location = new Point(100, 12), AutoSize = true, ForeColor = Color.FromArgb(30, 40, 55) };

            var l2 = new Label { Text = "WAN IP:", Location = new Point(14, 38), AutoSize = true, ForeColor = Color.FromArgb(100, 110, 125) };
            _lblWanIpValue = new Label { Text = "-", Location = new Point(100, 38), AutoSize = true, ForeColor = Color.FromArgb(30, 40, 55) };

            var l3 = new Label { Text = "映射规则:", Location = new Point(14, 64), AutoSize = true, ForeColor = Color.FromArgb(100, 110, 125) };
            _lblMappingValue = new Label { Text = "-", Location = new Point(100, 64), AutoSize = true, ForeColor = Color.FromArgb(30, 40, 55) };

            var l4 = new Label { Text = "最近巡检:", Location = new Point(14, 90), AutoSize = true, ForeColor = Color.FromArgb(100, 110, 125) };
            _lblLastCheckValue = new Label { Text = "-", Location = new Point(100, 90), AutoSize = true, ForeColor = Color.FromArgb(30, 40, 55) };

            statusCard.Controls.AddRange(new Control[]
            {
                l1, _lblGatewayValue, l2, _lblWanIpValue, l3, _lblMappingValue, l4, _lblLastCheckValue
            });
            Controls.Add(statusCard);
            y += statusCard.Height + 10;

            // Options row
            _chkAutoStart = new CheckBox { Text = "开机自动启动", Location = new Point(pad, y + 3), AutoSize = true };
            _chkAutoMapOnStart = new CheckBox { Text = "启动自动开启映射", Location = new Point(pad + 130, y + 3), AutoSize = true };
            _chkDeleteOnExit = new CheckBox { Text = "退出时移除映射", Location = new Point(pad + 290, y + 3), AutoSize = true };

            _btnExit = new Button
            {
                Text = "彻底退出",
                Location = new Point(pad + cardW - 88, y - 1),
                Size = new Size(88, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(245, 245, 247),
                ForeColor = Color.FromArgb(90, 96, 110)
            };
            _btnExit.FlatAppearance.BorderColor = Color.FromArgb(205, 212, 222);
            _btnExit.Click += async (s, e) => await ExitApplicationAsync();

            _chkAutoStart.CheckedChanged += (s, e) => OnAutoStartChanged();
            _chkAutoMapOnStart.CheckedChanged += (s, e) => SaveUiConfig();
            _chkDeleteOnExit.CheckedChanged += (s, e) => SaveUiConfig();

            Controls.AddRange(new Control[] { _chkAutoStart, _chkAutoMapOnStart, _chkDeleteOnExit, _btnExit });
            y += 30;

            // Log box
            _txtLog = new TextBox
            {
                Location = new Point(pad, y),
                Size = new Size(cardW, ClientSize.Height - y - pad),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(24, 28, 36),
                ForeColor = Color.FromArgb(220, 230, 240),
                Font = new Font("Consolas", 9f),
                BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(_txtLog);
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
            Log("已扫描本机网卡，共发现 " + adapters.Count + " 个可用 IPv4 接口。");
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
            _chkDeleteOnExit.Checked = _config.DeleteOnExit;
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
            _config.DeleteOnExit = _chkDeleteOnExit.Checked;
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
            if (_isActive && _chkDeleteOnExit.Checked)
            {
                await StopMappingAsync(true);
            }
            _keepAliveTimer.Stop();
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
            SetStatusBadge("正在连接...", Color.FromArgb(180, 110, 0), Color.FromArgb(255, 244, 214));

            try
            {
                int extPort = (int)_numExternalPort.Value;
                int reqLease = GetSelectedLeaseSeconds();
                Log(string.Format("正在通过网卡 {0} ({1}) 探测 UPnP 网关...", adapter.Name, adapter.IpAddress));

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

                int actualLease = await UpnpClient.AddPortMappingWithFallbackAsync(
                    _gateway, extPort, adapter.IpAddress, RdpInternalPort, reqLease, "Windows-RDP-UPnP");

                _activeLocalIp = adapter.IpAddress;
                _activeExternalPort = extPort;
                _activeLeaseSeconds = actualLease;
                _lastExternalIp = wanIp;
                _isActive = true;

                _lblGatewayValue.Text = string.Format("{0} ({1})", _gateway.FriendlyName, _gateway.GatewayIp);
                _lblWanIpValue.Text = UpnpClient.ClassifyWanIp(wanIp);
                _lblMappingValue.Text = string.Format("外网 TCP :{0} -> {1}:{2}  (租期: {3})",
                    extPort, adapter.IpAddress, RdpInternalPort, actualLease == 0 ? "永久" : actualLease + "s");
                _lblLastCheckValue.Text = DateTime.Now.ToString("HH:mm:ss") + "  (已生效)";

                SetStatusBadge("  运行保活中  ", Color.FromArgb(16, 124, 16), Color.FromArgb(223, 246, 221));

                int intervalMs = Math.Max(60000, (int)_numInterval.Value * 60 * 1000);
                if (actualLease > 0 && actualLease * 500 < intervalMs)
                {
                    intervalMs = Math.Max(60000, actualLease * 500);
                }
                _keepAliveTimer.Interval = intervalMs;
                _keepAliveTimer.Start();

                Log(string.Format("映射成功: 外网 :{0} -> {1}:3389，实际租期={2}，每 {3} 分钟巡检保活。",
                    extPort, adapter.IpAddress, actualLease == 0 ? "永久(0)" : actualLease + "s", intervalMs / 60000));
            }
            catch (Exception ex)
            {
                _isActive = false;
                SetStatusBadge("  启动失败  ", Color.FromArgb(196, 43, 28), Color.FromArgb(253, 231, 233));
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

                PortMappingEntry entry = null;
                bool needRediscover = false;
                try
                {
                    entry = await UpnpClient.GetSpecificPortMappingAsync(_gateway, _activeExternalPort);
                }
                catch
                {
                    needRediscover = true;
                }
                if (needRediscover)
                {
                    // Gateway control URL or port may have changed after router reboot -> re-discover
                    Log("网关无响应，尝试重新发现 UPnP 网关...");
                    _gateway = await UpnpClient.DiscoverGatewayAsync(_activeLocalIp);
                    entry = await UpnpClient.GetSpecificPortMappingAsync(_gateway, _activeExternalPort);
                }

                bool needRenew =
                    entry == null ||
                    !entry.Enabled ||
                    entry.InternalPort != RdpInternalPort ||
                    !string.Equals(entry.InternalClient, _activeLocalIp, StringComparison.OrdinalIgnoreCase) ||
                    (entry.LeaseDuration > 0 && entry.LeaseDuration < Math.Max(600, (int)_numInterval.Value * 120));

                if (needRenew)
                {
                    Log("检测到映射过期、丢失或即将到期，正在自动续期...");
                    _activeLeaseSeconds = await UpnpClient.AddPortMappingWithFallbackAsync(
                        _gateway, _activeExternalPort, _activeLocalIp, RdpInternalPort, GetSelectedLeaseSeconds(), "Windows-RDP-UPnP");
                    _lblLastCheckValue.Text = DateTime.Now.ToString("HH:mm:ss") + "  (已自动续期)";
                    Log("自动续期成功，3389 映射已恢复。");
                }
                else
                {
                    _lblLastCheckValue.Text = DateTime.Now.ToString("HH:mm:ss") + "  (正常)";
                    if (manual) Log("巡检正常：映射规则仍生效。");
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
                Log("巡检/续期异常（将在下个周期自动重试）: " + ex.Message);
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
                    Log("正在从网关移除 UPnP 映射 :" + _activeExternalPort + " ...");
                    await UpnpClient.DeletePortMappingAsync(_gateway, _activeExternalPort);
                    Log("映射已移除。");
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
                SetStatusBadge("  已停止  ", Color.FromArgb(90, 100, 115), Color.FromArgb(232, 236, 242));
                _lblMappingValue.Text = "-";
                SetControlsBusy(false);
            }
        }

        private void CopyConnectAddress()
        {
            if (string.IsNullOrEmpty(_lastExternalIp) || _activeExternalPort <= 0) return;
            string addr = string.Format("{0}:{1}", _lastExternalIp, _activeExternalPort);
            Clipboard.SetText(addr);
            Log("已复制连接地址到剪贴板: " + addr);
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

        private void SetStatusBadge(string text, Color fg, Color bg)
        {
            _lblStatusBadge.Text = text;
            _lblStatusBadge.ForeColor = fg;
            _lblStatusBadge.BackColor = bg;
            _lblStatusBadge.Left = _lblStatusBadge.Parent.Width - _lblStatusBadge.Width - 14;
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
