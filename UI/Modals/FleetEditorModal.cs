using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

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

		mainVBox.AddChild(_ownerRow);
		mainVBox.MoveChild(_ownerRow, insertIdx);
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
		_workingFleet.Ships.Add(new Ship { Name = newName, ShipClass = selectedClass });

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
