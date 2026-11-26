using Godot;
using System;
using System.Collections.Generic;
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
	private Godot.Label _creditsLabel;
	private Godot.Label _rpLabel;

	// --- MAIN CONTAINERS & DIALOGS ---
	private FlowContainer _cardsContainer;
	private FileDialog _loadDialog;
	private FileDialog _saveDialog;
	private ConfirmationDialog _clearLogDialog;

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

		Button advanceBtn = GetNode<Button>("VBoxContainer/HBoxContainer/AdvanceButton");
		Button saveBtn = GetNode<Button>("VBoxContainer/HBoxContainer/SaveCampaignButton");
		Button loadBtn = GetNode<Button>("VBoxContainer/HBoxContainer/LoadCampaignButton");
		Button settingsBtn = GetNode<Button>("VBoxContainer/HBoxContainer/SettingsBtn");
		Button transferBtn = GetNode<Button>("VBoxContainer/HBoxContainer/TransferBtn");

		SetupCycleAndUndoControls(advanceBtn);

		_cardsContainer = GetNode<FlowContainer>("VBoxContainer/HSplitContainer/ScrollContainer/CardsContainer");
		_loadDialog = GetNode<FileDialog>("CpgnLoadDialog");
		_saveDialog = GetNode<FileDialog>("CpgnSaveDialog");

		_stationNameInput = GetNode<LineEdit>("VBoxContainer/HSplitContainer/VBoxContainer/HBoxContainer/StationNameInput");
		Button addStationBtn = GetNode<Button>("VBoxContainer/HSplitContainer/VBoxContainer/HBoxContainer/AddStationBtn");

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
		if (advanceBtn != null) advanceBtn.Pressed += OnAdvanceCycle;
		if (addStationBtn != null) addStationBtn.Pressed += OnAddStation;
		if (addFleetBtn != null) addFleetBtn.Pressed += OnAddFleet;

		if (saveBtn != null) saveBtn.Pressed += () => _saveDialog.PopupCenteredRatio(0.7f);
		if (loadBtn != null) loadBtn.Pressed += () => _loadDialog.PopupCenteredRatio(0.7f);

		_saveDialog.FileSelected += (path) => CpgnSaveManager.SaveCampaign(_activeLedger, path);
		_loadDialog.FileSelected += (path) =>
		{
			_activeLedger = CpgnSaveManager.LoadCampaign(path);
			_undoHistory.Clear();
			_historyLog.AppendText($"[color=gray]Loaded campaign at Cycle {_activeLedger.CurrentCycle}.[/color]\n");
			RefreshUI();
		};

		// --- WIRE SETTINGS MODAL ---
		settingsBtn.Pressed += () =>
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
			RefreshUI();
		};

		// --- WIRE FLEET MODAL ---
		_fleetModal.OnCancelRequested += () => _fleetModal.Visible = false;
		_fleetModal.OnSaveRequested += (oldFleet, newFleet) =>
		{
			SaveUndoSnapshot();
			int index = _activeLedger.Fleets.FindIndex(f => f == oldFleet || f.Name == oldFleet.Name);
			if (index != -1) _activeLedger.Fleets[index] = newFleet;
			_fleetModal.Visible = false;
			RefreshUI();
		};
		_fleetModal.OnDeleteFleetRequested += (fleet) =>
		{
			SaveUndoSnapshot();
			_activeLedger.Fleets.Remove(fleet);
			_fleetModal.Visible = false;
			RefreshUI();
		};

		// --- WIRE STATION MODAL ---
		_stationModal.OnCancelRequested += () => _stationModal.Visible = false;
		_stationModal.OnSaveRequested += (oldStation, newStation) =>
		{
			SaveUndoSnapshot();
			int index = _activeLedger.Stations.FindIndex(s => s == oldStation || s.Name == oldStation.Name);
			if (index != -1) _activeLedger.Stations[index] = newStation;
			_stationModal.Visible = false;
			RefreshUI();
		};
		_stationModal.OnDeleteStationRequested += (station) =>
		{
			SaveUndoSnapshot();
			_activeLedger.Stations.Remove(station);
			_stationModal.Visible = false;
			RefreshUI();
		};

		// --- WIRE TRANSFER MODAL ---
		transferBtn.Pressed += () =>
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
			RefreshUI();
		};

		Callable.From(SetupTechTreeTab).CallDeferred();
		RefreshUI();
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
		Node parent = GetParent();
		while (parent != null && parent is not TabContainer)
		{
			parent = parent.GetParent();
		}

		if (parent is TabContainer tabContainer)
		{
			_techTreeTab = new TechTreeTab { Name = "Tech Tree" };
			tabContainer.AddChild(_techTreeTab);

			_techTreeTab.OnBeforeMutate += SaveUndoSnapshot;
			_techTreeTab.OnLedgerChanged += (msg) =>
			{
				if (!string.IsNullOrEmpty(msg))
				{
					_historyLog.AppendText(msg + "\n");
				}
				RefreshUI();
			};

			_techTreeTab.Refresh(_activeLedger);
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
		RefreshUI();
	}

	private void OnAddFleet()
	{
		string newName = _fleetNameInput.Text.Trim();
		if (string.IsNullOrEmpty(newName)) return;

		SaveUndoSnapshot();
		Fleet newFleet = new Fleet { Name = newName };
		_activeLedger.Fleets.Add(newFleet);

		_fleetNameInput.Text = "";
		RefreshUI();
	}

	private void OnAdvanceCycle()
	{
		SaveUndoSnapshot();

		List<string> turnReport = _activeLedger.AdvanceCycle();
		foreach (string line in turnReport)
		{
			_historyLog.AppendText(line + "\n");
		}

		bool hadWarning = turnReport.Exists(l => l.Contains("WARNING") || l.Contains("lacked"));
		WarRoomUX.TriggerTurnFeedback(hadWarning);
		WarRoomUX.PulseControl(_cycleSpinBox, new Color(0.4f, 0.95f, 1f));

		RefreshUI();
	}

	private void RefreshUI()
	{
		_cycleSpinBox.SetValueNoSignal(_activeLedger.CurrentCycle);
		_undoBtn.Disabled = _undoHistory.Count == 0;
		_creditsLabel.Text = $"Global Credits: {_activeLedger.GlobalCredits}";
		_rpLabel.Text = $"Global RP: {_activeLedger.GlobalRP}";

		foreach (Node child in _cardsContainer.GetChildren())
		{
			_cardsContainer.RemoveChild(child);
			child.QueueFree();
		}

		foreach (var fleet in _activeLedger.Fleets)
		{
			FleetCard newCard = _fleetCardScene.Instantiate<FleetCard>();
			_cardsContainer.AddChild(newCard);

			newCard.OnEditRequested += (fleetToEdit) =>
			{
				_fleetModal.SetupModal(fleetToEdit, _activeLedger);
				_fleetModal.Visible = true;
			};

			newCard.SetupCard(fleet);
		}

		foreach (var station in _activeLedger.Stations)
		{
			StationCard newCard = _stationCardScene.Instantiate<StationCard>();
			_cardsContainer.AddChild(newCard);

			newCard.OnEditRequested += (stationToEdit) =>
			{
				_stationModal.SetupModal(stationToEdit);
				_stationModal.Visible = true;
			};

			newCard.SetupCard(station);
		}

		_techTreeTab?.Refresh(_activeLedger);
	}
}
