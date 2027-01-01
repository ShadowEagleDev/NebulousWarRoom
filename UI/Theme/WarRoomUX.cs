using Godot;
using System;
using System.Collections.Generic;

public partial class WarRoomUX : Node
{
	public static WarRoomUX Instance { get; private set; }
	public static Color PrimaryColor => Instance != null ? Instance._pal.Primary : new Color(0.28f, 0.82f, 1.00f);

	private struct ThemePalette
	{
		public string Name;
		public Color SpaceBg;
		public Color BgGlass;
		public Color Surface;
		public Color SurfaceHover;
		public Color SurfacePress;
		public Color InputBg;
		public Color Border;
		public Color Primary;
		public Color Secondary;
		public Color Text;
		public Color TextDim;
	}

	private static readonly ThemePalette[] Palettes =
	{
		new ThemePalette
		{
			Name = "CIC Cyan",
			SpaceBg      = new Color(0.035f, 0.050f, 0.082f),
			BgGlass      = new Color(0.055f, 0.078f, 0.125f, 0.72f),
			Surface      = new Color(0.085f, 0.115f, 0.175f, 0.92f),
			SurfaceHover = new Color(0.125f, 0.175f, 0.255f, 0.96f),
			SurfacePress = new Color(0.070f, 0.145f, 0.220f, 0.98f),
			InputBg      = new Color(0.045f, 0.065f, 0.105f, 0.94f),
			Border       = new Color(0.21f,  0.34f,  0.48f,  0.85f),
			Primary      = new Color(0.28f,  0.82f,  1.00f,  1.00f),
			Secondary    = new Color(0.98f,  0.72f,  0.24f,  1.00f),
			Text         = new Color(0.90f,  0.94f,  0.98f,  1.00f),
			TextDim      = new Color(0.56f,  0.65f,  0.76f,  1.00f)
		},
		new ThemePalette
		{
			Name = "Tactical Orange",
			SpaceBg      = new Color(0.065f, 0.042f, 0.028f),
			BgGlass      = new Color(0.095f, 0.064f, 0.044f, 0.74f),
			Surface      = new Color(0.145f, 0.098f, 0.066f, 0.92f),
			SurfaceHover = new Color(0.215f, 0.142f, 0.090f, 0.96f),
			SurfacePress = new Color(0.175f, 0.105f, 0.055f, 0.98f),
			InputBg      = new Color(0.075f, 0.050f, 0.035f, 0.94f),
			Border       = new Color(0.46f,  0.29f,  0.16f,  0.88f),
			Primary      = new Color(1.00f,  0.56f,  0.16f,  1.00f),
			Secondary    = new Color(0.38f,  0.78f,  0.96f,  1.00f),
			Text         = new Color(0.98f,  0.93f,  0.87f,  1.00f),
			TextDim      = new Color(0.72f,  0.61f,  0.52f,  1.00f)
		},
		new ThemePalette
		{
			Name = "Emerald Ops",
			SpaceBg      = new Color(0.028f, 0.060f, 0.048f),
			BgGlass      = new Color(0.045f, 0.090f, 0.072f, 0.74f),
			Surface      = new Color(0.068f, 0.132f, 0.105f, 0.92f),
			SurfaceHover = new Color(0.098f, 0.195f, 0.150f, 0.96f),
			SurfacePress = new Color(0.058f, 0.155f, 0.115f, 0.98f),
			InputBg      = new Color(0.035f, 0.072f, 0.056f, 0.94f),
			Border       = new Color(0.18f,  0.42f,  0.30f,  0.85f),
			Primary      = new Color(0.26f,  0.92f,  0.58f,  1.00f),
			Secondary    = new Color(0.95f,  0.80f,  0.28f,  1.00f),
			Text         = new Color(0.89f,  0.97f,  0.92f,  1.00f),
			TextDim      = new Color(0.54f,  0.70f,  0.61f,  1.00f)
		},
		new ThemePalette
		{
			Name = "Crimson Fleet",
			SpaceBg      = new Color(0.068f, 0.028f, 0.035f),
			BgGlass      = new Color(0.100f, 0.045f, 0.056f, 0.74f),
			Surface      = new Color(0.150f, 0.070f, 0.085f, 0.92f),
			SurfaceHover = new Color(0.220f, 0.098f, 0.118f, 0.96f),
			SurfacePress = new Color(0.180f, 0.065f, 0.082f, 0.98f),
			InputBg      = new Color(0.078f, 0.036f, 0.045f, 0.94f),
			Border       = new Color(0.46f,  0.20f,  0.25f,  0.88f),
			Primary      = new Color(1.00f,  0.34f,  0.38f,  1.00f),
			Secondary    = new Color(0.96f,  0.74f,  0.30f,  1.00f),
			Text         = new Color(0.98f,  0.90f,  0.91f,  1.00f),
			TextDim      = new Color(0.72f,  0.56f,  0.59f,  1.00f)
		},
		new ThemePalette
		{
			Name = "Stealth Slate",
			SpaceBg      = new Color(0.045f, 0.048f, 0.056f),
			BgGlass      = new Color(0.072f, 0.078f, 0.090f, 0.75f),
			Surface      = new Color(0.112f, 0.120f, 0.138f, 0.92f),
			SurfaceHover = new Color(0.165f, 0.178f, 0.202f, 0.96f),
			SurfacePress = new Color(0.095f, 0.105f, 0.125f, 0.98f),
			InputBg      = new Color(0.058f, 0.062f, 0.072f, 0.94f),
			Border       = new Color(0.30f,  0.33f,  0.39f,  0.88f),
			Primary      = new Color(0.84f,  0.90f,  0.98f,  1.00f),
			Secondary    = new Color(0.48f,  0.76f,  0.96f,  1.00f),
			Text         = new Color(0.93f,  0.94f,  0.96f,  1.00f),
			TextDim      = new Color(0.60f,  0.63f,  0.69f,  1.00f)
		}
	};

	private const string PrefsPath = "user://warroom_prefs.cfg";

	private StarfieldBackdrop _backdrop;
	private WarRoomAudio _audio;
	private Theme _theme;
	private int _paletteIndex = 0;
	private ThemePalette _pal => Palettes[_paletteIndex];

	private readonly HashSet<ulong> _wiredSignalIds = new HashSet<ulong>();
	private Button _globalMuteBtn;
	private OptionButton _themeSelector;

	// Procedural 16x16 icons
	private ImageTexture _iconFleet;
	private ImageTexture _iconStation;
	private ImageTexture _iconAdvance;
	private ImageTexture _iconUndo;
	private ImageTexture _iconSave;
	private ImageTexture _iconLoad;
	private ImageTexture _iconSettings;
	private ImageTexture _iconTransfer;
	private ImageTexture _iconSoundOn;
	private ImageTexture _iconSoundOff;

	public override void _Ready()
	{
		Instance = this;

		_audio = new WarRoomAudio();
		AddChild(_audio);

		LoadPrefs();
		BuildProceduralIcons();
		_theme = BuildTheme(_pal);

		GetTree().NodeAdded += OnNodeAdded;
		CallDeferred(MethodName.InitializeCurrentScene);
	}

	private void LoadPrefs()
	{
		ConfigFile cfg = new ConfigFile();
		if (cfg.Load(PrefsPath) == Error.Ok)
		{
			_paletteIndex = Math.Clamp((int)cfg.GetValue("ux", "theme_index", 0), 0, Palettes.Length - 1);
			_audio.Muted = (bool)cfg.GetValue("ux", "muted", false);
		}
	}

	private void SavePrefs()
	{
		ConfigFile cfg = new ConfigFile();
		cfg.SetValue("ux", "theme_index", _paletteIndex);
		cfg.SetValue("ux", "muted", _audio.Muted);
		cfg.Save(PrefsPath);
	}

	private async void InitializeCurrentScene()
	{
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

		Node sceneRoot = GetTree().CurrentScene;
		if (sceneRoot is Control rootCtrl)
		{
			rootCtrl.Theme = _theme;

			_backdrop = new StarfieldBackdrop { Name = "StarfieldBackdrop" };
			rootCtrl.AddChild(_backdrop);
			rootCtrl.MoveChild(_backdrop, 0);
			_backdrop.SetPalette(_pal.SpaceBg, _pal.Primary, _pal.Secondary);

			InjectGlobalHeaderBar(rootCtrl);
			StyleRecursive(rootCtrl);
		}
	}

	private void InjectGlobalHeaderBar(Control rootCtrl)
	{
		if (rootCtrl.HasNode("GlobalUtilityBar")) return;

		HBoxContainer bar = new HBoxContainer
		{
			Name = "GlobalUtilityBar",
			AnchorLeft = 1f,
			AnchorRight = 1f,
			AnchorTop = 0f,
			AnchorBottom = 0f,
			GrowHorizontal = Control.GrowDirection.Begin,
			OffsetRight = -10f,
			OffsetTop = 2f,
			ZIndex = 20
		};
		bar.AddThemeConstantOverride("separation", 8);

		_themeSelector = new OptionButton
		{
			Name = "ThemeSelector",
			TooltipText = "Switch CIC color theme",
			CustomMinimumSize = new Vector2(142, 26)
		};
		foreach (ThemePalette p in Palettes)
		{
			_themeSelector.AddItem(p.Name);
		}
		_themeSelector.Select(_paletteIndex);
		_themeSelector.ItemSelected += (idx) => ApplyPalette((int)idx);
		bar.AddChild(_themeSelector);

		_globalMuteBtn = new Button
		{
			Name = "GlobalSfxBtn",
			Text = "SFX",
			TooltipText = "Toggle UI sound effects",
			CustomMinimumSize = new Vector2(68, 26)
		};
		_globalMuteBtn.Pressed += () =>
		{
			_audio.Muted = !_audio.Muted;
			UpdateMuteButtonVisual();
			SavePrefs();
		};
		bar.AddChild(_globalMuteBtn);

		rootCtrl.AddChild(bar);
		UpdateMuteButtonVisual();
	}

	private void UpdateMuteButtonVisual()
	{
		if (_globalMuteBtn == null || !IsInstanceValid(_globalMuteBtn)) return;
		_globalMuteBtn.Icon = _audio.Muted ? _iconSoundOff : _iconSoundOn;
		_globalMuteBtn.Modulate = _audio.Muted ? new Color(0.65f, 0.65f, 0.70f) : Colors.White;
	}

	public void ApplyPalette(int index)
	{
		_paletteIndex = Math.Clamp(index, 0, Palettes.Length - 1);
		BuildProceduralIcons();
		_theme = BuildTheme(_pal);
		SavePrefs();

		Node sceneRoot = GetTree().CurrentScene;
		if (sceneRoot is Control rootCtrl)
		{
			rootCtrl.Theme = _theme;
			_backdrop?.SetPalette(_pal.SpaceBg, _pal.Primary, _pal.Secondary);
			StyleRecursive(rootCtrl);
		}
		UpdateMuteButtonVisual();
	}

	private void OnNodeAdded(Node node)
	{
		if (node is not Control) return;
		Callable.From(() =>
		{
			if (IsInstanceValid(node)) StyleSingleNode(node);
		}).CallDeferred();
	}

	private void StyleRecursive(Node node)
	{
		StyleSingleNode(node);
		foreach (Node child in node.GetChildren())
		{
			StyleRecursive(child);
		}
	}

	private void StyleSingleNode(Node node)
	{
		// 1. Wire action-specific sounds ONCE per button (no overlap with Advance / Undo)
		ulong id = node.GetInstanceId();
		if (node is BaseButton btn && _wiredSignalIds.Add(id))
		{
			WireButtonSound(btn);
		}

		// 2. Consistent container spacing
		if (node is BoxContainer box)
		{
			if (!box.HasThemeConstantOverride("separation"))
				box.AddThemeConstantOverride("separation", 8);
		}
		else if (node is FlowContainer flow)
		{
			flow.AddThemeConstantOverride("h_separation", 12);
			flow.AddThemeConstantOverride("v_separation", 12);
		}
		else if (node is SplitContainer split)
		{
			split.AddThemeConstantOverride("separation", 10);
		}

		// 3. Fleet & Station Cards
		if (node is FleetCard)
		{
			ApplyCardTheme(node, _pal.Primary, _iconFleet);
		}
		else if (node is StationCard)
		{
			ApplyCardTheme(node, _pal.Secondary, _iconStation);
		}

		// 4. Modals (opaque frame + drop shadow + auto-center every time they open)
		if (node is ColorRect cr && cr.Name.ToString().EndsWith("Modal"))
		{
			cr.Color = new Color(0.01f, 0.015f, 0.025f, 0.72f);
			if (cr.GetNodeOrNull<PanelContainer>("Window") is PanelContainer win)
			{
				StyleBoxFlat modalBox = MakeBox(
					new Color(_pal.Surface.R * 0.80f, _pal.Surface.G * 0.80f, _pal.Surface.B * 0.80f, 0.97f),
					_pal.Primary, 2, 8, 16);
				modalBox.ShadowColor = new Color(0f, 0f, 0f, 0.55f);
				modalBox.ShadowSize = 18;
				win.AddThemeStyleboxOverride("panel", modalBox);

				Vector2 targetSize = cr.Name.ToString() switch
				{
					"SettingsModal" => new Vector2(780f, 440f),
					"FleetEditorModal" => new Vector2(1140f, 520f),
					"StationEditorModal" => new Vector2(920f, 500f),
					"TransferModal" => new Vector2(760f, 440f),
					_ => Vector2.Zero
				};

				if (targetSize != Vector2.Zero && _wiredSignalIds.Add(id))
				{
					cr.VisibilityChanged += () =>
					{
						if (!cr.Visible) return;
						CenterModalWindow(cr, win, targetSize);
						Callable.From(() =>
						{
							if (IsInstanceValid(cr) && IsInstanceValid(win) && cr.Visible)
								CenterModalWindow(cr, win, targetSize);
						}).CallDeferred();
					};
				}

				if (targetSize != Vector2.Zero)
				{
					CenterModalWindow(cr, win, targetSize);
				}
			}
		}

		// 5. Fix ClassEditRow column proportions inside SettingsModal
		if (node is ClassEditRow classRow)
		{
			StyleClassEditRow(classRow);
		}

		// 6. History Log terminal frame
		if (node is RichTextLabel rtl && rtl.Name == "HistoryLog")
		{
			StyleBoxFlat logBox = MakeBox(_pal.InputBg, _pal.Border, 1, 6, 10);
			rtl.AddThemeStyleboxOverride("normal", logBox);
		}

		// 7. Top bar button icons & Advance Cycle highlight
		if (node is Button topBtn)
		{
			string n = topBtn.Name.ToString();
			if (n == "AdvanceButton")
			{
				topBtn.Icon = _iconAdvance;
				topBtn.AddThemeStyleboxOverride("normal", MakeBox(new Color(_pal.Primary.R * 0.25f, _pal.Primary.G * 0.25f, _pal.Primary.B * 0.25f, 0.95f), _pal.Primary, 1, 5, 10, 6));
				topBtn.AddThemeStyleboxOverride("hover", MakeBox(new Color(_pal.Primary.R * 0.38f, _pal.Primary.G * 0.38f, _pal.Primary.B * 0.38f, 0.98f), _pal.Primary, 1, 5, 10, 6));
			}
			else if (n == "SaveCampaignButton") topBtn.Icon = _iconSave;
			else if (n == "LoadCampaignButton") topBtn.Icon = _iconLoad;
			else if (n == "SettingsBtn") topBtn.Icon = _iconSettings;
			else if (n == "TransferBtn") topBtn.Icon = _iconTransfer;
			else if (topBtn.Text.Contains("Undo")) topBtn.Icon = _iconUndo;
		}

		// 8. Highlight Global Credits / RP readout
		if (node is Label lbl)
		{
			if (lbl.Name == "CreditsLabel")
				lbl.AddThemeColorOverride("font_color", _pal.Secondary);
			else if (lbl.Name == "RPLabel")
				lbl.AddThemeColorOverride("font_color", _pal.Primary);
		}
	}

	private void CenterModalWindow(ColorRect backdrop, PanelContainer win, Vector2 desiredSize)
	{
		Vector2 bounds = backdrop.Size.X > 100f && backdrop.Size.Y > 100f
			? backdrop.Size
			: GetViewport().GetVisibleRect().Size;

		float targetW = Mathf.Min(desiredSize.X, Math.Max(480f, bounds.X - 48f));
		float targetH = Mathf.Min(desiredSize.Y, Math.Max(320f, bounds.Y - 48f));

		win.AnchorLeft = 0f;
		win.AnchorTop = 0f;
		win.AnchorRight = 0f;
		win.AnchorBottom = 0f;

		win.CustomMinimumSize = new Vector2(targetW, targetH);
		Vector2 minCombined = win.GetCombinedMinimumSize();
		float finalW = Mathf.Min(Math.Max(targetW, minCombined.X), bounds.X - 24f);
		float finalH = Mathf.Min(Math.Max(targetH, minCombined.Y), bounds.Y - 24f);

		win.Size = new Vector2(finalW, finalH);
		win.Position = new Vector2(
			Mathf.Max(12f, (bounds.X - finalW) * 0.5f),
			Mathf.Max(12f, (bounds.Y - finalH) * 0.5f)
		);
	}

	private void StyleClassEditRow(ClassEditRow row)
	{
		row.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		row.AddThemeConstantOverride("separation", 6);

		foreach (Node child in row.GetChildren())
		{
			if (child is LineEdit nameEdit)
			{
				nameEdit.CustomMinimumSize = new Vector2(130, 0);
				nameEdit.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
			}
			else if (child is SpinBox sb)
			{
				sb.CustomMinimumSize = new Vector2(106, 0);
				sb.SizeFlagsHorizontal = Control.SizeFlags.Fill;
			}
			else if (child is Button delBtn)
			{
				if (delBtn.Text.StartsWith("Delete")) delBtn.Text = "Delete";
				delBtn.CustomMinimumSize = new Vector2(68, 0);
				delBtn.AddThemeColorOverride("font_color", new Color(1f, 0.48f, 0.48f));
			}
		}
	}

	private void WireButtonSound(BaseButton btn)
	{
		string name = btn.Name.ToString();
		string text = btn is Button b ? (b.Text ?? "") : "";

		// Dedicated sounds handled by DashboardUI / WarRoomUX — never stack a click underneath
		if (name == "AdvanceButton" || text.Contains("Undo") || name == "GlobalSfxBtn")
			return;

		if (name.Contains("Delete", StringComparison.OrdinalIgnoreCase) ||
			text.Contains("Delete", StringComparison.OrdinalIgnoreCase) ||
			text.Contains("Cancel", StringComparison.OrdinalIgnoreCase) ||
			text.Trim() == "X")
		{
			btn.Pressed += () => _audio?.PlayCancel();
		}
		else if (text.Contains("Save", StringComparison.OrdinalIgnoreCase) ||
				 text.StartsWith("+ Add", StringComparison.OrdinalIgnoreCase) ||
				 text.Contains("Confirm", StringComparison.OrdinalIgnoreCase) ||
				 text.Contains("Execute", StringComparison.OrdinalIgnoreCase))
		{
			btn.Pressed += () => _audio?.PlayConfirm();
		}
		else
		{
			btn.Pressed += () => _audio?.PlaySoftTick();
		}
	}

	private void ApplyCardTheme(Node cardNode, Color accent, ImageTexture headerIcon)
	{
		PanelContainer panel = cardNode as PanelContainer ?? cardNode.GetNodeOrNull<PanelContainer>("PanelContainer");
		if (panel != null)
		{
			StyleBoxFlat cardBox = MakeBox(
				new Color(_pal.Surface.R * 0.78f, _pal.Surface.G * 0.78f, _pal.Surface.B * 0.78f, 0.88f),
				new Color(accent.R, accent.G, accent.B, 0.55f), 1, 7, 10);
			cardBox.BorderWidthTop = 3;
			cardBox.BorderColor = accent;
			panel.AddThemeStyleboxOverride("panel", cardBox);
		}

		foreach (Node child in cardNode.FindChildren("*", "Button", true, false))
		{
			if (child is Button headerBtn)
			{
				headerBtn.Icon = headerIcon;
				headerBtn.AddThemeColorOverride("font_color", _pal.Text);
				headerBtn.AddThemeStyleboxOverride("normal", MakeBox(new Color(accent.R, accent.G, accent.B, 0.14f), new Color(accent.R, accent.G, accent.B, 0.35f), 1, 4, 8, 5));
				headerBtn.AddThemeStyleboxOverride("hover", MakeBox(new Color(accent.R, accent.G, accent.B, 0.26f), accent, 1, 4, 8, 5));
				break;
			}
		}
	}

	// --- PUBLIC HOOKS FOR GAMEPLAY FEEDBACK ---

	public static void TriggerTurnFeedback(bool hasWarning = false)
	{
		if (Instance == null) return;
		Instance._backdrop?.TriggerCyclePulse();
		if (hasWarning) Instance._audio?.PlayAlert();
		else Instance._audio?.PlayTurnAdvance();
	}

	public static void PlayUndoFeedback() => Instance?._audio?.PlayUndo();
	public static void PlayResearchFeedback() => Instance?._audio?.PlayResearch();
	public static void PlayUplinkRising() => Instance?._audio?.PlayUplinkRising();
	public static void PlayPeerJoined() => Instance?._audio?.PlayPeerJoined();
	public static void PlayNotifyFeedback() => Instance?._audio?.PlayNotify();
	public static void PlayTradeIncoming() => Instance?._audio?.PlayTradeIncoming();
	public static void PlayConfirmFeedback() => Instance?._audio?.PlayConfirm();
	public static void PlayCancelFeedback() => Instance?._audio?.PlayCancel();
	public static void PlayAlertFeedback() => Instance?._audio?.PlayAlert();
	public static void PlayBattleStart() => Instance?._audio?.PlayBattleStart();
	public static void PlayBattleVictory() => Instance?._audio?.PlayBattleVictory();
	public static void PlayBattleDefeat() => Instance?._audio?.PlayBattleDefeat();
	public static void PlayBattleWithdrawal() => Instance?._audio?.PlayBattleWithdrawal();
	public static void PlayStampSlam() => Instance?._audio?.PlayStampSlam();
	public static void PlayDispatchSent() => Instance?._audio?.PlayDispatchSent();
	public static void PlayIncomingDispatch() => Instance?._audio?.PlayIncomingDispatch();
	public static void PlayBreakingNews() => Instance?._audio?.PlayBreakingNews();

	public static void PulseControl(Control ctrl, Color flashColor)
	{
		if (ctrl == null || !IsInstanceValid(ctrl)) return;
		Tween tw = ctrl.CreateTween();
		tw.TweenProperty(ctrl, "modulate", flashColor, 0.10f);
		tw.TweenProperty(ctrl, "modulate", Colors.White, 0.35f);
	}

	// --- THEME BUILDER ---

	private Theme BuildTheme(ThemePalette p)
	{
		Theme t = new Theme();

		t.SetStylebox("normal", "Button", MakeBox(p.Surface, p.Border, 1, 5, 10, 6));
		t.SetStylebox("hover", "Button", MakeBox(p.SurfaceHover, p.Primary, 1, 5, 10, 6));
		t.SetStylebox("pressed", "Button", MakeBox(p.SurfacePress, p.Primary, 1, 5, 10, 6));
		t.SetStylebox("disabled", "Button", MakeBox(new Color(p.InputBg.R, p.InputBg.G, p.InputBg.B, 0.55f), new Color(p.Border.R, p.Border.G, p.Border.B, 0.35f), 1, 5, 10, 6));
		t.SetStylebox("focus", "Button", MakeBox(Colors.Transparent, new Color(p.Primary.R, p.Primary.G, p.Primary.B, 0.45f), 1, 5, 0));
		t.SetColor("font_color", "Button", p.Text);
		t.SetColor("font_hover_color", "Button", Colors.White);
		t.SetColor("font_disabled_color", "Button", p.TextDim);

		t.SetStylebox("normal", "OptionButton", MakeBox(p.Surface, p.Border, 1, 5, 10, 5));
		t.SetStylebox("hover", "OptionButton", MakeBox(p.SurfaceHover, p.Primary, 1, 5, 10, 5));
		t.SetColor("font_color", "OptionButton", p.Text);

		StyleBoxFlat inputNormal = MakeBox(p.InputBg, p.Border, 1, 4, 8, 5);
		StyleBoxFlat inputFocus = MakeBox(p.InputBg, p.Primary, 1, 4, 8, 5);
		t.SetStylebox("normal", "LineEdit", inputNormal);
		t.SetStylebox("focus", "LineEdit", inputFocus);
		t.SetColor("font_color", "LineEdit", p.Text);
		t.SetColor("font_placeholder_color", "LineEdit", p.TextDim);

		t.SetStylebox("normal", "TextEdit", inputNormal);
		t.SetStylebox("focus", "TextEdit", inputFocus);
		t.SetColor("font_color", "TextEdit", p.Text);

		StyleBoxFlat tabPanel = MakeBox(p.BgGlass, new Color(p.Border.R, p.Border.G, p.Border.B, 0.6f), 1, 0, 14);
		t.SetStylebox("panel", "TabContainer", tabPanel);

		StyleBoxFlat tabSelected = MakeBox(p.Surface, p.Primary, 1, 4, 14, 7);
		tabSelected.BorderWidthTop = 2;
		tabSelected.BorderWidthBottom = 0;
		tabSelected.CornerRadiusBottomLeft = 0;
		tabSelected.CornerRadiusBottomRight = 0;

		StyleBoxFlat tabUnselected = MakeBox(p.InputBg, new Color(p.Border.R, p.Border.G, p.Border.B, 0.45f), 1, 4, 14, 7);
		tabUnselected.BorderWidthBottom = 0;
		tabUnselected.CornerRadiusBottomLeft = 0;
		tabUnselected.CornerRadiusBottomRight = 0;

		StyleBoxFlat tabHovered = MakeBox(p.SurfaceHover, p.Primary, 1, 4, 14, 7);
		tabHovered.BorderWidthBottom = 0;
		tabHovered.CornerRadiusBottomLeft = 0;
		tabHovered.CornerRadiusBottomRight = 0;

		t.SetStylebox("tab_selected", "TabContainer", tabSelected);
		t.SetStylebox("tab_unselected", "TabContainer", tabUnselected);
		t.SetStylebox("tab_hovered", "TabContainer", tabHovered);
		t.SetColor("font_selected_color", "TabContainer", p.Primary);
		t.SetColor("font_unselected_color", "TabContainer", p.TextDim);
		t.SetColor("font_hovered_color", "TabContainer", p.Text);

		t.SetStylebox("panel", "PanelContainer", MakeBox(p.Surface, p.Border, 1, 6, 8));
		t.SetStylebox("panel", "Panel", MakeBox(p.Surface, p.Border, 1, 6, 8));
		t.SetColor("font_color", "Label", p.Text);

		StyleBoxLine sep = new StyleBoxLine { Color = new Color(p.Primary.R, p.Primary.G, p.Primary.B, 0.28f), Thickness = 1 };
		t.SetStylebox("separator", "HSeparator", sep);
		t.SetStylebox("separator", "VSeparator", sep);

		t.SetStylebox("panel", "Tree", MakeBox(new Color(p.InputBg.R, p.InputBg.G, p.InputBg.B, 0.85f), p.Border, 1, 6, 8));
		t.SetStylebox("selected", "Tree", MakeBox(new Color(p.Primary.R * 0.28f, p.Primary.G * 0.28f, p.Primary.B * 0.28f, 0.85f), p.Primary, 1, 3, 4));
		t.SetStylebox("selected_focus", "Tree", MakeBox(new Color(p.Primary.R * 0.36f, p.Primary.G * 0.36f, p.Primary.B * 0.36f, 0.95f), p.Primary, 1, 3, 4));
		t.SetColor("font_color", "Tree", p.Text);
		t.SetColor("guide_color", "Tree", new Color(p.Border.R, p.Border.G, p.Border.B, 0.25f));
		t.SetColor("relationship_line_color", "Tree", new Color(p.Primary.R, p.Primary.G, p.Primary.B, 0.35f));

		t.SetStylebox("panel", "TooltipPanel", MakeBox(p.InputBg, p.Primary, 1, 4, 8));
		t.SetStylebox("panel", "PopupMenu", MakeBox(p.Surface, p.Primary, 1, 5, 6));
		t.SetStylebox("hover", "PopupMenu", MakeBox(p.SurfaceHover, p.Primary, 1, 3, 4));

		return t;
	}

	private static StyleBoxFlat MakeBox(Color bg, Color border, int borderWidth, int radius, int padX, int padY = -1)
	{
		if (padY < 0) padY = padX;
		StyleBoxFlat box = new StyleBoxFlat
		{
			BgColor = bg,
			BorderColor = border,
			ContentMarginLeft = padX,
			ContentMarginRight = padX,
			ContentMarginTop = padY,
			ContentMarginBottom = padY
		};
		box.SetBorderWidthAll(borderWidth);
		box.SetCornerRadiusAll(radius);
		return box;
	}

	// --- PROCEDURAL 16x16 ICON GENERATOR ---

	private void BuildProceduralIcons()
	{
		_iconFleet = MakeIcon((x, y) =>
		{
			int dx = Math.Abs(x - 7);
			return (y >= 2 && y <= 13 && dx <= (y - 2) / 2 + 1 && !(y > 9 && dx <= (y - 9)));
		}, _pal.Primary);

		_iconStation = MakeIcon((x, y) =>
		{
			int d = Math.Abs(x - 7) + Math.Abs(y - 7);
			return (d == 5 || d == 6 || d <= 2);
		}, _pal.Secondary);

		_iconAdvance = MakeIcon((x, y) =>
		{
			int dy = Math.Abs(y - 7);
			bool a1 = x >= 2 && x <= 7 && dy <= (7 - x);
			bool a2 = x >= 8 && x <= 13 && dy <= (13 - x);
			return a1 || a2;
		}, _pal.Primary);

		_iconUndo = MakeIcon((x, y) =>
		{
			int dy = Math.Abs(y - 7);
			bool head = x >= 2 && x <= 7 && dy <= (x - 2);
			bool shaft = x >= 7 && x <= 13 && dy <= 1;
			return head || shaft;
		}, _pal.Primary.Lightened(0.25f));

		_iconSave = MakeIcon((x, y) =>
		{
			bool outer = x >= 2 && x <= 13 && y >= 2 && y <= 13 && !(x >= 11 && y <= 4);
			bool topSlot = x >= 5 && x <= 9 && y >= 3 && y <= 6;
			bool botLabel = x >= 4 && x <= 11 && y >= 9 && y <= 12;
			return outer && !topSlot && !botLabel;
		}, _pal.Text);

		_iconLoad = MakeIcon((x, y) =>
		{
			bool tab = x >= 2 && x <= 7 && y >= 3 && y <= 5;
			bool body = x >= 2 && x <= 13 && y >= 5 && y <= 12;
			return tab || body;
		}, _pal.Secondary);

		_iconSettings = MakeIcon((x, y) =>
		{
			float dx = x - 7.5f, dy = y - 7.5f;
			float r = Mathf.Sqrt(dx * dx + dy * dy);
			bool ring = r >= 2.6f && r <= 4.7f;
			bool teeth = r <= 6.2f && (Math.Abs(dx) < 1.3f || Math.Abs(dy) < 1.3f || Math.Abs(Math.Abs(dx) - Math.Abs(dy)) < 1.2f);
			return ring || (teeth && r > 4.2f);
		}, _pal.Text);

		_iconTransfer = MakeIcon((x, y) =>
		{
			bool topArr = (y == 4 && x >= 3 && x <= 12) || (x >= 10 && x <= 12 && Math.Abs(y - 4) <= (12 - x));
			bool botArr = (y == 11 && x >= 3 && x <= 12) || (x >= 3 && x <= 5 && Math.Abs(y - 11) <= (x - 3));
			return topArr || botArr;
		}, _pal.Primary);

		_iconSoundOn = MakeIcon((x, y) =>
		{
			bool body = x >= 2 && x <= 5 && y >= 6 && y <= 9;
			bool cone = x >= 5 && x <= 8 && Math.Abs(y - 7.5f) <= (x - 3.5f);
			bool wave1 = x == 10 && Math.Abs(y - 7.5f) <= 2.5f;
			bool wave2 = x == 12 && Math.Abs(y - 7.5f) <= 4.5f;
			return body || cone || wave1 || wave2;
		}, _pal.Primary);

		_iconSoundOff = MakeIcon((x, y) =>
		{
			bool body = x >= 2 && x <= 5 && y >= 6 && y <= 9;
			bool cone = x >= 5 && x <= 8 && Math.Abs(y - 7.5f) <= (x - 3.5f);
			bool cross = x >= 10 && x <= 14 && y >= 5 && y <= 10 && (Math.Abs((x - 10) - (y - 5)) <= 0 || Math.Abs((14 - x) - (y - 5)) <= 0);
			return body || cone || cross;
		}, new Color(0.90f, 0.45f, 0.45f));
	}

	private static ImageTexture MakeIcon(Func<int, int, bool> mask, Color color)
	{
		Image img = Image.CreateEmpty(16, 16, false, Image.Format.Rgba8);
		for (int y = 0; y < 16; y++)
		{
			for (int x = 0; x < 16; x++)
			{
				if (mask(x, y)) img.SetPixel(x, y, color);
			}
		}
		return ImageTexture.CreateFromImage(img);
	}
}
