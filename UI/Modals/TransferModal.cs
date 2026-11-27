using Godot;
using System;
using System.Collections.Generic;

public partial class TransferModal : ColorRect
{
	public Action OnTransferComplete;
	public Action OnCancelRequested;

	private enum FlowState { Idle, Ready, Blocked }

	private CampaignLedger _ledger;

	private PanelContainer _windowNode;
	private Control _selectorsBox;
	private Control _inputsBox;
	private OptionButton _sourceSelector;
	private OptionButton _destSelector;
	private SpinBox _minBox, _gasBox, _compBox, _fuelBox;
	private Button _transferBtn, _cancelBtn;

	// Mode Switcher & Trade Panel (code-injected, zero .tscn edits)
	private HBoxContainer _modeBar;
	private Button _logisticsModeBtn;
	private Button _tradeModeBtn;
	private VBoxContainer _tradePanel;
	private OptionButton _tradeHubSelector;
	private SpinBox _offerCr, _offerM, _offerG, _offerC, _offerF;
	private SpinBox _reqCr, _reqM, _reqG, _reqC, _reqF;
	private LineEdit _tradeNotesInput;
	private Godot.Label _tradeStatusLbl;
	private Button _sendTradeBtn;
	private bool _inTradeMode = false;

	// Readouts & animated flow arrow
	private RichTextLabel _sourceInfoLabel;
	private RichTextLabel _destInfoLabel;
	private RichTextLabel _statusLabel;
	private Control _flowArrow;
	private float _arrowPhase = 0f;
	private FlowState _flowState = FlowState.Idle;

	private readonly List<object> _entityMap = new List<object>();
	private bool _isDragging = false;

	public override void _Ready()
	{
		_windowNode = GetNode<PanelContainer>("Window");
		_selectorsBox = GetNode<Control>("Window/VBoxContainer/SelectorsBox");
		_inputsBox = GetNode<Control>("Window/VBoxContainer/InputsBox");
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

		BuildModeSwitcherAndTradePanel();
		BuildReadoutUI();
		BuildAnimatedArrow();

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

	private void BuildModeSwitcherAndTradePanel()
	{
		Node mainVBox = GetNode("Window/VBoxContainer");
		Node bottomButtons = GetNode("Window/VBoxContainer/BottomButtons");

		// Mode bar right above SelectorsBox
		_modeBar = new HBoxContainer();
		_modeBar.AddThemeConstantOverride("separation", 8);

		_logisticsModeBtn = new Button { Text = "Logistics Transfer", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_tradeModeBtn = new Button { Text = "Request Trade (GM)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_logisticsModeBtn.Pressed += () => SetTradeMode(false);
		_tradeModeBtn.Pressed += () => SetTradeMode(true);

		_modeBar.AddChild(_logisticsModeBtn);
		_modeBar.AddChild(_tradeModeBtn);
		mainVBox.AddChild(_modeBar);
		mainVBox.MoveChild(_modeBar, _selectorsBox.GetIndex());

		// Trade Form Panel
		_tradePanel = new VBoxContainer { Visible = false };
		_tradePanel.AddThemeConstantOverride("separation", 8);

		HBoxContainer hubRow = new HBoxContainer();
		hubRow.AddThemeConstantOverride("separation", 8);
		hubRow.AddChild(new Godot.Label { Text = "Trade Hub / Fleet:" });
		_tradeHubSelector = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		hubRow.AddChild(_tradeHubSelector);
		_tradePanel.AddChild(hubRow);

		HBoxContainer cols = new HBoxContainer();
		cols.AddThemeConstantOverride("separation", 14);
		_tradePanel.AddChild(cols);

		cols.AddChild(BuildTradeColumn("YOU GIVE (OFFER):", new Color(1f, 0.78f, 0.35f),
			out _offerCr, out _offerM, out _offerG, out _offerC, out _offerF));
		cols.AddChild(BuildTradeColumn("YOU RECEIVE (REQUEST):", new Color(0.42f, 0.95f, 0.58f),
			out _reqCr, out _reqM, out _reqG, out _reqC, out _reqF));

		HBoxContainer notesRow = new HBoxContainer();
		notesRow.AddThemeConstantOverride("separation", 8);
		notesRow.AddChild(new Godot.Label { Text = "Notes:" });
		_tradeNotesInput = new LineEdit
		{
			PlaceholderText = "Optional message to High Command (e.g., trading with NPCs / another faction)...",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		notesRow.AddChild(_tradeNotesInput);
		_tradePanel.AddChild(notesRow);

		_tradeStatusLbl = new Godot.Label { Text = "" };
		_tradeStatusLbl.AddThemeColorOverride("font_color", new Color(1f, 0.5f, 0.5f));
		_tradePanel.AddChild(_tradeStatusLbl);

		mainVBox.AddChild(_tradePanel);
		mainVBox.MoveChild(_tradePanel, bottomButtons.GetIndex());

		// Dedicated Request Trade button inside BottomButtons
		_sendTradeBtn = new Button
		{
			Text = "Send Trade Request",
			Visible = false
		};
		_sendTradeBtn.Pressed += OnSendTradeRequest;
		bottomButtons.AddChild(_sendTradeBtn);
	}

	private PanelContainer BuildTradeColumn(
		string heading, Color headingColor,
		out SpinBox cr, out SpinBox m, out SpinBox g, out SpinBox c, out SpinBox f)
	{
		PanelContainer panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		VBoxContainer box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 6);
		panel.AddChild(box);

		Godot.Label lbl = new Godot.Label { Text = heading };
		lbl.AddThemeColorOverride("font_color", headingColor);
		box.AddChild(lbl);

		GridContainer grid = new GridContainer { Columns = 2 };
		grid.AddThemeConstantOverride("h_separation", 8);
		grid.AddThemeConstantOverride("v_separation", 6);
		box.AddChild(grid);

		cr = MakeTradeSpin("Cr: ", 99999999);
		m = MakeTradeSpin("M: ", 999999);
		g = MakeTradeSpin("G: ", 999999);
		c = MakeTradeSpin("C: ", 999999);
		f = MakeTradeSpin("F: ", 999999);

		grid.AddChild(cr);
		grid.AddChild(m);
		grid.AddChild(g);
		grid.AddChild(c);
		grid.AddChild(f);

		return panel;
	}

	private static SpinBox MakeTradeSpin(string prefix, double max)
	{
		return new SpinBox
		{
			Prefix = prefix,
			MinValue = 0,
			MaxValue = max,
			Rounded = true,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			CustomMinimumSize = new Vector2(120, 0)
		};
	}

	private void SetTradeMode(bool tradeMode)
	{
		_inTradeMode = tradeMode;

		_selectorsBox.Visible = !tradeMode;
		_inputsBox.Visible = !tradeMode;
		_statusLabel.Visible = !tradeMode;
		_transferBtn.Visible = !tradeMode;

		_tradePanel.Visible = tradeMode;
		_sendTradeBtn.Visible = tradeMode;

		_logisticsModeBtn.Modulate = !tradeMode ? WarRoomUX.PrimaryColor : new Color(0.7f, 0.75f, 0.82f);
		_tradeModeBtn.Modulate = tradeMode ? WarRoomUX.PrimaryColor : new Color(0.7f, 0.75f, 0.82f);
	}

	public override void _Process(double delta)
	{
		if (!Visible || _flowArrow == null || _inTradeMode) return;

		float speed = _flowState switch
		{
			FlowState.Ready => 3.2f,
			FlowState.Idle => 1.35f,
			_ => 0.9f
		};

		_arrowPhase += (float)delta * speed;
		_flowArrow.QueueRedraw();
	}

	private void BuildAnimatedArrow()
	{
		Control sourceBox = GetNode<Control>("Window/VBoxContainer/SelectorsBox/SourceBox");
		Control destBox = GetNode<Control>("Window/VBoxContainer/SelectorsBox/DestBox");

		sourceBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		destBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;

		foreach (Node child in _selectorsBox.GetChildren())
		{
			if (child is Godot.Label oldArrow)
				oldArrow.Visible = false;
		}

		_flowArrow = new Control
		{
			Name = "AnimatedFlowArrow",
			CustomMinimumSize = new Vector2(68, 44),
			SizeFlagsVertical = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Ignore
		};
		_flowArrow.Draw += OnFlowArrowDraw;

		_selectorsBox.AddChild(_flowArrow);
		_selectorsBox.MoveChild(_flowArrow, destBox.GetIndex());
	}

	private void OnFlowArrowDraw()
	{
		Vector2 sz = _flowArrow.Size;
		if (sz.X <= 1f || sz.Y <= 1f) return;

		const int segments = 4;
		float spacing = 12f;
		float chevronW = 7f;
		float chevronH = 10f;
		float totalW = (segments - 1) * spacing + chevronW;

		float startX = (sz.X - totalW) * 0.5f;
		float centerY = sz.Y * 0.54f;

		Color baseColor = _flowState switch
		{
			FlowState.Ready => new Color(0.32f, 0.94f, 0.54f),
			FlowState.Blocked => new Color(0.95f, 0.36f, 0.36f),
			_ => WarRoomUX.PrimaryColor
		};

		for (int i = 0; i < segments; i++)
		{
			float intensity;
			if (_flowState == FlowState.Blocked)
			{
				intensity = 0.25f + 0.12f * Mathf.Sin(_arrowPhase * 2.5f);
			}
			else
			{
				float wavePos = (_arrowPhase % (segments + 1.4f)) - 0.7f;
				float dist = Mathf.Abs(i - wavePos);
				float pulse = Mathf.Clamp(1f - dist * 0.65f, 0f, 1f);
				intensity = _flowState == FlowState.Ready
					? 0.22f + 0.78f * pulse
					: 0.16f + 0.52f * pulse;
			}

			Color segCol = new Color(baseColor.R, baseColor.G, baseColor.B, intensity);
			float x = startX + i * spacing;

			Vector2 top = new Vector2(x, centerY - chevronH);
			Vector2 tip = new Vector2(x + chevronW, centerY);
			Vector2 bot = new Vector2(x, centerY + chevronH);

			float thickness = _flowState == FlowState.Ready ? 2.6f : 2.1f;
			_flowArrow.DrawLine(top, tip, segCol, thickness, true);
			_flowArrow.DrawLine(tip, bot, segCol, thickness, true);
		}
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
			FitContent = false,
			ScrollActive = false,
			CustomMinimumSize = new Vector2(0, 26),
			MouseFilter = MouseFilterEnum.Ignore
		};
		mainVBox.AddChild(_statusLabel);
		mainVBox.MoveChild(_statusLabel, bottomButtons.GetIndex());
	}

	private RichTextLabel InjectInfoBox(Node parentBox)
	{
		PanelContainer panel = new PanelContainer
		{
			CustomMinimumSize = new Vector2(290, 84),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Ignore
		};

		RichTextLabel rtl = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = false,
			ScrollActive = false,
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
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

		_minBox.SetValueNoSignal(0);
		_gasBox.SetValueNoSignal(0);
		_compBox.SetValueNoSignal(0);
		_fuelBox.SetValueNoSignal(0);

		_offerCr.Value = 0; _offerM.Value = 0; _offerG.Value = 0; _offerC.Value = 0; _offerF.Value = 0;
		_reqCr.Value = 0; _reqM.Value = 0; _reqG.Value = 0; _reqC.Value = 0; _reqF.Value = 0;
		_tradeNotesInput.Text = "";
		_tradeStatusLbl.Text = "";

		_entityMap.Clear();
		_sourceSelector.Clear();
		_destSelector.Clear();
		_tradeHubSelector.Clear();

		bool isClient = NetworkManager.Instance != null && NetworkManager.Instance.IsClient;
		PlayerAccount localAcc = NetworkManager.Instance?.LocalAccount;

		// Trade mode tab is shown for Commanders (GM manages trades from the Trade Inbox)
		_modeBar.Visible = isClient;
		SetTradeMode(false);

		foreach (var station in ledger.Stations)
		{
			if (isClient && !CampaignLedger.CanAccountAccess(station.Owner, localAcc))
				continue;

			_entityMap.Add(station);
			string label = $"[Station] {station.Name}";
			_sourceSelector.AddItem(label);
			_destSelector.AddItem(label);
			_tradeHubSelector.AddItem(label);
		}

		foreach (var fleet in ledger.Fleets)
		{
			if (isClient && !CampaignLedger.CanAccountAccess(fleet.Owner, localAcc))
				continue;

			_entityMap.Add(fleet);
			string label = $"[Fleet] {fleet.Name}";
			_sourceSelector.AddItem(label);
			_destSelector.AddItem(label);
			_tradeHubSelector.AddItem(label);
		}

		_transferBtn.Text = isClient ? "Request Transfer" : "Execute Transfer";

		if (_entityMap.Count >= 1)
		{
			_sourceSelector.Select(0);
			_tradeHubSelector.Select(0);
		}
		if (_entityMap.Count >= 2) _destSelector.Select(1);
		else if (_entityMap.Count == 1) _destSelector.Select(0);

		UpdateReadouts(clampInputsToSource: true);
	}

	private void OnSendTradeRequest()
	{
		_tradeStatusLbl.Text = "";

		int oCr = (int)_offerCr.Value, oM = (int)_offerM.Value, oG = (int)_offerG.Value, oC = (int)_offerC.Value, oF = (int)_offerF.Value;
		int rCr = (int)_reqCr.Value, rM = (int)_reqM.Value, rG = (int)_reqG.Value, rC = (int)_reqC.Value, rF = (int)_reqF.Value;

		if (oCr + oM + oG + oC + oF + rCr + rM + rG + rC + rF <= 0)
		{
			_tradeStatusLbl.Text = "Enter at least one credit or resource amount to offer or request.";
			return;
		}

		bool needsHub = (oM + oG + oC + oF + rM + rG + rC + rF) > 0;
		bool targetIsStation = true;
		string targetName = "";

		if (_entityMap.Count > 0 && _tradeHubSelector.Selected >= 0)
		{
			object hub = _entityMap[_tradeHubSelector.Selected];
			targetIsStation = hub is Station;
			targetName = hub is Station st ? st.Name : ((Fleet)hub).Name;
		}
		else if (needsHub)
		{
			_tradeStatusLbl.Text = "No accessible Station or Fleet available to hold physical cargo.";
			return;
		}

		TradeOffer offer = new TradeOffer
		{
			TargetIsStation = targetIsStation,
			TargetEntityName = targetName,
			OfferCredits = oCr,
			OfferMin = oM,
			OfferGas = oG,
			OfferComp = oC,
			OfferFuel = oF,
			ReqCredits = rCr,
			ReqMin = rM,
			ReqGas = rG,
			ReqComp = rC,
			ReqFuel = rF,
			Notes = _tradeNotesInput.Text.Trim()
		};

		NetworkManager.Instance?.RequestTrade(offer);
		Visible = false;
	}

	private void UpdateReadouts(bool clampInputsToSource)
	{
		if (_entityMap.Count == 0 || _sourceSelector.Selected < 0 || _destSelector.Selected < 0)
		{
			_sourceInfoLabel.Text = "[color=#8899aa]No stations or fleets available.[/color]";
			_destInfoLabel.Text = "[color=#8899aa]No stations or fleets available.[/color]";
			_statusLabel.Text = "";
			_flowState = FlowState.Blocked;
			_transferBtn.Disabled = true;
			return;
		}

		object source = _entityMap[_sourceSelector.Selected];
		object dest = _entityMap[_destSelector.Selected];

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

		if (_sourceSelector.Selected == _destSelector.Selected)
		{
			_statusLabel.Text = "[color=#ffbb44]Select two different entities to transfer resources.[/color]";
			_flowState = FlowState.Blocked;
			_transferBtn.Disabled = true;
			return;
		}

		string capError = CheckDestinationCapacity(dest, reqM, reqG, reqC, reqF);
		if (!string.IsNullOrEmpty(capError))
		{
			_statusLabel.Text = $"[color=#ff6666]{capError}[/color]";
			_flowState = FlowState.Blocked;
			_transferBtn.Disabled = true;
			return;
		}

		if (totalReq == 0)
		{
			_statusLabel.Text = "[color=#8899aa]Enter resource amounts to transfer.[/color]";
			_flowState = FlowState.Idle;
			_transferBtn.Disabled = true;
			return;
		}

		_statusLabel.Text = $"[color=#55ee88]Ready to transfer {totalReq} total units.[/color]";
		_flowState = FlowState.Ready;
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

		bool srcIsSt = source is Station;
		string srcName = source is Station ss ? ss.Name : ((Fleet)source).Name;
		bool dstIsSt = dest is Station;
		string dstName = dest is Station ds ? ds.Name : ((Fleet)dest).Name;

		if (NetworkManager.Instance != null && NetworkManager.Instance.IsClient)
		{
			NetworkManager.Instance.RequestTransfer(srcIsSt, srcName, dstIsSt, dstName, reqMin, reqGas, reqComp, reqFuel);
			Visible = false;
			return;
		}

		if (_ledger.TryExecuteTransfer(srcIsSt, srcName, dstIsSt, dstName, reqMin, reqGas, reqComp, reqFuel, null, out _))
		{
			OnTransferComplete?.Invoke();
		}
	}
}
