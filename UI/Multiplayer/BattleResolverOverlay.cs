using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

public partial class BattleResolverOverlay : ColorRect
{
	private const string PathsConfig = "user://nebulous_paths.cfg";

	public Func<CampaignLedger> LedgerProvider;
	public Action<BattleResolutionPayload, List<ParsedShipState>, bool> OnCommitBattleResolution;

	private enum OverlayStage { Hidden, CombatLockout, GmResolution, OutcomeBanner }
	private OverlayStage _stage = OverlayStage.Hidden;

	private Control _radarCanvas;
	private float _animTime = 0f;
	private float _battleElapsed = 0f;
	private string _battleTitle = "Sector Engagement";

	// Stage 1: Combat Lockout UI
	private CenterContainer _combatContainer;
	private Godot.Label _combatTitleLbl;
	private Godot.Label _combatTimerLbl;
	private Godot.Label _combatSubLbl;
	private HBoxContainer _gmCombatControls;

	// Stage 2: GM Post-Battle Resolution & Scavenge Workbench
	private CenterContainer _resolveContainer;
	private OptionButton _outcomeSelector;
	private LineEdit _titleEdit;
	private Godot.Label _saveStatusLbl;
	private CheckBox _syncAlliedDamageCheck;
	private VBoxContainer _playerRolesList;
	private VBoxContainer _alliedSummaryList;
	private VBoxContainer _enemySalvageList;
	private RichTextLabel _rollBreakdownLog;
	private Button _rerollSalvageBtn;

	private OptionButton _awardDestSelector;
	private readonly List<(bool isStation, string name)> _destMap = new List<(bool, string)>();
	private SpinBox _awardCredits, _awardMin, _awardGas, _awardComp, _awardFuel;
	private LineEdit _consumablesEdit;
	private FileDialog _saveOpenDialog;

	// Stage 3: Outcome Banner
	private CenterContainer _bannerContainer;
	private PanelContainer _bannerCard;
	private Godot.Label _bannerTitle;
	private Godot.Label _bannerSubtitle;
	private RichTextLabel _bannerDetails;
	private Button _bannerDismissBtn;

	private SkirmishBattleAnalysis _analysis;
	private readonly Dictionary<ParsedPlayerReport, string> _playerRoles = new Dictionary<ParsedPlayerReport, string>();
	private readonly Dictionary<string, CheckBox> _enemySalvageChecks = new Dictionary<string, CheckBox>(StringComparer.OrdinalIgnoreCase);
	private readonly Random _rng = new Random();

	public override void _Ready()
	{
		Name = "BattleResolverOverlay";
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		Color = new Color(0.03f, 0.015f, 0.02f, 0.90f);
		MouseFilter = MouseFilterEnum.Stop;
		Visible = false;
		ZIndex = 60;

		BuildRadarBackdrop();
		BuildCombatLockoutStage();
		BuildGmResolutionStage();
		BuildOutcomeBannerStage();

		_saveOpenDialog = new FileDialog
		{
			Title = "Load Post-Battle Nebulous .sksave",
			FileMode = FileDialog.FileModeEnum.OpenFile,
			Access = FileDialog.AccessEnum.Filesystem,
			Filters = new[] { "*.sksave ; Nebulous Skirmish Save", "*.save ; Persistent Save", "*.xml ; XML Files" }
		};
		_saveOpenDialog.FileSelected += LoadBattleSaveFile;
		AddChild(_saveOpenDialog);
	}

	public override void _Process(double delta)
	{
		if (!Visible) return;

		_animTime += (float)delta;
		if (_stage == OverlayStage.CombatLockout)
		{
			_battleElapsed += (float)delta;
			TimeSpan ts = TimeSpan.FromSeconds(_battleElapsed);
			_combatTimerLbl.Text = $"ENGAGEMENT TIME  T+ {(int)ts.TotalMinutes:D2}:{ts.Seconds:D2}";
		}

		_radarCanvas?.QueueRedraw();
	}

	// --- PUBLIC STATE TRIGGERS ---

	public void EnterCombatLockout(string title, bool isGm)
	{
		_stage = OverlayStage.CombatLockout;
		_battleTitle = string.IsNullOrWhiteSpace(title) ? "Sector Engagement" : title.Trim();
		_battleElapsed = 0f;
		_analysis = null;

		Color = new Color(0.04f, 0.015f, 0.02f, 0.91f);
		Modulate = Colors.White;
		Visible = true;

		_combatContainer.Visible = true;
		_resolveContainer.Visible = false;
		_bannerContainer.Visible = false;

		_combatTitleLbl.Text = $"⚔  {_battleTitle.ToUpper()}  ⚔";
		_combatSubLbl.Text = isGm
			? "ALL COMMANDER TERMINALS LOCKED — RESOLVE BATTLE WHEN MATCH CONCLUDES"
			: "COMBAT ENGAGEMENT IN PROGRESS — ALL COMMAND TERMINALS LOCKED BY HIGH COMMAND";
		_gmCombatControls.Visible = isGm;

		WarRoomUX.PlayBattleStart();
		WarRoomUX.TriggerTurnFeedback(hasWarning: true);

		_combatContainer.Modulate = new Color(1f, 1f, 1f, 0f);
		Tween tw = CreateTween();
		tw.TweenProperty(_combatContainer, "modulate:a", 1.0f, 0.35f)
			.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
	}

	public void CloseAborted()
	{
		_stage = OverlayStage.Hidden;
		Visible = false;
		WarRoomUX.PlayCancelFeedback();
	}

	public void ShowOutcomeBanner(BattleResolutionPayload payload)
	{
		_stage = OverlayStage.OutcomeBanner;
		Visible = true;
		Modulate = Colors.White;

		_combatContainer.Visible = false;
		_resolveContainer.Visible = false;
		_bannerContainer.Visible = true;

		Color accent;
		if (payload.Outcome == "Victory")
		{
			accent = new Color(0.32f, 0.96f, 0.56f);
			Color = new Color(0.015f, 0.045f, 0.03f, 0.88f);
			_bannerTitle.Text = "VICTORY";
			WarRoomUX.PlayBattleVictory();
		}
		else if (payload.Outcome == "Defeat")
		{
			accent = new Color(1.0f, 0.36f, 0.36f);
			Color = new Color(0.055f, 0.015f, 0.018f, 0.90f);
			_bannerTitle.Text = "DEFEAT";
			WarRoomUX.PlayBattleDefeat();
		}
		else
		{
			accent = new Color(1.0f, 0.78f, 0.30f);
			Color = new Color(0.045f, 0.035f, 0.015f, 0.88f);
			_bannerTitle.Text = "TACTICAL WITHDRAWAL";
			WarRoomUX.PlayBattleWithdrawal();
		}

		_bannerTitle.AddThemeColorOverride("font_color", accent);
		_bannerSubtitle.Text = $"{payload.BattleTitle.ToUpper()}  //  BATTLE CONCLUDED";

		List<string> lines = new List<string>();
		if (!string.IsNullOrWhiteSpace(payload.SummaryText))
			lines.Add(payload.SummaryText);

		List<string> lootParts = new List<string>();
		bool hasCargoDest = !string.IsNullOrWhiteSpace(payload.TargetEntityName);
		if (payload.AwardCredits > 0) lootParts.Add($"{payload.AwardCredits} Cr");
		if (hasCargoDest)
		{
			if (payload.AwardMinerals > 0) lootParts.Add($"{payload.AwardMinerals} Min");
			if (payload.AwardGas > 0) lootParts.Add($"{payload.AwardGas} Gas");
			if (payload.AwardComponents > 0) lootParts.Add($"{payload.AwardComponents} Comp");
			if (payload.AwardFuel > 0) lootParts.Add($"{payload.AwardFuel} Fuel");
		}

		if (lootParts.Count > 0)
		{
			string dest = string.IsNullOrWhiteSpace(payload.TargetEntityName) ? "High Command" : payload.TargetEntityName;
			lines.Add($"[b]Salvage & Spoils ({dest}):[/b] [color=#55ee88]{string.Join(", ", lootParts)}[/color]");
		}
		if (!string.IsNullOrWhiteSpace(payload.ConsumablesAwarded))
			lines.Add($"[b]Recovered Munitions:[/b] [color=#ffcc55]{payload.ConsumablesAwarded}[/color]");
		if (payload.AlliedShipsSynced > 0)
			lines.Add($"[color=#8ec4e8]Damage telemetry synced to {payload.AlliedShipsSynced} allied ship(s) on Dashboard.[/color]");

		_bannerDetails.Text = lines.Count > 0 ? string.Join("\n", lines) : "All terminals unlocking — resume strategic operations.";

		_bannerCard.PivotOffset = _bannerCard.CustomMinimumSize * 0.5f;
		_bannerCard.Scale = new Vector2(0.88f, 0.88f);
		_bannerCard.Modulate = new Color(1f, 1f, 1f, 0f);
		_bannerDismissBtn.Disabled = true;

		Tween tw = CreateTween().SetParallel(true);
		tw.TweenProperty(_bannerCard, "scale", Vector2.One, 0.38f)
			.SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
		tw.TweenProperty(_bannerCard, "modulate:a", 1.0f, 0.30f);

		Tween unlockBtn = CreateTween();
		unlockBtn.TweenInterval(0.75f);
		unlockBtn.TweenCallback(Callable.From(() =>
		{
			if (IsInstanceValid(_bannerDismissBtn))
				_bannerDismissBtn.Disabled = false;
		}));
	}

	private void DismissOutcomeBanner()
	{
		Tween exit = CreateTween().SetParallel(true);
		exit.TweenProperty(_bannerCard, "scale", new Vector2(1.05f, 1.05f), 0.25f)
			.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
		exit.TweenProperty(this, "modulate:a", 0.0f, 0.25f);
		exit.Chain().TweenCallback(Callable.From(() =>
		{
			Visible = false;
			Modulate = Colors.White;
			_bannerCard.Scale = Vector2.One;
			_stage = OverlayStage.Hidden;
		}));
	}

	// --- ANIMATED BACKDROP ---

	private void BuildRadarBackdrop()
	{
		_radarCanvas = new Control { MouseFilter = MouseFilterEnum.Ignore };
		_radarCanvas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_radarCanvas.Draw += OnRadarDraw;
		AddChild(_radarCanvas);
	}

	private void OnRadarDraw()
	{
		Vector2 sz = _radarCanvas.Size;
		if (sz.X <= 10f || sz.Y <= 10f) return;

		Vector2 center = sz * 0.5f;
		float maxR = Mathf.Min(sz.X, sz.Y) * 0.44f;

		Color ringCol = _stage switch
		{
			OverlayStage.CombatLockout => new Color(0.95f, 0.28f, 0.25f, 0.22f),
			OverlayStage.GmResolution => new Color(0.32f, 0.72f, 0.95f, 0.14f),
			_ => new Color(0.40f, 0.85f, 0.65f, 0.18f)
		};

		for (int i = 1; i <= 4; i++)
		{
			float r = maxR * (i / 4f);
			_radarCanvas.DrawArc(center, r, 0, Mathf.Tau, 72, ringCol, 1.5f, true);
		}

		_radarCanvas.DrawLine(new Vector2(center.X - maxR, center.Y), new Vector2(center.X + maxR, center.Y), ringCol, 1f);
		_radarCanvas.DrawLine(new Vector2(center.X, center.Y - maxR), new Vector2(center.X, center.Y + maxR), ringCol, 1f);

		if (_stage == OverlayStage.CombatLockout)
		{
			float angle = _animTime * 1.45f;
			Vector2 tip = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * maxR;
			_radarCanvas.DrawLine(center, tip, new Color(1f, 0.35f, 0.28f, 0.75f), 2.5f, true);
			_radarCanvas.DrawArc(center, maxR * 0.99f, angle - 0.55f, angle, 24, new Color(1f, 0.35f, 0.28f, 0.35f), 6f, true);

			float pulse = (_animTime * 0.55f) % 1.0f;
			Color waveCol = new Color(1f, 0.38f, 0.28f, (1f - pulse) * 0.38f);
			_radarCanvas.DrawArc(center, maxR * pulse, 0, Mathf.Tau, 64, waveCol, 2.2f, true);
		}
	}

	// --- STAGE 1: COMBAT LOCKOUT UI ---

	private void BuildCombatLockoutStage()
	{
		_combatContainer = new CenterContainer { Visible = false };
		_combatContainer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(_combatContainer);

		PanelContainer card = new PanelContainer { CustomMinimumSize = new Vector2(680, 260) };
		_combatContainer.AddChild(card);

		VBoxContainer box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 14);
		card.AddChild(box);

		_combatTitleLbl = new Godot.Label
		{
			Text = "⚔  SECTOR ENGAGEMENT  ⚔",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		_combatTitleLbl.AddThemeFontSizeOverride("font_size", 24);
		_combatTitleLbl.AddThemeColorOverride("font_color", new Color(1f, 0.42f, 0.35f));
		box.AddChild(_combatTitleLbl);

		_combatTimerLbl = new Godot.Label
		{
			Text = "ENGAGEMENT TIME  T+ 00:00",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		_combatTimerLbl.AddThemeFontSizeOverride("font_size", 18);
		_combatTimerLbl.AddThemeColorOverride("font_color", new Color(1f, 0.82f, 0.36f));
		box.AddChild(_combatTimerLbl);

		box.AddChild(new HSeparator());

		_combatSubLbl = new Godot.Label
		{
			Text = "COMBAT ENGAGEMENT IN PROGRESS — ALL COMMAND TERMINALS LOCKED",
			HorizontalAlignment = HorizontalAlignment.Center,
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		_combatSubLbl.AddThemeColorOverride("font_color", new Color(0.82f, 0.88f, 0.94f));
		box.AddChild(_combatSubLbl);

		_gmCombatControls = new HBoxContainer();
		_gmCombatControls.AddThemeConstantOverride("separation", 8);
		box.AddChild(_gmCombatControls);

		Button vicBtn = new Button { Text = "End: Victory >>", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 38) };
		vicBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.6f));
		vicBtn.Pressed += () => OpenGmResolution("Victory");

		Button drawBtn = new Button { Text = "End: Withdrawal >>", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 38) };
		drawBtn.AddThemeColorOverride("font_color", new Color(1f, 0.82f, 0.35f));
		drawBtn.Pressed += () => OpenGmResolution("Withdrawal");

		Button defBtn = new Button { Text = "End: Defeat >>", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 38) };
		defBtn.AddThemeColorOverride("font_color", new Color(1f, 0.45f, 0.45f));
		defBtn.Pressed += () => OpenGmResolution("Defeat");

		Button abortBtn = new Button { Text = "Cancel", CustomMinimumSize = new Vector2(85, 38) };
		abortBtn.Pressed += () => NetworkManager.Instance?.AbortBattle();

		_gmCombatControls.AddChild(vicBtn);
		_gmCombatControls.AddChild(drawBtn);
		_gmCombatControls.AddChild(defBtn);
		_gmCombatControls.AddChild(abortBtn);
	}

	// --- STAGE 2: GM RESOLUTION & SCAVENGE WORKBENCH ---

	private void BuildGmResolutionStage()
	{
		_resolveContainer = new CenterContainer { Visible = false };
		_resolveContainer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(_resolveContainer);

		PanelContainer win = new PanelContainer { CustomMinimumSize = new Vector2(1040, 650) };
		_resolveContainer.AddChild(win);

		VBoxContainer root = new VBoxContainer();
		root.AddThemeConstantOverride("separation", 8);
		win.AddChild(root);

		HBoxContainer hdr = new HBoxContainer();
		hdr.AddThemeConstantOverride("separation", 10);

		Godot.Label title = new Godot.Label
		{
			Text = "BATTLE RESOLVER & SCAVENGE GENERATOR",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		title.AddThemeFontSizeOverride("font_size", 17);
		title.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		hdr.AddChild(title);

		hdr.AddChild(new Godot.Label { Text = "Outcome:" });
		_outcomeSelector = new OptionButton { CustomMinimumSize = new Vector2(140, 0) };
		_outcomeSelector.AddItem("Victory");
		_outcomeSelector.AddItem("Withdrawal");
		_outcomeSelector.AddItem("Defeat");
		_outcomeSelector.ItemSelected += (_) => { if (_analysis != null) RollSalvageFromAnalysis(); };
		hdr.AddChild(_outcomeSelector);

		Button backBtn = new Button { Text = "Back to Lockout" };
		backBtn.Pressed += () =>
		{
			_stage = OverlayStage.CombatLockout;
			_resolveContainer.Visible = false;
			_combatContainer.Visible = true;
		};
		hdr.AddChild(backBtn);
		root.AddChild(hdr);

		HBoxContainer saveRow = new HBoxContainer();
		saveRow.AddThemeConstantOverride("separation", 8);

		_titleEdit = new LineEdit { PlaceholderText = "Battle Name / Sector...", CustomMinimumSize = new Vector2(270, 0) };
		saveRow.AddChild(_titleEdit);

		Button loadLatestBtn = new Button { Text = "Load Latest .sksave" };
		loadLatestBtn.Pressed += OnLoadLatestBattleSave;
		saveRow.AddChild(loadLatestBtn);

		Button browseSaveBtn = new Button { Text = "Browse .sksave..." };
		browseSaveBtn.Pressed += () =>
		{
			string startDir = GetSavedSkirmishDir();
			if (!string.IsNullOrEmpty(startDir)) _saveOpenDialog.CurrentDir = startDir;
			_saveOpenDialog.PopupCenteredRatio(0.75f);
		};
		saveRow.AddChild(browseSaveBtn);

		Button manualLootBtn = new Button
		{
			Text = "Quick Randomize Manual Loot",
			TooltipText = "Generate a random skirmish salvage roll without a .sksave file"
		};
		manualLootBtn.Pressed += OnQuickManualRoll;
		saveRow.AddChild(manualLootBtn);

		_saveStatusLbl = new Godot.Label
		{
			Text = "No .sksave loaded (Manual Reward Mode)",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			ClipText = true
		};
		_saveStatusLbl.AddThemeColorOverride("font_color", new Color(0.72f, 0.80f, 0.88f));
		saveRow.AddChild(_saveStatusLbl);
		root.AddChild(saveRow);

		root.AddChild(new HSeparator());

		HSplitContainer split = new HSplitContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		root.AddChild(split);

		// LEFT: Enemy Salvage Toggles + Allied Telemetry
		VBoxContainer leftCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.25f };
		leftCol.AddThemeConstantOverride("separation", 6);
		split.AddChild(leftCol);

		HBoxContainer teamRow = new HBoxContainer();
		teamRow.AddThemeConstantOverride("separation", 8);

		_syncAlliedDamageCheck = new CheckBox
		{
			Text = "Sync Campaign Ships' Damage, Restores & Wrecks (GUID-first)",
			ButtonPressed = true
		};
		teamRow.AddChild(_syncAlliedDamageCheck);
		leftCol.AddChild(teamRow);

		ScrollContainer leftScroll = new ScrollContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		leftCol.AddChild(leftScroll);

		VBoxContainer leftContent = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		leftContent.AddThemeConstantOverride("separation", 8);
		leftScroll.AddChild(leftContent);

		Godot.Label rolesHdr = new Godot.Label { Text = "BATTLE PARTICIPANTS — ASSIGN ROLES (CAMPAIGN / NPC ALLY / ENEMY):" };
		rolesHdr.AddThemeFontSizeOverride("font_size", 12);
		rolesHdr.AddThemeColorOverride("font_color", new Color(0.68f, 0.85f, 1f));
		leftContent.AddChild(rolesHdr);

		_playerRolesList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_playerRolesList.AddThemeConstantOverride("separation", 4);
		leftContent.AddChild(_playerRolesList);

		leftContent.AddChild(new HSeparator());

		Godot.Label enemyHdr = new Godot.Label { Text = "ENEMY SHIPS — TOGGLE SALVAGEABLE WRECKS:" };
		enemyHdr.AddThemeFontSizeOverride("font_size", 12);
		enemyHdr.AddThemeColorOverride("font_color", new Color(1f, 0.78f, 0.35f));
		leftContent.AddChild(enemyHdr);

		_enemySalvageList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_enemySalvageList.AddThemeConstantOverride("separation", 4);
		leftContent.AddChild(_enemySalvageList);

		leftContent.AddChild(new HSeparator());

		Godot.Label alliedHdr = new Godot.Label { Text = "ALLIED FLEET TELEMETRY (DAMAGE, RESTORES & LOSSES):" };
		alliedHdr.AddThemeFontSizeOverride("font_size", 12);
		alliedHdr.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		leftContent.AddChild(alliedHdr);

		_alliedSummaryList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_alliedSummaryList.AddThemeConstantOverride("separation", 4);
		leftContent.AddChild(_alliedSummaryList);

		// RIGHT: Editable Rewards + Roll Breakdown
		VBoxContainer rightCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.0f };
		rightCol.AddThemeConstantOverride("separation", 8);
		split.AddChild(rightCol);

		HBoxContainer rollHdr = new HBoxContainer();
		Godot.Label awardTitle = new Godot.Label
		{
			Text = "AWARDED SALVAGE & SPOILS (EDITABLE):",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		awardTitle.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.6f));
		rollHdr.AddChild(awardTitle);

		_rerollSalvageBtn = new Button { Text = "Re-Roll Scavenge", Disabled = true };
		_rerollSalvageBtn.Pressed += RollSalvageFromAnalysis;
		rollHdr.AddChild(_rerollSalvageBtn);
		rightCol.AddChild(rollHdr);

		HBoxContainer destRow = new HBoxContainer();
		destRow.AddThemeConstantOverride("separation", 8);
		destRow.AddChild(new Godot.Label { Text = "Deliver To:" });
		_awardDestSelector = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		destRow.AddChild(_awardDestSelector);
		rightCol.AddChild(destRow);

		GridContainer awardGrid = new GridContainer { Columns = 2 };
		awardGrid.AddThemeConstantOverride("h_separation", 8);
		awardGrid.AddThemeConstantOverride("v_separation", 6);
		rightCol.AddChild(awardGrid);

		_awardCredits = MakeRewardSpin("Credits: ", 99999999, 25);
		_awardMin = MakeRewardSpin("Minerals: ", 999999, 10);
		_awardGas = MakeRewardSpin("Gas: ", 999999, 10);
		_awardComp = MakeRewardSpin("Components: ", 999999, 5);
		_awardFuel = MakeRewardSpin("Fuel: ", 999999, 10);

		awardGrid.AddChild(_awardCredits);
		awardGrid.AddChild(_awardMin);
		awardGrid.AddChild(_awardGas);
		awardGrid.AddChild(_awardComp);
		awardGrid.AddChild(_awardFuel);

		rightCol.AddChild(new Godot.Label { Text = "Recovered Munitions / Consumables (Editable):" });
		_consumablesEdit = new LineEdit
		{
			PlaceholderText = "e.g. 400x 20mm Slug, 6x SGM-100, 1x Restore Pack..."
		};
		rightCol.AddChild(_consumablesEdit);

		Godot.Label bdLbl = new Godot.Label { Text = "SCAVENGE ROLL BREAKDOWN:" };
		bdLbl.AddThemeFontSizeOverride("font_size", 12);
		bdLbl.AddThemeColorOverride("font_color", new Color(0.65f, 0.75f, 0.85f));
		rightCol.AddChild(bdLbl);

		PanelContainer bdPanel = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		_rollBreakdownLog = new RichTextLabel
		{
			BbcodeEnabled = true,
			ScrollFollowing = true,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill
		};
		_rollBreakdownLog.AddThemeFontSizeOverride("normal_font_size", 12);
		_rollBreakdownLog.AddThemeFontSizeOverride("bold_font_size", 12);
		bdPanel.AddChild(_rollBreakdownLog);
		rightCol.AddChild(bdPanel);

		HBoxContainer footer = new HBoxContainer();
		footer.AddThemeConstantOverride("separation", 10);
		footer.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

		Button commitBtn = new Button
		{
			Text = "Confirm & Broadcast Battle Outcome >>",
			CustomMinimumSize = new Vector2(310, 40)
		};
		commitBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.6f));
		commitBtn.Pressed += OnCommitResolution;
		footer.AddChild(commitBtn);
		root.AddChild(footer);
	}

	private static SpinBox MakeRewardSpin(string prefix, double max, double step)
	{
		return new SpinBox
		{
			Prefix = prefix,
			MinValue = 0,
			MaxValue = max,
			Step = step,
			Rounded = true,
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
	}

	private void OpenGmResolution(string initialOutcome)
	{
		WarRoomCatalog.EnsureLoaded();
		_stage = OverlayStage.GmResolution;
		_combatContainer.Visible = false;
		_resolveContainer.Visible = true;
		_bannerContainer.Visible = false;

		_titleEdit.Text = _battleTitle;
		for (int i = 0; i < _outcomeSelector.ItemCount; i++)
		{
			if (_outcomeSelector.GetItemText(i) == initialOutcome)
			{
				_outcomeSelector.Select(i);
				break;
			}
		}

		_awardCredits.Value = 0;
		_awardMin.Value = 0;
		_awardGas.Value = 0;
		_awardComp.Value = 0;
		_awardFuel.Value = 0;
		_consumablesEdit.Text = "";
		_saveStatusLbl.Text = WarRoomCatalog.IsLoaded
			? "No .sksave loaded (Manual Mode — Catalog Ready)"
			: "No .sksave loaded (Manual Mode)";
		_rollBreakdownLog.Text = "[color=#8ca4bc]Upload a post-battle .sksave to auto-roll salvage & parse allied damage, or enter manual rewards above.[/color]";
		_rerollSalvageBtn.Disabled = true;

		PopulateDestinations();
		ClearSaveLists();
	}

	private void PopulateDestinations()
	{
		_awardDestSelector.Clear();
		_destMap.Clear();

		CampaignLedger ledger = LedgerProvider?.Invoke();
		if (ledger != null)
		{
			foreach (Fleet fl in ledger.Fleets)
			{
				_destMap.Add((false, fl.Name));
				_awardDestSelector.AddItem($"[Fleet] {fl.Name}");
			}
			foreach (Station st in ledger.Stations)
			{
				_destMap.Add((true, st.Name));
				_awardDestSelector.AddItem($"[Station] {st.Name}");
			}
		}

		_destMap.Add((true, ""));
		_awardDestSelector.AddItem("(Credits / Log Only — No Cargo Delivery)");
		_awardDestSelector.Select(0);
	}

	private void ClearSaveLists()
	{
		foreach (Node c in _playerRolesList.GetChildren()) c.QueueFree();
		foreach (Node c in _enemySalvageList.GetChildren()) c.QueueFree();
		foreach (Node c in _alliedSummaryList.GetChildren()) c.QueueFree();
		_playerRoles.Clear();
		_enemySalvageChecks.Clear();

		_playerRolesList.AddChild(new Godot.Label { Text = "Load a .sksave to assign participant roles." });
		_enemySalvageList.AddChild(new Godot.Label { Text = "Load a .sksave to inspect enemy wrecks." });
		_alliedSummaryList.AddChild(new Godot.Label { Text = "Load a .sksave to inspect campaign ship damage." });
	}

	private string GetSavedSkirmishDir()
	{
		ConfigFile cfg = new ConfigFile();
		if (cfg.Load(PathsConfig) != Error.Ok) return "";
		string baseDir = (string)cfg.GetValue("nebulous", "base_dir", "");
		if (string.IsNullOrWhiteSpace(baseDir)) return "";
		string sk = Path.Combine(baseDir, "Saves", "Skirmish");
		return Directory.Exists(sk) ? sk : (Directory.Exists(baseDir) ? baseDir : "");
	}

	private void OnLoadLatestBattleSave()
	{
		string dir = GetSavedSkirmishDir();
		if (string.IsNullOrEmpty(dir))
		{
			_saveStatusLbl.Text = "Set Nebulous Folder in XML Save Editor tab, or use Browse .sksave...";
			_saveOpenDialog.PopupCenteredRatio(0.75f);
			return;
		}

		string latest = Directory.GetFiles(dir, "*.sksave")
			.OrderByDescending(File.GetLastWriteTimeUtc)
			.FirstOrDefault();

		if (string.IsNullOrEmpty(latest))
		{
			_saveStatusLbl.Text = "No .sksave files found in Skirmish folder.";
			return;
		}

		LoadBattleSaveFile(latest);
	}

	private void LoadBattleSaveFile(string filePath)
	{
		try
		{
			WarRoomCatalog.EnsureLoaded();
			string globalPath = ProjectSettings.GlobalizePath(filePath);
			XDocument doc = XDocument.Load(globalPath);
			List<ShipClassDef> classes = LedgerProvider?.Invoke()?.ShipClasses;

			_analysis = NebulousSaveProcessor.AnalyzeSkirmishSave(doc, classes, LedgerProvider?.Invoke()?.Rules);
			_saveStatusLbl.Text = $"Loaded: {Path.GetFileName(globalPath)} ({_analysis.AllShips.Count} ships)";
			_rerollSalvageBtn.Disabled = false;

			AutoAssignPlayerRolesAndBuildUI();
			RebuildSaveLists();
			WarRoomUX.PlayNotifyFeedback();
		}
		catch (Exception ex)
		{
			_saveStatusLbl.Text = $"Error loading .sksave: {ex.Message}";
			WarRoomUX.PlayAlertFeedback();
		}
	}

	private void AutoAssignPlayerRolesAndBuildUI()
	{
		foreach (Node c in _playerRolesList.GetChildren()) c.QueueFree();
		_playerRoles.Clear();
		if (_analysis == null) return;

		CampaignLedger ledger = LedgerProvider?.Invoke();
		var ledgerGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		if (ledger != null)
		{
			foreach (Fleet fl in ledger.Fleets)
			{
				foreach (Ship sh in fl.Ships)
				{
					if (!string.IsNullOrWhiteSpace(sh.LastXmlShipKey))
						ledgerGuids.Add(sh.LastXmlShipKey);
				}
			}
		}

		// Pass 1: Detect players whose ship GUIDs already exist in Campaign Ledger
		var campaignTeams = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var guidMatched = new HashSet<ParsedPlayerReport>();
		foreach (ParsedPlayerReport p in _analysis.Players)
		{
			if (p.Ships.Any(s => !string.IsNullOrWhiteSpace(s.ShipKey) && ledgerGuids.Contains(s.ShipKey)))
			{
				guidMatched.Add(p);
				if (!string.IsNullOrWhiteSpace(p.Team)) campaignTeams.Add(p.Team);
			}
		}

		// Pass 2: Fallback if no GUIDs are linked yet (prefer human player team)
		if (campaignTeams.Count == 0)
		{
			ParsedPlayerReport human = _analysis.Players.FirstOrDefault(p => !p.IsBot) ?? _analysis.Players.FirstOrDefault();
			if (human != null && !string.IsNullOrWhiteSpace(human.Team))
				campaignTeams.Add(human.Team);
		}

		foreach (ParsedPlayerReport p in _analysis.Players)
		{
			ParsedPlayerReport localPlayer = p;
			string defaultRole;
			if (guidMatched.Contains(localPlayer))
				defaultRole = "Campaign";
			else if (campaignTeams.Contains(localPlayer.Team ?? ""))
				defaultRole = localPlayer.IsBot ? "NPC Ally" : "Campaign";
			else
				defaultRole = "Enemy";

			_playerRoles[localPlayer] = defaultRole;

			HBoxContainer row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			row.AddThemeConstantOverride("separation", 8);

			string botTag = localPlayer.IsBot ? " [AI]" : "";
			string matchTag = guidMatched.Contains(localPlayer) ? " [GUID]" : "";
			Godot.Label lbl = new Godot.Label
			{
				Text = $"{localPlayer.Name}{botTag} — {localPlayer.FleetName} [{localPlayer.Team}, {localPlayer.Ships.Count} ships]{matchTag}",
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
				ClipText = true
			};
			lbl.AddThemeFontSizeOverride("font_size", 12);
			row.AddChild(lbl);

			OptionButton roleSel = new OptionButton { CustomMinimumSize = new Vector2(125, 0) };
			roleSel.AddItem("Campaign");
			roleSel.AddItem("NPC Ally");
			roleSel.AddItem("Enemy");
			roleSel.Select(defaultRole == "Campaign" ? 0 : (defaultRole == "NPC Ally" ? 1 : 2));
			roleSel.ItemSelected += (idx) =>
			{
				_playerRoles[localPlayer] = roleSel.GetItemText((int)idx);
				RebuildSaveLists();
			};
			row.AddChild(roleSel);
			_playerRolesList.AddChild(row);
		}
	}

	private List<ParsedShipState> GetShipsByRole(string role)
	{
		if (_analysis == null) return new List<ParsedShipState>();
		return _analysis.Players
			.Where(p => _playerRoles.TryGetValue(p, out string r) && r == role)
			.SelectMany(p => p.Ships)
			.ToList();
	}

	private void RebuildSaveLists()
	{
		foreach (Node c in _enemySalvageList.GetChildren()) c.QueueFree();
		foreach (Node c in _alliedSummaryList.GetChildren()) c.QueueFree();
		_enemySalvageChecks.Clear();

		if (_analysis == null) return;

		List<ParsedShipState> allies = GetShipsByRole("Campaign");
		List<ParsedShipState> npcAllies = GetShipsByRole("NPC Ally");
		List<ParsedShipState> enemies = GetShipsByRole("Enemy");

		if (enemies.Count == 0)
		{
			_enemySalvageList.AddChild(new Godot.Label { Text = "No enemy ships found on opposing team." });
		}
		else
		{
			foreach (ParsedShipState enemy in enemies)
			{
				ParsedShipState localEnemy = enemy;
				string structInfo = localEnemy.MaxStructureHP > 0f
					? $"{Math.Round(100f * localEnemy.StructureHP / localEnemy.MaxStructureHP)}% Struct"
					: $"Struct {localEnemy.StructureHP:0}";

				CheckBox cb = new CheckBox
				{
					Text = $"{localEnemy.Name} [{localEnemy.MappedClass}, {localEnemy.PointCost} pts] — {localEnemy.StatusBadge} ({structInfo})",
					ButtonPressed = localEnemy.IsSalvageableByDefault
				};
				if (localEnemy.IsAnnihilated)
					cb.AddThemeColorOverride("font_color", new Color(1f, 0.48f, 0.48f));
				else if (localEnemy.IsDestroyed)
					cb.AddThemeColorOverride("font_color", new Color(1f, 0.85f, 0.40f));
				else
					cb.AddThemeColorOverride("font_color", new Color(0.70f, 0.78f, 0.86f));

				cb.Toggled += (_) => RollSalvageFromAnalysis();
				_enemySalvageChecks[localEnemy.ShipKey] = cb;
				_enemySalvageList.AddChild(cb);
			}
		}

		if (npcAllies.Count > 0)
		{
			Godot.Label npcLbl = new Godot.Label
			{
				Text = $"({npcAllies.Count} NPC Ally ship(s) excluded from Campaign damage sync & enemy salvage)"
			};
			npcLbl.AddThemeFontSizeOverride("font_size", 11);
			npcLbl.AddThemeColorOverride("font_color", new Color(0.62f, 0.72f, 0.82f));
			_alliedSummaryList.AddChild(npcLbl);
		}

		if (allies.Count == 0)
		{
			_alliedSummaryList.AddChild(new Godot.Label { Text = "No participants assigned as 'Campaign' above." });
		}
		else
		{
			foreach (ParsedShipState ally in allies)
			{
				string structStr = ally.MaxStructureHP > 0f
					? $" | {Math.Round(100f * ally.StructureHP / ally.MaxStructureHP)}% Hull"
					: "";
				string dmgPart = ally.DamagedParts.Count > 0
					? $" | {ally.DamagedParts.Count} part(s) hit ({ally.DestroyedPartCount} destr)"
					: "";
				string restorePart = ally.TotalRestoreCapacity > 0
					? $" | Restores {ally.RemainingRestores}/{ally.TotalRestoreCapacity}"
					: "";

				Godot.Label lbl = new Godot.Label
				{
					Text = $"• {ally.Name} [{ally.MappedClass}] — {ally.StatusBadge}{structStr}{dmgPart}{restorePart}"
				};
				Color col = ally.IsDestroyed
					? new Color(1f, 0.42f, 0.42f)
					: (ally.HasAnyDamage ? new Color(1f, 0.80f, 0.32f) : new Color(0.45f, 0.95f, 0.60f));
				lbl.AddThemeColorOverride("font_color", col);
				_alliedSummaryList.AddChild(lbl);
			}
		}

		RollSalvageFromAnalysis();
	}

	private void RollSalvageFromAnalysis()
	{
		if (_analysis == null) return;

		string outcome = _outcomeSelector.GetItemText(_outcomeSelector.Selected);
		List<ParsedShipState> allies = GetShipsByRole("Campaign");
		List<ParsedShipState> enemies = GetShipsByRole("Enemy");

		var enabledKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var kv in _enemySalvageChecks)
		{
			if (kv.Value.ButtonPressed) enabledKeys.Add(kv.Key);
		}

		CampaignLedger activeLedger = LedgerProvider?.Invoke();
		ScavengeRollResult roll = NebulousSaveProcessor.GenerateEnemyScavenge(
			enemies, enabledKeys, allies, outcome, _rng, activeLedger?.Rules, activeLedger?.ShipClasses);

		_awardCredits.Value = roll.Credits;
		_awardMin.Value = roll.Minerals;
		_awardGas.Value = roll.Gas;
		_awardComp.Value = roll.Components;
		_awardFuel.Value = roll.Fuel;
		_consumablesEdit.Text = roll.FormatConsumablesNote();

		_rollBreakdownLog.Text = roll.BreakdownLines.Count == 0
			? "[color=#ffbb44]No enemy ships checked for salvage. Toggle any enemy ship on the left or enter manual rewards above.[/color]"
			: string.Join("\n", roll.BreakdownLines);
	}

	private void OnQuickManualRoll()
	{
		string outcome = _outcomeSelector.GetItemText(_outcomeSelector.Selected);
		double mult = outcome == "Victory" ? 1.0 : (outcome == "Withdrawal" ? 0.45 : 0.15);

		_awardCredits.Value = Math.Round((200 + _rng.Next(600)) * mult / 25.0) * 25.0;
		_awardMin.Value = Math.Round((60 + _rng.Next(180)) * mult);
		_awardGas.Value = Math.Round((20 + _rng.Next(70)) * mult);
		_awardComp.Value = Math.Round((10 + _rng.Next(45)) * mult);
		_awardFuel.Value = Math.Round((30 + _rng.Next(90)) * mult);

		_rollBreakdownLog.Text = $"[color=#55ddff]Generated quick manual skirmish loot ({outcome} modifier). Edit any value freely before confirming.[/color]";
		WarRoomUX.PlayNotifyFeedback();
	}

	private void OnCommitResolution()
	{
		string outcome = _outcomeSelector.GetItemText(_outcomeSelector.Selected);
		string title = string.IsNullOrWhiteSpace(_titleEdit.Text) ? _battleTitle : _titleEdit.Text.Trim();

		bool targetIsStation = true;
		string targetName = "";
		if (_awardDestSelector.Selected >= 0 && _awardDestSelector.Selected < _destMap.Count)
		{
			targetIsStation = _destMap[_awardDestSelector.Selected].isStation;
			targetName = _destMap[_awardDestSelector.Selected].name;
		}

		List<ParsedShipState> allies = _analysis != null ? GetShipsByRole("Campaign") : new List<ParsedShipState>();

		int intactCount = allies.Count(s => !s.IsDestroyed && !s.HasAnyDamage);
		int dmgCount = allies.Count(s => !s.IsDestroyed && s.HasAnyDamage);
		int lostCount = allies.Count(s => s.IsDestroyed);

		string summary = _analysis != null
			? $"Allied Force Report: {intactCount} intact, {dmgCount} damaged, {lostCount} lost."
			: $"Battle resolved manually by High Command ({outcome}).";

		BattleResolutionPayload payload = new BattleResolutionPayload
		{
			BattleTitle = title,
			Outcome = outcome,
			SummaryText = summary,
			AwardCredits = (int)_awardCredits.Value,
			AwardMinerals = (int)_awardMin.Value,
			AwardGas = (int)_awardGas.Value,
			AwardComponents = (int)_awardComp.Value,
			AwardFuel = (int)_awardFuel.Value,
			TargetIsStation = targetIsStation,
			TargetEntityName = targetName,
			ConsumablesAwarded = _consumablesEdit.Text.Trim()
		};

		OnCommitBattleResolution?.Invoke(payload, allies, _syncAlliedDamageCheck.ButtonPressed);
	}

	// --- STAGE 3: OUTCOME BANNER UI ---

	private void BuildOutcomeBannerStage()
	{
		_bannerContainer = new CenterContainer { Visible = false };
		_bannerContainer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(_bannerContainer);

		_bannerCard = new PanelContainer { CustomMinimumSize = new Vector2(640, 290) };
		_bannerContainer.AddChild(_bannerCard);

		VBoxContainer box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 12);
		_bannerCard.AddChild(box);

		_bannerTitle = new Godot.Label
		{
			Text = "VICTORY",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		_bannerTitle.AddThemeFontSizeOverride("font_size", 32);
		box.AddChild(_bannerTitle);

		_bannerSubtitle = new Godot.Label
		{
			Text = "SECTOR ENGAGEMENT // BATTLE CONCLUDED",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		_bannerSubtitle.AddThemeFontSizeOverride("font_size", 12);
		_bannerSubtitle.AddThemeColorOverride("font_color", new Color(0.72f, 0.80f, 0.88f));
		box.AddChild(_bannerSubtitle);

		box.AddChild(new HSeparator());

		_bannerDetails = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = false,
			ScrollActive = true,
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			CustomMinimumSize = new Vector2(0, 105),
			SizeFlagsVertical = SizeFlags.ExpandFill
		};
		box.AddChild(_bannerDetails);

		_bannerDismissBtn = new Button
		{
			Text = "Return to Command Deck",
			CustomMinimumSize = new Vector2(0, 38)
		};
		_bannerDismissBtn.Pressed += DismissOutcomeBanner;
		box.AddChild(_bannerDismissBtn);
	}
}
