using Godot;
using System;
using System.Collections.Generic;

public partial class ShipEditRow : HBoxContainer
{
	public Action<Ship> OnDeleteRequested;
	private Ship _myShip;
	private CampaignLedger _activeLedger;
	private readonly List<string> _classOptionValues = new List<string>();

	private LineEdit _nameInput;
	private Godot.Label _classLabel;
	private OptionButton _classSelector;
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

		_classLabel.Visible = false;
		_classSelector = new OptionButton
		{
			CustomMinimumSize = new Vector2(120, 0),
			ClipText = true,
			TooltipText = "Change vessel class (GM only)"
		};
		_classSelector.ItemSelected += OnClassSelected;
		AddChild(_classSelector);
		MoveChild(_classSelector, _classLabel.GetIndex());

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
		_activeLedger = activeLedger;
		_nameInput.Text = shipData.Name;
		_loadoutInput.Text = (shipData.AmmoLoad == "Standard" || shipData.AmmoLoad == null) ? "" : shipData.AmmoLoad;

		_classSelector.Clear();
		_classOptionValues.Clear();
		int selectedIdx = -1;

		if (activeLedger?.ShipClasses != null)
		{
			for (int i = 0; i < activeLedger.ShipClasses.Count; i++)
			{
				string cn = activeLedger.ShipClasses[i].ClassName;
				_classSelector.AddItem(cn);
				_classOptionValues.Add(cn);
				if (cn != null && cn.Equals(shipData.ShipClass, StringComparison.OrdinalIgnoreCase))
					selectedIdx = i;
			}
		}

		if (selectedIdx < 0)
		{
			string raw = string.IsNullOrWhiteSpace(shipData.ShipClass) ? "Unknown" : shipData.ShipClass;
			_classSelector.AddItem($"{raw} (!)");
			_classOptionValues.Add(raw);
			selectedIdx = _classOptionValues.Count - 1;
		}

		_classSelector.Select(selectedIdx);
		ApplyCargoLimitsForClass(shipData.ShipClass);

		_minBox.Value = shipData.Minerals;
		_gasBox.Value = shipData.Gas;
		_compBox.Value = shipData.Components;
		_fuelBox.Value = shipData.Fuel;
	}

	private void OnClassSelected(long index)
	{
		int idx = (int)index;
		if (_myShip == null || idx < 0 || idx >= _classOptionValues.Count) return;

		_myShip.ShipClass = _classOptionValues[idx];
		ApplyCargoLimitsForClass(_myShip.ShipClass);
	}

	private void ApplyCargoLimitsForClass(string className)
	{
		ShipClassDef rules = _activeLedger?.ShipClasses?.Find(c =>
			c.ClassName != null && c.ClassName.Equals(className, StringComparison.OrdinalIgnoreCase));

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
	}

	public void SetCommanderMode(bool commanderOnly)
	{
		_nameInput.Editable = !commanderOnly;
		_classSelector.Disabled = commanderOnly;
		_minBox.Editable = !commanderOnly;
		_gasBox.Editable = !commanderOnly;
		_compBox.Editable = !commanderOnly;
		_fuelBox.Editable = !commanderOnly;
		_deleteBtn.Visible = !commanderOnly;
		_loadoutInput.Editable = true;
	}
}
