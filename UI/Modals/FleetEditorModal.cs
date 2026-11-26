using Godot;
using System;
using System.Text.Json;

public partial class FleetEditorModal : ColorRect
{
	public Action<Fleet, Fleet> OnSaveRequested;
	public Action<Fleet> OnDeleteFleetRequested;
	public Action OnCancelRequested;

	private Fleet _originalFleet;
	private Fleet _workingFleet;

	private CampaignLedger _masterLedger;

	private PackedScene _shipRowScene = GD.Load<PackedScene>(ScenePaths.ShipEditRow);

	private PanelContainer _windowNode;
	private LineEdit _fleetNameInput;
	private VBoxContainer _shipsContainer;

	private LineEdit _newShipNameInput;
	private OptionButton _newShipClassSelector;
	private Button _addShipBtn;

	private Button _deleteFleetBtn;
	private Button _cancelBtn;
	private Button _saveBtn;

	private bool _isDragging = false;

	public override void _Ready()
	{
		_windowNode = GetNode<PanelContainer>("Window");
		_fleetNameInput = GetNode<LineEdit>("Window/VBoxContainer/FleetNameInput");
		_shipsContainer = GetNode<VBoxContainer>("Window/VBoxContainer/ScrollContainer/ShipsContainer");

		_newShipNameInput = GetNode<LineEdit>("Window/VBoxContainer/AddShipBox/NewShipName");
		_newShipClassSelector = GetNode<OptionButton>("Window/VBoxContainer/AddShipBox/NewShipClass");
		_addShipBtn = GetNode<Button>("Window/VBoxContainer/AddShipBox/AddShipBtn");

		_deleteFleetBtn = GetNode<Button>("Window/VBoxContainer/BottomButtons/DeleteFleetBtn");
		_cancelBtn = GetNode<Button>("Window/VBoxContainer/BottomButtons/CancelBtn");
		_saveBtn = GetNode<Button>("Window/VBoxContainer/BottomButtons/SaveBtn");

		_windowNode.GuiInput += OnWindowGuiInput;
		_fleetNameInput.TextChanged += (newText) => _workingFleet.Name = newText;

		_addShipBtn.Pressed += OnAddShip;
		_deleteFleetBtn.Pressed += () => OnDeleteFleetRequested?.Invoke(_originalFleet);
		_cancelBtn.Pressed += () => OnCancelRequested?.Invoke();
		_saveBtn.Pressed += () => OnSaveRequested?.Invoke(_originalFleet, _workingFleet);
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
		string newName = _newShipNameInput.Text.Trim();
		if (string.IsNullOrEmpty(newName)) return;

		string selectedClass = _newShipClassSelector.GetItemText(_newShipClassSelector.Selected);
		_workingFleet.Ships.Add(new Ship { Name = newName, ShipClass = selectedClass });

		_newShipNameInput.Text = "";
		RedrawRows();
	}

	public void SetupModal(Fleet fleetData, CampaignLedger masterLedger)
	{
		_originalFleet = fleetData;
		_masterLedger = masterLedger;

		string json = JsonSerializer.Serialize(fleetData);
		_workingFleet = JsonSerializer.Deserialize<Fleet>(json);

		_fleetNameInput.Text = _workingFleet.Name;

		Vector2 screenSize = GetViewportRect().Size;
		_windowNode.Position = new Vector2((screenSize.X - 600) / 2, (screenSize.Y - 400) / 2);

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
				_workingFleet.Ships.Remove(shipToDelete);
				RedrawRows();
			};
			newRow.SetupRow(ship, _masterLedger);
		}
	}
}
