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
		SizeFlagsHorizontal = SizeFlags.ExpandFill;
		AddThemeConstantOverride("separation", 6);

		_nameInput = GetNode<LineEdit>("NameInput");
		_classLabel = GetNode<Godot.Label>("ClassLabel");
		_minBox = GetNode<SpinBox>("MinBox");
		_gasBox = GetNode<SpinBox>("GasBox");
		_compBox = GetNode<SpinBox>("CompBox");
		_fuelBox = GetNode<SpinBox>("FuelBox");
		_deleteBtn = GetNode<Button>("DeleteBtn");

		// Prevent ship name clipping and keep all controls aligned without horizontal scroll
		_nameInput.CustomMinimumSize = new Vector2(220, 0);
		_nameInput.SizeFlagsHorizontal = SizeFlags.ExpandFill;

		_classLabel.CustomMinimumSize = new Vector2(96, 0);

		foreach (SpinBox sb in new[] { _minBox, _gasBox, _compBox, _fuelBox })
		{
			sb.CustomMinimumSize = new Vector2(94, 0);
			sb.SizeFlagsHorizontal = SizeFlags.Fill;
		}

		_deleteBtn.CustomMinimumSize = new Vector2(32, 0);

		_loadoutInput = new TextEdit
		{
			PlaceholderText = "Loadout / ammo notes...",
			CustomMinimumSize = new Vector2(210, 42),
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

	public void SetCommanderMode(bool commanderOnly)
	{
		_nameInput.Editable = !commanderOnly;
		_minBox.Editable = !commanderOnly;
		_gasBox.Editable = !commanderOnly;
		_compBox.Editable = !commanderOnly;
		_fuelBox.Editable = !commanderOnly;
		_deleteBtn.Visible = !commanderOnly;
		_loadoutInput.Editable = true;
	}
}
