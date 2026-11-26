using Godot;
using System;

public partial class ClassEditRow : HBoxContainer
{
	public Action<ShipClassDef> OnDeleteRequested;
	private ShipClassDef _myClassDef;

	private LineEdit _classNameInput;
	private SpinBox _minBox, _gasBox, _compBox, _fuelBox;
	private Button _deleteBtn;

	public override void _Ready()
	{
		_classNameInput = GetNode<LineEdit>("ClassNameInput");
		_minBox = GetNode<SpinBox>("MinBox");
		_gasBox = GetNode<SpinBox>("GasBox");
		_compBox = GetNode<SpinBox>("CompBox");
		_fuelBox = GetNode<SpinBox>("FuelBox");
		_deleteBtn = GetNode<Button>("DeleteBtn");

		_minBox.MaxValue = 999999;
		_gasBox.MaxValue = 999999;
		_compBox.MaxValue = 999999;
		_fuelBox.MaxValue = 999999;

		// Instantly save changes to the clone
		_classNameInput.TextChanged += (newText) => _myClassDef.ClassName = newText;
		_minBox.ValueChanged += (val) => _myClassDef.MaxMinerals = (int)val;
		_gasBox.ValueChanged += (val) => _myClassDef.MaxGas = (int)val;
		_compBox.ValueChanged += (val) => _myClassDef.MaxComponents = (int)val;
		_fuelBox.ValueChanged += (val) => _myClassDef.MaxFuel = (int)val;

		_deleteBtn.Pressed += () => OnDeleteRequested?.Invoke(_myClassDef);
	}

	public void SetupRow(ShipClassDef classDef)
	{
		_myClassDef = classDef;
		_classNameInput.Text = classDef.ClassName;
		_minBox.Value = classDef.MaxMinerals;
		_gasBox.Value = classDef.MaxGas;
		_compBox.Value = classDef.MaxComponents;
		_fuelBox.Value = classDef.MaxFuel;
	}
}
