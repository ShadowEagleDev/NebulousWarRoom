using Godot;
using System;

public partial class StationCard : PanelContainer
{
	public Action<Station> OnEditRequested;
	private Station _myStation;

	private PackedScene _moduleRowScene = GD.Load<PackedScene>(ScenePaths.ModuleRow);

	private Godot.Label _nameLabel;
	private Godot.Label _storageLabel;
	private Godot.Label _incomeLabel;
	private VBoxContainer _moduleRowsContainer;
	private Godot.Button _editOverlayBtn;

	public override void _Ready()
	{
		_nameLabel = GetNode<Godot.Label>("VBoxContainer/HeaderBox/StationNameLabel");
		_storageLabel = GetNode<Godot.Label>("VBoxContainer/HBoxContainer/StorageLabel");
		_incomeLabel = GetNode<Godot.Label>("VBoxContainer/HBoxContainer/IncomeLabel");
		_moduleRowsContainer = GetNode<VBoxContainer>("VBoxContainer/ModuleRowsContainer");
		_editOverlayBtn = GetNode<Button>("EditOverlayBtn");

		_editOverlayBtn.Pressed += () => OnEditRequested?.Invoke(_myStation);
	}

	public void SetupCard(Station stationData, bool isAccessibleByLocalCommander = false)
	{
		_myStation = stationData;

		string baseName = stationData.IsPlanet ? $"[PLANET] {stationData.Name}" : stationData.Name;
		string ownerTag = string.IsNullOrWhiteSpace(stationData.Owner) ? "" : $"  [{stationData.Owner}]";

		_nameLabel.Text = isAccessibleByLocalCommander
			? $"★ {baseName}{ownerTag}"
			: $"{baseName}{ownerTag}";

		if (isAccessibleByLocalCommander)
			_nameLabel.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		else
			_nameLabel.RemoveThemeColorOverride("font_color");

		int totalVolume = stationData.StoredMinerals + stationData.StoredGas + stationData.StoredComponents + stationData.StoredFuel;
		_storageLabel.Text = $"Vol: {totalVolume}/{stationData.MaxStorage} | M:{stationData.StoredMinerals} G:{stationData.StoredGas} C:{stationData.StoredComponents} F:{stationData.StoredFuel}";

		string incomeText = "";
		if (stationData.TotalMineralIncome > 0) incomeText += $"+{stationData.TotalMineralIncome}M ";
		if (stationData.TotalMineralUpkeep > 0) incomeText += $"-{stationData.TotalMineralUpkeep}M ";
		if (stationData.TotalGasIncome > 0) incomeText += $"+{stationData.TotalGasIncome}G ";
		if (stationData.TotalComponentIncome > 0) incomeText += $"+{stationData.TotalComponentIncome}C ";
		if (stationData.TotalCreditIncome > 0) incomeText += $"+{stationData.TotalCreditIncome}Cr ";
		if (stationData.TotalRPIncome > 0) incomeText += $"+{stationData.TotalRPIncome}RP ";
		if (stationData.TotalGasUpkeep > 0) incomeText += $"-{stationData.TotalGasUpkeep}G ";
		if (stationData.TotalFuelIncome > 0) incomeText += $"+{stationData.TotalFuelIncome}F ";

		_incomeLabel.Text = string.IsNullOrEmpty(incomeText.Trim()) ? "Income: None" : incomeText.Trim();

		foreach (Node child in _moduleRowsContainer.GetChildren())
		{
			_moduleRowsContainer.RemoveChild(child);
			child.QueueFree();
		}

		foreach (var mod in stationData.Modules)
		{
			ModuleRow newRow = _moduleRowScene.Instantiate<ModuleRow>();
			_moduleRowsContainer.AddChild(newRow);
			newRow.SetupRow(mod);
		}
	}
}
