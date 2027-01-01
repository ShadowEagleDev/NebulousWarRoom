using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;

public partial class DashboardUI : Control
{
	private CampaignLedger _activeLedger;

	// --- THE BLUEPRINTS ---
	private PackedScene _fleetCardScene;
	private PackedScene _stationCardScene;

	// --- TOP BAR UI ---
	private Godot.Label _cycleLabel;
	private SpinBox _cycleSpinBox;
	private Button _undoBtn;
	private Button _advanceBtn;
	private Button _saveBtn;
	private Button _loadBtn;
	private Button _settingsBtn;
	private Button _rulesBtn;
	private CampaignRulesModal _rulesModal;
	private FleetEngineeringModal _engineeringModal;
	private UnknownClassResolverModal _unknownClassModal;
	private Button _bureauBtn;
	private BureauModal _bureauModal;
	private BureauAlertOverlay _bureauOverlay;
	private Button _langBtn;
	private Button _transferBtn;
	private Button _tradesBtn;
	private Button _startBattleBtn;
	private BattleResolverOverlay _battleOverlay;
	private ConfirmationDialog _startBattlePrompt;
	private LineEdit _battleTitleInput;
	private CheckBox _battleShareSaveCheck;
	private LineEdit _battleSavePathInput;
	private Button _battleSaveBrowseBtn;
	private FileDialog _battleSaveBrowseDialog;
	private SaveDistributionModal _saveDistModal;
	private Button _commsBtn;

	private Godot.Label _creditsLabel;
	private SpinBox _creditsSpinBox;
	private Godot.Label _rpLabel;
	private SpinBox _rpSpinBox;
	private Godot.Label _roleBadgeLabel;

	// --- MAIN CONTAINERS & DIALOGS ---
	private FlowContainer _cardsContainer;
	private FileDialog _loadDialog;
	private FileDialog _saveDialog;
	private ConfirmationDialog _clearLogDialog;
	private Control _stationCreatorRow;
	private Control _fleetCreatorRow;

	// --- CREATOR PANEL ---
	private LineEdit _stationNameInput;
	private LineEdit _fleetNameInput;
	private RichTextLabel _historyLog;

	// --- MODALS & TABS ---
	private FleetEditorModal _fleetModal;
	private StationEditorModal _stationModal;
	private SettingsModal _settingsModal;
	private TransferModal _transferModal;
	private TechTreeTab _techTreeTab;
	private LoginOverlay _loginOverlay;
	private AccountManagerModal _accountModal;
	private TradeReviewModal _tradeReviewModal;

	// --- UNDO STACK ---
	private readonly List<string> _undoHistory = new List<string>();
	private string _pendingTransferSnapshot;
	private const int MaxUndoSteps = 25;

	public override void _Ready()
	{
		_activeLedger = new CampaignLedger();

		_fleetCardScene = GD.Load<PackedScene>(ScenePaths.FleetCard);
		_stationCardScene = GD.Load<PackedScene>(ScenePaths.StationCard);

		_cycleLabel = GetNode<Godot.Label>("VBoxContainer/HBoxContainer/CycleLabel");
		_creditsLabel = GetNode<Godot.Label>("VBoxContainer/HBoxContainer2/CreditsLabel");
		_rpLabel = GetNode<Godot.Label>("VBoxContainer/HBoxContainer2/RPLabel");

		_advanceBtn = GetNode<Button>("VBoxContainer/HBoxContainer/AdvanceButton");
		_saveBtn = GetNode<Button>("VBoxContainer/HBoxContainer/SaveCampaignButton");
		_loadBtn = GetNode<Button>("VBoxContainer/HBoxContainer/LoadCampaignButton");
		_settingsBtn = GetNode<Button>("VBoxContainer/HBoxContainer/SettingsBtn");
		_transferBtn = GetNode<Button>("VBoxContainer/HBoxContainer/TransferBtn");

		SetupCycleAndUndoControls(_advanceBtn);
		SetupResourceEditControls();
		SetupCommsControls();

		_cardsContainer = GetNode<FlowContainer>("VBoxContainer/HSplitContainer/ScrollContainer/CardsContainer");
		_loadDialog = GetNode<FileDialog>("CpgnLoadDialog");
		_saveDialog = GetNode<FileDialog>("CpgnSaveDialog");

		_stationCreatorRow = GetNode<Control>("VBoxContainer/HSplitContainer/VBoxContainer/HBoxContainer");
		_stationNameInput = GetNode<LineEdit>("VBoxContainer/HSplitContainer/VBoxContainer/HBoxContainer/StationNameInput");
		Button addStationBtn = GetNode<Button>("VBoxContainer/HSplitContainer/VBoxContainer/HBoxContainer/AddStationBtn");

		_fleetCreatorRow = GetNode<Control>("VBoxContainer/HSplitContainer/VBoxContainer/HBoxContainer2");
		_fleetNameInput = GetNode<LineEdit>("VBoxContainer/HSplitContainer/VBoxContainer/HBoxContainer2/FleetNameInput");
		Button addFleetBtn = GetNode<Button>("VBoxContainer/HSplitContainer/VBoxContainer/HBoxContainer2/AddFleetBtn");

		_historyLog = GetNode<RichTextLabel>("VBoxContainer/HSplitContainer/VBoxContainer/HistoryLog");
		_historyLog.ScrollFollowing = true;
		_historyLog.Text = "[b]Campaign initialized.[/b]\n";
		SetupHistoryHeader();

		_fleetModal = GetNode<FleetEditorModal>("FleetEditorModal");
		_stationModal = GetNode<StationEditorModal>("StationEditorModal");
		_settingsModal = GetNode<SettingsModal>("SettingsModal");
		_transferModal = GetNode<TransferModal>("TransferModal");

		// --- WIRE MAIN BUTTONS ---
		if (_advanceBtn != null) _advanceBtn.Pressed += OnAdvanceCycle;
		if (addStationBtn != null) addStationBtn.Pressed += OnAddStation;
		if (addFleetBtn != null) addFleetBtn.Pressed += OnAddFleet;

		if (_saveBtn != null) _saveBtn.Pressed += () => _saveDialog.PopupCenteredRatio(0.7f);
		if (_loadBtn != null) _loadBtn.Pressed += () => _loadDialog.PopupCenteredRatio(0.7f);

		_saveDialog.FileSelected += (path) => CpgnSaveManager.SaveCampaign(_activeLedger, path);
		_loadDialog.FileSelected += (path) =>
		{
			_activeLedger = CpgnSaveManager.LoadCampaign(path);
			_undoHistory.Clear();
			_historyLog.AppendText($"[color=gray]Loaded campaign at Cycle {_activeLedger.CurrentCycle}.[/color]\n");
			NetworkManager.Instance?.BroadcastCampaignLoaded(_activeLedger);
			RefreshUI();
		};

		// --- WIRE SETTINGS MODAL ---
		_settingsBtn.Pressed += () =>
		{
			_settingsModal.SetupModal(_activeLedger.ShipClasses);
			_settingsModal.Visible = true;
		};
		_settingsModal.OnCancelRequested += () => _settingsModal.Visible = false;
		_settingsModal.OnSaveRequested += (updatedClasses) =>
		{
			SaveUndoSnapshot();
			_activeLedger.ShipClasses = updatedClasses;
			_settingsModal.Visible = false;
			SyncAndRefresh();
		};

		// --- WIRE FLEET MODAL ---
		_fleetModal.OnCancelRequested += () => _fleetModal.Visible = false;
		_fleetModal.OnSaveRequested += (oldFleet, newFleet) =>
		{
			_fleetModal.Visible = false;

			if (NetworkManager.Instance != null && NetworkManager.Instance.IsClient)
			{
				List<ShipLoadoutEntry> updates = new List<ShipLoadoutEntry>();
				for (int i = 0; i < newFleet.Ships.Count; i++)
				{
					updates.Add(new ShipLoadoutEntry
					{
						Index = i,
						ShipName = newFleet.Ships[i].Name,
						AmmoLoad = newFleet.Ships[i].AmmoLoad ?? ""
					});
				}
				NetworkManager.Instance.RequestUpdateFleetLoadouts(oldFleet.Name, updates);
				return;
			}

			SaveUndoSnapshot();
			int index = _activeLedger.Fleets.FindIndex(f => f == oldFleet || f.Name == oldFleet.Name);
			if (index != -1) _activeLedger.Fleets[index] = newFleet;
			SyncAndRefresh();
		};
		_fleetModal.OnDeleteFleetRequested += (fleet) =>
		{
			SaveUndoSnapshot();
			_activeLedger.Fleets.Remove(fleet);
			_fleetModal.Visible = false;
			SyncAndRefresh();
		};

		// --- WIRE STATION MODAL ---
		_stationModal.OnCancelRequested += () => _stationModal.Visible = false;
		_stationModal.OnSaveRequested += (oldStation, newStation) =>
		{
			SaveUndoSnapshot();
			int index = _activeLedger.Stations.FindIndex(s => s == oldStation || s.Name == oldStation.Name);
			if (index != -1) _activeLedger.Stations[index] = newStation;
			_stationModal.Visible = false;
			SyncAndRefresh();
		};
		_stationModal.OnDeleteStationRequested += (station) =>
		{
			SaveUndoSnapshot();
			_activeLedger.Stations.Remove(station);
			_stationModal.Visible = false;
			SyncAndRefresh();
		};

		// --- WIRE TRANSFER MODAL ---
		_transferBtn.Pressed += () =>
		{
			_pendingTransferSnapshot = JsonSerializer.Serialize(_activeLedger);
			_transferModal.SetupModal(_activeLedger);
			_transferModal.Visible = true;
		};
		_transferModal.OnCancelRequested += () =>
		{
			_pendingTransferSnapshot = null;
			_transferModal.Visible = false;
		};
		_transferModal.OnTransferComplete += () =>
		{
			if (!string.IsNullOrEmpty(_pendingTransferSnapshot))
			{
				PushUndoSnapshot(_pendingTransferSnapshot);
				_pendingTransferSnapshot = null;
			}
			_transferModal.Visible = false;
			SyncAndRefresh();
		};

		Callable.From(SetupTechTreeTab).CallDeferred();
		Callable.From(SetupMultiplayerUI).CallDeferred();
		RefreshUI();
	}

	private void SetupResourceEditControls()
	{
		Node statusBar = _creditsLabel.GetParent();

		_creditsSpinBox = new SpinBox
		{
			MinValue = 0,
			MaxValue = 999999999,
			Step = 100,
			Rounded = true,
			CustomMinimumSize = new Vector2(120, 0)
		};
		_creditsSpinBox.ValueChanged += (val) =>
		{
			_activeLedger.GlobalCredits = (int)val;
			NetworkManager.Instance?.BroadcastLedger(_activeLedger, emitDiffNotifications: false);
		};
		statusBar.AddChild(_creditsSpinBox);
		statusBar.MoveChild(_creditsSpinBox, _creditsLabel.GetIndex() + 1);

		_rpSpinBox = new SpinBox
		{
			MinValue = 0,
			MaxValue = 9999999,
			Step = 5,
			Rounded = true,
			CustomMinimumSize = new Vector2(96, 0)
		};
		_rpSpinBox.ValueChanged += (val) =>
		{
			_activeLedger.GlobalRP = (int)val;
			_techTreeTab?.Refresh(_activeLedger);
			NetworkManager.Instance?.BroadcastLedger(_activeLedger, emitDiffNotifications: false);
		};
		statusBar.AddChild(_rpSpinBox);
		statusBar.MoveChild(_rpSpinBox, _rpLabel.GetIndex() + 1);
	}

	private void SetupCommsControls()
	{
		Node topBar = _cycleLabel.GetParent();

		_rulesBtn = new Button
		{
			Name = "RulesBtn",
			Text = "Campaign Rules"
		};
		_rulesBtn.Pressed += () =>
		{
			bool isGm = NetworkManager.Instance == null || NetworkManager.Instance.IsGameMaster;
			_rulesModal?.OpenModal(_activeLedger.Rules, isGm);
		};
		topBar.AddChild(_rulesBtn);

		_bureauBtn = new Button
		{
			Name = "BureauBtn",
			Text = "Bureau"
		};
		_bureauBtn.Pressed += () =>
		{
			bool isGm = NetworkManager.Instance == null || NetworkManager.Instance.IsGameMaster;
			_bureauModal?.OpenModal(_activeLedger, NetworkManager.Instance?.LocalAccount, isGm);
			UpdateBureauBadge();
		};
		topBar.AddChild(_bureauBtn);

		_startBattleBtn = new Button
		{
			Name = "StartBattleBtn",
			Text = "⚔ Start Battle"
		};
		_startBattleBtn.AddThemeColorOverride("font_color", new Color(1f, 0.48f, 0.42f));
		_startBattleBtn.Pressed += OnOpenStartBattlePrompt;
		topBar.AddChild(_startBattleBtn);

		_tradesBtn = new Button
		{
			Name = "TradesBtn",
			Text = "Trades (0)",
			Visible = false
		};
		_tradesBtn.Pressed += () => _tradeReviewModal?.OpenInbox();
		topBar.AddChild(_tradesBtn);

		_commsBtn = new Button
		{
			Name = "CommsBtn",
			Text = "Comms / Accounts"
		};
		_commsBtn.Pressed += OnCommsPressed;
		topBar.AddChild(_commsBtn);

		// Compact labels with full tooltips so everything stays on one clean row at 1600px
		if (_saveBtn != null) { _saveBtn.Text = "Save"; _saveBtn.TooltipText = "Save Campaign (.cpgn)"; }
		if (_loadBtn != null) { _loadBtn.Text = "Load"; _loadBtn.TooltipText = "Load Campaign (.cpgn)"; }
		if (_settingsBtn != null) { _settingsBtn.Text = "Ship Classes"; _settingsBtn.TooltipText = "Configure Ship Classes & Cargo Limits"; }
		if (_transferBtn != null) { _transferBtn.Text = "Logistics"; _transferBtn.TooltipText = "Logistics Transfer & Trade Requests"; }
		if (_rulesBtn != null) { _rulesBtn.Text = "Rules"; _rulesBtn.TooltipText = "Campaign Rules & Balance Config"; }
		if (_bureauBtn != null) { _bureauBtn.Text = "Bureau"; _bureauBtn.TooltipText = "Official Dispatches, Rubber Stamps & Galactic News"; }
		if (_commsBtn != null) { _commsBtn.Text = "Comms"; _commsBtn.TooltipText = "Multiplayer Server & Commander Accounts"; }

		_langBtn = new Button
		{
			Name = "LangBtn",
			Text = WarRoomLoc.IsRussian ? "RU" : "EN",
			CustomMinimumSize = new Vector2(46, 0),
			TooltipText = "Switch interface language (EN / RU)"
		};
		_langBtn.SetMeta("_loc_skip", true);
		_langBtn.Pressed += () => WarRoomLoc.ToggleLanguage();
		topBar.AddChild(_langBtn);

		WarRoomLoc.EnsureAttached(GetTree());
		WarRoomLoc.OnLanguageChanged += UpdateDashboardLangButton;
		UpdateDashboardLangButton();

		ConvertTopBarToWrappingFlow(topBar);

		Node statusBar = _rpLabel.GetParent();
		_roleBadgeLabel = new Godot.Label
		{
			Text = "",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			HorizontalAlignment = HorizontalAlignment.Right
		};
		statusBar.AddChild(_roleBadgeLabel);
	}

	private static void ConvertTopBarToWrappingFlow(Node oldTopBar)
	{
		Node parent = oldTopBar?.GetParent();
		if (parent == null) return;

		int idx = oldTopBar.GetIndex();
		HFlowContainer flow = new HFlowContainer
		{
			Name = "TopToolbarFlow",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		flow.AddThemeConstantOverride("h_separation", 6);
		flow.AddThemeConstantOverride("v_separation", 6);

		// Move all toolbar controls into the wrapping flow container
		foreach (Node child in oldTopBar.GetChildren())
		{
			oldTopBar.RemoveChild(child);
			flow.AddChild(child);
		}

		parent.AddChild(flow);
		parent.MoveChild(flow, idx);
		parent.RemoveChild(oldTopBar);
		oldTopBar.QueueFree();
	}

	private void SetupMultiplayerUI()
	{
		if (NetworkManager.Instance == null)
		{
			GD.PrintErr("NetworkManager Autoload not found!");
			return;
		}

		NetworkManager.Instance.LedgerProvider = () => _activeLedger;
		NetworkManager.Instance.OnBeforeHostMutation += SaveUndoSnapshot;
		NetworkManager.Instance.OnHostLedgerMutated += SyncAndRefresh;
		NetworkManager.Instance.OnSessionChanged += ApplyRolePermissions;
		NetworkManager.Instance.OnPeersChanged += UpdateCommsBadge;
		NetworkManager.Instance.OnPendingTradesChanged += UpdateTradesBadge;
		NetworkManager.Instance.OnLogMessage += (msg) => _historyLog.AppendText(msg + "\n");

		NetworkManager.Instance.OnLedgerReceived += (json) =>
		{
			_activeLedger = JsonSerializer.Deserialize<CampaignLedger>(json);
			RefreshUI();
		};

		NetworkManager.Instance.OnCycleReportReceived += (lines, hasWarning) =>
		{
			foreach (string line in lines)
				_historyLog.AppendText(line + "\n");

			WarRoomUX.TriggerTurnFeedback(hasWarning);
			WarRoomUX.PulseControl(_cycleSpinBox, hasWarning ? new Color(1f, 0.55f, 0.35f) : new Color(0.4f, 0.95f, 1f));
		};

		NetworkManager.Instance.OnServerNotification += (bbcode, soundType) =>
		{
			_historyLog.AppendText(bbcode + "\n");
			switch (soundType)
			{
				case "join": WarRoomUX.PlayPeerJoined(); break;
				case "research": WarRoomUX.PlayResearchFeedback(); break;
				case "undo":
					WarRoomUX.PlayUndoFeedback();
					WarRoomUX.PulseControl(_cycleSpinBox, new Color(1f, 0.8f, 0.35f));
					break;
				case "confirm": WarRoomUX.PlayConfirmFeedback(); break;
				case "cancel": WarRoomUX.PlayCancelFeedback(); break;
				case "alert": WarRoomUX.PlayAlertFeedback(); break;
				default: WarRoomUX.PlayNotifyFeedback(); break;
			}
		};

		NetworkManager.Instance.OnActionFeedback += (ok, msg) =>
		{
			string color = ok ? "#55ee88" : "#ff6666";
			_historyLog.AppendText($"[color={color}]{msg}[/color]\n");
			if (ok) WarRoomUX.PlayResearchFeedback();
			else WarRoomUX.PlayAlertFeedback();
		};

		Node sceneRoot = GetTree().CurrentScene;

		_accountModal = new AccountManagerModal();
		_accountModal.OnAccountsUpdated += () => NetworkManager.Instance.BroadcastLedger(_activeLedger, emitDiffNotifications: false);
		sceneRoot.AddChild(_accountModal);

		_tradeReviewModal = new TradeReviewModal();
		sceneRoot.AddChild(_tradeReviewModal);

		_rulesModal = new CampaignRulesModal();
		_rulesModal.OnRulesSaved += (updatedRules) =>
		{
			SaveUndoSnapshot();
			_activeLedger.Rules = updatedRules;
			_historyLog.AppendText("[color=#55ddff]Updated Campaign Rules configuration.[/color]\n");
			WarRoomUX.PlayConfirmFeedback();
			SyncAndRefresh();
		};
		sceneRoot.AddChild(_rulesModal);

		_engineeringModal = new FleetEngineeringModal();
		sceneRoot.AddChild(_engineeringModal);

		_unknownClassModal = new UnknownClassResolverModal();
		sceneRoot.AddChild(_unknownClassModal);

		UnknownClassResolverModal.RequestResolve = (ships, onDone) =>
		{
			if (ships == null || ships.Count == 0)
			{
				onDone?.Invoke();
				return;
			}
			_unknownClassModal?.OpenIfNeeded(ships, _activeLedger, (addedClasses, reassignedCount) =>
			{
				if (addedClasses > 0 || reassignedCount > 0)
				{
					_historyLog.AppendText($"[color=#55ddff]- Resolved imported ship classes ({addedClasses} added to ruleset, {reassignedCount} reassigned).[/color]\n");
					SyncAndRefresh();
				}
				onDone?.Invoke();
			});
		};

		FleetEngineeringModal.RequestOpen = (fleet, canOperate) =>
		{
			bool isGm = NetworkManager.Instance == null || NetworkManager.Instance.IsGameMaster;
			_engineeringModal?.OpenModal(fleet, _activeLedger, isGm, canOperate);
		};

		NetworkManager.Instance.OnEngineeringRequestReceived += HandleEngineeringActionRequest;
		NetworkManager.Instance.OnEngineeringFeedback += (ok, msg) =>
		{
			_engineeringModal?.ShowFeedback(msg, ok);
			_engineeringModal?.RefreshIfOpen(_activeLedger);
			if (ok) WarRoomUX.PlayConfirmFeedback();
			else WarRoomUX.PlayAlertFeedback();
		};

		_bureauModal = new BureauModal();
		_bureauModal.OnUnreadChanged += UpdateBureauBadge;
		sceneRoot.AddChild(_bureauModal);

		_bureauOverlay = new BureauAlertOverlay();
		_bureauOverlay.OnOpenDispatchRequested += (docId) =>
		{
			bool isGm = NetworkManager.Instance == null || NetworkManager.Instance.IsGameMaster;
			_bureauModal?.OpenModal(_activeLedger, NetworkManager.Instance?.LocalAccount, isGm, tabIndex: 0, focusId: docId);
			UpdateBureauBadge();
		};
		_bureauOverlay.OnOpenNewsRequested += (newsId) =>
		{
			bool isGm = NetworkManager.Instance == null || NetworkManager.Instance.IsGameMaster;
			_bureauModal?.OpenModal(_activeLedger, NetworkManager.Instance?.LocalAccount, isGm, tabIndex: 1, focusId: newsId);
			UpdateBureauBadge();
		};
		sceneRoot.AddChild(_bureauOverlay);

		NetworkManager.Instance.OnBureauRequestReceived += HandleBureauActionRequest;
		NetworkManager.Instance.OnBureauFeedback += (ok, msg, createdId) =>
		{
			_bureauModal?.ShowFeedback(ok, msg);
			RefreshBureauState();
			if (ok)
			{
				if (!string.IsNullOrEmpty(createdId) && (createdId.StartsWith("DOC-") || createdId.StartsWith("NEWS-")))
					_bureauOverlay?.ShowMessageSent(createdId, msg, isNews: createdId.StartsWith("NEWS-"));
				else if (createdId.StartsWith("STAMP:"))
				{
					WarRoomUX.PlayStampSlam();
					_bureauModal?.NotifyStampApplied(createdId.Substring("STAMP:".Length));
				}
				else
					WarRoomUX.PlayConfirmFeedback();
			}
			else
			{
				WarRoomUX.PlayAlertFeedback();
			}
		};
		NetworkManager.Instance.OnBureauEventReceived += (ev) =>
		{
			RefreshBureauState();
			if (ev.EventType == "StampApplied")
				_bureauModal?.NotifyStampApplied(ev.TargetId);

			bool popupsOn = _activeLedger?.Rules?.EnableIncomingDispatchPopups ?? true;
			if (popupsOn)
				_bureauOverlay?.ShowIncomingEvent(ev);
		};
		NetworkManager.Instance.OnLedgerReceived += (_) => CallDeferred(nameof(RefreshBureauState));
		NetworkManager.Instance.OnSessionChanged += () => CallDeferred(nameof(RefreshBureauState));

		_battleOverlay = new BattleResolverOverlay
		{
			LedgerProvider = () => _activeLedger
		};
		_battleOverlay.OnCommitBattleResolution += HandleCommitBattleResolution;
		sceneRoot.AddChild(_battleOverlay);

		NetworkManager.Instance.OnBattleStarted += (title) =>
		{
			_battleOverlay?.EnterCombatLockout(title, NetworkManager.Instance.IsGameMaster);
		};
		NetworkManager.Instance.OnBattleAborted += () =>
		{
			_battleOverlay?.CloseAborted();
		};
		NetworkManager.Instance.OnBattleResolved += (payload) =>
		{
			_battleOverlay?.ShowOutcomeBanner(payload);
			if (NetworkManager.Instance.IsClient)
			{
				string col = payload.Outcome == "Victory" ? "#55ee88" : (payload.Outcome == "Defeat" ? "#ff6666" : "#ffcc44");
				_historyLog.AppendText($"[color={col}][b]⚔ {payload.BattleTitle} — {payload.Outcome.ToUpper()}[/b] ({payload.SummaryText})[/color]\n");
			}
		};

		_saveDistModal = new SaveDistributionModal();
		sceneRoot.AddChild(_saveDistModal);

		_battleSaveBrowseDialog = new FileDialog
		{
			Title = "Select PersistentFleet.save to Distribute on Battle Start",
			FileMode = FileDialog.FileModeEnum.OpenFile,
			Access = FileDialog.AccessEnum.Filesystem,
			Filters = new[] { "*.save ; PersistentFleet Save", "*.sksave ; Nebulous Skirmish Save", "*.xml ; XML Files" }
		};
		_battleSaveBrowseDialog.FileSelected += (path) =>
		{
			_battleSavePathInput.Text = ProjectSettings.GlobalizePath(path);
			_battleShareSaveCheck.ButtonPressed = true;
		};
		AddChild(_battleSaveBrowseDialog);

		_startBattlePrompt = new ConfirmationDialog
		{
			Title = "Initiate Combat Lockout",
			OkButtonText = "Engage Battle Stations"
		};
		VBoxContainer promptBox = new VBoxContainer();
		promptBox.AddThemeConstantOverride("separation", 8);
		promptBox.AddChild(new Godot.Label { Text = "Enter Battle / Sector Name (locks all Commander terminals):" });
		_battleTitleInput = new LineEdit { Text = $"Battle of Cycle {_activeLedger.CurrentCycle}" };
		promptBox.AddChild(_battleTitleInput);

		promptBox.AddChild(new HSeparator());

		_battleShareSaveCheck = new CheckBox
		{
			Text = "Distribute PersistentFleet.save to Commanders",
			ButtonPressed = false
		};
		promptBox.AddChild(_battleShareSaveCheck);

		HBoxContainer battleSaveRow = new HBoxContainer();
		battleSaveRow.AddThemeConstantOverride("separation", 6);
		_battleSavePathInput = new LineEdit
		{
			PlaceholderText = "Path to PersistentFleet.save...",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			Editable = false
		};
		battleSaveRow.AddChild(_battleSavePathInput);

		_battleSaveBrowseBtn = new Button { Text = "Browse...", Disabled = true };
		_battleSaveBrowseBtn.Pressed += () =>
		{
			string skDir = NebulousPathHelper.ResolveSkirmishDir(NebulousPathHelper.GetNebulousBaseDir());
			if (!string.IsNullOrWhiteSpace(skDir) && System.IO.Directory.Exists(skDir))
				_battleSaveBrowseDialog.CurrentDir = skDir;
			_battleSaveBrowseDialog.PopupCenteredRatio(0.70f);
		};
		battleSaveRow.AddChild(_battleSaveBrowseBtn);
		promptBox.AddChild(battleSaveRow);

		_battleShareSaveCheck.Toggled += (on) =>
		{
			_battleSavePathInput.Editable = on;
			_battleSaveBrowseBtn.Disabled = !on;
		};

		_startBattlePrompt.AddChild(promptBox);
		_startBattlePrompt.Confirmed += () =>
		{
			NetworkManager.Instance?.StartBattle(_battleTitleInput.Text);
			if (_battleShareSaveCheck.ButtonPressed && !string.IsNullOrWhiteSpace(_battleSavePathInput.Text))
			{
				_saveDistModal?.TriggerBattleSaveDistribution(_battleSavePathInput.Text.Trim(), _battleTitleInput.Text.Trim());
			}
		};
		AddChild(_startBattlePrompt);

		NetworkManager.Instance.OnTradeOfferReceived += (_) =>
		{
			UpdateTradesBadge();
			if (NetworkManager.Instance.IsHosting && !_tradeReviewModal.Visible)
			{
				_tradeReviewModal.OpenInbox();
			}
		};

		_loginOverlay = new LoginOverlay();
		_loginOverlay.OnEnterCommandDeck += () =>
		{
			ApplyRolePermissions();
			RefreshUI();
		};
		sceneRoot.AddChild(_loginOverlay);
	}

	private void UpdateTradesBadge()
	{
		if (_tradesBtn == null || NetworkManager.Instance == null) return;
		int count = NetworkManager.Instance.PendingTrades.Count;
		bool show = NetworkManager.Instance.IsHosting && count > 0;
		_tradesBtn.Visible = show;
		if (show)
		{
			_tradesBtn.Text = $"Trades ({count})";
			_tradesBtn.AddThemeColorOverride("font_color", new Color(1f, 0.82f, 0.32f));
			WarRoomUX.PulseControl(_tradesBtn, new Color(1f, 0.9f, 0.4f));
		}
	}

	private void OnCommsPressed()
	{
		if (NetworkManager.Instance == null) return;

		if (NetworkManager.Instance.IsGameMaster)
		{
			_accountModal?.OpenModal(_activeLedger);
		}
		else
		{
			NetworkManager.Instance.Disconnect();
			_loginOverlay?.ShowLoginScreen("Disconnected from server.");
		}
	}

	private void ApplyRolePermissions()
	{
		if (NetworkManager.Instance == null) return;
		bool isGm = NetworkManager.Instance.IsGameMaster;

		_cycleSpinBox.Editable = isGm;
		_creditsSpinBox.Visible = isGm;
		_rpSpinBox.Visible = isGm;

		_undoBtn.Visible = isGm;
		_advanceBtn.Visible = isGm;
		if (_startBattleBtn != null) _startBattleBtn.Visible = isGm;
		_saveBtn.Visible = isGm;
		_loadBtn.Visible = isGm;
		_settingsBtn.Visible = isGm;
		_transferBtn.Visible = true;
		_stationCreatorRow.Visible = isGm;
		_fleetCreatorRow.Visible = isGm;

		TabContainer tabs = FindParentTabContainer();
		if (tabs != null && tabs.GetTabCount() > 1)
		{
			tabs.SetTabHidden(0, !isGm);
			if (!isGm && tabs.CurrentTab == 0)
			{
				tabs.CurrentTab = 1;
			}
		}

		_techTreeTab?.SetGameMasterPermissions(isGm);
		UpdateTradesBadge();
		UpdateCommsBadge();
		RefreshUI();
	}

	private void UpdateCommsBadge()
	{
		if (NetworkManager.Instance == null || _commsBtn == null) return;

		if (NetworkManager.Instance.IsHosting)
		{
			int count = NetworkManager.Instance.ConnectedPlayers.Count;
			_commsBtn.Text = $"Comms ({count} Online)";
			_roleBadgeLabel.Text = $"GAME MASTER [HOSTING :{NetworkManager.Instance.ActivePort}]";
			_roleBadgeLabel.AddThemeColorOverride("font_color", new Color(0.35f, 0.95f, 0.55f));
		}
		else if (NetworkManager.Instance.IsClient && NetworkManager.Instance.LocalAccount != null)
		{
			PlayerAccount acc = NetworkManager.Instance.LocalAccount;
			_commsBtn.Text = "Disconnect";
			_roleBadgeLabel.Text = $"{acc.RankTitle.ToUpper()} {acc.Callsign.ToUpper()} [{acc.Faction.ToUpper()}]";
			_roleBadgeLabel.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		}
		else
		{
			_commsBtn.Text = "Comms";
			_roleBadgeLabel.Text = "GAME MASTER [OFFLINE]";
			_roleBadgeLabel.AddThemeColorOverride("font_color", new Color(0.7f, 0.78f, 0.88f));
		}
	}

	private TabContainer FindParentTabContainer()
	{
		Node parent = GetParent();
		while (parent != null && parent is not TabContainer)
		{
			parent = parent.GetParent();
		}
		return parent as TabContainer;
	}

	private void SetupHistoryHeader()
	{
		Node leftPanel = _historyLog.GetParent();
		int logIndex = _historyLog.GetIndex();

		HBoxContainer header = new HBoxContainer();
		header.AddThemeConstantOverride("separation", 6);

		Godot.Label title = new Godot.Label
		{
			Text = "CAMPAIGN LOG",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			VerticalAlignment = VerticalAlignment.Center
		};
		title.AddThemeFontSizeOverride("font_size", 11);
		title.AddThemeColorOverride("font_color", new Color(0.62f, 0.72f, 0.82f));
		header.AddChild(title);

		Button clearBtn = new Button
		{
			Text = "Clear",
			TooltipText = "Clear the history console",
			CustomMinimumSize = new Vector2(54, 24)
		};
		clearBtn.AddThemeFontSizeOverride("font_size", 12);
		header.AddChild(clearBtn);

		leftPanel.AddChild(header);
		leftPanel.MoveChild(header, logIndex);

		_clearLogDialog = new ConfirmationDialog
		{
			Title = "Clear Campaign Log",
			DialogText = "Clear all entries from the history console?\n(Your campaign state and Undo history will not be affected.)",
			OkButtonText = "Clear Log"
		};
		_clearLogDialog.Confirmed += () =>
		{
			_historyLog.Text = "[color=gray]Console cleared.[/color]\n";
			WarRoomUX.PlayUndoFeedback();
		};
		AddChild(_clearLogDialog);

		clearBtn.Pressed += () => _clearLogDialog.PopupCentered(new Vector2I(390, 125));
	}

	private void SetupTechTreeTab()
	{
		TabContainer tabContainer = FindParentTabContainer();
		if (tabContainer != null)
		{
			_techTreeTab = new TechTreeTab { Name = "Tech Tree" };
			tabContainer.AddChild(_techTreeTab);

			_techTreeTab.OnBeforeMutate += SaveUndoSnapshot;
			_techTreeTab.OnSilentSync += () => NetworkManager.Instance?.BroadcastLedger(_activeLedger);
			_techTreeTab.OnLedgerChanged += (msg) =>
			{
				if (!string.IsNullOrEmpty(msg))
				{
					_historyLog.AppendText(msg + "\n");
				}
				SyncAndRefresh();
			};

			_techTreeTab.Refresh(_activeLedger);
			if (NetworkManager.Instance != null)
				_techTreeTab.SetGameMasterPermissions(NetworkManager.Instance.IsGameMaster);
		}
		else
		{
			GD.PrintErr("TechTreeTab: Could not find parent TabContainer.");
		}
	}

	private void SetupCycleAndUndoControls(Button advanceBtn)
	{
		Node topBar = _cycleLabel.GetParent();
		_cycleLabel.Text = "Cycle:";

		_cycleSpinBox = new SpinBox
		{
			MinValue = 1,
			MaxValue = 999999,
			Rounded = true,
			CustomMinimumSize = new Vector2(85, 0)
		};
		_cycleSpinBox.ValueChanged += (val) =>
		{
			_activeLedger.CurrentCycle = (int)val;
			NetworkManager.Instance?.BroadcastLedger(_activeLedger, emitDiffNotifications: false);
		};
		topBar.AddChild(_cycleSpinBox);
		topBar.MoveChild(_cycleSpinBox, _cycleLabel.GetIndex() + 1);

		_undoBtn = new Button
		{
			Text = "<< Undo",
			Disabled = true
		};
		_undoBtn.Pressed += OnUndo;
		topBar.AddChild(_undoBtn);
		if (advanceBtn != null)
		{
			topBar.MoveChild(_undoBtn, advanceBtn.GetIndex());
		}
	}

	private void SaveUndoSnapshot()
	{
		PushUndoSnapshot(JsonSerializer.Serialize(_activeLedger));
	}

	private void PushUndoSnapshot(string snapshotJson)
	{
		_undoHistory.Add(snapshotJson);
		if (_undoHistory.Count > MaxUndoSteps)
		{
			_undoHistory.RemoveAt(0);
		}
	}

	private void OnUndo()
	{
		if (_undoHistory.Count == 0) return;

		string lastState = _undoHistory[_undoHistory.Count - 1];
		_undoHistory.RemoveAt(_undoHistory.Count - 1);

		_activeLedger = JsonSerializer.Deserialize<CampaignLedger>(lastState);
		_historyLog.AppendText($"[color=cyan]↩ Reverted to Cycle {_activeLedger.CurrentCycle}.[/color]\n");
		WarRoomUX.PlayUndoFeedback();
		WarRoomUX.PulseControl(_cycleSpinBox, new Color(1f, 0.8f, 0.35f));

		NetworkManager.Instance?.BroadcastUndo(_activeLedger);
		RefreshUI();
	}

	private void OnAddStation()
	{
		string newName = _stationNameInput.Text.Trim();
		if (string.IsNullOrEmpty(newName)) return;

		SaveUndoSnapshot();
		Station newStation = new Station { Name = newName };
		int startCap = Math.Max(0, _activeLedger.Rules?.DefaultStationWarehouseSize ?? 500);
		newStation.Modules.Add(new Module { Name = "Basic Cargo Hold", ModuleType = "Warehouse", WarehouseSize = startCap });
		_activeLedger.Stations.Add(newStation);

		_stationNameInput.Text = "";
		SyncAndRefresh();
	}

	private void OnAddFleet()
	{
		string newName = _fleetNameInput.Text.Trim();
		if (string.IsNullOrEmpty(newName)) return;

		SaveUndoSnapshot();
		Fleet newFleet = new Fleet { Name = newName };
		_activeLedger.Fleets.Add(newFleet);

		_fleetNameInput.Text = "";
		SyncAndRefresh();
	}

	public CampaignLedger GetActiveLedger() => _activeLedger;

	public void ImportFleetFromXml(Fleet importedFleet, string logSummary)
	{
		if (importedFleet == null) return;
		SaveUndoSnapshot();
		_activeLedger.Fleets.Add(importedFleet);
		_historyLog.AppendText($"[color=#55ee88]{logSummary}[/color]\n");
		WarRoomUX.PlayResearchFeedback();
		SyncAndRefresh();

		UnknownClassResolverModal.RequestResolve?.Invoke(importedFleet.Ships, null);
	}

	public bool TryBillDrydockService(string stationName, int compCost, int creditCost, string shipName, string actionLabel, out string message)
	{
		message = "";
		if (creditCost > _activeLedger.GlobalCredits)
		{
			message = $"Insufficient Global Credits (need {creditCost}, have {_activeLedger.GlobalCredits}).";
			return false;
		}

		Station station = null;
		if (compCost > 0)
		{
			station = _activeLedger.Stations.Find(s => s.Name == stationName);
			if (station == null)
			{
				message = $"Drydock station '{stationName}' not found.";
				return false;
			}
			if (station.StoredComponents < compCost)
			{
				message = $"{station.Name} lacks Components (need {compCost}, have {station.StoredComponents}).";
				return false;
			}
		}

		SaveUndoSnapshot();

		if (station != null && compCost > 0)
			station.StoredComponents -= compCost;

		if (creditCost > 0)
			_activeLedger.GlobalCredits -= creditCost;

		// If the ship is tracked in the ledger and this included hull repair, mark it Operational
		if (actionLabel.Contains("Repair", StringComparison.OrdinalIgnoreCase) ||
			actionLabel.Contains("Reset", StringComparison.OrdinalIgnoreCase))
		{
			foreach (Fleet fl in _activeLedger.Fleets)
			{
				foreach (Ship sh in fl.Ships)
				{
					if (MatchesShipName(sh.Name, shipName))
						sh.DamageStatus = "Operational";
				}
			}
		}

		string costStr = $"{compCost} Comp, {creditCost} Cr" + (station != null ? $" @ {station.Name}" : "");
		message = $"Drydock {actionLabel} on '{shipName}' ({costStr}).";
		_historyLog.AppendText($"[color=#55ee88]- {message}[/color]\n");
		WarRoomUX.PlayConfirmFeedback();
		SyncAndRefresh();
		return true;
	}

	public int ApplyBattleDamageToLedger(List<ShipDamageSyncEntry> entries)
	{
		if (entries == null || entries.Count == 0) return 0;

		SaveUndoSnapshot();
		int matched = 0;

		foreach (ShipDamageSyncEntry entry in entries)
		{
			foreach (Fleet fl in _activeLedger.Fleets)
			{
				foreach (Ship sh in fl.Ships)
				{
					if (MatchesShipName(sh.Name, entry.ShipName))
					{
						sh.DamageStatus = entry.DamageStatus;
						matched++;
					}
				}
			}
		}



		if (matched > 0)
		{
			_historyLog.AppendText($"[color=#ffbb44]- Synced post-battle status to {matched} ship(s) in Campaign Ledger.[/color]\n");
			WarRoomUX.PlayNotifyFeedback();
			SyncAndRefresh();
		}

		return matched;
	}

	private void HandleEngineeringActionRequest(long senderPeerId, EngineeringActionRequest req)
	{
		bool isGmCall = senderPeerId <= 0;
		CampaignRules rules = _activeLedger.Rules ?? new CampaignRules();

		void Reply(bool ok, string msg)
		{
			if (ok)
			{
				_historyLog.AppendText($"[color=#55ee88]- {msg}[/color]\n");
				SyncAndRefresh();
			}
			NetworkManager.Instance?.SendEngineeringFeedback(senderPeerId, ok, msg);
		}

		Fleet fleet = _activeLedger.Fleets.FirstOrDefault(f => f.Name == req.FleetName);
		Ship ship = fleet?.Ships.FirstOrDefault(s => s.Name == req.ShipName);
		if (fleet == null || ship == null)
		{
			Reply(false, "Target fleet or vessel no longer exists in Campaign Ledger.");
			return;
		}

		switch (req.ActionType)
		{
			case "ShipFieldRepair":
			{
				if (!isGmCall && !rules.AllowPlayerFieldRepairs) { Reply(false, "High Command has disabled Commander field repairs."); return; }
				if (ship.FieldRestoresAvailable <= 0) { Reply(false, $"{ship.Name} has no Ship Restores remaining."); return; }
				ShipPartStatus part = ship.DamagedParts?.FirstOrDefault(p => p.PartKey == req.PartKey);
				if (part == null) { Reply(false, "Selected part is no longer damaged."); return; }

				float targetHp = EngineeringMath.GetShipFieldRepairTargetHP(part, rules);
				if (!part.Destroyed && part.HP >= targetHp - 0.5f) { Reply(false, $"{part.DisplayName} is already at or above ship field-repair cap."); return; }

				SaveUndoSnapshot();
				ship.FieldRestoresAvailable--;
				ship.DcRestoresConsumed = Math.Max(0, ship.FieldRestoresCapacity - ship.FieldRestoresAvailable);
				float maxHp = part.EstimatedMaxHP > 0f ? part.EstimatedMaxHP : targetHp;
				part.Destroyed = false;
				part.HP = targetHp;
				part.RepairFloor = Math.Max(0f, targetHp - maxHp * rules.NebulousRepairBoundPercent);
				part.NeedsXmlPatch = true;
				ship.PendingXmlSyncRestores = true;
				EngineeringMath.RefreshShipDamageSummary(ship);

				Reply(true, $"{ship.Name} field-repaired {part.DisplayName} to {targetHp:0}/{maxHp:0} HP (Restores left: {ship.FieldRestoresAvailable}).");
				break;
			}

			case "TenderFieldRepair":
			{
				if (!isGmCall && !rules.AllowPlayerFieldRepairs) { Reply(false, "High Command has disabled Commander field repairs."); return; }
				Ship tender = fleet.Ships.FirstOrDefault(s =>
					s.IsReplenishmentVessel && s.TenderRestorePool > 0 &&
					s.WreckStatus != "Wreck" && s.WreckStatus != "Annihilated" && s.WreckStatus != "Towed");
				if (tender == null) { Reply(false, "No operational Replenishment Vessel with available Restores in this fleet."); return; }

				ShipPartStatus part = ship.DamagedParts?.FirstOrDefault(p => p.PartKey == req.PartKey);
				if (part == null) { Reply(false, "Selected part is no longer damaged."); return; }

				float targetHp = EngineeringMath.GetTenderFieldRepairTargetHP(part, rules);
				if (!part.Destroyed && part.HP >= targetHp - 0.5f) { Reply(false, $"{part.DisplayName} is already at or above Tender repair cap."); return; }

				SaveUndoSnapshot();
				tender.TenderRestorePool--;
				float maxHp = part.EstimatedMaxHP > 0f ? part.EstimatedMaxHP : targetHp;
				part.Destroyed = false;
				part.HP = targetHp;
				part.RepairFloor = (targetHp >= maxHp - 0.05f) ? maxHp : Math.Max(0f, targetHp - maxHp * rules.NebulousRepairBoundPercent);
				part.NeedsXmlPatch = true;
				EngineeringMath.RefreshShipDamageSummary(ship);

				Reply(true, $"{tender.Name} tender-repaired {ship.Name}'s {part.DisplayName} to {targetHp:0}/{maxHp:0} HP (Tender Restores: {tender.TenderRestorePool}).");
				break;
			}

			case "CraftRestore":
			{
				if (!isGmCall && !rules.AllowPlayerCraftRestores) { Reply(false, "High Command has disabled Commander Restore crafting."); return; }
				int qty = Math.Clamp(req.Quantity, 1, 20);
				int compCost = rules.RestoreCraftComponents * qty;
				int credCost = rules.RestoreCraftCredits * qty;

				if (_activeLedger.GlobalCredits < credCost) { Reply(false, $"Insufficient Global Credits (need {credCost} Cr)."); return; }

				Station payStation = null;
				if (req.UseFleetCargo)
				{
					if (fleet.TotalComponents < compCost) { Reply(false, $"{fleet.Name} cargo lacks Components (need {compCost}, have {fleet.TotalComponents})."); return; }
				}
				else
				{
					payStation = _activeLedger.Stations.FirstOrDefault(s => s.Name == req.StationName);
					if (payStation == null || payStation.StoredComponents < compCost)
					{
						Reply(false, $"Station '{req.StationName}' lacks Components (need {compCost}).");
						return;
					}
				}

				SaveUndoSnapshot();
				_activeLedger.GlobalCredits -= credCost;
				if (req.UseFleetCargo)
				{
					int rem = compCost;
					foreach (Ship cargoShip in fleet.Ships)
					{
						if (rem <= 0) break;
						int take = Math.Min(rem, cargoShip.Components);
						cargoShip.Components -= take;
						rem -= take;
					}
				}
				else
				{
					payStation.StoredComponents -= compCost;
				}

				EngineeringWorkOrder order = new EngineeringWorkOrder
				{
					OrderType = "CraftRestore",
					FleetName = fleet.Name,
					ShipName = ship.Name,
					StationName = req.UseFleetCargo ? fleet.Name : payStation.Name,
					RelatedOwner = fleet.Owner,
					CyclesRemaining = rules.RestoreCraftCycles,
					TotalCycles = rules.RestoreCraftCycles,
					Quantity = qty,
					TargetTenderPool = req.TargetTenderPool
				};

				if (rules.RestoreCraftCycles <= 0)
				{
					string doneMsg = _activeLedger.CompleteWorkOrder(order);
					Reply(true, doneMsg);
				}
				else
				{
					_activeLedger.ActiveWorkOrders.Add(order);
					Reply(true, $"Queued +{qty} Restore(s) for {ship.Name} ({compCost} Comp, {credCost} Cr — ready in {rules.RestoreCraftCycles} cycle(s)).");
				}
				break;
			}

			case "WharfOverhaul":
			{
				if (!isGmCall && !rules.AllowPlayerWharfOrders) { Reply(false, "High Command has disabled Commander Wharf orders."); return; }
				Station st = _activeLedger.Stations.FirstOrDefault(s => s.Name == req.StationName);
				if (st == null) { Reply(false, "Selected Wharf station not found."); return; }
				bool hasWharf = st.Modules != null && st.Modules.Any(m => m.ModuleType != null && m.ModuleType.Equals("Wharf", StringComparison.OrdinalIgnoreCase));
				if (rules.RequireWharfModule && !hasWharf) { Reply(false, $"{st.Name} does not have a Wharf module."); return; }

				var (compCost, credCost) = EngineeringMath.CalculateWharfOverhaulCost(ship, rules, req.IncludeAmmoResupply);
				if (st.StoredComponents < compCost) { Reply(false, $"{st.Name} lacks Components (need {compCost}, have {st.StoredComponents})."); return; }
				if (_activeLedger.GlobalCredits < credCost) { Reply(false, $"Insufficient Global Credits (need {credCost} Cr)."); return; }

				SaveUndoSnapshot();
				st.StoredComponents -= compCost;
				_activeLedger.GlobalCredits -= credCost;

				EngineeringWorkOrder order = new EngineeringWorkOrder
				{
					OrderType = "WharfOverhaul",
					FleetName = fleet.Name,
					ShipName = ship.Name,
					StationName = st.Name,
					RelatedOwner = fleet.Owner,
					CyclesRemaining = rules.WharfOverhaulCycles,
					TotalCycles = rules.WharfOverhaulCycles,
					IncludeAmmoResupply = req.IncludeAmmoResupply
				};

				if (rules.WharfOverhaulCycles <= 0)
					Reply(true, _activeLedger.CompleteWorkOrder(order));
				else
				{
					_activeLedger.ActiveWorkOrders.Add(order);
					Reply(true, $"Booked Wharf overhaul for {ship.Name} at {st.Name} ({compCost} Comp, {credCost} Cr — {rules.WharfOverhaulCycles} cycle(s)).");
				}
				break;
			}

			case "ToggleTowWreck":
			{
				if (ship.WreckStatus == "Annihilated") { Reply(false, "Annihilated hulls cannot be towed."); return; }
				if (ship.WreckStatus != "Wreck" && ship.WreckStatus != "Towed") { Reply(false, "Only dead wrecks can be towed."); return; }

				SaveUndoSnapshot();
				fleet.TowedWreckNames ??= new List<string>();
				if (ship.WreckStatus == "Towed")
				{
					ship.WreckStatus = "Wreck";
					fleet.TowedWreckNames.RemoveAll(n => n.Equals(ship.Name, StringComparison.OrdinalIgnoreCase));
					Reply(true, $"{fleet.Name} released tow lines on {ship.Name}.");
				}
				else
				{
					ship.WreckStatus = "Towed";
					ship.PendingXmlRemoveFromSave = true;
					if (!fleet.TowedWreckNames.Any(n => n.Equals(ship.Name, StringComparison.OrdinalIgnoreCase)))
						fleet.TowedWreckNames.Add(ship.Name);
					Reply(true, $"{fleet.Name} attached tow lines to wreck '{ship.Name}'.");
				}
				break;
			}

			case "SalvageAlliedWreck":
			{
				if (ship.WreckStatus == "Annihilated") { Reply(false, "Annihilated hulls cannot be salvaged."); return; }
				var (sMin, sComp, sFuel) = EngineeringMath.CalculateAlliedWreckSalvage(ship, rules, _activeLedger.ShipClasses);

				SaveUndoSnapshot();
				if (!string.IsNullOrWhiteSpace(ship.LastXmlShipKey))
				{
					_activeLedger.RemovedXmlShipKeys ??= new List<string>();
					_activeLedger.RemovedXmlShipKeys.Add(ship.LastXmlShipKey);
				}

				fleet.Ships.Remove(ship);
				fleet.TowedWreckNames?.RemoveAll(n => n.Equals(ship.Name, StringComparison.OrdinalIgnoreCase));

				if (fleet.Ships.Count > 0)
				{
					fleet.Ships[0].Minerals += sMin;
					fleet.Ships[0].Components += sComp;
					fleet.Ships[0].Fuel += sFuel;
				}
				else if (_activeLedger.Stations.Count > 0)
				{
					_activeLedger.Stations[0].StoredMinerals += sMin;
					_activeLedger.Stations[0].StoredComponents += sComp;
					_activeLedger.Stations[0].StoredFuel += sFuel;
				}

				Reply(true, $"Salvaged allied wreck '{ship.Name}' (+M:{sMin}, C:{sComp}, F:{sFuel}).");
				break;
			}

			case "RebuildWreck":
			{
				if (!isGmCall && !rules.AllowPlayerWharfOrders) { Reply(false, "High Command has disabled Commander Wharf orders."); return; }
				if (ship.WreckStatus == "Annihilated") { Reply(false, "Annihilated hulls cannot be rebuilt."); return; }

				Station st = _activeLedger.Stations.FirstOrDefault(s => s.Name == req.StationName);
				if (st == null) { Reply(false, "Selected Wharf station not found."); return; }
				bool hasWharf = st.Modules != null && st.Modules.Any(m => m.ModuleType != null && m.ModuleType.Equals("Wharf", StringComparison.OrdinalIgnoreCase));
				if (rules.RequireWharfModule && !hasWharf) { Reply(false, $"{st.Name} does not have a Wharf module."); return; }

				var (compCost, credCost) = EngineeringMath.CalculateWreckRebuildCost(ship, rules);
				if (st.StoredComponents < compCost) { Reply(false, $"{st.Name} lacks Components (need {compCost}, have {st.StoredComponents})."); return; }
				if (_activeLedger.GlobalCredits < credCost) { Reply(false, $"Insufficient Global Credits (need {credCost} Cr)."); return; }

				SaveUndoSnapshot();
				st.StoredComponents -= compCost;
				_activeLedger.GlobalCredits -= credCost;

				EngineeringWorkOrder order = new EngineeringWorkOrder
				{
					OrderType = "WreckRebuild",
					FleetName = fleet.Name,
					ShipName = ship.Name,
					StationName = st.Name,
					RelatedOwner = fleet.Owner,
					CyclesRemaining = rules.WreckRebuildCycles,
					TotalCycles = rules.WreckRebuildCycles,
					IncludeAmmoResupply = true
				};

				if (rules.WreckRebuildCycles <= 0)
					Reply(true, _activeLedger.CompleteWorkOrder(order));
				else
				{
					_activeLedger.ActiveWorkOrders.Add(order);
					Reply(true, $"Started Wharf rebuild of wreck '{ship.Name}' at {st.Name} ({compCost} Comp, {credCost} Cr — {rules.WreckRebuildCycles} cycle(s)).");
				}
				break;
			}

			case "WriteOffShip":
			{
				SaveUndoSnapshot();
				if (!string.IsNullOrWhiteSpace(ship.LastXmlShipKey))
				{
					_activeLedger.RemovedXmlShipKeys ??= new List<string>();
					_activeLedger.RemovedXmlShipKeys.Add(ship.LastXmlShipKey);
				}
				fleet.Ships.Remove(ship);
				fleet.TowedWreckNames?.RemoveAll(n => n.Equals(ship.Name, StringComparison.OrdinalIgnoreCase));
				Reply(true, $"Written off '{ship.Name}' from {fleet.Name} roster.");
				break;
			}

			case "GmFixPart":
			{
				if (!isGmCall) { Reply(false, "GM authorization required."); return; }
				ShipPartStatus part = ship.DamagedParts?.FirstOrDefault(p => p.PartKey == req.PartKey);
				if (part == null) { Reply(false, "Part not found."); return; }

				SaveUndoSnapshot();
				float maxHp = part.EstimatedMaxHP > 0f ? part.EstimatedMaxHP : Math.Max(part.HP, 100f);
				part.Destroyed = false;
				part.HP = maxHp;
				part.RepairFloor = maxHp;
				part.NeedsXmlPatch = true;
				EngineeringMath.RefreshShipDamageSummary(ship);
				Reply(true, $"GM restored {ship.Name}'s {part.DisplayName} to 100% ({maxHp:0} HP).");
				break;
			}

			case "GmInstantOverhaul":
			{
				if (!isGmCall) { Reply(false, "GM authorization required."); return; }
				SaveUndoSnapshot();
				EngineeringWorkOrder instant = new EngineeringWorkOrder
				{
					OrderType = "WharfOverhaul",
					FleetName = fleet.Name,
					ShipName = ship.Name,
					StationName = "High Command Override",
					IncludeAmmoResupply = req.IncludeAmmoResupply
				};
				Reply(true, _activeLedger.CompleteWorkOrder(instant));
				break;
			}

			case "GmUpdateShipEngineering":
			{
				if (!isGmCall) { Reply(false, "GM authorization required."); return; }
				SaveUndoSnapshot();
				ship.IsReplenishmentVessel = req.SetIsTender;
				ship.IsVirtualOffMap = req.SetIsVirtual;
				if (req.SetCommander != null) ship.Commander = req.SetCommander.Trim();
				if (req.SetShipRestoresCap >= 0) ship.FieldRestoresCapacity = req.SetShipRestoresCap;
				if (req.SetShipRestoresAvail >= 0) ship.FieldRestoresAvailable = Math.Clamp(req.SetShipRestoresAvail, 0, Math.Max(ship.FieldRestoresCapacity, req.SetShipRestoresAvail));
				ship.DcRestoresConsumed = Math.Max(0, ship.FieldRestoresCapacity - ship.FieldRestoresAvailable);
				ship.PendingXmlSyncRestores = true;
				if (req.SetTenderRestoresCap >= 0) ship.TenderRestoreCapacity = req.SetTenderRestoresCap;
				if (req.SetTenderRestoresAvail >= 0) ship.TenderRestorePool = Math.Max(0, req.SetTenderRestoresAvail);
				Reply(true, $"GM updated engineering/tender config for {ship.Name}.");
				break;
			}

			case "TransferShipToFleet":
			{
				if (!isGmCall) { Reply(false, "GM authorization required to reassign vessels between Campaign Fleets."); return; }
				string destName = (req.TargetFleetName ?? "").Trim();
				if (string.IsNullOrWhiteSpace(destName) || destName.Equals(fleet.Name, StringComparison.OrdinalIgnoreCase))
				{
					Reply(false, "Choose a different destination Campaign Fleet name.");
					return;
				}

				List<Ship> toMove = req.MoveEntireDetachment && !string.IsNullOrWhiteSpace(ship.SourceFleetName)
					? fleet.Ships.Where(s => s.SourceFleetName != null && s.SourceFleetName.Equals(ship.SourceFleetName, StringComparison.OrdinalIgnoreCase)).ToList()
					: new List<Ship> { ship };

				if (toMove.Count == 0) { Reply(false, "No matching ships to transfer."); return; }

				SaveUndoSnapshot();
				Fleet destFleet = _activeLedger.Fleets.FirstOrDefault(f => f.Name.Equals(destName, StringComparison.OrdinalIgnoreCase));
				bool createdNew = false;
				if (destFleet == null)
				{
					destFleet = new Fleet { Name = destName, Owner = fleet.Owner };
					_activeLedger.Fleets.Add(destFleet);
					createdNew = true;
				}

				destFleet.TowedWreckNames ??= new List<string>();
				foreach (Ship mv in toMove)
				{
					fleet.Ships.Remove(mv);
					destFleet.Ships.Add(mv);
					if (fleet.TowedWreckNames != null && fleet.TowedWreckNames.RemoveAll(n => n.Equals(mv.Name, StringComparison.OrdinalIgnoreCase)) > 0)
					{
						if (!destFleet.TowedWreckNames.Any(n => n.Equals(mv.Name, StringComparison.OrdinalIgnoreCase)))
							destFleet.TowedWreckNames.Add(mv.Name);
					}
				}

				string suffix = createdNew ? " (new Campaign Fleet created)" : "";
				Reply(true, $"Transferred {toMove.Count} ship(s) from '{fleet.Name}' to '{destFleet.Name}'{suffix}.");
				break;
			}
		}
	}

	private void UpdateDashboardLangButton()
	{
		if (_langBtn == null || !GodotObject.IsInstanceValid(_langBtn)) return;
		_langBtn.Text = WarRoomLoc.IsRussian ? "RU" : "EN";
		_langBtn.AddThemeColorOverride("font_color",
			WarRoomLoc.IsRussian ? new Color(0.45f, 0.96f, 0.65f) : WarRoomUX.PrimaryColor);
	}

	private void RefreshBureauState()
	{
		bool isGm = NetworkManager.Instance == null || NetworkManager.Instance.IsGameMaster;
		_bureauModal?.SyncContext(_activeLedger, NetworkManager.Instance?.LocalAccount, isGm);
		UpdateBureauBadge();
	}

	private void UpdateBureauBadge()
	{
		if (_bureauBtn == null || _bureauModal == null || _activeLedger == null) return;
		bool isGm = NetworkManager.Instance == null || NetworkManager.Instance.IsGameMaster;
		int unread = _bureauModal.GetUnreadCount(_activeLedger, NetworkManager.Instance?.LocalAccount, isGm);
		_bureauBtn.Text = unread > 0 ? $"Bureau ({unread})" : "Bureau";
		if (unread > 0)
			_bureauBtn.AddThemeColorOverride("font_color", new Color(1f, 0.84f, 0.34f));
		else
			_bureauBtn.RemoveThemeColorOverride("font_color");
	}

	private void HandleBureauActionRequest(long senderPeerId, BureauActionRequest req)
	{
		bool isGmCall = senderPeerId <= 0;
		CampaignRules rules = _activeLedger.Rules ?? new CampaignRules();
		_activeLedger.Bureaucracy ??= new BureaucracyConfig();
		_activeLedger.Bureaucracy.EnsureDefaults();
		BureaucracyConfig bc = _activeLedger.Bureaucracy;

		PlayerAccount senderAcc = isGmCall
			? (NetworkManager.Instance?.LocalAccount ?? new PlayerAccount { Callsign = "Game Master", RankTitle = "High Command", Faction = "High Command" })
			: (NetworkManager.Instance != null && NetworkManager.Instance.ConnectedPlayers.TryGetValue(senderPeerId, out PlayerAccount a) ? a : null);

		if (!isGmCall && senderAcc == null)
		{
			NetworkManager.Instance?.SendBureauFeedback(senderPeerId, false, "Unauthenticated sender.");
			return;
		}

		switch (req.ActionType)
		{
			case "SendDispatch":
			{
				if (!isGmCall && !rules.AllowPlayerDispatches)
				{
					NetworkManager.Instance?.SendBureauFeedback(senderPeerId, false, "Commanders are not permitted to send dispatches.");
					return;
				}
				OfficialDispatch doc = JsonSerializer.Deserialize<OfficialDispatch>(req.PayloadJson ?? "");
				if (doc == null || string.IsNullOrWhiteSpace(doc.Title))
				{
					NetworkManager.Instance?.SendBureauFeedback(senderPeerId, false, "Invalid dispatch payload.");
					return;
				}

				SaveUndoSnapshot();
				doc.Id = $"DOC-{_activeLedger.CurrentCycle:D3}-{bc.NextDocumentSequence++:D3}";
				doc.Cycle = _activeLedger.CurrentCycle;
				doc.TimestampUtc = DateTime.UtcNow.ToString("O");
				doc.AuthorCallsign = senderAcc.Callsign;
				doc.Stamps ??= new List<AppliedStamp>();
				bc.Dispatches.Add(doc);

				_historyLog.AppendText($"[color=#78ccff]- Dispatch {doc.Id} transmitted: \"{doc.Title}\" ({doc.SenderName} → {doc.RecipientText})[/color]\n");
				SyncAndRefresh();
				NetworkManager.Instance?.SendBureauFeedback(senderPeerId, true, doc.Title, doc.Id);
				NetworkManager.Instance?.BroadcastBureauEvent(new BureauEventPayload
				{
					EventType = "NewDispatch",
					TargetId = doc.Id,
					Title = doc.Title,
					Sender = doc.SenderName,
					AudienceScope = doc.AccessScope,
					AuthorCallsign = doc.AuthorCallsign
				}, excludePeerId: senderPeerId);
				break;
			}

			case "ApplyStamp":
			{
				if (!isGmCall && !rules.AllowPlayerStamps)
				{
					NetworkManager.Instance?.SendBureauFeedback(senderPeerId, false, "Commanders are not permitted to apply rubber stamps.");
					return;
				}
				OfficialDispatch doc = bc.Dispatches.FirstOrDefault(d => d.Id == req.TargetId);
				StampDef stamp = JsonSerializer.Deserialize<StampDef>(req.PayloadJson ?? "");
				if (doc == null || stamp == null)
				{
					NetworkManager.Instance?.SendBureauFeedback(senderPeerId, false, "Document or stamp not found.");
					return;
				}
				if (stamp.GmOnly && !isGmCall)
				{
					NetworkManager.Instance?.SendBureauFeedback(senderPeerId, false, "This stamp is restricted to High Command (GM).");
					return;
				}
				if (!isGmCall && !string.IsNullOrWhiteSpace(stamp.AllowedFaction) &&
					!stamp.AllowedFaction.Trim().Equals(senderAcc.Faction?.Trim(), StringComparison.OrdinalIgnoreCase))
				{
					NetworkManager.Instance?.SendBureauFeedback(senderPeerId, false, $"This stamp is restricted to faction '{stamp.AllowedFaction}'.");
					return;
				}

				SaveUndoSnapshot();
				float angle = (float)((new Random().NextDouble() * 11.0) - 5.5);
				string stamperLabel = string.Equals(senderAcc.RankTitle?.Trim(), senderAcc.Callsign?.Trim(), StringComparison.OrdinalIgnoreCase)
					? (senderAcc.Callsign ?? "High Command").Trim()
					: $"{senderAcc.RankTitle} {senderAcc.Callsign}".Trim();
				doc.Stamps ??= new List<AppliedStamp>();
				doc.Stamps.Add(new AppliedStamp
				{
					StampLabel = stamp.Label,
					SubText = stamp.SubText,
					ColorHex = stamp.ColorHex,
					AppliedBy = stamperLabel,
					Cycle = _activeLedger.CurrentCycle,
					AngleDegrees = angle
				});

				_historyLog.AppendText($"[color=#ffbb44]- {doc.Id} stamped [{stamp.Label}] by {senderAcc.Callsign}.[/color]\n");
				SyncAndRefresh();
				NetworkManager.Instance?.SendBureauFeedback(senderPeerId, true, $"Stamped {doc.Id} [{stamp.Label}].", $"STAMP:{doc.Id}");
				NetworkManager.Instance?.BroadcastBureauEvent(new BureauEventPayload
				{
					EventType = "StampApplied",
					TargetId = doc.Id,
					Title = doc.Title,
					Sender = senderAcc.Callsign,
					AudienceScope = doc.AccessScope,
					AuthorCallsign = doc.AuthorCallsign,
					StampLabel = stamp.Label,
					StampColorHex = stamp.ColorHex
				}, excludePeerId: senderPeerId);
				break;
			}

			case "DeleteDispatch":
			{
				if (!isGmCall) { NetworkManager.Instance?.SendBureauFeedback(senderPeerId, false, "GM authorization required."); return; }
				SaveUndoSnapshot();
				bc.Dispatches.RemoveAll(d => d.Id == req.TargetId);
				SyncAndRefresh();
				NetworkManager.Instance?.SendBureauFeedback(senderPeerId, true, $"Deleted dispatch {req.TargetId}.");
				break;
			}

			case "PublishNews":
			{
				if (!isGmCall) { NetworkManager.Instance?.SendBureauFeedback(senderPeerId, false, "GM authorization required."); return; }
				NewsIssue issue = JsonSerializer.Deserialize<NewsIssue>(req.PayloadJson ?? "");
				if (issue == null || issue.Articles == null || issue.Articles.Count == 0)
				{
					NetworkManager.Instance?.SendBureauFeedback(senderPeerId, false, "Broadcast must contain at least one article.");
					return;
				}

				SaveUndoSnapshot();
				issue.Id = $"NEWS-{_activeLedger.CurrentCycle:D3}-{bc.NextNewsSequence++:D3}";
				issue.Cycle = _activeLedger.CurrentCycle;
				issue.TimestampUtc = DateTime.UtcNow.ToString("O");
				bc.NewsIssues.Add(issue);

				string hl = issue.Articles[0].Headline;
				_historyLog.AppendText($"[color=#ffcc44]- Galactic News {issue.Id} published: \"{hl}\"[/color]\n");
				SyncAndRefresh();
				NetworkManager.Instance?.SendBureauFeedback(senderPeerId, true, hl, issue.Id);
				NetworkManager.Instance?.BroadcastBureauEvent(new BureauEventPayload
				{
					EventType = issue.IsBreaking ? "BreakingNews" : "NewsPublished",
					TargetId = issue.Id,
					Title = hl,
					Sender = issue.BannerHeader,
					AudienceScope = issue.AudienceScope,
					IsBreaking = issue.IsBreaking
				}, excludePeerId: senderPeerId);
				break;
			}

			case "DeleteNews":
			{
				if (!isGmCall) { NetworkManager.Instance?.SendBureauFeedback(senderPeerId, false, "GM authorization required."); return; }
				SaveUndoSnapshot();
				bc.NewsIssues.RemoveAll(n => n.Id == req.TargetId);
				SyncAndRefresh();
				NetworkManager.Instance?.SendBureauFeedback(senderPeerId, true, $"Deleted broadcast {req.TargetId}.");
				break;
			}

			case "SaveRegistry":
			{
				if (!isGmCall) { NetworkManager.Instance?.SendBureauFeedback(senderPeerId, false, "GM authorization required."); return; }
				BureaucracyRegistryPack pack = JsonSerializer.Deserialize<BureaucracyRegistryPack>(req.PayloadJson ?? "");
				if (pack == null)
				{
					NetworkManager.Instance?.SendBureauFeedback(senderPeerId, false, "Invalid registry payload.");
					return;
				}
				SaveUndoSnapshot();
				bc.Seals = pack.Seals ?? new List<AsciiSealDef>();
				bc.Stamps = pack.Stamps ?? new List<StampDef>();
				bc.NewsOutlets = pack.NewsOutlets ?? new List<NewsOutletDef>();
				bc.DefaultsSeeded = true;
				_historyLog.AppendText("[color=#55ddff]- Updated Bureaucracy Registry (Seals, Stamps & News Outlets).[/color]\n");
				SyncAndRefresh();
				NetworkManager.Instance?.SendBureauFeedback(senderPeerId, true, "Saved & synced Bureaucracy Registry.");
				break;
			}
		}
	}

	private void OnOpenStartBattlePrompt()
	{
		_battleTitleInput.Text = $"Sector Engagement — Cycle {_activeLedger.CurrentCycle}";

		string existingSave = NebulousPathHelper.FindExistingPersistentFleetPath();
		bool canDistribute = NetworkManager.Instance != null &&
							 NetworkManager.Instance.IsHosting &&
							 NetworkManager.Instance.ConnectedPlayers.Count > 0;

		_battleSavePathInput.Text = existingSave;
		_battleShareSaveCheck.Disabled = !canDistribute;
		_battleShareSaveCheck.ButtonPressed = canDistribute && !string.IsNullOrEmpty(existingSave);
		_battleSavePathInput.Editable = _battleShareSaveCheck.ButtonPressed;
		_battleSaveBrowseBtn.Disabled = !_battleShareSaveCheck.ButtonPressed;

		_startBattlePrompt.PopupCentered(new Vector2I(540, 225));
	}

	private void HandleCommitBattleResolution(BattleResolutionPayload payload, List<ParsedShipState> alliedShips, bool syncAlliedDamage)
	{
		SaveUndoSnapshot();

		if (payload.AwardCredits > 0)
			_activeLedger.GlobalCredits += payload.AwardCredits;

		bool hasCargo = payload.AwardMinerals + payload.AwardGas + payload.AwardComponents + payload.AwardFuel > 0;
		if (hasCargo && !string.IsNullOrWhiteSpace(payload.TargetEntityName))
		{
			if (payload.TargetIsStation)
			{
				Station st = _activeLedger.Stations.Find(s => s.Name == payload.TargetEntityName);
				if (st != null)
				{
					st.StoredMinerals += payload.AwardMinerals;
					st.StoredGas += payload.AwardGas;
					st.StoredComponents += payload.AwardComponents;
					st.StoredFuel += payload.AwardFuel;
				}
			}
			else
			{
				Fleet fl = _activeLedger.Fleets.Find(f => f.Name == payload.TargetEntityName);
				if (fl != null && fl.Ships.Count > 0)
				{
					int remM = payload.AwardMinerals, remG = payload.AwardGas, remC = payload.AwardComponents, remF = payload.AwardFuel;
					foreach (Ship sh in fl.Ships)
					{
						ShipClassDef r = _activeLedger.ShipClasses.Find(c => c.ClassName == sh.ShipClass);
						int capM = r?.MaxMinerals ?? 99999;
						int capG = r?.MaxGas ?? 99999;
						int capC = r?.MaxComponents ?? 99999;
						int capF = r?.MaxFuel ?? 99999;

						if (remM > 0) { int a = Math.Min(remM, Math.Max(0, capM - sh.Minerals)); sh.Minerals += a; remM -= a; }
						if (remG > 0) { int a = Math.Min(remG, Math.Max(0, capG - sh.Gas)); sh.Gas += a; remG -= a; }
						if (remC > 0) { int a = Math.Min(remC, Math.Max(0, capC - sh.Components)); sh.Components += a; remC -= a; }
						if (remF > 0) { int a = Math.Min(remF, Math.Max(0, capF - sh.Fuel)); sh.Fuel += a; remF -= a; }
					}
					if (remM + remG + remC + remF > 0)
					{
						fl.Ships[0].Minerals += remM;
						fl.Ships[0].Gas += remG;
						fl.Ships[0].Components += remC;
						fl.Ships[0].Fuel += remF;
					}
				}
			}
		}

		if (!string.IsNullOrWhiteSpace(payload.ConsumablesAwarded))
		{
			_activeLedger.SalvagedConsumables ??= new List<string>();
			_activeLedger.SalvagedConsumables.Add($"[Cycle {_activeLedger.CurrentCycle} — {payload.BattleTitle}] {payload.ConsumablesAwarded}");
		}

		int syncedCount = 0;
		if (syncAlliedDamage && alliedShips != null && alliedShips.Count > 0)
		{
			List<Ship> allLedgerShips = _activeLedger.Fleets.SelectMany(f => f.Ships).ToList();
			HashSet<Ship> alreadySynced = new HashSet<Ship>();
			HashSet<string> incomingGuids = new HashSet<string>(
				alliedShips.Select(s => s.ShipKey).Where(k => !string.IsNullOrWhiteSpace(k)),
				StringComparer.OrdinalIgnoreCase);

			foreach (ParsedShipState parsed in alliedShips)
			{
				// 1. Exact Nebulous Ship GUID match across all Campaign Fleets
				Ship target = !string.IsNullOrWhiteSpace(parsed.ShipKey)
					? allLedgerShips.FirstOrDefault(sh =>
						!alreadySynced.Contains(sh) &&
						!string.IsNullOrWhiteSpace(sh.LastXmlShipKey) &&
						sh.LastXmlShipKey.Equals(parsed.ShipKey, StringComparison.OrdinalIgnoreCase))
					: null;

				// 2. Safe name fallback for unlinked/manually-added hulls (never hijacks another incoming GUID)
				if (target == null)
				{
					target = allLedgerShips
						.Where(sh => !alreadySynced.Contains(sh) && MatchesShipName(sh.Name, parsed.Name))
						.Where(sh => string.IsNullOrWhiteSpace(sh.LastXmlShipKey) || !incomingGuids.Contains(sh.LastXmlShipKey))
						.OrderByDescending(sh => !string.IsNullOrWhiteSpace(sh.Commander) && sh.Commander.Equals(parsed.PlayerName, StringComparison.OrdinalIgnoreCase))
						.ThenByDescending(sh => !string.IsNullOrWhiteSpace(sh.SourceFleetName) && sh.SourceFleetName.Equals(parsed.FleetName, StringComparison.OrdinalIgnoreCase))
						.ThenByDescending(sh => string.IsNullOrWhiteSpace(sh.LastXmlShipKey))
						.FirstOrDefault();
				}

				if (target == null) continue;
				alreadySynced.Add(target);

				target.LastXmlShipKey = parsed.ShipKey;
				target.HullSaveKey = parsed.HullSaveKey;
				target.PointCost = parsed.PointCost;
				if (string.IsNullOrWhiteSpace(target.Commander) && !parsed.IsBot)
					target.Commander = parsed.PlayerName ?? "";
				if (string.IsNullOrWhiteSpace(target.SourceFleetName))
					target.SourceFleetName = parsed.FleetName ?? "";

				target.DamageStatus = parsed.ShortDamageSummary;
				target.WreckStatus = parsed.WreckStateLabel;
				target.StructureHP = parsed.StructureHP;
				target.MaxStructureHP = parsed.MaxStructureHP;
				target.CrewLost = parsed.CrewLost;
				target.DcRestoresConsumed = parsed.DcRestoresUsed;
				target.FieldRestoresCapacity = parsed.TotalRestoreCapacity;
				target.FieldRestoresAvailable = parsed.RemainingRestores;

				target.DamagedParts = parsed.DamagedParts.Select(p => new ShipPartStatus
				{
					PartKey = p.PartKey,
					DisplayName = p.DisplayName,
					IsComponent = p.IsComponent,
					Destroyed = p.Destroyed,
					HP = p.HP,
					RepairFloor = p.RepairFloor,
					EstimatedMaxHP = p.EstimatedMaxHP,
					FunctioningThreshold = p.FunctioningThreshold
				}).ToList();

				target.MagazineStates = parsed.Magazines.Select(m => new ShipMagazineStatus
				{
					MagazineKey = m.MagazineKey,
					MunitionKey = m.MunitionKey,
					DisplayName = m.DisplayName,
					InitialQty = m.InitialQty,
					Expended = m.Expended
				}).ToList();

				syncedCount++;
			}
		}
		payload.AlliedShipsSynced = syncedCount;

		string col = payload.Outcome == "Victory" ? "#55ee88" : (payload.Outcome == "Defeat" ? "#ff6666" : "#ffcc44");
		_historyLog.AppendText($"\n[color={col}][b]⚔ {payload.BattleTitle} — {payload.Outcome.ToUpper()}[/b][/color]\n");
		_historyLog.AppendText($"- {payload.SummaryText}\n");
		if (payload.AwardCredits + payload.AwardMinerals + payload.AwardGas + payload.AwardComponents + payload.AwardFuel > 0)
		{
			_historyLog.AppendText($"- Salvage awarded ({payload.TargetEntityName}): {payload.AwardCredits} Cr, M:{payload.AwardMinerals} G:{payload.AwardGas} C:{payload.AwardComponents} F:{payload.AwardFuel}.\n");
		}
		if (!string.IsNullOrWhiteSpace(payload.ConsumablesAwarded))
		{
			_historyLog.AppendText($"[color=#ffcc55]- Recovered Munitions: {payload.ConsumablesAwarded}[/color]\n");
		}

		RefreshUI();
		NetworkManager.Instance?.BroadcastBattleResolved(_activeLedger, payload);
	}

	private static bool MatchesShipName(string ledgerShipName, string xmlShipName)
	{
		if (string.IsNullOrWhiteSpace(ledgerShipName) || string.IsNullOrWhiteSpace(xmlShipName))
			return false;
		if (ledgerShipName.Equals(xmlShipName, StringComparison.OrdinalIgnoreCase))
			return true;
		// Matches "Eternal Sunfire (381)" against XML Name "Eternal Sunfire"
		return ledgerShipName.StartsWith(xmlShipName + " (", StringComparison.OrdinalIgnoreCase);
	}

	private void OnAdvanceCycle()
	{
		SaveUndoSnapshot();

		List<CycleLogEntry> turnEntries = _activeLedger.AdvanceCycleDetailed();
		bool hadWarning = false;
		foreach (CycleLogEntry entry in turnEntries)
		{
			_historyLog.AppendText(entry.Message + "\n");
			if (entry.IsWarning) hadWarning = true;
		}

		WarRoomUX.TriggerTurnFeedback(hadWarning);
		WarRoomUX.PulseControl(_cycleSpinBox, new Color(0.4f, 0.95f, 1f));

		NetworkManager.Instance?.BroadcastCycleReport(_activeLedger, turnEntries);
		RefreshUI();
	}

	private void SyncAndRefresh()
	{
		NetworkManager.Instance?.BroadcastLedger(_activeLedger);
		RefreshUI();
	}

	private void RefreshUI()
	{
		bool isGm = NetworkManager.Instance == null || NetworkManager.Instance.IsGameMaster;

		_cycleSpinBox.SetValueNoSignal(_activeLedger.CurrentCycle);
		_undoBtn.Disabled = _undoHistory.Count == 0;

		if (isGm)
		{
			_creditsLabel.Text = "Global Credits:";
			_creditsSpinBox.Visible = true;
			_creditsSpinBox.SetValueNoSignal(_activeLedger.GlobalCredits);

			_rpLabel.Text = "Global RP:";
			_rpSpinBox.Visible = true;
			_rpSpinBox.SetValueNoSignal(_activeLedger.GlobalRP);
		}
		else
		{
			_creditsLabel.Text = $"Global Credits: {_activeLedger.GlobalCredits}";
			_creditsSpinBox.Visible = false;

			_rpLabel.Text = $"Global RP: {_activeLedger.GlobalRP}";
			_rpSpinBox.Visible = false;
		}

		foreach (Node child in _cardsContainer.GetChildren())
		{
			_cardsContainer.RemoveChild(child);
			child.QueueFree();
		}

		PlayerAccount localAcc = NetworkManager.Instance?.LocalAccount;

		foreach (var fleet in _activeLedger.Fleets)
		{
			FleetCard newCard = _fleetCardScene.Instantiate<FleetCard>();
			_cardsContainer.AddChild(newCard);

			bool ownedByCommander = !isGm && CampaignLedger.CanAccountAccess(fleet.Owner, localAcc);

			if (isGm)
			{
				newCard.OnEditRequested += (fleetToEdit) =>
				{
					_fleetModal.SetupModal(fleetToEdit, _activeLedger, commanderMode: false);
					_fleetModal.Visible = true;
				};
			}
			else if (ownedByCommander)
			{
				newCard.OnEditRequested += (fleetToEdit) =>
				{
					_fleetModal.SetupModal(fleetToEdit, _activeLedger, commanderMode: true);
					_fleetModal.Visible = true;
				};
			}

			newCard.SetupCard(fleet, ownedByCommander);
		}

		foreach (var station in _activeLedger.Stations)
		{
			StationCard newCard = _stationCardScene.Instantiate<StationCard>();
			_cardsContainer.AddChild(newCard);

			bool accessibleByCommander = !isGm && CampaignLedger.CanAccountAccess(station.Owner, localAcc);

			if (isGm)
			{
				newCard.OnEditRequested += (stationToEdit) =>
				{
					_stationModal.SetupModal(stationToEdit, _activeLedger);
					_stationModal.Visible = true;
				};
			}

			newCard.SetupCard(station, accessibleByCommander);
		}

		_techTreeTab?.Refresh(_activeLedger);
	}
}
