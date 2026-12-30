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
	private Button _transferBtn;
	private Button _tradesBtn;
	private Button _startBattleBtn;
	private BattleResolverOverlay _battleOverlay;
	private ConfirmationDialog _startBattlePrompt;
	private LineEdit _battleTitleInput;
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

		Node statusBar = _rpLabel.GetParent();
		_roleBadgeLabel = new Godot.Label
		{
			Text = "",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			HorizontalAlignment = HorizontalAlignment.Right
		};
		statusBar.AddChild(_roleBadgeLabel);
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

		_startBattlePrompt = new ConfirmationDialog
		{
			Title = "Initiate Combat Lockout",
			OkButtonText = "Engage Battle Stations"
		};
		VBoxContainer promptBox = new VBoxContainer();
		promptBox.AddChild(new Godot.Label { Text = "Enter Battle / Sector Name (locks all Commander terminals):" });
		_battleTitleInput = new LineEdit { Text = $"Battle of Cycle {_activeLedger.CurrentCycle}" };
		promptBox.AddChild(_battleTitleInput);
		_startBattlePrompt.AddChild(promptBox);
		_startBattlePrompt.Confirmed += () =>
		{
			NetworkManager.Instance?.StartBattle(_battleTitleInput.Text);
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
			_commsBtn.Text = "Comms / Accounts";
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
		newStation.Modules.Add(new Module { Name = "Basic Cargo Hold", ModuleType = "Warehouse", WarehouseSize = 500 });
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

	private void OnOpenStartBattlePrompt()
	{
		_battleTitleInput.Text = $"Sector Engagement — Cycle {_activeLedger.CurrentCycle}";
		_startBattlePrompt.PopupCentered(new Vector2I(430, 130));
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
			foreach (ParsedShipState parsed in alliedShips)
			{
				foreach (Fleet fl in _activeLedger.Fleets)
				{
					foreach (Ship sh in fl.Ships)
					{
						if (!MatchesShipName(sh.Name, parsed.Name)) continue;

						sh.LastXmlShipKey = parsed.ShipKey;
						sh.HullSaveKey = parsed.HullSaveKey;
						sh.DamageStatus = parsed.ShortDamageSummary;
						sh.WreckStatus = parsed.WreckStateLabel;
						sh.StructureHP = parsed.StructureHP;
						sh.MaxStructureHP = parsed.MaxStructureHP;
						sh.CrewLost = parsed.CrewLost;
						sh.DcRestoresConsumed = parsed.DcRestoresUsed;
						sh.FieldRestoresCapacity = parsed.TotalRestoreCapacity;
						sh.FieldRestoresAvailable = parsed.RemainingRestores;

						sh.DamagedParts = parsed.DamagedParts.Select(p => new ShipPartStatus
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

						sh.MagazineStates = parsed.Magazines.Select(m => new ShipMagazineStatus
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
