using System.ComponentModel;
using System.IO;
using System.Text.Json;
using FishAudioStudio.Controls;
using FishAudioStudio.Models;
using FishAudioStudio.Services;
using NAudio.Wave;

namespace FishAudioStudio;

/// <summary>
/// Fenêtre principale de Fish Audio Studio (.NET 8 WinForms) avec 5 onglets :
/// 1. Bibliothèque de Voix (voices.json)
/// 2. Narration & Mixage (texte simple/long, émotions, compteur, BGM, historique)
/// 3. Studio Discussion (multi-voix séquentiel, scripts JSON, exemple, fusion NAudio + BGM)
/// 4. Doublage Vidéo (aperçu vidéo intégré, capture timecode, mixage audio & remux FFmpeg)
/// 5. Lab Audio & Effets DSP (forme d'onde, préréglages, vitesse, EQ 3 bandes, compresseur, réverbération, trim, BGM)
/// </summary>
public sealed class MainForm : Form
{
    private static readonly string[] EmotionTags =
    {
        "[excited]", "[sad]", "[chuckle]", "[whisper]", "[angry]", "[laugh]", "[sigh]", "[pause]"
    };

    private static readonly string[] AvailableModels =
    {
        AppConfig.DefaultFreeModel,
        "s2.1-pro",
        "s2-pro",
        "drama-3",
        "s3-pro"
    };

    private readonly LocalStorageService _storage = new();
    private readonly FishAudioService _fishAudio = new();
    private readonly AudioMergerService _audioMerger = new();
    private readonly AudioEffectsService _audioEffects = new();
    private readonly VideoDubbingService _videoDubbing = new();
    private readonly AudioPlayerService _player = new();

    private AppConfig _config = new();
    private List<VoiceProfile> _voices = new();
    private readonly BindingList<DialogueRowViewModel> _dialogueRows = new();
    private readonly BindingList<DubCueRowViewModel> _dubCueRows = new();
    private readonly BindingList<SessionTake> _sessionHistory = new();

    private byte[]? _narrationAudioBytes;
    private string _narrationAudioFormat = "wav";

    private byte[]? _dialogueAudioBytes;
    private string _dialogueAudioFormat = "wav";

    private byte[]? _dubAudioBytes;
    private string _dubAudioFormat = "wav";

    private float[]? _labSourceSamples;
    private int _labSampleRate = AudioEffectsService.DefaultSampleRate;
    private byte[]? _labMasterBytes;
    private string _labMasterFormat = "wav";
    private string? _labBgmPath;

    private string? _narrationBgmPath;
    private string? _dialogueBgmPath;
    private string? _dubVideoPath;

    private CancellationTokenSource? _activeCts;
    private string _activePlayerContext = string.Empty;
    private readonly System.Windows.Forms.Timer _playbackTimer = new() { Interval = 250 };
    private readonly System.Windows.Forms.Timer _videoTimer = new() { Interval = 200 };
    private bool _darkMode;

    private TabControl _tabs = null!;

    // --- Barre de configuration ---
    private TextBox _txtApiKey = null!;
    private Button _btnToggleApiKey = null!;
    private ComboBox _cmbModel = null!;
    private Button _btnSaveConfig = null!;
    private Label _lblModelStatus = null!;
    private Button _btnThemeToggle = null!;

    // --- Onglet 1 : Bibliothèque de Voix ---
    private DataGridView _dgvVoices = null!;
    private TextBox _txtVoiceName = null!;
    private TextBox _txtVoiceStyle = null!;
    private TextBox _txtVoiceRefId = null!;
    private TextBox _txtVoiceTestPhrase = null!;
    private Button _btnSaveVoice = null!;
    private Button _btnClearVoice = null!;
    private Button _btnDeleteVoice = null!;
    private Button _btnTestVoice = null!;
    private Label _lblVoiceStatus = null!;
    private string? _editingVoiceId;

    // --- Onglet 2 : Narration ---
    private ComboBox _cmbNarrationVoice = null!;
    private TextBox _txtNarrationRefId = null!;
    private TextBox _txtNarrationText = null!;
    private Label _lblNarrationCharCount = null!;
    private ComboBox _cmbNarrationFormat = null!;
    private CheckBox _chkNarrationSplitLong = null!;
    private CheckBox _chkNarrationNormalize = null!;
    private Label _lblNarrationBgm = null!;
    private NumericUpDown _numNarrationBgmVol = null!;
    private Button _btnNarrationGenerate = null!;
    private Button _btnNarrationCancel = null!;
    private Button _btnNarrationPlay = null!;
    private Button _btnNarrationPause = null!;
    private Button _btnNarrationStop = null!;
    private Button _btnNarrationToLab = null!;
    private Button _btnNarrationExport = null!;
    private Label _lblNarrationStatus = null!;
    private ListBox _lstHistory = null!;
    private bool _suppressNarrationComboSync;

    // --- Onglet 3 : Studio Discussion ---
    private TextBox _txtRawScript = null!;
    private Button _btnParseScript = null!;
    private DataGridView _dgvDialogue = null!;
    private DataGridViewComboBoxColumn _colSpeaker = null!;
    private ComboBox _cmbDialogueFormat = null!;
    private CheckBox _chkDialogueNormalize = null!;
    private Label _lblDialogueBgm = null!;
    private NumericUpDown _numDialogueBgmVol = null!;
    private Button _btnDialogueGenerate = null!;
    private Button _btnDialogueCancel = null!;
    private ProgressBar _pbDialogue = null!;
    private Label _lblDialogueStatus = null!;
    private Button _btnDialoguePlay = null!;
    private Button _btnDialoguePause = null!;
    private Button _btnDialogueStop = null!;
    private Button _btnDialogueToLab = null!;
    private Button _btnDialogueExport = null!;

    // --- Onglet 4 : Doublage Vidéo ---
    private VideoPreviewControl _videoPreview = null!;
    private Label _lblDubVideoPath = null!;
    private Label _lblVideoTime = null!;
    private Button _btnCaptureTimecode = null!;
    private Button _btnPreviewDubSync = null!;
    private DataGridView _dgvDubCues = null!;
    private DataGridViewComboBoxColumn _colDubSpeaker = null!;
    private NumericUpDown _numDubOrigVol = null!;
    private NumericUpDown _numDubVoiceVol = null!;
    private ComboBox _cmbDubFormat = null!;
    private Button _btnDubGenerate = null!;
    private Button _btnDubCancel = null!;
    private ProgressBar _pbDub = null!;
    private Label _lblDubStatus = null!;
    private Button _btnDubPlay = null!;
    private Button _btnDubPause = null!;
    private Button _btnDubStop = null!;
    private Button _btnDubToLab = null!;
    private Button _btnDubExportAudio = null!;
    private Button _btnDubExportVideo = null!;

    // --- Onglet 5 : Lab Audio & Effets DSP ---
    private WaveformPanel _waveformPanel = null!;
    private Label _lblLabSource = null!;
    private TrackBar _trkLabSpeed = null!;
    private Label _lblLabSpeedVal = null!;
    private TrackBar _trkLabBass = null!;
    private Label _lblLabBassVal = null!;
    private TrackBar _trkLabMid = null!;
    private Label _lblLabMidVal = null!;
    private TrackBar _trkLabTreble = null!;
    private Label _lblLabTrebleVal = null!;
    private TrackBar _trkLabReverb = null!;
    private Label _lblLabReverbVal = null!;
    private CheckBox _chkLabCompressor = null!;
    private CheckBox _chkLabNormalize = null!;
    private CheckBox _chkLabTrimSilence = null!;
    private Label _lblLabBgm = null!;
    private NumericUpDown _numLabBgmVol = null!;
    private ComboBox _cmbLabFormat = null!;
    private Button _btnLabApply = null!;
    private Button _btnLabPlay = null!;
    private Button _btnLabPause = null!;
    private Button _btnLabStop = null!;
    private Button _btnLabExport = null!;
    private Label _lblLabStatus = null!;

    public MainForm()
    {
        Text = "Fish Audio Studio — Atelier Audio & Doublage (.NET 8)";
        MinimumSize = new Size(1160, 780);
        Size = new Size(1260, 850);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);

        InitializeLayout();
        LoadPersistedState();
        ApplyTheme(darkMode: false);

        _playbackTimer.Tick += OnPlaybackTimerTick;
        _videoTimer.Tick += (_, _) =>
        {
            if (_videoPreview.HasMedia)
            {
                _lblVideoTime.Text = $"{_videoPreview.PositionSeconds:F2} s";
            }
        };
        _player.PlaybackStopped += (_, _) =>
        {
            if (IsDisposed) return;
            BeginInvoke(UpdatePlaybackLabels);
        };
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _activeCts?.Cancel();
        _activeCts?.Dispose();
        _playbackTimer.Stop();
        _playbackTimer.Dispose();
        _videoTimer.Stop();
        _videoTimer.Dispose();
        _player.Dispose();
        _fishAudio.Dispose();
        base.OnFormClosing(e);
    }

    private void InitializeLayout()
    {
        var rootLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(8)
        };
        rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        rootLayout.Controls.Add(BuildConfigPanel(), 0, 0);

        _tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Padding = new Point(12, 6)
        };

        var tabVoices = new TabPage("1. Bibliothèque de Voix") { Padding = new Padding(8) };
        tabVoices.Controls.Add(BuildVoicesTab());

        var tabNarration = new TabPage("2. Narration & Historique") { Padding = new Padding(8) };
        tabNarration.Controls.Add(BuildNarrationTab());

        var tabDialogue = new TabPage("3. Studio Discussion") { Padding = new Padding(8) };
        tabDialogue.Controls.Add(BuildDialogueTab());

        var tabVideo = new TabPage("4. Doublage Vidéo") { Padding = new Padding(8) };
        tabVideo.Controls.Add(BuildVideoDubbingTab());

        var tabLab = new TabPage("5. Lab Audio & Effets DSP") { Padding = new Padding(8) };
        tabLab.Controls.Add(BuildAudioLabTab());

        _tabs.TabPages.AddRange(new[] { tabVoices, tabNarration, tabDialogue, tabVideo, tabLab });

        rootLayout.Controls.Add(_tabs, 0, 1);
        Controls.Add(rootLayout);
    }

    private Control BuildConfigPanel()
    {
        var group = new GroupBox
        {
            Text = "Paramètres API Fish Audio (config.json)",
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(10, 6, 10, 8)
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight
        };

        flow.Controls.Add(CreateMiddleLabel("Clé API :"));

        _txtApiKey = new TextBox
        {
            Width = 240,
            UseSystemPasswordChar = true,
            PlaceholderText = "Collez votre clé API Fish Audio..."
        };
        flow.Controls.Add(_txtApiKey);

        _btnToggleApiKey = new Button { Text = "Afficher", AutoSize = true, Padding = new Padding(4, 1, 4, 1) };
        _btnToggleApiKey.Click += (_, _) =>
        {
            _txtApiKey.UseSystemPasswordChar = !_txtApiKey.UseSystemPasswordChar;
            _btnToggleApiKey.Text = _txtApiKey.UseSystemPasswordChar ? "Afficher" : "Masquer";
        };
        flow.Controls.Add(_btnToggleApiKey);

        flow.Controls.Add(CreateMiddleLabel("   Modèle :"));

        _cmbModel = new ComboBox { Width = 155, DropDownStyle = ComboBoxStyle.DropDown };
        _cmbModel.Items.AddRange(AvailableModels);
        _cmbModel.TextChanged += (_, _) => UpdateModelBadge();
        flow.Controls.Add(_cmbModel);

        _btnSaveConfig = new Button
        {
            Text = "Sauvegarder",
            AutoSize = true,
            BackColor = Color.FromArgb(79, 70, 229),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Padding = new Padding(8, 2, 8, 2)
        };
        _btnSaveConfig.Click += OnSaveConfigClicked;
        flow.Controls.Add(_btnSaveConfig);

        var btnImportVoices = new Button { Text = "⬆ Importer voices.json", AutoSize = true };
        btnImportVoices.Click += OnImportVoicesJsonClicked;
        var btnExportVoices = new Button { Text = "⬇ Exporter voices.json", AutoSize = true };
        btnExportVoices.Click += OnExportVoicesJsonClicked;

        _btnThemeToggle = new Button { Text = "🌙 Sombre", AutoSize = true };
        _btnThemeToggle.Click += (_, _) => ApplyTheme(!_darkMode);

        _lblModelStatus = new Label
        {
            AutoSize = true,
            Margin = new Padding(10, 6, 4, 0),
            Font = new Font(Font, FontStyle.Bold)
        };

        flow.Controls.AddRange(new Control[] { btnImportVoices, btnExportVoices, _btnThemeToggle, _lblModelStatus });
        group.Controls.Add(flow);
        return group;
    }

    private Control BuildVoicesTab()
    {
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterDistance = 660
        };

        _dgvVoices = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false,
            AutoGenerateColumns = false
        };
        _dgvVoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nom", DataPropertyName = nameof(VoiceProfile.Name), FillWeight = 28 });
        _dgvVoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Langue / Style", DataPropertyName = nameof(VoiceProfile.LanguageStyle), FillWeight = 28 });
        _dgvVoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "reference_id", DataPropertyName = nameof(VoiceProfile.ReferenceId), FillWeight = 44 });
        _dgvVoices.SelectionChanged += OnVoiceGridSelectionChanged;
        split.Panel1.Controls.Add(_dgvVoices);

        var formPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 11,
            Padding = new Padding(12, 4, 4, 4)
        };
        for (int i = 0; i < 10; i++) formPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        formPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        formPanel.Controls.Add(new Label { Text = "Nom de la voix :", AutoSize = true, Margin = new Padding(0, 4, 0, 2) }, 0, 0);
        _txtVoiceName = new TextBox { Dock = DockStyle.Top, PlaceholderText = "Ex: Alice, Narrateur FR..." };
        formPanel.Controls.Add(_txtVoiceName, 0, 1);

        formPanel.Controls.Add(new Label { Text = "Langue / Style :", AutoSize = true, Margin = new Padding(0, 8, 0, 2) }, 0, 2);
        _txtVoiceStyle = new TextBox { Dock = DockStyle.Top, PlaceholderText = "Ex: FR - Chaleureux, EN - Posé..." };
        formPanel.Controls.Add(_txtVoiceStyle, 0, 3);

        formPanel.Controls.Add(new Label { Text = "reference_id Fish Audio :", AutoSize = true, Margin = new Padding(0, 8, 0, 2) }, 0, 4);
        _txtVoiceRefId = new TextBox { Dock = DockStyle.Top, PlaceholderText = "Ex: 933563129e564b19a115bedd57b7406a" };
        formPanel.Controls.Add(_txtVoiceRefId, 0, 5);

        var crudFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0, 10, 0, 6) };
        _btnSaveVoice = new Button
        {
            Text = "Ajouter / Mettre à jour",
            AutoSize = true,
            BackColor = Color.FromArgb(5, 150, 105),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        _btnSaveVoice.Click += OnSaveVoiceClicked;

        _btnClearVoice = new Button { Text = "Nouveau / Vider", AutoSize = true };
        _btnClearVoice.Click += (_, _) => ClearVoiceForm();

        _btnDeleteVoice = new Button
        {
            Text = "Supprimer",
            AutoSize = true,
            BackColor = Color.FromArgb(220, 38, 38),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        _btnDeleteVoice.Click += OnDeleteVoiceClicked;

        crudFlow.Controls.AddRange(new Control[] { _btnSaveVoice, _btnClearVoice, _btnDeleteVoice });
        formPanel.Controls.Add(crudFlow, 0, 6);

        formPanel.Controls.Add(new Label { Text = "Phrase de test audio :", AutoSize = true, Margin = new Padding(0, 12, 0, 2) }, 0, 7);
        _txtVoiceTestPhrase = new TextBox
        {
            Dock = DockStyle.Top,
            Multiline = true,
            Height = 72,
            Text = "Bonjour ! [chuckle] Ceci est un test de synthèse vocale avec Fish Audio."
        };
        formPanel.Controls.Add(_txtVoiceTestPhrase, 0, 8);

        var testFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0, 8, 0, 4) };
        _btnTestVoice = new Button
        {
            Text = "▶ Tester la voix",
            AutoSize = true,
            BackColor = Color.FromArgb(79, 70, 229),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Padding = new Padding(8, 3, 8, 3)
        };
        _btnTestVoice.Click += OnTestVoiceClicked;

        var btnStopTest = new Button { Text = "■ Stop", AutoSize = true };
        btnStopTest.Click += (_, _) => StopAudio();

        testFlow.Controls.AddRange(new Control[] { _btnTestVoice, btnStopTest });
        formPanel.Controls.Add(testFlow, 0, 9);

        _lblVoiceStatus = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ForeColor = Color.DimGray,
            Margin = new Padding(0, 6, 0, 0),
            Text = "Sélectionnez une voix ou ajoutez-en une nouvelle (stockage dans voices.json)."
        };
        formPanel.Controls.Add(_lblVoiceStatus, 0, 10);

        split.Panel2.Controls.Add(formPanel);
        return split;
    }

    private Control BuildNarrationTab()
    {
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 470
        };

        // Haut : Éditeur Narration
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var voiceBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 2, 0, 4) };
        voiceBar.Controls.Add(CreateMiddleLabel("Voix :"));

        _cmbNarrationVoice = new ComboBox { Width = 240, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbNarrationVoice.SelectedIndexChanged += OnNarrationVoiceChanged;
        voiceBar.Controls.Add(_cmbNarrationVoice);

        voiceBar.Controls.Add(CreateMiddleLabel("   reference_id :"));
        _txtNarrationRefId = new TextBox { Width = 250, PlaceholderText = "Optionnel (ID personnalisé)" };
        _txtNarrationRefId.TextChanged += (_, _) =>
        {
            if (_suppressNarrationComboSync) return;
            var matchingIndex = FindNarrationVoiceIndexByReferenceId(_txtNarrationRefId.Text);
            _suppressNarrationComboSync = true;
            _cmbNarrationVoice.SelectedIndex = matchingIndex >= 0 ? matchingIndex : 0;
            _suppressNarrationComboSync = false;
        };
        voiceBar.Controls.Add(_txtNarrationRefId);

        _chkNarrationSplitLong = new CheckBox
        {
            Text = "Découper textes longs (> 400 car.)",
            AutoSize = true,
            Checked = true,
            Margin = new Padding(12, 5, 4, 0)
        };
        voiceBar.Controls.Add(_chkNarrationSplitLong);

        _lblNarrationCharCount = new Label
        {
            Text = "0 caractère",
            AutoSize = true,
            ForeColor = Color.DimGray,
            Margin = new Padding(12, 6, 4, 0)
        };
        voiceBar.Controls.Add(_lblNarrationCharCount);
        layout.Controls.Add(voiceBar, 0, 0);

        var emotionGroup = new GroupBox
        {
            Text = "Balises d'émotion Fish Audio (insertion au curseur)",
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(6, 4, 6, 6)
        };
        var emotionFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        foreach (var tag in EmotionTags)
        {
            var btn = new Button { Text = tag, AutoSize = true, FlatStyle = FlatStyle.System, Margin = new Padding(3) };
            var capturedTag = tag;
            btn.Click += (_, _) => InsertTextAtCursor(_txtNarrationText, capturedTag + " ");
            emotionFlow.Controls.Add(btn);
        }
        emotionGroup.Controls.Add(emotionFlow);
        layout.Controls.Add(emotionGroup, 0, 1);

        _txtNarrationText = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            AcceptsReturn = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Segoe UI", 10.5F),
            PlaceholderText = "Saisissez votre texte ici. Exemple : [excited] Bonjour à tous ! [chuckle] Bienvenue dans ce tutoriel."
        };
        _txtNarrationText.TextChanged += (_, _) =>
        {
            var len = _txtNarrationText.Text.Length;
            _lblNarrationCharCount.Text = $"{len} caractère{(len > 1 ? "s" : "")}";
        };
        layout.Controls.Add(_txtNarrationText, 0, 2);

        var fxBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 6, 0, 2) };
        _chkNarrationNormalize = new CheckBox { Text = "Normaliser (-1 dB)", AutoSize = true, Checked = true, Margin = new Padding(3, 5, 10, 0) };
        var btnPickNarBgm = new Button { Text = "🎵 Musique de fond (BGM)...", AutoSize = true };
        btnPickNarBgm.Click += (_, _) => PickBgmFile(path =>
        {
            _narrationBgmPath = path;
            _lblNarrationBgm.Text = path is null ? "Aucune BGM" : Path.GetFileName(path);
        });
        var btnClearNarBgm = new Button { Text = "×", AutoSize = true };
        btnClearNarBgm.Click += (_, _) =>
        {
            _narrationBgmPath = null;
            _lblNarrationBgm.Text = "Aucune BGM";
        };
        _lblNarrationBgm = CreateMiddleLabel("Aucune BGM");
        _numNarrationBgmVol = new NumericUpDown { Minimum = 0, Maximum = 80, Value = 18, Width = 55 };
        fxBar.Controls.AddRange(new Control[]
        {
            _chkNarrationNormalize, btnPickNarBgm, btnClearNarBgm, _lblNarrationBgm,
            CreateMiddleLabel("   Vol BGM (%) :"), _numNarrationBgmVol
        });
        layout.Controls.Add(fxBar, 0, 3);

        var actionBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 6, 0, 4) };
        actionBar.Controls.Add(CreateMiddleLabel("Format :"));

        _cmbNarrationFormat = new ComboBox { Width = 78, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbNarrationFormat.Items.AddRange(new object[] { "wav", "mp3" });
        _cmbNarrationFormat.SelectedIndex = 0;
        actionBar.Controls.Add(_cmbNarrationFormat);

        _btnNarrationGenerate = new Button
        {
            Text = "✨ Générer l'audio",
            AutoSize = true,
            BackColor = Color.FromArgb(79, 70, 229),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Padding = new Padding(10, 3, 10, 3),
            Margin = new Padding(8, 3, 4, 3)
        };
        _btnNarrationGenerate.Click += OnNarrationGenerateClicked;
        actionBar.Controls.Add(_btnNarrationGenerate);

        _btnNarrationCancel = new Button { Text = "Annuler", AutoSize = true, Enabled = false };
        _btnNarrationCancel.Click += (_, _) => _activeCts?.Cancel();
        actionBar.Controls.Add(_btnNarrationCancel);

        actionBar.Controls.Add(CreateMiddleLabel("   |   "));
        _btnNarrationPlay = new Button { Text = "▶ Lecture", AutoSize = true, Enabled = false };
        _btnNarrationPlay.Click += (_, _) => PlayBuffer("narration", _narrationAudioBytes, _narrationAudioFormat);

        _btnNarrationPause = new Button { Text = "⏸ Pause", AutoSize = true, Enabled = false };
        _btnNarrationPause.Click += (_, _) => TogglePause("narration");

        _btnNarrationStop = new Button { Text = "■ Stop", AutoSize = true, Enabled = false };
        _btnNarrationStop.Click += (_, _) => StopAudio();

        _btnNarrationToLab = new Button { Text = "🎛️ Lab Audio", AutoSize = true, Enabled = false, Margin = new Padding(8, 3, 3, 3) };
        _btnNarrationToLab.Click += (_, _) => SendBytesToLab(_narrationAudioBytes, _narrationAudioFormat, "Narration générée", true);

        _btnNarrationExport = new Button { Text = "💾 Exporter...", AutoSize = true, Enabled = false, Margin = new Padding(6, 3, 3, 3) };
        _btnNarrationExport.Click += (_, _) => ExportAudio(_narrationAudioBytes, _narrationAudioFormat, "narration");

        actionBar.Controls.AddRange(new Control[] { _btnNarrationPlay, _btnNarrationPause, _btnNarrationStop, _btnNarrationToLab, _btnNarrationExport });
        layout.Controls.Add(actionBar, 0, 4);

        _lblNarrationStatus = new Label { Dock = DockStyle.Top, AutoSize = true, ForeColor = Color.DimGray, Text = "Prêt." };
        layout.Controls.Add(_lblNarrationStatus, 0, 5);
        split.Panel1.Controls.Add(layout);

        // Bas : Historique de session
        var histGroup = new GroupBox { Text = "Historique des prises (session)", Dock = DockStyle.Fill, Padding = new Padding(8) };
        var histLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        histLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        histLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _lstHistory = new ListBox { Dock = DockStyle.Fill, DataSource = _sessionHistory };
        histLayout.Controls.Add(_lstHistory, 0, 0);

        var histBtns = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Padding = new Padding(6, 0, 0, 0) };
        var btnHistPlay = new Button { Text = "▶ Rejouer", Width = 125 };
        btnHistPlay.Click += (_, _) =>
        {
            if (_lstHistory.SelectedItem is SessionTake take) PlayBuffer("history", take.AudioBytes, take.Format);
        };
        var btnHistLab = new Button { Text = "🎛️ Envoyer au Lab", Width = 125 };
        btnHistLab.Click += (_, _) =>
        {
            if (_lstHistory.SelectedItem is SessionTake take) SendBytesToLab(take.AudioBytes, take.Format, take.Label, true);
        };
        var btnHistExport = new Button { Text = "💾 Exporter...", Width = 125 };
        btnHistExport.Click += (_, _) =>
        {
            if (_lstHistory.SelectedItem is SessionTake take) ExportAudio(take.AudioBytes, take.Format, "prise");
        };
        var btnHistClear = new Button { Text = "Vider historique", Width = 125 };
        btnHistClear.Click += (_, _) => _sessionHistory.Clear();

        histBtns.Controls.AddRange(new Control[] { btnHistPlay, btnHistLab, btnHistExport, btnHistClear });
        histLayout.Controls.Add(histBtns, 1, 0);
        histGroup.Controls.Add(histLayout);
        split.Panel2.Controls.Add(histGroup);

        return split;
    }

    private Control BuildDialogueTab()
    {
        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5
        };
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var importGroup = new GroupBox
        {
            Text = "Import rapide de script brut (format : NomVoix: Texte) ou fichier script .json",
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(8, 4, 8, 6)
        };
        var importTable = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, AutoSize = true };
        importTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        importTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        importTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _txtRawScript = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            Height = 76,
            ScrollBars = ScrollBars.Vertical,
            PlaceholderText = "Alice: [excited] Salut Bob ! Tu as testé Fish Audio ?\r\nBob: [chuckle] Oui, le modèle gratuit s2.1-pro-free est bluffant !"
        };
        importTable.Controls.Add(_txtRawScript, 0, 0);

        var parsePanel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Margin = new Padding(8, 0, 4, 0) };
        _btnParseScript = new Button { Text = "Convertir en lignes", Width = 135, Height = 36 };
        _btnParseScript.Click += OnParseRawScriptClicked;
        var btnSampleScript = new Button { Text = "✨ Charger exemple", Width = 135, Height = 34 };
        btnSampleScript.Click += OnLoadSampleScriptClicked;
        parsePanel.Controls.AddRange(new Control[] { _btnParseScript, btnSampleScript });
        importTable.Controls.Add(parsePanel, 1, 0);

        var scriptJsonPanel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Margin = new Padding(4, 0, 0, 0) };
        var btnSaveScript = new Button { Text = "💾 Sauver script", Width = 125, Height = 36 };
        btnSaveScript.Click += OnSaveDialogueScriptClicked;
        var btnLoadScript = new Button { Text = "📂 Charger script", Width = 125, Height = 34 };
        btnLoadScript.Click += OnLoadDialogueScriptClicked;
        scriptJsonPanel.Controls.AddRange(new Control[] { btnSaveScript, btnLoadScript });
        importTable.Controls.Add(scriptJsonPanel, 2, 0);

        importGroup.Controls.Add(importTable);
        mainLayout.Controls.Add(importGroup, 0, 0);

        var gridContainer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        gridContainer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        gridContainer.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var rowToolbar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        var btnAddRow = new Button { Text = "+ Ajouter réplique", AutoSize = true };
        btnAddRow.Click += (_, _) => _dialogueRows.Add(CreateDefaultDialogueRow());

        var btnRemoveRow = new Button { Text = "- Supprimer ligne", AutoSize = true };
        btnRemoveRow.Click += OnRemoveDialogueRowClicked;

        var btnMoveUp = new Button { Text = "↑ Monter", AutoSize = true };
        btnMoveUp.Click += (_, _) => MoveDialogueRow(-1);

        var btnMoveDown = new Button { Text = "↓ Descendre", AutoSize = true };
        btnMoveDown.Click += (_, _) => MoveDialogueRow(1);

        var btnClearRows = new Button { Text = "Tout effacer", AutoSize = true };
        btnClearRows.Click += (_, _) => _dialogueRows.Clear();

        rowToolbar.Controls.AddRange(new Control[] { btnAddRow, btnRemoveRow, btnMoveUp, btnMoveDown, btnClearRows });
        rowToolbar.Controls.Add(CreateMiddleLabel("   Émotion rapide :"));
        foreach (var tag in new[] { "[excited]", "[chuckle]", "[whisper]", "[sad]", "[angry]" })
        {
            var tagBtn = new Button { Text = tag, AutoSize = true, Margin = new Padding(2) };
            var captured = tag;
            tagBtn.Click += (_, _) => AppendEmotionToSelectedDialogueRow(captured);
            rowToolbar.Controls.Add(tagBtn);
        }

        gridContainer.Controls.Add(rowToolbar, 0, 0);

        _dgvDialogue = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            AutoGenerateColumns = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            DataSource = _dialogueRows
        };
        _dgvDialogue.DataError += (_, e) => { e.ThrowException = false; };

        _colSpeaker = new DataGridViewComboBoxColumn
        {
            HeaderText = "Interlocuteur (Voix)",
            DataPropertyName = nameof(DialogueRowViewModel.VoiceId),
            DisplayMember = nameof(VoiceProfile.Name),
            ValueMember = nameof(VoiceProfile.Id),
            FillWeight = 24,
            FlatStyle = FlatStyle.Flat
        };

        var colText = new DataGridViewTextBoxColumn { HeaderText = "Texte de la réplique (avec balises [émotion])", DataPropertyName = nameof(DialogueRowViewModel.Text), FillWeight = 62 };
        var colSilence = new DataGridViewTextBoxColumn { HeaderText = "Silence après (ms)", DataPropertyName = nameof(DialogueRowViewModel.SilenceAfterMs), FillWeight = 14 };

        _dgvDialogue.Columns.AddRange(_colSpeaker, colText, colSilence);
        gridContainer.Controls.Add(_dgvDialogue, 0, 1);
        mainLayout.Controls.Add(gridContainer, 0, 1);

        var fxBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 4, 0, 2) };
        _chkDialogueNormalize = new CheckBox { Text = "Normaliser (-1 dB)", AutoSize = true, Checked = true, Margin = new Padding(3, 5, 10, 0) };
        var btnPickDlgBgm = new Button { Text = "🎵 Musique de fond (BGM)...", AutoSize = true };
        btnPickDlgBgm.Click += (_, _) => PickBgmFile(path =>
        {
            _dialogueBgmPath = path;
            _lblDialogueBgm.Text = path is null ? "Aucune BGM" : Path.GetFileName(path);
        });
        var btnClearDlgBgm = new Button { Text = "×", AutoSize = true };
        btnClearDlgBgm.Click += (_, _) =>
        {
            _dialogueBgmPath = null;
            _lblDialogueBgm.Text = "Aucune BGM";
        };
        _lblDialogueBgm = CreateMiddleLabel("Aucune BGM");
        _numDialogueBgmVol = new NumericUpDown { Minimum = 0, Maximum = 80, Value = 18, Width = 55 };
        fxBar.Controls.AddRange(new Control[]
        {
            _chkDialogueNormalize, btnPickDlgBgm, btnClearDlgBgm, _lblDialogueBgm,
            CreateMiddleLabel("   Vol BGM (%) :"), _numDialogueBgmVol
        });
        mainLayout.Controls.Add(fxBar, 0, 2);

        var bottomBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 4, 0, 2) };
        bottomBar.Controls.Add(CreateMiddleLabel("Format final :"));

        _cmbDialogueFormat = new ComboBox { Width = 78, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbDialogueFormat.Items.AddRange(new object[] { "wav", "mp3" });
        _cmbDialogueFormat.SelectedIndex = 0;
        bottomBar.Controls.Add(_cmbDialogueFormat);

        _btnDialogueGenerate = new Button
        {
            Text = "🎙️ Générer la discussion",
            AutoSize = true,
            BackColor = Color.FromArgb(79, 70, 229),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Padding = new Padding(10, 3, 10, 3),
            Margin = new Padding(8, 3, 4, 3)
        };
        _btnDialogueGenerate.Click += OnDialogueGenerateClicked;
        bottomBar.Controls.Add(_btnDialogueGenerate);

        _btnDialogueCancel = new Button { Text = "Annuler", AutoSize = true, Enabled = false };
        _btnDialogueCancel.Click += (_, _) => _activeCts?.Cancel();
        bottomBar.Controls.Add(_btnDialogueCancel);

        bottomBar.Controls.Add(CreateMiddleLabel("   |   "));

        _btnDialoguePlay = new Button { Text = "▶ Lecture", AutoSize = true, Enabled = false };
        _btnDialoguePlay.Click += (_, _) => PlayBuffer("dialogue", _dialogueAudioBytes, _dialogueAudioFormat);

        _btnDialoguePause = new Button { Text = "⏸ Pause", AutoSize = true, Enabled = false };
        _btnDialoguePause.Click += (_, _) => TogglePause("dialogue");

        _btnDialogueStop = new Button { Text = "■ Stop", AutoSize = true, Enabled = false };
        _btnDialogueStop.Click += (_, _) => StopAudio();

        _btnDialogueToLab = new Button { Text = "🎛️ Lab Audio", AutoSize = true, Enabled = false, Margin = new Padding(8, 3, 3, 3) };
        _btnDialogueToLab.Click += (_, _) => SendBytesToLab(_dialogueAudioBytes, _dialogueAudioFormat, "Discussion multi-voix", true);

        _btnDialogueExport = new Button { Text = "💾 Exporter...", AutoSize = true, Enabled = false, Margin = new Padding(6, 3, 3, 3) };
        _btnDialogueExport.Click += (_, _) => ExportAudio(_dialogueAudioBytes, _dialogueAudioFormat, "discussion");

        bottomBar.Controls.AddRange(new Control[] { _btnDialoguePlay, _btnDialoguePause, _btnDialogueStop, _btnDialogueToLab, _btnDialogueExport });
        mainLayout.Controls.Add(bottomBar, 0, 3);

        var progressLayout = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, RowCount = 1, AutoSize = true };
        progressLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
        progressLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        _pbDialogue = new ProgressBar { Dock = DockStyle.Fill, Height = 20, Minimum = 0, Maximum = 100 };
        _lblDialogueStatus = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(8, 0, 0, 0),
            ForeColor = Color.DimGray,
            Text = "Ajoutez des répliques ou importez un script brut, puis cliquez sur Générer la discussion."
        };
        progressLayout.Controls.Add(_pbDialogue, 0, 0);
        progressLayout.Controls.Add(_lblDialogueStatus, 1, 0);
        mainLayout.Controls.Add(progressLayout, 0, 4);

        return mainLayout;
    }

    private Control BuildVideoDubbingTab()
    {
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterDistance = 540
        };

        // Gauche : Aperçu vidéo + contrôles + volumes
        var leftLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var topVideoBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        var btnPickVideo = new Button
        {
            Text = "🎬 Choisir une vidéo...",
            AutoSize = true,
            BackColor = Color.FromArgb(79, 70, 229),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        btnPickVideo.Click += OnPickDubVideoClicked;
        _lblDubVideoPath = CreateMiddleLabel("Aucune vidéo chargée.");
        topVideoBar.Controls.AddRange(new Control[] { btnPickVideo, _lblDubVideoPath });
        leftLayout.Controls.Add(topVideoBar, 0, 0);

        _videoPreview = new VideoPreviewControl { Dock = DockStyle.Fill };
        _videoPreview.MediaEnded += (_, _) =>
        {
            if (IsDisposed) return;
            BeginInvoke(() =>
            {
                _videoPreview.IsMuted = false;
                _videoTimer.Stop();
            });
        };
        leftLayout.Controls.Add(_videoPreview, 0, 1);

        var vidCtrlBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 6, 0, 2) };
        var btnVidPlay = new Button { Text = "▶ Lire vidéo", AutoSize = true };
        btnVidPlay.Click += (_, _) =>
        {
            if (!_videoPreview.HasMedia) return;
            _videoPreview.IsMuted = false;
            _videoPreview.Play();
            _videoTimer.Start();
        };
        var btnVidPause = new Button { Text = "⏸ Pause", AutoSize = true };
        btnVidPause.Click += (_, _) => _videoPreview.Pause();
        var btnVidStop = new Button { Text = "■ Stop", AutoSize = true };
        btnVidStop.Click += (_, _) =>
        {
            StopAudio();
            _videoPreview.Stop();
            _videoPreview.IsMuted = false;
            _videoTimer.Stop();
            _lblVideoTime.Text = "0.00 s";
        };
        _lblVideoTime = CreateMiddleLabel("0.00 s");
        _btnCaptureTimecode = new Button
        {
            Text = "⏱️ Capturer timecode",
            AutoSize = true,
            Enabled = false,
            BackColor = Color.FromArgb(234, 88, 12),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        _btnCaptureTimecode.Click += (_, _) =>
        {
            _dubCueRows.Add(new DubCueRowViewModel
            {
                StartSeconds = Math.Round(_videoPreview.PositionSeconds, 2),
                VoiceId = _voices.FirstOrDefault()?.Id ?? string.Empty,
                Text = string.Empty
            });
        };
        _btnPreviewDubSync = new Button { Text = "▶ Sync Vidéo + Doublage", AutoSize = true, Enabled = false };
        _btnPreviewDubSync.Click += (_, _) => PreviewVideoWithDubbing();

        vidCtrlBar.Controls.AddRange(new Control[]
        {
            btnVidPlay, btnVidPause, btnVidStop, _lblVideoTime, _btnCaptureTimecode, _btnPreviewDubSync
        });
        leftLayout.Controls.Add(vidCtrlBar, 0, 2);

        var volBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 4, 0, 2) };
        _numDubOrigVol = new NumericUpDown { Minimum = 0, Maximum = 100, Value = 0, Width = 55 };
        _numDubVoiceVol = new NumericUpDown { Minimum = 10, Maximum = 150, Value = 100, Width = 58 };
        volBar.Controls.AddRange(new Control[]
        {
            CreateMiddleLabel("Audio original vidéo (%) :"), _numDubOrigVol,
            CreateMiddleLabel("   Volume doublage (%) :"), _numDubVoiceVol
        });
        leftLayout.Controls.Add(volBar, 0, 3);
        split.Panel1.Controls.Add(leftLayout);

        // Droite : Timeline + génération + exports
        var rightLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8, 0, 0, 0) };
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var cueToolbar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        var btnAddCue = new Button { Text = "+ Réplique", AutoSize = true };
        btnAddCue.Click += (_, _) =>
        {
            var nextStart = _dubCueRows.Count == 0 ? 0.0 : _dubCueRows[^1].StartSeconds + 3.0;
            _dubCueRows.Add(new DubCueRowViewModel
            {
                StartSeconds = nextStart,
                VoiceId = _voices.FirstOrDefault()?.Id ?? string.Empty,
                Text = string.Empty
            });
        };
        var btnRemoveCue = new Button { Text = "- Supprimer", AutoSize = true };
        btnRemoveCue.Click += (_, _) =>
        {
            if (_dgvDubCues.CurrentRow is null) return;
            var idx = _dgvDubCues.CurrentRow.Index;
            if (idx >= 0 && idx < _dubCueRows.Count) _dubCueRows.RemoveAt(idx);
        };
        var btnClearCues = new Button { Text = "Tout effacer", AutoSize = true };
        btnClearCues.Click += (_, _) => _dubCueRows.Clear();
        cueToolbar.Controls.AddRange(new Control[] { btnAddCue, btnRemoveCue, btnClearCues });
        rightLayout.Controls.Add(cueToolbar, 0, 0);

        _dgvDubCues = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            AutoGenerateColumns = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            DataSource = _dubCueRows
        };
        _dgvDubCues.DataError += (_, e) => { e.ThrowException = false; };

        var colStart = new DataGridViewTextBoxColumn { HeaderText = "Début (s)", DataPropertyName = nameof(DubCueRowViewModel.StartSeconds), FillWeight = 16 };
        _colDubSpeaker = new DataGridViewComboBoxColumn
        {
            HeaderText = "Voix",
            DataPropertyName = nameof(DubCueRowViewModel.VoiceId),
            DisplayMember = nameof(VoiceProfile.Name),
            ValueMember = nameof(VoiceProfile.Id),
            FillWeight = 26,
            FlatStyle = FlatStyle.Flat
        };
        var colDubText = new DataGridViewTextBoxColumn { HeaderText = "Texte doublé", DataPropertyName = nameof(DubCueRowViewModel.Text), FillWeight = 58 };
        _dgvDubCues.Columns.AddRange(colStart, _colDubSpeaker, colDubText);
        rightLayout.Controls.Add(_dgvDubCues, 0, 1);

        var dubActionBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 6, 0, 2) };
        _cmbDubFormat = new ComboBox { Width = 72, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbDubFormat.Items.AddRange(new object[] { "wav", "mp3" });
        _cmbDubFormat.SelectedIndex = 0;

        _btnDubGenerate = new Button
        {
            Text = "Générer doublage",
            AutoSize = true,
            BackColor = Color.FromArgb(79, 70, 229),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        _btnDubGenerate.Click += OnDubGenerateClicked;

        _btnDubCancel = new Button { Text = "Annuler", AutoSize = true, Enabled = false };
        _btnDubCancel.Click += (_, _) => _activeCts?.Cancel();

        _btnDubPlay = new Button { Text = "▶", AutoSize = true, Enabled = false };
        _btnDubPlay.Click += (_, _) => PlayBuffer("dubbing", _dubAudioBytes, _dubAudioFormat);

        _btnDubPause = new Button { Text = "⏸", AutoSize = true, Enabled = false };
        _btnDubPause.Click += (_, _) => TogglePause("dubbing");

        _btnDubStop = new Button { Text = "■", AutoSize = true, Enabled = false };
        _btnDubStop.Click += (_, _) => StopAudio();

        _btnDubToLab = new Button { Text = "🎛️ Lab", AutoSize = true, Enabled = false };
        _btnDubToLab.Click += (_, _) => SendBytesToLab(_dubAudioBytes, _dubAudioFormat, "Doublage vidéo", true);

        _btnDubExportAudio = new Button { Text = "💾 Audio", AutoSize = true, Enabled = false };
        _btnDubExportAudio.Click += (_, _) => ExportAudio(_dubAudioBytes, _dubAudioFormat, "doublage");

        _btnDubExportVideo = new Button
        {
            Text = "🎬 MP4 (FFmpeg)",
            AutoSize = true,
            Enabled = false,
            BackColor = Color.FromArgb(5, 150, 105),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        _btnDubExportVideo.Click += OnExportDubbedVideoClicked;

        dubActionBar.Controls.AddRange(new Control[]
        {
            _cmbDubFormat, _btnDubGenerate, _btnDubCancel,
            _btnDubPlay, _btnDubPause, _btnDubStop, _btnDubToLab, _btnDubExportAudio, _btnDubExportVideo
        });
        rightLayout.Controls.Add(dubActionBar, 0, 2);

        var dubProgLayout = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 1, RowCount = 2, AutoSize = true };
        _pbDub = new ProgressBar { Dock = DockStyle.Top, Height = 16, Minimum = 0, Maximum = 100 };
        _lblDubStatus = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ForeColor = Color.DimGray,
            Padding = new Padding(0, 4, 0, 0),
            Text = "Chargez une vidéo, capturez vos timecodes et lancez la génération."
        };
        dubProgLayout.Controls.Add(_pbDub, 0, 0);
        dubProgLayout.Controls.Add(_lblDubStatus, 0, 1);
        rightLayout.Controls.Add(dubProgLayout, 0, 3);

        split.Panel2.Controls.Add(rightLayout);
        return split;
    }

    private Control BuildAudioLabTab()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 145));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // 1. Source audio
        var sourceBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        var btnImportLab = new Button
        {
            Text = "📂 Importer un fichier audio...",
            AutoSize = true,
            BackColor = Color.FromArgb(79, 70, 229),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        btnImportLab.Click += OnLabImportFileClicked;

        var btnFromNarration = new Button { Text = "Charger Narration", AutoSize = true };
        btnFromNarration.Click += (_, _) => SendBytesToLab(_narrationAudioBytes, _narrationAudioFormat, "Narration générée", false);

        var btnFromDialogue = new Button { Text = "Charger Discussion", AutoSize = true };
        btnFromDialogue.Click += (_, _) => SendBytesToLab(_dialogueAudioBytes, _dialogueAudioFormat, "Discussion multi-voix", false);

        var btnFromDub = new Button { Text = "Charger Doublage", AutoSize = true };
        btnFromDub.Click += (_, _) => SendBytesToLab(_dubAudioBytes, _dubAudioFormat, "Doublage vidéo", false);

        _lblLabSource = CreateMiddleLabel("Aucune piste chargée.");
        sourceBar.Controls.AddRange(new Control[] { btnImportLab, btnFromNarration, btnFromDialogue, btnFromDub, _lblLabSource });
        layout.Controls.Add(sourceBar, 0, 0);

        // 2. Waveform
        _waveformPanel = new WaveformPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4) };
        layout.Controls.Add(_waveformPanel, 0, 1);

        // 3. Préréglages DSP
        var presetBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 4, 0, 4) };
        presetBar.Controls.Add(CreateMiddleLabel("✨ Préréglages DSP :"));
        foreach (var (key, label) in new[]
        {
            ("flat", "Neutre"),
            ("podcast", "Podcast Clair"),
            ("warm", "Voix Chaude"),
            ("radio", "Radio / Talkie"),
            ("cinema", "Cinéma / Hall")
        })
        {
            var btn = new Button { Text = label, AutoSize = true };
            var captured = key;
            btn.Click += (_, _) => ApplyLabPreset(captured);
            presetBar.Controls.Add(btn);
        }
        layout.Controls.Add(presetBar, 0, 2);

        // 4. Contrôles DSP (EQ / Vitesse / Réverb / BGM)
        var dspColumns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        dspColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        dspColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

        var grpEq = new GroupBox { Text = "Vitesse & Égaliseur 3 bandes", Dock = DockStyle.Fill, Padding = new Padding(10) };
        var eqTable = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 4 };
        eqTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        eqTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        eqTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 65));

        (_trkLabSpeed, _lblLabSpeedVal) = AddTrackRow(eqTable, 0, "Vitesse / Tempo", 60, 160, 100, v => $"{v / 100.0:F2}x");
        (_trkLabBass, _lblLabBassVal) = AddTrackRow(eqTable, 1, "Graves (120 Hz)", -12, 12, 0, v => $"{v} dB");
        (_trkLabMid, _lblLabMidVal) = AddTrackRow(eqTable, 2, "Médiums (1.2 kHz)", -12, 12, 0, v => $"{v} dB");
        (_trkLabTreble, _lblLabTrebleVal) = AddTrackRow(eqTable, 3, "Aigus (6 kHz)", -12, 12, 0, v => $"{v} dB");
        grpEq.Controls.Add(eqTable);
        dspColumns.Controls.Add(grpEq, 0, 0);

        var grpSpace = new GroupBox { Text = "Espace, Dynamique & Musique de fond (BGM)", Dock = DockStyle.Fill, Padding = new Padding(10) };
        var spaceLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        spaceLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        spaceLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        spaceLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        spaceLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var revTable = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 3, RowCount = 1, AutoSize = true };
        revTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        revTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        revTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 65));
        (_trkLabReverb, _lblLabReverbVal) = AddTrackRow(revTable, 0, "Réverbération", 0, 60, 0, v => $"{v}%");
        spaceLayout.Controls.Add(revTable, 0, 0);

        var chkFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 4, 0, 4) };
        _chkLabCompressor = new CheckBox { Text = "Compresseur broadcast", AutoSize = true, Checked = true };
        _chkLabNormalize = new CheckBox { Text = "Normaliser (-1 dB)", AutoSize = true, Checked = true };
        _chkLabTrimSilence = new CheckBox { Text = "Couper silences début/fin", AutoSize = true };
        chkFlow.Controls.AddRange(new Control[] { _chkLabCompressor, _chkLabNormalize, _chkLabTrimSilence });
        spaceLayout.Controls.Add(chkFlow, 0, 1);

        var bgmFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 6, 0, 2) };
        var btnPickLabBgm = new Button { Text = "🎵 Choisir BGM...", AutoSize = true };
        btnPickLabBgm.Click += (_, _) => PickBgmFile(path =>
        {
            _labBgmPath = path;
            _lblLabBgm.Text = path is null ? "Aucune BGM" : Path.GetFileName(path);
        });
        var btnClearLabBgm = new Button { Text = "×", AutoSize = true };
        btnClearLabBgm.Click += (_, _) =>
        {
            _labBgmPath = null;
            _lblLabBgm.Text = "Aucune BGM";
        };
        _lblLabBgm = CreateMiddleLabel("Aucune BGM");
        _numLabBgmVol = new NumericUpDown { Minimum = 0, Maximum = 80, Value = 18, Width = 55 };
        bgmFlow.Controls.AddRange(new Control[] { btnPickLabBgm, btnClearLabBgm, _lblLabBgm, CreateMiddleLabel("   Vol (%) :"), _numLabBgmVol });
        spaceLayout.Controls.Add(bgmFlow, 0, 2);

        grpSpace.Controls.Add(spaceLayout);
        dspColumns.Controls.Add(grpSpace, 1, 0);
        layout.Controls.Add(dspColumns, 0, 3);

        // 5. Actions Mastering & Lecteur
        var labBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 6, 0, 2) };
        labBar.Controls.Add(CreateMiddleLabel("Format :"));
        _cmbLabFormat = new ComboBox { Width = 78, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbLabFormat.Items.AddRange(new object[] { "wav", "mp3" });
        _cmbLabFormat.SelectedIndex = 0;
        labBar.Controls.Add(_cmbLabFormat);

        _btnLabApply = new Button
        {
            Text = "🎛️ Appliquer le mastering",
            AutoSize = true,
            Enabled = false,
            BackColor = Color.FromArgb(79, 70, 229),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Padding = new Padding(10, 3, 10, 3)
        };
        _btnLabApply.Click += OnApplyLabMasteringClicked;

        var btnResetLab = new Button { Text = "Réinitialiser", AutoSize = true };
        btnResetLab.Click += (_, _) => ApplyLabPreset("flat");

        _btnLabPlay = new Button { Text = "▶ Lecture", AutoSize = true, Enabled = false };
        _btnLabPlay.Click += (_, _) => PlayBuffer("lab", _labMasterBytes, _labMasterFormat);

        _btnLabPause = new Button { Text = "⏸ Pause", AutoSize = true, Enabled = false };
        _btnLabPause.Click += (_, _) => TogglePause("lab");

        _btnLabStop = new Button { Text = "■ Stop", AutoSize = true, Enabled = false };
        _btnLabStop.Click += (_, _) => StopAudio();

        _btnLabExport = new Button { Text = "💾 Exporter Master...", AutoSize = true, Enabled = false };
        _btnLabExport.Click += (_, _) => ExportAudio(_labMasterBytes, _labMasterFormat, "master");

        labBar.Controls.AddRange(new Control[]
        {
            _btnLabApply, btnResetLab, _btnLabPlay, _btnLabPause, _btnLabStop, _btnLabExport
        });
        layout.Controls.Add(labBar, 0, 4);

        _lblLabStatus = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ForeColor = Color.DimGray,
            Text = "Importez un fichier audio ou chargez une piste générée."
        };
        layout.Controls.Add(_lblLabStatus, 0, 5);

        return layout;
    }

    private (TrackBar Track, Label ValueLabel) AddTrackRow(
        TableLayoutPanel table,
        int row,
        string caption,
        int min,
        int max,
        int initial,
        Func<int, string> format)
    {
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var lblName = CreateMiddleLabel(caption);
        var trk = new TrackBar { Dock = DockStyle.Fill, Minimum = min, Maximum = max, Value = initial, TickStyle = TickStyle.None, AutoSize = false, Height = 28 };
        var lblVal = CreateMiddleLabel(format(initial));
        trk.ValueChanged += (_, _) => lblVal.Text = format(trk.Value);

        table.Controls.Add(lblName, 0, row);
        table.Controls.Add(trk, 1, row);
        table.Controls.Add(lblVal, 2, row);
        return (trk, lblVal);
    }

    // --- Thème Clair / Sombre ---

    private void ApplyTheme(bool darkMode)
    {
        _darkMode = darkMode;
        _btnThemeToggle.Text = darkMode ? "☀️ Clair" : "🌙 Sombre";

        var bg = darkMode ? Color.FromArgb(14, 19, 32) : Color.FromArgb(246, 245, 240);
        var surface = darkMode ? Color.FromArgb(22, 29, 47) : Color.White;
        var inputBg = darkMode ? Color.FromArgb(16, 23, 38) : Color.FromArgb(252, 252, 250);
        var fg = darkMode ? Color.FromArgb(241, 245, 249) : Color.FromArgb(28, 25, 23);

        BackColor = bg;
        ForeColor = fg;
        ApplyThemeRecursive(this, bg, surface, inputBg, fg);
        _waveformPanel?.SetTheme(darkMode);
        UpdateModelBadge();
    }

    private static void ApplyThemeRecursive(Control parent, Color bg, Color surface, Color inputBg, Color fg)
    {
        foreach (Control c in parent.Controls)
        {
            if (c is VideoPreviewControl || c is WaveformPanel) continue;

            if (c is TabPage || c is GroupBox)
            {
                c.BackColor = surface;
                c.ForeColor = fg;
            }
            else if (c is TextBox || c is ComboBox || c is ListBox || c is NumericUpDown)
            {
                c.BackColor = inputBg;
                c.ForeColor = fg;
            }
            else if (c is DataGridView dgv)
            {
                dgv.BackgroundColor = surface;
                dgv.DefaultCellStyle.BackColor = inputBg;
                dgv.DefaultCellStyle.ForeColor = fg;
                dgv.ColumnHeadersDefaultCellStyle.BackColor = bg;
                dgv.ColumnHeadersDefaultCellStyle.ForeColor = fg;
                dgv.EnableHeadersVisualStyles = false;
            }
            else if (c is Button btn && btn.FlatStyle != FlatStyle.Flat)
            {
                btn.BackColor = surface;
                btn.ForeColor = fg;
            }
            else if (c is Label || c is CheckBox)
            {
                c.ForeColor = fg;
            }

            if (c.HasChildren)
            {
                ApplyThemeRecursive(c, bg, surface, inputBg, fg);
            }
        }
    }

    // --- Persistance & Config ---

    private void LoadPersistedState()
    {
        _config = _storage.LoadConfig();
        _txtApiKey.Text = _config.ApiKey;
        _cmbModel.Text = string.IsNullOrWhiteSpace(_config.Model) ? AppConfig.DefaultFreeModel : _config.Model;
        UpdateModelBadge();

        _voices = _storage.LoadVoices();
        RefreshVoiceBindings();
    }

    private void UpdateModelBadge()
    {
        if (_lblModelStatus is null) return;
        var model = GetActiveModel();
        var isFree = string.Equals(model, AppConfig.DefaultFreeModel, StringComparison.OrdinalIgnoreCase);
        _lblModelStatus.Text = isFree ? $"Actif : {model} (Gratuit 0$)" : $"Actif : {model}";
        _lblModelStatus.ForeColor = isFree ? Color.FromArgb(16, 185, 129) : Color.DarkOrange;
    }

    private string GetActiveModel() =>
        string.IsNullOrWhiteSpace(_cmbModel.Text) ? AppConfig.DefaultFreeModel : _cmbModel.Text.Trim();

    private void OnSaveConfigClicked(object? sender, EventArgs e)
    {
        _config.ApiKey = _txtApiKey.Text.Trim();
        _config.Model = GetActiveModel();
        _storage.SaveConfig(_config);
        UpdateModelBadge();
        MessageBox.Show(this, "Configuration sauvegardée dans config.json.", "Paramètres", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void OnImportVoicesJsonClicked(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog { Filter = "Fichier voix JSON (*.json)|*.json" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            var imported = JsonSerializer.Deserialize<List<VoiceProfile>>(
                File.ReadAllText(dialog.FileName),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();

            _voices = imported.Where(v => !string.IsNullOrWhiteSpace(v.Name) && !string.IsNullOrWhiteSpace(v.ReferenceId)).ToList();
            foreach (var v in _voices)
            {
                if (string.IsNullOrWhiteSpace(v.Id)) v.Id = Guid.NewGuid().ToString("N");
            }
            _storage.SaveVoices(_voices);
            RefreshVoiceBindings();
            _lblVoiceStatus.Text = $"{_voices.Count} voix importée(s) depuis {Path.GetFileName(dialog.FileName)}.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Import impossible : {ex.Message}", "Erreur", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnExportVoicesJsonClicked(object? sender, EventArgs e)
    {
        using var dialog = new SaveFileDialog
        {
            Filter = "Fichier voix JSON (*.json)|*.json",
            DefaultExt = "json",
            FileName = "voices.json"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        var json = JsonSerializer.Serialize(_voices, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(dialog.FileName, json);
        _lblVoiceStatus.Text = $"Voix exportées vers {Path.GetFileName(dialog.FileName)}.";
    }

    // --- Bibliothèque de voix (Onglet 1) ---

    private void RefreshVoiceBindings()
    {
        _dgvVoices.DataSource = null;
        _dgvVoices.DataSource = _voices.ToList();

        var selectedRef = _txtNarrationRefId.Text;
        _suppressNarrationComboSync = true;
        var narrationItems = new List<VoiceProfile>
        {
            new() { Id = string.Empty, Name = "(ID personnalisé / Voix par défaut)", ReferenceId = string.Empty }
        };
        narrationItems.AddRange(_voices);
        _cmbNarrationVoice.DataSource = narrationItems;
        _cmbNarrationVoice.DisplayMember = nameof(VoiceProfile.Name);
        _cmbNarrationVoice.ValueMember = nameof(VoiceProfile.Id);

        var idx = FindNarrationVoiceIndexByReferenceId(selectedRef);
        _cmbNarrationVoice.SelectedIndex = idx >= 0 ? idx : 0;
        _suppressNarrationComboSync = false;

        var speakerOptions = new List<VoiceProfile>
        {
            new() { Id = string.Empty, Name = "-- Sélectionner --", ReferenceId = string.Empty }
        };
        speakerOptions.AddRange(_voices);

        var validIds = new HashSet<string>(speakerOptions.Select(v => v.Id));
        foreach (var row in _dialogueRows)
        {
            if (!validIds.Contains(row.VoiceId)) row.VoiceId = string.Empty;
        }
        foreach (var cue in _dubCueRows)
        {
            if (!validIds.Contains(cue.VoiceId)) cue.VoiceId = string.Empty;
        }

        _colSpeaker.DataSource = speakerOptions.ToList();
        _colDubSpeaker.DataSource = speakerOptions.ToList();
    }

    private int FindNarrationVoiceIndexByReferenceId(string referenceId)
    {
        if (string.IsNullOrWhiteSpace(referenceId)) return -1;
        var trimmed = referenceId.Trim();
        for (int i = 0; i < _voices.Count; i++)
        {
            if (string.Equals(_voices[i].ReferenceId, trimmed, StringComparison.OrdinalIgnoreCase)) return i + 1;
        }
        return -1;
    }

    private void OnVoiceGridSelectionChanged(object? sender, EventArgs e)
    {
        if (_dgvVoices.CurrentRow?.DataBoundItem is not VoiceProfile voice) return;
        _editingVoiceId = voice.Id;
        _txtVoiceName.Text = voice.Name;
        _txtVoiceStyle.Text = voice.LanguageStyle;
        _txtVoiceRefId.Text = voice.ReferenceId;
    }

    private void OnSaveVoiceClicked(object? sender, EventArgs e)
    {
        var name = _txtVoiceName.Text.Trim();
        var style = _txtVoiceStyle.Text.Trim();
        var refId = _txtVoiceRefId.Text.Trim();

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(refId))
        {
            MessageBox.Show(this, "Le nom de la voix et le reference_id sont obligatoires.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!string.IsNullOrEmpty(_editingVoiceId))
        {
            var existing = _voices.FirstOrDefault(v => v.Id == _editingVoiceId);
            if (existing is not null)
            {
                existing.Name = name;
                existing.LanguageStyle = style;
                existing.ReferenceId = refId;
            }
        }
        else
        {
            _voices.Add(new VoiceProfile { Name = name, LanguageStyle = style, ReferenceId = refId });
        }

        _storage.SaveVoices(_voices);
        RefreshVoiceBindings();
        ClearVoiceForm();
        _lblVoiceStatus.Text = $"Voix « {name} » enregistrée dans voices.json.";
    }

    private void ClearVoiceForm()
    {
        _editingVoiceId = null;
        _txtVoiceName.Clear();
        _txtVoiceStyle.Clear();
        _txtVoiceRefId.Clear();
        _dgvVoices.ClearSelection();
    }

    private void OnDeleteVoiceClicked(object? sender, EventArgs e)
    {
        if (_dgvVoices.CurrentRow?.DataBoundItem is not VoiceProfile voice) return;
        if (MessageBox.Show(this, $"Supprimer la voix « {voice.Name} » ?", "Confirmation", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        _voices.RemoveAll(v => v.Id == voice.Id);
        _storage.SaveVoices(_voices);
        RefreshVoiceBindings();
        ClearVoiceForm();
        _lblVoiceStatus.Text = $"Voix « {voice.Name} » supprimée.";
    }

    private async void OnTestVoiceClicked(object? sender, EventArgs e)
    {
        var refId = _txtVoiceRefId.Text.Trim();
        if (string.IsNullOrWhiteSpace(refId) && _dgvVoices.CurrentRow?.DataBoundItem is VoiceProfile selected)
            refId = selected.ReferenceId;

        if (string.IsNullOrWhiteSpace(refId))
        {
            MessageBox.Show(this, "Sélectionnez une voix ou saisissez un reference_id pour la tester.", "Test de voix", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var phrase = string.IsNullOrWhiteSpace(_txtVoiceTestPhrase.Text) ? "Bonjour, ceci est un test vocal." : _txtVoiceTestPhrase.Text.Trim();
        _btnTestVoice.Enabled = false;
        _lblVoiceStatus.Text = "Génération de l'aperçu audio en cours...";

        try
        {
            var audioBytes = await _fishAudio.SynthesizeAsync(_txtApiKey.Text, phrase, refId, "wav", GetActiveModel());
            PlayBuffer("test", audioBytes, "wav");
            _lblVoiceStatus.Text = "Lecture de l'aperçu audio.";
        }
        catch (Exception ex)
        {
            _lblVoiceStatus.Text = $"Échec du test : {ex.Message}";
            MessageBox.Show(this, ex.Message, "Erreur Fish Audio", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _btnTestVoice.Enabled = true;
        }
    }

    // --- Narration (Onglet 2) ---

    private void OnNarrationVoiceChanged(object? sender, EventArgs e)
    {
        if (_suppressNarrationComboSync) return;
        if (_cmbNarrationVoice.SelectedItem is VoiceProfile voice && !string.IsNullOrWhiteSpace(voice.ReferenceId))
        {
            _suppressNarrationComboSync = true;
            _txtNarrationRefId.Text = voice.ReferenceId;
            _suppressNarrationComboSync = false;
        }
    }

    private async void OnNarrationGenerateClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_txtNarrationText.Text))
        {
            MessageBox.Show(this, "Veuillez saisir un texte à narrer.", "Narration", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var format = _cmbNarrationFormat.SelectedItem?.ToString() ?? "wav";
        var chunks = _chkNarrationSplitLong.Checked
            ? AudioEffectsService.SplitLongText(_txtNarrationText.Text, 400)
            : new List<string> { _txtNarrationText.Text.Trim() };

        SetBusyState(isBusy: true, "narration");
        _activeCts?.Dispose();
        _activeCts = new CancellationTokenSource();
        var ct = _activeCts.Token;

        try
        {
            byte[] rawAudio;
            string rawFormat;

            if (chunks.Count == 1)
            {
                _lblNarrationStatus.Text = $"Appel à Fish Audio ({GetActiveModel()}, {format})...";
                rawAudio = await _fishAudio.SynthesizeAsync(_txtApiKey.Text, chunks[0], _txtNarrationRefId.Text, format, GetActiveModel(), ct);
                rawFormat = format;
            }
            else
            {
                var segments = new List<AudioSegment>(chunks.Count);
                for (int i = 0; i < chunks.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    _lblNarrationStatus.Text = $"Texte long — synthèse segment {i + 1}/{chunks.Count}...";
                    var segWav = await _fishAudio.SynthesizeAsync(_txtApiKey.Text, chunks[i], _txtNarrationRefId.Text, "wav", GetActiveModel(), ct);
                    segments.Add(new AudioSegment(segWav, "wav", i < chunks.Count - 1 ? 250 : 0));
                }
                _lblNarrationStatus.Text = "Assemblage des segments...";
                rawAudio = await _audioMerger.MergeSegmentsAsync(segments, format, ct);
                rawFormat = format;
            }

            if (_chkNarrationNormalize.Checked || !string.IsNullOrWhiteSpace(_narrationBgmPath))
            {
                _lblNarrationStatus.Text = "Post-traitement (normalisation / mixage BGM)...";
                rawAudio = await _audioEffects.ProcessAudioAsync(
                    rawAudio,
                    rawFormat,
                    _chkNarrationNormalize.Checked,
                    _narrationBgmPath,
                    (float)_numNarrationBgmVol.Value / 100f,
                    format,
                    ct);
                rawFormat = format;
            }

            _narrationAudioBytes = rawAudio;
            _narrationAudioFormat = rawFormat;

            _btnNarrationPlay.Enabled = true;
            _btnNarrationPause.Enabled = true;
            _btnNarrationStop.Enabled = true;
            _btnNarrationToLab.Enabled = true;
            _btnNarrationExport.Enabled = true;

            var snippet = _txtNarrationText.Text.Trim();
            if (snippet.Length > 48) snippet = snippet[..48] + "...";
            AddHistoryTake(snippet, rawFormat, rawAudio);

            PlayBuffer("narration", rawAudio, rawFormat);
        }
        catch (OperationCanceledException)
        {
            _lblNarrationStatus.Text = "Génération annulée.";
        }
        catch (Exception ex)
        {
            _lblNarrationStatus.Text = $"Erreur : {ex.Message}";
            MessageBox.Show(this, ex.Message, "Erreur Fish Audio", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusyState(isBusy: false, "narration");
        }
    }

    private void AddHistoryTake(string label, string format, byte[] bytes)
    {
        _sessionHistory.Insert(0, new SessionTake
        {
            Label = label,
            Format = format,
            AudioBytes = bytes
        });
        while (_sessionHistory.Count > 20)
        {
            _sessionHistory.RemoveAt(_sessionHistory.Count - 1);
        }
    }

    // --- Studio Discussion (Onglet 3) ---

    private DialogueRowViewModel CreateDefaultDialogueRow() => new()
    {
        VoiceId = _voices.FirstOrDefault()?.Id ?? string.Empty,
        Text = string.Empty,
        SilenceAfterMs = 400
    };

    private void OnLoadSampleScriptClicked(object? sender, EventArgs e)
    {
        var a = _voices.ElementAtOrDefault(0)?.Name ?? "Alice";
        var b = _voices.ElementAtOrDefault(1)?.Name ?? _voices.ElementAtOrDefault(0)?.Name ?? "Bob";
        _txtRawScript.Text =
            $"{a}: [excited] Salut {b} ! Tu as entendu les nouvelles voix de Fish Audio ?\r\n" +
            $"{b}: [chuckle] Oui ! Avec le modèle gratuit s2.1-pro-free, le rendu est super naturel.";
    }

    private void OnSaveDialogueScriptClicked(object? sender, EventArgs e)
    {
        _dgvDialogue.EndEdit();
        using var dialog = new SaveFileDialog
        {
            Filter = "Script Dialogue (*.json)|*.json",
            DefaultExt = "json",
            FileName = $"dialogue_script_{DateTime.Now:yyyyMMdd_HHmmss}.json"
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            var json = JsonSerializer.Serialize(_dialogueRows.ToList(), new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(dialog.FileName, json);
            _lblDialogueStatus.Text = $"Script sauvegardé : {Path.GetFileName(dialog.FileName)}";
        }
    }

    private void OnLoadDialogueScriptClicked(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog { Filter = "Script Dialogue (*.json)|*.json" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            var loaded = JsonSerializer.Deserialize<List<DialogueRowViewModel>>(
                File.ReadAllText(dialog.FileName),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();

            var validIds = new HashSet<string>(_voices.Select(v => v.Id));
            _dialogueRows.Clear();
            foreach (var r in loaded)
            {
                if (!validIds.Contains(r.VoiceId)) r.VoiceId = string.Empty;
                _dialogueRows.Add(r);
            }
            _lblDialogueStatus.Text = $"{_dialogueRows.Count} réplique(s) chargée(s) depuis {Path.GetFileName(dialog.FileName)}.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Impossible de charger le script : {ex.Message}", "Erreur", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnParseRawScriptClicked(object? sender, EventArgs e)
    {
        var raw = _txtRawScript.Text;
        if (string.IsNullOrWhiteSpace(raw))
        {
            MessageBox.Show(this, "Collez un script au format 'NomVoix: Texte' avant de convertir.", "Import script", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var lines = raw.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var parsedRows = new List<DialogueRowViewModel>();
        var unknownSpeakers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var line in lines)
        {
            var colonIndex = line.IndexOf(':');
            if (colonIndex <= 0) continue;

            var speakerName = line[..colonIndex].Trim();
            var text = line[(colonIndex + 1)..].Trim();
            if (string.IsNullOrWhiteSpace(text)) continue;

            var voice = _voices.FirstOrDefault(v => string.Equals(v.Name, speakerName, StringComparison.OrdinalIgnoreCase));
            if (voice is null) unknownSpeakers.Add(speakerName);

            parsedRows.Add(new DialogueRowViewModel
            {
                VoiceId = voice?.Id ?? string.Empty,
                Text = text,
                SilenceAfterMs = 400
            });
        }

        if (parsedRows.Count == 0)
        {
            MessageBox.Show(this, "Aucune réplique valide détectée. Utilisez le format 'NomVoix: Texte de la réplique'.", "Import script", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _dialogueRows.Clear();
        foreach (var row in parsedRows) _dialogueRows.Add(row);

        _lblDialogueStatus.Text = unknownSpeakers.Count > 0
            ? $"{parsedRows.Count} réplique(s) importée(s). Voix non reconnue(s) : {string.Join(", ", unknownSpeakers)}."
            : $"{parsedRows.Count} réplique(s) importée(s) avec succès.";
    }

    private void OnRemoveDialogueRowClicked(object? sender, EventArgs e)
    {
        if (_dgvDialogue.CurrentRow is null) return;
        var index = _dgvDialogue.CurrentRow.Index;
        if (index >= 0 && index < _dialogueRows.Count) _dialogueRows.RemoveAt(index);
    }

    private void MoveDialogueRow(int delta)
    {
        if (_dgvDialogue.CurrentRow is null) return;
        var index = _dgvDialogue.CurrentRow.Index;
        var target = index + delta;
        if (index < 0 || target < 0 || target >= _dialogueRows.Count) return;

        var item = _dialogueRows[index];
        _dialogueRows.RemoveAt(index);
        _dialogueRows.Insert(target, item);
        _dgvDialogue.CurrentCell = _dgvDialogue.Rows[target].Cells[0];
    }

    private void AppendEmotionToSelectedDialogueRow(string tag)
    {
        if (_dgvDialogue.CurrentRow?.DataBoundItem is not DialogueRowViewModel row) return;
        row.Text = string.IsNullOrWhiteSpace(row.Text) ? tag + " " : $"{row.Text.TrimEnd()} {tag} ";
        _dgvDialogue.Refresh();
    }

    private async void OnDialogueGenerateClicked(object? sender, EventArgs e)
    {
        _dgvDialogue.EndEdit();

        if (_dialogueRows.Count == 0)
        {
            MessageBox.Show(this, "Ajoutez au moins une réplique dans la grille.", "Studio Discussion", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var lines = new List<DialogueLine>();
        for (int i = 0; i < _dialogueRows.Count; i++)
        {
            var row = _dialogueRows[i];
            if (string.IsNullOrWhiteSpace(row.Text))
            {
                MessageBox.Show(this, $"La réplique #{i + 1} est vide.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var voice = _voices.FirstOrDefault(v => v.Id == row.VoiceId);
            if (voice is null || string.IsNullOrWhiteSpace(voice.ReferenceId))
            {
                MessageBox.Show(this, $"Veuillez sélectionner une voix valide pour la réplique #{i + 1}.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            lines.Add(new DialogueLine
            {
                VoiceId = voice.Id,
                SpeakerName = voice.Name,
                ReferenceId = voice.ReferenceId,
                Text = row.Text.Trim(),
                SilenceAfterMs = Math.Max(0, row.SilenceAfterMs)
            });
        }

        var outputFormat = _cmbDialogueFormat.SelectedItem?.ToString() ?? "wav";
        SetBusyState(isBusy: true, "dialogue");
        _pbDialogue.Value = 0;

        _activeCts?.Dispose();
        _activeCts = new CancellationTokenSource();
        var ct = _activeCts.Token;

        try
        {
            var segments = new List<AudioSegment>(lines.Count);
            for (int i = 0; i < lines.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var line = lines[i];

                _lblDialogueStatus.Text = $"Synthèse séquentielle {i + 1}/{lines.Count} ({line.SpeakerName})...";
                var wavBytes = await _fishAudio.SynthesizeAsync(_txtApiKey.Text, line.Text, line.ReferenceId, "wav", GetActiveModel(), ct);
                segments.Add(new AudioSegment(wavBytes, "wav", i < lines.Count - 1 ? line.SilenceAfterMs : 0));
                _pbDialogue.Value = (int)Math.Round(((i + 1) / (double)lines.Count) * 80.0);
            }

            _lblDialogueStatus.Text = "Fusion des segments audio et des silences via NAudio...";
            var mergedBytes = await _audioMerger.MergeSegmentsAsync(segments, "wav", ct);

            if (_chkDialogueNormalize.Checked || !string.IsNullOrWhiteSpace(_dialogueBgmPath) || outputFormat == "mp3")
            {
                _lblDialogueStatus.Text = "Post-traitement (normalisation / BGM / encodage)...";
                mergedBytes = await _audioEffects.ProcessAudioAsync(
                    mergedBytes,
                    "wav",
                    _chkDialogueNormalize.Checked,
                    _dialogueBgmPath,
                    (float)_numDialogueBgmVol.Value / 100f,
                    outputFormat,
                    ct);
            }

            _pbDialogue.Value = 100;
            _dialogueAudioBytes = mergedBytes;
            _dialogueAudioFormat = outputFormat;

            _btnDialoguePlay.Enabled = true;
            _btnDialoguePause.Enabled = true;
            _btnDialogueStop.Enabled = true;
            _btnDialogueToLab.Enabled = true;
            _btnDialogueExport.Enabled = true;

            AddHistoryTake($"Discussion ({lines.Count} répliques)", outputFormat, mergedBytes);
            PlayBuffer("dialogue", mergedBytes, outputFormat);
        }
        catch (OperationCanceledException)
        {
            _lblDialogueStatus.Text = "Génération de la discussion annulée.";
            _pbDialogue.Value = 0;
        }
        catch (Exception ex)
        {
            _lblDialogueStatus.Text = $"Erreur : {ex.Message}";
            _pbDialogue.Value = 0;
            MessageBox.Show(this, ex.Message, "Erreur Studio Discussion", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusyState(isBusy: false, "dialogue");
        }
    }

    // --- Doublage Vidéo (Onglet 4) ---

    private void OnPickDubVideoClicked(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "Fichiers vidéo (*.mp4;*.mov;*.wmv;*.avi;*.mkv;*.webm)|*.mp4;*.mov;*.wmv;*.avi;*.mkv;*.webm|Tous les fichiers|*.*"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        _dubVideoPath = dialog.FileName;
        _lblDubVideoPath.Text = Path.GetFileName(_dubVideoPath);
        _videoPreview.LoadVideo(_dubVideoPath);
        _btnCaptureTimecode.Enabled = true;
        _lblDubStatus.Text = $"Vidéo chargée : {_dubVideoPath}";
    }

    private void PreviewVideoWithDubbing()
    {
        if (!_videoPreview.HasMedia || _dubAudioBytes is null) return;
        StopAudio();
        _videoPreview.IsMuted = true;
        _videoPreview.Seek(0);
        _videoPreview.Play();
        _videoTimer.Start();
        PlayBuffer("dubbing", _dubAudioBytes, _dubAudioFormat);
    }

    private async void OnDubGenerateClicked(object? sender, EventArgs e)
    {
        _dgvDubCues.EndEdit();

        if (_dubCueRows.Count == 0)
        {
            MessageBox.Show(this, "Ajoutez au moins une réplique horodatée.", "Doublage Vidéo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var cues = new List<DubbingCue>();
        for (int i = 0; i < _dubCueRows.Count; i++)
        {
            var row = _dubCueRows[i];
            if (string.IsNullOrWhiteSpace(row.Text))
            {
                MessageBox.Show(this, $"La réplique #{i + 1} est vide.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var voice = _voices.FirstOrDefault(v => v.Id == row.VoiceId);
            if (voice is null || string.IsNullOrWhiteSpace(voice.ReferenceId))
            {
                MessageBox.Show(this, $"Sélectionnez une voix valide pour la réplique #{i + 1}.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            cues.Add(new DubbingCue
            {
                StartSeconds = Math.Max(0, row.StartSeconds),
                VoiceId = voice.Id,
                SpeakerName = voice.Name,
                ReferenceId = voice.ReferenceId,
                Text = row.Text.Trim()
            });
        }

        var format = _cmbDubFormat.SelectedItem?.ToString() ?? "wav";
        SetBusyState(isBusy: true, "dubbing");
        _pbDub.Value = 0;

        _activeCts?.Dispose();
        _activeCts = new CancellationTokenSource();
        var ct = _activeCts.Token;

        try
        {
            var rendered = new List<(double StartSeconds, byte[] WavBytes)>(cues.Count);
            for (int i = 0; i < cues.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var cue = cues[i];
                _lblDubStatus.Text = $"Synthèse doublage {i + 1}/{cues.Count} ({cue.SpeakerName} à {cue.StartSeconds:F2}s)...";
                var wav = await _fishAudio.SynthesizeAsync(_txtApiKey.Text, cue.Text, cue.ReferenceId, "wav", GetActiveModel(), ct);
                rendered.Add((cue.StartSeconds, wav));
                _pbDub.Value = (int)Math.Round(((i + 1) / (double)cues.Count) * 80.0);
            }

            _lblDubStatus.Text = "Mixage des répliques horodatées avec l'audio vidéo...";
            var dubbedAudio = await _videoDubbing.RenderDubbedAudioAsync(
                _dubVideoPath,
                rendered,
                (float)_numDubOrigVol.Value / 100f,
                (float)_numDubVoiceVol.Value / 100f,
                format,
                ct);

            _pbDub.Value = 100;
            _dubAudioBytes = dubbedAudio;
            _dubAudioFormat = format;

            _btnDubPlay.Enabled = true;
            _btnDubPause.Enabled = true;
            _btnDubStop.Enabled = true;
            _btnDubToLab.Enabled = true;
            _btnDubExportAudio.Enabled = true;
            _btnDubExportVideo.Enabled = !string.IsNullOrWhiteSpace(_dubVideoPath);
            _btnPreviewDubSync.Enabled = _videoPreview.HasMedia;

            PlayBuffer("dubbing", dubbedAudio, format);
        }
        catch (OperationCanceledException)
        {
            _lblDubStatus.Text = "Génération du doublage annulée.";
            _pbDub.Value = 0;
        }
        catch (Exception ex)
        {
            _lblDubStatus.Text = $"Erreur : {ex.Message}";
            _pbDub.Value = 0;
            MessageBox.Show(this, ex.Message, "Erreur Doublage Vidéo", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusyState(isBusy: false, "dubbing");
        }
    }

    private async void OnExportDubbedVideoClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_dubVideoPath) || !File.Exists(_dubVideoPath) || _dubAudioBytes is null)
            return;

        var ffmpegPath = VideoDubbingService.FindFfmpegExecutable();
        if (ffmpegPath is null)
        {
            var pick = MessageBox.Show(
                this,
                "FFmpeg n'a pas été trouvé sur le PATH système. Voulez-vous sélectionner ffmpeg.exe manuellement ?\n(Sinon, utilisez « Audio » pour obtenir la piste WAV/MP3 synchronisée.)",
                "FFmpeg requis pour remuxer le MP4",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information);

            if (pick != DialogResult.Yes) return;

            using var dlg = new OpenFileDialog { Filter = "FFmpeg (ffmpeg.exe)|ffmpeg.exe|Exécutables (*.exe)|*.exe" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            ffmpegPath = dlg.FileName;
        }

        using var saveDialog = new SaveFileDialog
        {
            Filter = "Vidéo MP4 (*.mp4)|*.mp4",
            DefaultExt = "mp4",
            FileName = $"{Path.GetFileNameWithoutExtension(_dubVideoPath)}_doublee.mp4"
        };
        if (saveDialog.ShowDialog(this) != DialogResult.OK) return;

        var tempAudio = Path.Combine(Path.GetTempPath(), $"dub_mux_{Guid.NewGuid():N}.{_dubAudioFormat}");
        _btnDubExportVideo.Enabled = false;
        _lblDubStatus.Text = "Remuxage vidéo + nouvelle piste audio via FFmpeg...";

        try
        {
            await File.WriteAllBytesAsync(tempAudio, _dubAudioBytes);
            await _videoDubbing.MuxVideoWithAudioAsync(ffmpegPath, _dubVideoPath, tempAudio, saveDialog.FileName);
            _lblDubStatus.Text = $"Vidéo doublée exportée : {Path.GetFileName(saveDialog.FileName)}";
            MessageBox.Show(this, $"Vidéo doublée créée :\n{saveDialog.FileName}", "Export Vidéo", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _lblDubStatus.Text = $"Erreur FFmpeg : {ex.Message}";
            MessageBox.Show(this, ex.Message, "Erreur Export Vidéo", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (File.Exists(tempAudio)) File.Delete(tempAudio);
            _btnDubExportVideo.Enabled = true;
        }
    }

    // --- Lab Audio & Effets DSP (Onglet 5) ---

    private async void OnLabImportFileClicked(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "Fichiers audio (*.wav;*.mp3;*.m4a;*.aac;*.wma)|*.wav;*.mp3;*.m4a;*.aac;*.wma|Tous les fichiers|*.*"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            _lblLabStatus.Text = "Décodage du fichier audio...";
            var samples = await Task.Run(() => AudioEffectsService.DecodeFileToMonoFloatSamples(dialog.FileName));
            LoadSamplesIntoLab(samples, AudioEffectsService.DefaultSampleRate, Path.GetFileName(dialog.FileName), false);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Impossible de décoder l'audio : {ex.Message}", "Lab Audio", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SendBytesToLab(byte[]? bytes, string format, string label, bool switchToTab)
    {
        if (bytes is null || bytes.Length == 0)
        {
            MessageBox.Show(this, "Aucune piste audio disponible pour cette source.", "Lab Audio", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            var samples = AudioEffectsService.DecodeToMonoFloatSamples(bytes, format, out var rate);
            LoadSamplesIntoLab(samples, rate, label, switchToTab);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Erreur de décodage : {ex.Message}", "Lab Audio", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void LoadSamplesIntoLab(float[] samples, int sampleRate, string label, bool switchToTab)
    {
        _labSourceSamples = samples;
        _labSampleRate = sampleRate;
        double duration = samples.Length / (double)sampleRate;

        _lblLabSource.Text = $"{label} ({sampleRate} Hz · {duration:F2} s)";
        _waveformPanel.SetSamples(samples);
        _btnLabApply.Enabled = true;
        _lblLabStatus.Text = $"Piste « {label} » chargée. Réglez vos effets et cliquez sur Appliquer le mastering.";

        if (switchToTab)
        {
            _tabs.SelectedIndex = 4;
        }
    }

    private void ApplyLabPreset(string presetKey)
    {
        var p = DspSettings.FromPreset(presetKey);
        _trkLabSpeed.Value = Math.Clamp((int)Math.Round(p.Speed * 100), _trkLabSpeed.Minimum, _trkLabSpeed.Maximum);
        _trkLabBass.Value = Math.Clamp((int)Math.Round(p.BassDb), _trkLabBass.Minimum, _trkLabBass.Maximum);
        _trkLabMid.Value = Math.Clamp((int)Math.Round(p.MidDb), _trkLabMid.Minimum, _trkLabMid.Maximum);
        _trkLabTreble.Value = Math.Clamp((int)Math.Round(p.TrebleDb), _trkLabTreble.Minimum, _trkLabTreble.Maximum);
        _trkLabReverb.Value = Math.Clamp((int)Math.Round(p.ReverbMix * 100), _trkLabReverb.Minimum, _trkLabReverb.Maximum);
        _chkLabCompressor.Checked = p.UseCompressor;
        _chkLabNormalize.Checked = p.Normalize;
    }

    private async void OnApplyLabMasteringClicked(object? sender, EventArgs e)
    {
        if (_labSourceSamples is null || _labSourceSamples.Length == 0) return;

        var format = _cmbLabFormat.SelectedItem?.ToString() ?? "wav";
        var settings = new DspSettings
        {
            Speed = _trkLabSpeed.Value / 100f,
            BassDb = _trkLabBass.Value,
            MidDb = _trkLabMid.Value,
            TrebleDb = _trkLabTreble.Value,
            ReverbMix = _trkLabReverb.Value / 100f,
            UseCompressor = _chkLabCompressor.Checked,
            Normalize = _chkLabNormalize.Checked,
            TrimSilence = _chkLabTrimSilence.Checked,
            BgmFilePath = _labBgmPath,
            BgmVolume = (float)_numLabBgmVol.Value / 100f
        };

        _btnLabApply.Enabled = false;
        _lblLabStatus.Text = "Traitement DSP NAudio en cours...";

        try
        {
            var (outputBytes, processedSamples) = await _audioEffects.ApplyMasteringAsync(
                _labSourceSamples,
                _labSampleRate,
                settings,
                format);

            _labMasterBytes = outputBytes;
            _labMasterFormat = format;
            _waveformPanel.SetSamples(processedSamples);

            _btnLabPlay.Enabled = true;
            _btnLabPause.Enabled = true;
            _btnLabStop.Enabled = true;
            _btnLabExport.Enabled = true;

            PlayBuffer("lab", outputBytes, format);
        }
        catch (Exception ex)
        {
            _lblLabStatus.Text = $"Erreur DSP : {ex.Message}";
            MessageBox.Show(this, ex.Message, "Lab Audio", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _btnLabApply.Enabled = true;
        }
    }

    // --- Utilitaires Audio & UI ---

    private void PickBgmFile(Action<string?> onPicked)
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "Fichiers audio (*.mp3;*.wav;*.m4a;*.aac)|*.mp3;*.wav;*.m4a;*.aac|Tous les fichiers|*.*"
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            onPicked(dialog.FileName);
        }
    }

    private void PlayBuffer(string context, byte[]? bytes, string format)
    {
        if (bytes is null || bytes.Length == 0) return;
        _activePlayerContext = context;
        _player.Play(bytes, format);
        _playbackTimer.Start();
        UpdatePlaybackLabels();
    }

    private void TogglePause(string context)
    {
        if (_activePlayerContext != context) return;
        _player.PauseOrResume();
        UpdatePlaybackLabels();
    }

    private void StopAudio()
    {
        _player.Stop();
        _playbackTimer.Stop();
        UpdatePlaybackLabels();
    }

    private void OnPlaybackTimerTick(object? sender, EventArgs e)
    {
        if (_player.State == PlaybackState.Stopped) _playbackTimer.Stop();
        UpdatePlaybackLabels();
    }

    private void UpdatePlaybackLabels()
    {
        var stateLabel = _player.State switch
        {
            PlaybackState.Playing => $"Lecture ({_player.CurrentTime:mm\\:ss} / {_player.TotalTime:mm\\:ss})",
            PlaybackState.Paused => $"En pause ({_player.CurrentTime:mm\\:ss} / {_player.TotalTime:mm\\:ss})",
            _ => "Arrêté"
        };

        if (_activePlayerContext == "narration") _lblNarrationStatus.Text = $"Narration — {stateLabel}";
        else if (_activePlayerContext == "dialogue") _lblDialogueStatus.Text = $"Discussion prête — {stateLabel}";
        else if (_activePlayerContext == "dubbing") _lblDubStatus.Text = $"Doublage prêt — {stateLabel}";
        else if (_activePlayerContext == "lab") _lblLabStatus.Text = $"Master — {stateLabel}";
    }

    private void ExportAudio(byte[]? bytes, string format, string defaultPrefix)
    {
        if (bytes is null || bytes.Length == 0) return;

        var ext = string.Equals(format, "mp3", StringComparison.OrdinalIgnoreCase) ? "mp3" : "wav";
        using var dialog = new SaveFileDialog
        {
            Filter = ext == "mp3" ? "Fichier MP3 (*.mp3)|*.mp3" : "Fichier WAV (*.wav)|*.wav",
            DefaultExt = ext,
            FileName = $"{defaultPrefix}_{DateTime.Now:yyyyMMdd_HHmmss}.{ext}"
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            File.WriteAllBytes(dialog.FileName, bytes);
            MessageBox.Show(this, $"Fichier exporté :\n{dialog.FileName}", "Export terminé", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void SetBusyState(bool isBusy, string context)
    {
        switch (context)
        {
            case "dialogue":
                _btnDialogueGenerate.Enabled = !isBusy;
                _btnDialogueCancel.Enabled = isBusy;
                break;
            case "dubbing":
                _btnDubGenerate.Enabled = !isBusy;
                _btnDubCancel.Enabled = isBusy;
                break;
            default:
                _btnNarrationGenerate.Enabled = !isBusy;
                _btnNarrationCancel.Enabled = isBusy;
                break;
        }
    }

    private static void InsertTextAtCursor(TextBox textBox, string textToInsert)
    {
        var selectionStart = textBox.SelectionStart;
        var current = textBox.Text ?? string.Empty;
        textBox.Text = current.Insert(selectionStart, textToInsert);
        textBox.SelectionStart = selectionStart + textToInsert.Length;
        textBox.SelectionLength = 0;
        textBox.Focus();
    }

    private static Label CreateMiddleLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Margin = new Padding(4, 6, 4, 0)
    };

    private sealed class DialogueRowViewModel
    {
        public string VoiceId { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
        public int SilenceAfterMs { get; set; } = 400;
    }

    private sealed class DubCueRowViewModel
    {
        public double StartSeconds { get; set; }
        public string VoiceId { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
    }
}
