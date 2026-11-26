using Godot;
using System;

public partial class ModuleRow : HBoxContainer
{
	private Godot.Label _nameLabel;
	private Godot.Label _typeLabel;
	private Godot.Label _statsLabel;

	public override void _Ready()
	{
		_nameLabel = GetNode<Godot.Label>("NameLabel");
		_typeLabel = GetNode<Godot.Label>("ClassLabel");
		_statsLabel = GetNode<Godot.Label>("StatsLabel");
	}

	public void SetupRow(Module modData)
	{
		_nameLabel.Text = $"↳ {modData.Name}";
		_typeLabel.Text = $"[{modData.ModuleType}]";
		
		// Dynamically print the correct stats based on the new types!
		if (modData.ModuleType == "Production") _statsLabel.Text = $"+{modData.MineralIncome} Min/C";
		else if (modData.ModuleType == "Gas") _statsLabel.Text = $"+{modData.GasIncome} Gas/C";
		else if (modData.ModuleType == "City") _statsLabel.Text = $"+{modData.CreditIncome} Cr/C";
		else if (modData.ModuleType == "Warehouse") _statsLabel.Text = $"Cap: {modData.WarehouseSize}";
		else if (modData.ModuleType == "Research") _statsLabel.Text = $"+{modData.RPIncome} RP/C";
		else if (modData.ModuleType == "Refinery") _statsLabel.Text = $"-{modData.MineralCost} Min | +{modData.ComponentIncome} Comp";
		else if (modData.ModuleType == "Fuel Refinery") _statsLabel.Text = $"-{modData.GasCost} Gas | +{modData.FuelIncome} Fuel";
		else _statsLabel.Text = "-";
	}
}
