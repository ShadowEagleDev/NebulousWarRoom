using Godot;
using System;

public partial class ModuleEditRow : HBoxContainer
{
	public Action<Module> OnDeleteRequested;
	private Module _myModule;

	private LineEdit _nameInput;
	private Godot.Label _typeLabel;
	private SpinBox _statBox1, _statBox2;
	private Button _deleteBtn;

	public override void _Ready()
	{
		_nameInput = GetNode<LineEdit>("NameInput");
		_typeLabel = GetNode<Godot.Label>("ClassLabel"); 
		
		// Ensure these match the names in your Scene dock perfectly!
		_statBox1 = GetNode<SpinBox>("StatBox1");
		_statBox2 = GetNode<SpinBox>("StatBox2");
		_deleteBtn = GetNode<Button>("DeleteBtn");

		// --- THE FIX: This permanently destroys the 100 cap ---
		_statBox1.MaxValue = 999999;
		_statBox2.MaxValue = 999999;

		_nameInput.TextChanged += (newText) => _myModule.Name = newText;
		
		_statBox1.ValueChanged += (val) => 
		{
			if (_myModule.ModuleType == "Production") _myModule.MineralIncome = (int)val;
			else if (_myModule.ModuleType == "Gas") _myModule.GasIncome = (int)val;
			else if (_myModule.ModuleType == "City") _myModule.CreditIncome = (int)val;
			else if (_myModule.ModuleType == "Warehouse") _myModule.WarehouseSize = (int)val;
			else if (_myModule.ModuleType == "Research") _myModule.RPIncome = (int)val;
			else if (_myModule.ModuleType == "Refinery") _myModule.MineralCost = (int)val;
			else if (_myModule.ModuleType == "Fuel Refinery") _myModule.GasCost = (int)val;
		};

		_statBox2.ValueChanged += (val) => 
		{
			if (_myModule.ModuleType == "Refinery") _myModule.ComponentIncome = (int)val;
			else if (_myModule.ModuleType == "Fuel Refinery") _myModule.FuelIncome = (int)val;
		};

		_deleteBtn.Pressed += () => OnDeleteRequested?.Invoke(_myModule);
	}

	public void SetupRow(Module modData)
	{
		_myModule = modData;
		_nameInput.Text = modData.Name;
		_typeLabel.Text = $"[{modData.ModuleType}]";
		
		// Reset visibility so they don't get stuck hidden
		_statBox1.Visible = true;
		_statBox2.Visible = false; 

		if (modData.ModuleType == "Production") { _statBox1.Prefix = "+Min: "; _statBox1.Value = modData.MineralIncome; }
		else if (modData.ModuleType == "Gas") { _statBox1.Prefix = "+Gas: "; _statBox1.Value = modData.GasIncome; }
		else if (modData.ModuleType == "City") { _statBox1.Prefix = "+Cr: "; _statBox1.Value = modData.CreditIncome; }
		else if (modData.ModuleType == "Warehouse") { _statBox1.Prefix = "Cap: "; _statBox1.Value = modData.WarehouseSize; }
		else if (modData.ModuleType == "Research") { _statBox1.Prefix = "+RP: "; _statBox1.Value = modData.RPIncome; }
		else if (modData.ModuleType == "Refinery") 
		{ 
			_statBox1.Prefix = "-Min: "; _statBox1.Value = modData.MineralCost; 
			
			_statBox2.Visible = true;
			_statBox2.Prefix = "+Comp: "; _statBox2.Value = modData.ComponentIncome;
		}
		else if (modData.ModuleType == "Fuel Refinery")
		{
			_statBox1.Prefix = "-Gas: "; _statBox1.Value = modData.GasCost;
			_statBox2.Visible = true;
			_statBox2.Prefix = "+Fuel: "; _statBox2.Value = modData.FuelIncome;
		}
		else { _statBox1.Visible = false; } // For RP or undefined modules
	}
}
