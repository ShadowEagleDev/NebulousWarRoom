using Godot;
using System;
using System.Collections.Generic;

public partial class TransferModal : ColorRect
{
	public Action OnTransferComplete;
	public Action OnCancelRequested;

	private CampaignLedger _ledger;

	private PanelContainer _windowNode;
	private OptionButton _sourceSelector;
	private OptionButton _destSelector;
	private SpinBox _minBox, _gasBox, _compBox, _fuelBox;
	private Button _transferBtn, _cancelBtn;

	// Code-generated readouts (no .tscn edits needed)
	private RichTextLabel _sourceInfoLabel;
	private RichTextLabel _destInfoLabel;
	private RichTextLabel _statusLabel;

	private readonly List<object> _entityMap = new List<object>();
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

		_minBox.MaxValue = 999999;
		_gasBox.MaxValue = 999999;
		_compBox.MaxValue = 999999;
		_fuelBox.MaxValue = 999999;

		BuildReadoutUI();

		_windowNode.GuiInput += OnWindowGuiInput;
		_cancelBtn.Pressed += () => OnCancelRequested?.Invoke();
		_transferBtn.Pressed += ExecuteTransfer;

		_sourceSelector.ItemSelected += (_) => UpdateReadouts(clampInputsToSource: true);
		_destSelector.ItemSelected += (_) => UpdateReadouts(clampInputsToSource: false);

		_minBox.ValueChanged += (_) => UpdateReadouts(clampInputsToSource: false);
		_gasBox.ValueChanged += (_) => UpdateReadouts(clampInputsToSource: false);
		_compBox.ValueChanged += (_) => UpdateReadouts(clampInputsToSource: false);
		_fuelBox.ValueChanged += (_) => UpdateReadouts(clampInputsToSource: false);
	}

	private void BuildReadoutUI()
	{
		_sourceInfoLabel = InjectInfoBox(_sourceSelector.GetParent());
		_destInfoLabel = InjectInfoBox(_destSelector.GetParent());

		Node mainVBox = GetNode("Window/VBoxContainer");
		Node bottomButtons = GetNode("Window/VBoxContainer/BottomButtons");

		_statusLabel = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = true,
			ScrollActive = false,
			CustomMinimumSize = new Vector2(0, 24),
			MouseFilter = MouseFilterEnum.Ignore
		};
		mainVBox.AddChild(_statusLabel);
		mainVBox.MoveChild(_statusLabel, bottomButtons.GetIndex());
	}

	private RichTextLabel InjectInfoBox(Node parentBox)
	{
		PanelContainer panel = new PanelContainer
		{
			CustomMinimumSize = new Vector2(290, 74),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Ignore
		};

		RichTextLabel rtl = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = true,
			ScrollActive = false,
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			MouseFilter = MouseFilterEnum.Ignore
		};
		rtl.AddThemeFontSizeOverride("normal_font_size", 13);
		rtl.AddThemeFontSizeOverride("bold_font_size", 13);

		panel.AddChild(rtl);
		parentBox.AddChild(panel);
		return rtl;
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
		_ledger = ledger;

		Vector2 screenSize = GetViewportRect().Size;
		Vector2 winSize = new Vector2(Math.Max(_windowNode.Size.X, 760f), Math.Max(_windowNode.Size.Y, 440f));
		_windowNode.Position = new Vector2(
			Mathf.Max(20f, (screenSize.X - winSize.X) / 2f),
			Mathf.Max(20f, (screenSize.Y - winSize.Y) / 2f)
		);

		_minBox.SetValueNoSignal(0);
		_gasBox.SetValueNoSignal(0);
		_compBox.SetValueNoSignal(0);
		_fuelBox.SetValueNoSignal(0);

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

		if (_entityMap.Count >= 1) _sourceSelector.Select(0);
		if (_entityMap.Count >= 2) _destSelector.Select(1);
		else if (_entityMap.Count == 1) _destSelector.Select(0);

		UpdateReadouts(clampInputsToSource: true);
	}

	private void UpdateReadouts(bool clampInputsToSource)
	{
		if (_entityMap.Count == 0 || _sourceSelector.Selected < 0 || _destSelector.Selected < 0)
		{
			_sourceInfoLabel.Text = "[color=#8899aa]No stations or fleets available.[/color]";
			_destInfoLabel.Text = "[color=#8899aa]No stations or fleets available.[/color]";
			_statusLabel.Text = "";
			_transferBtn.Disabled = true;
			return;
		}

		object source = _entityMap[_sourceSelector.Selected];
		object dest = _entityMap[_destSelector.Selected];

		// Clamp SpinBox ceilings to what the source actually owns
		GetStored(source, out int sM, out int sG, out int sC, out int sF);
		_minBox.MaxValue = sM;
		_gasBox.MaxValue = sG;
		_compBox.MaxValue = sC;
		_fuelBox.MaxValue = sF;

		if (clampInputsToSource)
		{
			if (_minBox.Value > sM) _minBox.SetValueNoSignal(sM);
			if (_gasBox.Value > sG) _gasBox.SetValueNoSignal(sG);
			if (_compBox.Value > sC) _compBox.SetValueNoSignal(sC);
			if (_fuelBox.Value > sF) _fuelBox.SetValueNoSignal(sF);
		}

		int reqM = (int)_minBox.Value;
		int reqG = (int)_gasBox.Value;
		int reqC = (int)_compBox.Value;
		int reqF = (int)_fuelBox.Value;
		int totalReq = reqM + reqG + reqC + reqF;

		_sourceInfoLabel.Text = FormatEntitySummary(source, -reqM, -reqG, -reqC, -reqF);
		_destInfoLabel.Text = FormatEntitySummary(dest, reqM, reqG, reqC, reqF);

		// Validate transfer state
		if (_sourceSelector.Selected == _destSelector.Selected)
		{
			_statusLabel.Text = "[color=#ffbb44]Select two different entities to transfer resources.[/color]";
			_transferBtn.Disabled = true;
			return;
		}

		string capError = CheckDestinationCapacity(dest, reqM, reqG, reqC, reqF);
		if (!string.IsNullOrEmpty(capError))
		{
			_statusLabel.Text = $"[color=#ff6666]{capError}[/color]";
			_transferBtn.Disabled = true;
			return;
		}

		if (totalReq == 0)
		{
			_statusLabel.Text = "[color=#8899aa]Enter resource amounts to transfer.[/color]";
			_transferBtn.Disabled = true;
			return;
		}

		_statusLabel.Text = $"[color=#55ee88]Ready to transfer {totalReq} total units.[/color]";
		_transferBtn.Disabled = false;
	}

	private string FormatEntitySummary(object entity, int dM, int dG, int dC, int dF)
	{
		int deltaTotal = dM + dG + dC + dF;

		if (entity is Station st)
		{
			int curVol = st.StoredMinerals + st.StoredGas + st.StoredComponents + st.StoredFuel;
			int newVol = curVol + deltaTotal;
			int free = Math.Max(0, st.MaxStorage - curVol);

			string volColor = newVol > st.MaxStorage ? "#ff6666" : (deltaTotal != 0 ? "#55ddff" : "#aaccdd");
			string preview = deltaTotal != 0 ? $" → [color={volColor}]{newVol}/{st.MaxStorage}[/color]" : "";

			return $"[b]Stock:[/b] M:{st.StoredMinerals}  G:{st.StoredGas}  C:{st.StoredComponents}  F:{st.StoredFuel}\n" +
				   $"[b]Warehouse:[/b] {curVol}/{st.MaxStorage}{preview}  [color=#8899aa](Free: {free})[/color]";
		}

		if (entity is Fleet fl)
		{
			if (fl.Ships.Count == 0)
				return "[color=#ffaa44]Fleet has 0 ships (no cargo or fuel capacity).[/color]";

			GetFleetCapacities(fl, out int capM, out int capG, out int capC, out int capF);
			int freeM = Math.Max(0, capM - fl.TotalMinerals);
			int freeG = Math.Max(0, capG - fl.TotalGas);
			int freeC = Math.Max(0, capC - fl.TotalComponents);
			int freeF = Math.Max(0, capF - fl.TotalFuel);

			return $"[b]Fleet ({fl.Ships.Count} ships):[/b]\n" +
				   $"M: {fl.TotalMinerals}/{capM} [color=#8899aa](+{freeM})[/color]   G: {fl.TotalGas}/{capG} [color=#8899aa](+{freeG})[/color]\n" +
				   $"C: {fl.TotalComponents}/{capC} [color=#8899aa](+{freeC})[/color]   F: {fl.TotalFuel}/{capF} [color=#8899aa](+{freeF})[/color]";
		}

		return "";
	}

	private string CheckDestinationCapacity(object dest, int reqM, int reqG, int reqC, int reqF)
	{
		if (dest is Station st)
		{
			int curVol = st.StoredMinerals + st.StoredGas + st.StoredComponents + st.StoredFuel;
			int free = Math.Max(0, st.MaxStorage - curVol);
			int incoming = reqM + reqG + reqC + reqF;
			if (incoming > free)
				return $"Exceeds {st.Name} warehouse space ({free} free, trying to send {incoming}).";
			return null;
		}

		if (dest is Fleet fl)
		{
			if (fl.Ships.Count == 0)
				return $"{fl.Name} has no ships to hold cargo.";

			GetFleetCapacities(fl, out int capM, out int capG, out int capC, out int capF);
			List<string> over = new List<string>();
			if (reqM > Math.Max(0, capM - fl.TotalMinerals)) over.Add($"Min (free {Math.Max(0, capM - fl.TotalMinerals)})");
			if (reqG > Math.Max(0, capG - fl.TotalGas)) over.Add($"Gas (free {Math.Max(0, capG - fl.TotalGas)})");
			if (reqC > Math.Max(0, capC - fl.TotalComponents)) over.Add($"Comp (free {Math.Max(0, capC - fl.TotalComponents)})");
			if (reqF > Math.Max(0, capF - fl.TotalFuel)) over.Add($"Fuel (free {Math.Max(0, capF - fl.TotalFuel)})");

			if (over.Count > 0)
				return $"Exceeds {fl.Name} capacity: {string.Join(", ", over)}.";
		}

		return null;
	}

	private void GetStored(object entity, out int m, out int g, out int c, out int f)
	{
		if (entity is Station st)
		{
			m = st.StoredMinerals; g = st.StoredGas; c = st.StoredComponents; f = st.StoredFuel;
		}
		else if (entity is Fleet fl)
		{
			m = fl.TotalMinerals; g = fl.TotalGas; c = fl.TotalComponents; f = fl.TotalFuel;
		}
		else
		{
			m = g = c = f = 0;
		}
	}

	private void GetShipLimits(Ship ship, out int maxM, out int maxG, out int maxC, out int maxF)
	{
		ShipClassDef rules = _ledger?.ShipClasses.Find(c => c.ClassName == ship.ShipClass);
		if (rules != null)
		{
			maxM = rules.MaxMinerals;
			maxG = rules.MaxGas;
			maxC = rules.MaxComponents;
			maxF = rules.MaxFuel;
		}
		else
		{
			maxM = maxG = maxC = maxF = 99999;
		}
	}

	private void GetFleetCapacities(Fleet fleet, out int capM, out int capG, out int capC, out int capF)
	{
		capM = capG = capC = capF = 0;
		foreach (var ship in fleet.Ships)
		{
			GetShipLimits(ship, out int m, out int g, out int c, out int f);
			capM += m; capG += g; capC += c; capF += f;
		}
	}

	private void ExecuteTransfer()
	{
		if (_sourceSelector.Selected < 0 || _destSelector.Selected < 0) return;
		if (_sourceSelector.Selected == _destSelector.Selected) return;

		object source = _entityMap[_sourceSelector.Selected];
		object dest = _entityMap[_destSelector.Selected];

		GetStored(source, out int sM, out int sG, out int sC, out int sF);
		int reqMin = Math.Min((int)_minBox.Value, sM);
		int reqGas = Math.Min((int)_gasBox.Value, sG);
		int reqComp = Math.Min((int)_compBox.Value, sC);
		int reqFuel = Math.Min((int)_fuelBox.Value, sF);

		if (reqMin + reqGas + reqComp + reqFuel <= 0) return;
		if (!string.IsNullOrEmpty(CheckDestinationCapacity(dest, reqMin, reqGas, reqComp, reqFuel))) return;

		// 1. DEDUCT FROM SOURCE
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
		foreach (var ship in fleet.Ships)
		{
			GetShipLimits(ship, out int maxM, out int maxG, out int maxC, out int maxF);

			if (m > 0) { int add = Math.Min(m, Math.Max(0, maxM - ship.Minerals)); ship.Minerals += add; m -= add; }
			if (g > 0) { int add = Math.Min(g, Math.Max(0, maxG - ship.Gas)); ship.Gas += add; g -= add; }
			if (c > 0) { int add = Math.Min(c, Math.Max(0, maxC - ship.Components)); ship.Components += add; c -= add; }
			if (f > 0) { int add = Math.Min(f, Math.Max(0, maxF - ship.Fuel)); ship.Fuel += add; f -= add; }
		}
	}
}
