// ShipRow.cs
using Godot;
using System;

public partial class ShipRow : HBoxContainer
{
	public Action<Ship> OnDeleteRequested;
	private Ship _myShip;

	private Godot.Label _nameLabel;
	private Godot.Label _classLabel;
	private Godot.Label _statsLabel;

	public override void _Ready()
	{
		_nameLabel = GetNode<Godot.Label>("NameLabel");
		_classLabel = GetNode<Godot.Label>("ClassLabel");
		_statsLabel = GetNode<Godot.Label>("StatsLabel");
	}

	public void SetupRow(Ship shipData)
	{
		_myShip = shipData;
		_nameLabel.Text = $"↳ {shipData.Name}";
		_classLabel.Text = $"[{shipData.ShipClass}]";

		string stats = $"M:{shipData.Minerals} G:{shipData.Gas} C:{shipData.Components} F:{shipData.Fuel}";

		if (!string.IsNullOrEmpty(shipData.AmmoLoad) && shipData.AmmoLoad != "Standard")
		{
			string cleanLoadout = shipData.AmmoLoad.Trim().Replace("\n", " | ");
			stats += $"  |  {cleanLoadout}";
		}

		_statsLabel.Text = stats;
	}
}
