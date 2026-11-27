using Godot;
using System;
using System.Collections.Generic;

public partial class TradeReviewModal : ColorRect
{
	private VBoxContainer _offersContainer;
	private Godot.Label _errorLabel;

	public override void _Ready()
	{
		Name = "TradeReviewModal";
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		Color = new Color(0.01f, 0.015f, 0.025f, 0.74f);
		Visible = false;
		ZIndex = 45;

		BuildUI();

		if (NetworkManager.Instance != null)
		{
			NetworkManager.Instance.OnPendingTradesChanged += RefreshOffers;
		}
	}

	public override void _ExitTree()
	{
		if (NetworkManager.Instance != null)
		{
			NetworkManager.Instance.OnPendingTradesChanged -= RefreshOffers;
		}
	}

	private void BuildUI()
	{
		CenterContainer center = new CenterContainer();
		center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(center);

		PanelContainer win = new PanelContainer
		{
			Name = "Window",
			CustomMinimumSize = new Vector2(760, 440)
		};
		center.AddChild(win);

		VBoxContainer root = new VBoxContainer();
		root.AddThemeConstantOverride("separation", 10);
		win.AddChild(root);

		HBoxContainer header = new HBoxContainer();
		Godot.Label title = new Godot.Label
		{
			Text = "INCOMING TRADE REQUESTS // HIGH COMMAND REVIEW",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		title.AddThemeFontSizeOverride("font_size", 16);
		header.AddChild(title);

		Button closeBtn = new Button { Text = "Close", CustomMinimumSize = new Vector2(72, 0) };
		closeBtn.Pressed += () => Visible = false;
		header.AddChild(closeBtn);
		root.AddChild(header);

		root.AddChild(new HSeparator());

		_errorLabel = new Godot.Label
		{
			Text = "",
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		_errorLabel.AddThemeColorOverride("font_color", new Color(1f, 0.45f, 0.45f));
		root.AddChild(_errorLabel);

		ScrollContainer scroll = new ScrollContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		root.AddChild(scroll);

		_offersContainer = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_offersContainer.AddThemeConstantOverride("separation", 10);
		scroll.AddChild(_offersContainer);
	}

	public void OpenInbox()
	{
		_errorLabel.Text = "";
		RefreshOffers();
		Visible = true;
	}

	public void RefreshOffers()
	{
		if (_offersContainer == null || !IsInstanceValid(_offersContainer)) return;

		foreach (Node child in _offersContainer.GetChildren())
		{
			_offersContainer.RemoveChild(child);
			child.QueueFree();
		}

		List<TradeOffer> offers = NetworkManager.Instance?.PendingTrades;
		if (offers == null || offers.Count == 0)
		{
			Godot.Label empty = new Godot.Label
			{
				Text = "No pending trade requests from Commanders.",
				HorizontalAlignment = HorizontalAlignment.Center
			};
			empty.AddThemeColorOverride("font_color", new Color(0.62f, 0.70f, 0.78f));
			_offersContainer.AddChild(empty);
			return;
		}

		foreach (TradeOffer offer in offers)
		{
			TradeOffer localOffer = offer;

			PanelContainer card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			VBoxContainer box = new VBoxContainer();
			box.AddThemeConstantOverride("separation", 6);
			card.AddChild(box);

			Godot.Label fromLbl = new Godot.Label
			{
				Text = $"{localOffer.RequesterRank} {localOffer.RequesterCallsign} [{localOffer.RequesterFaction}]  —  Hub: {(string.IsNullOrEmpty(localOffer.TargetEntityName) ? "Credits Only" : localOffer.TargetEntityName)}"
			};
			fromLbl.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
			box.AddChild(fromLbl);

			string giveText = localOffer.FormatSide(localOffer.OfferCredits, localOffer.OfferMin, localOffer.OfferGas, localOffer.OfferComp, localOffer.OfferFuel);
			string getText = localOffer.FormatSide(localOffer.ReqCredits, localOffer.ReqMin, localOffer.ReqGas, localOffer.ReqComp, localOffer.ReqFuel);

			RichTextLabel details = new RichTextLabel
			{
				BbcodeEnabled = true,
				FitContent = true,
				ScrollActive = false
			};
			details.Text =
				$"[b]Player Gives:[/b] [color=#ffbb55]{giveText}[/color]\n" +
				$"[b]Player Requests:[/b] [color=#55ee88]{getText}[/color]" +
				(string.IsNullOrWhiteSpace(localOffer.Notes) ? "" : $"\n[b]Notes:[/b] [color=#b0c4d8]{localOffer.Notes}[/color]");
			box.AddChild(details);

			HBoxContainer btnRow = new HBoxContainer();
			btnRow.AddThemeConstantOverride("separation", 8);
			btnRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

			Button declineBtn = new Button { Text = "Decline", CustomMinimumSize = new Vector2(105, 0) };
			declineBtn.AddThemeColorOverride("font_color", new Color(1f, 0.5f, 0.5f));
			declineBtn.Pressed += () =>
			{
				_errorLabel.Text = "";
				NetworkManager.Instance.RespondToTrade(localOffer.Id, accept: false, out _);
				if (NetworkManager.Instance.PendingTrades.Count == 0) Visible = false;
			};

			Button acceptBtn = new Button { Text = "Accept & Execute", CustomMinimumSize = new Vector2(145, 0) };
			acceptBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.6f));
			acceptBtn.Pressed += () =>
			{
				_errorLabel.Text = "";
				if (!NetworkManager.Instance.RespondToTrade(localOffer.Id, accept: true, out string err))
				{
					_errorLabel.Text = $"Cannot execute trade: {err}";
				}
				else if (NetworkManager.Instance.PendingTrades.Count == 0)
				{
					Visible = false;
				}
			};

			btnRow.AddChild(declineBtn);
			btnRow.AddChild(acceptBtn);
			box.AddChild(btnRow);

			_offersContainer.AddChild(card);
		}
	}
}
