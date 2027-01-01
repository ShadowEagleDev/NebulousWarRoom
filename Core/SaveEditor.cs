using Godot;
using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Collections.Generic;

public partial class SaveEditor : Control
{
	private const string PathsConfig = "user://nebulous_paths.cfg";

	private Tree _xmlTree;
	private FileDialog _loadFileDialog;
	private FileDialog _saveFileDialog;
	private FileDialog _fleetImportDialog;
	private FileDialog _carrierFleetOpenDialog;
	private FileDialog _carrierFleetSaveDialog;
	private FileDialog _nebulousDirDialog;

	private XDocument _currentSave;
	private string _currentFilePath = "";
	private string _nebulousBaseDir = "";
	private SkirmishBattleAnalysis _currentAnalysis;

	// Carrier .fleet air-wing patching state
	private XDocument _loadedCarrierFleetDoc;
	private string _loadedCarrierFleetPath = "";

	private VBoxContainer _inspector;
	private ScrollContainer _inspectorScroll;
	private ScrollContainer _automationScroll;
	private ScrollContainer _debriefScroll;
	private Button _autoTabBtn;
	private Button _debriefTabBtn;
	private Button _manualTabBtn;

	// Lazy-loading tree maps
	private readonly Dictionary<TreeItem, XElement> _nodeMap = new Dictionary<TreeItem, XElement>();
	private readonly HashSet<TreeItem> _unloadedParents = new HashSet<TreeItem>();
	private XElement _clipboardNode = null;

	// Search bar
	private LineEdit _searchInput;
	private Godot.Label _searchStatusLabel;
	private string _lastSearchQuery = "";
	private List<XElement> _searchMatches = new List<XElement>();
	private int _searchIndex = -1;

	// Tab 1: Sanitizer & Carrier Air-Wing UI
	private Godot.Label _loadedFileLabel;
	private Godot.Label _nebulousPathLabel;
	private Godot.Label _catalogStatusLabel;
	private CheckBox _chkStripHangars;
	private CheckBox _chkStripTracks;
	private CheckBox _chkStripBulk;
	private CheckBox _chkStripCamera;
	private CheckBox _chkStripScenario;
	private CheckBox _chkStripMap;
	private CheckBox _chkResetTimer;
	private Button _sanitizeBtn;
	private Button _exportPersistentBtn;
	private Button _copySchemaBtn;
	private VBoxContainer _carrierWingContainer;
	private Godot.Label _carrierFileLabel;
	private RichTextLabel _automationLog;

	// Tab 2: Battle Debrief & Drydock Patcher UI
	private Godot.Label _debriefHeaderLabel;
	private OptionButton _drydockStationSelector;
	private readonly List<string> _drydockStationNames = new List<string>();
	private Godot.Label _debriefStatusLabel;
	private Button _syncDamageToLedgerBtn;
	private VBoxContainer _debriefListContainer;

	// Pending .fleet import
	private FleetImportResult _pendingFleetImport;
	private Button _confirmFleetImportBtn;

	public override void _Ready()
	{
		_xmlTree = GetNode<Tree>("TabContainer/XML Save Editor/VBoxContainer/HSplitContainer/Tree");
		_inspectorScroll = GetNode<ScrollContainer>("TabContainer/XML Save Editor/VBoxContainer/HSplitContainer/ScrollContainer");
		_inspector = GetNode<VBoxContainer>("TabContainer/XML Save Editor/VBoxContainer/HSplitContainer/ScrollContainer/VBoxContainer");

		_loadFileDialog = GetNode<FileDialog>("FileDialog");
		_saveFileDialog = GetNode<FileDialog>("SaveFileDialog");
		_loadFileDialog.Access = FileDialog.AccessEnum.Filesystem;
		_saveFileDialog.Access = FileDialog.AccessEnum.Filesystem;

		Button loadButton = GetNode<Button>("TabContainer/XML Save Editor/VBoxContainer/HBoxContainer/LoadButton");
		Button exportButton = GetNode<Button>("TabContainer/XML Save Editor/VBoxContainer/HBoxContainer/ExportButton");

		LoadSavedPaths();
		SetupExtraDialogs();
		SetupTopToolbarExtras();
		SetupRightPaneSwitcher();

		loadButton.Pressed += () =>
		{
			ApplyDialogStartDir(_loadFileDialog, Path.Combine("Saves", "Skirmish"));
			_loadFileDialog.PopupCenteredRatio(0.75f);
		};

		exportButton.Pressed += () =>
		{
			if (_currentSave == null) return;
			ApplyDialogStartDir(_saveFileDialog, Path.Combine("Saves", "Skirmish"));
			_saveFileDialog.PopupCenteredRatio(0.75f);
		};

		_loadFileDialog.FileSelected += LoadXmlFile;
		_saveFileDialog.FileSelected += SaveXmlFile;

		_xmlTree.ItemSelected += OnTreeItemSelected;
		_xmlTree.ItemCollapsed += OnTreeItemCollapsed;

		UpdateAutomationButtons();

		TabContainer tabs = GetNodeOrNull<TabContainer>("TabContainer");
		if (tabs != null)
		{
			tabs.TabChanged += (_) => RefreshDrydockStations();
		}
	}

	private void LoadSavedPaths()
	{
		ConfigFile cfg = new ConfigFile();
		if (cfg.Load(PathsConfig) == Error.Ok)
			_nebulousBaseDir = (string)cfg.GetValue("nebulous", "base_dir", "");
		WarRoomCatalog.TryAutoLoad();
	}

	private void SaveNebulousBaseDir(string dir)
	{
		_nebulousBaseDir = dir;
		ConfigFile cfg = new ConfigFile();
		cfg.SetValue("nebulous", "base_dir", _nebulousBaseDir);
		cfg.Save(PathsConfig);
		WarRoomCatalog.TryAutoLoad();
		UpdateNebulousPathLabel();
	}

	private void ApplyDialogStartDir(FileDialog dlg, string relativeSubPath)
	{
		if (string.IsNullOrWhiteSpace(_nebulousBaseDir)) return;
		string sub = Path.Combine(_nebulousBaseDir, relativeSubPath);
		if (Directory.Exists(sub)) dlg.CurrentDir = sub;
		else if (Directory.Exists(_nebulousBaseDir)) dlg.CurrentDir = _nebulousBaseDir;
	}

	private void SetupExtraDialogs()
	{
		_fleetImportDialog = new FileDialog
		{
			Title = "Import Nebulous .fleet File to Campaign Dashboard",
			FileMode = FileDialog.FileModeEnum.OpenFile,
			Access = FileDialog.AccessEnum.Filesystem,
			Filters = new[] { "*.fleet ; Nebulous Fleet XML", "*.xml ; XML Files" }
		};
		_fleetImportDialog.FileSelected += OnFleetFileSelected;
		AddChild(_fleetImportDialog);

		_carrierFleetOpenDialog = new FileDialog
		{
			Title = "Open Carrier .fleet File to Adjust Air Wing",
			FileMode = FileDialog.FileModeEnum.OpenFile,
			Access = FileDialog.AccessEnum.Filesystem,
			Filters = new[] { "*.fleet ; Nebulous Fleet XML", "*.xml ; XML Files" }
		};
		_carrierFleetOpenDialog.FileSelected += OnCarrierFleetOpened;
		AddChild(_carrierFleetOpenDialog);

		_carrierFleetSaveDialog = new FileDialog
		{
			Title = "Save Updated Carrier .fleet File",
			FileMode = FileDialog.FileModeEnum.SaveFile,
			Access = FileDialog.AccessEnum.Filesystem,
			Filters = new[] { "*.fleet ; Nebulous Fleet XML" }
		};
		_carrierFleetSaveDialog.FileSelected += OnCarrierFleetSaved;
		AddChild(_carrierFleetSaveDialog);

		_nebulousDirDialog = new FileDialog
		{
			Title = "Select Your Nebulous Game Folder (contains 'Saves')",
			FileMode = FileDialog.FileModeEnum.OpenDir,
			Access = FileDialog.AccessEnum.Filesystem
		};
		_nebulousDirDialog.DirSelected += (dir) =>
		{
			SaveNebulousBaseDir(ProjectSettings.GlobalizePath(dir));
			AppendAutoLog($"[color=#55ddff]Nebulous folder set: {_nebulousBaseDir}[/color]");
		};
		AddChild(_nebulousDirDialog);
	}

	private void SetupTopToolbarExtras()
	{
		HBoxContainer topBar = GetNode<HBoxContainer>("TabContainer/XML Save Editor/VBoxContainer/HBoxContainer");

		Button latestBtn = new Button
		{
			Text = "Load Latest .sksave",
			TooltipText = "Automatically open the newest skirmish autosave from Nebulous\\Saves\\Skirmish"
		};
		latestBtn.Pressed += OnLoadLatestSkirmishSave;
		topBar.AddChild(latestBtn);

		Button importFleetBtn = new Button
		{
			Text = "Import .fleet",
			TooltipText = "Parse a Nebulous .fleet XML and import its ships, craft & ammo directly into Campaign Dashboard"
		};
		importFleetBtn.Pressed += () =>
		{
			ApplyDialogStartDir(_fleetImportDialog, Path.Combine("Saves", "Fleets"));
			_fleetImportDialog.PopupCenteredRatio(0.75f);
		};
		topBar.AddChild(importFleetBtn);

		Button setDirBtn = new Button
		{
			Text = "Nebulous Folder",
			TooltipText = "Set your Nebulous install directory for 1-click AutoSave & Fleet loading"
		};
		setDirBtn.Pressed += () => _nebulousDirDialog.PopupCenteredRatio(0.65f);
		topBar.AddChild(setDirBtn);

		Button shareSaveBtn = new Button
		{
			Text = "Share PersistentFleet",
			TooltipText = "Distribute PersistentFleet.save directly to all connected Commanders over ENet"
		};
		shareSaveBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.65f));
		shareSaveBtn.Pressed += () =>
		{
			string preferred = !string.IsNullOrWhiteSpace(_currentFilePath) && File.Exists(_currentFilePath) &&
							   Path.GetFileName(_currentFilePath).Equals("PersistentFleet.save", StringComparison.OrdinalIgnoreCase)
				? _currentFilePath
				: NebulousPathHelper.FindExistingPersistentFleetPath();
			SaveDistributionModal.RequestOpenGmShare?.Invoke(preferred, "Manual GM Distribution");
		};
		topBar.AddChild(shareSaveBtn);

		topBar.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

		_searchInput = new LineEdit
		{
			PlaceholderText = "Search XML tag or value...",
			CustomMinimumSize = new Vector2(195, 0)
		};
		_searchInput.TextSubmitted += (_) => OnSearchNext();
		topBar.AddChild(_searchInput);

		Button findBtn = new Button { Text = "Find Next" };
		findBtn.Pressed += OnSearchNext;
		topBar.AddChild(findBtn);

		_searchStatusLabel = new Godot.Label
		{
			Text = "",
			CustomMinimumSize = new Vector2(64, 0),
			VerticalAlignment = VerticalAlignment.Center
		};
		_searchStatusLabel.AddThemeFontSizeOverride("font_size", 12);
		topBar.AddChild(_searchStatusLabel);
	}

	private void SetupRightPaneSwitcher()
	{
		HSplitContainer split = GetNode<HSplitContainer>("TabContainer/XML Save Editor/VBoxContainer/HSplitContainer");

		VBoxContainer rightWrapper = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill
		};
		rightWrapper.AddThemeConstantOverride("separation", 8);

		HBoxContainer modeBar = new HBoxContainer();
		modeBar.AddThemeConstantOverride("separation", 6);

		_autoTabBtn = new Button { Text = "Sanitizer & Carriers", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_debriefTabBtn = new Button { Text = "Debrief & Drydock Patcher", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_manualTabBtn = new Button { Text = "Manual XML Inspector", SizeFlagsHorizontal = SizeFlags.ExpandFill };

		_autoTabBtn.Pressed += () => SwitchRightMode(0);
		_debriefTabBtn.Pressed += () => SwitchRightMode(1);
		_manualTabBtn.Pressed += () => SwitchRightMode(2);

		modeBar.AddChild(_autoTabBtn);
		modeBar.AddChild(_debriefTabBtn);
		modeBar.AddChild(_manualTabBtn);
		rightWrapper.AddChild(modeBar);

		// Mode 0: Sanitizer & Carrier Air-Wing
		_automationScroll = new ScrollContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		BuildAutomationPanel(_automationScroll);
		rightWrapper.AddChild(_automationScroll);

		// Mode 1: Post-Battle Debrief & Drydock Patcher
		_debriefScroll = new ScrollContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		BuildDebriefPanel(_debriefScroll);
		rightWrapper.AddChild(_debriefScroll);

		// Mode 2: Manual XML Node Inspector
		split.RemoveChild(_inspectorScroll);
		_inspectorScroll.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		_inspectorScroll.SizeFlagsVertical = SizeFlags.ExpandFill;
		rightWrapper.AddChild(_inspectorScroll);

		split.AddChild(rightWrapper);
		SwitchRightMode(0);
	}

	private void BuildAutomationPanel(ScrollContainer parentScroll)
	{
		VBoxContainer root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		root.AddThemeConstantOverride("separation", 10);
		parentScroll.AddChild(root);

		PanelContainer infoCard = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		VBoxContainer infoBox = new VBoxContainer();
		infoBox.AddThemeConstantOverride("separation", 4);
		infoCard.AddChild(infoBox);

		_loadedFileLabel = new Godot.Label { Text = "Active XML: None loaded" };
		_nebulousPathLabel = new Godot.Label { Text = "Nebulous Folder: Not configured" };
		_nebulousPathLabel.AddThemeFontSizeOverride("font_size", 12);
		_nebulousPathLabel.AddThemeColorOverride("font_color", new Color(0.65f, 0.75f, 0.85f));
		infoBox.AddChild(_loadedFileLabel);
		infoBox.AddChild(_nebulousPathLabel);
		HBoxContainer catRow = new HBoxContainer();
		catRow.AddThemeConstantOverride("separation", 8);

		_catalogStatusLabel = new Godot.Label
		{
			Text = WarRoomCatalog.GetSummaryText(),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			ClipText = true
		};
		_catalogStatusLabel.AddThemeFontSizeOverride("font_size", 12);
		catRow.AddChild(_catalogStatusLabel);

		Button reloadCatBtn = new Button { Text = "Reload Catalog" };
		reloadCatBtn.Pressed += () =>
		{
			bool ok = WarRoomCatalog.TryAutoLoad();
			UpdateNebulousPathLabel();
			AppendAutoLog(ok
				? $"[color=#55ee88]{WarRoomCatalog.GetSummaryText()}[/color]"
				: $"[color=#ffaa44]{WarRoomCatalog.GetSummaryText()}[/color]");
			if (_currentSave != null) RebuildDebriefView();
		};
		catRow.AddChild(reloadCatBtn);
		infoBox.AddChild(catRow);
		root.AddChild(infoCard);

		UpdateNebulousPathLabel();

		// 1. PersistentFleet.save Sanitizer
		PanelContainer sanCard = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		VBoxContainer sanBox = new VBoxContainer();
		sanBox.AddThemeConstantOverride("separation", 6);
		sanCard.AddChild(sanBox);

		Godot.Label sanTitle = new Godot.Label { Text = "1. INJECTOR MOD // .sksave → PersistentFleet.save" };
		sanTitle.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		sanBox.AddChild(sanTitle);

		_chkStripHangars = new CheckBox
		{
			Text = "Extract & strip CraftHangarState blocks (required for MP carrier spawns)",
			ButtonPressed = true
		};
		_chkStripTracks = new CheckBox
		{
			Text = "Strip TrackPoolState (sensor track history — huge bloat reduction)",
			ButtonPressed = true
		};
		_chkStripBulk = new CheckBox
		{
			Text = "Strip BulkObjects (debris & stray projectiles)",
			ButtonPressed = true
		};
		_chkStripCamera = new CheckBox { Text = "Strip Camera block", ButtonPressed = false };
		_chkStripScenario = new CheckBox { Text = "Strip ScenarioState block", ButtonPressed = false };
		_chkStripMap = new CheckBox { Text = "Strip Map block (lets lobby pick a new map)", ButtonPressed = false };
		_chkResetTimer = new CheckBox { Text = "Reset ElapsedTime to 0", ButtonPressed = false };

		sanBox.AddChild(_chkStripHangars);
		sanBox.AddChild(_chkStripTracks);
		sanBox.AddChild(_chkStripBulk);
		sanBox.AddChild(_chkStripCamera);
		sanBox.AddChild(_chkStripScenario);
		sanBox.AddChild(_chkStripMap);
		sanBox.AddChild(_chkResetTimer);

		HBoxContainer sanActions = new HBoxContainer();
		sanActions.AddThemeConstantOverride("separation", 8);

		_sanitizeBtn = new Button { Text = "Sanitize Loaded Save", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_sanitizeBtn.Pressed += OnRunSanitizer;

		_exportPersistentBtn = new Button { Text = "Export PersistentFleet.save", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_exportPersistentBtn.Pressed += OnExportPersistentSave;

		sanActions.AddChild(_sanitizeBtn);
		sanActions.AddChild(_exportPersistentBtn);
		sanBox.AddChild(sanActions);

		Button compileRepairsBtn = new Button
		{
			Text = "Compile Ledger Repairs → Loaded Save",
			TooltipText = "Writes all Dashboard field repairs, Wharf overhauls, Restore spends & towed ship removals into the loaded .sksave"
		};
		compileRepairsBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.6f));
		compileRepairsBtn.Pressed += () =>
		{
			if (_currentSave == null)
			{
				AppendAutoLog("[color=#ffaa44]Load a .sksave first before compiling repairs.[/color]");
				return;
			}
			CampaignLedger ledger = FindDashboardUI()?.GetActiveLedger();
			if (ledger == null) return;

			List<string> results = NebulousSaveProcessor.CompileLedgerRepairsToSave(_currentSave, ledger);
			if (results.Count == 0)
			{
				AppendAutoLog("[color=#8ca4bc]No pending Dashboard repairs or overhauls to compile.[/color]");
			}
			else
			{
				AppendAutoLog("\n[b]--- COMPILED DASHBOARD REPAIRS INTO SAVE ---[/b]");
				foreach (string line in results) AppendAutoLog($"[color=#55ee88]- {line}[/color]");
				RebuildLazyTree();
				RebuildDebriefView();
				WarRoomUX.PlayResearchFeedback();
			}
		};
		sanBox.AddChild(compileRepairsBtn);

		_copySchemaBtn = new Button { Text = "Copy Compact XML Schema to Clipboard" };
		_copySchemaBtn.Pressed += OnCopyCompactSchema;
		sanBox.AddChild(_copySchemaBtn);

		root.AddChild(sanCard);

		// 2. Carrier Air-Wing .fleet Patcher (Workaround for MP CraftHangarState limit)
		PanelContainer carrierCard = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		VBoxContainer carrierBox = new VBoxContainer();
		carrierBox.AddThemeConstantOverride("separation", 6);
		carrierCard.AddChild(carrierBox);

		HBoxContainer carrierHdr = new HBoxContainer();
		Godot.Label carrierTitle = new Godot.Label
		{
			Text = "2. CARRIER AIR-WING SYNC (.fleet Workaround)",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		carrierTitle.AddThemeColorOverride("font_color", new Color(1f, 0.80f, 0.35f));
		carrierHdr.AddChild(carrierTitle);

		Button openCarrierBtn = new Button { Text = "Open Carrier .fleet" };
		openCarrierBtn.Pressed += () =>
		{
			ApplyDialogStartDir(_carrierFleetOpenDialog, Path.Combine("Saves", "Fleets"));
			_carrierFleetOpenDialog.PopupCenteredRatio(0.75f);
		};
		carrierHdr.AddChild(openCarrierBtn);
		carrierBox.AddChild(carrierHdr);

		_carrierFileLabel = new Godot.Label
		{
			Text = "Adjust surviving / replacement strike craft directly in a carrier's .fleet file so MP spawns match battle losses.",
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		_carrierFileLabel.AddThemeFontSizeOverride("font_size", 12);
		_carrierFileLabel.AddThemeColorOverride("font_color", new Color(0.68f, 0.78f, 0.88f));
		carrierBox.AddChild(_carrierFileLabel);

		_carrierWingContainer = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_carrierWingContainer.AddThemeConstantOverride("separation", 6);
		carrierBox.AddChild(_carrierWingContainer);

		root.AddChild(carrierCard);

		// Pending .fleet Import Action
		_confirmFleetImportBtn = new Button
		{
			Text = "+ Confirm Import Fleet into Campaign Dashboard",
			Visible = false,
			CustomMinimumSize = new Vector2(0, 36)
		};
		_confirmFleetImportBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.6f));
		_confirmFleetImportBtn.Pressed += OnConfirmFleetImport;
		root.AddChild(_confirmFleetImportBtn);

		Godot.Label logHdr = new Godot.Label { Text = "AUTOMATION DEBRIEF & TELEMETRY LOG:" };
		logHdr.AddThemeFontSizeOverride("font_size", 12);
		logHdr.AddThemeColorOverride("font_color", new Color(0.65f, 0.75f, 0.85f));
		root.AddChild(logHdr);

		PanelContainer logPanel = new PanelContainer
		{
			CustomMinimumSize = new Vector2(0, 190),
			SizeFlagsVertical = SizeFlags.ExpandFill,
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		_automationLog = new RichTextLabel
		{
			BbcodeEnabled = true,
			ScrollFollowing = true,
			FitContent = false,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill
		};
		_automationLog.Text = "[color=#8ca4bc]Load a .sksave to sanitize or inspect post-battle damage, or import/patch a .fleet file.[/color]\n";
		logPanel.AddChild(_automationLog);
		root.AddChild(logPanel);
	}

	private void BuildDebriefPanel(ScrollContainer parentScroll)
	{
		VBoxContainer root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		root.AddThemeConstantOverride("separation", 10);
		parentScroll.AddChild(root);

		PanelContainer topCard = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		VBoxContainer topBox = new VBoxContainer();
		topBox.AddThemeConstantOverride("separation", 8);
		topCard.AddChild(topBox);

		_debriefHeaderLabel = new Godot.Label
		{
			Text = "Load a .sksave file to analyze hull damage, crew losses, expended ammo, and repair bills.",
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		topBox.AddChild(_debriefHeaderLabel);

		HBoxContainer drydockRow = new HBoxContainer();
		drydockRow.AddThemeConstantOverride("separation", 8);
		drydockRow.AddChild(new Godot.Label { Text = "Bill Repair Station:" });

		_drydockStationSelector = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		drydockRow.AddChild(_drydockStationSelector);

		Button refreshStationsBtn = new Button { Text = "Refresh" };
		refreshStationsBtn.Pressed += RefreshDrydockStations;
		drydockRow.AddChild(refreshStationsBtn);
		topBox.AddChild(drydockRow);

		HBoxContainer actionRow = new HBoxContainer();
		actionRow.AddThemeConstantOverride("separation", 8);

		_syncDamageToLedgerBtn = new Button
		{
			Text = "Sync Ship Status → Campaign Ledger",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			Disabled = true
		};
		_syncDamageToLedgerBtn.Pressed += OnSyncDamageToLedger;
		actionRow.AddChild(_syncDamageToLedgerBtn);

		Button exportRepairedBtn = new Button
		{
			Text = "Export Patched Save",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		exportRepairedBtn.Pressed += OnExportPersistentSave;
		actionRow.AddChild(exportRepairedBtn);

		topBox.AddChild(actionRow);
		_debriefStatusLabel = new Godot.Label
		{
			Text = "",
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		_debriefStatusLabel.AddThemeFontSizeOverride("font_size", 12);
		topBox.AddChild(_debriefStatusLabel);
		
		root.AddChild(topCard);

		_debriefListContainer = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_debriefListContainer.AddThemeConstantOverride("separation", 8);
		root.AddChild(_debriefListContainer);
	}

	private void SwitchRightMode(int mode)
	{
		_automationScroll.Visible = mode == 0;
		_debriefScroll.Visible = mode == 1;
		_inspectorScroll.Visible = mode == 2;

		_autoTabBtn.Modulate = mode == 0 ? WarRoomUX.PrimaryColor : new Color(0.7f, 0.75f, 0.82f);
		_debriefTabBtn.Modulate = mode == 1 ? WarRoomUX.PrimaryColor : new Color(0.7f, 0.75f, 0.82f);
		_manualTabBtn.Modulate = mode == 2 ? WarRoomUX.PrimaryColor : new Color(0.7f, 0.75f, 0.82f);

		if (mode == 1)
		{
			RefreshDrydockStations();
		}
	}

	private void RefreshDrydockStations()
	{
		if (_drydockStationSelector == null) return;

		string prevName = GetSelectedDrydockStationName();
		_drydockStationSelector.Clear();
		_drydockStationNames.Clear();

		CampaignLedger ledger = FindDashboardUI()?.GetActiveLedger();
		if (ledger == null || ledger.Stations.Count == 0)
		{
			_drydockStationSelector.AddItem("(No Stations in Ledger)");
			_drydockStationSelector.Select(0);
			return;
		}

		int selectIdx = 0;
		for (int i = 0; i < ledger.Stations.Count; i++)
		{
			Station st = ledger.Stations[i];
			_drydockStationNames.Add(st.Name);
			_drydockStationSelector.AddItem($"{st.Name}  (Comp: {st.StoredComponents})");
			if (st.Name == prevName) selectIdx = i;
		}
		_drydockStationSelector.Select(selectIdx);
	}

	private string GetSelectedDrydockStationName()
	{
		if (_drydockStationSelector == null) return "";
		int idx = _drydockStationSelector.Selected;
		if (idx < 0 || idx >= _drydockStationNames.Count) return "";
		return _drydockStationNames[idx];
	}

	private void SetDebriefStatus(string text, Color color)
	{
		if (_debriefStatusLabel == null) return;
		_debriefStatusLabel.Text = text;
		_debriefStatusLabel.AddThemeColorOverride("font_color", color);
	}

	private void RebuildDebriefView()
	{
		foreach (Node child in _debriefListContainer.GetChildren())
		{
			_debriefListContainer.RemoveChild(child);
			child.QueueFree();
		}

		if (_currentSave == null)
		{
			_currentAnalysis = null;
			_debriefHeaderLabel.Text = "Load a .sksave file to analyze hull damage, crew losses, expended ammo, and repair bills.";
			_syncDamageToLedgerBtn.Disabled = true;
			return;
		}

		List<ShipClassDef> classes = FindDashboardUI()?.GetActiveLedger()?.ShipClasses;
		CampaignLedger activeLedger = FindDashboardUI()?.GetActiveLedger();
		_currentAnalysis = NebulousSaveProcessor.AnalyzeSkirmishSave(_currentSave, activeLedger?.ShipClasses, activeLedger?.Rules);
		RefreshDrydockStations();

		int totalShips = _currentAnalysis.AllShips.Count;
		int damagedCount = _currentAnalysis.AllShips.Count(s => !s.IsDestroyed && s.HasAnyDamage);
		int lostCount = _currentAnalysis.AllShips.Count(s => s.IsDestroyed);
		TimeSpan elapsed = TimeSpan.FromSeconds(_currentAnalysis.ElapsedTime);

		_debriefHeaderLabel.Text =
			$"Map: {_currentAnalysis.MapKey}  |  Elapsed: {(int)elapsed.TotalMinutes:D2}:{elapsed.Seconds:D2}  |  " +
			$"Ships: {totalShips}  (Damaged: {damagedCount}, Destroyed: {lostCount})";
		_syncDamageToLedgerBtn.Disabled = totalShips == 0;

		foreach (ParsedPlayerReport player in _currentAnalysis.Players)
		{
			ParsedPlayerReport localPlayer = player;
			HBoxContainer playerHdrRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			playerHdrRow.AddThemeConstantOverride("separation", 8);

			Godot.Label playerHdr = new Godot.Label
			{
				Text = $"{localPlayer.Name}  [{localPlayer.Team}]  —  Fleet: {localPlayer.FleetName} ({localPlayer.FactionKey})" + (localPlayer.IsBot ? " [BOT]" : ""),
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
				ClipText = true
			};
			playerHdr.AddThemeColorOverride("font_color", localPlayer.IsBot ? new Color(1f, 0.72f, 0.45f) : WarRoomUX.PrimaryColor);
			playerHdrRow.AddChild(playerHdr);

			Button importPlayerFleetBtn = new Button
			{
				Text = "+ Import Fleet → Dashboard",
				TooltipText = "Imports this player's ships along with their live damage, wrecks, Restores & ammo into the Campaign Dashboard"
			};
			importPlayerFleetBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.6f));
			importPlayerFleetBtn.Pressed += () =>
			{
				DashboardUI dash = FindDashboardUI();
				CampaignLedger ledger = dash?.GetActiveLedger();
				if (dash == null || ledger == null) return;

				Fleet imported = NebulousSaveProcessor.BuildFleetFromParsedPlayer(localPlayer, ledger.ShipClasses, ledger.Rules);
				if (imported == null || imported.Ships.Count == 0)
				{
					SetDebriefStatus("No ships found in this player's fleet.", new Color(1f, 0.65f, 0.35f));
					return;
				}

				if (ledger.Fleets.Any(f => f.Name.Equals(imported.Name, StringComparison.OrdinalIgnoreCase)))
					imported.Name = $"{imported.Name} ({localPlayer.Team})";

				string msg = $"Imported .sksave fleet '{imported.Name}' ({imported.Ships.Count} ships, live damage & Restores synced).";
				dash.ImportFleetFromXml(imported, msg);
				SetDebriefStatus(msg, new Color(0.45f, 1f, 0.6f));
				AppendAutoLog($"[color=#55ee88]{msg}[/color]");
			};
			playerHdrRow.AddChild(importPlayerFleetBtn);
			_debriefListContainer.AddChild(playerHdrRow);

			foreach (ParsedShipState ship in localPlayer.Ships)
			{
				_debriefListContainer.AddChild(BuildShipDebriefCard(ship));
			}
		}
	}

	private PanelContainer BuildShipDebriefCard(ParsedShipState ship)
	{
		ParsedShipState s = ship;
		PanelContainer card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		VBoxContainer box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 6);
		card.AddChild(box);

		// Header row: Name + Class + Status Badge
		HBoxContainer hdr = new HBoxContainer();
		Godot.Label nameLbl = new Godot.Label
		{
			Text = $"{s.Name}" + (string.IsNullOrEmpty(s.Number) ? "" : $" ({s.Number})") + $"  [{s.MappedClass} — {s.HullType}, {s.PointCost} pts]",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			ClipText = true
		};
		hdr.AddChild(nameLbl);

		Godot.Label badge = new Godot.Label { Text = $"[{s.StatusBadge}]" };
		Color badgeCol = s.IsDestroyed
			? new Color(1f, 0.40f, 0.40f)
			: (s.HasAnyDamage ? new Color(1f, 0.78f, 0.30f) : new Color(0.38f, 0.94f, 0.56f));
		badge.AddThemeColorOverride("font_color", badgeCol);
		hdr.AddChild(badge);
		box.AddChild(hdr);

		// Telemetry body
		RichTextLabel details = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = true,
			ScrollActive = false,
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		details.AddThemeFontSizeOverride("normal_font_size", 12);
		details.AddThemeFontSizeOverride("bold_font_size", 12);

		List<string> lines = new List<string>();
		lines.Add($"[color=#9bb4cc]Structure HP:[/color] {s.StructureHP:0}   |   [color=#9bb4cc]Crew Lost:[/color] {s.CrewLost}   |   [color=#9bb4cc]DC Restores Used:[/color] {s.DcRestoresUsed}" +
				  (s.HangarBlockCount > 0 ? $"   |   [color=#ffcc55]Hangar Blocks: {s.HangarBlockCount}[/color]" : ""));

		if (s.DamagedParts.Count > 0)
		{
			var partSummaries = s.DamagedParts.Take(8).Select(p =>
				p.Destroyed
					? $"[color=#ff6666]{p.DisplayName} (DESTR)[/color]"
					: $"[color=#ffbb44]{p.DisplayName} ({p.HP:0}/{p.RepairFloor:0})[/color]");
			string extra = s.DamagedParts.Count > 8 ? $" (+{s.DamagedParts.Count - 8} more)" : "";
			lines.Add($"[b]Damage:[/b] {string.Join(", ", partSummaries)}{extra}");
		}

		var spentMags = s.Magazines.Where(m => m.Expended > 0).ToList();
		if (spentMags.Count > 0)
		{
			var magStrings = spentMags.Take(6).Select(m => $"{m.DisplayName}: -{m.Expended} ({m.Remaining}/{m.InitialQty})");
			string extra = spentMags.Count > 6 ? $" (+{spentMags.Count - 6} more)" : "";
			lines.Add($"[color=#8ec4e8][b]Ammo Spent:[/b] {string.Join(", ", magStrings)}{extra}[/color]");
		}

		details.Text = string.Join("\n", lines);
		box.AddChild(details);

		// Drydock Repair & Patch Controls (only for surviving or GM-override ships)
		HBoxContainer costRow = new HBoxContainer();
		costRow.AddThemeConstantOverride("separation", 6);

		SpinBox compCostSpin = new SpinBox
		{
			Prefix = "Comp: ",
			MinValue = 0,
			MaxValue = 99999,
			Rounded = true,
			Value = s.EstimatedRepairComponents + s.EstimatedResupplyComponents,
			CustomMinimumSize = new Vector2(115, 0)
		};
		SpinBox credCostSpin = new SpinBox
		{
			Prefix = "Cr: ",
			MinValue = 0,
			MaxValue = 9999999,
			Step = 25,
			Rounded = true,
			Value = s.EstimatedRepairCredits + s.EstimatedResupplyCredits,
			CustomMinimumSize = new Vector2(120, 0)
		};

		Button repairOnlyBtn = new Button
		{
			Text = "Patch Repair",
			TooltipText = "Patch hull/parts/armor & crew to 100% in XML without billing the ledger"
		};
		repairOnlyBtn.Pressed += () => ApplyXmlShipPatch(s, repairHull: true, resupplyAmmo: false, fullReset: false, billLedger: false, 0, 0);

		Button resupplyOnlyBtn = new Button
		{
			Text = "Patch Ammo",
			TooltipText = "Reset expended magazine counts to 0 in XML without billing the ledger"
		};
		resupplyOnlyBtn.Pressed += () => ApplyXmlShipPatch(s, repairHull: false, resupplyAmmo: true, fullReset: false, billLedger: false, 0, 0);

		Button billAndRepairBtn = new Button
		{
			Text = "Bill & Overhaul",
			TooltipText = "Deduct Components from selected Station + Credits from Global Credits, and patch both hull & ammo in XML"
		};
		billAndRepairBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.6f));
		billAndRepairBtn.Pressed += () => ApplyXmlShipPatch(s, repairHull: true, resupplyAmmo: true, fullReset: false, billLedger: true, (int)compCostSpin.Value, (int)credCostSpin.Value);

		Button fullResetBtn = new Button
		{
			Text = "Reset",
			TooltipText = "Remove ship from <FleetState> so it spawns factory-fresh from .fleet"
		};
		fullResetBtn.Pressed += () => ApplyXmlShipPatch(s, repairHull: false, resupplyAmmo: false, fullReset: true, billLedger: false, 0, 0);

		costRow.AddChild(compCostSpin);
		costRow.AddChild(credCostSpin);
		costRow.AddChild(repairOnlyBtn);
		costRow.AddChild(resupplyOnlyBtn);
		costRow.AddChild(billAndRepairBtn);
		costRow.AddChild(fullResetBtn);
		box.AddChild(costRow);

		return card;
	}

	private void ApplyXmlShipPatch(ParsedShipState ship, bool repairHull, bool resupplyAmmo, bool fullReset, bool billLedger, int compCost, int credCost)
	{
		if (_currentSave == null) return;

		if (billLedger)
		{
			DashboardUI dash = FindDashboardUI();
			if (dash == null) return;

			// Auto-refresh in case stations were added or a campaign was loaded since last check
			if (_drydockStationNames.Count == 0) RefreshDrydockStations();

			string stName = GetSelectedDrydockStationName();
			if (compCost > 0 && string.IsNullOrEmpty(stName))
			{
				string noStMsg = "No stations exist in the Campaign Ledger (create/load a station, or set Comp to 0 to bill Credits only).";
				SetDebriefStatus(noStMsg, new Color(1f, 0.45f, 0.45f));
				AppendAutoLog($"[color=#ff6666]Drydock billing failed: {noStMsg}[/color]");
				WarRoomUX.PlayAlertFeedback();
				return;
			}

			if (!dash.TryBillDrydockService(stName, compCost, credCost, ship.Name, "Repair & Resupply", out string billMsg))
			{
				SetDebriefStatus($"Drydock billing failed: {billMsg}", new Color(1f, 0.45f, 0.45f));
				AppendAutoLog($"[color=#ff6666]Drydock billing failed: {billMsg}[/color]");
				WarRoomUX.PlayAlertFeedback();
				return;
			}
			SetDebriefStatus(billMsg, new Color(0.45f, 1f, 0.6f));
			AppendAutoLog($"[color=#55ee88]{billMsg}[/color]");
		}

		string patchMsg = NebulousSaveProcessor.PatchShipInSave(_currentSave, ship.ShipKey, repairHull, resupplyAmmo, fullReset);
		if (!billLedger) SetDebriefStatus($"Patched '{ship.Name}': {patchMsg}", WarRoomUX.PrimaryColor);
		AppendAutoLog($"[color=#55ddff]Patched '{ship.Name}': {patchMsg}[/color]");
		WarRoomUX.PlayConfirmFeedback();

		RebuildLazyTree();
		RebuildDebriefView();
	}

	private void OnSyncDamageToLedger()
	{
		if (_currentAnalysis == null) return;
		DashboardUI dash = FindDashboardUI();
		if (dash == null) return;

		List<ShipDamageSyncEntry> entries = _currentAnalysis.AllShips
			.Where(s => !s.IsBot)
			.Select(s => new ShipDamageSyncEntry
			{
				ShipName = s.Name,
				DamageStatus = s.ShortDamageSummary
			})
			.ToList();

		// Fallback: if all players are bots (e.g. solo skirmish test), sync all ships
		if (entries.Count == 0)
		{
			entries = _currentAnalysis.AllShips.Select(s => new ShipDamageSyncEntry
			{
				ShipName = s.Name,
				DamageStatus = s.ShortDamageSummary
			}).ToList();
		}

		int matched = dash.ApplyBattleDamageToLedger(entries);
		if (matched > 0)
		{
			AppendAutoLog($"[color=#55ee88]Synced post-battle damage status to {matched} ship(s) on Campaign Dashboard.[/color]");
		}
		else
		{
			AppendAutoLog("[color=#ffaa44]No matching ship names found in Campaign Ledger fleets. Import the .fleet first or check ship names.[/color]");
		}
	}

	// --- CARRIER AIR-WING .FLEET PATCHER ---

	private void OnCarrierFleetOpened(string filePath)
	{
		try
		{
			string globalPath = ProjectSettings.GlobalizePath(filePath);
			_loadedCarrierFleetDoc = XDocument.Load(globalPath);
			_loadedCarrierFleetPath = globalPath;

			RebuildCarrierAirWingUI();
			SwitchRightMode(0);
			WarRoomUX.PlayNotifyFeedback();
		}
		catch (Exception ex)
		{
			AppendAutoLog($"[color=#ff6666]Failed to load carrier .fleet: {ex.Message}[/color]");
		}
	}

	private void RebuildCarrierAirWingUI()
	{
		foreach (Node child in _carrierWingContainer.GetChildren())
		{
			_carrierWingContainer.RemoveChild(child);
			child.QueueFree();
		}

		if (_loadedCarrierFleetDoc == null) return;

		List<CarrierAirWingInfo> carriers = NebulousSaveProcessor.ReadCarrierAirWings(_loadedCarrierFleetDoc);
		_carrierFileLabel.Text = $"Loaded: {Path.GetFileName(_loadedCarrierFleetPath)} ({carriers.Count} carrier(s) with hangars)";

		if (carriers.Count == 0)
		{
			_carrierWingContainer.AddChild(new Godot.Label { Text = "No CraftHangarData modules found in this .fleet file." });
			return;
		}

		foreach (CarrierAirWingInfo carrier in carriers)
		{
			CarrierAirWingInfo localCarrier = carrier;
			PanelContainer subPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			VBoxContainer subBox = new VBoxContainer();
			subBox.AddThemeConstantOverride("separation", 6);
			subPanel.AddChild(subBox);

			Godot.Label cHdr = new Godot.Label
			{
				Text = $"{localCarrier.ShipName} ({localCarrier.HullType}) — {localCarrier.HangarSocketCount} hangar socket(s)"
			};
			cHdr.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
			subBox.AddChild(cHdr);

			Dictionary<string, SpinBox> spinMap = new Dictionary<string, SpinBox>();

			if (localCarrier.CraftGroups.Count == 0)
			{
				subBox.AddChild(new Godot.Label { Text = "  (No stored craft currently in hangars)" });
			}
			else
			{
				foreach (CarrierCraftGroup grp in localCarrier.CraftGroups)
				{
					HBoxContainer row = new HBoxContainer();
					row.AddThemeConstantOverride("separation", 8);

					row.AddChild(new Godot.Label
					{
						Text = $"{grp.DisplayName} (was {grp.CurrentCount}):",
						SizeFlagsHorizontal = SizeFlags.ExpandFill
					});

					SpinBox countSpin = new SpinBox
					{
						MinValue = 0,
						MaxValue = 200,
						Rounded = true,
						Value = grp.CurrentCount,
						CustomMinimumSize = new Vector2(95, 0)
					};
					row.AddChild(countSpin);
					spinMap[grp.RawKey] = countSpin;
					subBox.AddChild(row);
				}
			}

			HBoxContainer btnRow = new HBoxContainer();
			btnRow.AddThemeConstantOverride("separation", 8);

			Button saveDirectBtn = new Button { Text = "Overwrite .fleet", SizeFlagsHorizontal = SizeFlags.ExpandFill };
			saveDirectBtn.Pressed += () =>
			{
				ApplyCarrierPatchAndSave(localCarrier, spinMap, _loadedCarrierFleetPath);
			};

			Button saveAsBtn = new Button { Text = "Save Copy As...", SizeFlagsHorizontal = SizeFlags.ExpandFill };
			saveAsBtn.Pressed += () =>
			{
				Dictionary<string, int> targets = spinMap.ToDictionary(kv => kv.Key, kv => (int)kv.Value.Value);
				string msg = NebulousSaveProcessor.PatchCarrierAirWing(_loadedCarrierFleetDoc, localCarrier.ShipKey, targets);
				AppendAutoLog($"[color=#ffcc55]{localCarrier.ShipName}: {msg}[/color]");
				ApplyDialogStartDir(_carrierFleetSaveDialog, Path.Combine("Saves", "Fleets"));
				_carrierFleetSaveDialog.CurrentFile = Path.GetFileName(_loadedCarrierFleetPath);
				_carrierFleetSaveDialog.PopupCenteredRatio(0.75f);
			};

			btnRow.AddChild(saveDirectBtn);
			btnRow.AddChild(saveAsBtn);
			subBox.AddChild(btnRow);

			_carrierWingContainer.AddChild(subPanel);
		}
	}

	private void ApplyCarrierPatchAndSave(CarrierAirWingInfo carrier, Dictionary<string, SpinBox> spinMap, string targetPath)
	{
		Dictionary<string, int> targets = spinMap.ToDictionary(kv => kv.Key, kv => (int)kv.Value.Value);
		string msg = NebulousSaveProcessor.PatchCarrierAirWing(_loadedCarrierFleetDoc, carrier.ShipKey, targets);
		_loadedCarrierFleetDoc.Save(targetPath);
		AppendAutoLog($"[color=#55ee88]{carrier.ShipName}: {msg} Saved to {Path.GetFileName(targetPath)}.[/color]");
		WarRoomUX.PlayConfirmFeedback();
		RebuildCarrierAirWingUI();
	}

	private void OnCarrierFleetSaved(string filePath)
	{
		if (_loadedCarrierFleetDoc == null) return;
		string globalPath = ProjectSettings.GlobalizePath(filePath);
		_loadedCarrierFleetDoc.Save(globalPath);
		_loadedCarrierFleetPath = globalPath;
		AppendAutoLog($"[color=#55ee88]Saved patched carrier .fleet to: {globalPath}[/color]");
		WarRoomUX.PlayConfirmFeedback();
		RebuildCarrierAirWingUI();
	}

	private void UpdateNebulousPathLabel()
	{
		if (_nebulousPathLabel == null) return;
		_nebulousPathLabel.Text = string.IsNullOrWhiteSpace(_nebulousBaseDir)
			? "Nebulous Folder: Not configured (click 'Nebulous Folder' above for 1-click AutoSave loading)"
			: $"Nebulous Folder: {_nebulousBaseDir}";
		if (_catalogStatusLabel != null)
		{
			_catalogStatusLabel.Text = WarRoomCatalog.GetSummaryText();
			_catalogStatusLabel.AddThemeColorOverride("font_color",
				WarRoomCatalog.IsLoaded ? new Color(0.45f, 0.95f, 0.60f) : new Color(1f, 0.75f, 0.35f));
		}
	}

	private void UpdateAutomationButtons()
	{
		bool hasSave = _currentSave != null;
		_sanitizeBtn.Disabled = !hasSave;
		_exportPersistentBtn.Disabled = !hasSave;
		_copySchemaBtn.Disabled = !hasSave;
	}

	private void AppendAutoLog(string bbcode)
	{
		_automationLog?.AppendText(bbcode + "\n");
	}

	// --- AUTOMATION HANDLERS ---

	private void OnLoadLatestSkirmishSave()
	{
		if (string.IsNullOrWhiteSpace(_nebulousBaseDir))
		{
			AppendAutoLog("[color=#ffaa44]Set your Nebulous game folder first using the 'Nebulous Folder' button.[/color]");
			_nebulousDirDialog.PopupCenteredRatio(0.65f);
			return;
		}

		string skirmishDir = Path.Combine(_nebulousBaseDir, "Saves", "Skirmish");
		if (!Directory.Exists(skirmishDir))
		{
			if (Directory.GetFiles(_nebulousBaseDir, "*.sksave").Length > 0)
				skirmishDir = _nebulousBaseDir;
			else
			{
				AppendAutoLog($"[color=#ff6666]Could not find Saves\\Skirmish inside '{_nebulousBaseDir}'.[/color]");
				return;
			}
		}

		string latest = Directory.GetFiles(skirmishDir, "*.sksave")
			.OrderByDescending(File.GetLastWriteTimeUtc)
			.FirstOrDefault();

		if (string.IsNullOrEmpty(latest))
		{
			AppendAutoLog($"[color=#ffaa44]No .sksave files found in {skirmishDir}.[/color]");
			return;
		}

		LoadXmlFile(latest);
	}

	private void OnRunSanitizer()
	{
		if (_currentSave == null) return;

		SanitizeOptions opts = new SanitizeOptions
		{
			StripCraftHangars = _chkStripHangars.ButtonPressed,
			StripTrackPool = _chkStripTracks.ButtonPressed,
			StripBulkObjects = _chkStripBulk.ButtonPressed,
			StripCamera = _chkStripCamera.ButtonPressed,
			StripScenarioState = _chkStripScenario.ButtonPressed,
			StripMap = _chkStripMap.ButtonPressed,
			ResetElapsedTime = _chkResetTimer.ButtonPressed
		};

		SaveProcessReport r = NebulousSaveProcessor.SanitizeSkirmishSave(_currentSave, opts);

		_searchMatches.Clear();
		_searchIndex = -1;
		_lastSearchQuery = "";
		_searchStatusLabel.Text = "";

		RebuildLazyTree();
		RebuildDebriefView();
		SwitchRightMode(0);

		AppendAutoLog($"\n[b]--- SANITIZE COMPLETE ({r.NodesBefore:N0} → {r.NodesAfter:N0} XML nodes) ---[/b]");
		AppendAutoLog($"- Players tracked: [b]{r.PlayerCount}[/b]");
		if (r.TrackPoolNodesRemoved > 0) AppendAutoLog($"- Stripped <TrackPoolState> ({r.TrackPoolNodesRemoved:N0} nodes removed).");
		if (r.BulkObjectNodesRemoved > 0) AppendAutoLog($"- Stripped <BulkObjects> ({r.BulkObjectNodesRemoved:N0} nodes removed).");
		if (r.CameraStripped) AppendAutoLog("- Stripped <Camera>.");
		if (r.ScenarioStripped) AppendAutoLog("- Stripped <ScenarioState>.");
		if (r.MapStripped) AppendAutoLog("- Stripped .");
		if (r.TimerReset) AppendAutoLog("- Reset <ElapsedTime> to 0.");

		if (r.HangarsStripped > 0)
		{
			AppendAutoLog($"[color=#55ee88]- Stripped {r.HangarsStripped} <StateElement PolyType=\"CraftHangarState\"> block(s):[/color]");
			foreach (HangarExtractEntry h in r.ExtractedHangars)
			{
				AppendAutoLog($"    [color=#ffcc55]{h.ParentContext}[/color] — {h.Summary}");
			}
		}
		else if (opts.StripCraftHangars)
		{
			AppendAutoLog("[color=#8ca4bc]- No CraftHangarState blocks present in this save.[/color]");
		}

		WarRoomUX.PlayResearchFeedback();
	}

	private void OnExportPersistentSave()
	{
		if (_currentSave == null) return;

		ApplyDialogStartDir(_saveFileDialog, Path.Combine("Saves", "Skirmish"));
		_saveFileDialog.CurrentFile = "PersistentFleet.save";
		_saveFileDialog.PopupCenteredRatio(0.75f);
	}

	private void OnCopyCompactSchema()
	{
		if (_currentSave == null) return;
		string schema = NebulousSaveProcessor.ExtractCompactSchema(_currentSave);
		DisplayServer.ClipboardSet(schema);
		AppendAutoLog("[color=#55ddff]Copied compact Ship & Hangar XML schema to clipboard![/color]");
		WarRoomUX.PlayConfirmFeedback();
	}

	private void OnFleetFileSelected(string filePath)
	{
		try
		{
			string globalPath = ProjectSettings.GlobalizePath(filePath);
			XDocument fleetDoc = XDocument.Load(globalPath);

			DashboardUI dash = FindDashboardUI();
			List<ShipClassDef> classes = dash?.GetActiveLedger()?.ShipClasses;

			FleetImportResult result = NebulousSaveProcessor.ParseFleetFile(fleetDoc, classes);
			if (result == null)
			{
				AppendAutoLog("[color=#ff6666]Selected file is not a valid Nebulous <Fleet> XML.[/color]");
				return;
			}

			_pendingFleetImport = result;
			_confirmFleetImportBtn.Visible = true;
			_confirmFleetImportBtn.Text = $"+ Import '{result.ParsedFleet.Name}' ({result.ParsedFleet.Ships.Count} ships) into Campaign Dashboard";
			SwitchRightMode(0);

			AppendAutoLog($"\n[b]--- .FLEET PREVIEW: {result.ParsedFleet.Name} ---[/b]");
			AppendAutoLog($"Faction: [b]{result.FactionKey}[/b]  |  Points: [b]{result.TotalPoints}[/b]  |  Ships: [b]{result.ParsedFleet.Ships.Count}[/b]");
			foreach (string line in result.ShipLines)
				AppendAutoLog($"- {line}");

			if (result.CraftTemplateLines.Count > 0)
			{
				AppendAutoLog("[b]Craft Templates:[/b]");
				foreach (string tplLine in result.CraftTemplateLines)
					AppendAutoLog($"  • {tplLine}");
			}

			if (result.HasCarriersOrCraft)
				AppendAutoLog("[color=#ffcc55]Note: Carrier detected — use the Carrier Air-Wing Sync tool above to track strike craft losses.[/color]");

			WarRoomUX.PlayNotifyFeedback();
		}
		catch (Exception ex)
		{
			AppendAutoLog($"[color=#ff6666]Failed to parse .fleet file: {ex.Message}[/color]");
		}
	}

	private void OnConfirmFleetImport()
	{
		if (_pendingFleetImport?.ParsedFleet == null) return;

		DashboardUI dash = FindDashboardUI();
		if (dash == null)
		{
			AppendAutoLog("[color=#ff6666]Could not locate Campaign Dashboard to import fleet.[/color]");
			return;
		}

		Fleet fleet = _pendingFleetImport.ParsedFleet;
		string msg = $"Imported .fleet '{fleet.Name}' ({fleet.Ships.Count} ships, {_pendingFleetImport.TotalPoints} pts).";
		dash.ImportFleetFromXml(fleet, msg);

		AppendAutoLog($"[color=#55ee88]{msg} Added to Campaign Dashboard & synced![/color]");
		_pendingFleetImport = null;
		_confirmFleetImportBtn.Visible = false;
	}

	private DashboardUI FindDashboardUI()
	{
		TabContainer tabs = GetNodeOrNull<TabContainer>("TabContainer");
		if (tabs == null) return null;
		foreach (Node child in tabs.GetChildren())
		{
			if (child is DashboardUI d) return d;
		}
		return null;
	}

	// --- FILE LOAD / SAVE & LAZY TREE ENGINE ---

	private void SaveXmlFile(string filePath)
	{
		if (_currentSave == null) return;
		string globalPath = ProjectSettings.GlobalizePath(filePath);
		_currentSave.Save(globalPath);
		AppendAutoLog($"[color=#55ee88]Exported XML cleanly to: {globalPath}[/color]");
		WarRoomUX.PlayConfirmFeedback();
	}

	public void LoadXmlFile(string filePath)
	{
		try
		{
			string globalPath = ProjectSettings.GlobalizePath(filePath);
			_currentSave = XDocument.Load(globalPath);
			_currentFilePath = globalPath;
			_searchMatches.Clear();
			_searchIndex = -1;
			_lastSearchQuery = "";
			_searchStatusLabel.Text = "";

			RebuildLazyTree();
			RebuildDebriefView();

			int totalNodes = _currentSave.Descendants().Count();
			int hangarCount = _currentSave.Descendants().Count(NebulousSaveProcessor.IsCraftHangarStateElement);
			_loadedFileLabel.Text = $"Active XML: {Path.GetFileName(globalPath)} ({totalNodes:N0} nodes)";

			AppendAutoLog($"\n[color=#55ddff]Loaded '{Path.GetFileName(globalPath)}' ({totalNodes:N0} XML nodes).[/color]");
			if (hangarCount > 0)
				AppendAutoLog($"[color=#ffcc55]Detected {hangarCount} CraftHangarState block(s) — ready to extract & strip.[/color]");

			UpdateAutomationButtons();
			WarRoomUX.PlayNotifyFeedback();
		}
		catch (Exception e)
		{
			AppendAutoLog($"[color=#ff6666]Failed to load XML: {e.Message}[/color]");
			GD.PrintErr($"Failed to load XML: {e.Message}");
		}
	}

	private void RebuildLazyTree()
	{
		_xmlTree.Clear();
		_nodeMap.Clear();
		_unloadedParents.Clear();

		TreeItem rootItem = _xmlTree.CreateItem();
		_xmlTree.HideRoot = true;

		if (_currentSave?.Root != null)
		{
			TreeItem top = CreateLazyTreeNode(_currentSave.Root, rootItem);
			if (top != null)
			{
				top.Collapsed = false;
				EnsureChildrenPopulated(top);

				TreeItem firstChild = top.GetFirstChild();
				if (firstChild != null && firstChild.GetNext() == null && _unloadedParents.Contains(firstChild))
				{
					firstChild.Collapsed = false;
					EnsureChildrenPopulated(firstChild);
				}
			}
		}
	}

	private TreeItem CreateLazyTreeNode(XElement xmlElement, TreeItem parentTreeItem)
	{
		TreeItem item = _xmlTree.CreateItem(parentTreeItem);
		if (item == null) return null;

		_nodeMap[item] = xmlElement;

		if (xmlElement.HasElements)
		{
			int count = xmlElement.Elements().Count();
			string poly = xmlElement.Attribute("PolyType")?.Value;
			string label = string.IsNullOrEmpty(poly)
				? $"{xmlElement.Name.LocalName} ({count})"
				: $"{xmlElement.Name.LocalName} [{poly}] ({count})";
			item.SetText(0, label);
			item.Collapsed = true;

			TreeItem placeholder = _xmlTree.CreateItem(item);
			if (placeholder != null) placeholder.SetText(0, "...");
			_unloadedParents.Add(item);
		}
		else
		{
			string displayValue = string.IsNullOrEmpty(xmlElement.Value) ? "EMPTY" : xmlElement.Value;
			item.SetText(0, $"{xmlElement.Name.LocalName}: {displayValue}");
		}

		return item;
	}

	private void EnsureChildrenPopulated(TreeItem item)
	{
		if (item == null || !IsInstanceValid(item)) return;
		if (!_unloadedParents.Contains(item)) return;
		if (!_nodeMap.TryGetValue(item, out XElement el)) return;

		TreeItem child = item.GetFirstChild();
		while (child != null)
		{
			TreeItem next = child.GetNext();
			child.Free();
			child = next;
		}

		bool allCreated = true;
		foreach (XElement sub in el.Elements())
		{
			if (CreateLazyTreeNode(sub, item) == null)
			{
				allCreated = false;
				break;
			}
		}

		if (allCreated) _unloadedParents.Remove(item);
	}

	private void OnTreeItemCollapsed(TreeItem item)
	{
		if (item != null && !item.Collapsed && _unloadedParents.Contains(item))
		{
			Callable.From(() =>
			{
				if (IsInstanceValid(item) && !item.Collapsed)
					EnsureChildrenPopulated(item);
			}).CallDeferred();
		}
	}

	// --- XML SEARCH & JUMP ---

	private void OnSearchNext()
	{
		if (_currentSave?.Root == null) return;
		string query = _searchInput.Text.Trim();
		if (string.IsNullOrEmpty(query))
		{
			_searchStatusLabel.Text = "";
			return;
		}

		if (_searchIndex < 0 || _searchMatches.Count == 0 || !string.Equals(_lastSearchQuery, query, StringComparison.OrdinalIgnoreCase))
		{
			_lastSearchQuery = query;
			_searchMatches = _currentSave.Descendants()
				.Where(e =>
					e.Name.LocalName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
					e.Attributes().Any(a => a.Value.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
					(!e.HasElements && e.Value.Contains(query, StringComparison.OrdinalIgnoreCase)))
				.Take(250)
				.ToList();
			_searchIndex = -1;
		}

		if (_searchMatches.Count == 0)
		{
			_searchStatusLabel.Text = "0 matches";
			_searchStatusLabel.AddThemeColorOverride("font_color", new Color(1f, 0.55f, 0.45f));
			return;
		}

		_searchIndex = (_searchIndex + 1) % _searchMatches.Count;
		_searchStatusLabel.Text = $"{_searchIndex + 1}/{_searchMatches.Count}";
		_searchStatusLabel.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);

		XElement match = _searchMatches[_searchIndex];
		Callable.From(() => RevealAndSelectElement(match)).CallDeferred();
	}

	private void RevealAndSelectElement(XElement target)
	{
		if (target == null) return;

		List<XElement> chain = target.AncestorsAndSelf().Reverse().ToList();
		TreeItem current = _xmlTree.GetRoot()?.GetFirstChild();

		for (int i = 0; i < chain.Count && current != null; i++)
		{
			if (i == 0)
			{
				if (!_nodeMap.TryGetValue(current, out XElement rootEl) || !ReferenceEquals(rootEl, chain[0]))
					return;
			}

			if (i == chain.Count - 1)
			{
				current.Select(0);
				_xmlTree.ScrollToItem(current, true);
				PopulateManualInspector(current);
				return;
			}

			current.Collapsed = false;
			EnsureChildrenPopulated(current);

			XElement nextTarget = chain[i + 1];
			TreeItem nextItem = null;
			TreeItem probe = current.GetFirstChild();
			while (probe != null)
			{
				if (_nodeMap.TryGetValue(probe, out XElement probeEl) && ReferenceEquals(probeEl, nextTarget))
				{
					nextItem = probe;
					break;
				}
				probe = probe.GetNext();
			}
			current = nextItem;
		}
	}

	// --- MANUAL XML NODE INSPECTOR ---

	private void OnTreeItemSelected()
	{
		TreeItem selected = _xmlTree.GetSelected();
		if (selected == null || !_nodeMap.ContainsKey(selected)) return;
		PopulateManualInspector(selected);
	}

	private void PopulateManualInspector(TreeItem selected)
	{
		if (selected == null || !_nodeMap.TryGetValue(selected, out XElement xmlNode)) return;

		SwitchRightMode(2);

		foreach (Node child in _inspector.GetChildren())
			child.QueueFree();

		if (!xmlNode.HasElements)
		{
			HBoxContainer row = new HBoxContainer();
			row.AddChild(new Godot.Label { Text = xmlNode.Name.LocalName + ": " });

			LineEdit valueEdit = new LineEdit { Text = xmlNode.Value, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
			valueEdit.TextChanged += (newText) =>
			{
				xmlNode.Value = newText;
				selected.SetText(0, $"{xmlNode.Name.LocalName}: {newText}");
			};

			row.AddChild(valueEdit);
			_inspector.AddChild(row);
		}
		else
		{
			string poly = xmlNode.Attribute("PolyType")?.Value;
			string hdr = string.IsNullOrEmpty(poly)
				? $"<{xmlNode.Name.LocalName}>  ({xmlNode.Elements().Count()} direct children)"
				: $"<{xmlNode.Name.LocalName} PolyType=\"{poly}\">  ({xmlNode.Elements().Count()} direct children)";
			Godot.Label headerLbl = new Godot.Label { Text = hdr };
			headerLbl.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
			_inspector.AddChild(headerLbl);
		}

		_inspector.AddChild(new HSeparator { CustomMinimumSize = new Vector2(0, 10) });

		HBoxContainer clipboardRow = new HBoxContainer();
		Button copyBtn = new Button { Text = "Copy Branch" };
		copyBtn.Pressed += () =>
		{
			_clipboardNode = new XElement(xmlNode);
			PopulateManualInspector(selected);
		};
		clipboardRow.AddChild(copyBtn);

		if (_clipboardNode != null)
		{
			Button pasteBtn = new Button { Text = $"Paste '{_clipboardNode.Name.LocalName}' Here" };
			pasteBtn.Modulate = new Color(0.5f, 1f, 0.5f);
			pasteBtn.Pressed += () =>
			{
				EnsureChildrenPopulated(selected);
				XElement newPastedNode = new XElement(_clipboardNode);
				xmlNode.Add(newPastedNode);
				selected.SetText(0, $"{xmlNode.Name.LocalName} ({xmlNode.Elements().Count()})");
				CreateLazyTreeNode(newPastedNode, selected);
				selected.Collapsed = false;
			};
			clipboardRow.AddChild(pasteBtn);
		}
		_inspector.AddChild(clipboardRow);

		_inspector.AddChild(new HSeparator { CustomMinimumSize = new Vector2(0, 10) });

		_inspector.AddChild(new Godot.Label { Text = "Add New Child Node:" });

		HBoxContainer addRow = new HBoxContainer();
		LineEdit newNameEdit = new LineEdit { PlaceholderText = "Tag Name", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		LineEdit newValueEdit = new LineEdit { PlaceholderText = "Value (Optional)", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		Button addBtn = new Button { Text = "Add" };

		addRow.AddChild(newNameEdit);
		addRow.AddChild(newValueEdit);
		addRow.AddChild(addBtn);
		_inspector.AddChild(addRow);

		addBtn.Pressed += () =>
		{
			string tagName = newNameEdit.Text.Trim();
			if (string.IsNullOrEmpty(tagName) || tagName.Contains(" "))
			{
				GD.PrintErr("Invalid XML Tag Name! Cannot be empty or contain spaces.");
				return;
			}

			try
			{
				EnsureChildrenPopulated(selected);
				XElement newElement = string.IsNullOrEmpty(newValueEdit.Text)
					? new XElement(tagName)
					: new XElement(tagName, newValueEdit.Text);

				xmlNode.Add(newElement);
				selected.SetText(0, $"{xmlNode.Name.LocalName} ({xmlNode.Elements().Count()})");
				CreateLazyTreeNode(newElement, selected);
				selected.Collapsed = false;

				newNameEdit.Text = "";
				newValueEdit.Text = "";
			}
			catch (System.Xml.XmlException ex)
			{
				GD.PrintErr($"XML Error: {ex.Message}");
			}
		};

		_inspector.AddChild(new HSeparator { CustomMinimumSize = new Vector2(0, 20) });

		Button deleteBtn = new Button { Text = "Delete This XML Node" };
		deleteBtn.Modulate = new Color(1, 0.3f, 0.3f);

		deleteBtn.Pressed += () =>
		{
			if (xmlNode.Parent == null) return;

			TreeItem parentTreeItem = selected.GetParent();
			xmlNode.Remove();

			if (parentTreeItem != null && _nodeMap.TryGetValue(parentTreeItem, out XElement parentXml))
			{
				if (!parentXml.HasElements)
				{
					string displayVal = string.IsNullOrEmpty(parentXml.Value) ? "EMPTY" : parentXml.Value;
					parentTreeItem.SetText(0, $"{parentXml.Name.LocalName}: {displayVal}");
				}
				else
				{
					parentTreeItem.SetText(0, $"{parentXml.Name.LocalName} ({parentXml.Elements().Count()})");
				}
			}

			_nodeMap.Remove(selected);
			_unloadedParents.Remove(selected);
			selected.Free();

			foreach (Node child in _inspector.GetChildren())
				child.QueueFree();
		};

		_inspector.AddChild(deleteBtn);
	}
}
