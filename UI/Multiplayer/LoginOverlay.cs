// UI/Multiplayer/LoginOverlay.cs
using Godot;
using System;
using System.Linq;

public partial class LoginOverlay : ColorRect
{
	public Action OnEnterCommandDeck;

	private PanelContainer _card;
	private Button _langBtn;
	private VBoxContainer _loginStage;
	private VBoxContainer _briefingStage;

	// Login controls
	private Button _tabOfflineBtn;
	private Button _tabHostBtn;
	private Button _tabJoinBtn;

	private VBoxContainer _offlinePanel;
	private VBoxContainer _hostPanel;
	private VBoxContainer _joinPanel;

	private SpinBox _hostPortInput;
	private LineEdit _joinIpInput;
	private SpinBox _joinPortInput;
	private LineEdit _callsignInput;
	private LineEdit _accessCodeInput;
	private Godot.Label _errorLabel;
	private Button _connectBtn;

	// Briefing controls
	private Godot.Label _greetingTitle;
	private Godot.Label _greetingSubtitle;
	private RichTextLabel _briefingBody;
	private RichTextLabel _briefingStats;
	private ProgressBar _bootBar;
	private StyleBoxFlat _bootBarFill;
	private Button _enterDeckBtn;

	private int _selectedTab = 0; // 0 = Offline GM, 1 = Host GM, 2 = Join Commander
	private bool _isTransitioning = false;

	public override void _Ready()
	{
		Name = "LoginOverlay";
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		Color = new Color(0.02f, 0.03f, 0.06f, 0.84f);
		ZIndex = 50;

		WarRoomLoc.EnsureAttached(GetTree());
		BuildUI();
		WarRoomLoc.OnLanguageChanged += UpdateLangButton;
		UpdateLangButton();

		NetworkManager.Instance.OnAuthSucceeded += HandleClientAuthSuccess;
		NetworkManager.Instance.OnAuthFailed += HandleAuthFailed;

		SwitchTab(0);
	}

	public override void _ExitTree()
	{
		WarRoomLoc.OnLanguageChanged -= UpdateLangButton;

		if (NetworkManager.Instance != null)
		{
			NetworkManager.Instance.OnAuthSucceeded -= HandleClientAuthSuccess;
			NetworkManager.Instance.OnAuthFailed -= HandleAuthFailed;
		}
	}

	private void BuildUI()
	{
		CenterContainer center = new CenterContainer();
		center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(center);

		_card = new PanelContainer
		{
			CustomMinimumSize = new Vector2(640, 455)
		};
		center.AddChild(_card);

		MarginContainer pad = new MarginContainer();
		pad.AddThemeConstantOverride("margin_left", 24);
		pad.AddThemeConstantOverride("margin_right", 24);
		pad.AddThemeConstantOverride("margin_top", 20);
		pad.AddThemeConstantOverride("margin_bottom", 20);
		_card.AddChild(pad);

		// --- STAGE 1: AUTH / CONNECTION TERMINAL ---
		_loginStage = new VBoxContainer();
		_loginStage.AddThemeConstantOverride("separation", 12);
		pad.AddChild(_loginStage);

		HBoxContainer hdrRow = new HBoxContainer();
		hdrRow.AddThemeConstantOverride("separation", 8);

		Godot.Label header = new Godot.Label
		{
			Text = "NEBULOUS WAR ROOM // COMMAND UPLINK",
			HorizontalAlignment = HorizontalAlignment.Center,
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		header.AddThemeFontSizeOverride("font_size", 18);
		hdrRow.AddChild(header);

		_langBtn = new Button
		{
			Text = "EN",
			CustomMinimumSize = new Vector2(54, 0),
			TooltipText = "Switch interface language (EN / RU)"
		};
		_langBtn.SetMeta("_loc_skip", true);
		_langBtn.Pressed += () => WarRoomLoc.ToggleLanguage();
		hdrRow.AddChild(_langBtn);
		_loginStage.AddChild(hdrRow);

		_loginStage.AddChild(new HSeparator());

		HBoxContainer modeRow = new HBoxContainer();
		modeRow.AddThemeConstantOverride("separation", 8);
		_loginStage.AddChild(modeRow);

		_tabOfflineBtn = new Button { Text = "Offline GM", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_tabHostBtn = new Button { Text = "Host Campaign (GM)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_tabJoinBtn = new Button { Text = "Join (Commander)", SizeFlagsHorizontal = SizeFlags.ExpandFill };

		_tabOfflineBtn.Pressed += () => SwitchTab(0);
		_tabHostBtn.Pressed += () => SwitchTab(1);
		_tabJoinBtn.Pressed += () => SwitchTab(2);

		modeRow.AddChild(_tabOfflineBtn);
		modeRow.AddChild(_tabHostBtn);
		modeRow.AddChild(_tabJoinBtn);

		// Offline Panel
		_offlinePanel = new VBoxContainer();
		_offlinePanel.AddThemeConstantOverride("separation", 8);
		_offlinePanel.AddChild(new Godot.Label
		{
			Text = "Launch locally in Game Master mode for solo prep, XML save editing, and campaign setup.\nYou can start hosting live at any time from the Comms menu.",
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		});
		_loginStage.AddChild(_offlinePanel);

		// Host Panel
		_hostPanel = new VBoxContainer();
		_hostPanel.AddThemeConstantOverride("separation", 8);
		_hostPanel.AddChild(new Godot.Label
		{
			Text = "Open an ENet server on this machine so Commanders can log in with their GM-assigned Callsign and Access Code.",
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		});
		HBoxContainer hostPortRow = new HBoxContainer();
		hostPortRow.AddChild(new Godot.Label { Text = "UDP Port:", CustomMinimumSize = new Vector2(110, 0) });
		_hostPortInput = new SpinBox { MinValue = 1024, MaxValue = 65535, Value = 7777, Rounded = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		hostPortRow.AddChild(_hostPortInput);
		_hostPanel.AddChild(hostPortRow);
		_loginStage.AddChild(_hostPanel);

		// Join Panel
		_joinPanel = new VBoxContainer();
		_joinPanel.AddThemeConstantOverride("separation", 8);

		HBoxContainer ipRow = new HBoxContainer();
		ipRow.AddChild(new Godot.Label { Text = "Host IP:", CustomMinimumSize = new Vector2(110, 0) });
		_joinIpInput = new LineEdit { Text = "127.0.0.1", PlaceholderText = "IP / Tailscale / ZeroTier address", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		ipRow.AddChild(_joinIpInput);
		_joinPanel.AddChild(ipRow);

		HBoxContainer joinPortRow = new HBoxContainer();
		joinPortRow.AddChild(new Godot.Label { Text = "UDP Port:", CustomMinimumSize = new Vector2(110, 0) });
		_joinPortInput = new SpinBox { MinValue = 1024, MaxValue = 65535, Value = 7777, Rounded = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		joinPortRow.AddChild(_joinPortInput);
		_joinPanel.AddChild(joinPortRow);

		HBoxContainer callsignRow = new HBoxContainer();
		callsignRow.AddChild(new Godot.Label { Text = "Callsign:", CustomMinimumSize = new Vector2(110, 0) });
		_callsignInput = new LineEdit { Text = "Vance", PlaceholderText = "Your assigned Commander name", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		callsignRow.AddChild(_callsignInput);
		_joinPanel.AddChild(callsignRow);

		HBoxContainer codeRow = new HBoxContainer();
		codeRow.AddChild(new Godot.Label { Text = "Access Code:", CustomMinimumSize = new Vector2(110, 0) });
		_accessCodeInput = new LineEdit { Text = "1234", Secret = true, PlaceholderText = "PIN / Password from GM", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		codeRow.AddChild(_accessCodeInput);
		_joinPanel.AddChild(codeRow);

		_loginStage.AddChild(_joinPanel);

		Control spacer = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
		_loginStage.AddChild(spacer);

		_errorLabel = new Godot.Label
		{
			Text = "",
			HorizontalAlignment = HorizontalAlignment.Center,
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		_errorLabel.AddThemeColorOverride("font_color", new Color(1f, 0.45f, 0.45f));
		_loginStage.AddChild(_errorLabel);

		_connectBtn = new Button
		{
			Text = "Launch Command Deck",
			CustomMinimumSize = new Vector2(0, 38)
		};
		_connectBtn.Pressed += OnPrimaryActionPressed;
		_loginStage.AddChild(_connectBtn);

		// --- STAGE 2: COMMAND BRIEFING ("GREETINGS, COMMANDER <NAME>") ---
		_briefingStage = new VBoxContainer { Visible = false };
		_briefingStage.AddThemeConstantOverride("separation", 10);
		pad.AddChild(_briefingStage);

		_greetingTitle = new Godot.Label
		{
			Text = "Greetings, Game Master",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		_greetingTitle.AddThemeFontSizeOverride("font_size", 22);
		_briefingStage.AddChild(_greetingTitle);

		_greetingSubtitle = new Godot.Label
		{
			Text = "CLEARANCE: HIGH COMMAND // LOCAL SESSION",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		_greetingSubtitle.AddThemeFontSizeOverride("font_size", 12);
		_greetingSubtitle.AddThemeColorOverride("font_color", new Color(0.65f, 0.78f, 0.90f));
		_briefingStage.AddChild(_greetingSubtitle);

		_briefingStage.AddChild(new HSeparator());

		PanelContainer briefBox = new PanelContainer
		{
			CustomMinimumSize = new Vector2(0, 118),
			SizeFlagsVertical = SizeFlags.ExpandFill
		};
		_briefingBody = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = false,
			ScrollActive = true,
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill
		};
		briefBox.AddChild(_briefingBody);
		_briefingStage.AddChild(briefBox);

		_briefingStats = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = false,
			ScrollActive = false,
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			CustomMinimumSize = new Vector2(0, 96)
		};
		_briefingStats.AddThemeFontSizeOverride("normal_font_size", 14);
		_briefingStats.AddThemeFontSizeOverride("bold_font_size", 14);
		_briefingStage.AddChild(_briefingStats);

		// Uplink engagement progress bar
		_bootBar = new ProgressBar
		{
			MinValue = 0,
			MaxValue = 100,
			Value = 0,
			ShowPercentage = false,
			CustomMinimumSize = new Vector2(0, 8),
			Modulate = new Color(1f, 1f, 1f, 0.25f)
		};
		StyleBoxFlat barBg = new StyleBoxFlat { BgColor = new Color(0.06f, 0.09f, 0.14f, 0.95f) };
		barBg.SetBorderWidthAll(1);
		barBg.BorderColor = new Color(0.22f, 0.34f, 0.48f, 0.6f);
		barBg.SetCornerRadiusAll(3);

		_bootBarFill = new StyleBoxFlat { BgColor = WarRoomUX.PrimaryColor };
		_bootBarFill.SetCornerRadiusAll(3);

		_bootBar.AddThemeStyleboxOverride("background", barBg);
		_bootBar.AddThemeStyleboxOverride("fill", _bootBarFill);
		_briefingStage.AddChild(_bootBar);

		_enterDeckBtn = new Button
		{
			Text = "Enter Command Deck >>",
			CustomMinimumSize = new Vector2(0, 40)
		};
		_enterDeckBtn.Pressed += OnEnterDeckPressed;
		_briefingStage.AddChild(_enterDeckBtn);
	}

	private void SwitchTab(int tab)
	{
		_selectedTab = tab;
		_errorLabel.Text = "";

		_offlinePanel.Visible = tab == 0;
		_hostPanel.Visible = tab == 1;
		_joinPanel.Visible = tab == 2;

		_tabOfflineBtn.Modulate = tab == 0 ? WarRoomUX.PrimaryColor : new Color(0.7f, 0.75f, 0.82f);
		_tabHostBtn.Modulate = tab == 1 ? WarRoomUX.PrimaryColor : new Color(0.7f, 0.75f, 0.82f);
		_tabJoinBtn.Modulate = tab == 2 ? WarRoomUX.PrimaryColor : new Color(0.7f, 0.75f, 0.82f);

		_connectBtn.Disabled = false;
		_connectBtn.Text = tab switch
		{
			0 => "Launch Offline (Game Master)",
			1 => "Host Campaign Server (Game Master)",
			_ => "Establish Uplink (Commander Login)"
		};
	}

	public void ShowLoginScreen(string statusError = "")
	{
		_isTransitioning = false;
		Modulate = Colors.White;
		_card.Scale = Vector2.One;
		_card.Modulate = Colors.White;

		_loginStage.Visible = true;
		_briefingStage.Visible = false;
		_connectBtn.Disabled = false;
		_errorLabel.Text = statusError;
		Visible = true;
	}

	private void OnPrimaryActionPressed()
	{
		_errorLabel.Text = "";

		if (_selectedTab == 0)
		{
			NetworkManager.Instance.StartOfflineGM();
			ShowBriefing(isGm: true, null);
		}
		else if (_selectedTab == 1)
		{
			int port = (int)_hostPortInput.Value;
			Error err = NetworkManager.Instance.StartHost(port);
			if (err != Error.Ok)
			{
				_errorLabel.Text = $"Could not start host on port {port} ({err}). Is another server already running on that port?";
				return;
			}
			ShowBriefing(isGm: true, null);
		}
		else
		{
			string ip = _joinIpInput.Text.Trim();
			int port = (int)_joinPortInput.Value;
			string callsign = _callsignInput.Text.Trim();
			string code = _accessCodeInput.Text.Trim();

			if (string.IsNullOrEmpty(ip) || string.IsNullOrEmpty(callsign))
			{
				_errorLabel.Text = "Please enter both a Host IP and your Commander Callsign.";
				return;
			}

			_connectBtn.Disabled = true;
			_connectBtn.Text = "Authenticating with High Command...";
			NetworkManager.Instance.JoinServer(ip, port, callsign, code);
		}
	}

	private void HandleClientAuthSuccess(PlayerAccount account, string ledgerJson)
	{
		ShowBriefing(isGm: false, account);
	}

	private void HandleAuthFailed(string reason)
	{
		ShowLoginScreen(reason);
	}

	private void ShowBriefing(bool isGm, PlayerAccount account)
	{
		CampaignLedger ledger = NetworkManager.Instance.LedgerProvider?.Invoke();

		_isTransitioning = false;
		Modulate = Colors.White;
		_loginStage.Visible = false;
		_briefingStage.Visible = true;
		Visible = true;

		_enterDeckBtn.Disabled = false;
		_enterDeckBtn.Text = "Enter Command Deck >>";
		_bootBar.Value = 0;
		_bootBar.Modulate = new Color(1f, 1f, 1f, 0.25f);
		_bootBarFill.BgColor = WarRoomUX.PrimaryColor;

		_greetingTitle.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);

		if (isGm)
		{
			_greetingTitle.Text = "Greetings, Game Master";
			_greetingSubtitle.Text = NetworkManager.Instance.IsHosting
				? $"UPLINK ACTIVE // HOSTING ON UDP PORT {NetworkManager.Instance.ActivePort}"
				: "OFFLINE COMMAND MODE // FULL LEDGER AUTHORITY";

			string motd = ledger?.CampaignBriefing ?? "No active briefing set.";
			_briefingBody.Text = $"[b]Active Commander Briefing:[/b]\n{motd}";

			int accCount = ledger?.Accounts?.Count ?? 0;
			int fleetCount = ledger?.Fleets?.Count ?? 0;
			int stCount = ledger?.Stations?.Count ?? 0;
			int cycle = ledger?.CurrentCycle ?? 1;

			_briefingStats.Text =
				$"[b]Campaign Status:[/b] Cycle {cycle}  |  {fleetCount} Fleets  |  {stCount} Stations\n" +
				$"[b]Personnel:[/b] {accCount} Commander account(s) registered.\n" +
				$"[color=#8ca4bc]Open Comms / Accounts in the top bar to manage personnel or host live.[/color]";
		}
		else
		{
			string rank = string.IsNullOrWhiteSpace(account.RankTitle) ? "Commander" : account.RankTitle;
			_greetingTitle.Text = $"Greetings, {rank} {account.Callsign}";
			_greetingSubtitle.Text = $"FACTION: {account.Faction.ToUpper()}  //  CLEARANCE: FLEET COMMANDER";

			string motd = ledger?.CampaignBriefing ?? "Stand by for orders from the Game Master.";
			_briefingBody.Text = $"[b]High Command Briefing:[/b]\n{motd}";

			int cycle = ledger?.CurrentCycle ?? 1;
			int myFleets = ledger?.Fleets?.Count(f => string.Equals(f.Owner, account.Callsign, StringComparison.OrdinalIgnoreCase)) ?? 0;
			int totalFleets = ledger?.Fleets?.Count ?? 0;
			int credits = ledger?.GlobalCredits ?? 0;
			int rp = ledger?.GlobalRP ?? 0;

			_briefingStats.Text =
				$"[b]Current Cycle:[/b] {cycle}  |  [b]Global Credits:[/b] {credits}  |  [b]Global RP:[/b] {rp}\n" +
				$"[b]Fleet Registry:[/b] {myFleets} assigned to your command ({totalFleets} tracked sector-wide).";
		}

		// Arrival animation: subtle pop-in + typewriter reveal on the Greeting title
		Vector2 pivot = _card.Size.X > 10f ? _card.Size * 0.5f : _card.CustomMinimumSize * 0.5f;
		_card.PivotOffset = pivot;
		_card.Scale = new Vector2(0.95f, 0.95f);
		_card.Modulate = new Color(1f, 1f, 1f, 0f);
		_greetingTitle.VisibleRatio = 0f;

		Tween intro = CreateTween().SetParallel(true);
		intro.TweenProperty(_card, "scale", Vector2.One, 0.24f)
			.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		intro.TweenProperty(_card, "modulate:a", 1.0f, 0.20f);
		intro.TweenProperty(_greetingTitle, "visible_ratio", 1.0f, 0.42f)
			.SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);

		WarRoomUX.PlayResearchFeedback();
	}

	private void UpdateLangButton()
	{
		if (_langBtn == null || !GodotObject.IsInstanceValid(_langBtn)) return;
		_langBtn.Text = WarRoomLoc.IsRussian ? "RU" : "EN";
		_langBtn.AddThemeColorOverride("font_color",
			WarRoomLoc.IsRussian ? new Color(0.45f, 0.96f, 0.65f) : WarRoomUX.PrimaryColor);
	}

	private void OnEnterDeckPressed()
	{
		if (_isTransitioning) return;
		_isTransitioning = true;

		_enterDeckBtn.Disabled = true;
		_enterDeckBtn.Text = "ESTABLISHING ENCRYPTED CARRIER...";
		_bootBarFill.BgColor = WarRoomUX.PrimaryColor;

		_card.PivotOffset = _card.Size * 0.5f;

		// Rising carrier-wave audio across the 2.1s boot sequence
		WarRoomUX.PlayUplinkRising();

		Tween seq = CreateTween();
		seq.TweenProperty(_bootBar, "modulate:a", 1.0f, 0.12f);

		// Stage 1: 0 -> 28%
		seq.TweenProperty(_bootBar, "value", 28.0, 0.55f)
			.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		seq.TweenCallback(Callable.From(() => _enterDeckBtn.Text = "SYNCHRONIZING SECTOR TELEMETRY..."));

		// Stage 2: 28 -> 62%
		seq.TweenProperty(_bootBar, "value", 62.0, 0.65f)
			.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
		seq.TweenCallback(Callable.From(() => _enterDeckBtn.Text = "VERIFYING COMMAND CLEARANCE..."));

		// Stage 3: 62 -> 90%
		seq.TweenProperty(_bootBar, "value", 90.0, 0.55f)
			.SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.InOut);
		seq.TweenCallback(Callable.From(() => _enterDeckBtn.Text = "LOCKING CIC BRIDGE LINK..."));

		// Stage 4: 90 -> 100% + join chime & radar sweep
		seq.TweenProperty(_bootBar, "value", 100.0, 0.35f)
			.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		seq.TweenCallback(Callable.From(() =>
		{
			_enterDeckBtn.Text = "COMMAND DECK ONLINE";
			WarRoomUX.PlayPeerJoined();
			WarRoomUX.TriggerTurnFeedback(hasWarning: false);
		}));

		seq.TweenInterval(0.26f);

		seq.TweenCallback(Callable.From(() =>
		{
			Tween exit = CreateTween().SetParallel(true);
			exit.TweenProperty(_card, "scale", new Vector2(1.06f, 1.06f), 0.32f)
				.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
			exit.TweenProperty(this, "modulate:a", 0.0f, 0.32f)
				.SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
			exit.Chain().TweenCallback(Callable.From(() =>
			{
				Visible = false;
				Modulate = Colors.White;
				_card.Scale = Vector2.One;
				_isTransitioning = false;
				OnEnterCommandDeck?.Invoke();
			}));
		}));
	}
}
