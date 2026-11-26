using Godot;
using System;
using System.Collections.Generic;

public partial class TransferModal : ColorRect
{
	public Action OnTransferComplete;
	public Action OnCancelRequested;

	private PanelContainer _windowNode;
	private OptionButton _sourceSelector;
	private OptionButton _destSelector;
	private SpinBox _minBox, _gasBox, _compBox, _fuelBox;
	private Button _transferBtn, _cancelBtn;

	// This list maps our dropdown indices to the actual Station/Fleet objects in memory
	private List<object> _entityMap = new List<object>();
	private bool _isDragging = false;

	public override void _Ready()
	{
		_windowNode = GetNode<PanelContainer>("Window");
		_sourceSelector = GetNode<OptionButton>("Window/VBoxContainer/SelectorsBox/SourceBox/SourceSelector");
		_destSelector = GetNode<OptionButton>("Window/VBoxContainer/SelectorsBox/DestBox/DestSelector");
		
		_minBox = GetNode<SpinBox>("Window/VBoxContainer/InputsBox/MinBox");
		_gasBox = GetNode<SpinBox>("Window/VBoxContainer/InputsBox/GasBox");
		_compBox = GetNode<SpinBox>("Window/VBoxContainer/InputsBox/CompBox");
		_fuelBox = GetNode<SpinBox>("Window/VBoxContainer/InputsBox/FuelBox");

		_cancelBtn = GetNode<Button>("Window/VBoxContainer/BottomButtons/CancelBtn");
		_transferBtn = GetNode<Button>("Window/VBoxContainer/BottomButtons/TransferBtn");

		// Force the ceiling open so Godot doesn't stop us at 100!
		_minBox.MaxValue = 999999; _gasBox.MaxValue = 999999;
		_compBox.MaxValue = 999999; _fuelBox.MaxValue = 999999;

		_windowNode.GuiInput += OnWindowGuiInput;
		_cancelBtn.Pressed += () => OnCancelRequested?.Invoke();
		_transferBtn.Pressed += ExecuteTransfer;
	}

	private void OnWindowGuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
			_isDragging = mb.Pressed;
		else if (@event is InputEventMouseMotion mm && _isDragging)
			_windowNode.Position += mm.Relative; 
	}

	public void SetupModal(CampaignLedger ledger)
	{
		Vector2 screenSize = GetViewportRect().Size;
		_windowNode.Position = new Vector2((screenSize.X - 600) / 2, (screenSize.Y - 300) / 2);

		// Reset Inputs to 0 each time it opens
		_minBox.Value = 0; _gasBox.Value = 0; _compBox.Value = 0; _fuelBox.Value = 0;

		// Build the unified dropdown lists
		_entityMap.Clear();
		_sourceSelector.Clear();
		_destSelector.Clear();

		foreach (var station in ledger.Stations)
		{
			_entityMap.Add(station);
			_sourceSelector.AddItem($"[Station] {station.Name}");
			_destSelector.AddItem($"[Station] {station.Name}");
		}

		foreach (var fleet in ledger.Fleets)
		{
			_entityMap.Add(fleet);
			_sourceSelector.AddItem($"[Fleet] {fleet.Name}");
			_destSelector.AddItem($"[Fleet] {fleet.Name}");
		}
	}

	private void ExecuteTransfer()
	{
		if (_sourceSelector.Selected < 0 || _destSelector.Selected < 0) return;
		if (_sourceSelector.Selected == _destSelector.Selected) return;

		object source = _entityMap[_sourceSelector.Selected];
		object dest = _entityMap[_destSelector.Selected];

		int reqMin = (int)_minBox.Value;
		int reqGas = (int)_gasBox.Value;
		int reqComp = (int)_compBox.Value;
		int reqFuel = (int)_fuelBox.Value;

		// --- THE CLAMP: Check what the source actually possesses ---
		if (source is Station sCheck)
		{
			reqMin = Math.Min(reqMin, sCheck.StoredMinerals);
			reqGas = Math.Min(reqGas, sCheck.StoredGas);
			reqComp = Math.Min(reqComp, sCheck.StoredComponents);
			reqFuel = Math.Min(reqFuel, sCheck.StoredFuel);
		}
		else if (source is Fleet fCheck)
		{
			reqMin = Math.Min(reqMin, fCheck.TotalMinerals);
			reqGas = Math.Min(reqGas, fCheck.TotalGas);
			reqComp = Math.Min(reqComp, fCheck.TotalComponents);
			reqFuel = Math.Min(reqFuel, fCheck.TotalFuel);
		}

		// 1. DEDUCT FROM SOURCE (Using the clamped amounts!)
		if (source is Station sSource)
		{
			sSource.StoredMinerals -= reqMin;
			sSource.StoredGas -= reqGas;
			sSource.StoredComponents -= reqComp;
			sSource.StoredFuel -= reqFuel;
		}
		else if (source is Fleet fSource)
		{
			RemoveFromFleet(fSource, reqMin, reqGas, reqComp, reqFuel);
		}

		// 2. ADD TO DESTINATION
		if (dest is Station sDest)
		{
			sDest.StoredMinerals += reqMin;
			sDest.StoredGas += reqGas;
			sDest.StoredComponents += reqComp;
			sDest.StoredFuel += reqFuel;
		}
		else if (dest is Fleet fDest)
		{
			AddToFleet(fDest, reqMin, reqGas, reqComp, reqFuel);
		}

		OnTransferComplete?.Invoke();
	}

	// --- SMART DISTRIBUTION LOGIC ---

	private void RemoveFromFleet(Fleet fleet, int m, int g, int c, int f)
	{
		// Loops through ships and takes what it needs until the request is satisfied
		foreach (var ship in fleet.Ships)
		{
			if (m > 0) { int take = Math.Min(m, ship.Minerals); ship.Minerals -= take; m -= take; }
			if (g > 0) { int take = Math.Min(g, ship.Gas); ship.Gas -= take; g -= take; }
			if (c > 0) { int take = Math.Min(c, ship.Components); ship.Components -= take; c -= take; }
			if (f > 0) { int take = Math.Min(f, ship.Fuel); ship.Fuel -= take; f -= take; }
		}
	}

	private void AddToFleet(Fleet fleet, int m, int g, int c, int f)
	{
		// Dumps cargo into the first available ships
		foreach (var ship in fleet.Ships)
		{
			if (m > 0) { ship.Minerals += m; m = 0; } 
			if (g > 0) { ship.Gas += g; g = 0; }
			if (c > 0) { ship.Components += c; c = 0; }
			if (f > 0) { ship.Fuel += f; f = 0; }
		}
	}
}
