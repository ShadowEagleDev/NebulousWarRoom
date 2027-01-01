using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class FleetEngineeringModal : ColorRect
{
	// Static open hook so FleetCard & FleetEditorModal can open this modal cleanly
	public static Action<Fleet, bool> RequestOpen;

	private CampaignLedger _ledger;
	private string _fleetName = "";
	private string _selectedShipName = "";
	private bool _isGm = true;
	private bool _canOperateFleet = true;

	private Godot.Label _headerTitle;
	private Godot.Label _fleetMetaLabel;
	private Godot.Label _towingBanner;
	private Godot.Label _workOrdersBanner;
	private Godot.Label _feedbackLabel;

	private VBoxContainer _shipListBox;
	private VBoxContainer _detailBox;

	public override void _Ready()
	{
		Name = "FleetEngineeringModal";
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		Color = new Color(0.01f, 0.015f, 0.025f, 0.80f);
		MouseFilter = MouseFilterEnum.Stop;
		Visible = false;
		ZIndex = 50;

		BuildUI();
	}

	private void BuildUI()
	{
		CenterContainer center = new CenterContainer();
		center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(center);

		PanelContainer win = new PanelContainer { CustomMinimumSize = new Vector2(1060, 660) };
		center.AddChild(win);

		VBoxContainer root = new VBoxContainer();
		root.AddThemeConstantOverride("separation", 8);
		win.AddChild(root);

		HBoxContainer hdr = new HBoxContainer();
		_headerTitle = new Godot.Label
		{
			Text = "FLEET ENGINEERING & DRYDOCK",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		_headerTitle.AddThemeFontSizeOverride("font_size", 18);
		_headerTitle.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		hdr.AddChild(_headerTitle);

		Button closeBtn = new Button { Text = "Close", CustomMinimumSize = new Vector2(95, 32) };
		closeBtn.Pressed += () => Visible = false;
		hdr.AddChild(closeBtn);
		root.AddChild(hdr);

		_fleetMetaLabel = new Godot.Label { Text = "" };
		_fleetMetaLabel.AddThemeFontSizeOverride("font_size", 12);
		_fleetMetaLabel.AddThemeColorOverride("font_color", new Color(0.72f, 0.82f, 0.92f));
		root.AddChild(_fleetMetaLabel);

		_towingBanner = new Godot.Label { Text = "", Visible = false, AutowrapMode = TextServer.AutowrapMode.WordSmart };
		_towingBanner.AddThemeFontSizeOverride("font_size", 12);
		_towingBanner.AddThemeColorOverride("font_color", new Color(1f, 0.78f, 0.30f));
		root.AddChild(_towingBanner);

		_workOrdersBanner = new Godot.Label { Text = "", Visible = false, AutowrapMode = TextServer.AutowrapMode.WordSmart };
		_workOrdersBanner.AddThemeFontSizeOverride("font_size", 12);
		_workOrdersBanner.AddThemeColorOverride("font_color", new Color(0.45f, 0.95f, 0.65f));
		root.AddChild(_workOrdersBanner);

		root.AddChild(new HSeparator());

		HSplitContainer split = new HSplitContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		root.AddChild(split);

		// LEFT: Fleet Ship Roster
		VBoxContainer leftCol = new VBoxContainer
		{
			CustomMinimumSize = new Vector2(280, 0),
			SizeFlagsVertical = SizeFlags.ExpandFill
		};
		leftCol.AddThemeConstantOverride("separation", 6);
		split.AddChild(leftCol);

		Godot.Label rosterHdr = new Godot.Label { Text = "FLEET VESSELS:" };
		rosterHdr.AddThemeFontSizeOverride("font_size", 12);
		rosterHdr.AddThemeColorOverride("font_color", new Color(0.65f, 0.75f, 0.85f));
		leftCol.AddChild(rosterHdr);

		ScrollContainer leftScroll = new ScrollContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		leftCol.AddChild(leftScroll);

		_shipListBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_shipListBox.AddThemeConstantOverride("separation", 4);
		leftScroll.AddChild(_shipListBox);

		// RIGHT: Selected Ship Engineering Deck
		ScrollContainer rightScroll = new ScrollContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		split.AddChild(rightScroll);

		_detailBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_detailBox.AddThemeConstantOverride("separation", 10);
		rightScroll.AddChild(_detailBox);

		_feedbackLabel = new Godot.Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
		_feedbackLabel.AddThemeFontSizeOverride("font_size", 12);
		root.AddChild(_feedbackLabel);
	}

	public void OpenModal(Fleet fleet, CampaignLedger ledger, bool isGm, bool canOperateFleet)
	{
		if (fleet == null || ledger == null) return;
		_ledger = ledger;
		_fleetName = fleet.Name;
		_isGm = isGm;
		_canOperateFleet = isGm || canOperateFleet;

		if (fleet.Ships.Count > 0 && !fleet.Ships.Any(s => s.Name == _selectedShipName))
		{
			Ship priority = fleet.Ships.FirstOrDefault(s =>
				(s.DamagedParts != null && s.DamagedParts.Count > 0) ||
				(!string.IsNullOrWhiteSpace(s.WreckStatus) && s.WreckStatus != "Operational")) ?? fleet.Ships[0];
			_selectedShipName = priority.Name;
		}

		_feedbackLabel.Text = _canOperateFleet
			? "Select a vessel to perform field repairs, craft Restores, book Wharf overhauls, or handle wrecks."
			: "Read-only inspection (fleet is assigned to another command).";
		_feedbackLabel.AddThemeColorOverride("font_color", new Color(0.68f, 0.78f, 0.88f));

		Redraw();
		Visible = true;
	}

	public void RefreshIfOpen(CampaignLedger ledger)
	{
		if (!Visible || ledger == null) return;
		_ledger = ledger;
		Redraw();
	}

	public void ShowFeedback(string message, bool ok)
	{
		if (_feedbackLabel == null) return;
		_feedbackLabel.Text = message;
		_feedbackLabel.AddThemeColorOverride("font_color", ok ? new Color(0.45f, 1f, 0.6f) : new Color(1f, 0.45f, 0.45f));
	}

	private Fleet GetActiveFleet()
	{
		return _ledger?.Fleets?.FirstOrDefault(f => f.Name == _fleetName);
	}

	private Ship GetActiveTender(Fleet fleet)
	{
		return fleet?.Ships?.FirstOrDefault(s =>
			s.IsReplenishmentVessel &&
			s.WreckStatus != "Wreck" &&
			s.WreckStatus != "Annihilated" &&
			s.WreckStatus != "Towed");
	}

	private void SendAction(EngineeringActionRequest req)
	{
		if (!_canOperateFleet && !_isGm) return;
		req.FleetName = _fleetName;
		if (NetworkManager.Instance != null)
			NetworkManager.Instance.RequestEngineeringAction(req);
	}

	private void Redraw()
	{
		Fleet fleet = GetActiveFleet();
		if (fleet == null)
		{
			Visible = false;
			return;
		}

		CampaignRules rules = _ledger.Rules ?? new CampaignRules();
		Ship tender = GetActiveTender(fleet);

		_headerTitle.Text = $"FLEET ENGINEERING // {fleet.Name.ToUpper()}" + (_isGm ? "  [GM]" : "");

		string tenderInfo = tender != null
			? $"Tender Online: {tender.Name} (Restores {tender.TenderRestorePool}/{(tender.TenderRestoreCapacity > 0 ? tender.TenderRestoreCapacity : rules.DefaultTenderRestoreCapacity)}, Cap {Math.Round(rules.TenderRepairCapPercent * 100f)}%)"
			: "No Replenishment Vessel (Tender) in fleet";
		_fleetMetaLabel.Text = $"Global Credits: {_ledger.GlobalCredits:N0} Cr   |   Fleet Cargo Comp: {fleet.TotalComponents}   |   {tenderInfo}";

		// Towing banner
		int towCount = fleet.TowedWreckNames?.Count ?? 0;
		if (towCount > 0)
		{
			int fuelPen = (int)Math.Round(towCount * rules.TowingFuelPenaltyPercent * 100f);
			int cyclePen = towCount * rules.TowingExtraTransitCycles;
			_towingBanner.Text = $"⚓ TOWING {towCount} WRECK(S): {string.Join(", ", fleet.TowedWreckNames)}  —  Penalty: +{fuelPen}% Fuel burn, +{cyclePen} transit cycle(s)";
			_towingBanner.Visible = true;
		}
		else
		{
			_towingBanner.Visible = false;
		}

		// Active engineering work orders banner
		List<EngineeringWorkOrder> fleetOrders = _ledger.ActiveWorkOrders?
			.Where(o => o.FleetName == fleet.Name)
			.ToList() ?? new List<EngineeringWorkOrder>();
		if (fleetOrders.Count > 0)
		{
			var summaries = fleetOrders.Select(o => $"{o.ShipName}: {o.OrderType} ({o.CyclesRemaining}c left)");
			_workOrdersBanner.Text = $"⚙ ACTIVE QUEUE: {string.Join("  |  ", summaries)}";
			_workOrdersBanner.Visible = true;
		}
		else
		{
			_workOrdersBanner.Visible = false;
		}

		// Rebuild left ship list
		foreach (Node c in _shipListBox.GetChildren()) c.QueueFree();

		if (fleet.Ships.Count == 0)
		{
			_shipListBox.AddChild(new Godot.Label { Text = "(No ships in fleet)" });
			foreach (Node c in _detailBox.GetChildren()) c.QueueFree();
			return;
		}

		if (!fleet.Ships.Any(s => s.Name == _selectedShipName))
			_selectedShipName = fleet.Ships[0].Name;

		foreach (Ship s in fleet.Ships)
		{
			Ship localShip = s;
			string badge = localShip.WreckStatus switch
			{
				"Annihilated" => "[ANNIHILATED]",
				"Wreck" => "[WRECK]",
				"Towed" => "[TOWED]",
				"Damaged" => $"[DMG:{localShip.DamagedParts?.Count ?? 0}]",
				_ => localShip.IsReplenishmentVessel ? "[TENDER]" : "[OK]"
			};
			string offMap = localShip.IsVirtualOffMap ? " (Off-Map)" : "";
			Button btn = new Button
			{
				Text = $"{localShip.Name}{offMap}\n  {localShip.ShipClass}  {badge}  R:{localShip.FieldRestoresAvailable}/{localShip.FieldRestoresCapacity}",
				Alignment = HorizontalAlignment.Left,
				SizeFlagsHorizontal = SizeFlags.ExpandFill
			};

			if (localShip.Name == _selectedShipName)
				btn.Modulate = WarRoomUX.PrimaryColor;
			else if (localShip.WreckStatus == "Annihilated" || localShip.WreckStatus == "Wreck")
				btn.Modulate = new Color(1f, 0.55f, 0.52f);
			else if (localShip.WreckStatus == "Damaged" || localShip.WreckStatus == "Towed")
				btn.Modulate = new Color(1f, 0.85f, 0.45f);

			btn.Pressed += () =>
			{
				_selectedShipName = localShip.Name;
				Redraw();
			};
			_shipListBox.AddChild(btn);
		}

		Ship selected = fleet.Ships.FirstOrDefault(s => s.Name == _selectedShipName);
		RedrawShipDetail(fleet, selected, tender, rules);
	}

	private void RedrawShipDetail(Fleet fleet, Ship ship, Ship tender, CampaignRules rules)
	{
		foreach (Node c in _detailBox.GetChildren()) c.QueueFree();
		if (ship == null) return;

		bool isDead = ship.WreckStatus == "Wreck" || ship.WreckStatus == "Annihilated" || ship.WreckStatus == "Towed";
		bool hasActiveOverhaul = _ledger.ActiveWorkOrders?.Any(o =>
			o.FleetName == fleet.Name && o.ShipName == ship.Name &&
			(o.OrderType == "WharfOverhaul" || o.OrderType == "WreckRebuild")) ?? false;

		// 1. Ship Summary Card
		PanelContainer sumCard = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		VBoxContainer sumBox = new VBoxContainer();
		sumBox.AddThemeConstantOverride("separation", 4);
		sumCard.AddChild(sumBox);

		string hullPct = ship.MaxStructureHP > 0f
			? $"{Math.Round(100f * ship.StructureHP / ship.MaxStructureHP)}% ({ship.StructureHP:0}/{ship.MaxStructureHP:0})"
			: $"{ship.StructureHP:0}";
		int spentAmmo = ship.MagazineStates?.Sum(m => m.Expended) ?? 0;

		Godot.Label shipHdr = new Godot.Label
		{
			Text = $"{ship.Name}  [{ship.ShipClass}]  —  Status: {ship.WreckStatus.ToUpper()}" +
				   (ship.IsReplenishmentVessel ? "  ★ REPLENISHMENT TENDER" : "") +
				   (ship.IsVirtualOffMap ? "  [OFF-MAP]" : "")
		};
		shipHdr.AddThemeFontSizeOverride("font_size", 15);
		shipHdr.AddThemeColorOverride("font_color", isDead ? new Color(1f, 0.45f, 0.42f) : WarRoomUX.PrimaryColor);
		sumBox.AddChild(shipHdr);

		string tenderLine = ship.IsReplenishmentVessel
			? $"   |   Tender Restores: {ship.TenderRestorePool}/{(ship.TenderRestoreCapacity > 0 ? ship.TenderRestoreCapacity : rules.DefaultTenderRestoreCapacity)}"
			: "";
		sumBox.AddChild(new Godot.Label
		{
			Text = $"Structure: {hullPct}   |   Crew Lost: {ship.CrewLost}   |   Ship Restores: {ship.FieldRestoresAvailable}/{ship.FieldRestoresCapacity}{tenderLine}   |   Ammo Expended: {spentAmmo}"
		});

		string cmdTag = string.IsNullOrWhiteSpace(ship.Commander) ? "Unassigned" : ship.Commander;
		string srcTag = string.IsNullOrWhiteSpace(ship.SourceFleetName) ? "Manual" : ship.SourceFleetName;
		string guidTag = string.IsNullOrWhiteSpace(ship.LastXmlShipKey) ? "XML Unlinked (name fallback)" : "XML GUID Linked";
		Godot.Label metaSub = new Godot.Label
		{
			Text = $"Commander: {cmdTag}   |   Detachment (.fleet): {srcTag}   |   Sync: {guidTag}"
		};
		metaSub.AddThemeFontSizeOverride("font_size", 11);
		metaSub.AddThemeColorOverride("font_color", new Color(0.66f, 0.78f, 0.88f));
		sumBox.AddChild(metaSub);

		_detailBox.AddChild(sumCard);

		// 2. WRECK OPERATIONS (Dead Ships)
		if (isDead)
		{
			BuildWreckSection(fleet, ship, rules, hasActiveOverhaul);
		}
		else
		{
			// 3. FIELD REPAIRS SECTION (Live Ships)
			BuildFieldRepairSection(ship, tender, rules);

			// 4. RESTORE FABRICATION SECTION
			BuildRestoreCraftSection(fleet, ship, rules);

			// 5. WHARF OVERHAUL & RESUPPLY SECTION
			BuildWharfOverhaulSection(ship, rules, hasActiveOverhaul);
		}

		// 6. GM MANUAL OVERRIDE & TENDER CONFIG
		if (_isGm)
		{
			BuildGmOverrideSection(ship, rules);
		}
	}

	private void BuildFieldRepairSection(Ship ship, Ship tender, CampaignRules rules)
	{
		PanelContainer card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		VBoxContainer box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 6);
		card.AddChild(box);

		Godot.Label hdr = new Godot.Label
		{
			Text = $"1. FIELD REPAIRS  (Ship Restore: Threshold +{Math.Round(rules.ShipFieldRepairBonusPercent * 100f)}% MaxHP  |  Tender: {Math.Round(rules.TenderRepairCapPercent * 100f)}% MaxHP)"
		};
		hdr.AddThemeColorOverride("font_color", new Color(1f, 0.82f, 0.36f));
		box.AddChild(hdr);

		bool allowed = _isGm || (_canOperateFleet && rules.AllowPlayerFieldRepairs);

		if (ship.DamagedParts == null || ship.DamagedParts.Count == 0)
		{
			Godot.Label cleanLbl = new Godot.Label { Text = "All tracked components and internal compartments are intact." };
			cleanLbl.AddThemeColorOverride("font_color", new Color(0.45f, 0.95f, 0.60f));
			box.AddChild(cleanLbl);
		}
		else
		{
			foreach (ShipPartStatus part in ship.DamagedParts)
			{
				ShipPartStatus p = part;
				HBoxContainer row = new HBoxContainer();
				row.AddThemeConstantOverride("separation", 6);

				float maxHp = p.EstimatedMaxHP > 0f ? p.EstimatedMaxHP : Math.Max(p.HP, 100f);
				float shipTarget = EngineeringMath.GetShipFieldRepairTargetHP(p, rules);
				float tenderTarget = EngineeringMath.GetTenderFieldRepairTargetHP(p, rules);

				string stateTxt = p.Destroyed
					? "DESTR"
					: (p.FunctioningThreshold > 0f && p.HP < p.FunctioningThreshold ? "NON-FUNC" : "DMG");
				string patchTag = p.NeedsXmlPatch ? " [PATCHED]" : "";

				Godot.Label lbl = new Godot.Label
				{
					Text = $"{p.DisplayName}  —  {p.HP:0}/{maxHp:0} HP  (MinFunc {p.FunctioningThreshold:0})  [{stateTxt}]{patchTag}",
					SizeFlagsHorizontal = SizeFlags.ExpandFill,
					ClipText = true
				};
				lbl.AddThemeColorOverride("font_color",
					p.Destroyed ? new Color(1f, 0.44f, 0.44f) : new Color(1f, 0.80f, 0.38f));
				row.AddChild(lbl);

				bool canShipFix = allowed && ship.FieldRestoresAvailable > 0 && (p.Destroyed || p.HP < shipTarget - 0.5f);
				Button shipFixBtn = new Button
				{
					Text = $"Ship Restore (→{shipTarget:0})",
					Disabled = !canShipFix,
					TooltipText = "Spend 1 of this ship's Restores (locks RepairFloor/MinHP so DC won't over-heal in battle)"
				};
				shipFixBtn.Pressed += () => SendAction(new EngineeringActionRequest
				{
					ActionType = "ShipFieldRepair",
					ShipName = ship.Name,
					PartKey = p.PartKey
				});
				row.AddChild(shipFixBtn);

				bool canTenderFix = allowed && tender != null && tender.TenderRestorePool > 0 && (p.Destroyed || p.HP < tenderTarget - 0.5f);
				Button tenderFixBtn = new Button
				{
					Text = $"Tender (→{tenderTarget:0})",
					Disabled = !canTenderFix,
					TooltipText = tender != null
						? $"Spend 1 Restore from {tender.Name} ({tender.TenderRestorePool} left)"
						: "Requires a Replenishment Vessel (Tender) in this fleet"
				};
				tenderFixBtn.Pressed += () => SendAction(new EngineeringActionRequest
				{
					ActionType = "TenderFieldRepair",
					ShipName = ship.Name,
					PartKey = p.PartKey
				});
				row.AddChild(tenderFixBtn);

				if (_isGm)
				{
					Button gmFixBtn = new Button { Text = "GM 100%" };
					gmFixBtn.AddThemeColorOverride("font_color", new Color(0.55f, 0.90f, 1f));
					gmFixBtn.Pressed += () => SendAction(new EngineeringActionRequest
					{
						ActionType = "GmFixPart",
						ShipName = ship.Name,
						PartKey = p.PartKey
					});
					row.AddChild(gmFixBtn);
				}

				box.AddChild(row);
			}
		}

		_detailBox.AddChild(card);
	}

	private void BuildRestoreCraftSection(Fleet fleet, Ship ship, CampaignRules rules)
	{
		PanelContainer card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		VBoxContainer box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 6);
		card.AddChild(box);

		string cycleTxt = rules.RestoreCraftCycles <= 0 ? "Instant" : $"{rules.RestoreCraftCycles} cycle(s)";
		Godot.Label hdr = new Godot.Label
		{
			Text = $"2. FABRICATE RESTORES  (Cost: {rules.RestoreCraftComponents} Comp, {rules.RestoreCraftCredits} Cr  |  Time: {cycleTxt})"
		};
		hdr.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		box.AddChild(hdr);

		HBoxContainer row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 8);

		row.AddChild(new Godot.Label { Text = "Pay Comp From:" });
		OptionButton srcSel = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		List<(bool useFleet, string stationName)> srcMap = new List<(bool, string)>();

		srcMap.Add((true, ""));
		srcSel.AddItem($"[Fleet Cargo] {fleet.Name} (Comp: {fleet.TotalComponents})");
		foreach (Station st in _ledger.Stations)
		{
			srcMap.Add((false, st.Name));
			srcSel.AddItem($"[Station] {st.Name} (Comp: {st.StoredComponents})");
		}
		srcSel.Select(0);
		row.AddChild(srcSel);

		SpinBox qtySpin = new SpinBox { MinValue = 1, MaxValue = 20, Rounded = true, Value = 1, Prefix = "Qty: ", CustomMinimumSize = new Vector2(95, 0) };
		row.AddChild(qtySpin);

		bool allowed = _isGm || (_canOperateFleet && rules.AllowPlayerCraftRestores);

		Button craftShipBtn = new Button { Text = "+ Craft Ship Restore", Disabled = !allowed };
		craftShipBtn.Pressed += () =>
		{
			var src = srcMap[Math.Clamp(srcSel.Selected, 0, srcMap.Count - 1)];
			SendAction(new EngineeringActionRequest
			{
				ActionType = "CraftRestore",
				ShipName = ship.Name,
				UseFleetCargo = src.useFleet,
				StationName = src.stationName,
				Quantity = (int)qtySpin.Value,
				TargetTenderPool = false
			});
		};
		row.AddChild(craftShipBtn);

		if (ship.IsReplenishmentVessel)
		{
			Button craftTenderBtn = new Button { Text = "+ Craft Tender Restore", Disabled = !allowed };
			craftTenderBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.65f));
			craftTenderBtn.Pressed += () =>
			{
				var src = srcMap[Math.Clamp(srcSel.Selected, 0, srcMap.Count - 1)];
				SendAction(new EngineeringActionRequest
				{
					ActionType = "CraftRestore",
					ShipName = ship.Name,
					UseFleetCargo = src.useFleet,
					StationName = src.stationName,
					Quantity = (int)qtySpin.Value,
					TargetTenderPool = true
				});
			};
			row.AddChild(craftTenderBtn);
		}

		box.AddChild(row);
		_detailBox.AddChild(card);
	}

	private void BuildWharfOverhaulSection(Ship ship, CampaignRules rules, bool hasActiveOverhaul)
	{
		PanelContainer card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		VBoxContainer box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 6);
		card.AddChild(box);

		string cycleTxt = rules.WharfOverhaulCycles <= 0 ? "Instant" : $"{rules.WharfOverhaulCycles} cycle(s)";
		Godot.Label hdr = new Godot.Label
		{
			Text = $"3. WHARF FULL OVERHAUL & RESUPPLY  (Restores 100% Hull, Armor, Crew & Restores  |  Time: {cycleTxt})"
		};
		hdr.AddThemeColorOverride("font_color", new Color(0.45f, 0.96f, 0.62f));
		box.AddChild(hdr);

		HBoxContainer row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 8);

		OptionButton stSel = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		List<string> stationNames = new List<string>();
		PopulateWharfStationSelector(stSel, stationNames, rules.RequireWharfModule);
		row.AddChild(stSel);

		CheckBox ammoChk = new CheckBox { Text = "Include Ammo Resupply", ButtonPressed = true };
		row.AddChild(ammoChk);

		Godot.Label costLbl = new Godot.Label { Text = "" };
		void UpdateCostLabel()
		{
			var (c, cr) = EngineeringMath.CalculateWharfOverhaulCost(ship, rules, ammoChk.ButtonPressed);
			costLbl.Text = $"Bill: {c} Comp, {cr} Cr";
		}
		UpdateCostLabel();
		ammoChk.Toggled += (_) => UpdateCostLabel();
		row.AddChild(costLbl);

		bool allowed = (_isGm || (_canOperateFleet && rules.AllowPlayerWharfOrders)) && !hasActiveOverhaul && stationNames.Count > 0;
		Button orderBtn = new Button
		{
			Text = hasActiveOverhaul ? "Overhaul In Progress" : "Order Wharf Overhaul",
			Disabled = !allowed
		};
		orderBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.62f));
		orderBtn.Pressed += () =>
		{
			if (stSel.Selected < 0 || stSel.Selected >= stationNames.Count) return;
			SendAction(new EngineeringActionRequest
			{
				ActionType = "WharfOverhaul",
				ShipName = ship.Name,
				StationName = stationNames[stSel.Selected],
				IncludeAmmoResupply = ammoChk.ButtonPressed
			});
		};
		row.AddChild(orderBtn);

		box.AddChild(row);
		_detailBox.AddChild(card);
	}

	private void BuildWreckSection(Fleet fleet, Ship ship, CampaignRules rules, bool hasActiveRebuild)
	{
		PanelContainer card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		VBoxContainer box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 8);
		card.AddChild(box);

		bool annihilated = ship.WreckStatus == "Annihilated";
		bool isTowed = ship.WreckStatus == "Towed";

		Godot.Label hdr = new Godot.Label
		{
			Text = annihilated
				? "WRECK STATUS: ANNIHILATED (CORE / STRUCTURE LOSS — UNRECOVERABLE)"
				: "WRECK RECOVERY & SALVAGE OPERATIONS"
		};
		hdr.AddThemeColorOverride("font_color", new Color(1f, 0.45f, 0.42f));
		box.AddChild(hdr);

		if (annihilated)
		{
			box.AddChild(new Godot.Label
			{
				Text = "Hull structure collapsed and internal modules were obliterated. Cannot be salvaged or towed for rebuild.",
				AutowrapMode = TextServer.AutowrapMode.WordSmart
			});
		}
		else
		{
			// Row 1: Tow Toggle + Salvage Allied Wreck
			HBoxContainer towRow = new HBoxContainer();
			towRow.AddThemeConstantOverride("separation", 8);

			Button towBtn = new Button
			{
				Text = isTowed ? "Release Tow (Leave Adrift)" : $"⚓ Attach Tow (+{Math.Round(rules.TowingFuelPenaltyPercent * 100f)}% Fuel, +{rules.TowingExtraTransitCycles}c)",
				Disabled = !_canOperateFleet || hasActiveRebuild
			};
			towBtn.AddThemeColorOverride("font_color", new Color(1f, 0.80f, 0.32f));
			towBtn.Pressed += () => SendAction(new EngineeringActionRequest
			{
				ActionType = "ToggleTowWreck",
				ShipName = ship.Name
			});
			towRow.AddChild(towBtn);

			var (sMin, sComp, sFuel) = EngineeringMath.CalculateAlliedWreckSalvage(ship, rules, _ledger.ShipClasses);
			Button salvageBtn = new Button
			{
				Text = $"Scrap & Salvage Hull (+M:{sMin} C:{sComp} F:{sFuel})",
				Disabled = !_canOperateFleet || hasActiveRebuild,
				TooltipText = "Dismantle wreck into fleet cargo and remove hull from roster"
			};
			salvageBtn.Pressed += () => SendAction(new EngineeringActionRequest
			{
				ActionType = "SalvageAlliedWreck",
				ShipName = ship.Name,
				UseFleetCargo = true
			});
			towRow.AddChild(salvageBtn);
			box.AddChild(towRow);

			// Row 2: Rebuild Wreck at Wharf
			HBoxContainer rebRow = new HBoxContainer();
			rebRow.AddThemeConstantOverride("separation", 8);

			OptionButton stSel = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			List<string> stationNames = new List<string>();
			PopulateWharfStationSelector(stSel, stationNames, rules.RequireWharfModule);
			rebRow.AddChild(stSel);

			var (rComp, rCred) = EngineeringMath.CalculateWreckRebuildCost(ship, rules);
			string cyc = rules.WreckRebuildCycles <= 0 ? "Instant" : $"{rules.WreckRebuildCycles}c";
			bool canRebuild = (_isGm || (_canOperateFleet && rules.AllowPlayerWharfOrders)) && !hasActiveRebuild && stationNames.Count > 0;

			Button rebuildBtn = new Button
			{
				Text = hasActiveRebuild ? "Rebuild In Progress" : $"Rebuild at Wharf ({rComp} Comp, {rCred} Cr, {cyc})",
				Disabled = !canRebuild
			};
			rebuildBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.62f));
			rebuildBtn.Pressed += () =>
			{
				if (stSel.Selected < 0 || stSel.Selected >= stationNames.Count) return;
				SendAction(new EngineeringActionRequest
				{
					ActionType = "RebuildWreck",
					ShipName = ship.Name,
					StationName = stationNames[stSel.Selected]
				});
			};
			rebRow.AddChild(rebuildBtn);
			box.AddChild(rebRow);
		}

		Button writeOffBtn = new Button
		{
			Text = "Write Off & Remove Hull From Roster",
			Disabled = !_canOperateFleet || hasActiveRebuild
		};
		writeOffBtn.AddThemeColorOverride("font_color", new Color(1f, 0.48f, 0.48f));
		writeOffBtn.Pressed += () => SendAction(new EngineeringActionRequest
		{
			ActionType = "WriteOffShip",
			ShipName = ship.Name
		});
		box.AddChild(writeOffBtn);

		_detailBox.AddChild(card);
	}

	private void BuildGmOverrideSection(Ship ship, CampaignRules rules)
	{
		PanelContainer card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		VBoxContainer box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 6);
		card.AddChild(box);

		Godot.Label hdr = new Godot.Label { Text = "GM MANUAL OVERRIDE & TENDER CONTROLS (NPC PLANETS / SPECIAL EVENTS)" };
		hdr.AddThemeFontSizeOverride("font_size", 12);
		hdr.AddThemeColorOverride("font_color", new Color(0.65f, 0.85f, 1f));
		box.AddChild(hdr);

		HBoxContainer row1a = new HBoxContainer();
		row1a.AddThemeConstantOverride("separation", 8);

		row1a.AddChild(new Godot.Label { Text = "Class:" });
		OptionButton classSel = new OptionButton { CustomMinimumSize = new Vector2(140, 0), ClipText = true };
		List<string> classValues = new List<string>();
		int selClassIdx = -1;
		for (int i = 0; i < _ledger.ShipClasses.Count; i++)
		{
			string cn = _ledger.ShipClasses[i].ClassName;
			classSel.AddItem(cn);
			classValues.Add(cn);
			if (cn != null && cn.Equals(ship.ShipClass, StringComparison.OrdinalIgnoreCase))
				selClassIdx = i;
		}
		if (selClassIdx < 0)
		{
			string raw = string.IsNullOrWhiteSpace(ship.ShipClass) ? "Unknown" : ship.ShipClass;
			classSel.AddItem($"{raw} (!)");
			classValues.Add(raw);
			selClassIdx = classValues.Count - 1;
		}
		classSel.Select(selClassIdx);

		LineEdit cmdEdit = new LineEdit { Text = ship.Commander ?? "", PlaceholderText = "Commander...", CustomMinimumSize = new Vector2(140, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };
		CheckBox tenderChk = new CheckBox { Text = "Replenishment Vessel", ButtonPressed = ship.IsReplenishmentVessel };
		CheckBox offMapChk = new CheckBox { Text = "Virtual (Off-Map)", ButtonPressed = ship.IsVirtualOffMap };

		row1a.AddChild(classSel);
		row1a.AddChild(cmdEdit);
		row1a.AddChild(tenderChk);
		row1a.AddChild(offMapChk);
		box.AddChild(row1a);

		HBoxContainer row1b = new HBoxContainer();
		row1b.AddThemeConstantOverride("separation", 8);

		SpinBox shipRestSpin = new SpinBox { Prefix = "Ship R: ", MinValue = 0, MaxValue = 200, Rounded = true, Value = ship.FieldRestoresAvailable, CustomMinimumSize = new Vector2(115, 0) };
		SpinBox shipCapSpin = new SpinBox { Prefix = "Cap: ", MinValue = 0, MaxValue = 200, Rounded = true, Value = ship.FieldRestoresCapacity, CustomMinimumSize = new Vector2(95, 0) };
		SpinBox tendRestSpin = new SpinBox { Prefix = "Tender R: ", MinValue = 0, MaxValue = 200, Rounded = true, Value = ship.TenderRestorePool, CustomMinimumSize = new Vector2(135, 0) };
		SpinBox tendCapSpin = new SpinBox { Prefix = "Cap: ", MinValue = 0, MaxValue = 200, Rounded = true, Value = ship.TenderRestoreCapacity > 0 ? ship.TenderRestoreCapacity : rules.DefaultTenderRestoreCapacity, CustomMinimumSize = new Vector2(95, 0) };

		Button applyCfgBtn = new Button { Text = "Apply Config", CustomMinimumSize = new Vector2(110, 0) };
		applyCfgBtn.Pressed += () => SendAction(new EngineeringActionRequest
		{
			ActionType = "GmUpdateShipEngineering",
			ShipName = ship.Name,
			SetIsTender = tenderChk.ButtonPressed,
			SetIsVirtual = offMapChk.ButtonPressed,
			SetCommander = cmdEdit.Text,
			SetShipClass = classSel.Selected >= 0 && classSel.Selected < classValues.Count ? classValues[classSel.Selected] : null,
			SetShipRestoresAvail = (int)shipRestSpin.Value,
			SetShipRestoresCap = (int)shipCapSpin.Value,
			SetTenderRestoresAvail = (int)tendRestSpin.Value,
			SetTenderRestoresCap = (int)tendCapSpin.Value
		});

		row1b.AddChild(shipRestSpin);
		row1b.AddChild(shipCapSpin);
		row1b.AddChild(tendRestSpin);
		row1b.AddChild(tendCapSpin);
		row1b.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
		row1b.AddChild(applyCfgBtn);
		box.AddChild(row1b);

		// Reassign / Split vessel or detachment to another Campaign Fleet
		HBoxContainer moveRow = new HBoxContainer();
		moveRow.AddThemeConstantOverride("separation", 6);
		moveRow.AddChild(new Godot.Label { Text = "Reassign Fleet:" });

		OptionButton destFleetSel = new OptionButton { CustomMinimumSize = new Vector2(180, 0) };
		List<string> otherFleets = _ledger.Fleets
			.Where(f => !f.Name.Equals(_fleetName, StringComparison.OrdinalIgnoreCase))
			.Select(f => f.Name)
			.ToList();
		foreach (string fn in otherFleets) destFleetSel.AddItem(fn);
		destFleetSel.AddItem("+ New Campaign Fleet...");
		destFleetSel.Select(0);
		moveRow.AddChild(destFleetSel);

		LineEdit newFleetEdit = new LineEdit
		{
			PlaceholderText = "New fleet name...",
			CustomMinimumSize = new Vector2(150, 0),
			Visible = otherFleets.Count == 0
		};
		destFleetSel.ItemSelected += (idx) =>
		{
			newFleetEdit.Visible = (int)idx >= otherFleets.Count;
		};
		moveRow.AddChild(newFleetEdit);

		string ResolveDestFleet() => destFleetSel.Selected < otherFleets.Count
			? otherFleets[destFleetSel.Selected]
			: newFleetEdit.Text.Trim();

		Button moveShipBtn = new Button { Text = "⇄ Move Ship" };
		moveShipBtn.Pressed += () => SendAction(new EngineeringActionRequest
		{
			ActionType = "TransferShipToFleet",
			ShipName = ship.Name,
			TargetFleetName = ResolveDestFleet(),
			MoveEntireDetachment = false
		});
		moveRow.AddChild(moveShipBtn);

		if (!string.IsNullOrWhiteSpace(ship.SourceFleetName))
		{
			Button detachBtn = new Button
			{
				Text = $"⇄ Detach '{ship.SourceFleetName}'",
				TooltipText = $"Move all ships in this fleet originating from '{ship.SourceFleetName}'"
			};
			detachBtn.Pressed += () => SendAction(new EngineeringActionRequest
			{
				ActionType = "TransferShipToFleet",
				ShipName = ship.Name,
				TargetFleetName = ResolveDestFleet(),
				MoveEntireDetachment = true
			});
			moveRow.AddChild(detachBtn);
		}
		box.AddChild(moveRow);

		HBoxContainer row2 = new HBoxContainer();
		row2.AddThemeConstantOverride("separation", 8);

		Button instantRepairBtn = new Button
		{
			Text = "GM Free Instant Full Overhaul + Ammo (NPC Planet / Event)",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		instantRepairBtn.AddThemeColorOverride("font_color", new Color(0.55f, 0.92f, 1f));
		instantRepairBtn.Pressed += () => SendAction(new EngineeringActionRequest
		{
			ActionType = "GmInstantOverhaul",
			ShipName = ship.Name,
			IncludeAmmoResupply = true
		});
		row2.AddChild(instantRepairBtn);

		Button hullOnlyBtn = new Button { Text = "GM Free Hull Only" };
		hullOnlyBtn.Pressed += () => SendAction(new EngineeringActionRequest
		{
			ActionType = "GmInstantOverhaul",
			ShipName = ship.Name,
			IncludeAmmoResupply = false
		});
		row2.AddChild(hullOnlyBtn);

		box.AddChild(row2);
		_detailBox.AddChild(card);
	}

	private void PopulateWharfStationSelector(OptionButton sel, List<string> names, bool requireWharf)
	{
		sel.Clear();
		names.Clear();

		foreach (Station st in _ledger.Stations)
		{
			bool hasWharf = st.Modules != null && st.Modules.Any(m => m.ModuleType != null && m.ModuleType.Equals("Wharf", StringComparison.OrdinalIgnoreCase));
			if (requireWharf && !hasWharf) continue;

			names.Add(st.Name);
			string tag = hasWharf ? "[WHARF]" : "[STATION]";
			sel.AddItem($"{tag} {st.Name} (Comp: {st.StoredComponents})");
		}

		if (names.Count == 0)
		{
			sel.AddItem(requireWharf ? "(No Station with Wharf module)" : "(No Stations in Ledger)");
		}
		sel.Select(0);
	}
}