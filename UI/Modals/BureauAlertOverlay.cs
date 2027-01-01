using Godot;
using System;

public partial class BureauAlertOverlay : Control
{
	public Action<string> OnOpenDispatchRequested;
	public Action<string> OnOpenNewsRequested;

	// 1. Centered MESSAGE TRANSMITTED confirmation window
	private CenterContainer _sentCenter;
	private PanelContainer _sentCard;
	private Godot.Label _sentHeader;
	private Godot.Label _sentStageLbl;
	private Godot.Label _sentMetaLbl;
	private ProgressBar _sentBar;
	private Tween _sentTween;

	// 2. Top-center BREAKING NEWS banner
	private PanelContainer _newsBanner;
	private Godot.Label _newsHeadlineLbl;
	private Godot.Label _newsSubLbl;
	private string _newsTargetId = "";
	private Tween _newsTween;

	// 3. Top-right sliding INCOMING DISPATCH card
	private PanelContainer _toastCard;
	private Godot.Label _toastTitleLbl;
	private Godot.Label _toastSubLbl;
	private Button _toastOpenBtn;
	private string _toastTargetId = "";
	private bool _toastIsNews = false;
	private Tween _toastTween;

	public override void _Ready()
	{
		Name = "BureauAlertOverlay";
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Ignore;
		ZIndex = 58;

		BuildSentPopup();
		BuildBreakingBanner();
		BuildIncomingToast();
	}

	private void BuildSentPopup()
	{
		_sentCenter = new CenterContainer
		{
			Visible = false,
			MouseFilter = MouseFilterEnum.Ignore
		};
		_sentCenter.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(_sentCenter);

		_sentCard = new PanelContainer
		{
			CustomMinimumSize = new Vector2(460, 165),
			MouseFilter = MouseFilterEnum.Stop
		};
		_sentCenter.AddChild(_sentCard);

		VBoxContainer box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 8);
		_sentCard.AddChild(box);

		_sentHeader = new Godot.Label
		{
			Text = "TRANSMITTING COMMUNIQUÉ...",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		_sentHeader.AddThemeFontSizeOverride("font_size", 17);
		_sentHeader.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		box.AddChild(_sentHeader);

		_sentBar = new ProgressBar
		{
			MinValue = 0,
			MaxValue = 100,
			Value = 0,
			ShowPercentage = false,
			CustomMinimumSize = new Vector2(0, 12)
		};
		box.AddChild(_sentBar);

		_sentStageLbl = new Godot.Label
		{
			Text = "ENCRYPTING PAYLOAD...",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		_sentStageLbl.AddThemeFontSizeOverride("font_size", 12);
		_sentStageLbl.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.65f));
		box.AddChild(_sentStageLbl);

		_sentMetaLbl = new Godot.Label
		{
			Text = "",
			HorizontalAlignment = HorizontalAlignment.Center,
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		_sentMetaLbl.AddThemeFontSizeOverride("font_size", 12);
		_sentMetaLbl.AddThemeColorOverride("font_color", new Color(0.76f, 0.85f, 0.94f));
		box.AddChild(_sentMetaLbl);

		Button okBtn = new Button { Text = "Acknowledge", CustomMinimumSize = new Vector2(120, 28), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
		okBtn.Pressed += () =>
		{
			_sentTween?.Kill();
			_sentCenter.Visible = false;
		};
		box.AddChild(okBtn);
	}

	private void BuildBreakingBanner()
	{
		_newsBanner = new PanelContainer
		{
			Visible = false,
			CustomMinimumSize = new Vector2(720, 74),
			MouseFilter = MouseFilterEnum.Stop
		};
		_newsBanner.AnchorLeft = 0.5f;
		_newsBanner.AnchorRight = 0.5f;
		_newsBanner.AnchorTop = 0f;
		_newsBanner.AnchorBottom = 0f;
		_newsBanner.OffsetLeft = -360f;
		_newsBanner.OffsetRight = 360f;
		_newsBanner.OffsetTop = 58f;
		_newsBanner.OffsetBottom = 134f;
		AddChild(_newsBanner);

		HBoxContainer row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 12);
		_newsBanner.AddChild(row);

		Godot.Label badge = new Godot.Label { Text = "  /// BREAKING ///  " };
		badge.AddThemeFontSizeOverride("font_size", 15);
		badge.AddThemeColorOverride("font_color", new Color(1f, 0.36f, 0.32f));
		row.AddChild(badge);

		VBoxContainer txt = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_newsHeadlineLbl = new Godot.Label { Text = "URGENT SECTOR BROADCAST", ClipText = true };
		_newsHeadlineLbl.AddThemeFontSizeOverride("font_size", 14);
		_newsHeadlineLbl.AddThemeColorOverride("font_color", new Color(1f, 0.88f, 0.40f));
		txt.AddChild(_newsHeadlineLbl);

		_newsSubLbl = new Godot.Label { Text = "", ClipText = true };
		_newsSubLbl.AddThemeFontSizeOverride("font_size", 11);
		_newsSubLbl.AddThemeColorOverride("font_color", new Color(0.82f, 0.88f, 0.94f));
		txt.AddChild(_newsSubLbl);
		row.AddChild(txt);

		Button openBtn = new Button { Text = "Open Broadcast", CustomMinimumSize = new Vector2(130, 32) };
		openBtn.AddThemeColorOverride("font_color", new Color(1f, 0.85f, 0.35f));
		openBtn.Pressed += () =>
		{
			_newsBanner.Visible = false;
			OnOpenNewsRequested?.Invoke(_newsTargetId);
		};
		row.AddChild(openBtn);

		Button closeBtn = new Button { Text = "×", CustomMinimumSize = new Vector2(30, 32) };
		closeBtn.Pressed += () => _newsBanner.Visible = false;
		row.AddChild(closeBtn);
	}

	private void BuildIncomingToast()
	{
		_toastCard = new PanelContainer
		{
			Visible = false,
			CustomMinimumSize = new Vector2(370, 96),
			MouseFilter = MouseFilterEnum.Stop
		};
		_toastCard.AnchorLeft = 1f;
		_toastCard.AnchorRight = 1f;
		_toastCard.AnchorTop = 0f;
		_toastCard.AnchorBottom = 0f;
		_toastCard.OffsetLeft = -390f;
		_toastCard.OffsetRight = -16f;
		_toastCard.OffsetTop = 142f;
		_toastCard.OffsetBottom = 242f;
		AddChild(_toastCard);

		VBoxContainer box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 6);
		_toastCard.AddChild(box);

		HBoxContainer hdr = new HBoxContainer();
		_toastTitleLbl = new Godot.Label
		{
			Text = "INCOMING DISPATCH",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			ClipText = true
		};
		_toastTitleLbl.AddThemeFontSizeOverride("font_size", 13);
		_toastTitleLbl.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		hdr.AddChild(_toastTitleLbl);

		Button closeBtn = new Button { Text = "×", CustomMinimumSize = new Vector2(26, 24) };
		closeBtn.Pressed += () => _toastCard.Visible = false;
		hdr.AddChild(closeBtn);
		box.AddChild(hdr);

		_toastSubLbl = new Godot.Label
		{
			Text = "",
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		_toastSubLbl.AddThemeFontSizeOverride("font_size", 12);
		_toastSubLbl.AddThemeColorOverride("font_color", new Color(0.84f, 0.90f, 0.96f));
		box.AddChild(_toastSubLbl);

		_toastOpenBtn = new Button { Text = "Read Document >>", CustomMinimumSize = new Vector2(0, 28) };
		_toastOpenBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.65f));
		_toastOpenBtn.Pressed += () =>
		{
			_toastCard.Visible = false;
			if (_toastIsNews) OnOpenNewsRequested?.Invoke(_toastTargetId);
			else OnOpenDispatchRequested?.Invoke(_toastTargetId);
		};
		box.AddChild(_toastOpenBtn);
	}

	public void ShowMessageSent(string serialId, string title, bool isNews = false)
	{
		_sentTween?.Kill();
		_sentCenter.Visible = true;
		_sentBar.Value = 0;
		_sentHeader.Text = isNews ? "BROADCASTING ON SUBSPACE..." : "TRANSMITTING OFFICIAL DISPATCH...";
		_sentHeader.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		_sentStageLbl.Text = "ENCRYPTING SEAL & HEADER...";
		_sentMetaLbl.Text = $"{serialId}  —  {title}";

		_sentCard.PivotOffset = _sentCard.CustomMinimumSize * 0.5f;
		_sentCard.Scale = new Vector2(0.90f, 0.90f);
		_sentCard.Modulate = new Color(1f, 1f, 1f, 0f);

		WarRoomUX.PlayDispatchSent();

		_sentTween = CreateTween();
		_sentTween.TweenProperty(_sentCard, "scale", Vector2.One, 0.22f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
		_sentTween.Parallel().TweenProperty(_sentCard, "modulate:a", 1.0f, 0.18f);
		_sentTween.Parallel().TweenProperty(_sentBar, "value", 55.0, 0.28f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		_sentTween.TweenCallback(Callable.From(() => _sentStageLbl.Text = "ROUTING VIA SUBSPACE RELAY..."));
		_sentTween.TweenProperty(_sentBar, "value", 100.0, 0.28f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		_sentTween.TweenCallback(Callable.From(() =>
		{
			_sentHeader.Text = isNews ? "✓ BROADCAST TRANSMITTED" : "✓ MESSAGE SENT";
			_sentHeader.AddThemeColorOverride("font_color", new Color(0.42f, 0.98f, 0.60f));
			_sentStageLbl.Text = $"DISPATCH LOGGED // {serialId}";
		}));
		_sentTween.TweenInterval(2.1f);
		_sentTween.TweenProperty(_sentCard, "modulate:a", 0.0f, 0.35f);
		_sentTween.TweenCallback(Callable.From(() =>
		{
			_sentCenter.Visible = false;
			_sentCard.Modulate = Colors.White;
		}));
	}

	public void ShowIncomingEvent(BureauEventPayload ev)
	{
		if (ev == null) return;

		if (ev.EventType == "BreakingNews")
		{
			_newsTween?.Kill();
			_newsTargetId = ev.TargetId;
			_newsHeadlineLbl.Text = ev.Title.ToUpper();
			_newsSubLbl.Text = $"ISSUE {ev.TargetId}  //  {ev.Sender}";
			_newsBanner.Visible = true;
			_newsBanner.Modulate = new Color(1f, 1f, 1f, 0f);
			_newsBanner.OffsetTop = 20f;
			_newsBanner.OffsetBottom = 96f;

			WarRoomUX.PlayBreakingNews();

			_newsTween = CreateTween();
			_newsTween.TweenProperty(_newsBanner, "modulate:a", 1f, 0.25f);
			_newsTween.Parallel().TweenProperty(_newsBanner, "offset_top", 58f, 0.30f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
			_newsTween.Parallel().TweenProperty(_newsBanner, "offset_bottom", 134f, 0.30f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
			_newsTween.TweenInterval(12.0f);
			_newsTween.TweenProperty(_newsBanner, "modulate:a", 0f, 0.45f);
			_newsTween.TweenCallback(Callable.From(() =>
			{
				_newsBanner.Visible = false;
				_newsBanner.Modulate = Colors.White;
			}));
			return;
		}

		_toastTween?.Kill();
		_toastTargetId = ev.TargetId;
		_toastIsNews = ev.EventType == "NewsPublished";

		if (ev.EventType == "StampApplied")
		{
			_toastTitleLbl.Text = $"DOCUMENT STAMPED [{ev.StampLabel}]";
			_toastSubLbl.Text = $"{ev.TargetId}: {ev.Title} (by {ev.Sender})";
			_toastOpenBtn.Text = "Inspect Paperwork >>";
			WarRoomUX.PlayStampSlam();
		}
		else if (_toastIsNews)
		{
			_toastTitleLbl.Text = $"NEW BROADCAST // {ev.TargetId}";
			_toastSubLbl.Text = ev.Title;
			_toastOpenBtn.Text = "Read Bulletin >>";
			WarRoomUX.PlayIncomingDispatch();
		}
		else
		{
			_toastTitleLbl.Text = $"INCOMING DISPATCH // {ev.TargetId}";
			_toastSubLbl.Text = $"From: {ev.Sender}\nSubject: {ev.Title}";
			_toastOpenBtn.Text = "Read Document >>";
			WarRoomUX.PlayIncomingDispatch();
		}

		_toastCard.Visible = true;
		_toastCard.Modulate = new Color(1f, 1f, 1f, 0f);
		_toastCard.OffsetLeft = -260f;
		_toastCard.OffsetRight = 110f;

		_toastTween = CreateTween();
		_toastTween.TweenProperty(_toastCard, "modulate:a", 1f, 0.22f);
		_toastTween.Parallel().TweenProperty(_toastCard, "offset_left", -390f, 0.28f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		_toastTween.Parallel().TweenProperty(_toastCard, "offset_right", -16f, 0.28f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		_toastTween.TweenInterval(9.0f);
		_toastTween.TweenProperty(_toastCard, "modulate:a", 0f, 0.40f);
		_toastTween.TweenCallback(Callable.From(() =>
		{
			_toastCard.Visible = false;
			_toastCard.Modulate = Colors.White;
		}));
	}
}