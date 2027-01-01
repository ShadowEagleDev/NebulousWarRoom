using Godot;
using System;
using System.IO;
using System.Text.Json;

public partial class CampaignRulesModal : ColorRect
{
	public Action<CampaignRules> OnRulesSaved;

	private static readonly JsonSerializerOptions PrettyJson = new JsonSerializerOptions
	{
		WriteIndented = true,
		PropertyNameCaseInsensitive = true
	};

	private CampaignRules _workingRules = new CampaignRules();
	private bool _isGm = true;

	private Godot.Label _headerTitle;
	private Godot.Label _statusLabel;
	private Button _saveBtn;
	private Button _importBtn;
	private Button _resetBtn;
	private FileDialog _exportDialog;
	private FileDialog _importDialog;

	// Tab 1: Field Repairs & Restores
	private SpinBox _shipBonusPct, _nebBoundPct, _tenderCapPct, _tenderRestoreCap;
	private SpinBox _craftComp, _craftCred, _craftCycles;

	// Tab 2: Wharf & Resupply
	private CheckBox _requireWharfCheck;
	private SpinBox _wharfCycles, _compPerDestr, _compPerDmg, _compPerDc;
	private SpinBox _credPerDestr, _credPerDmg, _credPerCrew;
	private SpinBox _resupCompPerPt, _resupCredPerPt;
	private SpinBox _repairSizeBase, _repairSizeMin, _repairSizeMax, _creditRoundStep;
	private SpinBox _craftReplComp, _craftReplCred;

	// Tab 3: Wrecks & Towing
	private SpinBox _annihilatedRatio, _rebuildPct, _rebuildCompPerPt, _rebuildCredPerPt, _rebuildCycles;
	private SpinBox _towFuelPct, _towExtraCycles;

	// Tab 4: Scavenge Generator
	private SpinBox _scavVicMult, _scavWithMult, _scavDefMult;
	private SpinBox _scavMin, _scavComp, _scavFuel, _scavGas, _scavCred;
	private SpinBox _scavVarMin, _scavVarMax, _scavCompatChance, _scavForeignChance;
	private SpinBox _scavAnnihMult, _scavEvacMult, _scavDmgBase, _scavDmgScale;
	private SpinBox _scavAmmoMin, _scavAmmoMax;

	// Tab 5: Economy & Permissions
	private CheckBox _enforceOverflowCheck;
	private SpinBox _defaultWarehouseSize;
	private CheckBox _allowFieldRepairsCheck, _allowCraftRestoresCheck, _allowWharfOrdersCheck;
	private CheckBox _allowDispatchesCheck, _allowStampsCheck, _enableBureauPopupsCheck;

	public override void _Ready()
	{
		Name = "CampaignRulesModal";
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		Color = new Color(0.01f, 0.015f, 0.025f, 0.78f);
		MouseFilter = MouseFilterEnum.Stop;
		Visible = false;
		ZIndex = 48;

		BuildUI();
		SetupDialogs();
	}

	private void SetupDialogs()
	{
		_exportDialog = new FileDialog
		{
			Title = "Export Campaign Rules Preset (.json)",
			FileMode = FileDialog.FileModeEnum.SaveFile,
			Access = FileDialog.AccessEnum.Filesystem,
			Filters = new[] { "*.json ; Campaign Rules JSON" }
		};
		_exportDialog.FileSelected += (path) =>
		{
			try
			{
				CampaignRules snap = ReadFromControls();
				File.WriteAllText(ProjectSettings.GlobalizePath(path), JsonSerializer.Serialize(snap, PrettyJson));
				SetStatus($"Exported rules preset to {Path.GetFileName(path)}.", new Color(0.45f, 1f, 0.6f));
				WarRoomUX.PlayConfirmFeedback();
			}
			catch (Exception ex) { SetStatus($"Export failed: {ex.Message}", new Color(1f, 0.45f, 0.45f)); }
		};
		AddChild(_exportDialog);

		_importDialog = new FileDialog
		{
			Title = "Import Campaign Rules Preset (.json)",
			FileMode = FileDialog.FileModeEnum.OpenFile,
			Access = FileDialog.AccessEnum.Filesystem,
			Filters = new[] { "*.json ; Campaign Rules JSON" }
		};
		_importDialog.FileSelected += (path) =>
		{
			try
			{
				string json = File.ReadAllText(ProjectSettings.GlobalizePath(path));
				CampaignRules loaded = JsonSerializer.Deserialize<CampaignRules>(json, PrettyJson);
				if (loaded != null)
				{
					_workingRules = loaded;
					PopulateControls(_workingRules);
					SetStatus($"Loaded preset '{Path.GetFileName(path)}' — click Apply & Sync to save.", WarRoomUX.PrimaryColor);
					WarRoomUX.PlayNotifyFeedback();
				}
			}
			catch (Exception ex) { SetStatus($"Import failed: {ex.Message}", new Color(1f, 0.45f, 0.45f)); }
		};
		AddChild(_importDialog);
	}

	private void BuildUI()
	{
		CenterContainer center = new CenterContainer();
		center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(center);

		PanelContainer win = new PanelContainer { CustomMinimumSize = new Vector2(820, 560) };
		center.AddChild(win);

		VBoxContainer root = new VBoxContainer();
		root.AddThemeConstantOverride("separation", 10);
		win.AddChild(root);

		HBoxContainer hdr = new HBoxContainer();
		_headerTitle = new Godot.Label
		{
			Text = "CAMPAIGN RULES & BALANCE CONFIG",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		_headerTitle.AddThemeFontSizeOverride("font_size", 17);
		_headerTitle.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		hdr.AddChild(_headerTitle);

		Button exportBtn = new Button { Text = "Export JSON" };
		exportBtn.Pressed += () =>
		{
			_exportDialog.CurrentFile = "WarRoomRules.json";
			_exportDialog.PopupCenteredRatio(0.65f);
		};
		hdr.AddChild(exportBtn);

		_importBtn = new Button { Text = "Import JSON" };
		_importBtn.Pressed += () => _importDialog.PopupCenteredRatio(0.65f);
		hdr.AddChild(_importBtn);

		_resetBtn = new Button { Text = "Defaults" };
		_resetBtn.Pressed += () =>
		{
			_workingRules = new CampaignRules();
			PopulateControls(_workingRules);
			SetStatus("Reset fields to default values (click Apply & Sync to confirm).", new Color(1f, 0.8f, 0.35f));
		};
		hdr.AddChild(_resetBtn);
		root.AddChild(hdr);

		TabContainer tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		root.AddChild(tabs);

		// TAB 1: Field Repairs & Restores
		GridContainer g1 = MakeRuleTab(tabs, "Field Repairs & Restores");
		_shipBonusPct = AddFloatRow(g1, "Ship Restore HP Bonus above Functioning (% of MaxHP):", 0, 100, 1, "%");
		_nebBoundPct = AddFloatRow(g1, "Nebulous DC Upper Repair Bound (vanilla = 10%):", 0, 50, 1, "%");
		_tenderCapPct = AddFloatRow(g1, "Replenishment Vessel / Tender Max Repair Cap (% MaxHP):", 10, 100, 5, "%");
		_tenderRestoreCap = AddIntRow(g1, "Default Tender Restore Capacity:", 1, 200, 1);
		_craftComp = AddIntRow(g1, "Craft Restore Cost — Components:", 0, 5000, 1);
		_craftCred = AddIntRow(g1, "Craft Restore Cost — Credits:", 0, 500000, 25);
		_craftCycles = AddIntRow(g1, "Craft Restore Build Time (Cycles, 0 = instant):", 0, 20, 1);

		// TAB 2: Wharf & Resupply
		GridContainer g2 = MakeRuleTab(tabs, "Wharf & Resupply");
		g2.AddChild(new Godot.Label { Text = "Require 'Wharf' Module on Station for Full Overhaul:" });
		_requireWharfCheck = new CheckBox { Text = "Required" };
		g2.AddChild(_requireWharfCheck);
		_wharfCycles = AddIntRow(g2, "Wharf Overhaul Duration (Cycles, 0 = instant):", 0, 20, 1);
		_compPerDestr = AddFloatRow(g2, "Repair Components per Destroyed Part:", 0, 500, 0.5, "");
		_compPerDmg = AddFloatRow(g2, "Repair Components per Damaged Part:", 0, 500, 0.5, "");
		_compPerDc = AddFloatRow(g2, "Repair Components per Consumed DC Restore:", 0, 500, 0.5, "");
		_credPerDestr = AddFloatRow(g2, "Repair Credits per Destroyed Part:", 0, 50000, 10, " Cr");
		_credPerDmg = AddFloatRow(g2, "Repair Credits per Damaged Part:", 0, 50000, 5, " Cr");
		_credPerCrew = AddFloatRow(g2, "Crew Replenishment Credits per Casualty:", 0, 10000, 5, " Cr");
		_resupCompPerPt = AddFloatRow(g2, "Ammo Resupply Components per Munition Point:", 0, 50, 0.05, "");
		_resupCredPerPt = AddFloatRow(g2, "Ammo Resupply Credits per Munition Point:", 0, 5000, 1, " Cr");
		_repairSizeBase = AddFloatRow(g2, "Repair Size Scaling Base (Ship Points = 1.0x):", 50, 5000, 50, " pts");
		_repairSizeMin = AddFloatRow(g2, "Repair Size Scaling Min Multiplier:", 0.1, 2.0, 0.05, "x");
		_repairSizeMax = AddFloatRow(g2, "Repair Size Scaling Max Multiplier:", 0.5, 10.0, 0.1, "x");
		_creditRoundStep = AddIntRow(g2, "Credit Cost Rounding Increment:", 1, 500, 5);
		_craftReplComp = AddFloatRow(g2, "Carrier Craft Replacement Components per Point:", 0, 50, 0.05, "");
		_craftReplCred = AddFloatRow(g2, "Carrier Craft Replacement Credits per Point:", 0, 5000, 1, " Cr");

		// TAB 3: Wrecks & Towing
		GridContainer g3 = MakeRuleTab(tabs, "Wrecks & Towing");
		_annihilatedRatio = AddFloatRow(g3, "Annihilated Threshold (0 Struct + Destroyed Socket %):", 10, 100, 5, "%");
		_rebuildPct = AddFloatRow(g3, "Wreck Rebuild Cost Multiplier (% of Full Ship Cost):", 5, 150, 5, "%");
		_rebuildCompPerPt = AddFloatRow(g3, "Base Ship Build — Components per Ship Point:", 0, 10, 0.01, "");
		_rebuildCredPerPt = AddFloatRow(g3, "Base Ship Build — Credits per Ship Point:", 0, 500, 0.5, " Cr");
		_rebuildCycles = AddIntRow(g3, "Wreck Rebuild Duration at Wharf (Cycles):", 0, 30, 1);
		_towFuelPct = AddFloatRow(g3, "Towing Fuel Penalty per Towed Wreck (%):", 0, 300, 5, "%");
		_towExtraCycles = AddIntRow(g3, "Towing Movement Delay (Extra Transit Cycles):", 0, 10, 1);

		// TAB 4: Scavenge Generator
		GridContainer g4 = MakeRuleTab(tabs, "Scavenge Generator");
		_scavVicMult = AddFloatRow(g4, "Victory Scavenge Multiplier (%):", 0, 300, 5, "%");
		_scavWithMult = AddFloatRow(g4, "Withdrawal Scavenge Multiplier (%):", 0, 300, 5, "%");
		_scavDefMult = AddFloatRow(g4, "Defeat Scavenge Multiplier (%):", 0, 300, 5, "%");
		_scavMin = AddFloatRow(g4, "Minerals per 100 Enemy Points:", 0, 500, 0.5, "");
		_scavComp = AddFloatRow(g4, "Components per 100 Enemy Points:", 0, 500, 0.2, "");
		_scavFuel = AddFloatRow(g4, "Fuel per 100 Enemy Points:", 0, 500, 0.5, "");
		_scavGas = AddFloatRow(g4, "Gas per 100 Enemy Points:", 0, 500, 0.5, "");
		_scavCred = AddFloatRow(g4, "Credits per 100 Enemy Points:", 0, 10000, 5, " Cr");
		_scavVarMin = AddFloatRow(g4, "Random Roll Lower Bound (%):", 10, 150, 2, "%");
		_scavVarMax = AddFloatRow(g4, "Random Roll Upper Bound (%):", 50, 300, 2, "%");
		_scavCompatChance = AddFloatRow(g4, "Compatible Enemy Ammo Recovery Chance (%):", 0, 100, 5, "%");
		_scavForeignChance = AddFloatRow(g4, "Foreign Enemy Ammo Recovery Chance (%):", 0, 100, 5, "%");
		_scavAnnihMult = AddFloatRow(g4, "Annihilated Hull Scavenge Multiplier (%):", 0, 150, 5, "%");
		_scavEvacMult = AddFloatRow(g4, "Evacuated / Intact Hulk Scavenge Multiplier (%):", 10, 250, 5, "%");
		_scavDmgBase = AddFloatRow(g4, "Damaged Wreck Base Integrity Multiplier (%):", 10, 150, 5, "%");
		_scavDmgScale = AddFloatRow(g4, "Damaged Wreck Remaining Structure Bonus (%):", 0, 150, 5, "%");
		_scavAmmoMin = AddFloatRow(g4, "Recovered Enemy Ammo Yield Min (%):", 0, 100, 5, "%");
		_scavAmmoMax = AddFloatRow(g4, "Recovered Enemy Ammo Yield Max (%):", 5, 100, 5, "%");

		// TAB 5: Economy & Permissions
		GridContainer g5 = MakeRuleTab(tabs, "Economy & Permissions");
		g5.AddChild(new Godot.Label { Text = "Enforce Station Warehouse Overflow Trimming:" });
		_enforceOverflowCheck = new CheckBox { Text = "Trim excess cargo on cycle advance" };
		g5.AddChild(_enforceOverflowCheck);
		_defaultWarehouseSize = AddIntRow(g5, "Default Starter Station Warehouse Capacity:", 0, 100000, 50);
		g5.AddChild(new Godot.Label { Text = "Allow Commanders to Trigger Field Repairs:" });
		_allowFieldRepairsCheck = new CheckBox { Text = "Allowed" };
		g5.AddChild(_allowFieldRepairsCheck);
		g5.AddChild(new Godot.Label { Text = "Allow Commanders to Queue Restore Crafting:" });
		_allowCraftRestoresCheck = new CheckBox { Text = "Allowed" };
		g5.AddChild(_allowCraftRestoresCheck);
		g5.AddChild(new Godot.Label { Text = "Allow Commanders to Book Wharf Overhauls:" });
		_allowWharfOrdersCheck = new CheckBox { Text = "Allowed" };
		g5.AddChild(_allowWharfOrdersCheck);
		g5.AddChild(new Godot.Label { Text = "Allow Commanders to Send Official Dispatches:" });
		_allowDispatchesCheck = new CheckBox { Text = "Allowed" };
		g5.AddChild(_allowDispatchesCheck);
		g5.AddChild(new Godot.Label { Text = "Allow Commanders to Apply Non-GM Rubber Stamps:" });
		_allowStampsCheck = new CheckBox { Text = "Allowed" };
		g5.AddChild(_allowStampsCheck);
		g5.AddChild(new Godot.Label { Text = "Show Live Incoming Dispatch & Breaking News Popups:" });
		_enableBureauPopupsCheck = new CheckBox { Text = "Enabled" };
		g5.AddChild(_enableBureauPopupsCheck);

		_statusLabel = new Godot.Label { Text = "" };
		_statusLabel.AddThemeFontSizeOverride("font_size", 12);
		root.AddChild(_statusLabel);

		HBoxContainer footer = new HBoxContainer();
		footer.AddThemeConstantOverride("separation", 8);
		footer.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

		Button closeBtn = new Button { Text = "Close", CustomMinimumSize = new Vector2(100, 34) };
		closeBtn.Pressed += () => Visible = false;
		footer.AddChild(closeBtn);

		_saveBtn = new Button { Text = "Apply & Sync Rules", CustomMinimumSize = new Vector2(170, 34) };
		_saveBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.6f));
		_saveBtn.Pressed += () =>
		{
			CampaignRules updated = ReadFromControls();
			OnRulesSaved?.Invoke(updated);
			Visible = false;
		};
		footer.AddChild(_saveBtn);
		root.AddChild(footer);
	}

	private GridContainer MakeRuleTab(TabContainer tabs, string title)
	{
		ScrollContainer sc = new ScrollContainer
		{
			Name = title,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		MarginContainer margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		margin.AddThemeConstantOverride("margin_left", 10);
		margin.AddThemeConstantOverride("margin_right", 10);
		margin.AddThemeConstantOverride("margin_top", 10);
		margin.AddThemeConstantOverride("margin_bottom", 10);

		GridContainer grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		grid.AddThemeConstantOverride("h_separation", 14);
		grid.AddThemeConstantOverride("v_separation", 8);
		margin.AddChild(grid);
		sc.AddChild(margin);
		tabs.AddChild(sc);
		return grid;
	}

	private SpinBox AddIntRow(GridContainer grid, string label, double min, double max, double step)
	{
		grid.AddChild(new Godot.Label { Text = label, SizeFlagsHorizontal = SizeFlags.ExpandFill });
		SpinBox sb = new SpinBox { MinValue = min, MaxValue = max, Step = step, Rounded = true, CustomMinimumSize = new Vector2(140, 0) };
		grid.AddChild(sb);
		return sb;
	}

	private SpinBox AddFloatRow(GridContainer grid, string label, double min, double max, double step, string suffix)
	{
		grid.AddChild(new Godot.Label { Text = label, SizeFlagsHorizontal = SizeFlags.ExpandFill });
		SpinBox sb = new SpinBox { MinValue = min, MaxValue = max, Step = step, Suffix = suffix, CustomMinimumSize = new Vector2(140, 0) };
		grid.AddChild(sb);
		return sb;
	}

	private void SetStatus(string text, Color col)
	{
		_statusLabel.Text = text;
		_statusLabel.AddThemeColorOverride("font_color", col);
	}

	public void OpenModal(CampaignRules currentRules, bool isGm)
	{
		_isGm = isGm;
		_workingRules = currentRules != null
			? JsonSerializer.Deserialize<CampaignRules>(JsonSerializer.Serialize(currentRules))
			: new CampaignRules();

		PopulateControls(_workingRules);
		SetEditableRecursive(this, isGm);

		_headerTitle.Text = isGm ? "CAMPAIGN RULES & BALANCE CONFIG (GM)" : "ACTIVE CAMPAIGN RULES (READ-ONLY)";
		_saveBtn.Visible = isGm;
		_importBtn.Visible = isGm;
		_resetBtn.Visible = isGm;
		_statusLabel.Text = isGm
			? "All values save with your campaign and sync automatically to connected Commanders."
			: "Viewing active High Command campaign rules.";
		_statusLabel.AddThemeColorOverride("font_color", new Color(0.68f, 0.78f, 0.88f));

		Visible = true;
	}

	private static void SetEditableRecursive(Node node, bool editable)
	{
		if (node is SpinBox sb) sb.Editable = editable;
		else if (node is CheckBox cb) cb.Disabled = !editable;
		foreach (Node child in node.GetChildren())
			SetEditableRecursive(child, editable);
	}

	private void PopulateControls(CampaignRules r)
	{
		_shipBonusPct.Value = Math.Round(r.ShipFieldRepairBonusPercent * 100f, 1);
		_nebBoundPct.Value = Math.Round(r.NebulousRepairBoundPercent * 100f, 1);
		_tenderCapPct.Value = Math.Round(r.TenderRepairCapPercent * 100f, 1);
		_tenderRestoreCap.Value = r.DefaultTenderRestoreCapacity;
		_craftComp.Value = r.RestoreCraftComponents;
		_craftCred.Value = r.RestoreCraftCredits;
		_craftCycles.Value = r.RestoreCraftCycles;

		_requireWharfCheck.ButtonPressed = r.RequireWharfModule;
		_wharfCycles.Value = r.WharfOverhaulCycles;
		_compPerDestr.Value = r.RepairCompPerDestroyedPart;
		_compPerDmg.Value = r.RepairCompPerDamagedPart;
		_compPerDc.Value = r.RepairCompPerDcRestore;
		_credPerDestr.Value = r.RepairCreditsPerDestroyedPart;
		_credPerDmg.Value = r.RepairCreditsPerDamagedPart;
		_credPerCrew.Value = r.RepairCreditsPerCrewLost;
		_resupCompPerPt.Value = r.ResupplyCompPerMunitionPoint;
		_resupCredPerPt.Value = r.ResupplyCreditsPerMunitionPoint;
		_repairSizeBase.Value = r.RepairSizeScaleBasePoints;
		_repairSizeMin.Value = r.RepairSizeScaleMin;
		_repairSizeMax.Value = r.RepairSizeScaleMax;
		_creditRoundStep.Value = r.CreditRoundingStep;
		_craftReplComp.Value = r.CraftReplacementCompPerPoint;
		_craftReplCred.Value = r.CraftReplacementCreditsPerPoint;

		_annihilatedRatio.Value = Math.Round(r.AnnihilatedModuleRatio * 100f, 1);
		_rebuildPct.Value = Math.Round(r.WreckRebuildCostPercent * 100f, 1);
		_rebuildCompPerPt.Value = r.WreckRebuildCompPerShipPoint;
		_rebuildCredPerPt.Value = r.WreckRebuildCreditsPerShipPoint;
		_rebuildCycles.Value = r.WreckRebuildCycles;
		_towFuelPct.Value = Math.Round(r.TowingFuelPenaltyPercent * 100f, 1);
		_towExtraCycles.Value = r.TowingExtraTransitCycles;

		_scavVicMult.Value = Math.Round(r.ScavengeVictoryMult * 100f, 1);
		_scavWithMult.Value = Math.Round(r.ScavengeWithdrawalMult * 100f, 1);
		_scavDefMult.Value = Math.Round(r.ScavengeDefeatMult * 100f, 1);
		_scavMin.Value = r.ScavengeMineralsPer100Pts;
		_scavComp.Value = r.ScavengeComponentsPer100Pts;
		_scavFuel.Value = r.ScavengeFuelPer100Pts;
		_scavGas.Value = r.ScavengeGasPer100Pts;
		_scavCred.Value = r.ScavengeCreditsPer100Pts;
		_scavVarMin.Value = Math.Round(r.ScavengeVarianceMin * 100f, 1);
		_scavVarMax.Value = Math.Round(r.ScavengeVarianceMax * 100f, 1);
		_scavCompatChance.Value = Math.Round(r.ScavengeCompatibleAmmoChance * 100f, 1);
		_scavForeignChance.Value = Math.Round(r.ScavengeForeignAmmoChance * 100f, 1);
		_scavAnnihMult.Value = Math.Round(r.ScavengeAnnihilatedMult * 100f, 1);
		_scavEvacMult.Value = Math.Round(r.ScavengeEvacuatedMult * 100f, 1);
		_scavDmgBase.Value = Math.Round(r.ScavengeDamagedBaseMult * 100f, 1);
		_scavDmgScale.Value = Math.Round(r.ScavengeDamagedStructScale * 100f, 1);
		_scavAmmoMin.Value = Math.Round(r.ScavengeAmmoYieldMin * 100f, 1);
		_scavAmmoMax.Value = Math.Round(r.ScavengeAmmoYieldMax * 100f, 1);

		_enforceOverflowCheck.ButtonPressed = r.EnforceWarehouseOverflow;
		_defaultWarehouseSize.Value = r.DefaultStationWarehouseSize;
		_allowFieldRepairsCheck.ButtonPressed = r.AllowPlayerFieldRepairs;
		_allowCraftRestoresCheck.ButtonPressed = r.AllowPlayerCraftRestores;
		_allowWharfOrdersCheck.ButtonPressed = r.AllowPlayerWharfOrders;
		_allowDispatchesCheck.ButtonPressed = r.AllowPlayerDispatches;
		_allowStampsCheck.ButtonPressed = r.AllowPlayerStamps;
		_enableBureauPopupsCheck.ButtonPressed = r.EnableIncomingDispatchPopups;
	}

	private CampaignRules ReadFromControls()
	{
		float vMin = (float)(_scavVarMin.Value / 100.0);
		float vMax = Math.Max(vMin, (float)(_scavVarMax.Value / 100.0));

		return new CampaignRules
		{
			ShipFieldRepairBonusPercent = (float)(_shipBonusPct.Value / 100.0),
			NebulousRepairBoundPercent = (float)(_nebBoundPct.Value / 100.0),
			TenderRepairCapPercent = (float)(_tenderCapPct.Value / 100.0),
			DefaultTenderRestoreCapacity = (int)_tenderRestoreCap.Value,
			RestoreCraftComponents = (int)_craftComp.Value,
			RestoreCraftCredits = (int)_craftCred.Value,
			RestoreCraftCycles = (int)_craftCycles.Value,

			RequireWharfModule = _requireWharfCheck.ButtonPressed,
			WharfOverhaulCycles = (int)_wharfCycles.Value,
			RepairCompPerDestroyedPart = (float)_compPerDestr.Value,
			RepairCompPerDamagedPart = (float)_compPerDmg.Value,
			RepairCompPerDcRestore = (float)_compPerDc.Value,
			RepairCreditsPerDestroyedPart = (float)_credPerDestr.Value,
			RepairCreditsPerDamagedPart = (float)_credPerDmg.Value,
			RepairCreditsPerCrewLost = (float)_credPerCrew.Value,
			ResupplyCompPerMunitionPoint = (float)_resupCompPerPt.Value,
			ResupplyCreditsPerMunitionPoint = (float)_resupCredPerPt.Value,
			RepairSizeScaleBasePoints = (float)_repairSizeBase.Value,
			RepairSizeScaleMin = (float)_repairSizeMin.Value,
			RepairSizeScaleMax = Math.Max((float)_repairSizeMin.Value, (float)_repairSizeMax.Value),
			CreditRoundingStep = Math.Max(1, (int)_creditRoundStep.Value),
			CraftReplacementCompPerPoint = (float)_craftReplComp.Value,
			CraftReplacementCreditsPerPoint = (float)_craftReplCred.Value,

			AnnihilatedModuleRatio = (float)(_annihilatedRatio.Value / 100.0),
			WreckRebuildCostPercent = (float)(_rebuildPct.Value / 100.0),
			WreckRebuildCompPerShipPoint = (float)_rebuildCompPerPt.Value,
			WreckRebuildCreditsPerShipPoint = (float)_rebuildCredPerPt.Value,
			WreckRebuildCycles = (int)_rebuildCycles.Value,
			TowingFuelPenaltyPercent = (float)(_towFuelPct.Value / 100.0),
			TowingExtraTransitCycles = (int)_towExtraCycles.Value,

			ScavengeVictoryMult = (float)(_scavVicMult.Value / 100.0),
			ScavengeWithdrawalMult = (float)(_scavWithMult.Value / 100.0),
			ScavengeDefeatMult = (float)(_scavDefMult.Value / 100.0),
			ScavengeMineralsPer100Pts = (float)_scavMin.Value,
			ScavengeComponentsPer100Pts = (float)_scavComp.Value,
			ScavengeFuelPer100Pts = (float)_scavFuel.Value,
			ScavengeGasPer100Pts = (float)_scavGas.Value,
			ScavengeCreditsPer100Pts = (float)_scavCred.Value,
			ScavengeVarianceMin = vMin,
			ScavengeVarianceMax = vMax,
			ScavengeCompatibleAmmoChance = (float)(_scavCompatChance.Value / 100.0),
			ScavengeForeignAmmoChance = (float)(_scavForeignChance.Value / 100.0),
			ScavengeAnnihilatedMult = (float)(_scavAnnihMult.Value / 100.0),
			ScavengeEvacuatedMult = (float)(_scavEvacMult.Value / 100.0),
			ScavengeDamagedBaseMult = (float)(_scavDmgBase.Value / 100.0),
			ScavengeDamagedStructScale = (float)(_scavDmgScale.Value / 100.0),
			ScavengeAmmoYieldMin = (float)(_scavAmmoMin.Value / 100.0),
			ScavengeAmmoYieldMax = Math.Max((float)(_scavAmmoMin.Value / 100.0), (float)(_scavAmmoMax.Value / 100.0)),

			EnforceWarehouseOverflow = _enforceOverflowCheck.ButtonPressed,
			DefaultStationWarehouseSize = (int)_defaultWarehouseSize.Value,
			AllowPlayerFieldRepairs = _allowFieldRepairsCheck.ButtonPressed,
			AllowPlayerCraftRestores = _allowCraftRestoresCheck.ButtonPressed,
			AllowPlayerWharfOrders = _allowWharfOrdersCheck.ButtonPressed,
			AllowPlayerDispatches = _allowDispatchesCheck.ButtonPressed,
			AllowPlayerStamps = _allowStampsCheck.ButtonPressed,
			EnableIncomingDispatchPopups = _enableBureauPopupsCheck.ButtonPressed
		};
	}
}
