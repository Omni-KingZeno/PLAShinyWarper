using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;
using EtumrepMMO.Lib;
using PKHeX.Core;
using PLAShinyWarper.Core;
using PLAShinyWarper.UI;

namespace PLAShinyWarper
{
    public partial class PLAWarpWindow : Form
    {
        private const string ConfigFile = "config.txt";
        private const string PositionsFile = "positions.txt";

        private readonly PLAConnection _conn = new();
        private readonly ShinyHuntBot _bot;
        private readonly MmoTraceRecorder _mmoTracer = new();
        private readonly List<Vector3> _positions = [];
        private List<LiveSpawnEntry> _liveSpawns = [];
        private List<OutbreakEntry> _outbreaks = [];
        private List<LiveSpawnEntry> _distortions = [];
        private List<BattleWildEntry> _battleWilds = [];
        private List<LandmarkNode> _treeCatalogEntries = [];
        private List<LandmarkLiveEntry> _treeLiveEntries = [];
        private bool _plotTreesOnMap;
        private LiveSpawnEntry? _latestShiny;

        private readonly System.Windows.Forms.Timer _livePollTimer = new() { Interval = 2000 };
        private bool _pollBusy;

        // Top Bar
        private ComboBox _cmbProtocol = null!;
        private Label _lblConnTarget = null!;
        private TextBox _txtConnTarget = null!;
        private Button _btnConnect = null!;
        private Button _btnDisconnect = null!;
        private string _savedIp = "192.168.1.65";
        private string _savedUsbPort = "";
        private bool _updatingConnTarget;
        private Label _lblStatus = null!;
        private ComboBox _cmbArea = null!;
        private Button _btnSyncTrainer = null!;
        private Label _lblTrainer = null!;
        private Label _lblPlayerPos = null!;
        private NumericUpDown _numTpYOffset = null!;
        private CheckBox _chkInvincible = null!;

        // Always-visible shiny alert banner
        private Panel _pnlShinyBanner = null!;
        private Label _lblShinyBanner = null!;

        // Tabs
        private TabControl _tabs = null!;

        // Tab 1: Warper & Env
        private ListBox _lstPositions = null!;
        private NumericUpDown _numStep = null!;
        private NumericUpDown _numHour = null!;
        private NumericUpDown _numMinute = null!;
        private NumericUpDown _numSecond = null!;
        private Label _lblTimePeriod = null!;
        private ComboBox _cmbWeather = null!;
        private Label _lblWeather = null!;

        // Tab 2: Live Shinies & Map
        private HisuiMapControl _map = null!;
        private DataGridView _dgvLive = null!;
        private CheckBox _chkAutoPoll = null!;
        private CheckBox _chkLookahead = null!;
        private CheckBox _chkShiniesOnly = null!;
        private CheckBox _chkShowRegular = null!;
        private PictureBox _picLiveSprite = null!;
        private Label _lblLiveDetail = null!;

        // Tab 3: Outbreaks & MMO Permuter
        private DataGridView _dgvOutbreaks = null!;
        private ComboBox _cmbOutbreakCriteria = null!;
        private ComboBox _cmbOutbreakPathFilter = null!;
        private NumericUpDown _numOutbreakDepth = null!;
        private CheckBox _chkOutbreakPermuteOnScan = null!;
        private PictureBox _picOutbreakSprite = null!;
        private Label _lblOutbreakDetail = null!;
        private RichTextBox _rtbOutbreakPermute = null!;
        private Label _lblOutbreakStatus = null!;
        private Button _btnOutbreakTrace = null!;

        // Tab 4: Auto Shiny Hunter
        private ComboBox _cmbHuntMode = null!;
        private ComboBox _cmbHuntOutbreakCriteria = null!;
        private ComboBox _cmbHuntOutbreakPathFilter = null!;
        private CheckBox _chkHuntShiny = null!;
        private CheckBox _chkHuntAlpha = null!;
        private CheckBox _chkHuntSquare = null!;
        private NumericUpDown _numHuntMinIV = null!;
        private NumericUpDown _numHuntMaxAdvances = null!;
        private TextBox _txtHuntSpecies = null!;
        private NumericUpDown _numHuntPollMs = null!;
        private TextBox _txtCampCoords = null!;
        private TextBox _txtSpawnCoords = null!;
        private CheckBox _chkHuntTpOnMatch = null!;
        private CheckBox _chkHuntInvincible = null!;
        private CheckBox _chkHuntHomeOnMatch = null!;
        private CheckBox _chkHuntRunToProf = null!;
        private Button _btnHuntStart = null!;
        private Button _btnHuntStop = null!;
        private Button _btnHuntContinue = null!;
        private Label _lblHuntStats = null!;
        private RichTextBox _rtbHuntLog = null!;

        // Tab 5: Multi-Spawners & Distortions
        private ComboBox _cmbMultiPreset = null!;
        private Label _lblMultiInfo = null!;
        private NumericUpDown _numMultiGroupId = null!;
        private TextBox _txtMultiSeed = null!;
        private ComboBox _cmbMultiCriteria = null!;
        private RichTextBox _rtbMultiOutput = null!;
        private DataGridView _dgvDistortions = null!;

        // Tab 6: Seed Reverser & Battle
        private ListBox _lstReverserFiles = null!;
        private RadioButton _rbRevFiles = null!;
        private RadioButton _rbRevBattle = null!;
        private RadioButton _rbRevBox = null!;
        private NumericUpDown _numRevBox = null!;
        private NumericUpDown _numRevStart = null!;
        private NumericUpDown _numRevCount = null!;
        private NumericUpDown _numRevMaxRolls = null!;
        private ComboBox _cmbRevMode = null!;
        private TextBox _txtRevResult = null!;
        private DataGridView _dgvBattle = null!;
        private PictureBox _picBattleSprite = null!;
        private Label _lblBattleDetail = null!;

        // Tab 7: Trees & Landmarks
        private ComboBox _cmbTreeViewMode = null!;
        private ComboBox _cmbTreeKindFilter = null!;
        private ComboBox _cmbTreeSpeciesFilter = null!;
        private CheckBox _chkTreeShakingOnly = null!;
        private CheckBox _chkTreeShinyOnly = null!;
        private CheckBox _chkTreeLookahead = null!;
        private NumericUpDown _numTreeMaxAdv = null!;
        private Button _btnTreeScanRam = null!;
        private Button _btnTreeTeleport = null!;
        private Button _btnTreePlotMap = null!;
        private Label _lblTreeStatus = null!;
        private DataGridView _dgvTrees = null!;
        private PictureBox _picTreeSprite = null!;
        private RichTextBox _rtbTreeDetail = null!;
        private bool _updatingTreeFilters;
        private Font? _dgvTreesBoldFont;
        private readonly List<Control> _liveControls = [];

        private T RequireConnection<T>(T ctrl) where T : Control
        {
            _liveControls.Add(ctrl);
            return ctrl;
        }

        private bool EnsureConnected(bool silent = false)
        {
            if (_conn.IsConnected)
                return true;
            if (!silent)
                MessageBox.Show("Connect to a Switch first.", "Not Connected", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        public PLAWarpWindow()
        {
            InitializeComponent();
            Font = new Font("Segoe UI", 9f);
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            _bot = new ShinyHuntBot(_conn);
            WireBotEvents();
            SuspendLayout();
            BuildDashboard();
            ResumeLayout(true);
            UpdateConnectionUI();

            Load += OnFormLoaded;
            FormClosing += (_, _) =>
            {
                _livePollTimer.Stop();
                _bot.Stop();
                if (_mmoTracer.IsRecording)
                {
                    try { _mmoTracer.StopAndSaveAsync().GetAwaiter().GetResult(); } catch { }
                }
                _dgvTreesBoldFont?.Dispose();
                _dgvTreesBoldFont = null;
            };

            _livePollTimer.Tick += async (_, _) => await AutoPollTickAsync();
        }

        private void WireBotEvents()
        {
            _mmoTracer.OnStatus += msg => SafeInvoke(() => _lblOutbreakStatus.Text = msg);
            _bot.OnLog += msg => SafeInvoke(() => AppendHuntLog(msg));
            _bot.OnStateChanged += state => SafeInvoke(() => _lblHuntStats.Tag = state);
            _bot.OnStatsChanged += (attempts, matches, elapsed) => SafeInvoke(() =>
            {
                string state = _lblHuntStats.Tag as string ?? "Idle";
                _lblHuntStats.Text = $"State: {state}  |  Attempts: {attempts}  |  Matches: {matches}  |  Elapsed: {elapsed:hh\\:mm\\:ss}";
            });
            _bot.OnMatchFound += (desc, pos) => SafeInvoke(() =>
            {
                if (pos.HasValue)
                    ShowShinyBanner($"BOT MATCH: {desc}", pos.Value);
                System.Media.SystemSounds.Exclamation.Play();
            });
        }

        private void SafeInvoke(Action action)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
                BeginInvoke(action);
            else
                action();
        }

        private void OnFormLoaded(object? sender, EventArgs e)
        {
            if (File.Exists(ConfigFile))
            {
                _savedIp = File.ReadAllText(ConfigFile).Trim();
                if (_cmbProtocol.SelectedIndex == 0)
                {
                    _updatingConnTarget = true;
                    try { _txtConnTarget.Text = _savedIp; }
                    finally { _updatingConnTarget = false; }
                }
            }

            LoadPositions();
            _map.SetArea(CurrentArea);
            UpdateCampDefaultText();
            UpdateMultiInfo();
            RefreshTreeCatalog();
        }

        private HisuiArea CurrentArea => _cmbArea.SelectedIndex >= 0 ? (HisuiArea)_cmbArea.SelectedIndex : HisuiArea.ObsidianFieldlands;
        private float TeleportYOffset => (float)_numTpYOffset.Value;

        private void BuildDashboard()
        {
            var root = MakeSingleColTable(3, new Padding(6));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            root.Controls.Add(BuildTopBar(), 0, 0);
            root.Controls.Add(BuildShinyBanner(), 0, 1);

            _tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Padding = new Point(S(14), S(6)),
                SizeMode = TabSizeMode.Normal,
                Multiline = true,
            };
            _tabs.TabPages.Add(BuildWarperTab());
            _tabs.TabPages.Add(BuildLiveMapTab());
            _tabs.TabPages.Add(BuildOutbreaksTab());
            _tabs.TabPages.Add(BuildHunterTab());
            _tabs.TabPages.Add(BuildMultiDistortionTab());
            _tabs.TabPages.Add(BuildReverserBattleTab());
            _tabs.TabPages.Add(BuildTreesLandmarksTab());

            root.Controls.Add(_tabs, 0, 2);
            Controls.Add(root);
        }

        private Control BuildTopBar()
        {
            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(4),
                Margin = new Padding(0, 0, 0, 4),
                BackColor = Color.FromArgb(240, 244, 250),
                BorderStyle = BorderStyle.FixedSingle,
            };

            _cmbProtocol = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(78), Margin = new Padding(2, 4, 6, 0) };
            _cmbProtocol.Items.AddRange(["Wi-Fi", "USB"]);
            _cmbProtocol.SelectedIndex = 0;
            _cmbProtocol.SelectedIndexChanged += (_, _) => UpdateConnectionModeUI();
            panel.Controls.Add(_cmbProtocol);

            _lblConnTarget = new Label { Text = "IP:", AutoSize = true, Margin = new Padding(2, 7, 2, 0) };
            panel.Controls.Add(_lblConnTarget);
            _txtConnTarget = new TextBox { Width = S(130), Text = _savedIp, PlaceholderText = "192.168.1.65", Margin = new Padding(0, 4, 6, 0) };
            _txtConnTarget.TextChanged += (_, _) =>
            {
                if (_updatingConnTarget) return;
                if (_cmbProtocol.SelectedIndex == 0)
                {
                    _savedIp = _txtConnTarget.Text;
                    try { File.WriteAllText(ConfigFile, _savedIp); } catch { }
                }
                else
                {
                    _savedUsbPort = _txtConnTarget.Text;
                }
            };
            panel.Controls.Add(_txtConnTarget);

            _btnConnect = MakeBtn("Connect", 86, async (_, _) => await ConnectAsync());
            _btnDisconnect = MakeBtn("Disconnect", 82, async (_, _) => await DisconnectAsync());
            _btnDisconnect.Enabled = false;
            panel.Controls.Add(_btnConnect);
            panel.Controls.Add(_btnDisconnect);

            _lblStatus = new Label
            {
                Text = "  Disconnected  ",
                AutoSize = true,
                BackColor = Color.FromArgb(148, 163, 184),
                ForeColor = Color.White,
                Padding = new Padding(4, 3, 4, 3),
                Margin = new Padding(6, 5, 10, 0),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            };
            panel.Controls.Add(_lblStatus);

            panel.Controls.Add(new Label { Text = "Area:", AutoSize = true, Margin = new Padding(2, 7, 2, 0) });
            _cmbArea = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(180), Margin = new Padding(0, 4, 6, 0) };
            foreach (var a in PLAOffsets.AllAreas)
                _cmbArea.Items.Add(PLAOffsets.GetAreaDisplayName(a));
            _cmbArea.SelectedIndex = 0;
            _cmbArea.SelectedIndexChanged += (_, _) =>
            {
                _map.SetArea(CurrentArea);
                UpdateCampDefaultText();
                _conn.ClearLandmarkCache();
                RefreshTreeCatalog();
            };
            panel.Controls.Add(_cmbArea);

            _btnSyncTrainer = RequireConnection(MakeBtn("Sync Dex & Charm", 125, async (_, _) => await SyncTrainerAsync()));
            panel.Controls.Add(_btnSyncTrainer);

            _lblTrainer = new Label { Text = "Dex: Not synced", AutoSize = true, Margin = new Padding(6, 7, 10, 0), ForeColor = Color.FromArgb(51, 65, 85) };
            panel.Controls.Add(_lblTrainer);

            panel.Controls.Add(new Label { Text = "Player:", AutoSize = true, Margin = new Padding(4, 7, 2, 0) });
            _lblPlayerPos = new Label { Text = "(-, -, -)", AutoSize = true, Margin = new Padding(0, 7, 10, 0), Font = new Font("Consolas", 9f) };
            panel.Controls.Add(_lblPlayerPos);

            panel.Controls.Add(new Label { Text = "TP Y+:", AutoSize = true, Margin = new Padding(2, 7, 2, 0) });
            _numTpYOffset = new NumericUpDown { DecimalPlaces = 1, Increment = 0.5M, Minimum = -10, Maximum = 50, Value = 2.0M, Width = S(64), Margin = new Padding(0, 4, 8, 0) };
            panel.Controls.Add(_numTpYOffset);

            _chkInvincible = RequireConnection(new CheckBox { Text = "Invincible", AutoSize = true, Margin = new Padding(4, 6, 4, 0) });
            _chkInvincible.CheckedChanged += async (_, _) =>
            {
                if (!_conn.IsConnected) return;
                try { await _conn.SetInvincibleAsync(_chkInvincible.Checked); }
                catch (Exception ex) { ShowErr(ex); }
            };
            panel.Controls.Add(_chkInvincible);

            return panel;
        }

        private Control BuildShinyBanner()
        {
            var banner = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(0, S(36)),
                Visible = false,
                BackColor = Color.FromArgb(254, 240, 138),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(8, 4, 8, 4),
                ColumnCount = 2,
                RowCount = 1,
            };
            banner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            banner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            banner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _pnlShinyBanner = banner;

            _lblShinyBanner = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(113, 63, 18),
            };

            var bannerBtns = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = Padding.Empty,
            };
            var btnJump = MakeBtn("Jump to Live Shinies", 145, (_, _) => { _tabs.SelectedIndex = 1; _chkShiniesOnly.Checked = true; });
            var btnTp = RequireConnection(MakeBtn("Teleport to Latest Shiny", 160, async (_, _) =>
            {
                if (_latestShiny is not null)
                    await TeleportSafeAsync(_latestShiny.Position);
            }));
            var btnDismiss = MakeBtn("×", 28, (_, _) => _pnlShinyBanner.Visible = false);
            btnDismiss.MinimumSize = new Size(S(30), S(26));
            btnDismiss.Padding = new Padding(S(4), S(2), S(4), S(2));
            bannerBtns.Controls.AddRange([btnJump, btnTp, btnDismiss]);

            banner.Controls.Add(_lblShinyBanner, 0, 0);
            banner.Controls.Add(bannerBtns, 1, 0);
            return _pnlShinyBanner;
        }

        private void ShowShinyBanner(string text, Vector3? pos = null)
        {
            _lblShinyBanner.Text = $"★ {text}";
            _pnlShinyBanner.Visible = true;
            if (pos.HasValue)
            {
                _latestShiny = new LiveSpawnEntry { Label = text, Position = pos.Value, IsShiny = true };
            }
        }

        // ------------------------------------------------------------------
        // TAB 1: Warper & Env
        // ------------------------------------------------------------------
        private TabPage BuildWarperTab()
        {
            var page = new TabPage("Warper & Env") { Padding = new Padding(10) };
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));

            // Left: Saved Positions & Free Warp
            var grpWarp = new GroupBox { Text = "Saved Positions & Free Warp (positions.txt)", Dock = DockStyle.Fill, Padding = new Padding(10) };
            var leftLayout = MakeSingleColTable(3);
            leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            leftLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(136)));

            _lstPositions = new ListBox { Dock = DockStyle.Fill, Font = new Font("Consolas", 9.5f) };
            leftLayout.Controls.Add(_lstPositions, 0, 0);

            var posBtns = MakeWrapFlow(new Padding(0, 4, 0, 4));
            posBtns.Controls.Add(RequireConnection(MakeBtn("Save Current Pos", 130, async (_, _) => await SaveCurrentPosAsync())));
            posBtns.Controls.Add(RequireConnection(MakeBtn("Load Selected", 110, async (_, _) => await LoadSelectedPosAsync())));
            posBtns.Controls.Add(MakeBtn("Delete Selected", 115, (_, _) => DeleteSelectedPos()));
            posBtns.Controls.Add(RequireConnection(MakeBtn("Read Pos", 85, async (_, _) => await RefreshPlayerPosAsync())));
            leftLayout.Controls.Add(posBtns, 0, 1);

            var dpad = new GroupBox { Text = "Free Warp D-Pad", Dock = DockStyle.Fill, Padding = new Padding(8) };
            var dpadFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, AutoScroll = true, Margin = Padding.Empty };
            dpadFlow.Controls.Add(new Label { Text = "Step:", AutoSize = true, Margin = new Padding(2, 8, 2, 0) });
            _numStep = RequireConnection(new NumericUpDown { Minimum = 1, Maximum = 200, Value = 10, Width = S(66), Margin = new Padding(0, 5, 12, 0) });
            dpadFlow.Controls.Add(_numStep);
            dpadFlow.Controls.Add(RequireConnection(MakeBtn("▲ N (Z-)", 80, async (_, _) => await NudgeAsync(0, -(float)_numStep.Value))));
            dpadFlow.Controls.Add(RequireConnection(MakeBtn("▼ S (Z+)", 80, async (_, _) => await NudgeAsync(0, (float)_numStep.Value))));
            dpadFlow.Controls.Add(RequireConnection(MakeBtn("◄ W (X-)", 80, async (_, _) => await NudgeAsync(-(float)_numStep.Value, 0))));
            dpadFlow.Controls.Add(RequireConnection(MakeBtn("► E (X+)", 80, async (_, _) => await NudgeAsync((float)_numStep.Value, 0))));
            dpadFlow.Controls.Add(RequireConnection(MakeBtn("Up (Y+)", 75, async (_, _) => await NudgeYAsync((float)_numStep.Value))));
            dpadFlow.Controls.Add(RequireConnection(MakeBtn("Down (Y-)", 80, async (_, _) => await NudgeYAsync(-(float)_numStep.Value))));
            dpadFlow.Controls.Add(RequireConnection(MakeBtn("Warp to Area Camp", 135, async (_, _) => await TeleportSafeAsync(PLAOffsets.GetDefaultCampCoords(CurrentArea)))));
            dpad.Controls.Add(dpadFlow);
            leftLayout.Controls.Add(dpad, 0, 2);

            grpWarp.Controls.Add(leftLayout);
            layout.Controls.Add(grpWarp, 0, 0);

            // Right: Time & Weather + Quick Actions
            var rightStack = MakeSingleColTable(2);
            rightStack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            rightStack.RowStyles.Add(new RowStyle(SizeType.Absolute, S(102)));

            var grpEnv = new GroupBox { Text = "Time of Day & Weather (PLA 1.1.1)", Dock = DockStyle.Fill, Padding = new Padding(8) };
            var envLayout = MakeSingleColTable(4);
            envLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            envLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            envLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            envLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var timeRow = MakeWrapFlow();
            timeRow.Controls.Add(new Label { Text = "H:", AutoSize = true, Margin = new Padding(0, 7, 2, 0) });
            _numHour = RequireConnection(new NumericUpDown { Minimum = 0, Maximum = 23, Value = 12, Width = S(58) });
            _numHour.ValueChanged += (_, _) => _lblTimePeriod.Text = GameTime.GetPeriodName((int)_numHour.Value);
            timeRow.Controls.Add(_numHour);
            timeRow.Controls.Add(new Label { Text = "M:", AutoSize = true, Margin = new Padding(6, 7, 2, 0) });
            _numMinute = RequireConnection(new NumericUpDown { Minimum = 0, Maximum = 59, Value = 0, Width = S(58) });
            timeRow.Controls.Add(_numMinute);
            timeRow.Controls.Add(new Label { Text = "S:", AutoSize = true, Margin = new Padding(6, 7, 2, 0) });
            _numSecond = RequireConnection(new NumericUpDown { Minimum = 0, Maximum = 59, Value = 0, Width = S(58) });
            timeRow.Controls.Add(_numSecond);
            _lblTimePeriod = new Label { Text = "Midday", AutoSize = true, Margin = new Padding(10, 7, 0, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            timeRow.Controls.Add(_lblTimePeriod);
            envLayout.Controls.Add(timeRow, 0, 0);

            var timeBtns = MakeWrapFlow();
            timeBtns.Margin = new Padding(0, 4, 0, 4);
            timeBtns.Controls.Add(RequireConnection(MakeBtn("Read Time", 88, async (_, _) => await ReadTimeAsync())));
            timeBtns.Controls.Add(RequireConnection(MakeBtn("Set Time", 82, async (_, _) => await SetTimeAsync((int)_numHour.Value, (int)_numMinute.Value, (int)_numSecond.Value))));
            timeBtns.Controls.Add(RequireConnection(MakeBtn("Morning", 72, async (_, _) => await ApplyTimePresetAsync(6, 0, 0))));
            timeBtns.Controls.Add(RequireConnection(MakeBtn("Midday", 68, async (_, _) => await ApplyTimePresetAsync(12, 0, 0))));
            timeBtns.Controls.Add(RequireConnection(MakeBtn("Evening", 70, async (_, _) => await ApplyTimePresetAsync(19, 0, 0))));
            timeBtns.Controls.Add(RequireConnection(MakeBtn("Night", 62, async (_, _) => await ApplyTimePresetAsync(22, 0, 0))));
            envLayout.Controls.Add(timeBtns, 0, 1);

            _lblWeather = new Label { Text = "Weather:", AutoSize = true, Margin = new Padding(2, 4, 2, 2), Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            envLayout.Controls.Add(_lblWeather, 0, 2);

            var weatherRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, AutoScroll = true, Margin = Padding.Empty };
            _cmbWeather = RequireConnection(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(180), Margin = new Padding(0, 4, 6, 0) });
            _cmbWeather.Items.AddRange(new object[]
            {
                new WeatherOption(WeatherType.Natural, "Natural (Clear Override)"),
                new WeatherOption(WeatherType.Sunny, "Sunny"),
                new WeatherOption(WeatherType.Cloudy, "Cloudy"),
                new WeatherOption(WeatherType.Rain, "Rain"),
                new WeatherOption(WeatherType.Snow, "Snow"),
                new WeatherOption(WeatherType.Drought, "Intense Sun (Drought)"),
                new WeatherOption(WeatherType.Mist, "Fog (Mist)"),
                new WeatherOption(WeatherType.Storm, "Rainstorm"),
                new WeatherOption(WeatherType.Snowstorm, "Snowstorm"),
            });
            _cmbWeather.SelectedIndex = 1;
            weatherRow.Controls.Add(_cmbWeather);
            weatherRow.Controls.Add(RequireConnection(MakeBtn("Read Weather", 102, async (_, _) => await ReadWeatherAsync())));
            weatherRow.Controls.Add(RequireConnection(MakeBtn("Set Weather", 95, async (_, _) => await SetWeatherAsync())));
            envLayout.Controls.Add(weatherRow, 0, 3);

            grpEnv.Controls.Add(envLayout);
            rightStack.Controls.Add(grpEnv, 0, 0);

            var grpQuick = new GroupBox { Text = "World Actions", Dock = DockStyle.Fill, Padding = new Padding(8) };
            var quickFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, AutoScroll = true, Margin = Padding.Empty };
            quickFlow.Controls.Add(RequireConnection(MakeBtn("Trigger Space-Time Distortion", 210, async (_, _) => await TriggerDistortionSafeAsync())));
            quickFlow.Controls.Add(RequireConnection(MakeBtn("Detach Virtual Controller", 180, async (_, _) =>
            {
                if (!EnsureConnected()) return;
                try { await _conn.DetachControllerAsync(); }
                catch (Exception ex) { ShowErr(ex); }
            })));
            grpQuick.Controls.Add(quickFlow);
            rightStack.Controls.Add(grpQuick, 0, 1);

            layout.Controls.Add(rightStack, 1, 0);
            page.Controls.Add(layout);
            return page;
        }

        // ------------------------------------------------------------------
        // TAB 2: Live Shinies & Map
        // ------------------------------------------------------------------
        private TabPage BuildLiveMapTab()
        {
            var page = new TabPage("Live Shinies & Map") { Padding = new Padding(6) };
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
            };

            // Left: Hisui Map
            var mapPanel = MakeSingleColTable(2);
            mapPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mapPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var mapToolbar = MakeWrapFlow(new Padding(0, 0, 0, 4));
            mapToolbar.Controls.Add(MakeBtn("Reset View", 86, (_, _) => _map.ResetView()));
            var chkReg = new CheckBox { Text = "Regular", Checked = true, AutoSize = true, Margin = new Padding(6, 6, 0, 0) };
            chkReg.CheckedChanged += (_, _) => { _map.ShowRegular = chkReg.Checked; _map.Invalidate(); };
            var chkAlpha = new CheckBox { Text = "Alphas", Checked = true, AutoSize = true, Margin = new Padding(6, 6, 0, 0) };
            chkAlpha.CheckedChanged += (_, _) => { _map.ShowAlphas = chkAlpha.Checked; _map.Invalidate(); };
            var chkOut = new CheckBox { Text = "MO/MMO", Checked = true, AutoSize = true, Margin = new Padding(6, 6, 0, 0) };
            chkOut.CheckedChanged += (_, _) => { _map.ShowOutbreaks = chkOut.Checked; _map.Invalidate(); };
            var chkDist = new CheckBox { Text = "Distortion", Checked = true, AutoSize = true, Margin = new Padding(6, 6, 0, 0) };
            chkDist.CheckedChanged += (_, _) => { _map.ShowDistortions = chkDist.Checked; _map.Invalidate(); };
            mapToolbar.Controls.AddRange([chkReg, chkAlpha, chkOut, chkDist]);
            mapPanel.Controls.Add(mapToolbar, 0, 0);

            var mapHost = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Color.FromArgb(20, 24, 33) };
            _map = new HisuiMapControl { Dock = DockStyle.None };
            _map.MarkerSelected += marker =>
            {
                if (marker.Tag is LiveSpawnEntry live)
                    ShowLiveDetail(live);
                else if (marker.Tag is OutbreakEntry ob)
                {
                    _lblLiveDetail.Text = $"{ob.KindText} {ob.SpeciesName}\nArea: {ob.AreaName}\nCoords: {ob.CoordsText}\nSeed: {ob.GroupSeed:X16}\nDirect: {ob.DirectHitsText}\nPermuted: {ob.PermuteHitsText}";
                    _picLiveSprite.Image = SpriteHelper.GetSprite(ob.Species, ob.Form, ob.DirectShinyCount > 0 || ob.HasPermutedShiny, ob.DirectShalphaCount > 0 || ob.HasPermutedShalpha, 72);
                }
            };
            _map.TeleportRequested += async pos => await TeleportSafeAsync(pos);

            void LayoutMapSquare()
            {
                int availW = mapHost.ClientSize.Width;
                int availH = mapHost.ClientSize.Height;
                if (availW <= 0 || availH <= 0) return;
                int side = Math.Max(64, Math.Min(availW, availH));
                int x = (availW - side) / 2;
                int y = (availH - side) / 2;
                _map.SetBounds(x, y, side, side);
            }
            mapHost.Controls.Add(_map);
            mapHost.SizeChanged += (_, _) => LayoutMapSquare();
            mapHost.Layout += (_, _) => LayoutMapSquare();
            mapPanel.Controls.Add(mapHost, 0, 1);

            bool userMovedSplitter = false;
            bool adjustingSplitter = false;
            void ApplySquareSplit()
            {
                if (userMovedSplitter || adjustingSplitter) return;
                int minLeft = S(260);
                int minRight = S(340);
                int minNeeded = minLeft + minRight + split.SplitterWidth;
                if (split.Width <= minNeeded || split.Height <= 0) return;
                int desiredLeft = split.Height - mapToolbar.Height - 2;
                int maxLeft = split.Width - minRight - split.SplitterWidth;
                int target = Math.Clamp(desiredLeft, minLeft, maxLeft);
                adjustingSplitter = true;
                try
                {
                    split.Panel1MinSize = minLeft;
                    split.Panel2MinSize = minRight;
                    if (split.SplitterDistance != target)
                        split.SplitterDistance = target;
                }
                finally
                {
                    adjustingSplitter = false;
                }
            }
            split.SplitterMoving += (_, _) => { if (!adjustingSplitter) userMovedSplitter = true; };
            split.SizeChanged += (_, _) => ApplySquareSplit();
            split.VisibleChanged += (_, _) => ApplySquareSplit();
            mapToolbar.SizeChanged += (_, _) => ApplySquareSplit();

            split.Panel1.Controls.Add(mapPanel);

            // Right: Toolbar + Detail Card + Grid
            var rightLayout = MakeSingleColTable(3);
            rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var tool = MakeWrapFlow(new Padding(0, 0, 0, 4));
            tool.Controls.Add(RequireConnection(MakeBtn("Scan Area Spawners", 140, async (_, _) => await ScanLiveSpawnersAsync())));
            _chkAutoPoll = RequireConnection(new CheckBox { Text = "Auto-Poll (2s)", AutoSize = true, Margin = new Padding(6, 6, 0, 0) });
            _chkAutoPoll.CheckedChanged += (_, _) => _livePollTimer.Enabled = _chkAutoPoll.Checked && _conn.IsConnected;
            _chkLookahead = new CheckBox { Text = "Lookahead (120)", AutoSize = true, Margin = new Padding(6, 6, 0, 0) };
            _chkShiniesOnly = new CheckBox { Text = "Shinies Only", AutoSize = true, Margin = new Padding(6, 6, 0, 0) };
            _chkShiniesOnly.CheckedChanged += (_, _) => RefreshLiveGrid();
            _chkShowRegular = new CheckBox { Text = "Show Regular", Checked = true, AutoSize = true, Margin = new Padding(6, 6, 0, 0) };
            _chkShowRegular.CheckedChanged += (_, _) => RefreshLiveGrid();
            tool.Controls.AddRange([_chkAutoPoll, _chkLookahead, _chkShiniesOnly, _chkShowRegular]);
            tool.Controls.Add(RequireConnection(MakeBtn("Teleport Selected", 125, async (_, _) =>
            {
                if (SelectedLiveEntry() is { } e) await TeleportSafeAsync(e.Position);
            })));
            tool.Controls.Add(MakeBtn("Save Coords", 96, (_, _) =>
            {
                if (SelectedLiveEntry() is { } e) { _positions.Add(e.Position); SavePositions(); }
            }));
            tool.Controls.Add(MakeBtn("Send Seed -> Multi", 130, (_, _) =>
            {
                if (SelectedLiveEntry() is { } e) { _txtMultiSeed.Text = $"0x{e.GroupSeed:X16}"; _numMultiGroupId.Value = Math.Clamp(e.GroupId, 0, 999); _tabs.SelectedIndex = 4; }
            }));
            rightLayout.Controls.Add(tool, 0, 0);

            var card = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(0, S(96)),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(245, 247, 250),
                Padding = new Padding(6),
                ColumnCount = 2,
                RowCount = 1,
            };
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(84)));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _picLiveSprite = new PictureBox { Dock = DockStyle.Fill, MinimumSize = new Size(S(76), S(76)), SizeMode = PictureBoxSizeMode.CenterImage };
            _lblLiveDetail = new Label { Dock = DockStyle.Fill, AutoSize = true, Font = new Font("Consolas", 8.5f), Text = "Select a spawner or click 'Scan Area Spawners' to inspect live RAM spawns." };
            card.Controls.Add(_picLiveSprite, 0, 0);
            card.Controls.Add(_lblLiveDetail, 1, 0);
            rightLayout.Controls.Add(card, 0, 1);

            _dgvLive = MakeGrid();
            _dgvLive.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "★", DataPropertyName = "ShinyTag", Width = 32 });
            _dgvLive.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Grp", DataPropertyName = "GroupId", Width = 44 });
            _dgvLive.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Label", DataPropertyName = "Label", Width = 140 });
            _dgvLive.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Type", DataPropertyName = "Category", Width = 80 });
            _dgvLive.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "IVs", DataPropertyName = "IVString", Width = 128 });
            _dgvLive.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nature", DataPropertyName = "NatureName", Width = 72 });
            _dgvLive.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Adv", DataPropertyName = "NextShinyAdvance", Width = 46 });
            _dgvLive.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Coords", DataPropertyName = "CoordsText", Width = 135 });
            _dgvLive.SelectionChanged += (_, _) =>
            {
                if (SelectedLiveEntry() is { } e)
                {
                    ShowLiveDetail(e);
                    _map.SelectMarkerByTag(e);
                }
            };
            _dgvLive.CellDoubleClick += async (_, _) =>
            {
                if (SelectedLiveEntry() is { } e) await TeleportSafeAsync(e.Position);
            };
            _dgvLive.CellFormatting += (_, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex < _dgvLive.Rows.Count && _dgvLive.Rows[e.RowIndex].DataBoundItem is LiveSpawnEntry item)
                {
                    if (item.IsShiny)
                    {
                        _dgvLive.Rows[e.RowIndex].DefaultCellStyle.BackColor = item.IsAlpha ? Color.FromArgb(255, 224, 178) : Color.FromArgb(254, 249, 195);
                        _dgvLive.Rows[e.RowIndex].DefaultCellStyle.Font = new Font(_dgvLive.Font, FontStyle.Bold);
                    }
                }
            };
            rightLayout.Controls.Add(_dgvLive, 0, 2);

            split.Panel2.Controls.Add(rightLayout);
            page.Controls.Add(split);
            return page;
        }

        private void ShowLiveDetail(LiveSpawnEntry e)
        {
            _picLiveSprite.Image = SpriteHelper.GetSprite(e.Species, e.Form, e.IsShiny, e.IsAlpha, 72);
            _lblLiveDetail.Text =
                $"{e.ShinyTag} {(e.IsAlpha ? "α-" : "")}{e.Label}  [Group {e.GroupId} / {e.Category}]\n" +
                $"Coords: {e.CoordsText}   EC: {e.EC:X8}   PID: {e.PID:X8}   XOR: {e.ShinyXor}\n" +
                $"IVs: {e.IVString}   Nature: {e.NatureName}   Gender: {e.GenderText}   Rolls: {e.RollCountUsed}/{e.RollCountAllowed}\n" +
                $"Group Seed: {e.GroupSeed:X16}   Next Shiny Adv: {(e.NextShinyAdvance >= 0 ? e.NextShinyAdvance.ToString() : "N/A")}";
        }

        private LiveSpawnEntry? SelectedLiveEntry() => _dgvLive.CurrentRow?.DataBoundItem as LiveSpawnEntry;

        // ------------------------------------------------------------------
        // TAB 3: Outbreaks & MMO Permuter
        // ------------------------------------------------------------------
        private TabPage BuildOutbreaksTab()
        {
            var page = new TabPage("Outbreaks & MMO Permuter") { Padding = new Padding(8) };
            var root = MakeSingleColTable(3);
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 45));

            var tool = MakeWrapFlow(new Padding(0, 0, 0, 4));
            tool.Controls.Add(RequireConnection(MakeBtn("Scan All Areas (MO + MMO)", 175, async (_, _) => await ScanOutbreaksAsync(_chkOutbreakPermuteOnScan.Checked))));
            tool.Controls.Add(MakeBtn("Permute Selected", 125, async (_, _) => await PermuteSelectedOutbreakAsync()));
            tool.Controls.Add(RequireConnection(MakeBtn("Teleport Selected", 125, async (_, _) =>
            {
                if (SelectedOutbreak() is { } o) await TeleportSafeAsync(o.Position);
            })));
            tool.Controls.Add(MakeBtn("Copy spawner.json", 130, (_, _) => CopySelectedOutbreakSpawnerJson()));
            _btnOutbreakTrace = RequireConnection(MakeBtn("Record MMO Trace", 138, async (_, _) => await ToggleOutbreakTraceAsync()));
            tool.Controls.Add(_btnOutbreakTrace);
            _chkOutbreakPermuteOnScan = new CheckBox { Text = "Permute on Scan", AutoSize = true, Margin = new Padding(8, 6, 4, 0) };
            tool.Controls.Add(_chkOutbreakPermuteOnScan);
            tool.Controls.Add(new Label { Text = "Filter:", AutoSize = true, Margin = new Padding(6, 7, 2, 0) });
            _cmbOutbreakCriteria = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(130), Margin = new Padding(0, 4, 4, 0) };
            _cmbOutbreakCriteria.Items.AddRange(Enum.GetNames<PermuteCriteriaMode>());
            _cmbOutbreakCriteria.SelectedIndex = 0;
            tool.Controls.Add(_cmbOutbreakCriteria);
            tool.Controls.Add(new Label { Text = "Paths:", AutoSize = true, Margin = new Padding(6, 7, 2, 0) });
            _cmbOutbreakPathFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(148), Margin = new Padding(0, 4, 4, 0) };
            _cmbOutbreakPathFilter.Items.AddRange(Enum.GetNames<PermutePathFilter>());
            _cmbOutbreakPathFilter.SelectedIndex = 0;
            tool.Controls.Add(_cmbOutbreakPathFilter);
            tool.Controls.Add(new Label { Text = "Max Depth:", AutoSize = true, Margin = new Padding(6, 7, 2, 0) });
            _numOutbreakDepth = new NumericUpDown { Minimum = 4, Maximum = 22, Value = 15, Width = S(58), Margin = new Padding(0, 4, 4, 0) };
            tool.Controls.Add(_numOutbreakDepth);
            _lblOutbreakStatus = new Label { Text = "Ready", AutoSize = true, Margin = new Padding(10, 7, 0, 0) };
            tool.Controls.Add(_lblOutbreakStatus);
            root.Controls.Add(tool, 0, 0);

            _dgvOutbreaks = MakeGrid();
            _dgvOutbreaks.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Kind", DataPropertyName = "KindText", Width = 54 });
            _dgvOutbreaks.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Area", DataPropertyName = "AreaName", Width = 140 });
            _dgvOutbreaks.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Species", DataPropertyName = "SpeciesName", Width = 120 });
            _dgvOutbreaks.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Status", DataPropertyName = "StatusText", Width = 80 });
            _dgvOutbreaks.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Wave", DataPropertyName = "CountText", Width = 62 });
            _dgvOutbreaks.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Direct", DataPropertyName = "DirectHitsText", Width = 96 });
            _dgvOutbreaks.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Permuted", DataPropertyName = "PermuteHitsText", Width = 96 });
            _dgvOutbreaks.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Coords", DataPropertyName = "CoordsText", Width = 145 });
            _dgvOutbreaks.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Summary", DataPropertyName = "Summary", Width = 220 });
            _dgvOutbreaks.SelectionChanged += (_, _) => ShowOutbreakDetail(SelectedOutbreak());
            _dgvOutbreaks.CellDoubleClick += async (_, _) =>
            {
                if (SelectedOutbreak() is { } o) await TeleportSafeAsync(o.Position);
            };
            _dgvOutbreaks.CellFormatting += (_, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex < _dgvOutbreaks.Rows.Count && _dgvOutbreaks.Rows[e.RowIndex].DataBoundItem is OutbreakEntry item)
                {
                    if (item.DirectShalphaCount > 0 || item.HasPermutedShalpha)
                        _dgvOutbreaks.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.FromArgb(255, 224, 178);
                    else if (item.DirectShinyCount > 0 || item.HasPermutedShiny)
                        _dgvOutbreaks.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.FromArgb(254, 249, 195);
                }
            };
            root.Controls.Add(_dgvOutbreaks, 0, 1);

            var detailPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            detailPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(350)));
            detailPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var card = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(8), BackColor = Color.FromArgb(245, 247, 250) };
            var cardInner = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 2,
            };
            cardInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            cardInner.RowStyles.Add(new RowStyle(SizeType.Absolute, S(92)));
            cardInner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _picOutbreakSprite = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.CenterImage };
            _lblOutbreakDetail = new Label { Dock = DockStyle.Fill, AutoSize = true, Font = new Font("Consolas", 8.5f), Text = "Scan outbreaks to view direct wave spawns and PermuteMMO paths." };
            cardInner.Controls.Add(_picOutbreakSprite, 0, 0);
            cardInner.Controls.Add(_lblOutbreakDetail, 0, 1);
            card.Controls.Add(cardInner);
            detailPanel.Controls.Add(card, 0, 0);

            _rtbOutbreakPermute = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                Font = new Font("Consolas", 8.75f),
                BackColor = Color.FromArgb(18, 22, 30),
                ForeColor = Color.FromArgb(226, 232, 240),
                WordWrap = false,
            };
            detailPanel.Controls.Add(_rtbOutbreakPermute, 1, 0);
            root.Controls.Add(detailPanel, 0, 2);

            page.Controls.Add(root);
            return page;
        }

        private OutbreakEntry? SelectedOutbreak() => _dgvOutbreaks.CurrentRow?.DataBoundItem as OutbreakEntry;

        private void ShowOutbreakDetail(OutbreakEntry? o)
        {
            if (o is null)
            {
                _picOutbreakSprite.Image = null;
                _lblOutbreakDetail.Text = "No outbreak selected.";
                _rtbOutbreakPermute.Clear();
                return;
            }

            _picOutbreakSprite.Image = SpriteHelper.GetSprite(o.Species, o.Form, o.DirectShinyCount > 0 || o.HasPermutedShiny, o.DirectShalphaCount > 0 || o.HasPermutedShalpha, 84);
            string blockSeedLine = (o.RawBlockGroupSeed != 0 && o.RawBlockGroupSeed != o.GroupSeed)
                ? $"Block Seed: {o.RawBlockGroupSeed:X16} (post-init)\n"
                : "";
            _lblOutbreakDetail.Text =
                $"{o.KindText} — {o.SpeciesName} ({o.AreaName})\n" +
                $"Status: {o.StatusText}  |  Wave: {o.CountText}  |  Spawned: {o.SpawnedCount}\n" +
                $"Rolls: {RngUtil.GetShinyRollsForSpecies(o.Species, o.IsMMO ? PermuteMMO.Lib.SpawnType.MMO : PermuteMMO.Lib.SpawnType.Outbreak)} ({(_conn.HasSyncedTrainer ? "Synced" : "Unsynced Default")})\n" +
                $"Coords: {o.CoordsText}\n" +
                $"Group Seed: {o.GroupSeed:X16}\n" +
                $"Seed Source: {o.SeedSource}\n" +
                blockSeedLine +
                $"Base Table: {o.BaseTable:X16}\n" +
                $"Bonus Table: {o.BonusTable:X16}\n" +
                $"Direct Hits: {o.DirectHitsText}\n" +
                $"Permuted: {o.PermuteHitsText}";

            var sb = new StringBuilder();
            if (o.PermuteLines.Count > 0)
            {
                sb.AppendLine($"=== PERMUTEMMO PATHS ({o.PermuteLines.Count}) ===");
                foreach (var line in o.PermuteLines)
                    sb.AppendLine(line);
                sb.AppendLine();
            }
            if (o.DirectSpawns.Count > 0)
            {
                sb.AppendLine($"=== DIRECT WAVE 1 ({o.DirectSpawns.Count}) ===");
                foreach (var ent in o.DirectSpawns)
                    sb.AppendLine($"  #{ent.Index,2}: {ent.GetSummary()}");
            }
            if (o.BonusSpawns.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine($"=== DIRECT BONUS WAVE ({o.BonusSpawns.Count}) ===");
                foreach (var ent in o.BonusSpawns)
                    sb.AppendLine($"  #{ent.Index,2}: {ent.GetSummary()}");
            }
            _rtbOutbreakPermute.Text = sb.ToString();
        }

        // ------------------------------------------------------------------
        // TAB 4: Auto Shiny Hunter
        // ------------------------------------------------------------------
        private TabPage BuildHunterTab()
        {
            var page = new TabPage("Auto Shiny Hunter") { Padding = new Padding(10) };
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(460)));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var grpCfg = new GroupBox { Text = "Hunt Configuration", Dock = DockStyle.Fill, Padding = new Padding(10) };
            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };

            flow.Controls.Add(MakeLabeledRow("Hunt Mode:", _cmbHuntMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(230) }));
            _cmbHuntMode.Items.AddRange(Enum.GetNames<HuntMode>());
            _cmbHuntMode.SelectedIndex = 0;

            flow.Controls.Add(MakeLabeledRow("Outbreak Criteria:", _cmbHuntOutbreakCriteria = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(230) }));
            _cmbHuntOutbreakCriteria.Items.AddRange(Enum.GetNames<PermuteCriteriaMode>());
            _cmbHuntOutbreakCriteria.SelectedIndex = 0;

            flow.Controls.Add(MakeLabeledRow("Outbreak Paths:", _cmbHuntOutbreakPathFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(230) }));
            _cmbHuntOutbreakPathFilter.Items.AddRange(Enum.GetNames<PermutePathFilter>());
            _cmbHuntOutbreakPathFilter.SelectedIndex = 0;

            _chkHuntShiny = new CheckBox { Text = "Require Shiny", Checked = true, AutoSize = true };
            _chkHuntAlpha = new CheckBox { Text = "Require Alpha", AutoSize = true };
            _chkHuntSquare = new CheckBox { Text = "Square Shiny Only", AutoSize = true };
            var flagsRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, FlowDirection = FlowDirection.LeftToRight };
            flagsRow.Controls.AddRange([_chkHuntShiny, _chkHuntAlpha, _chkHuntSquare]);
            flow.Controls.Add(flagsRow);

            flow.Controls.Add(MakeLabeledRow("Min Perfect IVs:", _numHuntMinIV = new NumericUpDown { Minimum = 0, Maximum = 6, Value = 0, Width = S(78) }));
            flow.Controls.Add(MakeLabeledRow("Max Advances:", _numHuntMaxAdvances = new NumericUpDown { Minimum = 0, Maximum = 500, Increment = 5, Value = 50, Width = S(88) }));
            flow.Controls.Add(MakeLabeledRow("Species (csv):", _txtHuntSpecies = new TextBox { Width = S(230), PlaceholderText = "e.g. Eevee, Shinx (blank=any)" }));
            flow.Controls.Add(MakeLabeledRow("Poll Delay (ms):", _numHuntPollMs = new NumericUpDown { Minimum = 500, Maximum = 30000, Increment = 250, Value = 2000, Width = S(98) }));

            flow.Controls.Add(MakeLabeledRow("Camp Coords:", _txtCampCoords = new TextBox { Width = S(230) }));
            var campBtns = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, FlowDirection = FlowDirection.LeftToRight };
            campBtns.Controls.Add(RequireConnection(MakeBtn("Capture Camp", 105, async (_, _) => { if (!EnsureConnected()) return; try { _txtCampCoords.Text = (await _conn.GetPlayerPosAsync()).ToString(); } catch (Exception ex) { ShowErr(ex); } })));
            campBtns.Controls.Add(MakeBtn("Area Laventon + Gate", 145, (_, _) => UpdateCampDefaultText()));
            flow.Controls.Add(campBtns);

            flow.Controls.Add(MakeLabeledRow("Spawn Coords:", _txtSpawnCoords = new TextBox { Width = S(230) }));
            flow.Controls.Add(RequireConnection(MakeBtn("Capture Spawn", 110, async (_, _) => { if (!EnsureConnected()) return; try { _txtSpawnCoords.Text = (await _conn.GetPlayerPosAsync()).ToString(); } catch (Exception ex) { ShowErr(ex); } })));

            _chkHuntTpOnMatch = new CheckBox { Text = "Teleport to match automatically", Checked = true, AutoSize = true };
            _chkHuntInvincible = new CheckBox { Text = "Enable Invincible patch while hunting", AutoSize = true };
            _chkHuntHomeOnMatch = new CheckBox { Text = "Press HOME on Switch when match found", AutoSize = true };
            _chkHuntRunToProf = new CheckBox { Text = "Run to Professor instead of teleport (StaticAlpha)", AutoSize = true };
            flow.Controls.AddRange([_chkHuntTpOnMatch, _chkHuntInvincible, _chkHuntHomeOnMatch, _chkHuntRunToProf]);

            var ctrlBtns = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 12, 0, 0) };
            _btnHuntStart = RequireConnection(MakeBtn("Start Bot", 100, (_, _) => StartBot()));
            _btnHuntStart.BackColor = Color.FromArgb(22, 163, 74);
            _btnHuntStart.ForeColor = Color.White;
            _btnHuntStop = RequireConnection(MakeBtn("Stop", 80, (_, _) => _bot.Stop()));
            _btnHuntContinue = RequireConnection(MakeBtn("Continue", 90, (_, _) => _bot.Continue()));
            ctrlBtns.Controls.AddRange([_btnHuntStart, _btnHuntStop, _btnHuntContinue]);
            flow.Controls.Add(ctrlBtns);

            grpCfg.Controls.Add(flow);
            layout.Controls.Add(grpCfg, 0, 0);

            var right = MakeSingleColTable(2);
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _lblHuntStats = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                MinimumSize = new Size(0, S(34)),
                Text = "State: Idle  |  Attempts: 0  |  Matches: 0  |  Elapsed: 00:00:00",
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.FromArgb(240, 244, 250),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(8, 6, 8, 6),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            };
            right.Controls.Add(_lblHuntStats, 0, 0);

            _rtbHuntLog = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                Font = new Font("Consolas", 9f),
                BackColor = Color.FromArgb(18, 22, 30),
                ForeColor = Color.FromArgb(226, 232, 240),
            };
            right.Controls.Add(_rtbHuntLog, 0, 1);

            layout.Controls.Add(right, 1, 0);
            page.Controls.Add(layout);
            return page;
        }

        // ------------------------------------------------------------------
        // TAB 5: Multi-Spawners & Distortions
        // ------------------------------------------------------------------
        private TabPage BuildMultiDistortionTab()
        {
            var page = new TabPage("Multi-Spawners & Distortions") { Padding = new Padding(8) };
            var split = MakeSplit(0.50);

            // Left: 25 Multi-Spawner Presets
            var grpMulti = new GroupBox { Text = "Multi-Spawner Permuter (25 Presets)", Dock = DockStyle.Fill, Padding = new Padding(8) };
            var mLayout = MakeSingleColTable(4);
            mLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _cmbMultiPreset = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 0, 0, 4) };
            foreach (var p in MultiSpawnerPermuter.Presets)
                _cmbMultiPreset.Items.Add(p);
            _cmbMultiPreset.SelectedIndex = 0;
            _cmbMultiPreset.SelectedIndexChanged += (_, _) => UpdateMultiInfo();
            mLayout.Controls.Add(_cmbMultiPreset, 0, 0);

            _lblMultiInfo = new Label { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(0, 2, 0, 4), Font = new Font("Segoe UI", 8.5f), ForeColor = Color.FromArgb(51, 65, 85) };
            mLayout.Controls.Add(_lblMultiInfo, 0, 1);

            var seedRow = MakeWrapFlow(new Padding(0, 0, 0, 4));
            seedRow.Controls.Add(new Label { Text = "Grp:", AutoSize = true, Margin = new Padding(0, 7, 2, 0) });
            _numMultiGroupId = new NumericUpDown { Minimum = 0, Maximum = 999, Value = 0, Width = S(64), Margin = new Padding(0, 4, 4, 0) };
            seedRow.Controls.Add(_numMultiGroupId);
            seedRow.Controls.Add(RequireConnection(MakeBtn("Read Seed", 78, async (_, _) => await ReadMultiSeedFromGameAsync())));
            _txtMultiSeed = new TextBox { Width = S(165), PlaceholderText = "Hex or decimal seed", Margin = new Padding(2, 4, 4, 0) };
            seedRow.Controls.Add(_txtMultiSeed);
            _cmbMultiCriteria = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(125), Margin = new Padding(0, 4, 4, 0) };
            _cmbMultiCriteria.Items.AddRange(Enum.GetNames<PermuteCriteriaMode>());
            _cmbMultiCriteria.SelectedIndex = 0;
            seedRow.Controls.Add(_cmbMultiCriteria);
            seedRow.Controls.Add(MakeBtn("Permute", 72, async (_, _) => await RunMultiPermuteAsync()));
            mLayout.Controls.Add(seedRow, 0, 2);

            _rtbMultiOutput = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                Font = new Font("Consolas", 8.75f),
                BackColor = Color.FromArgb(18, 22, 30),
                ForeColor = Color.FromArgb(226, 232, 240),
                WordWrap = false,
            };
            mLayout.Controls.Add(_rtbMultiOutput, 0, 3);
            grpMulti.Controls.Add(mLayout);
            split.Panel1.Controls.Add(grpMulti);

            // Right: Space-Time Distortions
            var grpDist = new GroupBox { Text = "Space-Time Distortion Scanner & Trigger", Dock = DockStyle.Fill, Padding = new Padding(8) };
            var dLayout = MakeSingleColTable(2);
            dLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var dBtns = MakeWrapFlow(new Padding(0, 0, 0, 4));
            dBtns.Controls.Add(RequireConnection(MakeBtn("Scan Area Distortions", 150, async (_, _) => await ScanDistortionsAsync())));
            dBtns.Controls.Add(RequireConnection(MakeBtn("Trigger Instant Distortion", 170, async (_, _) => await TriggerDistortionSafeAsync())));
            dBtns.Controls.Add(RequireConnection(MakeBtn("Teleport Selected", 125, async (_, _) =>
            {
                if (_dgvDistortions.CurrentRow?.DataBoundItem is LiveSpawnEntry e)
                    await TeleportSafeAsync(e.Position);
            })));
            dLayout.Controls.Add(dBtns, 0, 0);

            _dgvDistortions = MakeGrid();
            _dgvDistortions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "★", DataPropertyName = "ShinyTag", Width = 32 });
            _dgvDistortions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Slot", DataPropertyName = "GroupId", Width = 44 });
            _dgvDistortions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Pokemon / Location", DataPropertyName = "Label", Width = 200 });
            _dgvDistortions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "IVs", DataPropertyName = "IVString", Width = 128 });
            _dgvDistortions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nature", DataPropertyName = "NatureName", Width = 72 });
            _dgvDistortions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Coords", DataPropertyName = "CoordsText", Width = 135 });
            _dgvDistortions.CellDoubleClick += async (_, _) =>
            {
                if (_dgvDistortions.CurrentRow?.DataBoundItem is LiveSpawnEntry e)
                    await TeleportSafeAsync(e.Position);
            };
            _dgvDistortions.CellFormatting += (_, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex < _dgvDistortions.Rows.Count && _dgvDistortions.Rows[e.RowIndex].DataBoundItem is LiveSpawnEntry item)
                {
                    if (item.IsShiny)
                        _dgvDistortions.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.FromArgb(254, 249, 195);
                }
            };
            dLayout.Controls.Add(_dgvDistortions, 0, 1);
            grpDist.Controls.Add(dLayout);
            split.Panel2.Controls.Add(grpDist);

            page.Controls.Add(split);
            return page;
        }

        // ------------------------------------------------------------------
        // TAB 6: Seed Reverser & Battle Wild Viewer
        // ------------------------------------------------------------------
        private TabPage BuildReverserBattleTab()
        {
            var page = new TabPage("Seed Reverser & Battle") { Padding = new Padding(8) };
            var split = MakeSplit(0.50);

            // Left: EtumrepMMO Group Seed Reverser
            var grpRev = new GroupBox { Text = "EtumrepMMO Group Seed Reverser", Dock = DockStyle.Fill, Padding = new Padding(8) };
            var rLayout = MakeSingleColTable(5);
            rLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            rLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(70)));

            var srcRow = MakeWrapFlow(new Padding(0, 0, 0, 2));
            _rbRevFiles = new RadioButton { Text = ".pa8 Files", Checked = true, AutoSize = true };
            _rbRevBattle = RequireConnection(new RadioButton { Text = "Live Battle Wilds", AutoSize = true });
            _rbRevBox = RequireConnection(new RadioButton { Text = "Live Box:", AutoSize = true });
            _numRevBox = RequireConnection(new NumericUpDown { Minimum = 1, Maximum = 32, Value = 1, Width = S(56) });
            _numRevStart = RequireConnection(new NumericUpDown { Minimum = 1, Maximum = 30, Value = 1, Width = S(56) });
            _numRevCount = RequireConnection(new NumericUpDown { Minimum = 1, Maximum = 30, Value = 4, Width = S(56) });
            srcRow.Controls.AddRange([_rbRevFiles, _rbRevBattle, _rbRevBox, _numRevBox, new Label { Text = "Slot:", AutoSize = true, Margin = new Padding(4, 6, 0, 0) }, _numRevStart, new Label { Text = "Cnt:", AutoSize = true, Margin = new Padding(4, 6, 0, 0) }, _numRevCount]);
            rLayout.Controls.Add(srcRow, 0, 0);

            var optRow = MakeWrapFlow(new Padding(0, 0, 0, 4));
            optRow.Controls.Add(new Label { Text = "Max Rolls:", AutoSize = true, Margin = new Padding(0, 7, 2, 0) });
            _numRevMaxRolls = new NumericUpDown { Minimum = 1, Maximum = 32, Value = 32, Width = S(58), Margin = new Padding(0, 4, 4, 0) };
            optRow.Controls.Add(_numRevMaxRolls);
            optRow.Controls.Add(new Label { Text = "Mode:", AutoSize = true, Margin = new Padding(8, 7, 2, 0) });
            _cmbRevMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(130), Margin = new Padding(0, 4, 4, 0) };
            _cmbRevMode.Items.AddRange(["MultiSpawn", "All", "SingleSpawn", "MixedSpawn"]);
            _cmbRevMode.SelectedIndex = 0;
            optRow.Controls.Add(_cmbRevMode);
            optRow.Controls.Add(MakeBtn("Add .pa8...", 86, (_, _) => AddReverserFiles()));
            optRow.Controls.Add(MakeBtn("Clear Files", 80, (_, _) => _lstReverserFiles.Items.Clear()));
            rLayout.Controls.Add(optRow, 0, 1);

            _lstReverserFiles = new ListBox { Dock = DockStyle.Fill, Font = new Font("Consolas", 8.5f) };
            rLayout.Controls.Add(_lstReverserFiles, 0, 2);

            var runRow = MakeWrapFlow(new Padding(0, 4, 0, 4));
            runRow.Controls.Add(MakeBtn("Find Group Seed (Z3)", 155, async (_, _) => await RunSeedReverserAsync()));
            runRow.Controls.Add(MakeBtn("Send Seed -> Multi-Permuter", 185, (_, _) =>
            {
                if (!string.IsNullOrWhiteSpace(_txtRevResult.Text) && _txtRevResult.Text.StartsWith("0x"))
                {
                    _txtMultiSeed.Text = _txtRevResult.Text.Split(' ')[0];
                    _tabs.SelectedIndex = 4;
                }
            }));
            rLayout.Controls.Add(runRow, 0, 3);

            _txtRevResult = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, Font = new Font("Consolas", 9.5f), BackColor = Color.FromArgb(245, 247, 250) };
            rLayout.Controls.Add(_txtRevResult, 0, 4);

            grpRev.Controls.Add(rLayout);
            split.Panel1.Controls.Add(grpRev);

            // Right: Live Battle Wild Viewer
            var grpBattle = new GroupBox { Text = "Live Battle Wild Pokémon Viewer", Dock = DockStyle.Fill, Padding = new Padding(8) };
            var bLayout = MakeSingleColTable(3);
            bLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var bBtns = MakeWrapFlow(new Padding(0, 0, 0, 4));
            bBtns.Controls.Add(RequireConnection(MakeBtn("Read Battle Wilds", 130, async (_, _) => await ReadBattleWildsAsync())));
            bBtns.Controls.Add(MakeBtn("Dump Selected .pa8", 135, (_, _) => DumpSelectedBattleWild()));
            bLayout.Controls.Add(bBtns, 0, 0);

            var bCard = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(0, S(92)),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(245, 247, 250),
                Padding = new Padding(6),
                ColumnCount = 2,
                RowCount = 1,
            };
            bCard.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(82)));
            bCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bCard.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _picBattleSprite = new PictureBox { Dock = DockStyle.Fill, MinimumSize = new Size(S(74), S(74)), SizeMode = PictureBoxSizeMode.CenterImage };
            _lblBattleDetail = new Label { Dock = DockStyle.Fill, AutoSize = true, Font = new Font("Consolas", 8.5f), Text = "Click 'Read Battle Wilds' during an active wild battle." };
            bCard.Controls.Add(_picBattleSprite, 0, 0);
            bCard.Controls.Add(_lblBattleDetail, 1, 0);
            bLayout.Controls.Add(bCard, 0, 1);

            _dgvBattle = MakeGrid();
            _dgvBattle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "★", DataPropertyName = "ShinyTag", Width = 32 });
            _dgvBattle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "#", DataPropertyName = "SlotIndex", Width = 34 });
            _dgvBattle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Species", DataPropertyName = "SpeciesName", Width = 120 });
            _dgvBattle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "IVs", DataPropertyName = "IVString", Width = 128 });
            _dgvBattle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nature", DataPropertyName = "NatureName", Width = 78 });
            _dgvBattle.SelectionChanged += (_, _) => ShowSelectedBattleWild();
            _dgvBattle.CurrentCellChanged += (_, _) => ShowSelectedBattleWild();
            bLayout.Controls.Add(_dgvBattle, 0, 2);

            grpBattle.Controls.Add(bLayout);
            split.Panel2.Controls.Add(grpBattle);

            page.Controls.Add(split);
            return page;
        }

        // ------------------------------------------------------------------
        // Actions & Async Handlers
        // ------------------------------------------------------------------
        private void UpdateConnectionModeUI()
        {
            _updatingConnTarget = true;
            try
            {
                if (_cmbProtocol.SelectedIndex == 0)
                {
                    _lblConnTarget.Text = "IP:";
                    _txtConnTarget.PlaceholderText = "192.168.1.65";
                    _txtConnTarget.Text = _savedIp;
                }
                else
                {
                    _lblConnTarget.Text = "Port:";
                    _txtConnTarget.PlaceholderText = "Auto (or port #)";
                    _txtConnTarget.Text = _savedUsbPort;
                }
            }
            finally
            {
                _updatingConnTarget = false;
            }
        }

        private async Task ConnectAsync()
        {
            _btnConnect.Enabled = false;
            try
            {
                if (_cmbProtocol.SelectedIndex == 0)
                {
                    string raw = _txtConnTarget.Text.Trim();
                    string host = raw;
                    int port = 6000;
                    int colon = raw.LastIndexOf(':');
                    if (colon > 0 && colon < raw.Length - 1 && int.TryParse(raw[(colon + 1)..], out int parsedPort) && parsedPort > 0 && parsedPort <= 65535)
                    {
                        host = raw[..colon].Trim();
                        port = parsedPort;
                    }
                    await _conn.ConnectWifiAsync(host, port);
                }
                else
                {
                    string portText = _txtConnTarget.Text.Trim();
                    if (string.IsNullOrEmpty(portText))
                    {
                        await _conn.ConnectUsbAsync(null);
                    }
                    else if (int.TryParse(portText, out int usbPort) && usbPort >= 0)
                    {
                        await _conn.ConnectUsbAsync(usbPort);
                    }
                    else
                    {
                        MessageBox.Show("Enter a valid numeric USB port number, or leave blank to auto-detect.", "Invalid USB Port", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }

                UpdateConnectionUI();
                await RefreshPlayerPosAsync();
                await SyncTrainerAsync(silent: true);
            }
            catch (Exception ex) { ShowErr(ex); }
            finally { UpdateConnectionUI(); }
        }

        private async Task DisconnectAsync()
        {
            _livePollTimer.Stop();
            _chkAutoPoll.Checked = false;
            _bot.Stop();
            if (_mmoTracer.IsRecording)
            {
                try { await _mmoTracer.StopAndSaveAsync(); } catch { }
                ResetTraceButtonUI();
            }
            await _conn.DisconnectAsync();
            UpdateConnectionUI();
        }

        private void UpdateConnectionUI()
        {
            bool connected = _conn.IsConnected;
            _btnConnect.Enabled = !connected;
            _cmbProtocol.Enabled = !connected;
            _txtConnTarget.Enabled = !connected;
            _btnDisconnect.Enabled = connected;

            foreach (var ctrl in _liveControls)
                ctrl.Enabled = connected;

            if (!connected)
            {
                if (_rbRevBattle.Checked || _rbRevBox.Checked)
                    _rbRevFiles.Checked = true;
                if (_chkInvincible.Checked)
                    _chkInvincible.Checked = false;
                if (_chkAutoPoll.Checked)
                    _chkAutoPoll.Checked = false;
            }

            if (_map is not null)
                _map.CanTeleport = connected;

            _lblStatus.Text = $"  {_conn.ConnectionLabel}  ";
            _lblStatus.BackColor = connected ? Color.FromArgb(22, 163, 74) : Color.FromArgb(148, 163, 184);
        }

        private async Task SyncTrainerAsync(bool silent = false)
        {
            if (!EnsureConnected(silent)) return;
            try
            {
                _lblTrainer.Text = "Syncing...";
                var (hasCharm, complete, perfect) = await _conn.SyncTrainerSaveDataAsync();
                _lblTrainer.Text = $"Charm: {(hasCharm ? "Yes" : "No")} | Complete: {complete} | Perfect: {perfect}";
            }
            catch (Exception ex)
            {
                _lblTrainer.Text = silent ? "Dex: Not synced (load into game)" : "Sync failed";
                if (!silent)
                    ShowErr(ex);
            }
        }

        private async Task RefreshPlayerPosAsync()
        {
            if (!_conn.IsConnected) return;
            try
            {
                var pos = await _conn.GetPlayerPosAsync();
                _lblPlayerPos.Text = pos.ToDisplayString();
                _map.SetPlayerPosition(pos);
            }
            catch { }
        }

        private async Task TeleportSafeAsync(Vector3 pos)
        {
            if (!_conn.IsConnected)
            {
                MessageBox.Show("Connect to a Switch first before teleporting.", "Not Connected", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                await _conn.SetPlayerPosAsync(pos, TeleportYOffset);
                _lblPlayerPos.Text = new Vector3(pos.x, pos.y + TeleportYOffset, pos.z).ToDisplayString();
                _map.SetPlayerPosition(pos);
            }
            catch (Exception ex) { ShowErr(ex); }
        }

        private async Task NudgeAsync(float dx, float dz)
        {
            if (!EnsureConnected()) return;
            try
            {
                await _conn.MovePlayerAsync(dx, dz);
                await RefreshPlayerPosAsync();
            }
            catch (Exception ex) { ShowErr(ex); }
        }

        private async Task NudgeYAsync(float dy)
        {
            if (!EnsureConnected()) return;
            try
            {
                var pos = await _conn.GetPlayerPosAsync();
                await _conn.SetPlayerPosAsync(pos.x, pos.y + dy, pos.z);
                await RefreshPlayerPosAsync();
            }
            catch (Exception ex) { ShowErr(ex); }
        }

        private async Task SaveCurrentPosAsync()
        {
            if (!EnsureConnected()) return;
            try
            {
                var pos = await _conn.GetPlayerPosAsync();
                _positions.Add(pos);
                SavePositions();
                _lstPositions.SelectedIndex = _lstPositions.Items.Count - 1;
            }
            catch (Exception ex) { ShowErr(ex); }
        }

        private async Task LoadSelectedPosAsync()
        {
            if (_lstPositions.SelectedItem is Vector3 pos)
                await TeleportSafeAsync(pos);
        }

        private void DeleteSelectedPos()
        {
            int idx = _lstPositions.SelectedIndex;
            if (idx >= 0)
            {
                _positions.RemoveAt(idx);
                SavePositions();
            }
        }

        private void LoadPositions()
        {
            _positions.Clear();
            if (File.Exists(PositionsFile))
            {
                foreach (var line in File.ReadAllLines(PositionsFile))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    try { _positions.Add(Vector3.FromString(line)); } catch { }
                }
            }
            RefreshPositionsList();
        }

        private void SavePositions()
        {
            var sb = new StringBuilder();
            foreach (var p in _positions)
                sb.AppendLine(p.ToString());
            File.WriteAllText(PositionsFile, sb.ToString());
            RefreshPositionsList();
        }

        private void RefreshPositionsList()
        {
            _lstPositions.Items.Clear();
            foreach (var p in _positions)
                _lstPositions.Items.Add(p);
        }

        private async Task ReadTimeAsync()
        {
            if (!EnsureConnected()) return;
            try
            {
                var t = await _conn.GetTimeAsync();
                _numHour.Value = t.Hour;
                _numMinute.Value = t.Minute;
                _numSecond.Value = t.Second;
                _lblTimePeriod.Text = t.PeriodName;
            }
            catch (Exception ex) { ShowErr(ex); }
        }

        private async Task SetTimeAsync(int h, int m, int s)
        {
            if (!EnsureConnected()) return;
            try
            {
                await _conn.SetTimeAsync(h, m, s);
                _lblTimePeriod.Text = GameTime.GetPeriodName(h);
            }
            catch (Exception ex) { ShowErr(ex); }
        }

        private async Task ApplyTimePresetAsync(int h, int m, int s)
        {
            _numHour.Value = h;
            _numMinute.Value = m;
            _numSecond.Value = s;
            await SetTimeAsync(h, m, s);
        }

        private async Task ReadWeatherAsync()
        {
            if (!EnsureConnected()) return;
            try
            {
                var (w, forced) = await _conn.GetWeatherAsync();
                for (int i = 0; i < _cmbWeather.Items.Count; i++)
                {
                    if (_cmbWeather.Items[i] is WeatherOption opt && opt.Value == w)
                    {
                        _cmbWeather.SelectedIndex = i;
                        break;
                    }
                }
                _lblWeather.Text = forced ? "Weather*:" : "Weather:";
            }
            catch (Exception ex) { ShowErr(ex); }
        }

        private async Task SetWeatherAsync()
        {
            if (!EnsureConnected()) return;
            try
            {
                if (_cmbWeather.SelectedItem is WeatherOption opt)
                {
                    await _conn.SetWeatherAsync(opt.Value);
                    _lblWeather.Text = opt.Value == WeatherType.Natural ? "Weather:" : "Weather*:";
                }
            }
            catch (Exception ex) { ShowErr(ex); }
        }

        private async Task TriggerDistortionSafeAsync()
        {
            if (!EnsureConnected()) return;
            try
            {
                await _conn.TriggerDistortionAsync();
                MessageBox.Show("Space-Time Distortion trigger patch pulsed (500ms) and restored.", "Distortion", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { ShowErr(ex); }
        }

        private async Task AutoPollTickAsync()
        {
            if (_pollBusy || !_conn.IsConnected || _bot.IsRunning)
                return;
            _pollBusy = true;
            try
            {
                await RefreshPlayerPosAsync();
                await ScanLiveSpawnersAsync(silentErrors: true);
            }
            finally
            {
                _pollBusy = false;
            }
        }

        private async Task ScanLiveSpawnersAsync(bool silentErrors = false)
        {
            if (!EnsureConnected(silentErrors)) return;
            try
            {
                if (_conn.IsConnected && !_conn.HasSyncedTrainer)
                    await SyncTrainerAsync(silent: true);
                _liveSpawns = await LiveRadarScanner.ScanAreaSpawnersAsync(_conn, CurrentArea, _chkLookahead.Checked, 120);
                RefreshLiveGrid();
                RebuildMapMarkers();

                var shinies = _liveSpawns.Where(s => s.IsShiny).ToList();
                if (shinies.Count > 0)
                {
                    _latestShiny = shinies[0];
                    ShowShinyBanner($"{shinies.Count} LIVE SHIN{(shinies.Count == 1 ? "Y" : "IES")} in {PLAOffsets.GetAreaDisplayName(CurrentArea)}! Latest: {shinies[0].Label} @ {shinies[0].CoordsText}", shinies[0].Position);
                }
            }
            catch (Exception ex)
            {
                if (!silentErrors) ShowErr(ex);
            }
        }

        private void RefreshLiveGrid()
        {
            IEnumerable<LiveSpawnEntry> q = _liveSpawns;
            if (_chkShiniesOnly.Checked)
                q = q.Where(s => s.IsShiny);
            else if (!_chkShowRegular.Checked)
                q = q.Where(s => s.IsShiny || s.Category != "Regular");

            var list = q.OrderByDescending(s => s.IsShiny).ThenByDescending(s => s.IsAlpha).ThenBy(s => s.GroupId).ToList();
            _dgvLive.DataSource = new BindingList<LiveSpawnEntry>(list);
        }

        private void RebuildMapMarkers()
        {
            var markers = new List<MapMarker>();
            foreach (var s in _liveSpawns)
            {
                if (MathF.Abs(s.Position.x) < 0.01f && MathF.Abs(s.Position.z) < 0.01f)
                    continue;
                var kind = s.IsShiny
                    ? (s.IsAlpha ? MapMarkerKind.ShinyAlpha : MapMarkerKind.Shiny)
                    : s.Category switch
                    {
                        "Legend" => MapMarkerKind.Legend,
                        "StaticAlpha" => MapMarkerKind.StaticAlpha,
                        "Outbreak" => MapMarkerKind.Outbreak,
                        _ => MapMarkerKind.Regular,
                    };
                markers.Add(new MapMarker
                {
                    Position = s.Position,
                    Label = $"{s.ShinyTag} {s.Label}".Trim(),
                    Detail = $"{s.Category} | IVs {s.IVString} | {s.NatureName}",
                    Kind = kind,
                    Species = s.Species,
                    Tag = s,
                });
            }

            foreach (var o in _outbreaks.Where(o => o.Area == CurrentArea))
            {
                var kind = (o.DirectShalphaCount > 0 || o.HasPermutedShalpha) ? MapMarkerKind.ShinyAlpha
                    : (o.DirectShinyCount > 0 || o.HasPermutedShiny) ? MapMarkerKind.Shiny
                    : o.IsMMO ? MapMarkerKind.MMO : MapMarkerKind.Outbreak;
                markers.Add(new MapMarker
                {
                    Position = o.Position,
                    Label = $"{o.KindText} {o.SpeciesName}",
                    Detail = $"Direct: {o.DirectHitsText} | Permuted: {o.PermuteHitsText}",
                    Kind = kind,
                    Species = o.Species,
                    Tag = o,
                });
            }

            foreach (var d in _distortions)
            {
                markers.Add(new MapMarker
                {
                    Position = d.Position,
                    Label = d.Label,
                    Detail = d.IsShiny ? $"★ SHINY! {d.IVString}" : d.Extra,
                    Kind = d.IsShiny ? MapMarkerKind.Shiny : MapMarkerKind.Distortion,
                    Species = d.Species,
                    Tag = d,
                });
            }

            if (_plotTreesOnMap)
            {
                bool liveMode = _cmbTreeViewMode?.SelectedIndex == 1;
                if (liveMode)
                {
                    foreach (var t in GetFilteredTreeLiveEntries())
                    {
                        if (!t.HasCoords) continue;
                        var kind = t.IsShiny
                            ? (t.IsAlpha ? MapMarkerKind.ShinyAlpha : MapMarkerKind.Shiny)
                            : t.Kind == "Crystal" ? MapMarkerKind.Crystal : MapMarkerKind.Tree;
                        markers.Add(new MapMarker
                        {
                            Position = t.Position,
                            Label = $"{t.ShinyTag} {t.Kind} {t.Identifier} ({t.StateText})".Trim(),
                            Detail = $"{t.SpeciesDisplay} | IVs {t.IVString} | {t.NatureName}",
                            Kind = kind,
                            Species = t.Species,
                            Tag = t,
                        });
                    }
                }
                else
                {
                    foreach (var n in GetFilteredTreeCatalogEntries())
                    {
                        markers.Add(new MapMarker
                        {
                            Position = n.Position,
                            Label = $"{n.Kind} {n.Identifier} ({n.RateText})",
                            Detail = n.EncounterSummary,
                            Kind = n.Kind == "Crystal" ? MapMarkerKind.Crystal : MapMarkerKind.Tree,
                            Species = n.PossibleSpecies.FirstOrDefault(),
                            Tag = n,
                        });
                    }
                }
            }

            _map.SetMarkers(markers);
        }

        private async Task ScanOutbreaksAsync(bool permute)
        {
            if (!EnsureConnected()) return;
            try
            {
                if (_conn.IsConnected && !_conn.HasSyncedTrainer)
                    await SyncTrainerAsync(silent: true);
                var mode = Enum.Parse<PermuteCriteriaMode>(_cmbOutbreakCriteria.SelectedItem?.ToString() ?? "Shiny");
                var pathFilter = Enum.Parse<PermutePathFilter>(_cmbOutbreakPathFilter.SelectedItem?.ToString() ?? "FeasibleOnly");
                int depth = (int)_numOutbreakDepth.Value;
                _lblOutbreakStatus.Text = "Scanning...";
                _outbreaks = await OutbreakScanner.ScanAllAsync(_conn, permute, mode, pathFilter, depth, msg => SafeInvoke(() => _lblOutbreakStatus.Text = msg), currentArea: CurrentArea);
                _dgvOutbreaks.DataSource = new BindingList<OutbreakEntry>(_outbreaks);
                _lblOutbreakStatus.Text = $"Found {_outbreaks.Count} outbreaks.";
                RebuildMapMarkers();

                var shinyHit = _outbreaks.FirstOrDefault(o => o.DirectShinyCount > 0 || o.HasPermutedShiny);
                if (shinyHit is not null)
                    ShowShinyBanner($"OUTBREAK HIT: {shinyHit.KindText} {shinyHit.SpeciesName} in {shinyHit.AreaName} ({shinyHit.DirectHitsText} / {shinyHit.PermuteHitsText})", shinyHit.Position);
            }
            catch (Exception ex)
            {
                _lblOutbreakStatus.Text = "Scan failed";
                ShowErr(ex);
            }
        }

        private void ResetTraceButtonUI()
        {
            _btnOutbreakTrace.Text = "Record MMO Trace";
            _btnOutbreakTrace.UseVisualStyleBackColor = true;
            _btnOutbreakTrace.ForeColor = SystemColors.ControlText;
        }

        private async Task ToggleOutbreakTraceAsync()
        {
            if (_mmoTracer.IsRecording)
            {
                string? saved = await _mmoTracer.StopAndSaveAsync();
                ResetTraceButtonUI();
                if (!string.IsNullOrEmpty(saved))
                {
                    try { Clipboard.SetText(saved); } catch { }
                    MessageBox.Show(
                        $"MMO trace saved ({_mmoTracer.EventCount} events):\n{saved}\n\nThe file path has been copied to your clipboard — please share this .txt file for troubleshooting.",
                        "MMO Trace Saved",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                return;
            }

            if (!_conn.IsConnected)
            {
                MessageBox.Show("Connect to the Switch first.", "Not Connected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var o = SelectedOutbreak();
            if (o is null)
            {
                MessageBox.Show("Scan outbreaks and select the outbreak row you want to trace first.", "No Outbreak Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                if (!_conn.HasSyncedTrainer)
                    await SyncTrainerAsync(silent: true);

                var mode = Enum.Parse<PermuteCriteriaMode>(_cmbOutbreakCriteria.SelectedItem?.ToString() ?? "Shiny");
                var pathFilter = Enum.Parse<PermutePathFilter>(_cmbOutbreakPathFilter.SelectedItem?.ToString() ?? "FeasibleOnly");
                int depth = (int)_numOutbreakDepth.Value;

                bool seedUpdated = false;
                if (o.LiveSpawnerGroupId == null)
                    seedUpdated = await OutbreakScanner.ReconcileSingleEntryAsync(_conn, o, CurrentArea);

                if (o.PermuteLines.Count == 0 || seedUpdated)
                {
                    _lblOutbreakStatus.Text = $"Permuting {o.SpeciesName} before starting trace...";
                    await OutbreakScanner.PermuteSingleOutbreakAsync(o, mode, pathFilter, depth);
                    _dgvOutbreaks.Refresh();
                    ShowOutbreakDetail(o);
                }

                _mmoTracer.Start(_conn, o, CurrentArea, mode, pathFilter, depth);
                _btnOutbreakTrace.Text = "Stop Trace & Save";
                _btnOutbreakTrace.BackColor = Color.FromArgb(220, 38, 38);
                _btnOutbreakTrace.ForeColor = Color.White;
            }
            catch (Exception ex)
            {
                ResetTraceButtonUI();
                ShowErr(ex);
            }
        }

        private void CopySelectedOutbreakSpawnerJson()
        {
            var o = SelectedOutbreak();
            if (o is null)
                return;
            string json = OutbreakScanner.BuildSpawnerJson(o);
            Clipboard.SetText(json);
            _lblOutbreakStatus.Text = $"Copied PermuteMMO spawner.json for {o.SpeciesName} ({o.GroupSeed:X16}).";
        }

        private async Task PermuteSelectedOutbreakAsync()
        {
            var o = SelectedOutbreak();
            if (o is null) return;
            try
            {
                if (_conn.IsConnected && !_conn.HasSyncedTrainer)
                    await SyncTrainerAsync(silent: true);
                if (_conn.IsConnected && o.LiveSpawnerGroupId == null)
                    await OutbreakScanner.ReconcileSingleEntryAsync(_conn, o, CurrentArea);
                var mode = Enum.Parse<PermuteCriteriaMode>(_cmbOutbreakCriteria.SelectedItem?.ToString() ?? "Shiny");
                var pathFilter = Enum.Parse<PermutePathFilter>(_cmbOutbreakPathFilter.SelectedItem?.ToString() ?? "FeasibleOnly");
                int depth = (int)_numOutbreakDepth.Value;
                _lblOutbreakStatus.Text = $"Permuting {o.SpeciesName}...";
                await OutbreakScanner.PermuteSingleOutbreakAsync(o, mode, pathFilter, depth);
                _dgvOutbreaks.Refresh();
                ShowOutbreakDetail(o);
                RebuildMapMarkers();
                _lblOutbreakStatus.Text = o.Summary;
            }
            catch (Exception ex)
            {
                _lblOutbreakStatus.Text = "Permute failed";
                ShowErr(ex);
            }
        }

        private void UpdateCampDefaultText()
        {
            _txtCampCoords.Text = PLAOffsets.GetProfessorCoords(CurrentArea).ToString();
            _txtSpawnCoords.Text = PLAOffsets.JubilifeGateGuardCoords.ToString();
        }

        private void StartBot()
        {
            if (!_conn.IsConnected)
            {
                MessageBox.Show("Connect to the Switch first.", "Not Connected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var mode = Enum.Parse<HuntMode>(_cmbHuntMode.SelectedItem?.ToString() ?? "LiveRadarMonitor");
            Vector3 camp = mode == HuntMode.StaticAlphaReset
                ? PLAOffsets.GetProfessorCoords(CurrentArea)
                : PLAOffsets.GetDefaultCampCoords(CurrentArea);
            Vector3 spawn = mode == HuntMode.StaticAlphaReset
                ? PLAOffsets.JubilifeGateGuardCoords
                : camp;
            try { if (!string.IsNullOrWhiteSpace(_txtCampCoords.Text)) camp = Vector3.FromString(_txtCampCoords.Text); } catch { }
            try { if (!string.IsNullOrWhiteSpace(_txtSpawnCoords.Text)) spawn = Vector3.FromString(_txtSpawnCoords.Text); } catch { }

            var filter = new HuntFilter
            {
                RequireShiny = _chkHuntShiny.Checked,
                RequireAlpha = _chkHuntAlpha.Checked,
                SquareShinyOnly = _chkHuntSquare.Checked,
                MinPerfectIVs = (int)_numHuntMinIV.Value,
            };

            if (!string.IsNullOrWhiteSpace(_txtHuntSpecies.Text))
            {
                var names = GameInfo.GetStrings(GameLanguage.DefaultLanguage).Species;
                foreach (var token in _txtHuntSpecies.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    for (ushort i = 1; i < names.Count; i++)
                    {
                        if (string.Equals(names[i], token, StringComparison.OrdinalIgnoreCase))
                        {
                            filter.SpeciesFilter.Add(i);
                            break;
                        }
                    }
                }
            }

            var obCriteria = Enum.Parse<PermuteCriteriaMode>(_cmbHuntOutbreakCriteria.SelectedItem?.ToString() ?? "Shiny");
            var obPathFilter = Enum.Parse<PermutePathFilter>(_cmbHuntOutbreakPathFilter.SelectedItem?.ToString() ?? "FeasibleOnly");
            _bot.Start(mode, CurrentArea, filter, camp, spawn, (int)_numHuntPollMs.Value, _chkHuntTpOnMatch.Checked, _chkHuntInvincible.Checked, _chkHuntHomeOnMatch.Checked, obCriteria, TeleportYOffset, (int)_numHuntMaxAdvances.Value, _chkHuntRunToProf.Checked, obPathFilter);
        }

        private void AppendHuntLog(string msg)
        {
            _rtbHuntLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}{Environment.NewLine}");
            _rtbHuntLog.ScrollToCaret();
        }

        private void UpdateMultiInfo()
        {
            if (_cmbMultiPreset.SelectedItem is MultiSpawnerPreset p)
            {
                string grpInfo = p.DefaultGroupId.HasValue ? $"Default Grp: {p.DefaultGroupId.Value}  |  " : "";
                string hashInfo = p.KnownHashes.Length > 0 ? string.Join(", ", p.KnownHashes.Select(h => $"{h:X16}")) : "None";
                _lblMultiInfo.Text = $"{grpInfo}{p.Conditions}  |  Known Hashes: {hashInfo}";
                if (p.DefaultGroupId.HasValue && _numMultiGroupId is not null)
                    _numMultiGroupId.Value = Math.Clamp(p.DefaultGroupId.Value, (int)_numMultiGroupId.Minimum, (int)_numMultiGroupId.Maximum);
            }
        }

        private async Task ReadMultiSeedFromGameAsync()
        {
            if (!EnsureConnected()) return;
            try
            {
                int groupId = (int)_numMultiGroupId.Value;
                var preset = _cmbMultiPreset.SelectedItem as MultiSpawnerPreset;
                var info = await _conn.ReadSpawnerInfoAsync(groupId);
                bool autoMatched = false;

                if (preset is not null && preset.KnownHashes.Length > 0 && !preset.KnownHashes.Contains(info.SpawnerHash))
                {
                    var found = await _conn.FindSpawnerByHashesAsync(preset.KnownHashes);
                    if (found is { } f)
                    {
                        groupId = f.GroupId;
                        _numMultiGroupId.Value = Math.Clamp(groupId, (int)_numMultiGroupId.Minimum, (int)_numMultiGroupId.Maximum);
                        info = (f.OrigGroupSeed, f.MetaGroupSeed, f.SpawnerHash, f.IsOriginal, 0);
                        autoMatched = true;
                    }
                }

                ulong seed = info.IsOriginal
                    ? info.OrigGroupSeed
                    : (info.OrigGroupSeed != 0 ? info.OrigGroupSeed : info.MetaGroupSeed);

                if (seed == 0)
                {
                    MessageBox.Show($"Group seed was 0 for Group ID {groupId}. Load into the matching area or use Tab 6 Seed Reverser.", "Read Seed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                _txtMultiSeed.Text = $"0x{seed:X16}";

                if (!info.IsOriginal)
                {
                    _rtbMultiOutput.Text =
                        $"⚠ Spawner Group #{groupId} (Hash {info.SpawnerHash:X16}) appears partially cleared or already despawned (IsOriginalSeed = false).\r\n" +
                        $"Loaded seed: 0x{seed:X16} (Meta GroupSeed: 0x{info.MetaGroupSeed:X16}).\r\n" +
                        $"For accurate permutations, reload a save from before approaching the spawner, OR catch the 2 Pokémon and use Tab 6 Seed Reverser (MultiSpawn mode).";
                }
                else if (autoMatched && preset is not null)
                {
                    _rtbMultiOutput.Text = $"Auto-located '{preset.Name}' at Group #{groupId} (Hash {info.SpawnerHash:X16}). Seed: 0x{seed:X16} (original untouched state).";
                }
            }
            catch (Exception ex) { ShowErr(ex); }
        }

        private async Task RunMultiPermuteAsync()
        {
            if (_cmbMultiPreset.SelectedItem is not MultiSpawnerPreset preset) return;
            if (!MultiSpawnerPermuter.TryParseSeed(_txtMultiSeed.Text, out ulong seed))
            {
                MessageBox.Show("Enter a valid hex or decimal group seed.", "Invalid Seed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                _rtbMultiOutput.Text = $"Permuting {preset.Name} for seed {seed:X16}...";
                var mode = Enum.Parse<PermuteCriteriaMode>(_cmbMultiCriteria.SelectedItem?.ToString() ?? "Shiny");
                var (count, lines) = await MultiSpawnerPermuter.PermuteAsync(preset, seed, mode);
                _rtbMultiOutput.Text = count == 0
                    ? $"No {mode} paths found for {preset.Name} (seed {seed:X16})."
                    : $"=== {preset.Name} | Seed {seed:X16} | {count} path(s) ===\r\n" + string.Join("\r\n", lines);
            }
            catch (Exception ex) { ShowErr(ex); }
        }

        private async Task ScanDistortionsAsync()
        {
            if (!EnsureConnected()) return;
            try
            {
                _distortions = await LiveRadarScanner.ScanDistortionsAsync(_conn, CurrentArea);
                _dgvDistortions.DataSource = new BindingList<LiveSpawnEntry>(_distortions);
                RebuildMapMarkers();
                var hit = _distortions.FirstOrDefault(d => d.IsShiny);
                if (hit is not null)
                    ShowShinyBanner($"DISTORTION SHINY: {hit.Label} @ {hit.CoordsText}", hit.Position);
            }
            catch (Exception ex) { ShowErr(ex); }
        }

        private void AddReverserFiles()
        {
            using var dlg = new OpenFileDialog
            {
                Multiselect = true,
                Filter = "PLA Entities (*.pa8;*.bin)|*.pa8;*.bin|All Files (*.*)|*.*",
            };
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                foreach (var f in dlg.FileNames)
                    _lstReverserFiles.Items.Add(f);
            }
        }

        private async Task RunSeedReverserAsync()
        {
            try
            {
                _txtRevResult.Text = "Running EtumrepMMO + Z3 seed reversal...";
                byte maxRolls = (byte)_numRevMaxRolls.Value;
                var mode = Enum.Parse<SpawnerType>(_cmbRevMode.SelectedItem?.ToString() ?? "All");
                (ulong seed, int firstIdx) res;

                if (_rbRevFiles.Checked)
                {
                    var files = _lstReverserFiles.Items.Cast<string>().ToArray();
                    if (files.Length == 0) { _txtRevResult.Text = "Add at least one .pa8 file."; return; }
                    res = await SeedReverserService.FindSeedFromFilesAsync(files, maxRolls, mode);
                }
                else if (_rbRevBattle.Checked)
                {
                    if (!EnsureConnected()) return;
                    var wilds = await _conn.ReadBattleWildsAsync();
                    if (wilds.Count == 0) { _txtRevResult.Text = "No active wild battle Pokémon found."; return; }
                    res = await SeedReverserService.FindSeedFromEntitiesAsync(wilds.Select(w => w.Entity), maxRolls, mode);
                }
                else
                {
                    if (!EnsureConnected()) return;
                    var pks = await _conn.ReadBoxRangeAsync((int)_numRevBox.Value - 1, (int)_numRevStart.Value - 1, (int)_numRevCount.Value);
                    if (pks.Count == 0) { _txtRevResult.Text = "No valid Pokémon found in that box range."; return; }
                    res = await SeedReverserService.FindSeedFromEntitiesAsync(pks, maxRolls, mode);
                }

                _txtRevResult.Text = res.seed == 0
                    ? "No matching group seed found."
                    : $"0x{res.seed:X16} (dec: {res.seed}, first entity index: {res.firstIdx})";
            }
            catch (Exception ex)
            {
                _txtRevResult.Text = $"Error: {ExceptionUtil.FormatShort(ex)}";
            }
        }

        private BattleWildEntry? GetSelectedBattleWild()
        {
            if (_dgvBattle is null)
                return null;
            if (_dgvBattle.CurrentRow?.Selected == true)
                return _dgvBattle.CurrentRow.DataBoundItem as BattleWildEntry;
            if (_dgvBattle.SelectedRows.Count > 0)
                return _dgvBattle.SelectedRows[0].DataBoundItem as BattleWildEntry;
            return _dgvBattle.CurrentRow?.DataBoundItem as BattleWildEntry;
        }

        private void ShowSelectedBattleWild()
        {
            if (_picBattleSprite is null || _lblBattleDetail is null)
                return;
            if (GetSelectedBattleWild() is BattleWildEntry bw)
            {
                var pk = bw.Entity;
                _picBattleSprite.Image = SpriteHelper.GetSprite(pk.Species, pk.Form, pk.IsShiny, pk.IsAlpha, 72);
                _lblBattleDetail.Text = $"{bw.ShinyTag} {(pk.IsAlpha ? "α-" : "")}{bw.SpeciesName} Lv.{pk.CurrentLevel}\nEC: {pk.EncryptionConstant:X8}   PID: {pk.PID:X8}   XOR: {pk.ShinyXor}\nIVs: {bw.IVString}   Nature: {bw.NatureName}   Height/Weight: {pk.HeightScalar}/{pk.WeightScalar}";
            }
            else if (_battleWilds.Count == 0)
            {
                _picBattleSprite.Image = null;
                _lblBattleDetail.Text = "No active wild battle Pokémon found.\nStart a wild battle and click 'Read Battle Wilds'.";
            }
        }

        private async Task ReadBattleWildsAsync()
        {
            if (!EnsureConnected()) return;
            try
            {
                _battleWilds = await _conn.ReadBattleWildsAsync();
                _dgvBattle.DataSource = new BindingList<BattleWildEntry>(_battleWilds);
                if (_dgvBattle.Rows.Count > 0)
                {
                    _dgvBattle.ClearSelection();
                    _dgvBattle.Rows[0].Selected = true;
                }
                ShowSelectedBattleWild();
            }
            catch (Exception ex) { ShowErr(ex); }
        }

        private void DumpSelectedBattleWild()
        {
            if (GetSelectedBattleWild() is not BattleWildEntry bw) return;
            using var sfd = new SaveFileDialog
            {
                Filter = "PLA Entity (*.pa8)|*.pa8",
                FileName = $"{bw.SpeciesName}_{bw.Entity.EncryptionConstant:X8}.pa8",
            };
            if (sfd.ShowDialog(this) == DialogResult.OK)
                File.WriteAllBytes(sfd.FileName, bw.Entity.Data.ToArray());
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------
        private int S(int px) => (int)Math.Round(px * (DeviceDpi / 96.0));

        private static TableLayoutPanel MakeSingleColTable(int rowCount, Padding? padding = null)
        {
            var t = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = rowCount,
                Margin = Padding.Empty,
                Padding = padding ?? Padding.Empty,
            };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return t;
        }

        private SplitContainer MakeSplit(double leftRatio)
        {
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
            };
            bool initialized = false;
            void ApplyRatio()
            {
                if (initialized) return;
                int minPane = S(240);
                int minNeeded = (minPane * 2) + split.SplitterWidth;
                if (split.Width <= minNeeded) return;
                int target = (int)Math.Round(split.Width * leftRatio);
                int max = split.Width - minPane - split.SplitterWidth;
                split.Panel1MinSize = minPane;
                split.Panel2MinSize = minPane;
                split.SplitterDistance = Math.Clamp(target, minPane, max);
                initialized = true;
            }
            split.SizeChanged += (_, _) => ApplyRatio();
            split.VisibleChanged += (_, _) => ApplyRatio();
            return split;
        }

        private static FlowLayoutPanel MakeWrapFlow(Padding? padding = null) => new()
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = Padding.Empty,
            Padding = padding ?? Padding.Empty,
        };

        private Button MakeBtn(string text, int minWidth, EventHandler onClick)
        {
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(S(minWidth), S(24)),
                Padding = new Padding(S(6), S(1), S(6), S(1)),
                Margin = new Padding(S(2)),
                TextAlign = ContentAlignment.MiddleCenter,
                UseVisualStyleBackColor = true,
            };
            b.Click += onClick;
            return b;
        }

        private static DataGridView MakeGrid()
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AutoGenerateColumns = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                BackgroundColor = Color.White,
            };
            g.DataError += (_, e) => { e.ThrowException = false; };
            return g;
        }

        private FlowLayoutPanel MakeLabeledRow(string label, Control ctrl)
        {
            var row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 2, 0, 2) };
            row.Controls.Add(new Label { Text = label, AutoSize = true, MinimumSize = new Size(S(130), S(24)), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(0, 3, 6, 0) });
            row.Controls.Add(ctrl);
            return row;
        }

        private static void ShowErr(Exception ex) =>
            MessageBox.Show(ExceptionUtil.FormatFull(ex), "PLAShinyWarper Error", MessageBoxButtons.OK, MessageBoxIcon.Error);

        // ------------------------------------------------------------------
        // TAB 7: Trees & Landmarks (Shaking Trees, Ores, Boxes, Snow Piles)
        // ------------------------------------------------------------------
        private TabPage BuildTreesLandmarksTab()
        {
            var page = new TabPage("Trees & Landmarks") { Padding = new Padding(8) };
            var root = MakeSingleColTable(3);
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // Row 0: Action buttons
            var actions = MakeWrapFlow(new Padding(0, 0, 0, 4));
            _btnTreeScanRam = RequireConnection(MakeBtn("Scan Live Trees (RAM)", 155, async (_, _) => await ScanLiveTreesAsync()));
            actions.Controls.Add(_btnTreeScanRam);
            actions.Controls.Add(MakeBtn("Load Save (main)", 125, (_, _) => LoadTreesFromSave()));
            actions.Controls.Add(MakeBtn("Import allLandMarks.csv", 160, (_, _) => ImportLandMarksCsvDialog()));
            _btnTreeTeleport = RequireConnection(MakeBtn("Teleport Selected", 125, async (_, _) => await TeleportSelectedTreeAsync()));
            actions.Controls.Add(_btnTreeTeleport);
            _btnTreePlotMap = MakeBtn("Plot on Map", 95, (_, _) => PlotTreesOnMap());
            actions.Controls.Add(_btnTreePlotMap);
            _lblTreeStatus = new Label
            {
                Text = "Ready — all 5 areas' landmark hashes bundled; browse catalog or scan live RAM (block 0x0A49F0EF).",
                AutoSize = true,
                Margin = new Padding(8, 7, 4, 0),
                ForeColor = Color.FromArgb(51, 65, 85),
            };
            actions.Controls.Add(_lblTreeStatus);
            root.Controls.Add(actions, 0, 0);

            // Row 1: Filter toolbar
            var filters = MakeWrapFlow(new Padding(0, 0, 0, 6));
            filters.Controls.Add(new Label { Text = "View:", AutoSize = true, Margin = new Padding(0, 7, 2, 0) });
            _cmbTreeViewMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(200), Margin = new Padding(0, 4, 8, 0) };
            _cmbTreeViewMode.Items.AddRange(["Map Catalog (All Trees & Ores)", "Live RAM / Save Scan"]);
            _cmbTreeViewMode.SelectedIndex = 0;
            _cmbTreeViewMode.SelectedIndexChanged += (_, _) =>
            {
                if (_updatingTreeFilters) return;
                RebuildTreeSpeciesFilter();
                RefreshTreeGrid();
            };
            filters.Controls.Add(_cmbTreeViewMode);

            filters.Controls.Add(new Label { Text = "Type:", AutoSize = true, Margin = new Padding(2, 7, 2, 0) });
            _cmbTreeKindFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(96), Margin = new Padding(0, 4, 8, 0) };
            _cmbTreeKindFilter.Items.AddRange(["All", "Tree", "Crystal", "Box", "Snow", "ItemOnly", "Unmapped"]);
            _cmbTreeKindFilter.SelectedIndex = 0;
            _cmbTreeKindFilter.SelectedIndexChanged += (_, _) => { if (!_updatingTreeFilters) RefreshTreeGrid(); };
            filters.Controls.Add(_cmbTreeKindFilter);

            filters.Controls.Add(new Label { Text = "Species:", AutoSize = true, Margin = new Padding(2, 7, 2, 0) });
            _cmbTreeSpeciesFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(130), Margin = new Padding(0, 4, 8, 0) };
            _cmbTreeSpeciesFilter.Items.Add("All");
            _cmbTreeSpeciesFilter.SelectedIndex = 0;
            _cmbTreeSpeciesFilter.SelectedIndexChanged += (_, _) => { if (!_updatingTreeFilters) RefreshTreeGrid(); };
            filters.Controls.Add(_cmbTreeSpeciesFilter);

            _chkTreeShakingOnly = new CheckBox { Text = "Shaking Only", AutoSize = true, Margin = new Padding(2, 6, 8, 0) };
            _chkTreeShakingOnly.CheckedChanged += (_, _) => { if (!_updatingTreeFilters) RefreshTreeGrid(); };
            filters.Controls.Add(_chkTreeShakingOnly);

            _chkTreeShinyOnly = new CheckBox { Text = "Shiny Only", AutoSize = true, Margin = new Padding(2, 6, 8, 0) };
            _chkTreeShinyOnly.CheckedChanged += (_, _) => { if (!_updatingTreeFilters) RefreshTreeGrid(); };
            filters.Controls.Add(_chkTreeShinyOnly);

            _chkTreeLookahead = new CheckBox { Text = "Lookahead", AutoSize = true, Margin = new Padding(2, 6, 4, 0) };
            filters.Controls.Add(_chkTreeLookahead);
            filters.Controls.Add(new Label { Text = "Adv:", AutoSize = true, Margin = new Padding(0, 7, 2, 0) });
            _numTreeMaxAdv = new NumericUpDown { Minimum = 0, Maximum = 200, Value = 20, Width = S(58), Margin = new Padding(0, 4, 4, 0) };
            filters.Controls.Add(_numTreeMaxAdv);
            root.Controls.Add(filters, 0, 1);

            // Row 2: Grid + Detail SplitContainer
            var split = MakeSplit(0.65);

            _dgvTrees = MakeGrid();
            _dgvTrees.SelectionChanged += (_, _) => ShowSelectedTreeDetail();
            _dgvTrees.CurrentCellChanged += (_, _) => ShowSelectedTreeDetail();
            _dgvTrees.CellDoubleClick += async (_, e) =>
            {
                if (e.RowIndex < 0) return;
                try { await TeleportSelectedTreeAsync(); }
                catch (Exception ex) { ShowErr(ex); }
            };
            _dgvTrees.CellFormatting += (_, e) =>
            {
                if (e.CellStyle is null || e.RowIndex < 0 || e.RowIndex >= _dgvTrees.Rows.Count)
                    return;
                if (_dgvTrees.Rows[e.RowIndex].DataBoundItem is LandmarkLiveEntry live)
                {
                    var style = e.CellStyle;
                    if (live.CanEncounter && live.IsArmed && live.IsShiny)
                    {
                        _dgvTreesBoldFont ??= new Font(_dgvTrees.Font, FontStyle.Bold);
                        style.BackColor = Color.FromArgb(254, 215, 170);
                        style.ForeColor = Color.Black;
                        style.Font = _dgvTreesBoldFont;
                    }
                    else if (live.CanEncounter && live.IsShiny)
                    {
                        _dgvTreesBoldFont ??= new Font(_dgvTrees.Font, FontStyle.Bold);
                        style.BackColor = Color.FromArgb(254, 249, 195);
                        style.ForeColor = Color.Black;
                        style.Font = _dgvTreesBoldFont;
                    }
                    else if (live.CanEncounter && live.IsArmed)
                    {
                        _dgvTreesBoldFont ??= new Font(_dgvTrees.Font, FontStyle.Bold);
                        style.BackColor = Color.FromArgb(220, 252, 231);
                        style.ForeColor = Color.Black;
                        style.Font = _dgvTreesBoldFont;
                    }
                    else if (live.CanEncounter && live.IsSparkling)
                    {
                        style.BackColor = Color.FromArgb(224, 242, 254);
                        style.ForeColor = Color.FromArgb(3, 105, 161);
                        style.Font = _dgvTrees.Font;
                    }
                    else
                    {
                        style.BackColor = Color.White;
                        style.ForeColor = Color.FromArgb(100, 116, 139);
                        style.Font = _dgvTrees.Font;
                    }
                }
            };
            split.Panel1.Controls.Add(_dgvTrees);

            var detailGrp = new GroupBox { Text = "Landmark Details", Dock = DockStyle.Fill, Padding = new Padding(8) };
            var detailLayout = MakeSingleColTable(2);
            detailLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            detailLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _picTreeSprite = new PictureBox
            {
                Width = S(96),
                Height = S(96),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.FromArgb(241, 245, 249),
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, 0, 0, 6),
            };
            detailLayout.Controls.Add(_picTreeSprite, 0, 0);

            _rtbTreeDetail = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                Font = new Font("Consolas", 8.75f),
                BackColor = Color.FromArgb(18, 22, 30),
                ForeColor = Color.FromArgb(226, 232, 240),
                WordWrap = true,
            };
            detailLayout.Controls.Add(_rtbTreeDetail, 0, 1);
            detailGrp.Controls.Add(detailLayout);
            split.Panel2.Controls.Add(detailGrp);

            root.Controls.Add(split, 0, 2);
            page.Controls.Add(root);
            return page;
        }

        private void RefreshTreeCatalog()
        {
            _treeCatalogEntries = LandmarkScanner.GetAreaCatalog(CurrentArea);
            _treeLiveEntries = [];
            int encNodes = _treeCatalogEntries.Count(n => n.HasEncounter);
            int mapped = _treeCatalogEntries.Count(n => n.Field01Hash != 0);
            _lblTreeStatus.Text = $"{PLAOffsets.GetAreaDisplayName(CurrentArea)}: {encNodes} tree/ore nodes ({_treeCatalogEntries.Count} total, {mapped} hash-mapped).";
            RebuildTreeSpeciesFilter();
            RefreshTreeGrid();
        }

        private void RebuildTreeSpeciesFilter()
        {
            if (_cmbTreeSpeciesFilter is null) return;
            string prev = _cmbTreeSpeciesFilter.SelectedItem?.ToString() ?? "All";
            var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);

            if (_cmbTreeViewMode.SelectedIndex == 1 && _treeLiveEntries.Count > 0)
            {
                foreach (var e in _treeLiveEntries)
                    if (!string.IsNullOrEmpty(e.SpeciesName)) names.Add(e.SpeciesName);
            }
            else
            {
                foreach (var n in _treeCatalogEntries)
                    foreach (ushort sp in n.PossibleSpecies)
                        names.Add(SpeciesName.GetSpeciesName(sp, 2));
            }

            _updatingTreeFilters = true;
            try
            {
                _cmbTreeSpeciesFilter.Items.Clear();
                _cmbTreeSpeciesFilter.Items.Add("All");
                foreach (string name in names)
                    _cmbTreeSpeciesFilter.Items.Add(name);
                int idx = _cmbTreeSpeciesFilter.Items.IndexOf(prev);
                _cmbTreeSpeciesFilter.SelectedIndex = idx >= 0 ? idx : 0;
            }
            finally
            {
                _updatingTreeFilters = false;
            }
        }

        private List<LandmarkNode> GetFilteredTreeCatalogEntries()
        {
            string kindFilter = _cmbTreeKindFilter.SelectedItem?.ToString() ?? "All";
            string spFilter = _cmbTreeSpeciesFilter.SelectedItem?.ToString() ?? "All";

            IEnumerable<LandmarkNode> q = _treeCatalogEntries;
            if (kindFilter != "All")
                q = q.Where(n => string.Equals(n.Kind, kindFilter, StringComparison.OrdinalIgnoreCase));
            else
                q = q.Where(n => n.HasEncounter);

            if (spFilter != "All")
                q = q.Where(n => n.PossibleSpecies.Any(sp => string.Equals(SpeciesName.GetSpeciesName(sp, 2), spFilter, StringComparison.OrdinalIgnoreCase)));

            return q.OrderBy(n => n.Kind).ThenBy(n => n.Identifier).ToList();
        }

        private List<LandmarkLiveEntry> GetFilteredTreeLiveEntries()
        {
            string kindFilter = _cmbTreeKindFilter.SelectedItem?.ToString() ?? "All";
            string spFilter = _cmbTreeSpeciesFilter.SelectedItem?.ToString() ?? "All";

            IEnumerable<LandmarkLiveEntry> q = _treeLiveEntries;
            if (kindFilter != "All")
                q = q.Where(e => string.Equals(e.Kind, kindFilter, StringComparison.OrdinalIgnoreCase));
            else
                q = q.Where(e => e.CanEncounter);
            if (spFilter != "All")
                q = q.Where(e => string.Equals(e.SpeciesName, spFilter, StringComparison.OrdinalIgnoreCase));
            if (_chkTreeShakingOnly.Checked)
                q = q.Where(e => e.IsArmed);
            if (_chkTreeShinyOnly.Checked)
                q = q.Where(e => e.IsShiny);

            return q.ToList();
        }

        private void RefreshTreeGrid()
        {
            if (_dgvTrees is null) return;
            bool liveMode = _cmbTreeViewMode.SelectedIndex == 1;

            _dgvTrees.DataSource = null;
            _dgvTrees.Columns.Clear();

            if (liveMode)
            {
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "★", DataPropertyName = "ShinyTag", Width = 32 });
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "State", DataPropertyName = "StateText", Width = 72 });
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Type", DataPropertyName = "Kind", Width = 68 });
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", DataPropertyName = "Identifier", Width = 62 });
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Species", DataPropertyName = "SpeciesDisplay", Width = 128 });
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Rolls", DataPropertyName = "RollsText", Width = 54 });
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "IVs", DataPropertyName = "IVString", Width = 126 });
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nature", DataPropertyName = "NatureName", Width = 72 });
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Next ★", DataPropertyName = "NextShinyText", Width = 62 });
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Coords", DataPropertyName = "CoordsText", Width = 132 });
                _dgvTrees.DataSource = new BindingList<LandmarkLiveEntry>(GetFilteredTreeLiveEntries());
            }
            else
            {
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Type", DataPropertyName = "Kind", Width = 68 });
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", DataPropertyName = "Identifier", Width = 56 });
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Table", DataPropertyName = "EncounterTableName", Width = 128 });
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Rate", DataPropertyName = "RateText", Width = 48 });
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Encounters (Day/Sunny)", DataPropertyName = "EncounterSummary", Width = 280 });
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Coords", DataPropertyName = "CoordsText", Width = 132 });
                _dgvTrees.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Hash", DataPropertyName = "HashHex", Width = 128 });
                _dgvTrees.DataSource = new BindingList<LandmarkNode>(GetFilteredTreeCatalogEntries());
            }

            if (_dgvTrees.Rows.Count > 0)
            {
                _dgvTrees.ClearSelection();
                _dgvTrees.Rows[0].Selected = true;
            }
            ShowSelectedTreeDetail();
        }

        private object? GetSelectedTreeItem()
        {
            if (_dgvTrees is null)
                return null;
            if (_dgvTrees.CurrentRow?.Selected == true)
                return _dgvTrees.CurrentRow.DataBoundItem;
            if (_dgvTrees.SelectedRows.Count > 0)
                return _dgvTrees.SelectedRows[0].DataBoundItem;
            return _dgvTrees.CurrentRow?.DataBoundItem;
        }

        private void ShowSelectedTreeDetail()
        {
            if (_rtbTreeDetail is null || _picTreeSprite is null) return;
            try
            {
                var item = GetSelectedTreeItem();
                if (item is LandmarkLiveEntry live)
                {
                    _picTreeSprite.Image = live.Species != 0
                        ? SpriteHelper.GetSprite(live.Species, 0, live.IsShiny, live.IsAlpha, 96)
                        : null;

                    var sb = new StringBuilder();
                    sb.AppendLine($"=== {(live.IsShiny ? live.ShinyTag + " " : "")}{live.SpeciesDisplay} ===");
                    if (!live.CanEncounter)
                    {
                        sb.AppendLine($"State:     {(live.HasCoords ? "Item Only (cannot shake / no Pokémon encounter)" : "Unmapped / Non-Catalog (e.g. snow pile or sub-area gimmick)")}");
                        sb.AppendLine($"Type:      {live.Kind}");
                        sb.AppendLine($"ID:        {live.Identifier} (Slot #{live.SlotIndex})");
                        sb.AppendLine($"Coords:    {live.CoordsText}");
                        sb.AppendLine($"Hash:      {live.HashHex}");
                        sb.AppendLine($"Seed:      {live.SeedHex}");
                    }
                    else if (live.IsSparkling)
                    {
                        sb.AppendLine($"State:     SPARKLING (rare roll {live.RareRoll} < {live.RareRate}% — rare item drop, cannot shake)");
                        sb.AppendLine($"Type:      {live.Kind}");
                        sb.AppendLine($"ID:        {live.Identifier} (Slot #{live.SlotIndex})");
                        sb.AppendLine($"Coords:    {live.CoordsText}");
                        sb.AppendLine($"Hash:      {live.HashHex}");
                        sb.AppendLine($"Seed:      {live.SeedHex}");
                        if (live.NextShinyAdvance >= 0)
                            sb.AppendLine($"Next ★:    Adv +{live.NextShinyAdvance} -> {live.NextShinySummary}");
                    }
                    else
                    {
                        string rareNote = live.RareRate > 0 ? $"rare roll {live.RareRoll} >= {live.RareRate}%, " : "";
                        sb.AppendLine($"State:     {live.StateText} ({rareNote}act roll {live.ActivationRoll} {(live.IsArmed ? "<" : ">=")} {live.ActivationRate}%)");
                        sb.AppendLine($"Type:      {live.Kind}");
                        sb.AppendLine($"ID:        {live.Identifier} (Slot #{live.SlotIndex})");
                        sb.AppendLine($"Coords:    {live.CoordsText}");
                        sb.AppendLine($"Hash:      {live.HashHex}");
                        sb.AppendLine($"Seed:      {live.SeedHex}");
                        sb.AppendLine($"EC:        0x{live.EC:X8} | PID: 0x{live.PID:X8} (Xor {live.ShinyXor})");
                        sb.AppendLine($"Rolls:     {live.RollsText}");
                        sb.AppendLine($"IVs:       {live.IVString}");
                        sb.AppendLine($"Nature:    {live.NatureName} | Gender: {live.GenderText} | Ability: {live.Ability}");
                        if (live.NextShinyAdvance >= 0)
                            sb.AppendLine($"Next ★:    Adv +{live.NextShinyAdvance} -> {live.NextShinySummary}");
                    }
                    sb.AppendLine();
                    sb.AppendLine(live.Extra);
                    if (live.CatalogNode is { } node && node.HasEncounter)
                    {
                        sb.AppendLine();
                        sb.AppendLine($"Encounter Table ({node.EncounterTableName}):");
                        sb.AppendLine("  " + node.EncounterSummary);
                    }
                    _rtbTreeDetail.Text = sb.ToString();
                }
                else if (item is LandmarkNode node)
                {
                    ushort sp = node.PossibleSpecies.FirstOrDefault();
                    _picTreeSprite.Image = sp != 0 ? SpriteHelper.GetSprite(sp, 0, false, false, 96) : null;

                    var sb = new StringBuilder();
                    sb.AppendLine($"=== {node.Kind} #{node.Identifier} ({node.AreaName}) ===");
                    sb.AppendLine($"Coords:    {node.CoordsText}");
                    sb.AppendLine($"Table:     {(string.IsNullOrEmpty(node.EncounterTableName) ? "(Item only)" : node.EncounterTableName)}");
                    sb.AppendLine($"Act Rate:  {node.RateText}");
                    if (node.RareRate > 0)
                        sb.AppendLine($"Rare Rate: {node.RareRate}% (Sparkling)");
                    sb.AppendLine($"Field01:   {node.HashHex}");
                    sb.AppendLine($"Rewards:   {node.RewardSummary}");
                    sb.AppendLine();
                    sb.AppendLine("Encounters:");
                    sb.AppendLine("  " + node.EncounterSummary);
                    _rtbTreeDetail.Text = sb.ToString();
                }
                else
                {
                    _picTreeSprite.Image = null;
                    _rtbTreeDetail.Text = "Select a tree, ore crystal, box, or snow pile row to view details.";
                }
            }
            catch (Exception ex)
            {
                _rtbTreeDetail.Text = $"Unable to display landmark details:\n{ExceptionUtil.FormatShort(ex)}";
            }
        }

        private async Task ScanLiveTreesAsync()
        {
            if (!_conn.IsConnected)
            {
                MessageBox.Show("Connect to the Switch first (or use 'Load Save (main)').", "Not Connected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                _btnTreeScanRam.Enabled = false;
                if (!_conn.HasSyncedTrainer)
                    await SyncTrainerAsync(silent: true);

                bool lookahead = _chkTreeLookahead.Checked;
                int maxAdv = (int)_numTreeMaxAdv.Value;
                _lblTreeStatus.Text = "Locating landmark block (0x0A49F0EF) in RAM...";

                var (addr, entries) = await LandmarkScanner.ScanLiveFromRamAsync(
                    _conn, CurrentArea, lookahead, maxAdv,
                    msg => SafeInvoke(() => _lblTreeStatus.Text = msg));

                _treeLiveEntries = entries;
                int encNodes = entries.Count(e => e.CanEncounter);
                int shaking = entries.Count(e => e.CanEncounter && e.IsArmed);
                int shiny = entries.Count(e => e.CanEncounter && e.IsShiny);
                int shakingShiny = entries.Count(e => e.CanEncounter && e.IsArmed && e.IsShiny);
                int mapped = entries.Count(e => e.HasCoords);

                _updatingTreeFilters = true;
                _cmbTreeViewMode.SelectedIndex = 1;
                _updatingTreeFilters = false;
                RebuildTreeSpeciesFilter();
                RefreshTreeGrid();

                _lblTreeStatus.Text = $"RAM 0x{addr:X}: {encNodes} encounter nodes ({entries.Count} total) | {shaking} shaking | {shiny} shiny ({shakingShiny} shaking ★) | {mapped} mapped.";

                var hit = entries.FirstOrDefault(e => e.IsArmed && e.IsShiny);
                if (hit is not null && hit.HasCoords)
                    ShowShinyBanner($"SHAKING TREE/ORE SHINY: {hit.SpeciesDisplay} ({hit.IVString} {hit.NatureName})", hit.Position);
                else if (hit is not null)
                    ShowShinyBanner($"SHAKING TREE/ORE SHINY (Unmapped {hit.Identifier}, Roll {hit.RollsText})", PLAOffsets.GetDefaultCampCoords(CurrentArea));
            }
            catch (Exception ex)
            {
                _lblTreeStatus.Text = "Tree scan failed";
                ShowErr(ex);
            }
            finally
            {
                _btnTreeScanRam.Enabled = _conn.IsConnected;
            }
        }

        private void LoadTreesFromSave()
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Select PLA Save File (main)",
                Filter = "All Files (*.*)|*.*",
            };
            if (ofd.ShowDialog() != DialogResult.OK)
                return;

            try
            {
                bool lookahead = _chkTreeLookahead.Checked;
                int maxAdv = (int)_numTreeMaxAdv.Value;
                _treeLiveEntries = LandmarkScanner.LoadFromSaveFile(ofd.FileName, CurrentArea, lookahead, maxAdv);

                int encNodes = _treeLiveEntries.Count(e => e.CanEncounter);
                int shaking = _treeLiveEntries.Count(e => e.CanEncounter && e.IsArmed);
                int shiny = _treeLiveEntries.Count(e => e.CanEncounter && e.IsShiny);
                int shakingShiny = _treeLiveEntries.Count(e => e.CanEncounter && e.IsArmed && e.IsShiny);
                int mapped = _treeLiveEntries.Count(e => e.HasCoords);

                _updatingTreeFilters = true;
                _cmbTreeViewMode.SelectedIndex = 1;
                _updatingTreeFilters = false;
                RebuildTreeSpeciesFilter();
                RefreshTreeGrid();

                _lblTreeStatus.Text = $"Save loaded: {encNodes} encounter nodes ({_treeLiveEntries.Count} total) | {shaking} shaking | {shiny} shiny ({shakingShiny} shaking ★) | {mapped} mapped.";
            }
            catch (Exception ex)
            {
                _lblTreeStatus.Text = "Save load failed";
                ShowErr(ex);
            }
        }

        private void ImportLandMarksCsvDialog()
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Select pkNX allLandMarks.csv",
                Filter = "CSV / TSV Files (*.csv;*.tsv;*.txt)|*.csv;*.tsv;*.txt|All Files (*.*)|*.*",
            };
            if (ofd.ShowDialog() != DialogResult.OK)
                return;

            try
            {
                var (mapped, total) = LandmarkScanner.ImportAllLandMarksCsv(ofd.FileName);
                _conn.ClearLandmarkCache();
                RefreshTreeCatalog();
                MessageBox.Show(
                    $"Mapped {mapped} landmark hash(es) from {total} CSV row(s).\nSaved to Resources\\Landmarks\\landmark_hashes.json.",
                    "allLandMarks.csv Imported",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                ShowErr(ex);
            }
        }

        private async Task TeleportSelectedTreeAsync()
        {
            if (!EnsureConnected()) return;
            var item = GetSelectedTreeItem();
            if (item is LandmarkLiveEntry live)
            {
                if (!live.HasCoords)
                {
                    MessageBox.Show(
                        "This RAM landmark hash is not in the overworld catalog (likely a sub-area or non-encounter gimmick), so it has no overworld teleport coordinates.\n\nIf you are using a modded ROM, you can click 'Import allLandMarks.csv' to override the bundled hashes.",
                        "Coordinates Not Mapped",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }
                await TeleportSafeAsync(live.Position);
            }
            else if (item is LandmarkNode node)
            {
                await TeleportSafeAsync(node.Position);
            }
        }

        private void PlotTreesOnMap()
        {
            _plotTreesOnMap = true;
            RebuildMapMarkers();
            _tabs.SelectedIndex = 1; // Tab 2: Live Shinies & Map
        }
    }
}
