using Godot;
using System;
using System.Collections.Generic;
using System.IO;

public static class NebulousPathHelper
{
	private const string PathsConfig = "user://nebulous_paths.cfg";

	public static string GetNebulousBaseDir()
	{
		ConfigFile cfg = new ConfigFile();
		if (cfg.Load(PathsConfig) == Error.Ok)
		{
			string saved = ((string)cfg.GetValue("nebulous", "base_dir", "")).Trim();
			if (!string.IsNullOrEmpty(saved) && Directory.Exists(saved))
				return saved;
		}
		return TryAutoDetectNebulousDir();
	}

	public static void SetNebulousBaseDir(string dir)
	{
		if (string.IsNullOrWhiteSpace(dir)) return;
		string clean = ProjectSettings.GlobalizePath(dir).Trim();
		ConfigFile cfg = new ConfigFile();
		cfg.Load(PathsConfig);
		cfg.SetValue("nebulous", "base_dir", clean);
		cfg.Save(PathsConfig);
	}

	public static string TryAutoDetectNebulousDir()
	{
		string[] candidates =
		{
			@"C:\Program Files (x86)\Steam\steamapps\common\Nebulous",
			@"C:\Program Files\Steam\steamapps\common\Nebulous",
			@"D:\SteamLibrary\steamapps\common\Nebulous",
			@"E:\SteamLibrary\steamapps\common\Nebulous",
			@"F:\SteamLibrary\steamapps\common\Nebulous",
			@"G:\Steam\steamapps\common\Nebulous",
			@"G:\SteamLibrary\steamapps\common\Nebulous"
		};

		foreach (string path in candidates)
		{
			if (Directory.Exists(path) && (Directory.Exists(Path.Combine(path, "Saves")) || File.Exists(Path.Combine(path, "Nebulous.exe"))))
			{
				SetNebulousBaseDir(path);
				return path;
			}
		}

		return "";
	}

	public static string ResolveSkirmishDir(string baseDir)
	{
		if (string.IsNullOrWhiteSpace(baseDir)) return "";
		string trimmed = baseDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		string leaf = Path.GetFileName(trimmed);
		if (leaf.Equals("Skirmish", StringComparison.OrdinalIgnoreCase))
			return trimmed;
		if (leaf.Equals("Saves", StringComparison.OrdinalIgnoreCase))
			return Path.Combine(trimmed, "Skirmish");
		return Path.Combine(trimmed, "Saves", "Skirmish");
	}

	public static string GetPersistentFleetPath(string overrideBaseDir = null)
	{
		string baseDir = string.IsNullOrWhiteSpace(overrideBaseDir) ? GetNebulousBaseDir() : overrideBaseDir;
		string skirmishDir = ResolveSkirmishDir(baseDir);
		return string.IsNullOrWhiteSpace(skirmishDir) ? "" : Path.Combine(skirmishDir, "PersistentFleet.save");
	}

	public static string FindExistingPersistentFleetPath()
	{
		string p = GetPersistentFleetPath();
		return !string.IsNullOrWhiteSpace(p) && File.Exists(p) ? p : "";
	}

	public static string FormatBytes(long bytes)
	{
		if (bytes >= 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):0.00} MB";
		if (bytes >= 1024) return $"{bytes / 1024.0:0.0} KB";
		return $"{bytes} B";
	}
}

public partial class SaveDistributionModal : Control
{
	public static Action<string, string> RequestOpenGmShare;

	// --- GM Standalone Share Dialog ---
	private ColorRect _gmScrim;
	private LineEdit _gmFilePathInput;
	private Godot.Label _gmFileInfoLabel;
	private LineEdit _gmNoteInput;
	private Godot.Label _gmStatusLabel;
	private Button _gmSendBtn;
	private FileDialog _gmBrowseFileDialog;

	// --- GM Live Delivery Tracker (non-blocking corner card) ---
	private PanelContainer _trackerPanel;
	private Godot.Label _trackerHeaderLbl;
	private Godot.Label _trackerSubLbl;
	private VBoxContainer _trackerRowsBox;

	// --- Commander Incoming Save Offer Popup ---
	private ColorRect _clientScrim;
	private Godot.Label _clientTitleLbl;
	private Godot.Label _clientMetaLbl;
	private Godot.Label _clientDestLbl;
	private ProgressBar _clientProgressBar;
	private Godot.Label _clientStatusLbl;
	private Button _clientSetDirBtn;
	private Button _clientAcceptBtn;
	private Button _clientDeclineBtn;
	private FileDialog _clientDirDialog;

	private SaveOfferInfo _pendingClientOffer;
	private bool _autoAcceptAfterDirPick = false;
	private bool _clientBusy = false;

	public override void _Ready()
	{
		Name = "SaveDistributionModal";
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Ignore;
		ZIndex = 85;

		BuildGmShareDialog();
		BuildGmTrackerPanel();
		BuildClientOfferDialog();

		RequestOpenGmShare = OpenGmShareDialog;

		if (NetworkManager.Instance != null)
		{
			NetworkManager.Instance.OnSaveOfferReceived += HandleClientOfferReceived;
			NetworkManager.Instance.OnSaveTransferProgress += HandleClientTransferProgress;
			NetworkManager.Instance.OnSaveTransferReadyToWrite += HandleClientReadyToWrite;
			NetworkManager.Instance.OnSaveTransferFailed += HandleClientTransferFailed;
			NetworkManager.Instance.OnHostSaveDistributionUpdated += HandleHostTrackerUpdated;
			NetworkManager.Instance.OnSessionChanged += HandleSessionChanged;
		}
	}

	public override void _ExitTree()
	{
		if (RequestOpenGmShare == OpenGmShareDialog)
			RequestOpenGmShare = null;

		if (NetworkManager.Instance != null)
		{
			NetworkManager.Instance.OnSaveOfferReceived -= HandleClientOfferReceived;
			NetworkManager.Instance.OnSaveTransferProgress -= HandleClientTransferProgress;
			NetworkManager.Instance.OnSaveTransferReadyToWrite -= HandleClientReadyToWrite;
			NetworkManager.Instance.OnSaveTransferFailed -= HandleClientTransferFailed;
			NetworkManager.Instance.OnHostSaveDistributionUpdated -= HandleHostTrackerUpdated;
			NetworkManager.Instance.OnSessionChanged -= HandleSessionChanged;
		}
	}

	private void HandleSessionChanged()
	{
		if (NetworkManager.Instance == null || NetworkManager.Instance.Mode == NetworkManager.SessionMode.None)
		{
			_gmScrim.Visible = false;
			_trackerPanel.Visible = false;
			_clientScrim.Visible = false;
			_pendingClientOffer = null;
		}
	}

	// =========================================================================
	// 1. GM STANDALONE SHARE DIALOG
	// =========================================================================

	private void BuildGmShareDialog()
	{
		_gmScrim = new ColorRect
		{
			Visible = false,
			Color = new Color(0.01f, 0.015f, 0.025f, 0.78f),
			MouseFilter = MouseFilterEnum.Stop
		};
		_gmScrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(_gmScrim);

		CenterContainer center = new CenterContainer();
		center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_gmScrim.AddChild(center);

		PanelContainer win = new PanelContainer { CustomMinimumSize = new Vector2(640, 290) };
		center.AddChild(win);

		VBoxContainer root = new VBoxContainer();
		root.AddThemeConstantOverride("separation", 10);
		win.AddChild(root);

		HBoxContainer hdr = new HBoxContainer();
		Godot.Label title = new Godot.Label
		{
			Text = "DISTRIBUTE PERSISTENTFLEET.SAVE",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		title.AddThemeFontSizeOverride("font_size", 17);
		title.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		hdr.AddChild(title);

		Button closeBtn = new Button { Text = "Close", CustomMinimumSize = new Vector2(78, 0) };
		closeBtn.Pressed += () => _gmScrim.Visible = false;
		hdr.AddChild(closeBtn);
		root.AddChild(hdr);

		root.AddChild(new HSeparator());

		root.AddChild(new Godot.Label { Text = "Source Save File (installed on Commanders' PCs as PersistentFleet.save):" });

		HBoxContainer fileRow = new HBoxContainer();
		fileRow.AddThemeConstantOverride("separation", 6);
		_gmFilePathInput = new LineEdit
		{
			PlaceholderText = "Select PersistentFleet.save...",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		_gmFilePathInput.TextChanged += (_) => RefreshGmFilePreview();
		fileRow.AddChild(_gmFilePathInput);

		Button browseBtn = new Button { Text = "Browse..." };
		browseBtn.Pressed += () =>
		{
			string startDir = NebulousPathHelper.ResolveSkirmishDir(NebulousPathHelper.GetNebulousBaseDir());
			if (!string.IsNullOrWhiteSpace(startDir) && Directory.Exists(startDir))
				_gmBrowseFileDialog.CurrentDir = startDir;
			_gmBrowseFileDialog.PopupCenteredRatio(0.70f);
		};
		fileRow.AddChild(browseBtn);
		root.AddChild(fileRow);

		_gmFileInfoLabel = new Godot.Label { Text = "" };
		_gmFileInfoLabel.AddThemeFontSizeOverride("font_size", 12);
		_gmFileInfoLabel.AddThemeColorOverride("font_color", new Color(0.70f, 0.82f, 0.92f));
		root.AddChild(_gmFileInfoLabel);

		HBoxContainer noteRow = new HBoxContainer();
		noteRow.AddThemeConstantOverride("separation", 8);
		noteRow.AddChild(new Godot.Label { Text = "Dispatch Note:" });
		_gmNoteInput = new LineEdit
		{
			PlaceholderText = "e.g. Cycle 8 Battle Save (sanitized)",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		noteRow.AddChild(_gmNoteInput);
		root.AddChild(noteRow);

		_gmStatusLabel = new Godot.Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
		_gmStatusLabel.AddThemeFontSizeOverride("font_size", 12);
		root.AddChild(_gmStatusLabel);

		root.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });

		HBoxContainer actions = new HBoxContainer();
		actions.AddThemeConstantOverride("separation", 8);
		actions.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

		_gmSendBtn = new Button { Text = "Send to All Connected Commanders >>", CustomMinimumSize = new Vector2(270, 36) };
		_gmSendBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.65f));
		_gmSendBtn.Pressed += OnGmSendClicked;
		actions.AddChild(_gmSendBtn);
		root.AddChild(actions);

		_gmBrowseFileDialog = new FileDialog
		{
			Title = "Select PersistentFleet.save to Distribute",
			FileMode = FileDialog.FileModeEnum.OpenFile,
			Access = FileDialog.AccessEnum.Filesystem,
			Filters = new[] { "*.save ; PersistentFleet Save", "*.sksave ; Nebulous Skirmish Save", "*.xml ; XML Files" }
		};
		_gmBrowseFileDialog.FileSelected += (path) =>
		{
			_gmFilePathInput.Text = ProjectSettings.GlobalizePath(path);
			RefreshGmFilePreview();
		};
		AddChild(_gmBrowseFileDialog);
	}

	public void OpenGmShareDialog(string initialPath, string contextNote)
	{
		if (NetworkManager.Instance == null || !NetworkManager.Instance.IsGameMaster) return;

		string path = !string.IsNullOrWhiteSpace(initialPath) && File.Exists(initialPath)
			? initialPath
			: NebulousPathHelper.FindExistingPersistentFleetPath();

		_gmFilePathInput.Text = path;
		_gmNoteInput.Text = string.IsNullOrWhiteSpace(contextNote) ? "PersistentFleet Sync" : contextNote;
		RefreshGmFilePreview();

		if (!NetworkManager.Instance.IsHosting)
		{
			_gmStatusLabel.Text = "Server is currently offline. Start hosting in Comms before distributing files to Commanders.";
			_gmStatusLabel.AddThemeColorOverride("font_color", new Color(1f, 0.72f, 0.35f));
			_gmSendBtn.Disabled = true;
		}
		else if (NetworkManager.Instance.ConnectedPlayers.Count == 0)
		{
			_gmStatusLabel.Text = "No Commanders are connected right now.";
			_gmStatusLabel.AddThemeColorOverride("font_color", new Color(1f, 0.72f, 0.35f));
			_gmSendBtn.Disabled = true;
		}
		else
		{
			_gmStatusLabel.Text = $"Ready to offer file to {NetworkManager.Instance.ConnectedPlayers.Count} connected Commander(s).";
			_gmStatusLabel.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.65f));
			_gmSendBtn.Disabled = false;
		}

		_gmScrim.Visible = true;
	}

	public void TriggerBattleSaveDistribution(string filePath, string battleTitle)
	{
		if (NetworkManager.Instance == null || !NetworkManager.Instance.IsHosting) return;
		if (NetworkManager.Instance.ConnectedPlayers.Count == 0) return;

		string note = string.IsNullOrWhiteSpace(battleTitle) ? "Battle Start Save" : $"Battle: {battleTitle}";
		if (!NetworkManager.Instance.StartSaveDistribution(filePath, note, out string err))
		{
			NetworkManager.Instance.OnLogMessage?.Invoke($"[color=#ff6666]PersistentFleet.save push failed: {err}[/color]");
			WarRoomUX.PlayAlertFeedback();
			return;
		}

		WarRoomUX.PlayDispatchSent();
	}

	private void RefreshGmFilePreview()
	{
		string p = (_gmFilePathInput.Text ?? "").Trim();
		if (string.IsNullOrEmpty(p) || !File.Exists(p))
		{
			_gmFileInfoLabel.Text = "File not found on disk. Click 'Browse...' to pick PersistentFleet.save.";
			_gmFileInfoLabel.AddThemeColorOverride("font_color", new Color(1f, 0.55f, 0.45f));
			return;
		}

		FileInfo fi = new FileInfo(p);
		_gmFileInfoLabel.Text = $"File Ready: {fi.Name}  ({NebulousPathHelper.FormatBytes(fi.Length)})  —  Modified: {fi.LastWriteTime:yyyy-MM-dd HH:mm:ss}";
		_gmFileInfoLabel.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.65f));
	}

	private void OnGmSendClicked()
	{
		string path = (_gmFilePathInput.Text ?? "").Trim();
		string note = (_gmNoteInput.Text ?? "").Trim();

		if (!NetworkManager.Instance.StartSaveDistribution(path, note, out string err))
		{
			_gmStatusLabel.Text = err;
			_gmStatusLabel.AddThemeColorOverride("font_color", new Color(1f, 0.45f, 0.45f));
			WarRoomUX.PlayAlertFeedback();
			return;
		}

		_gmScrim.Visible = false;
		WarRoomUX.PlayDispatchSent();
	}

	// =========================================================================
	// 2. GM LIVE DELIVERY TRACKER (FLOATING BOTTOM-RIGHT CARD)
	// =========================================================================

	private void BuildGmTrackerPanel()
	{
		_trackerPanel = new PanelContainer
		{
			Visible = false,
			CustomMinimumSize = new Vector2(390, 150),
			MouseFilter = MouseFilterEnum.Stop
		};
		_trackerPanel.AnchorLeft = 1f;
		_trackerPanel.AnchorRight = 1f;
		_trackerPanel.AnchorTop = 1f;
		_trackerPanel.AnchorBottom = 1f;
		_trackerPanel.OffsetLeft = -410f;
		_trackerPanel.OffsetRight = -16f;
		_trackerPanel.OffsetTop = -260f;
		_trackerPanel.OffsetBottom = -16f;
		AddChild(_trackerPanel);

		VBoxContainer box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 6);
		_trackerPanel.AddChild(box);

		HBoxContainer hdr = new HBoxContainer();
		_trackerHeaderLbl = new Godot.Label
		{
			Text = "PERSISTENTFLEET.SAVE DELIVERY",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		_trackerHeaderLbl.AddThemeFontSizeOverride("font_size", 13);
		_trackerHeaderLbl.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		hdr.AddChild(_trackerHeaderLbl);

		Button resendAllBtn = new Button { Text = "Resend All", CustomMinimumSize = new Vector2(82, 24) };
		resendAllBtn.Pressed += () => NetworkManager.Instance?.ResendSaveOfferToAll();
		hdr.AddChild(resendAllBtn);

		Button closeBtn = new Button { Text = "×", CustomMinimumSize = new Vector2(26, 24) };
		closeBtn.Pressed += () => _trackerPanel.Visible = false;
		hdr.AddChild(closeBtn);
		box.AddChild(hdr);

		_trackerSubLbl = new Godot.Label { Text = "", ClipText = true };
		_trackerSubLbl.AddThemeFontSizeOverride("font_size", 11);
		_trackerSubLbl.AddThemeColorOverride("font_color", new Color(0.68f, 0.78f, 0.88f));
		box.AddChild(_trackerSubLbl);

		ScrollContainer scroll = new ScrollContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		box.AddChild(scroll);

		_trackerRowsBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_trackerRowsBox.AddThemeConstantOverride("separation", 4);
		scroll.AddChild(_trackerRowsBox);
	}

	private void HandleHostTrackerUpdated(SaveOfferInfo offer, List<PeerTransferStatus> statuses)
	{
		if (offer == null) return;
		_trackerPanel.Visible = true;
		_trackerSubLbl.Text = $"{offer.FileName} ({NebulousPathHelper.FormatBytes(offer.RawBytes)} → {NebulousPathHelper.FormatBytes(offer.CompressedBytes)} gz)  |  SHA: {offer.Sha256Short}";

		foreach (Node c in _trackerRowsBox.GetChildren()) c.QueueFree();

		if (statuses == null || statuses.Count == 0)
		{
			_trackerRowsBox.AddChild(new Godot.Label { Text = "No connected Commanders." });
			return;
		}

		foreach (PeerTransferStatus st in statuses)
		{
			long pid = st.PeerId;
			HBoxContainer row = new HBoxContainer();
			row.AddThemeConstantOverride("separation", 6);

			Godot.Label nameLbl = new Godot.Label
			{
				Text = st.DisplayName,
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
				ClipText = true
			};
			nameLbl.AddThemeFontSizeOverride("font_size", 12);
			row.AddChild(nameLbl);

			string badgeTxt = st.State switch
			{
				"Installed" => "✓ Installed",
				"Transferring" => $"Sending {st.Percent}%",
				"Declined" => "✗ Declined",
				"Failed" => "✗ Failed",
				"Disconnected" => "Offline",
				_ => "Waiting..."
			};
			Color badgeCol = st.State switch
			{
				"Installed" => new Color(0.45f, 1f, 0.62f),
				"Transferring" => WarRoomUX.PrimaryColor,
				"Declined" or "Failed" => new Color(1f, 0.45f, 0.45f),
				_ => new Color(1f, 0.82f, 0.36f)
			};

			Godot.Label stLbl = new Godot.Label { Text = badgeTxt, TooltipText = st.Detail ?? "" };
			stLbl.AddThemeFontSizeOverride("font_size", 12);
			stLbl.AddThemeColorOverride("font_color", badgeCol);
			row.AddChild(stLbl);

			if (st.State != "Transferring" && st.State != "Disconnected")
			{
				Button resendBtn = new Button { Text = "Resend", CustomMinimumSize = new Vector2(60, 22) };
				resendBtn.Pressed += () => NetworkManager.Instance?.ResendSaveOfferToPeer(pid);
				row.AddChild(resendBtn);
			}

			_trackerRowsBox.AddChild(row);
		}
	}

	// =========================================================================
	// 3. COMMANDER INCOMING SAVE OFFER POPUP
	// =========================================================================

	private void BuildClientOfferDialog()
	{
		_clientScrim = new ColorRect
		{
			Visible = false,
			Color = new Color(0.01f, 0.015f, 0.025f, 0.82f),
			MouseFilter = MouseFilterEnum.Stop
		};
		_clientScrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(_clientScrim);

		CenterContainer center = new CenterContainer();
		center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_clientScrim.AddChild(center);

		PanelContainer win = new PanelContainer { CustomMinimumSize = new Vector2(580, 295) };
		center.AddChild(win);

		VBoxContainer root = new VBoxContainer();
		root.AddThemeConstantOverride("separation", 10);
		win.AddChild(root);

		_clientTitleLbl = new Godot.Label
		{
			Text = "INCOMING PERSISTENTFLEET.SAVE",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		_clientTitleLbl.AddThemeFontSizeOverride("font_size", 18);
		_clientTitleLbl.AddThemeColorOverride("font_color", new Color(1f, 0.84f, 0.34f));
		root.AddChild(_clientTitleLbl);

		root.AddChild(new HSeparator());

		_clientMetaLbl = new Godot.Label
		{
			Text = "",
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		_clientMetaLbl.AddThemeFontSizeOverride("font_size", 13);
		root.AddChild(_clientMetaLbl);

		HBoxContainer destRow = new HBoxContainer();
		destRow.AddThemeConstantOverride("separation", 8);
		_clientDestLbl = new Godot.Label
		{
			Text = "",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		_clientDestLbl.AddThemeFontSizeOverride("font_size", 12);
		destRow.AddChild(_clientDestLbl);

		_clientSetDirBtn = new Button { Text = "Set Nebulous Folder..." };
		_clientSetDirBtn.Pressed += () =>
		{
			_autoAcceptAfterDirPick = false;
			_clientDirDialog.PopupCenteredRatio(0.65f);
		};
		destRow.AddChild(_clientSetDirBtn);
		root.AddChild(destRow);

		_clientProgressBar = new ProgressBar
		{
			MinValue = 0,
			MaxValue = 100,
			Value = 0,
			Visible = false,
			CustomMinimumSize = new Vector2(0, 18)
		};
		root.AddChild(_clientProgressBar);

		_clientStatusLbl = new Godot.Label
		{
			Text = "",
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		_clientStatusLbl.AddThemeFontSizeOverride("font_size", 12);
		root.AddChild(_clientStatusLbl);

		root.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });

		HBoxContainer btnRow = new HBoxContainer();
		btnRow.AddThemeConstantOverride("separation", 10);

		_clientDeclineBtn = new Button { Text = "Decline", CustomMinimumSize = new Vector2(130, 36) };
		_clientDeclineBtn.AddThemeColorOverride("font_color", new Color(1f, 0.50f, 0.50f));
		_clientDeclineBtn.Pressed += OnClientDecline;
		btnRow.AddChild(_clientDeclineBtn);

		btnRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

		_clientAcceptBtn = new Button { Text = "Accept & Install Save", CustomMinimumSize = new Vector2(210, 36) };
		_clientAcceptBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.65f));
		_clientAcceptBtn.Pressed += OnClientAccept;
		btnRow.AddChild(_clientAcceptBtn);
		root.AddChild(btnRow);

		_clientDirDialog = new FileDialog
		{
			Title = "Select Your Nebulous Game Folder (contains 'Saves')",
			FileMode = FileDialog.FileModeEnum.OpenDir,
			Access = FileDialog.AccessEnum.Filesystem
		};
		_clientDirDialog.DirSelected += (dir) =>
		{
			NebulousPathHelper.SetNebulousBaseDir(dir);
			RefreshClientDestLabel();
			if (_autoAcceptAfterDirPick && _pendingClientOffer != null && !_clientBusy)
			{
				_autoAcceptAfterDirPick = false;
				BeginClientDownload();
			}
		};
		AddChild(_clientDirDialog);
	}

	private void HandleClientOfferReceived(SaveOfferInfo offer)
	{
		if (offer == null) return;
		_pendingClientOffer = offer;
		_clientBusy = false;
		_autoAcceptAfterDirPick = false;

		string noteLine = string.IsNullOrWhiteSpace(offer.ContextNote) ? "" : $"\nContext: {offer.ContextNote}";
		_clientMetaLbl.Text =
			$"High Command ({offer.SenderName}) is pushing '{offer.FileName}' for the upcoming battle.{noteLine}\n" +
			$"Size: {NebulousPathHelper.FormatBytes(offer.RawBytes)} ({NebulousPathHelper.FormatBytes(offer.CompressedBytes)} compressed)   |   Checksum: {offer.Sha256Short}";

		RefreshClientDestLabel();
		_clientProgressBar.Visible = false;
		_clientProgressBar.Value = 0;
		_clientStatusLbl.Text = "Any existing PersistentFleet.save will be backed up to PersistentFleet.save.bak.";
		_clientStatusLbl.AddThemeColorOverride("font_color", new Color(0.72f, 0.82f, 0.92f));

		_clientAcceptBtn.Disabled = false;
		_clientAcceptBtn.Text = "Accept & Install Save";
		_clientDeclineBtn.Disabled = false;
		_clientDeclineBtn.Text = "Decline";
		_clientSetDirBtn.Disabled = false;

		_clientScrim.Visible = true;
		WarRoomUX.PlayIncomingDispatch();
	}

	private void RefreshClientDestLabel()
	{
		string dest = NebulousPathHelper.GetPersistentFleetPath();
		if (string.IsNullOrWhiteSpace(dest))
		{
			_clientDestLbl.Text = "Install Target: (Nebulous folder not set yet — click 'Accept & Install' to choose it)";
			_clientDestLbl.AddThemeColorOverride("font_color", new Color(1f, 0.75f, 0.35f));
		}
		else
		{
			_clientDestLbl.Text = $"Install Target: {dest}";
			_clientDestLbl.AddThemeColorOverride("font_color", new Color(0.55f, 0.92f, 1f));
		}
	}

	private void OnClientAccept()
	{
		if (_pendingClientOffer == null || _clientBusy) return;

		string dest = NebulousPathHelper.GetPersistentFleetPath();
		if (string.IsNullOrWhiteSpace(dest))
		{
			_autoAcceptAfterDirPick = true;
			_clientDirDialog.PopupCenteredRatio(0.65f);
			return;
		}

		BeginClientDownload();
	}

	private void BeginClientDownload()
	{
		if (_pendingClientOffer == null) return;
		_clientBusy = true;
		_clientAcceptBtn.Disabled = true;
		_clientDeclineBtn.Disabled = true;
		_clientSetDirBtn.Disabled = true;
		_clientProgressBar.Visible = true;
		_clientProgressBar.Value = 0;
		_clientStatusLbl.Text = "Requesting compressed transfer from High Command...";
		_clientStatusLbl.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);

		NetworkManager.Instance?.AcceptSaveOffer(_pendingClientOffer.TransferId);
	}

	private void OnClientDecline()
	{
		if (_pendingClientOffer != null && !_clientBusy)
			NetworkManager.Instance?.DeclineSaveOffer(_pendingClientOffer.TransferId);

		_pendingClientOffer = null;
		_clientBusy = false;
		_clientScrim.Visible = false;
		WarRoomUX.PlayCancelFeedback();
	}

	private void HandleClientTransferProgress(string transferId, int receivedChunks, int totalChunks)
	{
		if (_pendingClientOffer == null || _pendingClientOffer.TransferId != transferId) return;
		double pct = totalChunks > 0 ? (100.0 * receivedChunks / totalChunks) : 100.0;
		_clientProgressBar.Value = pct;
		_clientStatusLbl.Text = $"Receiving chunks ({receivedChunks}/{totalChunks}) — {pct:0}%";
	}

	private void HandleClientReadyToWrite(SaveOfferInfo offer, byte[] rawBytes)
	{
		if (offer == null || rawBytes == null) return;
		try
		{
			string destPath = NebulousPathHelper.GetPersistentFleetPath();
			if (string.IsNullOrWhiteSpace(destPath))
				throw new InvalidOperationException("Nebulous folder is not configured.");

			string dir = Path.GetDirectoryName(destPath);
			if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

			if (File.Exists(destPath))
				File.Copy(destPath, destPath + ".bak", overwrite: true);

			File.WriteAllBytes(destPath, rawBytes);

			_clientBusy = false;
			_clientProgressBar.Value = 100;
			_clientStatusLbl.Text = $"✓ Installed {offer.FileName} ({NebulousPathHelper.FormatBytes(rawBytes.Length)}) to:\n{destPath}";
			_clientStatusLbl.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.65f));
			_clientDeclineBtn.Disabled = false;
			_clientDeclineBtn.Text = "Close";
			_clientAcceptBtn.Text = "Installed ✓";
			_clientAcceptBtn.Disabled = true;

			NetworkManager.Instance?.ReportSaveInstallResult(offer.TransferId, true, "Installed cleanly");
			WarRoomUX.PlayConfirmFeedback();
		}
		catch (Exception ex)
		{
			HandleClientTransferFailed(offer.TransferId, $"Disk write error: {ex.Message}");
			NetworkManager.Instance?.ReportSaveInstallResult(offer.TransferId, false, ex.Message);
		}
	}

	private void HandleClientTransferFailed(string transferId, string reason)
	{
		if (_pendingClientOffer == null || _pendingClientOffer.TransferId != transferId) return;
		_clientBusy = false;
		_clientStatusLbl.Text = $"Transfer failed: {reason}";
		_clientStatusLbl.AddThemeColorOverride("font_color", new Color(1f, 0.45f, 0.45f));
		_clientAcceptBtn.Disabled = false;
		_clientDeclineBtn.Disabled = false;
		_clientSetDirBtn.Disabled = false;
		WarRoomUX.PlayAlertFeedback();
	}
}