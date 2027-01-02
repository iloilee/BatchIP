using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BatchIP
{
    public partial class MainForm : Form
    {
        private static readonly string[] PrefixCycle =
            { "z", "x", "c", "v", "a", "b", "d", "e", "f", "g", "h", "k", "m", "n", "p", "s", "t" };

        private readonly NetworkService _net = new NetworkService();
        private readonly string _appDir;
        private readonly string _configPath;
        private readonly string _backupDir;
        private readonly List<AdapterItem> _adapters = new List<AdapterItem>();
        private AppConfig _savedCfg;
        private bool _suppressEvents;
        private bool _isBusy;
        private bool _isCriticalBusy;
        private float _dpiScale = 1.0f;

        // Colors
        private readonly Color _clrBgMain = Color.FromArgb(243, 246, 250);
        private readonly Color _clrCardBg = Color.White;
        private readonly Color _clrBorder = Color.FromArgb(212, 220, 230);
        private readonly Color _clrPrimary = Color.FromArgb(0, 103, 192);
        private readonly Color _clrPrimaryHover = Color.FromArgb(0, 90, 170);
        private readonly Color _clrHeaderBg = Color.FromArgb(234, 240, 248);
        private readonly Color _clrTextMuted = Color.FromArgb(95, 106, 120);
        private readonly Color _clrBtnBg = Color.FromArgb(248, 250, 252);
        private readonly Color _clrBtnHover = Color.FromArgb(232, 240, 252);

        // Controls
        private GroupBox _gbIp, _gbNet, _gbOpt;
        private TextBox _txtSubnetBase, _txtNamePrefix, _txtGw1, _txtGw2, _txtDns1, _txtDns2, _txtLog;
        private static readonly (string Name, string Dns1, string Dns2)[] DnsPresets =
        {
            ("Google DNS", "8.8.8.8", "8.8.4.4"),
            ("Cloudflare", "1.1.1.1", "1.0.0.1"),
            ("Google + CF", "8.8.8.8", "1.1.1.1"),
            ("VNPT", "203.162.4.191", "203.162.4.190"),
            ("Viettel", "203.113.131.1", "203.113.131.2"),
            ("FPT", "210.245.24.20", "210.245.24.22"),
            ("Quad9", "9.9.9.9", "149.112.112.112"),
            ("Tùy chỉnh", "", "")
        };

        private ComboBox _cmbSubnetMask, _cmbGwMode, _cmbDnsPreset;
        private NumericUpDown _numStartOctet;
        private RadioButton _rbAsc, _rbDesc;
        private CheckBox _chkRename, _chkSetDns, _chkClearOld, _chkDisableNetbios, _chkDisableFileShare, _chkDisableQoS, _chkDisableIPv6, _chkDisablePowerSave, _chkEnableIcmpFirewall, _chkShowVirtual;
        private ContextMenuStrip _ctxGrid, _ctxExport;
        private Button _btnNextPrefix, _btnTestPing, _btnCheckIp, _btnRollback, _btnRefresh, _btnApply;
        private Button _btnProfileServer, _btnProfilePc, _btnLangVi, _btnLangEn;
        private Button _btnSelectAll, _btnSelectUp, _btnUnselectAll, _btnMoveUp, _btnMoveDown, _btnBlink, _btnOpenNcpa, _btnToggleDescCol, _btnExportIp, _btnOpenBackup, _btnClearLog;
        private Label _lblSubnet, _lblStartIp, _lblPresetIp, _lblPrefix, _lblMode, _lblGw1, _lblGw2;
        private ToolStripMenuItem _mnuMoveTop, _mnuBlink, _mnuCopyIp, _mnuCopyMac, _mnuDhcp, _mnuEnable, _mnuDisable;
        private bool _isDescCollapsed;
        private bool _isServerProfile = true;
        private int _pinnedRootInterfaceIndex = -1;
        private Panel _pnlTop;
        private FlowLayoutPanel _flwToolbarBtns;
        private Label _lblSummary, _lblStatus, _lblNetModeHint;
        private ProgressBar _prgStatus;
        private ToolTip _toolTip;
        private SplitContainer _splitMain;
        private DataGridView _dgv;

        public MainForm()
        {
            InitializeComponent();
            using (var g = this.CreateGraphics())
            {
                _dpiScale = Math.Max(1.0f, g.DpiX / 96.0f);
            }

            var workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
            int targetW = Math.Min(D(1480), (int)(workArea.Width * 0.94));
            int targetH = Math.Min(D(860), (int)(workArea.Height * 0.92));
            this.MinimumSize = new Size(Math.Min(D(1020), workArea.Width - 20), Math.Min(D(620), workArea.Height - 20));
            this.Size = new Size(targetW, targetH);
            CenterOnScreen(workArea);
            this.WindowState = FormWindowState.Maximized;

            string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            _appDir = string.IsNullOrEmpty(exeDir) ? AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\') : exeDir;
            try
            {
                string testBackup = Path.Combine(_appDir, "BatchIP_Backups");
                if (!Directory.Exists(testBackup)) Directory.CreateDirectory(testBackup);
                string probe = Path.Combine(testBackup, ".write_test");
                File.WriteAllText(probe, "1");
                File.Delete(probe);
                _backupDir = testBackup;
            }
            catch
            {
                _appDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BatchIP");
                _backupDir = Path.Combine(_appDir, "BatchIP_Backups");
                if (!Directory.Exists(_backupDir)) Directory.CreateDirectory(_backupDir);
            }
            _configPath = Path.Combine(_appDir, "BatchIP_Config.json");

            try { this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _savedCfg = _net.LoadConfig(_configPath);
            L.SetLang(_savedCfg.Language);
            BuildUi();
            ApplyLanguage(L.Lang, false);
            WireEvents();
        }

        private int D(int px) => (int)Math.Round(px * _dpiScale);

        private void BuildUi()
        {
            this.Font = new Font("Segoe UI", 9F);
            this.BackColor = _clrBgMain;
            var regularFont = new Font("Segoe UI", 9F, FontStyle.Regular);
            _toolTip = new ToolTip(this.components);

            // --- Top 3-Column Container (Auto-scaling height for DPI) ---
            _pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = D(204),
                Padding = new Padding(D(10), D(8), D(10), D(4))
            };

            var tlpTop = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1
            };
            tlpTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
            tlpTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
            tlpTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));
            tlpTop.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            _pnlTop.Controls.Add(tlpTop);

            // =========================================================================
            // Card 1: Dải IP & Sinh số thứ tự (4 dòng giãn đều căn thẳng cột trái)
            // =========================================================================
            _gbIp = CreateCard("1. Dải IP && Sinh số thứ tự");
            tlpTop.Controls.Add(_gbIp, 0, 0);

            var tlpIp = MakeCardGrid(4);
            tlpIp.ColumnCount = 2;
            tlpIp.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, D(76)));
            tlpIp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int r = 0; r < 4; r++) tlpIp.RowStyles.Add(new RowStyle(SizeType.Percent, 25F));
            _gbIp.Controls.Add(tlpIp);

            // Row 0: Dải mạng + Subnet Mask + preset nhanh .1 / .254
            _lblSubnet = MakeCellLabel("Dải mạng:", regularFont);
            tlpIp.Controls.Add(_lblSubnet, 0, 0);
            var pnlSubRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = new Padding(0, D(2), 0, D(2)) };
            pnlSubRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, D(76)));
            pnlSubRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            pnlSubRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, D(30)));
            pnlSubRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, D(40)));
            _txtSubnetBase = new TextBox { Text = _savedCfg.SubnetBase, Font = regularFont, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, D(4), 0) };
            _cmbSubnetMask = new ModernComboBox(_dpiScale) { Font = regularFont, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, D(4), 0) };
            _cmbSubnetMask.Items.AddRange(new object[] { "255.255.255.0 (/24)", "255.255.0.0 (/16)", "255.255.255.128 (/25)", "255.255.255.192 (/26)" });
            _cmbSubnetMask.SelectedItem = _savedCfg.SubnetMask;
            if (_cmbSubnetMask.SelectedIndex < 0) _cmbSubnetMask.SelectedIndex = 0;
            int subRowCtrlH = Math.Max(_cmbSubnetMask.PreferredHeight, D(24));
            var btnSub1 = MakeGridButton(".1", regularFont);
            var btnSub254 = MakeGridButton(".254", regularFont);
            btnSub1.Dock = DockStyle.None;
            btnSub254.Dock = DockStyle.None;
            btnSub1.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            btnSub254.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            btnSub1.Height = subRowCtrlH;
            btnSub254.Height = subRowCtrlH;
            btnSub1.Margin = new Padding(0, 0, D(3), 0);
            btnSub254.Margin = new Padding(0);
            _toolTip.SetToolTip(btnSub1, "Đặt nhanh dải 192.168.1.");
            _toolTip.SetToolTip(btnSub254, "Đặt nhanh dải 192.168.254.");
            pnlSubRow.Controls.Add(_txtSubnetBase, 0, 0);
            pnlSubRow.Controls.Add(_cmbSubnetMask, 1, 0);
            pnlSubRow.Controls.Add(btnSub1, 2, 0);
            pnlSubRow.Controls.Add(btnSub254, 3, 0);
            tlpIp.Controls.Add(pnlSubRow, 1, 0);

            // Row 1: IP bắt đầu + Tăng/Giảm
            _lblStartIp = MakeCellLabel("IP bắt đầu:", regularFont);
            tlpIp.Controls.Add(_lblStartIp, 0, 1);
            var flwStart = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = false, WrapContents = false, Margin = new Padding(0, D(6), 0, D(2)) };
            _numStartOctet = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 254,
                Value = Math.Max(1, Math.Min(254, _savedCfg.StartOctet)),
                Font = regularFont,
                Width = D(62),
                Margin = new Padding(0, 1, D(10), 0)
            };
            _rbAsc = new RadioButton { Text = "Tăng (+1)", Font = regularFont, ForeColor = Color.Black, AutoSize = true, Margin = new Padding(0, 3, D(10), 0) };
            _rbDesc = new RadioButton { Text = "Giảm (-1)", Font = regularFont, ForeColor = Color.Black, AutoSize = true, Margin = new Padding(0, 3, 0, 0) };
            if (_savedCfg.Direction == "Down") _rbDesc.Checked = true; else _rbAsc.Checked = true;
            flwStart.Controls.AddRange(new Control[] { _numStartOctet, _rbAsc, _rbDesc });
            tlpIp.Controls.Add(flwStart, 1, 1);

            // Row 2: Preset IP
            _lblPresetIp = MakeCellLabel("Preset IP:", regularFont);
            tlpIp.Controls.Add(_lblPresetIp, 0, 2);
            var pnlSeqBtns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, D(4), 0, D(4)) };
            pnlSeqBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            pnlSeqBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            var btnSeq200 = MakeGridButton(".200, .201, .202...", regularFont);
            var btnSeq253 = MakeGridButton(".253, .252, .251...", regularFont);
            btnSeq200.Margin = new Padding(0, 0, D(3), 0);
            btnSeq253.Margin = new Padding(D(2), 0, 0, 0);
            pnlSeqBtns.Controls.Add(btnSeq200, 0, 0);
            pnlSeqBtns.Controls.Add(btnSeq253, 1, 0);
            tlpIp.Controls.Add(pnlSeqBtns, 1, 2);

            // Row 3: [x] Đổi tên + Tiền tố + Xoay ký tự (căn đồng tâm + xanh đồng bộ ÁP DỤNG)
            _chkRename = new ModernCheckBox(_dpiScale)
            {
                Text = "Đổi tên:",
                Font = regularFont,
                ForeColor = Color.Black,
                Checked = true,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0)
            };
            _toolTip.SetToolTip(_chkRename, "Đổi tên card theo IP (VD: z200, z201, z202...)");
            tlpIp.Controls.Add(_chkRename, 0, 3);

            var pnlRenameRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, D(2), 0, D(2)) };
            pnlRenameRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pnlRenameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, D(48)));
            pnlRenameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            _lblPrefix = new Label
            {
                Text = "Tiền tố:",
                Font = regularFont,
                ForeColor = Color.Black,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, D(4), 0)
            };
            _txtNamePrefix = new TextBox { Font = regularFont, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0) };
            _btnNextPrefix = MakeGridButton("Xoay ký tự", new Font("Segoe UI", 9F, FontStyle.Bold), true);
            _btnNextPrefix.Dock = DockStyle.None;
            _btnNextPrefix.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _btnNextPrefix.Height = Math.Max(_txtNamePrefix.PreferredHeight + D(2), D(26));
            _btnNextPrefix.Margin = new Padding(D(6), 0, 0, 0);
            pnlRenameRow.Controls.Add(_lblPrefix, 0, 0);
            pnlRenameRow.Controls.Add(_txtNamePrefix, 1, 0);
            pnlRenameRow.Controls.Add(_btnNextPrefix, 2, 0);
            tlpIp.Controls.Add(pnlRenameRow, 1, 3);

            // =========================================================================
            // Card 2: Gateway & DNS (4 dòng giãn đều + ghi rõ Gateway 1 / Gateway 2)
            // =========================================================================
            _gbNet = CreateCard("2. Gateway && DNS");
            tlpTop.Controls.Add(_gbNet, 1, 0);

            var tlpNet = MakeCardGrid(4);
            tlpNet.ColumnCount = 2;
            tlpNet.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, D(76)));
            tlpNet.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int r = 0; r < 4; r++) tlpNet.RowStyles.Add(new RowStyle(SizeType.Percent, 25F));
            _gbNet.Controls.Add(tlpNet);

            // Row 0: Chế độ Gateway (3 chế độ gọn chuẩn)
            _lblMode = MakeCellLabel("Chế độ:", regularFont);
            tlpNet.Controls.Add(_lblMode, 0, 0);
            _cmbGwMode = new ModernComboBox(_dpiScale) { Font = regularFont, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0) };
            _cmbGwMode.Items.AddRange(new object[]
            {
                "Tất cả dùng chung 1 Gateway",
                "Chỉ card đầu có Gateway 1 & DNS, còn lại chỉ IP + Subnet",
                "2 Gateway (Tự chỉnh từng card trên bảng)"
            });
            _cmbGwMode.SelectedIndex = 0;
            tlpNet.Controls.Add(_cmbGwMode, 1, 0);

            // Row 1: Gateway 1 + Gateway 2 song song trên 1 hàng
            _lblGw1 = MakeCellLabel("Gateway 1:", regularFont);
            tlpNet.Controls.Add(_lblGw1, 0, 1);
            var pnlGws = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, D(2), 0, D(2)) };
            pnlGws.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
            pnlGws.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pnlGws.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
            _txtGw1 = new TextBox { Text = _savedCfg.Gateway1, Font = regularFont, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0) };
            _lblGw2 = new Label
            {
                Text = "Gateway 2:",
                Font = regularFont,
                ForeColor = Color.Black,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(D(8), 0, D(4), 0)
            };
            _txtGw2 = new TextBox { Text = _savedCfg.Gateway2, Font = regularFont, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0) };
            _toolTip.SetToolTip(_txtGw2, "Chỉ mở khi chọn chế độ 2 Gateway (Tự chỉnh từng card trên bảng)");
            pnlGws.Controls.Add(_txtGw1, 0, 0);
            pnlGws.Controls.Add(_lblGw2, 1, 0);
            pnlGws.Controls.Add(_txtGw2, 2, 0);
            tlpNet.Controls.Add(pnlGws, 1, 1);

            // Row 2: [x] DNS + Preset ComboBox + DNS 1 + DNS 2 trên 1 hàng duy nhất
            _chkSetDns = new ModernCheckBox(_dpiScale)
            {
                Text = "DNS:",
                Font = regularFont,
                ForeColor = Color.Black,
                Checked = true,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0)
            };
            tlpNet.Controls.Add(_chkSetDns, 0, 2);

            var pnlDnsRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, D(2), 0, D(2)) };
            pnlDnsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));
            pnlDnsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
            pnlDnsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
            _cmbDnsPreset = new ModernComboBox(_dpiScale) { Font = regularFont, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, D(4), 0) };
            foreach (var p in DnsPresets) _cmbDnsPreset.Items.Add(p.Name);
            _txtDns1 = new TextBox { Text = _savedCfg.Dns1, Font = regularFont, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(D(2), 0, D(2), 0) };
            _txtDns2 = new TextBox { Text = _savedCfg.Dns2, Font = regularFont, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(D(2), 0, 0, 0) };
            _cmbDnsPreset.SelectedIndex = FindDnsPresetIndex(_savedCfg.Dns1, _savedCfg.Dns2);
            pnlDnsRow.Controls.Add(_cmbDnsPreset, 0, 0);
            pnlDnsRow.Controls.Add(_txtDns1, 1, 0);
            pnlDnsRow.Controls.Add(_txtDns2, 2, 0);
            tlpNet.Controls.Add(pnlDnsRow, 1, 2);

            // Row 3: Action bar đáy (trạng thái động + nút Test Ping mạng cùng màu ÁP DỤNG)
            var pnlNetAction = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, D(4), 0, D(2)) };
            pnlNetAction.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            pnlNetAction.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _lblNetModeHint = new Label
            {
                Text = "Tất cả card dùng Gateway 1 + DNS",
                Font = new Font("Segoe UI", 8.2F),
                ForeColor = _clrTextMuted,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, D(8), 0)
            };
            _btnTestPing = MakeFlatButton("Test Ping mạng", 0, 0, D(122), D(30), new Font("Segoe UI", 9F, FontStyle.Bold), isPrimary: true);
            _btnTestPing.Anchor = AnchorStyles.Right;
            _btnTestPing.Margin = new Padding(0);
            _toolTip.SetToolTip(_btnTestPing, "Kiểm tra Ping tới Gateway và 8.8.8.8");
            pnlNetAction.Controls.Add(_lblNetModeHint, 0, 0);
            pnlNetAction.Controls.Add(_btnTestPing, 1, 0);
            tlpNet.Controls.Add(pnlNetAction, 0, 3);
            tlpNet.SetColumnSpan(pnlNetAction, 2);

            // =========================================================================
            // Card 3: Tối ưu & Thao tác (+ nút chọn nhanh Server | PC cá nhân góc phải)
            // =========================================================================
            var pnlCard3Host = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
            _gbOpt = CreateCard("3. Tối ưu && Thao tác");
            pnlCard3Host.Controls.Add(_gbOpt);

            var pnlProfile = new TableLayoutPanel
            {
                Size = new Size(D(98), D(22)),
                ColumnCount = 2,
                RowCount = 1,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Margin = new Padding(0),
                Padding = new Padding(0),
                BackColor = Color.FromArgb(241, 245, 249)
            };
            pnlProfile.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54F));
            pnlProfile.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46F));
            pnlProfile.Location = new Point(pnlCard3Host.Width - pnlProfile.Width - D(12), 0);

            _btnProfileServer = MakeGridButton("Server", new Font("Segoe UI", 8F, FontStyle.Bold), true);
            _btnProfilePc = MakeGridButton("PC", new Font("Segoe UI", 8F, FontStyle.Regular), false);
            _btnProfileServer.Margin = new Padding(0);
            _btnProfilePc.Margin = new Padding(0);
            _toolTip.SetToolTip(_btnProfileServer, "Tối ưu cho Server / máy chạy 24/7");
            _toolTip.SetToolTip(_btnProfilePc, "Giữ File Sharing, IPv6, NetBIOS & tên card gốc cho PC cá nhân");
            pnlProfile.Controls.Add(_btnProfileServer, 0, 0);
            pnlProfile.Controls.Add(_btnProfilePc, 1, 0);

            var pnlLang = new TableLayoutPanel
            {
                Size = new Size(D(66), D(22)),
                ColumnCount = 2,
                RowCount = 1,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Margin = new Padding(0),
                Padding = new Padding(0),
                BackColor = Color.FromArgb(241, 245, 249)
            };
            pnlLang.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            pnlLang.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            pnlLang.Location = new Point(pnlProfile.Left - pnlLang.Width - D(5), 0);

            _btnLangVi = MakeGridButton("VI", new Font("Segoe UI", 8F, !L.IsEn ? FontStyle.Bold : FontStyle.Regular), !L.IsEn);
            _btnLangEn = MakeGridButton("EN", new Font("Segoe UI", 8F, L.IsEn ? FontStyle.Bold : FontStyle.Regular), L.IsEn);
            _btnLangVi.Margin = new Padding(0);
            _btnLangEn.Margin = new Padding(0);
            _toolTip.SetToolTip(_btnLangVi, "Tiếng Việt");
            _toolTip.SetToolTip(_btnLangEn, "English");
            pnlLang.Controls.Add(_btnLangVi, 0, 0);
            pnlLang.Controls.Add(_btnLangEn, 1, 0);

            pnlCard3Host.Controls.Add(pnlProfile);
            pnlCard3Host.Controls.Add(pnlLang);
            pnlProfile.BringToFront();
            pnlLang.BringToFront();
            tlpTop.Controls.Add(pnlCard3Host, 2, 0);

            var tlpOpt = MakeCardGrid(4);
            tlpOpt.ColumnCount = 1;
            tlpOpt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpOpt.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlpOpt.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpOpt.RowStyles.Add(new RowStyle(SizeType.Absolute, D(30)));
            tlpOpt.RowStyles.Add(new RowStyle(SizeType.Absolute, D(34)));
            _gbOpt.Controls.Add(tlpOpt);

            var tlpOptChecks = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 4,
                Margin = new Padding(0)
            };
            tlpOptChecks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpOptChecks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            for (int r = 0; r < 4; r++) tlpOptChecks.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _chkClearOld = MakeFlowOptionCheck("Xóa IP && Gateway cũ", true, regularFont);
            _chkDisableNetbios = MakeFlowOptionCheck("Tắt NetBIOS over TCP/IP", true, regularFont);
            _chkDisableFileShare = MakeFlowOptionCheck("Tắt File && Printer Sharing", true, regularFont);
            _chkDisableQoS = MakeFlowOptionCheck("Tắt QoS Packet Scheduler", true, regularFont);
            _chkDisableIPv6 = MakeFlowOptionCheck("Tắt IPv6", true, regularFont);
            _chkDisablePowerSave = MakeFlowOptionCheck("Tắt tiết kiệm điện card mạng", true, regularFont);
            _chkEnableIcmpFirewall = MakeFlowOptionCheck("Mở Ping (ICMPv4) Firewall", false, regularFont);
            _chkShowVirtual = MakeFlowOptionCheck("Hiện cả card ảo (VM, VPN...)", false, regularFont);

            _toolTip.SetToolTip(_chkClearOld, "Xóa sạch IP & Gateway cũ trước khi gán");
            _toolTip.SetToolTip(_chkDisableNetbios, "Tắt NetBIOS over TCP/IP");
            _toolTip.SetToolTip(_chkDisableFileShare, "Tắt File and Printer Sharing for Microsoft Networks");
            _toolTip.SetToolTip(_chkDisableQoS, "Tắt QoS Packet Scheduler");
            _toolTip.SetToolTip(_chkDisableIPv6, "Tắt IPv6 (Internet Protocol Version 6)");
            _toolTip.SetToolTip(_chkDisablePowerSave, "Tắt tiết kiệm điện card mạng (Power Saving / EEE)");
            _toolTip.SetToolTip(_chkEnableIcmpFirewall, "Mở Ping (ICMPv4) trên Windows Firewall");
            _toolTip.SetToolTip(_chkShowVirtual, "Hiện cả card ảo (VMware, Hyper-V, VPN...)");

            tlpOptChecks.Controls.Add(_chkClearOld, 0, 0);
            tlpOptChecks.Controls.Add(_chkDisableNetbios, 0, 1);
            tlpOptChecks.Controls.Add(_chkDisableFileShare, 0, 2);
            tlpOptChecks.Controls.Add(_chkDisableQoS, 0, 3);
            tlpOptChecks.Controls.Add(_chkDisableIPv6, 1, 0);
            tlpOptChecks.Controls.Add(_chkDisablePowerSave, 1, 1);
            tlpOptChecks.Controls.Add(_chkEnableIcmpFirewall, 1, 2);
            tlpOptChecks.Controls.Add(_chkShowVirtual, 1, 3);
            tlpOpt.Controls.Add(tlpOptChecks, 0, 0);

            var pnlActionRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, D(2), 0, D(3)) };
            pnlActionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
            pnlActionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
            pnlActionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));

            _btnCheckIp = MakeGridButton("Check trùng IP", regularFont);
            _btnRollback = MakeGridButton("Khôi phục (Rollback)", regularFont);
            _btnRefresh = MakeGridButton("Quét lại card", regularFont);
            _btnCheckIp.Margin = new Padding(0, 0, D(4), 0);
            _btnRollback.Margin = new Padding(D(2), 0, D(2), 0);
            _btnRefresh.Margin = new Padding(D(4), 0, 0, 0);

            pnlActionRow.Controls.Add(_btnCheckIp, 0, 0);
            pnlActionRow.Controls.Add(_btnRollback, 1, 0);
            pnlActionRow.Controls.Add(_btnRefresh, 2, 0);
            tlpOpt.Controls.Add(pnlActionRow, 0, 2);

            _btnApply = MakeGridButton("ÁP DỤNG", new Font("Segoe UI", 10F, FontStyle.Bold), true);
            _btnApply.Margin = new Padding(0, D(1), 0, 0);
            tlpOpt.Controls.Add(_btnApply, 0, 3);

            // =========================================================================
            // Middle Toolbar (FlowLayout + Right Summary Label)
            // =========================================================================
            var pnlToolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = D(40),
                Padding = new Padding(D(12), D(4), D(14), D(4))
            };

            var tlpToolbar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            tlpToolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpToolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            pnlToolbar.Controls.Add(tlpToolbar);

            _flwToolbarBtns = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            _btnSelectAll = MakeAutoToolbarButton("Chọn tất cả", regularFont);
            _btnSelectUp = MakeAutoToolbarButton("Chỉ chọn card Up", regularFont);
            _btnUnselectAll = MakeAutoToolbarButton("Bỏ chọn hết", regularFont);
            _btnMoveUp = MakeAutoToolbarButton("Lên thứ tự", regularFont);
            _btnMoveDown = MakeAutoToolbarButton("Xuống thứ tự", regularFont);
            _btnBlink = MakeAutoToolbarButton("Nháy cổng mạng", regularFont);
            _btnOpenNcpa = MakeAutoToolbarButton("Mở Network Connections", regularFont);
            _btnToggleDescCol = MakeAutoToolbarButton("Thu gọn phần cứng", regularFont);
            _btnExportIp = MakeAutoToolbarButton("Xuất bảng IP ▾", regularFont);
            _toolTip.SetToolTip(_btnToggleDescCol, "Thu gọn hoặc mở rộng cột Tên phần cứng (hoặc kéo trực tiếp viền tiêu đề cột)");
            _toolTip.SetToolTip(_btnExportIp, "Copy bảng IP vào Clipboard hoặc lưu báo cáo .txt");
            _flwToolbarBtns.Controls.AddRange(new Control[]
            {
                _btnSelectAll, _btnSelectUp, _btnUnselectAll, _btnMoveUp, _btnMoveDown, _btnBlink, _btnOpenNcpa, _btnToggleDescCol, _btnExportIp
            });
            tlpToolbar.Controls.Add(_flwToolbarBtns, 0, 0);

            _lblSummary = new Label
            {
                Text = "Đã chọn: 0 / 0 card",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = _clrPrimary,
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(D(8), 0, 0, 0)
            };
            tlpToolbar.Controls.Add(_lblSummary, 1, 0);

            // --- Workspace SplitContainer ---
            var pnlWorkspace = new Panel { Dock = DockStyle.Fill, Padding = new Padding(D(14), D(6), D(14), D(10)) };
            _splitMain = new SplitContainer
            {
                Size = new Size(D(1260), D(420)),
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterWidth = D(6),
                Panel1MinSize = D(110),
                Panel2MinSize = D(85),
                SplitterDistance = D(250)
            };
            pnlWorkspace.Controls.Add(_splitMain);

            // DataGridView
            _dgv = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeColumns = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                CellBorderStyle = DataGridViewCellBorderStyle.Single,
                GridColor = Color.FromArgb(220, 227, 236),
                EnableHeadersVisualStyles = false,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
                ColumnHeadersHeight = D(34),
                ShowCellToolTips = true
            };
            _dgv.RowTemplate.Height = D(28);
            _dgv.DefaultCellStyle.SelectionBackColor = Color.FromArgb(214, 232, 252);
            _dgv.DefaultCellStyle.SelectionForeColor = Color.FromArgb(18, 28, 42);
            _dgv.ColumnHeadersDefaultCellStyle.BackColor = _clrHeaderBg;
            _dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(25, 38, 56);
            _dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);

            _dgv.Columns.Add(new DataGridViewCheckBoxColumn { Name = "colSelect", HeaderText = "Chọn", Width = D(42) });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCurrName", HeaderText = "Tên hiện tại", Width = D(84), ReadOnly = true });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colType", HeaderText = "Loại card", Width = D(78), ReadOnly = true });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colInfo", HeaderText = "Trạng thái · Tốc độ", Width = D(122), ReadOnly = true });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colDesc", HeaderText = "Tên phần cứng", Width = D(175), MinimumWidth = D(60), ReadOnly = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, Resizable = DataGridViewTriState.True });

            var colMac = new DataGridViewTextBoxColumn { Name = "colMac", HeaderText = "MAC Address", Width = D(130), ReadOnly = true };
            colMac.DefaultCellStyle.Font = new Font("Consolas", 8.5F);
            colMac.DefaultCellStyle.ForeColor = Color.FromArgb(51, 65, 85);
            _dgv.Columns.Add(colMac);

            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCurrIp", HeaderText = "IP hiện tại", Width = D(118), ReadOnly = true });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCurrGw", HeaderText = "GW hiện tại", Width = D(104), ReadOnly = true });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colNewName", HeaderText = "Tên mới", Width = D(68) });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colNewIP", HeaderText = "IP mới", Width = D(104) });

            var colPrefix = new DataGridViewTextBoxColumn { Name = "colPrefix", HeaderText = "Prefix", Width = D(48) };
            colPrefix.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colPrefix.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _dgv.Columns.Add(colPrefix);

            var colGwRole = new DataGridViewComboBoxColumn
            {
                Name = "colGwRole",
                HeaderText = "Chọn Gateway",
                Width = D(96),
                DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing,
                FlatStyle = FlatStyle.Flat
            };
            colGwRole.Items.AddRange("Gateway 1", "Gateway 2", "Không");
            _dgv.Columns.Add(colGwRole);

            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colNewGW", HeaderText = "Gateway mới", Width = D(100), ReadOnly = true });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colMetric", HeaderText = "Metric", Width = D(64) });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colNewDNS", HeaderText = "DNS mới", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = D(116), ReadOnly = true });

            var newHeaderBg = Color.FromArgb(226, 236, 248);
            foreach (var colName in new[] { "colNewName", "colNewIP", "colPrefix", "colGwRole", "colNewGW", "colMetric", "colNewDNS" })
                _dgv.Columns[colName].HeaderCell.Style.BackColor = newHeaderBg;

            BuildGridContextMenu();
            _splitMain.Panel1.Controls.Add(_dgv);

            // Log Header + Box (Merged status & ProgressBar into dark header to expand CMD log)
            var pnlLogBar = new Panel { Dock = DockStyle.Top, Height = D(30), BackColor = Color.FromArgb(34, 38, 46), Padding = new Padding(D(8), D(3), D(6), D(3)) };
            var tlpLogBar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1 };
            tlpLogBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpLogBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpLogBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpLogBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pnlLogBar.Controls.Add(tlpLogBar);

            _lblStatus = new Label
            {
                Text = GetDefaultLogHeaderText(),
                ForeColor = Color.FromArgb(200, 210, 224),
                Font = new Font("Segoe UI", 8.5F),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Dock = DockStyle.Fill
            };
            tlpLogBar.Controls.Add(_lblStatus, 0, 0);

            _prgStatus = new ProgressBar
            {
                Width = D(180),
                Height = D(16),
                Visible = false,
                Style = ProgressBarStyle.Continuous,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(D(8), D(4), D(8), D(4))
            };
            tlpLogBar.Controls.Add(_prgStatus, 1, 0);

            _btnOpenBackup = MakeAutoToolbarButton("Mở thư mục Backup", new Font("Segoe UI", 8F));
            _btnClearLog = MakeAutoToolbarButton("Xóa Log", new Font("Segoe UI", 8F));
            _btnOpenBackup.Margin = new Padding(D(4), 0, D(4), 0);
            _btnClearLog.Margin = new Padding(0);
            tlpLogBar.Controls.Add(_btnOpenBackup, 2, 0);
            tlpLogBar.Controls.Add(_btnClearLog, 3, 0);

            _txtLog = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(24, 26, 31),
                ForeColor = Color.FromArgb(220, 228, 235),
                Font = new Font("Consolas", 9F)
            };

            _splitMain.Panel2.Controls.Add(_txtLog);
            _splitMain.Panel2.Controls.Add(pnlLogBar);

            this.Controls.Add(pnlWorkspace);
            this.Controls.Add(pnlToolbar);
            this.Controls.Add(_pnlTop);

            btnSub1.Click += (s, e) => SetSubnetPreset("192.168.1");
            btnSub254.Click += (s, e) => SetSubnetPreset("192.168.254");
            btnSeq200.Click += (s, e) => { _numStartOctet.Value = 200; _rbAsc.Checked = true; RecalculatePreview(); };
            btnSeq253.Click += (s, e) => { _numStartOctet.Value = 253; _rbDesc.Checked = true; RecalculatePreview(); };
            _btnSelectAll.Click += (s, e) => { foreach (var a in _adapters) a.Selected = true; RecalculatePreview(); };
            _btnSelectUp.Click += (s, e) => { foreach (var a in _adapters) a.Selected = a.Status == "Up"; RecalculatePreview(); };
            _btnUnselectAll.Click += (s, e) => { foreach (var a in _adapters) a.Selected = false; RecalculatePreview(); };
            _btnMoveUp.Click += (s, e) => SwapAdapterOrder(-1);
            _btnMoveDown.Click += (s, e) => SwapAdapterOrder(1);
            _btnBlink.Click += async (s, e) => await BlinkSelectedAdapterAsync();
            _btnOpenNcpa.Click += (s, e) => { try { Process.Start("ncpa.cpl"); } catch (Exception ex) { WriteLog("Không mở được ncpa.cpl: " + ex.Message, "WARN"); } };
            _btnOpenBackup.Click += (s, e) => { try { Process.Start("explorer.exe", "\"" + _backupDir + "\""); } catch { } };
            _btnClearLog.Click += (s, e) => _txtLog.Clear();
            _btnToggleDescCol.Click += (s, e) => ToggleDescColumnWidth();
            _btnExportIp.Click += (s, e) => ShowExportIpMenu();
        }

        private void WireEvents()
        {
            _btnProfileServer.Click += (s, e) => ApplyOptimizationProfile(true);
            _btnProfilePc.Click += (s, e) => ApplyOptimizationProfile(false);
            _btnLangVi.Click += (s, e) => ApplyLanguage("vi", true);
            _btnLangEn.Click += (s, e) => ApplyLanguage("en", true);
            _btnNextPrefix.Click += (s, e) =>
            {
                _txtNamePrefix.Text = GetNextPrefixSuggestion(_txtNamePrefix.Text.Trim(), Array.Empty<string>());
                RecalculatePreview();
            };
            _cmbDnsPreset.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                int idx = _cmbDnsPreset.SelectedIndex;
                if (idx >= 0 && idx < DnsPresets.Length - 1)
                {
                    _suppressEvents = true;
                    _txtDns1.Text = DnsPresets[idx].Dns1;
                    _txtDns2.Text = DnsPresets[idx].Dns2;
                    _suppressEvents = false;
                }
                RecalculatePreview();
            };

            _txtSubnetBase.TextChanged += (s, e) => RecalculatePreview();
            _cmbSubnetMask.SelectedIndexChanged += (s, e) => RecalculatePreview();
            _numStartOctet.ValueChanged += (s, e) => RecalculatePreview();
            _rbAsc.CheckedChanged += (s, e) => RecalculatePreview();
            _rbDesc.CheckedChanged += (s, e) => RecalculatePreview();
            _chkRename.CheckedChanged += (s, e) => RecalculatePreview();
            _txtNamePrefix.TextChanged += (s, e) => RecalculatePreview();
            _cmbGwMode.SelectedIndexChanged += (s, e) => { if (!_suppressEvents) RecalculatePreview(); };
            _txtGw1.TextChanged += (s, e) => RecalculatePreview();
            _txtGw2.TextChanged += (s, e) => RecalculatePreview();
            _chkSetDns.CheckedChanged += (s, e) => RecalculatePreview();
            _txtDns1.TextChanged += (s, e) => { if (!_suppressEvents) { SyncDnsPresetSelection(); RecalculatePreview(); } };
            _txtDns2.TextChanged += (s, e) => { if (!_suppressEvents) { SyncDnsPresetSelection(); RecalculatePreview(); } };

            _chkShowVirtual.CheckedChanged += async (s, e) => await RefreshAdaptersAsync();
            _btnRefresh.Click += async (s, e) => await RefreshAdaptersAsync();
            _btnCheckIp.Click += async (s, e) => await CheckIpConflictsAsync();
            _btnTestPing.Click += async (s, e) => await TestConnectivityAsync();
            _btnRollback.Click += async (s, e) => await RollbackLastBackupAsync();
            _btnApply.Click += async (s, e) => await ApplyConfigurationAsync();

            _dgv.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (_dgv.IsCurrentCellDirty && _dgv.CurrentCell != null)
                {
                    string colName = _dgv.Columns[_dgv.CurrentCell.ColumnIndex].Name;
                    if (colName == "colSelect" || colName == "colGwRole")
                        _dgv.CommitEdit(DataGridViewDataErrorContexts.Commit);
                }
            };

            _dgv.CellValueChanged += (s, e) =>
            {
                if (_suppressEvents || e.RowIndex < 0) return;
                string colName = _dgv.Columns[e.ColumnIndex].Name;
                SyncGridEditsToItems();
                if (colName == "colSelect")
                {
                    RecalculatePreview();
                }
                else if (colName == "colGwRole")
                {
                    _suppressEvents = true;
                    _cmbGwMode.SelectedIndex = 2;
                    _suppressEvents = false;
                    var it = _adapters[e.RowIndex];
                    it.NewGateway = ResolveGatewayForRow(it.GwRole, _txtGw1.Text, _txtGw2.Text);
                    if (IsNoGatewayRole(it.GwRole))
                    {
                        it.ClearDns = true;
                        it.NewDNS = L.T("(Trống)", "(Empty)");
                    }
                    else
                    {
                        it.ClearDns = false;
                        it.NewDNS = BuildDnsDisplayText();
                    }
                    _dgv.Rows[e.RowIndex].Cells["colNewGW"].Value = it.NewGateway;
                    _dgv.Rows[e.RowIndex].Cells["colNewDNS"].Value = it.NewDNS;
                    _dgv.Rows[e.RowIndex].Cells["colNewDNS"].Style.ForeColor = it.ClearDns ? Color.Gray : Color.Black;
                    UpdateNetModeHint();
                }
            };

            _dgv.DataError += (s, e) => { e.ThrowException = false; };
            _dgv.CellPainting += (s, e) =>
            {
                if (e.ColumnIndex < 0) return;
                string paintCol = _dgv.Columns[e.ColumnIndex].Name;
                if (e.RowIndex >= 0 && paintCol == "colSelect")
                {
                    e.PaintBackground(e.ClipBounds, true);
                    bool isChecked = e.FormattedValue is bool b && b;
                    int boxSize = D(15);
                    int x = e.CellBounds.X + (e.CellBounds.Width - boxSize) / 2;
                    int y = e.CellBounds.Y + (e.CellBounds.Height - boxSize) / 2;
                    DrawBlueCheckBox(e.Graphics, new Rectangle(x, y, boxSize, boxSize), isChecked, false, _dgv.Enabled);
                    e.Handled = true;
                }
                else if (paintCol == "colGwRole" && e.RowIndex >= 0)
                {
                    e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border);
                    int padX = D(4);
                    int padY = D(3);
                    var pillRect = new Rectangle(
                        e.CellBounds.X + padX,
                        e.CellBounds.Y + padY,
                        Math.Max(10, e.CellBounds.Width - padX * 2 - 1),
                        Math.Max(10, e.CellBounds.Height - padY * 2 - 1));
                    var oldSmooth = e.Graphics.SmoothingMode;
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    try
                    {
                        using (var path = CreateRoundedRect(pillRect, 3f))
                        {
                            using (var br = new SolidBrush(Color.White))
                                e.Graphics.FillPath(br, path);
                            using (var pen = new Pen(Color.FromArgb(184, 194, 206), 1f))
                                e.Graphics.DrawPath(pen, path);
                        }
                        int chevArea = D(16);
                        var textRect = new Rectangle(pillRect.X + D(5), pillRect.Y, Math.Max(0, pillRect.Width - chevArea - D(4)), pillRect.Height);
                        string val = Convert.ToString(e.FormattedValue) ?? "";
                        TextRenderer.DrawText(e.Graphics, val, _dgv.Font, textRect, Color.FromArgb(18, 28, 42),
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                        float cx = pillRect.Right - D(9);
                        float cy = pillRect.Y + pillRect.Height / 2f;
                        using (var pen = new Pen(Color.FromArgb(71, 85, 105), 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        {
                            e.Graphics.DrawLines(pen, new[]
                            {
                                new PointF(cx - D(3), cy - 1.5f),
                                new PointF(cx, cy + 1.8f),
                                new PointF(cx + D(3), cy - 1.5f)
                            });
                        }
                    }
                    finally
                    {
                        e.Graphics.SmoothingMode = oldSmooth;
                    }
                    e.Handled = true;
                }
                else if (paintCol == "colCurrGw" && e.RowIndex >= -1)
                {
                    e.Paint(e.ClipBounds, DataGridViewPaintParts.All);
                    using (var pen = new Pen(Color.FromArgb(148, 179, 216), 2f))
                    {
                        int x = e.CellBounds.Right - 1;
                        e.Graphics.DrawLine(pen, x, e.CellBounds.Top, x, e.CellBounds.Bottom);
                    }
                    e.Handled = true;
                }
            };
            _dgv.CellMouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && !_isBusy)
                {
                    _dgv.ClearSelection();
                    _dgv.Rows[e.RowIndex].Selected = true;
                    _dgv.CurrentCell = _dgv.Rows[e.RowIndex].Cells[1];
                    _ctxGrid?.Show(Cursor.Position);
                }
            };

            this.Load += (s, e) =>
            {
                CenterOnScreen(Screen.FromPoint(Cursor.Position).WorkingArea);
            };

            this.FormClosing += (s, e) =>
            {
                if (_isCriticalBusy)
                {
                    e.Cancel = true;
                    MessageBox.Show("Đang thực thi cấu hình mạng, vui lòng đợi hoàn tất rồi đóng cửa sổ.", "Đang xử lý", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            this.Shown += async (s, e) =>
            {
                int desiredGridH = _dgv.ColumnHeadersHeight + (9 * _dgv.RowTemplate.Height) + D(6);
                int maxGridH = _splitMain.Height - _splitMain.Panel2MinSize - _splitMain.SplitterWidth;
                if (maxGridH > _splitMain.Panel1MinSize)
                    _splitMain.SplitterDistance = Math.Max(_splitMain.Panel1MinSize, Math.Min(desiredGridH, maxGridH));

                await RefreshAdaptersAsync();
                _txtNamePrefix.Text = GetNextPrefixSuggestion(_savedCfg.LastPrefix, _adapters.Select(a => a.Name).ToArray());
                RecalculatePreview();
                WriteLog(L.T(
                    "BatchIP v2.6 sẵn sàng. Tiền tố lần này: '" + _txtNamePrefix.Text + "'",
                    "BatchIP v2.6 ready. Next prefix: '" + _txtNamePrefix.Text + "'"), "INFO");

                var remoteTools = _net.DetectActiveRemoteTools();
                if (remoteTools.Count > 0)
                {
                    WriteLog(L.T(
                        "Phát hiện đang điều khiển từ xa qua: " + string.Join(", ", remoteTools) + " — Hãy cẩn thận khi đổi IP card đang giữ kết nối!",
                        "Active remote session detected via: " + string.Join(", ", remoteTools) + " — Double-check your active adapter before changing IPs!"), "WARN");
                }
            };
        }

        private void CenterOnScreen(Rectangle workArea)
        {
            int x = workArea.X + Math.Max(0, (workArea.Width - this.Width) / 2);
            int y = workArea.Y + Math.Max(0, (workArea.Height - this.Height) / 2);
            this.Location = new Point(x, y);
        }

        private void SetSubnetPreset(string newBase)
        {
            _txtSubnetBase.Text = newBase;
            var m = Regex.Match(_txtGw1.Text.Trim(), @"^192\.168\.\d+\.(\d+)$");
            if (m.Success)
                _txtGw1.Text = newBase + "." + m.Groups[1].Value;
            RecalculatePreview();
        }

        private async Task RefreshAdaptersAsync()
        {
            if (_isBusy) return;
            SetBusy(true, "Đang quét danh sách card mạng...");
            try
            {
                await ReloadAdaptersCoreAsync();
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi tải danh sách card mạng: " + ex.Message, "ERROR");
            }
            finally
            {
                SetBusy(false, "Sẵn sàng");
            }
        }

        private async Task ReloadAdaptersCoreAsync()
        {
            ReportProgress(L.T("Đang quét danh sách card mạng...", "Scanning network adapters..."), 0, 0);
            var sw = Stopwatch.StartNew();
            bool includeVirtual = _chkShowVirtual.Checked;
            var loaded = await Task.Run(() => _net.LoadAdapters(includeVirtual));
            sw.Stop();
            _pinnedRootInterfaceIndex = -1;
            _adapters.Clear();
            _adapters.AddRange(loaded);
            RecalculatePreview();
            var onboard = _adapters.Where(a => a.IsOnboard).ToList();
            string elapsed = sw.Elapsed.TotalSeconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            WriteLog(L.T(
                "Đã tải " + _adapters.Count + " card mạng trong " + elapsed + "s.",
                "Loaded " + _adapters.Count + " adapters in " + elapsed + "s."), "INFO");
            foreach (var ob in onboard)
                WriteLog("Phát hiện Card Onboard: " + ob.Name + " [" + ob.Description + "] (IP: " + ob.CurrentIPText + " | MAC: " + ob.MacAddress + ") — Đã tô vàng & ưu tiên IP gốc", "ONBOARD");
            if (onboard.Count == 0)
                WriteLog("Không phát hiện card Onboard nào.", "INFO");
        }

        private void ToggleDescColumnWidth()
        {
            var col = _dgv?.Columns["colDesc"];
            if (col == null) return;
            _isDescCollapsed = !_isDescCollapsed;
            col.Width = _isDescCollapsed ? D(72) : D(175);
            _btnToggleDescCol.Text = _isDescCollapsed
                ? L.T("Mở rộng phần cứng", "Expand HW")
                : L.T("Thu gọn phần cứng", "Compact HW");
        }

        private string GetDefaultLogHeaderText()
        {
            return L.T(
                "Nhật ký thao tác (Log)  —  Mẹo: Sửa trực tiếp [Tên mới], [IP mới], [Chọn Gateway], [Metric] trên bảng phía trên",
                "Operation Log  —  Tip: Edit [New Name], [New IP], [Gateway Role], [Metric] directly in the table above");
        }

        private static bool IsNoGatewayRole(string role)
        {
            return string.Equals(role, "Không", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "None", StringComparison.OrdinalIgnoreCase);
        }

        private void ApplyLanguage(string lang, bool saveConfig)
        {
            L.SetLang(lang);
            if (_savedCfg != null) _savedCfg.Language = L.Lang;

            if (_btnLangVi != null && _btnLangEn != null)
            {
                ApplyButtonStyle(_btnLangVi, !L.IsEn);
                ApplyButtonStyle(_btnLangEn, L.IsEn);
                _btnLangVi.Font = new Font("Segoe UI", 8F, !L.IsEn ? FontStyle.Bold : FontStyle.Regular);
                _btnLangEn.Font = new Font("Segoe UI", 8F, L.IsEn ? FontStyle.Bold : FontStyle.Regular);
            }

            this.Text = L.T(
                "BatchIP v2.6 - Cấu Hình IP, Gateway, DNS & Tối Ưu Card Mạng",
                "BatchIP v2.6 - Bulk IP, Gateway, DNS & Network Adapter Optimizer");

            if (_gbIp != null) _gbIp.Text = L.T("1. Dải IP && Sinh số thứ tự", "1. IP Range && Sequencing");
            if (_gbNet != null) _gbNet.Text = L.T("2. Gateway && DNS", "2. Gateway && DNS");
            if (_gbOpt != null) _gbOpt.Text = L.T("3. Tối ưu && Thao tác", "3. Optimize && Actions");

            if (_lblSubnet != null) _lblSubnet.Text = L.T("Dải mạng:", "Subnet:");
            if (_lblStartIp != null) _lblStartIp.Text = L.T("IP bắt đầu:", "Start IP:");
            if (_lblPresetIp != null) _lblPresetIp.Text = L.T("Preset IP:", "IP Preset:");
            if (_rbAsc != null) _rbAsc.Text = L.T("Tăng (+1)", "Asc (+1)");
            if (_rbDesc != null) _rbDesc.Text = L.T("Giảm (-1)", "Desc (-1)");
            if (_chkRename != null) _chkRename.Text = L.T("Đổi tên:", "Rename:");
            if (_lblPrefix != null) _lblPrefix.Text = L.T("Tiền tố:", "Prefix:");
            if (_btnNextPrefix != null) _btnNextPrefix.Text = L.T("Xoay ký tự", "Rotate Prefix");

            if (_lblMode != null) _lblMode.Text = L.T("Chế độ:", "Mode:");
            if (_lblGw1 != null) _lblGw1.Text = "Gateway 1:";
            if (_lblGw2 != null) _lblGw2.Text = "Gateway 2:";
            if (_chkSetDns != null) _chkSetDns.Text = "DNS:";
            if (_btnTestPing != null) _btnTestPing.Text = L.T("Test Ping mạng", "Test Ping");

            if (_btnProfileServer != null) _btnProfileServer.Text = "Server";
            if (_btnProfilePc != null) _btnProfilePc.Text = "PC";

            if (_chkClearOld != null) _chkClearOld.Text = L.T("Xóa IP && Gateway cũ", "Clear old IP && Gateway");
            if (_chkDisableNetbios != null) _chkDisableNetbios.Text = L.T("Tắt NetBIOS over TCP/IP", "Disable NetBIOS over TCP/IP");
            if (_chkDisableFileShare != null) _chkDisableFileShare.Text = L.T("Tắt File && Printer Sharing", "Disable File && Printer Sharing");
            if (_chkDisableQoS != null) _chkDisableQoS.Text = L.T("Tắt QoS Packet Scheduler", "Disable QoS Packet Scheduler");
            if (_chkDisableIPv6 != null) _chkDisableIPv6.Text = L.T("Tắt IPv6", "Disable IPv6");
            if (_chkDisablePowerSave != null) _chkDisablePowerSave.Text = L.T("Tắt tiết kiệm điện card mạng", "Disable adapter power saving");
            if (_chkEnableIcmpFirewall != null) _chkEnableIcmpFirewall.Text = L.T("Mở Ping (ICMPv4) Firewall", "Allow Ping (ICMPv4) Firewall");
            if (_chkShowVirtual != null) _chkShowVirtual.Text = L.T("Hiện cả card ảo (VM, VPN...)", "Show virtual adapters (VM, VPN)");

            if (_btnCheckIp != null) _btnCheckIp.Text = L.T("Check trùng IP", "Check Conflicts");
            if (_btnRollback != null) _btnRollback.Text = L.T("Khôi phục (Rollback)", "Rollback");
            if (_btnRefresh != null) _btnRefresh.Text = L.T("Quét lại card", "Refresh");
            if (_btnApply != null) _btnApply.Text = L.T("ÁP DỤNG", "APPLY");

            if (_btnSelectAll != null) _btnSelectAll.Text = L.T("Chọn tất cả", "Select All");
            if (_btnSelectUp != null) _btnSelectUp.Text = L.T("Chỉ chọn card Up", "Up Only");
            if (_btnUnselectAll != null) _btnUnselectAll.Text = L.T("Bỏ chọn hết", "Clear");
            if (_btnMoveUp != null) _btnMoveUp.Text = L.T("Lên thứ tự", "Move Up");
            if (_btnMoveDown != null) _btnMoveDown.Text = L.T("Xuống thứ tự", "Move Down");
            if (_btnBlink != null) _btnBlink.Text = L.T("Nháy cổng mạng", "Blink Port");
            if (_btnOpenNcpa != null) _btnOpenNcpa.Text = L.T("Mở Network Connections", "Open ncpa.cpl");
            if (_btnToggleDescCol != null)
            {
                _btnToggleDescCol.Text = _isDescCollapsed
                    ? L.T("Mở rộng phần cứng", "Expand HW")
                    : L.T("Thu gọn phần cứng", "Compact HW");
            }
            if (_btnExportIp != null) _btnExportIp.Text = L.T("Xuất bảng IP ▾", "Export IP ▾");
            if (_btnOpenBackup != null) _btnOpenBackup.Text = L.T("Mở thư mục Backup", "Open Backups");
            if (_btnClearLog != null) _btnClearLog.Text = L.T("Xóa Log", "Clear Log");

            if (_lblStatus != null && !_isBusy)
                _lblStatus.Text = GetDefaultLogHeaderText();

            bool prevSuppress = _suppressEvents;
            _suppressEvents = true;
            try
            {
                if (_cmbGwMode != null)
                {
                    int idx = Math.Max(0, _cmbGwMode.SelectedIndex);
                    _cmbGwMode.Items.Clear();
                    _cmbGwMode.Items.AddRange(new object[]
                    {
                        L.T("Tất cả dùng chung 1 Gateway", "All share 1 Gateway"),
                        L.T("Chỉ card đầu có Gateway 1 & DNS, còn lại chỉ IP + Subnet", "First adapter gets Gateway 1 & DNS, rest IP + Subnet only"),
                        L.T("2 Gateway (Tự chỉnh từng card trên bảng)", "2 Gateways (Assign per adapter in table)")
                    });
                    _cmbGwMode.SelectedIndex = Math.Min(idx, _cmbGwMode.Items.Count - 1);
                }

                if (_cmbDnsPreset != null && _cmbDnsPreset.Items.Count == DnsPresets.Length)
                {
                    int idx = Math.Max(0, _cmbDnsPreset.SelectedIndex);
                    _cmbDnsPreset.Items[DnsPresets.Length - 1] = L.T("Tùy chỉnh", "Custom");
                    _cmbDnsPreset.SelectedIndex = idx;
                }

                if (_dgv != null && _dgv.Columns.Count > 0)
                {
                    _dgv.Columns["colSelect"].HeaderText = L.T("Chọn", "Sel");
                    _dgv.Columns["colCurrName"].HeaderText = L.T("Tên hiện tại", "Current Name");
                    _dgv.Columns["colType"].HeaderText = L.T("Loại card", "Type");
                    _dgv.Columns["colInfo"].HeaderText = L.T("Trạng thái · Tốc độ", "Status · Speed");
                    _dgv.Columns["colDesc"].HeaderText = L.T("Tên phần cứng", "Hardware");
                    _dgv.Columns["colMac"].HeaderText = "MAC Address";
                    _dgv.Columns["colCurrIp"].HeaderText = L.T("IP hiện tại", "Current IP");
                    _dgv.Columns["colCurrGw"].HeaderText = L.T("GW hiện tại", "Current GW");
                    _dgv.Columns["colNewName"].HeaderText = L.T("Tên mới", "New Name");
                    _dgv.Columns["colNewIP"].HeaderText = L.T("IP mới", "New IP");
                    _dgv.Columns["colPrefix"].HeaderText = "Prefix";
                    _dgv.Columns["colGwRole"].HeaderText = L.T("Chọn Gateway", "Gateway Role");
                    _dgv.Columns["colNewGW"].HeaderText = L.T("Gateway mới", "New Gateway");
                    _dgv.Columns["colMetric"].HeaderText = "Metric";
                    _dgv.Columns["colNewDNS"].HeaderText = L.T("DNS mới", "New DNS");

                    var noneText = L.T("Không", "None");
                    if (_dgv.Columns["colGwRole"] is DataGridViewComboBoxColumn colGw)
                    {
                        colGw.Items.Clear();
                        colGw.Items.AddRange("Gateway 1", "Gateway 2", noneText);
                    }
                    foreach (var it in _adapters)
                    {
                        if (IsNoGatewayRole(it.GwRole)) it.GwRole = noneText;
                        if (it.AutomaticMetric || it.InterfaceMetric <= 0) it.Metric = L.T("Tự động", "Auto");
                        if (it.CurrentIPs.Count == 0) it.CurrentIPText = L.T("DHCP / Chưa đặt", "DHCP / Unset");
                    }
                }
            }
            finally
            {
                _suppressEvents = prevSuppress;
            }

            if (_mnuMoveTop != null) _mnuMoveTop.Text = L.T("Đưa lên đầu bảng (Nhận IP gốc)", "Pin to top (Primary IP)");
            if (_mnuBlink != null) _mnuBlink.Text = L.T("Nháy cổng mạng này", "Blink this port");
            if (_mnuCopyIp != null) _mnuCopyIp.Text = L.T("Copy IP hiện tại", "Copy current IP");
            if (_mnuCopyMac != null) _mnuCopyMac.Text = L.T("Copy MAC Address", "Copy MAC Address");
            if (_mnuDhcp != null) _mnuDhcp.Text = L.T("Chuyển card này về DHCP", "Switch adapter to DHCP");
            if (_mnuEnable != null) _mnuEnable.Text = L.T("Bật card (Enable)", "Enable adapter");
            if (_mnuDisable != null) _mnuDisable.Text = L.T("Tắt card (Disable)", "Disable adapter");

            if (_toolTip != null)
            {
                _toolTip.SetToolTip(_chkRename, L.T("Đổi tên card theo IP (VD: z200, z201, z202...)", "Rename adapters by IP (e.g. z200, z201...)"));
                _toolTip.SetToolTip(_txtGw2, L.T("Chỉ mở khi chọn chế độ 2 Gateway (Tự chỉnh từng card trên bảng)", "Enabled only in 2 Gateways mode"));
                _toolTip.SetToolTip(_btnTestPing, L.T("Kiểm tra Ping tới Gateway và 8.8.8.8", "Test Ping to Gateway and 8.8.8.8"));
                _toolTip.SetToolTip(_btnProfileServer, L.T("Tối ưu cho Server / máy chạy 24/7", "Optimize for 24/7 Server"));
                _toolTip.SetToolTip(_btnProfilePc, L.T("Giữ File Sharing, IPv6, NetBIOS & tên card gốc cho PC cá nhân", "Keep File Sharing, IPv6, NetBIOS & original adapter names for PC"));
                _toolTip.SetToolTip(_btnToggleDescCol, L.T("Thu gọn hoặc mở rộng cột Tên phần cứng (hoặc kéo trực tiếp viền tiêu đề cột)", "Collapse or expand Hardware column"));
                _toolTip.SetToolTip(_btnExportIp, L.T("Copy bảng IP vào Clipboard hoặc lưu báo cáo .txt", "Copy IP table to Clipboard or save .txt report"));
            }

            if (_dgv != null && _dgv.Columns.Count > 0 && _adapters.Count > 0)
            {
                RecalculatePreview();
            }

            if (saveConfig && _savedCfg != null)
            {
                var cfgToSave = _savedCfg;
                Task.Run(() => { try { _net.SaveConfig(_configPath, cfgToSave); } catch { } });
                WriteLog(L.T("Đã chuyển ngôn ngữ sang: Tiếng Việt", "Language switched to: English"), "INFO");
            }
        }

        private void ShowExportIpMenu()
        {
            if (_ctxExport == null)
                _ctxExport = new ContextMenuStrip(this.components) { Font = new Font("Segoe UI", 9F) };
            _ctxExport.Items.Clear();

            var mnuCopy = new ToolStripMenuItem(L.T("Copy bảng IP (Clipboard)", "Copy IP Table (Clipboard)"));
            mnuCopy.Click += (s, e) => CopyIpReportToClipboard();
            var mnuSave = new ToolStripMenuItem(L.T("Lưu file báo cáo (.txt)", "Save Report File (.txt)"));
            mnuSave.Click += (s, e) => SaveIpReportToFile();

            _ctxExport.Items.Add(mnuCopy);
            _ctxExport.Items.Add(mnuSave);
            _ctxExport.Show(_btnExportIp, new Point(0, _btnExportIp.Height));
        }

        private string BuildIpReportText()
        {
            SyncGridEditsToItems();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("==========================================================================");
            sb.AppendLine("BatchIP v2.6 — " + L.T("BÁO CÁO CẤU HÌNH IP CARD MẠNG", "NETWORK ADAPTER IP REPORT"));
            sb.AppendLine(L.T("Máy tính: ", "Hostname: ") + Environment.MachineName + "   |   " + L.T("Thời gian: ", "Timestamp: ") + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
            sb.AppendLine("==========================================================================");
            sb.AppendLine();

            foreach (var it in _adapters)
            {
                string typeStr = it.IsTeam ? "NIC Team" : (it.IsOnboard ? "ONBOARD" : L.T("Card rời", "Discrete"));
                string ipNow = it.CurrentIPText;
                string gwNow = it.CurrentGWs.Count > 0 ? string.Join(", ", it.CurrentGWs) : "-";
                string dnsNow = it.CurrentDNS.Count > 0 ? string.Join(", ", it.CurrentDNS) : "-";
                string plan = it.Selected && !string.IsNullOrWhiteSpace(it.NewIP)
                    ? (" | " + L.T("Dự kiến: ", "Planned: ") + it.NewIP + "/" + it.PrefixLength + " (GW: " + (string.IsNullOrWhiteSpace(it.NewGateway) ? "-" : it.NewGateway) + ")")
                    : "";

                sb.AppendLine(string.Format(
                    "{0,-12} | {1,-9} | {2,-18} | IP: {3,-18} | GW: {4,-14} | DNS: {5,-18} | MAC: {6}{7}",
                    it.Name,
                    typeStr,
                    it.Status + " · " + it.LinkSpeedText,
                    ipNow,
                    gwNow,
                    dnsNow,
                    string.IsNullOrWhiteSpace(it.MacAddress) ? "-" : it.MacAddress,
                    plan));
            }
            sb.AppendLine();
            sb.AppendLine("Generated by BatchIP (https://github.com/iloilee/BatchIP)");
            return sb.ToString();
        }

        private void CopyIpReportToClipboard()
        {
            if (_adapters.Count == 0)
            {
                MessageBox.Show(L.T("Chưa có dữ liệu card mạng để xuất.", "No adapter data to export."), L.T("Xuất bảng IP", "Export IP"));
                return;
            }
            try
            {
                Clipboard.SetText(BuildIpReportText());
                WriteLog(L.T("Đã copy bảng IP (" + _adapters.Count + " card) vào Clipboard.", "Copied IP table (" + _adapters.Count + " adapters) to Clipboard."), "OK");
            }
            catch (Exception ex)
            {
                WriteLog(L.T("Lỗi copy bảng IP: ", "Clipboard export error: ") + ex.Message, "ERROR");
            }
        }

        private void SaveIpReportToFile()
        {
            if (_adapters.Count == 0)
            {
                MessageBox.Show(L.T("Chưa có dữ liệu card mạng để xuất.", "No adapter data to export."), L.T("Xuất bảng IP", "Export IP"));
                return;
            }
            using (var sfd = new SaveFileDialog())
            {
                sfd.Filter = "Text Report (*.txt)|*.txt|All files (*.*)|*.*";
                sfd.FileName = "BatchIP_" + Environment.MachineName + "_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".txt";
                if (sfd.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(sfd.FileName, BuildIpReportText(), new System.Text.UTF8Encoding(true));
                    WriteLog(L.T("Đã lưu báo cáo IP: ", "Saved IP report: ") + sfd.FileName, "OK");
                }
                catch (Exception ex)
                {
                    WriteLog(L.T("Lỗi lưu báo cáo IP: ", "Save report error: ") + ex.Message, "ERROR");
                    MessageBox.Show(ex.Message, L.T("Lỗi", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void ApplyOptimizationProfile(bool isServer)
        {
            _isServerProfile = isServer;
            _suppressEvents = true;
            try
            {
                _chkClearOld.Checked = true;
                _chkDisablePowerSave.Checked = true;
                _chkDisableNetbios.Checked = isServer;
                _chkDisableFileShare.Checked = isServer;
                _chkDisableQoS.Checked = isServer;
                _chkDisableIPv6.Checked = isServer;
                _chkRename.Checked = isServer;
            }
            finally
            {
                _suppressEvents = false;
            }

            ApplyButtonStyle(_btnProfileServer, isServer);
            ApplyButtonStyle(_btnProfilePc, !isServer);
            _btnProfileServer.Font = new Font("Segoe UI", 8F, isServer ? FontStyle.Bold : FontStyle.Regular);
            _btnProfilePc.Font = new Font("Segoe UI", 8F, !isServer ? FontStyle.Bold : FontStyle.Regular);

            UpdateInputStates();
            RecalculatePreview();
            WriteLog("Đã chuyển cấu hình tối ưu sang chế độ: " + (isServer ? "Server" : "PC cá nhân"), "INFO");
        }

        private void RecalculatePreview()
        {
            if (_suppressEvents) return;
            UpdateInputStates();

            if (_adapters.Count == 0)
            {
                UpdateSummaryBadge();
                return;
            }

            string baseSub = NetworkService.NormalizeSubnetPrefix(_txtSubnetBase.Text);
            int prefixLen = GetPrefixLengthFromCombo(_cmbSubnetMask.Text);
            int startOctet = (int)_numStartOctet.Value;
            int step = _rbDesc.Checked ? -1 : 1;
            bool renameOn = _chkRename.Checked;
            string namePrefix = _txtNamePrefix.Text.Trim();
            string gw1 = _txtGw1.Text.Trim();
            string gw2 = _txtGw2.Text.Trim();
            int gwModeIdx = _cmbGwMode.SelectedIndex;

            string dnsText = BuildDnsDisplayText();

            foreach (var item in _adapters)
                item.IsServerRoot = false;

            int selPos = 0;
            int nextOctet = startOctet;

            foreach (var item in _adapters)
            {
                if (!item.Selected)
                {
                    item.NewIP = "";
                    item.NewName = item.Name;
                    item.NewGateway = "";
                    item.NewDNS = "";
                    item.ClearDns = false;
                    continue;
                }

                int octet = nextOctet;
                nextOctet += step;

                item.NewIP = (octet >= 1 && octet <= 254 && baseSub != null) ? (baseSub + "." + octet) : "NGOÀI DẢI (1-254)";
                item.PrefixLength = prefixLen;
                item.NewName = (renameOn && !string.IsNullOrWhiteSpace(namePrefix) && octet >= 1 && octet <= 254)
                    ? (namePrefix + octet)
                    : item.Name;

                if (gwModeIdx == 0)
                {
                    item.GwRole = "Gateway 1";
                    item.ClearDns = false;
                }
                else if (gwModeIdx == 1)
                {
                    if (selPos == 0)
                    {
                        item.GwRole = "Gateway 1";
                        item.ClearDns = false;
                    }
                    else
                    {
                        item.GwRole = L.T("Không", "None");
                        item.ClearDns = true;
                    }
                }
                else
                {
                    item.ClearDns = IsNoGatewayRole(item.GwRole);
                }

                item.NewGateway = ResolveGatewayForRow(item.GwRole, gw1, gw2);
                item.NewDNS = item.ClearDns ? L.T("(Trống)", "(Empty)") : dnsText;
                selPos++;
            }

            UpdateNetModeHint();
            SyncItemsToGrid();
            UpdateSummaryBadge();
        }

        private string BuildDnsDisplayText()
        {
            if (!_chkSetDns.Checked) return L.T("(Giữ nguyên)", "(Keep)");
            var d = new[] { _txtDns1.Text.Trim(), _txtDns2.Text.Trim() }.Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
            return d.Length > 0 ? string.Join(", ", d) : L.T("(Trống)", "(Empty)");
        }

        private static int FindDnsPresetIndex(string dns1, string dns2)
        {
            string d1 = (dns1 ?? "").Trim();
            string d2 = (dns2 ?? "").Trim();
            for (int i = 0; i < DnsPresets.Length - 1; i++)
            {
                if (string.Equals(DnsPresets[i].Dns1, d1, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(DnsPresets[i].Dns2, d2, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return DnsPresets.Length - 1;
        }

        private void SyncDnsPresetSelection()
        {
            if (_cmbDnsPreset == null) return;
            _suppressEvents = true;
            _cmbDnsPreset.SelectedIndex = FindDnsPresetIndex(_txtDns1.Text, _txtDns2.Text);
            _suppressEvents = false;
        }

        private void UpdateNetModeHint()
        {
            if (_lblNetModeHint == null || _cmbGwMode == null) return;
            switch (_cmbGwMode.SelectedIndex)
            {
                case 0: _lblNetModeHint.Text = L.T("Tất cả card dùng Gateway 1 + DNS", "All adapters use Gateway 1 + DNS"); break;
                case 1: _lblNetModeHint.Text = L.T("Card đầu: Gateway 1 + DNS · Còn lại: chỉ IP + Subnet", "First adapter: Gateway 1 + DNS · Rest: IP + Subnet only"); break;
                default: _lblNetModeHint.Text = L.T("Đang bật 2 Gateway (tự chỉnh từng card trên bảng)", "2 Gateways active (edit per adapter in table)"); break;
            }
        }

        private void SyncItemsToGrid()
        {
            _suppressEvents = true;
            try
            {
                int prevIdx = _dgv.CurrentCell != null ? _dgv.CurrentCell.RowIndex : -1;
                _dgv.Rows.Clear();

                bool hasPinnedRoot = _pinnedRootInterfaceIndex > 0 && _adapters.Any(a => a.InterfaceIndex == _pinnedRootInterfaceIndex);

                foreach (var item in _adapters)
                {
                    bool isSlowLink = item.Status == "Up" && item.SpeedBps > 0 && item.SpeedBps < 1000000000L;
                    bool highlightAsOnboard = hasPinnedRoot
                        ? (item.InterfaceIndex == _pinnedRootInterfaceIndex)
                        : item.IsOnboard;
                    string statusColText = isSlowLink
                        ? (item.Status + " · " + item.LinkSpeedText + " ⚠")
                        : (item.Status + " · " + item.LinkSpeedText);

                    string typeLabel = highlightAsOnboard
                        ? "ONBOARD"
                        : (item.IsTeam ? "NIC Team" : L.T("Card rời", "Discrete"));

                    string macText = string.IsNullOrWhiteSpace(item.MacAddress) ? "-" : item.MacAddress;
                    string currGwText = item.CurrentGWs.Count > 0 ? string.Join(", ", item.CurrentGWs) : "-";

                    int rowIdx = _dgv.Rows.Add(
                        item.Selected,
                        item.Name,
                        typeLabel,
                        statusColText,
                        item.Description,
                        macText,
                        item.CurrentIPText,
                        currGwText,
                        item.NewName,
                        item.NewIP,
                        item.PrefixLength.ToString(),
                        item.GwRole,
                        item.NewGateway,
                        item.Metric,
                        item.NewDNS
                    );

                    var row = _dgv.Rows[rowIdx];
                    row.Cells["colDesc"].ToolTipText = item.Description + "\r\nMAC: " + item.MacAddress + "\r\nBus: " + item.BusNumber;
                    if (currGwText == "-")
                        row.Cells["colCurrGw"].Style.ForeColor = Color.FromArgb(148, 163, 184);

                    if (isSlowLink)
                    {
                        row.Cells["colInfo"].Style.BackColor = Color.FromArgb(255, 244, 214);
                        row.Cells["colInfo"].Style.ForeColor = Color.FromArgb(194, 91, 0);
                        row.Cells["colInfo"].Style.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
                        row.Cells["colInfo"].ToolTipText = "CẢNH BÁO RỚT CÁP: Đàm phán " + item.LinkSpeedText + " (< 1 Gbps). Hãy kiểm tra dây mạng, đầu RJ45 hoặc cổng Switch!";
                    }
                    else if (item.Status == "Up")
                    {
                        row.Cells["colInfo"].Style.ForeColor = Color.FromArgb(16, 124, 16);
                        row.Cells["colInfo"].Style.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
                        row.Cells["colInfo"].ToolTipText = "Đạt chuẩn tốc độ cao (" + item.LinkSpeedText + ")";
                    }
                    else
                    {
                        row.Cells["colInfo"].Style.ForeColor = Color.Gray;
                        row.Cells["colInfo"].ToolTipText = "Card đang " + item.Status;
                    }

                    if (highlightAsOnboard)
                    {
                        row.Cells["colType"].Style.BackColor = Color.FromArgb(255, 236, 179);
                        row.Cells["colType"].Style.ForeColor = Color.FromArgb(140, 74, 0);
                        row.Cells["colType"].Style.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
                        row.Cells["colType"].Style.SelectionBackColor = Color.FromArgb(255, 224, 130);
                        row.Cells["colType"].Style.SelectionForeColor = Color.FromArgb(120, 60, 0);
                        row.DefaultCellStyle.BackColor = item.Selected
                            ? Color.FromArgb(255, 249, 219)
                            : Color.FromArgb(255, 252, 235);
                        row.DefaultCellStyle.SelectionBackColor = Color.FromArgb(255, 238, 173);
                        row.DefaultCellStyle.SelectionForeColor = Color.FromArgb(40, 28, 0);
                    }
                    else if (item.IsTeam)
                    {
                        row.Cells["colType"].Style.BackColor = Color.FromArgb(219, 234, 254);
                        row.Cells["colType"].Style.ForeColor = Color.FromArgb(29, 78, 216);
                        row.Cells["colType"].Style.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
                        row.Cells["colType"].Style.SelectionBackColor = Color.FromArgb(191, 219, 254);
                        row.Cells["colType"].Style.SelectionForeColor = Color.FromArgb(30, 58, 138);
                        row.DefaultCellStyle.BackColor = item.Selected ? Color.FromArgb(238, 246, 255) : Color.White;
                    }
                    else
                    {
                        row.Cells["colType"].Style.ForeColor = Color.FromArgb(90, 98, 110);
                        row.DefaultCellStyle.BackColor = item.Selected ? Color.FromArgb(238, 246, 255) : Color.White;
                    }

                    if (item.NewIP.StartsWith("NGOÀI DẢI", StringComparison.Ordinal))
                    {
                        row.Cells["colNewIP"].Style.ForeColor = Color.FromArgb(196, 43, 28);
                        row.Cells["colNewIP"].Style.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
                    }
                    if (item.ClearDns)
                    {
                        row.Cells["colNewDNS"].Style.ForeColor = Color.Gray;
                    }
                }

                if (prevIdx >= 0 && prevIdx < _dgv.Rows.Count)
                {
                    _dgv.ClearSelection();
                    _dgv.Rows[prevIdx].Selected = true;
                }
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private void SyncGridEditsToItems()
        {
            if (_suppressEvents) return;
            for (int i = 0; i < _dgv.Rows.Count; i++)
            {
                var row = _dgv.Rows[i];
                var item = _adapters[i];
                item.Selected = Convert.ToBoolean(row.Cells["colSelect"].Value);
                item.NewName = Convert.ToString(row.Cells["colNewName"].Value) ?? "";
                item.NewIP = Convert.ToString(row.Cells["colNewIP"].Value) ?? "";
                if (int.TryParse(Convert.ToString(row.Cells["colPrefix"].Value), out int pLen) && pLen >= 1 && pLen <= 32)
                    item.PrefixLength = pLen;
                item.GwRole = Convert.ToString(row.Cells["colGwRole"].Value) ?? "Gateway 1";
                item.Metric = Convert.ToString(row.Cells["colMetric"].Value) ?? "Tự động";
                if (_cmbGwMode.SelectedIndex == 2)
                {
                    item.NewGateway = ResolveGatewayForRow(item.GwRole, _txtGw1.Text, _txtGw2.Text);
                    item.ClearDns = IsNoGatewayRole(item.GwRole);
                    item.NewDNS = item.ClearDns ? L.T("(Trống)", "(Empty)") : BuildDnsDisplayText();
                    row.Cells["colNewGW"].Value = item.NewGateway;
                    row.Cells["colNewDNS"].Value = item.NewDNS;
                    row.Cells["colNewDNS"].Style.ForeColor = item.ClearDns ? Color.Gray : Color.Black;
                }
            }
            UpdateSummaryBadge();
        }

        private void UpdateSummaryBadge()
        {
            var sel = _adapters.Where(a => a.Selected).ToList();
            if (sel.Count == 0)
            {
                _lblSummary.Text = L.T("Đã chọn: 0 / " + _adapters.Count + " card", "Selected: 0 / " + _adapters.Count);
                _lblSummary.ForeColor = _clrTextMuted;
            }
            else
            {
                string range = sel.Count == 1
                    ? sel[0].NewIP
                    : (sel[0].NewIP + " -> " + sel[sel.Count - 1].NewIP);
                _lblSummary.Text = L.T(
                    "Đã chọn: " + sel.Count + " / " + _adapters.Count + " card  |  Dải IP: " + range,
                    "Selected: " + sel.Count + " / " + _adapters.Count + "  |  Range: " + range);
                _lblSummary.ForeColor = _clrPrimary;
            }
        }

        private void UpdateInputStates()
        {
            _txtNamePrefix.Enabled = _chkRename.Checked;
            _btnNextPrefix.Enabled = _chkRename.Checked;
            _txtGw2.Enabled = (_cmbGwMode != null && _cmbGwMode.SelectedIndex == 2);
            if (_cmbDnsPreset != null) _cmbDnsPreset.Enabled = _chkSetDns.Checked;
            _txtDns1.Enabled = _chkSetDns.Checked;
            _txtDns2.Enabled = _chkSetDns.Checked;
        }

        private void SwapAdapterOrder(int direction)
        {
            if (_dgv.SelectedRows.Count == 0)
            {
                MessageBox.Show("Hãy chọn 1 dòng card mạng để di chuyển.", "Thông báo");
                return;
            }
            int idx = _dgv.SelectedRows[0].Index;
            int newIdx = idx + direction;
            if (newIdx < 0 || newIdx >= _adapters.Count) return;

            var tmp = _adapters[idx];
            _adapters[idx] = _adapters[newIdx];
            _adapters[newIdx] = tmp;

            RecalculatePreview();
            _dgv.ClearSelection();
            _dgv.Rows[newIdx].Selected = true;
            _dgv.CurrentCell = _dgv.Rows[newIdx].Cells[1];
        }

        private async Task CheckIpConflictsAsync()
        {
            if (_isBusy) return;
            SyncGridEditsToItems();
            var selected = _adapters.Where(a => a.Selected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Chưa chọn card mạng nào.", "Kiểm tra IP");
                return;
            }

            SetBusy(true, "Đang ping kiểm tra trùng IP...", 0, selected.Count);
            _btnCheckIp.Text = "Đang Ping...";
            try
            {
                var conflicts = await _net.CheckIpConflictsAsync(
                    selected,
                    WriteLog,
                    (cur, tot, txt) => ReportProgress(txt, cur, tot));

                SetBusy(false, "Kiểm tra trùng IP hoàn tất");
                if (conflicts.Count > 0)
                    MessageBox.Show("Phát hiện xung đột / lỗi IP:\r\n\r\n" + string.Join("\r\n", conflicts), "Cảnh báo trùng IP", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                else
                    MessageBox.Show("Tất cả " + selected.Count + " IP dự kiến đều trống, không phát hiện thiết bị nào đang chiếm dụng.", "Kiểm tra IP thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi kiểm tra trùng IP: " + ex.Message, "ERROR");
                SetBusy(false, "Lỗi kiểm tra trùng IP");
                MessageBox.Show("Lỗi kiểm tra IP: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _btnCheckIp.Text = L.T("Check trùng IP", "Check Conflicts");
                if (_isBusy) SetBusy(false, "Sẵn sàng");
            }
        }

        private async Task ApplyConfigurationAsync()
        {
            if (_isBusy) return;
            SyncGridEditsToItems();
            var selected = _adapters.Where(a => a.Selected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Vui lòng tick chọn ít nhất 1 card mạng.", "Thông báo");
                return;
            }

            var usedIps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var it in selected)
            {
                string ip = (it.NewIP ?? "").Trim();
                if (!NetworkService.IsValidIPv4(ip))
                {
                    MessageBox.Show("IP không hợp lệ cho card '" + it.Name + "': " + ip, "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (!usedIps.Add(ip))
                {
                    MessageBox.Show("Có 2 card bị trùng IP dự kiến: " + ip, "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (_chkRename.Checked)
                {
                    string tName = (it.NewName ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(tName))
                    {
                        MessageBox.Show("Tên mới cho card '" + it.Name + "' không được để trống.", "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    if (!usedNames.Add(tName))
                    {
                        MessageBox.Show("Có 2 card bị trùng tên mới: " + tName, "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                }
                if (!string.IsNullOrWhiteSpace(it.NewGateway) && !NetworkService.IsValidIPv4(it.NewGateway))
                {
                    MessageBox.Show("Gateway không hợp lệ cho card '" + it.Name + "': " + it.NewGateway, "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            var dnsServers = new List<string>();
            if (_chkSetDns.Checked)
            {
                foreach (string d in new[] { _txtDns1.Text.Trim(), _txtDns2.Text.Trim() })
                {
                    if (!string.IsNullOrWhiteSpace(d))
                    {
                        if (!NetworkService.IsValidIPv4(d))
                        {
                            MessageBox.Show("DNS không hợp lệ: " + d, "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return;
                        }
                        dnsServers.Add(d);
                    }
                }
            }

            string summary = string.Join("\r\n", selected.Select(it =>
            {
                string gwStr = string.IsNullOrWhiteSpace(it.NewGateway) ? "Không Gateway" : ("Gateway " + it.NewGateway);
                string nmStr = _chkRename.Checked ? (" -> [" + it.NewName + "]") : "";
                string onStr = it.IsOnboard ? " [CARD ONBOARD]" : "";
                return " - " + it.Name + nmStr + " : " + it.NewIP + "/" + it.PrefixLength + " (" + gwStr + ")" + onStr;
            }));

            var optsList = new List<string>();
            if (_chkClearOld.Checked) optsList.Add("Xóa IP & Gateway cũ");
            if (_chkDisableNetbios.Checked) optsList.Add("Tắt NetBIOS");
            if (_chkDisableFileShare.Checked) optsList.Add("Tắt File & Printer Sharing");
            if (_chkDisableQoS.Checked) optsList.Add("Tắt QoS Packet Scheduler");
            if (_chkDisableIPv6.Checked) optsList.Add("Tắt IPv6");
            if (_chkDisablePowerSave.Checked) optsList.Add("Tắt tiết kiệm điện card mạng");
            if (_chkEnableIcmpFirewall.Checked) optsList.Add("Mở Ping (ICMPv4) trên Windows Firewall");
            string optText = optsList.Count > 0 ? string.Join(", ", optsList) : "Không";
            string dnsSummary = dnsServers.Count > 0 ? string.Join(", ", dnsServers) : "Giữ nguyên";

            var activeRemoteTools = _net.DetectActiveRemoteTools();
            string remoteWarning = "";
            if (activeRemoteTools.Count > 0)
            {
                remoteWarning = L.T(
                    "⚠ CẢNH BÁO ĐIỀU KHIỂN TỪ XA (" + string.Join(", ", activeRemoteTools) + "):\r\nĐổi IP card đang giữ kết nối có thể làm rớt phiên điều khiển từ xa!\r\nHãy kiểm tra kỹ trước khi bấm Yes.\r\n\r\n",
                    "⚠ REMOTE SESSION WARNING (" + string.Join(", ", activeRemoteTools) + "):\r\nChanging IP on the active adapter may disconnect your remote session!\r\nPlease double-check before clicking Yes.\r\n\r\n");
            }

            var confirm = MessageBox.Show(
                remoteWarning +
                L.T("Xác nhận áp dụng cho " + selected.Count + " card mạng:\r\n\r\n", "Confirm apply for " + selected.Count + " adapter(s):\r\n\r\n") +
                summary + "\r\n\r\nDNS: " + dnsSummary + "\r\n" + L.T("Tùy chọn: ", "Options: ") + optText,
                L.T("Xác nhận cấu hình", "Confirm Configuration"),
                MessageBoxButtons.YesNo,
                activeRemoteTools.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            bool renameChecked = _chkRename.Checked;
            var allSnapshot = _adapters.ToList();
            var selectedSnapshot = selected.ToList();
            var options = new ApplyOptions
            {
                RenameEnabled = renameChecked,
                SetDns = _chkSetDns.Checked,
                DnsServers = dnsServers,
                ClearOldIpAndGw = _chkClearOld.Checked,
                DisableNetbios = _chkDisableNetbios.Checked,
                DisableFileSharing = _chkDisableFileShare.Checked,
                DisableQoS = _chkDisableQoS.Checked,
                DisableIPv6 = _chkDisableIPv6.Checked,
                DisablePowerSave = _chkDisablePowerSave.Checked,
                EnableIcmpFirewall = _chkEnableIcmpFirewall.Checked
            };
            var cfg = new AppConfig
            {
                LastPrefix = renameChecked ? _txtNamePrefix.Text.Trim() : "",
                SubnetBase = _txtSubnetBase.Text.Trim(),
                SubnetMask = _cmbSubnetMask.Text,
                StartOctet = (int)_numStartOctet.Value,
                Direction = _rbDesc.Checked ? "Down" : "Up",
                Gateway1 = _txtGw1.Text.Trim(),
                Gateway2 = _txtGw2.Text.Trim(),
                Dns1 = _txtDns1.Text.Trim(),
                Dns2 = _txtDns2.Text.Trim(),
                Language = L.Lang
            };

            SetBusy(true, "Đang sao lưu và áp dụng cấu hình...", 0, selectedSnapshot.Count, critical: true);
            _btnApply.Text = "ĐANG ÁP DỤNG...";

            try
            {
                string backupFile = await Task.Run(() => _net.SaveBackup(_backupDir, selectedSnapshot));
                WriteLog("Đã sao lưu cấu hình cũ vào: " + backupFile, "INFO");

                var result = await Task.Run(() => _net.ApplyConfiguration(
                    allSnapshot,
                    selectedSnapshot,
                    options,
                    WriteLog,
                    (cur, tot, txt) => ReportProgress(txt, cur, tot)));

                await Task.Run(() => _net.SaveConfig(_configPath, cfg));

                await ReloadAdaptersCoreAsync();
                if (renameChecked && result.okCount > 0)
                {
                    _txtNamePrefix.Text = GetNextPrefixSuggestion(cfg.LastPrefix, Array.Empty<string>());
                    RecalculatePreview();
                }

                string pingSummary = "";
                if (result.okCount > 0)
                {
                    ReportProgress("Đang chờ ổn định mạng & test Ping Gateway / 8.8.8.8...", 0, 0);
                    await Task.Delay(1200);

                    var appliedTargets = BuildAppliedPingTargets(selectedSnapshot);
                    var pingResults = await _net.TestConnectivityAsync(appliedTargets, 2, 1000, WriteLog);
                    pingSummary = "\r\n\r\n[KIỂM TRA PING SAU CẤU HÌNH]:\r\n" + FormatPingSummary(pingResults);
                }

                string onboardMsg = result.onboardNotices.Count > 0
                    ? "\r\n\r\n[THÔNG BÁO CARD ONBOARD] (Bạn hãy tự đổi tên nếu cần):\r\n" + string.Join("\r\n", result.onboardNotices)
                    : "";

                SetBusy(false, "Áp dụng hoàn tất (" + result.okCount + " OK, " + result.errCount + " lỗi)");
                MessageBox.Show(
                    "Hoàn tất! Thành công: " + result.okCount + " card | Lỗi: " + result.errCount + " card.\r\nFile sao lưu: " + backupFile + pingSummary + onboardMsg,
                    "Kết quả cấu hình",
                    MessageBoxButtons.OK,
                    result.errCount == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                WriteLog("LỖI TỔNG THỂ: " + ex.Message, "ERROR");
                SetBusy(false, "Lỗi cấu hình");
                MessageBox.Show("Có lỗi xảy ra: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _btnApply.Text = L.T("ÁP DỤNG", "APPLY");
                if (_isBusy) SetBusy(false, "Sẵn sàng");
            }
        }

        private async Task RollbackLastBackupAsync()
        {
            if (_isBusy) return;
            var backups = _net.ListBackups(_backupDir);
            if (backups.Count == 0)
            {
                MessageBox.Show("Chưa có file sao lưu nào để khôi phục.", "Rollback");
                return;
            }

            var chosen = ShowBackupPickerDialog(backups);
            if (chosen == null) return;

            if (MessageBox.Show(
                    "Khôi phục lại cấu hình từ mốc " + chosen.Timestamp.ToString("dd/MM/yyyy HH:mm:ss") +
                    " (" + chosen.AdapterCount + " card)?\r\nFile: " + chosen.FileName,
                    "Xác nhận Rollback",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            SetBusy(true, "Đang khôi phục cấu hình (Rollback)...", 0, chosen.AdapterCount, critical: true);
            try
            {
                await Task.Run(() => _net.RollbackFromFile(chosen.FilePath, WriteLog, (cur, tot, txt) => ReportProgress(txt, cur, tot)));
                await ReloadAdaptersCoreAsync();
                SetBusy(false, "Đã khôi phục mốc " + chosen.Timestamp.ToString("dd/MM/yyyy HH:mm:ss"));
                MessageBox.Show("Đã khôi phục cấu hình từ mốc:\r\n" + chosen.FileName, "Rollback thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi Rollback: " + ex.Message, "ERROR");
                SetBusy(false, "Lỗi Rollback");
                MessageBox.Show("Lỗi Rollback: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (_isBusy) SetBusy(false, "Sẵn sàng");
            }
        }

        private BackupEntry ShowBackupPickerDialog(List<BackupEntry> backups)
        {
            using (var dlg = new Form())
            {
                dlg.Text = "Chọn mốc sao lưu để khôi phục (Rollback)";
                dlg.Font = new Font("Segoe UI", 9F);
                dlg.BackColor = _clrBgMain;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MinimizeBox = false;
                dlg.MaximizeBox = false;
                dlg.ShowInTaskbar = false;
                dlg.ClientSize = new Size(D(720), D(440));
                dlg.Padding = new Padding(D(12));

                var lblHint = new Label
                {
                    Text = "Chọn mốc sao lưu muốn khôi phục (mới nhất ở trên cùng):",
                    Dock = DockStyle.Top,
                    Height = D(24),
                    Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                    ForeColor = Color.FromArgb(20, 45, 85),
                    TextAlign = ContentAlignment.MiddleLeft
                };

                var dgvBackups = new DataGridView
                {
                    Dock = DockStyle.Fill,
                    AllowUserToAddRows = false,
                    AllowUserToDeleteRows = false,
                    ReadOnly = true,
                    RowHeadersVisible = false,
                    SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                    MultiSelect = false,
                    BackgroundColor = Color.White,
                    BorderStyle = BorderStyle.FixedSingle,
                    CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                    GridColor = Color.FromArgb(230, 235, 242),
                    EnableHeadersVisualStyles = false,
                    ColumnHeadersHeight = D(30)
                };
                dgvBackups.RowTemplate.Height = D(26);
                dgvBackups.DefaultCellStyle.SelectionBackColor = Color.FromArgb(214, 232, 252);
                dgvBackups.DefaultCellStyle.SelectionForeColor = Color.FromArgb(18, 28, 42);
                dgvBackups.ColumnHeadersDefaultCellStyle.BackColor = _clrHeaderBg;
                dgvBackups.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(25, 38, 56);
                dgvBackups.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);

                dgvBackups.Columns.Add(new DataGridViewTextBoxColumn { Name = "colTime", HeaderText = "Thời gian", Width = D(135) });
                dgvBackups.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCount", HeaderText = "Số card", Width = D(68) });
                dgvBackups.Columns.Add(new DataGridViewTextBoxColumn { Name = "colPreview", HeaderText = "Tóm tắt card mạng", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = D(220) });
                dgvBackups.Columns.Add(new DataGridViewTextBoxColumn { Name = "colFile", HeaderText = "Tên file", Width = D(185) });

                foreach (var entry in backups)
                {
                    dgvBackups.Rows.Add(
                        entry.Timestamp.ToString("dd/MM/yyyy HH:mm:ss"),
                        entry.AdapterCount.ToString(),
                        entry.PreviewText,
                        entry.FileName);
                }

                var txtDetail = new TextBox
                {
                    Dock = DockStyle.Bottom,
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical,
                    Height = D(125),
                    BackColor = Color.FromArgb(24, 26, 31),
                    ForeColor = Color.FromArgb(220, 228, 235),
                    Font = new Font("Consolas", 8.5F),
                    BorderStyle = BorderStyle.FixedSingle
                };

                var pnlDetailWrap = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = D(152),
                    Padding = new Padding(0, D(8), 0, 0)
                };
                var lblDetail = new Label
                {
                    Text = "Chi tiết cấu hình sẽ khôi phục:",
                    Dock = DockStyle.Top,
                    Height = D(20),
                    Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                    ForeColor = _clrTextMuted
                };
                pnlDetailWrap.Controls.Add(txtDetail);
                pnlDetailWrap.Controls.Add(lblDetail);

                var pnlButtons = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom,
                    Height = D(42),
                    FlowDirection = FlowDirection.RightToLeft,
                    Padding = new Padding(0, D(8), 0, 0)
                };

                var btnCancel = MakeFlatButton("Hủy", 0, 0, D(92), D(30), new Font("Segoe UI", 9F));
                var btnOk = MakeFlatButton("Khôi phục mốc này", 0, 0, D(152), D(30), new Font("Segoe UI", 9F, FontStyle.Bold), true);
                btnOk.Margin = new Padding(0, 0, D(8), 0);
                btnOk.DialogResult = DialogResult.OK;
                btnCancel.DialogResult = DialogResult.Cancel;

                pnlButtons.Controls.Add(btnCancel);
                pnlButtons.Controls.Add(btnOk);

                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancel;

                void UpdateDetail()
                {
                    if (dgvBackups.SelectedRows.Count == 0)
                    {
                        txtDetail.Text = "";
                        return;
                    }
                    int idx = dgvBackups.SelectedRows[0].Index;
                    if (idx < 0 || idx >= backups.Count) return;

                    var entry = backups[idx];
                    var lines = entry.Items.Select(it =>
                    {
                        string ip = (it.IPs != null && it.IPs.Count > 0 && !string.IsNullOrWhiteSpace(it.IPs[0]))
                            ? (it.IPs[0] + "/" + it.PrefixLength)
                            : "DHCP";
                        string gw = (it.Gateways != null && it.Gateways.Count > 0) ? string.Join(", ", it.Gateways) : "Không";
                        string dns = (it.DNS != null && it.DNS.Count > 0) ? string.Join(", ", it.DNS) : "DHCP";
                        string flags = "NB=" + (it.NetbiosOption == 2 ? "Off" : "On") +
                                       " | v6=" + (it.IPv6Enabled ? "On" : "Off") +
                                       " | SMB=" + (it.FileShareEnabled ? "On" : "Off") +
                                       " | QoS=" + (it.QoSEnabled ? "On" : "Off");
                        return string.Format("• {0} (#{1}): {2} | GW: {3} | DNS: {4} [{5}]",
                            it.OriginalName, it.InterfaceIndex, ip, gw, dns, flags);
                    });
                    txtDetail.Text = string.Join("\r\n", lines);
                }

                dgvBackups.SelectionChanged += (s, e) => UpdateDetail();
                dgvBackups.CellDoubleClick += (s, e) =>
                {
                    if (e.RowIndex >= 0)
                    {
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                };

                dlg.Controls.Add(dgvBackups);
                dlg.Controls.Add(pnlDetailWrap);
                dlg.Controls.Add(pnlButtons);
                dlg.Controls.Add(lblHint);

                if (dgvBackups.Rows.Count > 0)
                {
                    dgvBackups.Rows[0].Selected = true;
                    UpdateDetail();
                }

                if (dlg.ShowDialog(this) != DialogResult.OK || dgvBackups.SelectedRows.Count == 0)
                    return null;

                int selectedIdx = dgvBackups.SelectedRows[0].Index;
                return (selectedIdx >= 0 && selectedIdx < backups.Count) ? backups[selectedIdx] : null;
            }
        }

        private void BuildGridContextMenu()
        {
            _ctxGrid = new ContextMenuStrip(this.components);
            _ctxGrid.Font = new Font("Segoe UI", 9F);

            _mnuMoveTop = new ToolStripMenuItem("Đưa lên đầu bảng (Nhận IP gốc)");
            _mnuMoveTop.Click += (s, e) => MoveSelectedAdapterToTop();

            _mnuBlink = new ToolStripMenuItem("Nháy cổng mạng này");
            _mnuBlink.Click += async (s, e) => await BlinkSelectedAdapterAsync();

            _mnuCopyIp = new ToolStripMenuItem("Copy IP hiện tại");
            _mnuCopyIp.Click += (s, e) => CopySelectedAdapterField(it => it.CurrentIPText, "IP hiện tại");

            _mnuCopyMac = new ToolStripMenuItem("Copy MAC Address");
            _mnuCopyMac.Click += (s, e) => CopySelectedAdapterField(it => it.MacAddress, "MAC Address");

            _mnuDhcp = new ToolStripMenuItem("Chuyển card này về DHCP");
            _mnuDhcp.Click += async (s, e) => await ResetSelectedAdapterToDhcpAsync();

            _mnuEnable = new ToolStripMenuItem("Bật card (Enable)");
            _mnuEnable.Click += async (s, e) => await ToggleSelectedAdapterPowerAsync(true);

            _mnuDisable = new ToolStripMenuItem("Tắt card (Disable)");
            _mnuDisable.Click += async (s, e) => await ToggleSelectedAdapterPowerAsync(false);

            _ctxGrid.Items.AddRange(new ToolStripItem[]
            {
                _mnuMoveTop,
                _mnuBlink,
                new ToolStripSeparator(),
                _mnuCopyIp,
                _mnuCopyMac,
                new ToolStripSeparator(),
                _mnuDhcp,
                _mnuEnable,
                _mnuDisable
            });

            _ctxGrid.Opening += (s, e) =>
            {
                var it = GetSelectedGridAdapter();
                if (it == null) { e.Cancel = true; return; }
                _mnuCopyIp.Enabled = !string.IsNullOrWhiteSpace(it.CurrentIPText);
                _mnuCopyMac.Enabled = !string.IsNullOrWhiteSpace(it.MacAddress);
                _mnuEnable.Enabled = it.Status != "Up";
                _mnuDisable.Enabled = it.Status == "Up";
            };
        }

        private AdapterItem GetSelectedGridAdapter()
        {
            if (_dgv == null || _dgv.SelectedRows.Count == 0) return null;
            int idx = _dgv.SelectedRows[0].Index;
            return (idx >= 0 && idx < _adapters.Count) ? _adapters[idx] : null;
        }

        private void MoveSelectedAdapterToTop()
        {
            var it = GetSelectedGridAdapter();
            if (it == null) return;

            _pinnedRootInterfaceIndex = it.InterfaceIndex;
            it.Selected = true;
            _adapters.Remove(it);
            _adapters.Insert(0, it);
            RecalculatePreview();
            if (_dgv.Rows.Count > 0)
            {
                _dgv.ClearSelection();
                _dgv.Rows[0].Selected = true;
            }
            WriteLog("Đã đưa [" + it.Name + "] lên đầu bảng để nhận IP gốc.", "INFO");
        }

        private void CopySelectedAdapterField(Func<AdapterItem, string> selector, string label)
        {
            var it = GetSelectedGridAdapter();
            if (it == null) return;
            string val = selector(it);
            if (string.IsNullOrWhiteSpace(val)) return;
            try
            {
                Clipboard.SetText(val);
                WriteLog("Đã copy " + label + " của [" + it.Name + "]: " + val, "INFO");
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi copy Clipboard: " + ex.Message, "WARN");
            }
        }

        private async Task ResetSelectedAdapterToDhcpAsync()
        {
            if (_isBusy) return;
            var it = GetSelectedGridAdapter();
            if (it == null) return;

            if (MessageBox.Show(
                    "Chuyển card '" + it.Name + "' (" + it.CurrentIPText + ") về chế độ DHCP (IP & DNS tự động)?",
                    "Chuyển về DHCP",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            SetBusy(true, "Đang chuyển '" + it.Name + "' về DHCP...", critical: true);
            try
            {
                await Task.Run(() => _net.ResetAdapterToDhcp(it.InterfaceIndex, WriteLog));
                await Task.Delay(1000);
                await ReloadAdaptersCoreAsync();
                SetBusy(false, "Đã chuyển '" + it.Name + "' về DHCP");
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi chuyển DHCP '" + it.Name + "': " + ex.Message, "ERROR");
                SetBusy(false, "Lỗi chuyển DHCP");
                MessageBox.Show("Lỗi chuyển DHCP: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task ToggleSelectedAdapterPowerAsync(bool enable)
        {
            if (_isBusy) return;
            var it = GetSelectedGridAdapter();
            if (it == null) return;

            string actionLabel = enable ? "Bật (Enable)" : "Tắt (Disable)";
            if (MessageBox.Show(
                    actionLabel + " card mạng '" + it.Name + "' (" + it.Description + ")?",
                    actionLabel + " card mạng",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            SetBusy(true, "Đang " + actionLabel.ToLowerInvariant() + " '" + it.Name + "'...");
            try
            {
                await Task.Run(() => _net.SetAdapterEnabled(it.InterfaceIndex, enable));
                WriteLog("Đã " + actionLabel.ToLowerInvariant() + " card '" + it.Name + "'.", "OK");
                await Task.Delay(800);
                await ReloadAdaptersCoreAsync();
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi " + actionLabel.ToLowerInvariant() + " '" + it.Name + "': " + ex.Message, "ERROR");
            }
            finally
            {
                SetBusy(false, "Sẵn sàng");
            }
        }

        private async Task BlinkSelectedAdapterAsync()
        {
            if (_isBusy) return;
            if (_dgv.SelectedRows.Count == 0)
            {
                MessageBox.Show("Hãy chọn 1 card mạng để nháy cổng (Tắt -> Bật lại).", "Thông báo");
                return;
            }
            var it = _adapters[_dgv.SelectedRows[0].Index];
            if (MessageBox.Show("Tắt card '" + it.Name + "' (" + it.Description + ") trong 2 giây rồi bật lại để nhận biết đèn cổng switch?", "Nháy cổng mạng", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            SetBusy(true, "Đang nháy cổng '" + it.Name + "'...");
            try
            {
                WriteLog("Đang nháy cổng '" + it.Name + "'...", "INFO");
                await _net.BlinkAdapterAsync(it.InterfaceIndex);
                await ReloadAdaptersCoreAsync();
                WriteLog("Đã bật lại '" + it.Name + "'.", "OK");
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi nháy cổng '" + it.Name + "': " + ex.Message, "ERROR");
            }
            finally
            {
                SetBusy(false, "Sẵn sàng");
            }
        }

        private async Task TestConnectivityAsync()
        {
            if (_isBusy) return;
            var targets = BuildPingTargets();

            SetBusy(true, "Đang Test Ping Gateway & 8.8.8.8...", 0, 0);
            _btnTestPing.Text = "Đang Ping...";
            try
            {
                WriteLog("--- Bắt đầu Test Ping thông mạng ---", "INFO");
                var results = await _net.TestConnectivityAsync(targets, 3, 1000, WriteLog);

                bool allOk = results.All(r => r.Reachable);
                SetBusy(false, allOk ? "Ping thông mạng: Tất cả đạt" : "Ping hoàn tất (có mục không phản hồi)");
                MessageBox.Show(
                    "Kết quả kiểm tra thông mạng:\r\n\r\n" + FormatPingSummary(results),
                    "Test Ping Gateway & 8.8.8.8",
                    MessageBoxButtons.OK,
                    allOk ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi Test Ping: " + ex.Message, "ERROR");
                SetBusy(false, "Lỗi Test Ping");
                MessageBox.Show("Lỗi Test Ping: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _btnTestPing.Text = L.T("Test Ping mạng", "Test Ping");
                if (_isBusy) SetBusy(false, "Sẵn sàng");
            }
        }

        private List<PingTarget> BuildPingTargets()
        {
            var targets = new List<PingTarget>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddTarget(string label, string addr)
            {
                string trimmed = (addr ?? "").Trim();
                if (NetworkService.IsValidIPv4(trimmed) && seen.Add(trimmed))
                    targets.Add(new PingTarget { Label = label, Address = trimmed });
            }

            AddTarget("Gateway 1", _txtGw1.Text);
            AddTarget("Gateway 2", _txtGw2.Text);

            var activeAdapters = _adapters.Any(a => a.Selected)
                ? _adapters.Where(a => a.Selected)
                : _adapters.Where(a => a.Status == "Up");

            foreach (var adapter in activeAdapters)
            {
                foreach (string gw in adapter.CurrentGWs)
                    AddTarget("Gateway đang dùng", gw);
            }

            AddTarget("Internet (8.8.8.8)", "8.8.8.8");
            return targets;
        }

        private static List<PingTarget> BuildAppliedPingTargets(IList<AdapterItem> selectedSnapshot)
        {
            var targets = new List<PingTarget>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int gwIdx = 1;

            foreach (var it in selectedSnapshot)
            {
                string gw = (it.NewGateway ?? "").Trim();
                if (NetworkService.IsValidIPv4(gw) && seen.Add(gw))
                    targets.Add(new PingTarget { Label = "Gateway " + gwIdx++, Address = gw });
            }

            if (seen.Add("8.8.8.8"))
                targets.Add(new PingTarget { Label = "Internet (8.8.8.8)", Address = "8.8.8.8" });

            return targets;
        }

        private static string FormatPingSummary(IList<PingTargetResult> results)
        {
            return string.Join("\r\n", results.Select(r =>
                r.Reachable
                    ? " ✓ " + r.Label + " (" + r.Address + "): THÔNG (" + r.Received + "/" + r.Sent + " gói, TB " + r.AvgMs + "ms, min " + r.MinMs + "ms / max " + r.MaxMs + "ms)"
                    : " ✗ " + r.Label + " (" + r.Address + "): KHÔNG PHẢN HỒI (0/" + r.Sent + " gói - " + r.LastStatus + ")"));
        }

        private void SetBusy(bool busy, string statusText = null, int current = 0, int total = 0, bool critical = false)
        {
            _isBusy = busy;
            _isCriticalBusy = busy && critical;

            if (_pnlTop != null) _pnlTop.Enabled = !busy;
            if (_flwToolbarBtns != null) _flwToolbarBtns.Enabled = !busy;
            if (_dgv != null) _dgv.Enabled = !busy;

            if (!busy)
                UpdateInputStates();

            if (_lblStatus != null)
            {
                if (busy && !string.IsNullOrEmpty(statusText))
                {
                    _lblStatus.Text = statusText;
                    _lblStatus.ForeColor = Color.FromArgb(125, 211, 252);
                }
                else if (!busy)
                {
                    _lblStatus.Text = GetDefaultLogHeaderText();
                    _lblStatus.ForeColor = Color.FromArgb(200, 210, 224);
                }
            }

            if (_prgStatus != null)
            {
                _prgStatus.Visible = busy;
                if (busy)
                {
                    if (total > 0)
                    {
                        _prgStatus.Style = ProgressBarStyle.Continuous;
                        _prgStatus.Maximum = total;
                        _prgStatus.Value = Math.Max(0, Math.Min(total, current));
                    }
                    else
                    {
                        _prgStatus.Style = ProgressBarStyle.Marquee;
                        _prgStatus.MarqueeAnimationSpeed = 30;
                    }
                }
                else
                {
                    _prgStatus.Style = ProgressBarStyle.Continuous;
                    _prgStatus.Value = 0;
                }
            }
        }

        private void ReportProgress(string statusText, int current, int total)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action(() => ReportProgress(statusText, current, total)));
                return;
            }

            if (_lblStatus != null && !string.IsNullOrEmpty(statusText))
                _lblStatus.Text = statusText;

            if (_prgStatus != null && _prgStatus.Visible)
            {
                if (total > 0)
                {
                    if (_prgStatus.Style != ProgressBarStyle.Continuous)
                        _prgStatus.Style = ProgressBarStyle.Continuous;
                    _prgStatus.Maximum = total;
                    _prgStatus.Value = Math.Max(0, Math.Min(total, current));
                }
                else if (_prgStatus.Style != ProgressBarStyle.Marquee)
                {
                    _prgStatus.Style = ProgressBarStyle.Marquee;
                    _prgStatus.MarqueeAnimationSpeed = 30;
                }
            }
        }

        private void WriteLog(string message, string level)
        {
            if (_txtLog == null || _txtLog.IsDisposed || !this.IsHandleCreated) return;
            if (_txtLog.InvokeRequired)
            {
                _txtLog.BeginInvoke(new Action(() => WriteLog(message, level)));
                return;
            }
            _txtLog.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "][" + level + "] " + message + "\r\n");
            _txtLog.SelectionStart = _txtLog.TextLength;
            _txtLog.ScrollToCaret();
        }

        private static int GetPrefixLengthFromCombo(string text)
        {
            var m = Regex.Match(text ?? "", @"/(\d{1,2})");
            return m.Success && int.TryParse(m.Groups[1].Value, out int p) ? p : 24;
        }

        private static string ResolveGatewayForRow(string role, string gw1, string gw2)
        {
            switch (role)
            {
                case "Gateway 1": return (gw1 ?? "").Trim();
                case "Gateway 2": return (gw2 ?? "").Trim();
                default: return "";
            }
        }

        private static string GetNextPrefixSuggestion(string lastPrefix, string[] existingNames)
        {
            string used = lastPrefix;
            if (string.IsNullOrWhiteSpace(used))
            {
                foreach (string n in existingNames)
                {
                    var m = Regex.Match(n ?? "", @"^([a-zA-Z]+)\d{1,3}(?:on)?$");
                    if (m.Success) { used = m.Groups[1].Value.ToLowerInvariant(); break; }
                }
            }
            if (string.IsNullOrWhiteSpace(used)) return PrefixCycle[0];
            int idx = Array.IndexOf(PrefixCycle, used.ToLowerInvariant());
            return idx >= 0 ? PrefixCycle[(idx + 1) % PrefixCycle.Length] : PrefixCycle[0];
        }

        #region UI Factory Helpers

        private GroupBox CreateCard(string title)
        {
            return new GroupBox
            {
                Text = title,
                Dock = DockStyle.Fill,
                Margin = new Padding(D(4), D(2), D(4), D(2)),
                Padding = new Padding(D(8), D(4), D(8), D(6)),
                BackColor = _clrCardBg,
                ForeColor = Color.FromArgb(20, 45, 85),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
        }

        private TableLayoutPanel MakeCardGrid(int rowCount)
        {
            return new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = rowCount,
                Padding = new Padding(D(2), D(4), D(2), D(2))
            };
        }

        private TableLayoutPanel MakeTwoColRow(float p1, float p2, int height)
        {
            var p = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 1, 0, D(3)), Height = height };
            p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, p1));
            p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, p2));
            return p;
        }

        private Label MakeCellLabel(string text, Font font) => new Label
        {
            Text = text,
            Font = font,
            ForeColor = Color.Black,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, D(5), D(8), D(5))
        };

        private Label MakeInlineMuted(string text, Font font) => new Label
        {
            Text = text,
            Font = font,
            ForeColor = _clrTextMuted,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };

        private CheckBox MakeFlowOptionCheck(string text, bool isChecked, Font font) => new ModernCheckBox(_dpiScale)
        {
            Text = text,
            Font = font,
            ForeColor = Color.Black,
            Checked = isChecked,
            AutoSize = true,
            Margin = new Padding(0, D(1), 0, D(2))
        };

        internal static void DrawBlueCheckBox(Graphics g, Rectangle rect, bool isChecked, bool isHovered, bool isEnabled)
        {
            var oldSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                float radius = Math.Max(2f, rect.Width * 0.22f);
                using (var path = CreateRoundedRect(rect, radius))
                {
                    if (isChecked)
                    {
                        Color fill = !isEnabled
                            ? Color.FromArgb(158, 197, 236)
                            : (isHovered ? Color.FromArgb(0, 82, 164) : Color.FromArgb(0, 102, 204));
                        using (var br = new SolidBrush(fill))
                            g.FillPath(br, path);

                        float penW = Math.Max(1.6f, rect.Width * 0.14f);
                        using (var pen = new Pen(Color.White, penW) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        {
                            var pts = new[]
                            {
                                new PointF(rect.X + rect.Width * 0.22f, rect.Y + rect.Height * 0.52f),
                                new PointF(rect.X + rect.Width * 0.43f, rect.Y + rect.Height * 0.73f),
                                new PointF(rect.X + rect.Width * 0.78f, rect.Y + rect.Height * 0.28f)
                            };
                            g.DrawLines(pen, pts);
                        }
                    }
                    else
                    {
                        using (var br = new SolidBrush(isEnabled ? Color.White : Color.FromArgb(242, 244, 247)))
                            g.FillPath(br, path);
                        Color border = !isEnabled
                            ? Color.FromArgb(197, 205, 214)
                            : (isHovered ? Color.FromArgb(0, 102, 204) : Color.FromArgb(140, 149, 159));
                        using (var pen = new Pen(border, 1.25f))
                            g.DrawPath(pen, path);
                    }
                }
            }
            finally
            {
                g.SmoothingMode = oldSmooth;
            }
        }

        private static GraphicsPath CreateRoundedRect(Rectangle rect, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2f;
            float r = rect.X + rect.Width - 1f;
            float b = rect.Y + rect.Height - 1f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(r - d, rect.Y, d, d, 270, 90);
            path.AddArc(r - d, b - d, d, d, 0, 90);
            path.AddArc(rect.X, b - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private sealed class ModernCheckBox : CheckBox
        {
            private readonly float _dpi;
            private bool _hovered;

            public ModernCheckBox(float dpiScale)
            {
                _dpi = dpiScale;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
                Cursor = Cursors.Hand;
                UseMnemonic = true;
            }

            protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

            public override Size GetPreferredSize(Size proposedSize)
            {
                int box = (int)Math.Round(15 * _dpi);
                int gap = (int)Math.Round(6 * _dpi);
                var ts = TextRenderer.MeasureText(Text ?? "", Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
                return new Size(box + gap + ts.Width + 4, Math.Max(box + 4, ts.Height + 4));
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Color bg = Parent != null ? Parent.BackColor : BackColor;
                using (var br = new SolidBrush(bg))
                    e.Graphics.FillRectangle(br, ClientRectangle);

                int box = (int)Math.Round(15 * _dpi);
                int gap = (int)Math.Round(6 * _dpi);
                int y = (Height - box) / 2;
                var boxRect = new Rectangle(1, y, box, box);
                DrawBlueCheckBox(e.Graphics, boxRect, Checked, _hovered, Enabled);

                var textRect = new Rectangle(boxRect.Right + gap, 0, Math.Max(0, Width - boxRect.Right - gap), Height);
                Color fg = Enabled ? ForeColor : Color.FromArgb(148, 163, 184);
                TextRenderer.DrawText(e.Graphics, Text ?? "", Font, textRect, fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }

        private sealed class ModernComboBox : ComboBox
        {
            private const int WM_PAINT = 0x000F;
            private readonly float _dpi;
            private bool _hovered;

            public ModernComboBox(float dpiScale)
            {
                _dpi = dpiScale;
                DropDownStyle = ComboBoxStyle.DropDownList;
                FlatStyle = FlatStyle.Flat;
                DrawMode = DrawMode.OwnerDrawFixed;
                ItemHeight = Math.Max(18, (int)Math.Round(18 * dpiScale));
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
            protected override void OnDropDown(EventArgs e) { Invalidate(); base.OnDropDown(e); }
            protected override void OnDropDownClosed(EventArgs e) { Invalidate(); base.OnDropDownClosed(e); }
            protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
            protected override void OnSelectedIndexChanged(EventArgs e) { Invalidate(); base.OnSelectedIndexChanged(e); }

            protected override void OnDrawItem(DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                Color bg = selected ? Color.FromArgb(224, 238, 255) : Color.White;
                Color fg = selected ? Color.FromArgb(12, 42, 92) : Color.FromArgb(18, 28, 42);
                using (var br = new SolidBrush(bg))
                    e.Graphics.FillRectangle(br, e.Bounds);
                string text = GetItemText(Items[e.Index]);
                var textRect = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 10), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, text, Font, textRect, fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg != WM_PAINT || Width <= 0 || Height <= 0 || !IsHandleCreated) return;
                try
                {
                    using (var g = Graphics.FromHwnd(Handle))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        Color bg = !Enabled
                            ? Color.FromArgb(241, 245, 249)
                            : (_hovered ? Color.FromArgb(248, 251, 255) : Color.White);
                        Color border = !Enabled
                            ? Color.FromArgb(212, 220, 230)
                            : ((_hovered || Focused || DroppedDown) ? Color.FromArgb(0, 102, 204) : Color.FromArgb(184, 194, 206));

                        using (var outerBr = new SolidBrush(Parent != null ? Parent.BackColor : Color.White))
                            g.FillRectangle(outerBr, new Rectangle(0, 0, Width, Height));

                        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
                        using (var path = CreateRoundedRect(rect, 3f))
                        {
                            using (var br = new SolidBrush(bg))
                                g.FillPath(br, path);
                            using (var pen = new Pen(border, 1f))
                                g.DrawPath(pen, path);
                        }

                        int arrowW = (int)Math.Round(20 * _dpi);
                        var textRect = new Rectangle(6, 0, Math.Max(0, Width - arrowW - 8), Height);
                        string text = SelectedIndex >= 0 ? GetItemText(Items[SelectedIndex]) : Text;
                        Color fg = Enabled ? Color.FromArgb(18, 28, 42) : Color.FromArgb(148, 163, 184);
                        TextRenderer.DrawText(g, text ?? "", Font, textRect, fg,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);

                        float cx = Width - (arrowW / 2f) - 1f;
                        float cy = Height / 2f;
                        float hs = 3.2f * _dpi;
                        Color chevClr = !Enabled
                            ? Color.FromArgb(148, 163, 184)
                            : ((_hovered || DroppedDown) ? Color.FromArgb(0, 102, 204) : Color.FromArgb(71, 85, 105));
                        using (var pen = new Pen(chevClr, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        {
                            g.DrawLines(pen, new[]
                            {
                                new PointF(cx - hs, cy - hs * 0.45f),
                                new PointF(cx, cy + hs * 0.55f),
                                new PointF(cx + hs, cy - hs * 0.45f)
                            });
                        }
                    }
                }
                catch { }
            }
        }

        private Button MakeGridButton(string text, Font font, bool isPrimary = false)
        {
            var btn = new Button
            {
                Text = text,
                Font = font,
                Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(0)
            };
            ApplyButtonStyle(btn, isPrimary);
            return btn;
        }

        private Button MakeAutoToolbarButton(string text, Font font)
        {
            var btn = new Button
            {
                Text = text,
                Font = font,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(D(6), D(2), D(6), D(2)),
                MinimumSize = new Size(0, D(26)),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, D(6), 0)
            };
            ApplyButtonStyle(btn, false);
            return btn;
        }

        private Button MakeFlatButton(string text, int x, int y, int w, int h, Font font, bool isPrimary = false)
        {
            var btn = new Button
            {
                Text = text,
                Font = font,
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            ApplyButtonStyle(btn, isPrimary);
            return btn;
        }

        private void ApplyButtonStyle(Button btn, bool isPrimary)
        {
            if (isPrimary)
            {
                btn.BackColor = _clrPrimary;
                btn.ForeColor = Color.White;
                btn.FlatAppearance.BorderSize = 0;
                btn.FlatAppearance.MouseOverBackColor = _clrPrimaryHover;
            }
            else
            {
                btn.BackColor = _clrBtnBg;
                btn.ForeColor = Color.FromArgb(30, 36, 44);
                btn.FlatAppearance.BorderColor = _clrBorder;
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.MouseOverBackColor = _clrBtnHover;
            }
        }

        #endregion
    }
}
