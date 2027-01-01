using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Xml.Linq;

public partial class FleetEditorModal : ColorRect
{
	public Action<Fleet, Fleet> OnSaveRequested;
	public Action<Fleet> OnDeleteFleetRequested;
	public Action OnCancelRequested;

	private Fleet _originalFleet;
	private Fleet _workingFleet;
	private CampaignLedger _masterLedger;
	private bool _commanderMode = false;

	private PackedScene _shipRowScene = GD.Load<PackedScene>(ScenePaths.ShipEditRow);

	private PanelContainer _windowNode;
	private LineEdit _fleetNameInput;
	private VBoxContainer _shipsContainer;

	private Control _addShipBox;
	private LineEdit _newShipNameInput;
	private OptionButton _newShipClassSelector;
	private Button _addShipBtn;

	private Button _deleteFleetBtn;
	private Button _cancelBtn;
	private Button _saveBtn;

	// Code-injected ownership row
	private HBoxContainer _ownerRow;
	private OptionButton _ownerSelector;
	private Godot.Label _modeHintLabel;
	private Button _appendFleetBtn;
	private FileDialog _appendFleetDialog;

	private bool _isDragging = false;

	public override void _Ready()
	{
		_windowNode = GetNode<PanelContainer>("Window");
		_fleetNameInput = GetNode<LineEdit>("Window/VBoxContainer/FleetNameInput");
		_shipsContainer = GetNode<VBoxContainer>("Window/VBoxContainer/ScrollContainer/ShipsContainer");

		_addShipBox = GetNode<Control>("Window/VBoxContainer/AddShipBox");
		_newShipNameInput = GetNode<LineEdit>("Window/VBoxContainer/AddShipBox/NewShipName");
		_newShipClassSelector = GetNode<OptionButton>("Window/VBoxContainer/AddShipBox/NewShipClass");
		_addShipBtn = GetNode<Button>("Window/VBoxContainer/AddShipBox/AddShipBtn");

		_deleteFleetBtn = GetNode<Button>("Window/VBoxContainer/BottomButtons/DeleteFleetBtn");
		_cancelBtn = GetNode<Button>("Window/VBoxContainer/BottomButtons/CancelBtn");
		_saveBtn = GetNode<Button>("Window/VBoxContainer/BottomButtons/SaveBtn");

		BuildOwnershipRow();

		_windowNode.GuiInput += OnWindowGuiInput;
		_fleetNameInput.TextChanged += (newText) => { if (_workingFleet != null) _workingFleet.Name = newText; };

		_addShipBtn.Pressed += OnAddShip;
		_deleteFleetBtn.Pressed += () => OnDeleteFleetRequested?.Invoke(_originalFleet);
		_cancelBtn.Pressed += () => OnCancelRequested?.Invoke();
		_saveBtn.Pressed += () => OnSaveRequested?.Invoke(_originalFleet, _workingFleet);

		_appendFleetDialog = new FileDialog
		{
			Title = "Append Nebulous .fleet Into This Campaign Fleet",
			FileMode = FileDialog.FileModeEnum.OpenFile,
			Access = FileDialog.AccessEnum.Filesystem,
			Filters = new[] { "*.fleet ; Nebulous Fleet XML", "*.xml ; XML Files" }
		};
		_appendFleetDialog.FileSelected += OnAppendFleetFileSelected;
		AddChild(_appendFleetDialog);
	}

	private void BuildOwnershipRow()
	{
		Node mainVBox = GetNode("Window/VBoxContainer");
		int insertIdx = _fleetNameInput.GetIndex() + 1;

		_ownerRow = new HBoxContainer();
		_ownerRow.AddThemeConstantOverride("separation", 8);

		_ownerRow.AddChild(new Godot.Label { Text = "Assigned Command:" });

		_ownerSelector = new OptionButton { CustomMinimumSize = new Vector2(210, 0) };
		_ownerSelector.ItemSelected += (idx) =>
		{
			if (_workingFleet != null)
				_workingFleet.Owner = _ownerSelector.GetItemText((int)idx);
		};
		_ownerRow.AddChild(_ownerSelector);

		_modeHintLabel = new Godot.Label
		{
			Text = "",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			HorizontalAlignment = HorizontalAlignment.Right
		};
		_modeHintLabel.AddThemeColorOverride("font_color", new Color(0.65f, 0.80f, 0.95f));
		_ownerRow.AddChild(_modeHintLabel);

		_appendFleetBtn = new Button
		{
			Text = "+ Append .fleet",
			TooltipText = "Append another player's Nebulous .fleet file directly into this Campaign Fleet (keeps Ship GUIDs)"
		};
		_appendFleetBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.62f));
		_appendFleetBtn.Pressed += OnOpenAppendFleetDialog;
		_ownerRow.AddChild(_appendFleetBtn);

		Button engBtn = new Button
		{
			Text = "⚙ Engineering & Repairs",
			TooltipText = "Open Field Repairs, Restore Crafting, Wharf Overhauls & Wreck Ops for this fleet"
		};
		engBtn.AddThemeColorOverride("font_color", new Color(1f, 0.82f, 0.38f));
		engBtn.Pressed += () =>
		{
			Fleet target = _originalFleet;
			OnCancelRequested?.Invoke();
			if (target != null)
				FleetEngineeringModal.RequestOpen?.Invoke(target, !_commanderMode);
		};
		_ownerRow.AddChild(engBtn);

		mainVBox.AddChild(_ownerRow);
		mainVBox.MoveChild(_ownerRow, insertIdx);
	}

	private void OnOpenAppendFleetDialog()
	{
		if (_commanderMode) return;
		ConfigFile cfg = new ConfigFile();
		if (cfg.Load("user://nebulous_paths.cfg") == Error.Ok)
		{
			string baseDir = (string)cfg.GetValue("nebulous", "base_dir", "");
			string fleetsDir = Path.Combine(baseDir, "Saves", "Fleets");
			if (Directory.Exists(fleetsDir)) _appendFleetDialog.CurrentDir = fleetsDir;
			else if (Directory.Exists(baseDir)) _appendFleetDialog.CurrentDir = baseDir;
		}
		_appendFleetDialog.PopupCenteredRatio(0.70f);
	}

	private void OnAppendFleetFileSelected(string filePath)
	{
		if (_commanderMode || _workingFleet == null) return;
		try
		{
			string globalPath = ProjectSettings.GlobalizePath(filePath);
			XDocument doc = XDocument.Load(globalPath);
			FleetImportResult parsed = NebulousSaveProcessor.ParseFleetFile(doc, _masterLedger?.ShipClasses);
			if (parsed?.ParsedFleet == null || parsed.ParsedFleet.Ships.Count == 0)
			{
				_modeHintLabel.Text = "No ships found in selected .fleet file.";
				return;
			}

			foreach (Ship s in parsed.ParsedFleet.Ships)
			{
				_workingFleet.Ships.Add(s);
			}

			_modeHintLabel.Text = $"Appended {parsed.ParsedFleet.Ships.Count} ship(s) from '{parsed.ParsedFleet.Name}'. Click Save Changes.";
			RedrawRows();
			WarRoomUX.PlayNotifyFeedback();

			UnknownClassResolverModal.RequestResolve?.Invoke(parsed.ParsedFleet.Ships, () =>
			{
				_newShipClassSelector.Clear();
				foreach (var shipClass in _masterLedger.ShipClasses)
					_newShipClassSelector.AddItem(shipClass.ClassName);
				RedrawRows();
			});
		}
		catch (Exception ex)
		{
			_modeHintLabel.Text = $"Append failed: {ex.Message}";
			WarRoomUX.PlayAlertFeedback();
		}
	}

	private void OnWindowGuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton mb)
		{
			if (mb.ButtonIndex == MouseButton.Left)
				_isDragging = mb.Pressed;
		}
		else if (@event is InputEventMouseMotion mm && _isDragging)
		{
			_windowNode.Position += mm.Relative;
		}
	}

	private void OnAddShip()
	{
		if (_commanderMode) return;
		string newName = _newShipNameInput.Text.Trim();
		if (string.IsNullOrEmpty(newName)) return;

		string selectedClass = _newShipClassSelector.GetItemText(_newShipClassSelector.Selected);
		ShipClassDef def = _masterLedger?.ShipClasses?.Find(c => c.ClassName == selectedClass);
		int defaultCap = _masterLedger?.Rules?.DefaultTenderRestoreCapacity ?? 12;
		int tenderCap = (def != null && def.DefaultTenderRestores > 0) ? def.DefaultTenderRestores : defaultCap;

		Ship added = new Ship
		{
			Name = newName,
			ShipClass = selectedClass,
			IsReplenishmentVessel = def?.IsReplenishmentVessel ?? false,
			IsVirtualOffMap = def?.IsVirtualOffMap ?? false,
			TenderRestoreCapacity = (def?.IsReplenishmentVessel ?? false) ? tenderCap : 0,
			TenderRestorePool = (def?.IsReplenishmentVessel ?? false) ? tenderCap : 0
		};
		_workingFleet.Ships.Add(added);

		_newShipNameInput.Text = "";
		RedrawRows();
	}

	public void SetupModal(Fleet fleetData, CampaignLedger masterLedger, bool commanderMode = false)
	{
		_originalFleet = fleetData;
		_masterLedger = masterLedger;
		_commanderMode = commanderMode;

		string json = JsonSerializer.Serialize(fleetData);
		_workingFleet = JsonSerializer.Deserialize<Fleet>(json);

		_fleetNameInput.Text = _workingFleet.Name;
		_fleetNameInput.Editable = !commanderMode;

		_addShipBox.Visible = !commanderMode;
		_deleteFleetBtn.Visible = !commanderMode;
		_appendFleetBtn.Visible = !commanderMode;
		_ownerSelector.Disabled = commanderMode;
		_saveBtn.Text = commanderMode ? "Submit Loadout Updates" : "Save Changes";
		_modeHintLabel.Text = commanderMode
			? "Commander View: Edit ship Loadout / Ammo notes and submit to High Command."
			: "";

		// Populate owner dropdown
		_ownerSelector.Clear();
		List<string> owners = _masterLedger.GetAssignableOwnerOptions(isStation: false);
		string currentOwner = string.IsNullOrWhiteSpace(_workingFleet.Owner) ? "Unassigned" : _workingFleet.Owner;
		if (!owners.Contains(currentOwner)) owners.Add(currentOwner);

		int selectIdx = 0;
		for (int i = 0; i < owners.Count; i++)
		{
			_ownerSelector.AddItem(owners[i]);
			if (owners[i].Equals(currentOwner, StringComparison.OrdinalIgnoreCase))
				selectIdx = i;
		}
		_ownerSelector.Select(selectIdx);

		_newShipClassSelector.Clear();
		foreach (var shipClass in _masterLedger.ShipClasses)
		{
			_newShipClassSelector.AddItem(shipClass.ClassName);
		}

		RedrawRows();
	}

	private void RedrawRows()
	{
		foreach (Node child in _shipsContainer.GetChildren())
		{
			_shipsContainer.RemoveChild(child);
			child.QueueFree();
		}

		foreach (var ship in _workingFleet.Ships)
		{
			ShipEditRow newRow = _shipRowScene.Instantiate<ShipEditRow>();
			_shipsContainer.AddChild(newRow);

			newRow.OnDeleteRequested += (shipToDelete) =>
			{
				if (_commanderMode) return;
				_workingFleet.Ships.Remove(shipToDelete);
				RedrawRows();
			};
			newRow.SetupRow(ship, _masterLedger);
			newRow.SetCommanderMode(_commanderMode);
		}
	}
}
