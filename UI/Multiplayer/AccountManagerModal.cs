// UI/Multiplayer/AccountManagerModal.cs
using Godot;
using System;
using System.Collections.Generic;

public partial class AccountManagerModal : ColorRect
{
	public Action OnAccountsUpdated;

	private CampaignLedger _ledger;

	private PanelContainer _window;
	private Godot.Label _serverStatusLbl;
	private SpinBox _portSpin;
	private Button _hostToggleBtn;
	private VBoxContainer _onlineList;

	private TextEdit _briefingInput;
	private CheckBox _allowResearchCheck;
	private VBoxContainer _accountsList;

	private LineEdit _newCallsignInput;
	private LineEdit _newRankInput;
	private LineEdit _newCodeInput;
	private LineEdit _newFactionInput;

	// Shared column proportions so header, add row, and account rows align flush edge-to-edge
	private const float MinRankW = 122f;
	private const float MinCallsignW = 165f;
	private const float MinCodeW = 122f;
	private const float MinFactionW = 126f;
	private const float ActionBtnW = 66f;

	public override void _Ready()
	{
		Name = "AccountManagerModal";
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		Color = new Color(0.01f, 0.015f, 0.025f, 0.74f);
		Visible = false;
		ZIndex = 40;

		BuildUI();

		NetworkManager.Instance.OnPeersChanged += RefreshOnlineSection;
		NetworkManager.Instance.OnSessionChanged += RefreshOnlineSection;
	}

	public override void _ExitTree()
	{
		if (NetworkManager.Instance != null)
		{
			NetworkManager.Instance.OnPeersChanged -= RefreshOnlineSection;
			NetworkManager.Instance.OnSessionChanged -= RefreshOnlineSection;
		}
	}

	private void BuildUI()
	{
		CenterContainer center = new CenterContainer();
		center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(center);

		_window = new PanelContainer
		{
			Name = "Window",
			CustomMinimumSize = new Vector2(1040, 560)
		};
		center.AddChild(_window);

		VBoxContainer root = new VBoxContainer();
		root.AddThemeConstantOverride("separation", 10);
		_window.AddChild(root);

		// Header
		HBoxContainer header = new HBoxContainer();
		Godot.Label title = new Godot.Label
		{
			Text = "COMMS UPLINK & COMMANDER ACCOUNTS",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		title.AddThemeFontSizeOverride("font_size", 17);
		header.AddChild(title);

		Button closeBtn = new Button { Text = "Close", CustomMinimumSize = new Vector2(72, 0) };
		closeBtn.Pressed += () => Visible = false;
		header.AddChild(closeBtn);
		root.AddChild(header);

		root.AddChild(new HSeparator());

		// Server Controls Row
		HBoxContainer serverRow = new HBoxContainer();
		serverRow.AddThemeConstantOverride("separation", 10);
		_serverStatusLbl = new Godot.Label { Text = "Server: OFFLINE", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		serverRow.AddChild(_serverStatusLbl);

		serverRow.AddChild(new Godot.Label { Text = "Port:" });
		_portSpin = new SpinBox { MinValue = 1024, MaxValue = 65535, Value = 7777, Rounded = true, CustomMinimumSize = new Vector2(95, 0) };
		serverRow.AddChild(_portSpin);

		_hostToggleBtn = new Button { Text = "Start Hosting", CustomMinimumSize = new Vector2(130, 0) };
		_hostToggleBtn.Pressed += OnToggleHosting;
		serverRow.AddChild(_hostToggleBtn);

		Button shareSaveBtn = new Button
		{
			Text = "Share Save...",
			TooltipText = "Push PersistentFleet.save to all connected Commanders"
		};
		shareSaveBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.65f));
		shareSaveBtn.Pressed += () =>
		{
			SaveDistributionModal.RequestOpenGmShare?.Invoke(
				NebulousPathHelper.FindExistingPersistentFleetPath(),
				"Comms Save Push");
		};
		serverRow.AddChild(shareSaveBtn);
		root.AddChild(serverRow);

		_allowResearchCheck = new CheckBox
		{
			Text = "Allow Commanders to spend Global RP on Tech Tree nodes"
		};
		_allowResearchCheck.Toggled += (on) =>
		{
			if (_ledger == null) return;
			_ledger.AllowPlayerResearch = on;
			OnAccountsUpdated?.Invoke();
		};
		root.AddChild(_allowResearchCheck);

		// Main Split: Left = Accounts & Briefing, Right = Connected Peers
		HSplitContainer split = new HSplitContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		root.AddChild(split);

		VBoxContainer leftCol = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsStretchRatio = 3.2f
		};
		leftCol.AddThemeConstantOverride("separation", 8);
		split.AddChild(leftCol);

		// Briefing / MOTD Editor
		leftCol.AddChild(new Godot.Label { Text = "Commander Briefing (shown on Greetings screen):" });
		_briefingInput = new TextEdit
		{
			CustomMinimumSize = new Vector2(0, 74),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			WrapMode = TextEdit.LineWrappingMode.Boundary
		};
		_briefingInput.TextChanged += () =>
		{
			if (_ledger != null) _ledger.CampaignBriefing = _briefingInput.Text;
		};
		leftCol.AddChild(_briefingInput);

		// Section Title + Column Headers
		leftCol.AddChild(new Godot.Label { Text = "Registered Commander Accounts:" });
		leftCol.AddChild(BuildColumnHeaders());

		// Add Account Row (stretches flush edge-to-edge)
		HBoxContainer addRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		addRow.AddThemeConstantOverride("separation", 6);

		_newRankInput = MakeColumnField("Commander", "Rank", MinRankW, 1.0f);
		_newCallsignInput = MakeColumnField("", "Callsign", MinCallsignW, 1.45f);
		_newCodeInput = MakeColumnField("", "Access Code", MinCodeW, 1.0f);
		_newFactionInput = MakeColumnField("Alliance", "Faction", MinFactionW, 1.15f);

		Button addBtn = new Button
		{
			Text = "+ Add",
			CustomMinimumSize = new Vector2(ActionBtnW, 0)
		};
		addBtn.Pressed += OnAddAccount;

		addRow.AddChild(_newRankInput);
		addRow.AddChild(_newCallsignInput);
		addRow.AddChild(_newCodeInput);
		addRow.AddChild(_newFactionInput);
		addRow.AddChild(addBtn);
		leftCol.AddChild(addRow);

		ScrollContainer accScroll = new ScrollContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		leftCol.AddChild(accScroll);

		_accountsList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_accountsList.AddThemeConstantOverride("separation", 6);
		accScroll.AddChild(_accountsList);

		// Right Column: Connected Commanders
		VBoxContainer rightCol = new VBoxContainer
		{
			CustomMinimumSize = new Vector2(240, 0),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsStretchRatio = 1.0f
		};
		rightCol.AddThemeConstantOverride("separation", 8);
		split.AddChild(rightCol);

		rightCol.AddChild(new Godot.Label { Text = "Connected Commanders:" });
		ScrollContainer peerScroll = new ScrollContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		rightCol.AddChild(peerScroll);

		_onlineList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_onlineList.AddThemeConstantOverride("separation", 6);
		peerScroll.AddChild(_onlineList);
	}

	private HBoxContainer BuildColumnHeaders()
	{
		HBoxContainer hdr = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		hdr.AddThemeConstantOverride("separation", 6);

		hdr.AddChild(MakeHeaderLabel("RANK", MinRankW, 1.0f));
		hdr.AddChild(MakeHeaderLabel("CALLSIGN", MinCallsignW, 1.45f));
		hdr.AddChild(MakeHeaderLabel("ACCESS CODE", MinCodeW, 1.0f));
		hdr.AddChild(MakeHeaderLabel("FACTION", MinFactionW, 1.15f));
		hdr.AddChild(new Control { CustomMinimumSize = new Vector2(ActionBtnW, 0) });
		return hdr;
	}

	private static Godot.Label MakeHeaderLabel(string text, float minW, float ratio)
	{
		Godot.Label lbl = new Godot.Label
		{
			Text = text,
			CustomMinimumSize = new Vector2(minW, 0),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsStretchRatio = ratio
		};
		lbl.AddThemeFontSizeOverride("font_size", 11);
		lbl.AddThemeColorOverride("font_color", new Color(0.60f, 0.70f, 0.80f));
		return lbl;
	}

	private static LineEdit MakeColumnField(string text, string placeholder, float minW, float ratio)
	{
		return new LineEdit
		{
			Text = text,
			PlaceholderText = placeholder,
			CustomMinimumSize = new Vector2(minW, 0),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsStretchRatio = ratio
		};
	}

	public void OpenModal(CampaignLedger ledger)
	{
		_ledger = ledger;
		_ledger.Accounts ??= new List<PlayerAccount>();
		_briefingInput.Text = _ledger.CampaignBriefing ?? "";
		_allowResearchCheck.SetPressedNoSignal(_ledger.AllowPlayerResearch);
		_portSpin.Value = NetworkManager.Instance.ActivePort;

		Vector2 vp = GetViewportRect().Size;
		_window.CustomMinimumSize = new Vector2(
			Mathf.Min(1080f, Math.Max(780f, vp.X - 60f)),
			Mathf.Min(580f, Math.Max(420f, vp.Y - 60f))
		);

		RefreshAccountsList();
		RefreshOnlineSection();
		Visible = true;
	}

	private void OnToggleHosting()
	{
		if (NetworkManager.Instance.IsHosting)
		{
			NetworkManager.Instance.StartOfflineGM();
		}
		else
		{
			NetworkManager.Instance.StartHost((int)_portSpin.Value);
		}
		RefreshOnlineSection();
	}

	private void OnAddAccount()
	{
		if (_ledger == null) return;
		string callsign = _newCallsignInput.Text.Trim();
		if (string.IsNullOrEmpty(callsign)) return;

		_ledger.Accounts.Add(new PlayerAccount
		{
			RankTitle = string.IsNullOrWhiteSpace(_newRankInput.Text) ? "Commander" : _newRankInput.Text.Trim(),
			Callsign = callsign,
			AccessCode = string.IsNullOrWhiteSpace(_newCodeInput.Text) ? "1234" : _newCodeInput.Text.Trim(),
			Faction = string.IsNullOrWhiteSpace(_newFactionInput.Text) ? "Unassigned" : _newFactionInput.Text.Trim()
		});

		_newCallsignInput.Text = "";
		_newCodeInput.Text = "";
		RefreshAccountsList();
		OnAccountsUpdated?.Invoke();
	}

	private void RefreshAccountsList()
	{
		foreach (Node child in _accountsList.GetChildren())
		{
			_accountsList.RemoveChild(child);
			child.QueueFree();
		}

		if (_ledger == null) return;

		foreach (PlayerAccount acc in _ledger.Accounts)
		{
			PlayerAccount localAcc = acc;
			HBoxContainer row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			row.AddThemeConstantOverride("separation", 6);

			LineEdit rankEdit = MakeColumnField(localAcc.RankTitle, "Rank", MinRankW, 1.0f);
			rankEdit.TextChanged += (t) => localAcc.RankTitle = t;

			LineEdit nameEdit = MakeColumnField(localAcc.Callsign, "Callsign", MinCallsignW, 1.45f);
			nameEdit.TextChanged += (t) => localAcc.Callsign = t;

			LineEdit codeEdit = MakeColumnField(localAcc.AccessCode, "Access Code", MinCodeW, 1.0f);
			codeEdit.TextChanged += (t) => localAcc.AccessCode = t;

			LineEdit facEdit = MakeColumnField(localAcc.Faction, "Faction", MinFactionW, 1.15f);
			facEdit.TextChanged += (t) => localAcc.Faction = t;

			Button delBtn = new Button { Text = "Delete", CustomMinimumSize = new Vector2(ActionBtnW, 0) };
			delBtn.AddThemeColorOverride("font_color", new Color(1f, 0.48f, 0.48f));
			delBtn.Pressed += () =>
			{
				_ledger.Accounts.Remove(localAcc);
				RefreshAccountsList();
				OnAccountsUpdated?.Invoke();
			};

			row.AddChild(rankEdit);
			row.AddChild(nameEdit);
			row.AddChild(codeEdit);
			row.AddChild(facEdit);
			row.AddChild(delBtn);
			_accountsList.AddChild(row);
		}
	}

	private void RefreshOnlineSection()
	{
		if (!IsInstanceValid(_serverStatusLbl)) return;

		bool hosting = NetworkManager.Instance.IsHosting;
		_serverStatusLbl.Text = hosting
			? $"Server: ONLINE (UDP :{NetworkManager.Instance.ActivePort} — {NetworkManager.Instance.ConnectedPlayers.Count} Connected)"
			: "Server: OFFLINE (Local GM Mode)";
		_serverStatusLbl.AddThemeColorOverride("font_color", hosting ? new Color(0.35f, 0.95f, 0.55f) : new Color(0.75f, 0.78f, 0.85f));
		_hostToggleBtn.Text = hosting ? "Stop Hosting" : "Start Hosting";
		_portSpin.Editable = !hosting;

		foreach (Node child in _onlineList.GetChildren())
		{
			_onlineList.RemoveChild(child);
			child.QueueFree();
		}

		if (NetworkManager.Instance.ConnectedPlayers.Count == 0)
		{
			Godot.Label none = new Godot.Label { Text = "No Commanders connected." };
			none.AddThemeColorOverride("font_color", new Color(0.6f, 0.65f, 0.72f));
			_onlineList.AddChild(none);
			return;
		}

		foreach (var kv in NetworkManager.Instance.ConnectedPlayers)
		{
			long peerId = kv.Key;
			PlayerAccount acc = kv.Value;

			HBoxContainer row = new HBoxContainer();
			Godot.Label lbl = new Godot.Label
			{
				Text = $"{acc.RankTitle} {acc.Callsign}",
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
				ClipText = true
			};
			Button kickBtn = new Button { Text = "Kick" };
			kickBtn.Pressed += () => NetworkManager.Instance.KickPeer(peerId);

			row.AddChild(lbl);
			row.AddChild(kickBtn);
			_onlineList.AddChild(row);
		}
	}
}
