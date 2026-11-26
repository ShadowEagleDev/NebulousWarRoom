using Godot;
using System;

public partial class FleetCard : PanelContainer
{
	// Shouts to the Dashboard to open the Editor!
	public Action<Fleet> OnEditRequested;
	private Fleet _myFleet;

	private PackedScene _shipRowScene = GD.Load<PackedScene>(ScenePaths.ShipRow);

	private Godot.Label _nameLabel;
	private Godot.Label _resourceLabel;
	private Godot.Label _fuelLabel;
	private VBoxContainer _shipRowsContainer;

	// The invisible button covering the card
	private Button _editOverlayBtn;

	public override void _Ready()
	{
		_nameLabel = GetNode<Godot.Label>("VBoxContainer/HeaderBox/FleetNameLabel");
		_resourceLabel = GetNode<Godot.Label>("VBoxContainer/HBoxContainer/ResourceLabel");
		_fuelLabel = GetNode<Godot.Label>("VBoxContainer/HBoxContainer/FuelLabel");
		_shipRowsContainer = GetNode<VBoxContainer>("VBoxContainer/ShipRowsContainer");

		_editOverlayBtn = GetNode<Button>("EditOverlayBtn");

		// When you click anywhere on the card, request the Edit pop-up!
		_editOverlayBtn.Pressed += () =>
		{
			OnEditRequested?.Invoke(_myFleet);
		};
	}

	public void SetupCard(Fleet fleetData)
	{
		_myFleet = fleetData;
		_nameLabel.Text = fleetData.Name;
		_resourceLabel.Text = $"Min: {fleetData.TotalMinerals} | Gas: {fleetData.TotalGas} | Comp: {fleetData.TotalComponents}";
		_fuelLabel.Text = $"Fuel: {fleetData.TotalFuel}";

		foreach (Node child in _shipRowsContainer.GetChildren())
		{
			_shipRowsContainer.RemoveChild(child);
			child.QueueFree();
		}

		foreach (var ship in fleetData.Ships)
		{
			ShipRow newRow = _shipRowScene.Instantiate<ShipRow>();
			_shipRowsContainer.AddChild(newRow);

			newRow.SetupRow(ship);
		}
	}
}
