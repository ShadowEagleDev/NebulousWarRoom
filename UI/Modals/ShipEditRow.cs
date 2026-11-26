// ShipEditRow.cs
using Godot;
using System;

public partial class ShipEditRow : HBoxContainer
{
	public Action<Ship> OnDeleteRequested;
	private Ship _myShip;

	private LineEdit _nameInput;
	private Godot.Label _classLabel;
	private SpinBox _minBox, _gasBox, _compBox, _fuelBox;
	private TextEdit _loadoutInput;
	private Button _deleteBtn;

	public override void _Ready()
	{
		_nameInput = GetNode<LineEdit>("NameInput");
		_classLabel = GetNode<Godot.Label>("ClassLabel");
		_minBox = GetNode<SpinBox>("MinBox");
		_gasBox = GetNode<SpinBox>("GasBox");
		_compBox = GetNode<SpinBox>("CompBox");
		_fuelBox = GetNode<SpinBox>("FuelBox");
		_deleteBtn = GetNode<Button>("DeleteBtn");

		// Spawn the Loadout TextEdit purely in code (no .tscn edits needed)
		_loadoutInput = new TextEdit
		{
			PlaceholderText = "Loadout / ammo notes...",
			CustomMinimumSize = new Vector2(180, 42),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			WrapMode = TextEdit.LineWrappingMode.Boundary
		};
		AddChild(_loadoutInput);
		MoveChild(_loadoutInput, _deleteBtn.GetIndex());

		_nameInput.TextChanged += (newText) => { if (_myShip != null) _myShip.Name = newText; };
		_minBox.ValueChanged += (val) => { if (_myShip != null) _myShip.Minerals = (int)val; };
		_gasBox.ValueChanged += (val) => { if (_myShip != null) _myShip.Gas = (int)val; };
		_compBox.ValueChanged += (val) => { if (_myShip != null) _myShip.Components = (int)val; };
		_fuelBox.ValueChanged += (val) => { if (_myShip != null) _myShip.Fuel = (int)val; };
		_loadoutInput.TextChanged += () => { if (_myShip != null) _myShip.AmmoLoad = _loadoutInput.Text; };

		_deleteBtn.Pressed += () => OnDeleteRequested?.Invoke(_myShip);
	}

	public void SetupRow(Ship shipData, CampaignLedger activeLedger)
	{
		_myShip = shipData;
		_nameInput.Text = shipData.Name;
		_classLabel.Text = $"[{shipData.ShipClass}]";
		_loadoutInput.Text = (shipData.AmmoLoad == "Standard" || shipData.AmmoLoad == null) ? "" : shipData.AmmoLoad;

		ShipClassDef rules = activeLedger.ShipClasses.Find(c => c.ClassName == shipData.ShipClass);

		if (rules != null)
		{
			_minBox.MaxValue = rules.MaxMinerals;
			_gasBox.MaxValue = rules.MaxGas;
			_compBox.MaxValue = rules.MaxComponents;
			_fuelBox.MaxValue = rules.MaxFuel;
		}
		else
		{
			_minBox.MaxValue = 99999;
			_gasBox.MaxValue = 99999;
			_compBox.MaxValue = 99999;
			_fuelBox.MaxValue = 99999;
		}

		_minBox.Value = shipData.Minerals;
		_gasBox.Value = shipData.Gas;
		_compBox.Value = shipData.Components;
		_fuelBox.Value = shipData.Fuel;
	}
}
