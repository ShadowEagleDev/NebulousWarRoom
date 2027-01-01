using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

public partial class BureauModal : ColorRect
{
	public Action OnUnreadChanged;

	private static readonly JsonSerializerOptions PrettyJson = new JsonSerializerOptions
	{
		WriteIndented = true,
		PropertyNameCaseInsensitive = true
	};

	private CampaignLedger _ledger;
	private bool _isGm = true;
	private PlayerAccount _localAccount;
	private SystemFont _monoFont;

	// Local unread tracking (seeded on initial campaign open)
	private readonly HashSet<string> _readIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
	private bool _readStateSeeded = false;

	private TabContainer _mainTabs;
	private Godot.Label _headerTitle;
	private Godot.Label _statusLabel;

	// --- TAB 1: DISPATCHES ---
	private LineEdit _dispSearchEdit;
	private VBoxContainer _dispListBox;
	private VBoxContainer _dispViewPanel;
	private PanelContainer _paperworkCard;
	private RichTextLabel _paperworkText;
	private HFlowContainer _stampsTray;
	private OptionButton _stampPicker;
	private readonly List<StampDef> _stampPickerDefs = new List<StampDef>();
	private Button _slamStampBtn;
	private Button _replyBtn;
	private Button _deleteDispBtn;
	private string _selectedDispatchId = "";
	private string _animateStampDocId = "";

	// Dispatch Composer
	private ScrollContainer _dispComposerScroll;
	private OptionButton _templateSel;
	private OptionButton _sealSel;
	private readonly List<AsciiSealDef> _sealPickerDefs = new List<AsciiSealDef>();
	private Godot.Label _sealPreviewLbl;
	private OptionButton _classifSel;
	private OptionButton _audienceSel;
	private readonly List<string> _audienceValues = new List<string>();
	private LineEdit _compTitleEdit, _compSenderEdit, _compOrgEdit, _compRecipEdit;
	private TextEdit _compBodyEdit;
	private string _replyParentId = "";

	// --- TAB 2: GALACTIC NEWS ---
	private VBoxContainer _newsListBox;
	private Button _newNewsBtn;
	private VBoxContainer _newsViewPanel;
	private RichTextLabel _newsReaderText;
	private Button _deleteNewsBtn;
	private string _selectedNewsId = "";

	// News Composer (GM)
	private ScrollContainer _newsComposerScroll;
	private LineEdit _newsBannerEdit, _newsAccessEdit;
	private OptionButton _newsAudienceSel;
	private readonly List<string> _newsAudienceValues = new List<string>();
	private CheckBox _newsBreakingChk;
	private VBoxContainer _newsSegmentsBox;
	private readonly List<NewsSegmentDraft> _newsDrafts = new List<NewsSegmentDraft>();

	private class NewsSegmentDraft
	{
		public Control Root;
		public OptionButton OutletSel;
		public LineEdit HeadlineEdit;
		public TextEdit BodyEdit;
	}

	// --- TAB 3: REGISTRY (SEALS / STAMPS / OUTLETS) ---
	private BureaucracyRegistryPack _workingPack = new BureaucracyRegistryPack();
	private OptionButton _regSealSel, _regStampSel, _regOutletSel;
	private LineEdit _regSealName, _regSealFac;
	private CheckBox _regSealGm;
	private TextEdit _regSealArt;
	private Godot.Label _regSealPreview;

	private LineEdit _regStampLabel, _regStampSub, _regStampColor, _regStampFac;
	private CheckBox _regStampGm;
	private PanelContainer _regStampPreviewCard;
	private Godot.Label _regStampPreviewLbl;

	private LineEdit _regOutletName, _regOutletTag, _regOutletColor;
	private Godot.Label _regOutletPreview;
	private Button _regSaveBtn, _regImportBtn;
	private FileDialog _exportPackDialog, _importPackDialog;

	public override void _Ready()
	{
		Name = "BureauModal";
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		Color = new Color(0.01f, 0.015f, 0.025f, 0.82f);
		MouseFilter = MouseFilterEnum.Stop;
		Visible = false;
		ZIndex = 52;

		_monoFont = new SystemFont
		{
			FontNames = new[] { "Consolas", "Cascadia Mono", "DejaVu Sans Mono", "Courier New", "Monospace" }
		};

		BuildUI();
		SetupDialogs();
	}

	private void SetupDialogs()
	{
		_exportPackDialog = new FileDialog
		{
			Title = "Export Bureaucracy Pack (.json)",
			FileMode = FileDialog.FileModeEnum.SaveFile,
			Access = FileDialog.AccessEnum.Filesystem,
			Filters = new[] { "*.json ; Bureaucracy Pack JSON" }
		};
		_exportPackDialog.FileSelected += (path) =>
		{
			try
			{
				CommitCurrentRegistryEdits();
				File.WriteAllText(ProjectSettings.GlobalizePath(path), JsonSerializer.Serialize(_workingPack, PrettyJson));
				SetStatus($"Exported Bureaucracy Pack to {Path.GetFileName(path)}.", new Color(0.45f, 1f, 0.62f));
				WarRoomUX.PlayConfirmFeedback();
			}
			catch (Exception ex) { SetStatus($"Export failed: {ex.Message}", new Color(1f, 0.45f, 0.45f)); }
		};
		AddChild(_exportPackDialog);

		_importPackDialog = new FileDialog
		{
			Title = "Import Bureaucracy Pack (.json)",
			FileMode = FileDialog.FileModeEnum.OpenFile,
			Access = FileDialog.AccessEnum.Filesystem,
			Filters = new[] { "*.json ; Bureaucracy Pack JSON" }
		};
		_importPackDialog.FileSelected += (path) =>
		{
			try
			{
				BureaucracyRegistryPack pack = JsonSerializer.Deserialize<BureaucracyRegistryPack>(
					File.ReadAllText(ProjectSettings.GlobalizePath(path)), PrettyJson);
				if (pack != null)
				{
					_workingPack = pack;
					_workingPack.Seals ??= new List<AsciiSealDef>();
					_workingPack.Stamps ??= new List<StampDef>();
					_workingPack.NewsOutlets ??= new List<NewsOutletDef>();
					RefreshRegistryTabUI();
					SetStatus($"Loaded pack '{Path.GetFileName(path)}' — click Save & Sync Registry to apply.", WarRoomUX.PrimaryColor);
					WarRoomUX.PlayNotifyFeedback();
				}
			}
			catch (Exception ex) { SetStatus($"Import failed: {ex.Message}", new Color(1f, 0.45f, 0.45f)); }
		};
		AddChild(_importPackDialog);
	}

	private void BuildUI()
	{
		CenterContainer center = new CenterContainer();
		center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(center);

		PanelContainer win = new PanelContainer { CustomMinimumSize = new Vector2(1140, 690) };
		center.AddChild(win);

		VBoxContainer root = new VBoxContainer();
		root.AddThemeConstantOverride("separation", 8);
		win.AddChild(root);

		HBoxContainer hdr = new HBoxContainer();
		_headerTitle = new Godot.Label
		{
			Text = "COMMAND BUREAUCRACY // DISPATCHES & GALACTIC NEWS",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		_headerTitle.AddThemeFontSizeOverride("font_size", 18);
		_headerTitle.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		hdr.AddChild(_headerTitle);

		Button closeBtn = new Button { Text = "Close", CustomMinimumSize = new Vector2(95, 32) };
		closeBtn.Pressed += () => Visible = false;
		hdr.AddChild(closeBtn);
		root.AddChild(hdr);

		_mainTabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		root.AddChild(_mainTabs);

		BuildDispatchesTab();
		BuildNewsTab();
		BuildRegistryTab();

		_statusLabel = new Godot.Label { Text = "" };
		_statusLabel.AddThemeFontSizeOverride("font_size", 12);
		root.AddChild(_statusLabel);
	}

	// =========================================================================
	// TAB 1: OFFICIAL DISPATCHES & DIPLOMATIC CABLES
	// =========================================================================

	private void BuildDispatchesTab()
	{
		HSplitContainer tab = new HSplitContainer { Name = "Official Dispatches" };
		_mainTabs.AddChild(tab);

		// LEFT: Inbox
		VBoxContainer left = new VBoxContainer { CustomMinimumSize = new Vector2(310, 0), SizeFlagsVertical = SizeFlags.ExpandFill };
		left.AddThemeConstantOverride("separation", 6);
		tab.AddChild(left);

		HBoxContainer topRow = new HBoxContainer();
		topRow.AddThemeConstantOverride("separation", 6);
		_dispSearchEdit = new LineEdit { PlaceholderText = "Filter dispatches...", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_dispSearchEdit.TextChanged += (_) => RedrawDispatchList();
		topRow.AddChild(_dispSearchEdit);

		Button newDispBtn = new Button { Text = "+ Compose" };
		newDispBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.62f));
		newDispBtn.Pressed += () => OpenDispatchComposer(replyTo: null);
		topRow.AddChild(newDispBtn);
		left.AddChild(topRow);

		ScrollContainer listScroll = new ScrollContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		left.AddChild(listScroll);

		_dispListBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_dispListBox.AddThemeConstantOverride("separation", 4);
		listScroll.AddChild(_dispListBox);

		// RIGHT: Viewer OR Composer
		VBoxContainer right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
		right.AddThemeConstantOverride("separation", 6);
		tab.AddChild(right);

		// A. Document Viewer
		_dispViewPanel = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
		_dispViewPanel.AddThemeConstantOverride("separation", 8);
		right.AddChild(_dispViewPanel);

		_paperworkCard = new PanelContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill
		};
		_dispViewPanel.AddChild(_paperworkCard);

		VBoxContainer paperInner = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
		paperInner.AddThemeConstantOverride("separation", 8);
		_paperworkCard.AddChild(paperInner);

		_paperworkText = new RichTextLabel
		{
			BbcodeEnabled = true,
			SelectionEnabled = true,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill
		};
		_paperworkText.AddThemeFontOverride("normal_font", _monoFont);
		_paperworkText.AddThemeFontOverride("bold_font", _monoFont);
		_paperworkText.AddThemeFontSizeOverride("normal_font_size", 13);
		_paperworkText.AddThemeFontSizeOverride("bold_font_size", 13);
		paperInner.AddChild(_paperworkText);

		_stampsTray = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_stampsTray.AddThemeConstantOverride("h_separation", 16);
		_stampsTray.AddThemeConstantOverride("v_separation", 10);
		paperInner.AddChild(_stampsTray);

		// Viewer Action Bar
		HBoxContainer actionBar = new HBoxContainer();
		actionBar.AddThemeConstantOverride("separation", 6);

		actionBar.AddChild(new Godot.Label { Text = "Stamp:" });
		_stampPicker = new OptionButton { CustomMinimumSize = new Vector2(180, 0) };
		actionBar.AddChild(_stampPicker);

		_slamStampBtn = new Button { Text = "Slam Stamp" };
		_slamStampBtn.AddThemeColorOverride("font_color", new Color(1f, 0.80f, 0.32f));
		_slamStampBtn.Pressed += OnSlamStampPressed;
		actionBar.AddChild(_slamStampBtn);

		_replyBtn = new Button { Text = "Reply (RE:)" };
		_replyBtn.Pressed += () =>
		{
			OfficialDispatch doc = GetSelectedDispatch();
			if (doc != null) OpenDispatchComposer(doc);
		};
		actionBar.AddChild(_replyBtn);

		Button copyDiscordBtn = new Button { Text = "Copy for Discord" };
		copyDiscordBtn.Pressed += OnCopyDispatchForDiscord;
		actionBar.AddChild(copyDiscordBtn);

		actionBar.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

		_deleteDispBtn = new Button { Text = "Delete" };
		_deleteDispBtn.AddThemeColorOverride("font_color", new Color(1f, 0.45f, 0.45f));
		_deleteDispBtn.Pressed += () =>
		{
			if (!string.IsNullOrEmpty(_selectedDispatchId))
				SendBureauAction(new BureauActionRequest { ActionType = "DeleteDispatch", TargetId = _selectedDispatchId });
		};
		actionBar.AddChild(_deleteDispBtn);
		_dispViewPanel.AddChild(actionBar);

		// B. Dispatch Composer
		_dispComposerScroll = new ScrollContainer
		{
			Visible = false,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		right.AddChild(_dispComposerScroll);

		VBoxContainer compBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		compBox.AddThemeConstantOverride("separation", 8);
		_dispComposerScroll.AddChild(compBox);

		HBoxContainer compHdr = new HBoxContainer();
		Godot.Label chLbl = new Godot.Label { Text = "COMPOSE OFFICIAL DISPATCH", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		chLbl.AddThemeFontSizeOverride("font_size", 15);
		chLbl.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.62f));
		compHdr.AddChild(chLbl);

		Button cancelCompBtn = new Button { Text = "Cancel" };
		cancelCompBtn.Pressed += () => { _dispComposerScroll.Visible = false; _dispViewPanel.Visible = true; };
		compHdr.AddChild(cancelCompBtn);
		compBox.AddChild(compHdr);

		HBoxContainer tplRow = new HBoxContainer();
		tplRow.AddThemeConstantOverride("separation", 8);
		tplRow.AddChild(new Godot.Label { Text = "Template:" });
		_templateSel = new OptionButton { CustomMinimumSize = new Vector2(210, 0) };
		_templateSel.AddItem("Blank Memorandum");
		_templateSel.AddItem("After-Action Battle Report");
		_templateSel.AddItem("Diplomatic Proposal / Treaty");
		_templateSel.AddItem("Operational Directive");
		Button applyTplBtn = new Button { Text = "Load Template" };
		applyTplBtn.Pressed += ApplySelectedTemplate;
		tplRow.AddChild(_templateSel);
		tplRow.AddChild(applyTplBtn);

		tplRow.AddChild(new Godot.Label { Text = "Seal:" });
		_sealSel = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_sealSel.ItemSelected += (_) => UpdateComposerSealPreview();
		tplRow.AddChild(_sealSel);
		compBox.AddChild(tplRow);

		_sealPreviewLbl = new Godot.Label { Text = "" };
		_sealPreviewLbl.AddThemeFontOverride("font", _monoFont);
		_sealPreviewLbl.AddThemeFontSizeOverride("font_size", 10);
		_sealPreviewLbl.AddThemeColorOverride("font_color", new Color(0.75f, 0.86f, 0.96f));
		compBox.AddChild(_sealPreviewLbl);

		GridContainer metaGrid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		metaGrid.AddThemeConstantOverride("h_separation", 8);
		metaGrid.AddThemeConstantOverride("v_separation", 6);
		compBox.AddChild(metaGrid);

		metaGrid.AddChild(new Godot.Label { Text = "Subject / Document Title:" });
		_compTitleEdit = new LineEdit { PlaceholderText = "e.g. ENGAGEMENT REPORT / CEASEFIRE PROPOSAL", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		metaGrid.AddChild(_compTitleEdit);

		metaGrid.AddChild(new Godot.Label { Text = "Sender (Rank & Name):" });
		_compSenderEdit = new LineEdit { PlaceholderText = "e.g. Captain Jane Doe, Commanding Officer", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		metaGrid.AddChild(_compSenderEdit);

		metaGrid.AddChild(new Godot.Label { Text = "Organization / Unit:" });
		_compOrgEdit = new LineEdit { PlaceholderText = "e.g. 3rd Patrol Squadron / High Command", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		metaGrid.AddChild(_compOrgEdit);

		metaGrid.AddChild(new Godot.Label { Text = "Recipient (To):" });
		_compRecipEdit = new LineEdit { PlaceholderText = "e.g. Operations Command / All Fleets", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		metaGrid.AddChild(_compRecipEdit);

		metaGrid.AddChild(new Godot.Label { Text = "Classification:" });
		_classifSel = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_classifSel.AddItem("UNCLASSIFIED");
		_classifSel.AddItem("RESTRICTED");
		_classifSel.AddItem("CONFIDENTIAL");
		_classifSel.AddItem("TOP SECRET");
		metaGrid.AddChild(_classifSel);

		metaGrid.AddChild(new Godot.Label { Text = "Distribution / Access:" });
		_audienceSel = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		metaGrid.AddChild(_audienceSel);

		compBox.AddChild(new Godot.Label { Text = "Document Body:" });
		_compBodyEdit = new TextEdit
		{
			PlaceholderText = "Enter official dispatch text...",
			CustomMinimumSize = new Vector2(0, 210),
			SizeFlagsVertical = SizeFlags.ExpandFill,
			WrapMode = TextEdit.LineWrappingMode.Boundary
		};
		_compBodyEdit.AddThemeFontOverride("font", _monoFont);
		_compBodyEdit.AddThemeFontSizeOverride("font_size", 13);
		compBox.AddChild(_compBodyEdit);

		Button sendBtn = new Button
		{
			Text = "Transmit Official Dispatch >>",
			CustomMinimumSize = new Vector2(260, 38),
			SizeFlagsHorizontal = SizeFlags.ShrinkEnd
		};
		sendBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.62f));
		sendBtn.Pressed += OnTransmitDispatch;
		compBox.AddChild(sendBtn);
	}

	// =========================================================================
	// TAB 2: GALACTIC NEWS NETWORK (MULTI-OUTLET BROADCASTS)
	// =========================================================================

	private void BuildNewsTab()
	{
		HSplitContainer tab = new HSplitContainer { Name = "Galactic News" };
		_mainTabs.AddChild(tab);

		VBoxContainer left = new VBoxContainer { CustomMinimumSize = new Vector2(300, 0), SizeFlagsVertical = SizeFlags.ExpandFill };
		left.AddThemeConstantOverride("separation", 6);
		tab.AddChild(left);

		HBoxContainer topRow = new HBoxContainer();
		Godot.Label lbl = new Godot.Label { Text = "BROADCAST ARCHIVE:", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		lbl.AddThemeFontSizeOverride("font_size", 12);
		lbl.AddThemeColorOverride("font_color", new Color(0.70f, 0.80f, 0.90f));
		topRow.AddChild(lbl);

		_newNewsBtn = new Button { Text = "+ Broadcast" };
		_newNewsBtn.AddThemeColorOverride("font_color", new Color(1f, 0.82f, 0.35f));
		_newNewsBtn.Pressed += OpenNewsComposer;
		topRow.AddChild(_newNewsBtn);
		left.AddChild(topRow);

		ScrollContainer listScroll = new ScrollContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		left.AddChild(listScroll);

		_newsListBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_newsListBox.AddThemeConstantOverride("separation", 4);
		listScroll.AddChild(_newsListBox);

		VBoxContainer right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
		right.AddThemeConstantOverride("separation", 6);
		tab.AddChild(right);

		// News Reader
		_newsViewPanel = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
		_newsViewPanel.AddThemeConstantOverride("separation", 6);
		right.AddChild(_newsViewPanel);

		PanelContainer readerCard = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
		_newsReaderText = new RichTextLabel
		{
			BbcodeEnabled = true,
			SelectionEnabled = true,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill
		};
		_newsReaderText.AddThemeFontSizeOverride("normal_font_size", 14);
		_newsReaderText.AddThemeFontSizeOverride("bold_font_size", 15);
		readerCard.AddChild(_newsReaderText);
		_newsViewPanel.AddChild(readerCard);

		HBoxContainer newsActions = new HBoxContainer();
		Button copyNewsBtn = new Button { Text = "Copy Broadcast for Discord" };
		copyNewsBtn.Pressed += OnCopyNewsForDiscord;
		newsActions.AddChild(copyNewsBtn);
		newsActions.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

		_deleteNewsBtn = new Button { Text = "Delete Issue" };
		_deleteNewsBtn.AddThemeColorOverride("font_color", new Color(1f, 0.45f, 0.45f));
		_deleteNewsBtn.Pressed += () =>
		{
			if (!string.IsNullOrEmpty(_selectedNewsId))
				SendBureauAction(new BureauActionRequest { ActionType = "DeleteNews", TargetId = _selectedNewsId });
		};
		newsActions.AddChild(_deleteNewsBtn);
		_newsViewPanel.AddChild(newsActions);

		// News Composer (GM)
		_newsComposerScroll = new ScrollContainer
		{
			Visible = false,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		right.AddChild(_newsComposerScroll);

		VBoxContainer ncBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		ncBox.AddThemeConstantOverride("separation", 8);
		_newsComposerScroll.AddChild(ncBox);

		HBoxContainer ncHdr = new HBoxContainer();
		Godot.Label ncTitle = new Godot.Label { Text = "COMPOSE GALACTIC NEWS BROADCAST", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		ncTitle.AddThemeFontSizeOverride("font_size", 15);
		ncTitle.AddThemeColorOverride("font_color", new Color(1f, 0.82f, 0.35f));
		ncHdr.AddChild(ncTitle);
		Button ncCancel = new Button { Text = "Cancel" };
		ncCancel.Pressed += () => { _newsComposerScroll.Visible = false; _newsViewPanel.Visible = true; };
		ncHdr.AddChild(ncCancel);
		ncBox.AddChild(ncHdr);

		GridContainer ncGrid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		ncGrid.AddThemeConstantOverride("h_separation", 8);
		ncGrid.AddThemeConstantOverride("v_separation", 6);
		ncBox.AddChild(ncGrid);

		ncGrid.AddChild(new Godot.Label { Text = "Broadcast Banner Header:" });
		_newsBannerEdit = new LineEdit { Text = "SECTOR NEWS NETWORK — SPECIAL BULLETIN", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		ncGrid.AddChild(_newsBannerEdit);

		ncGrid.AddChild(new Godot.Label { Text = "Channel Access Label:" });
		_newsAccessEdit = new LineEdit { Text = "All Channels", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		ncGrid.AddChild(_newsAccessEdit);

		ncGrid.AddChild(new Godot.Label { Text = "Visible Audience:" });
		_newsAudienceSel = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		ncGrid.AddChild(_newsAudienceSel);

		ncGrid.AddChild(new Godot.Label { Text = "Priority Alert:" });
		_newsBreakingChk = new CheckBox { Text = "BREAKING NEWS (triggers live emergency banner + sting for all recipients)" };
		ncGrid.AddChild(_newsBreakingChk);

		HBoxContainer segHdr = new HBoxContainer();
		Godot.Label segLbl = new Godot.Label { Text = "OUTLET ARTICLES (STACK MULTIPLE SOURCES IN ONE ISSUE):", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		segLbl.AddThemeFontSizeOverride("font_size", 12);
		segLbl.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		segHdr.AddChild(segLbl);
		Button addSegBtn = new Button { Text = "+ Add Outlet Article" };
		addSegBtn.Pressed += AddNewsSegmentRow;
		segHdr.AddChild(addSegBtn);
		ncBox.AddChild(segHdr);

		_newsSegmentsBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_newsSegmentsBox.AddThemeConstantOverride("separation", 8);
		ncBox.AddChild(_newsSegmentsBox);

		Button pubBtn = new Button
		{
			Text = "Publish Galactic Broadcast >>",
			CustomMinimumSize = new Vector2(260, 38),
			SizeFlagsHorizontal = SizeFlags.ShrinkEnd
		};
		pubBtn.AddThemeColorOverride("font_color", new Color(1f, 0.82f, 0.35f));
		pubBtn.Pressed += OnPublishNews;
		ncBox.AddChild(pubBtn);
	}

	// =========================================================================
	// TAB 3: BUREAUCRACY REGISTRY (SEALS, STAMPS & NEWS OUTLETS)
	// =========================================================================

	private void BuildRegistryTab()
	{
		VBoxContainer tab = new VBoxContainer { Name = "Seals, Stamps & Outlets" };
		tab.AddThemeConstantOverride("separation", 8);
		_mainTabs.AddChild(tab);

		HBoxContainer topBar = new HBoxContainer();
		topBar.AddThemeConstantOverride("separation", 8);
		Godot.Label info = new Godot.Label
		{
			Text = "Customize ASCII faction seals, rubber stamps & news outlets for your campaign setting.",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		info.AddThemeColorOverride("font_color", new Color(0.75f, 0.84f, 0.92f));
		topBar.AddChild(info);

		Button expBtn = new Button { Text = "Export Pack (.json)" };
		expBtn.Pressed += () => { _exportPackDialog.CurrentFile = "BureaucracyPack.json"; _exportPackDialog.PopupCenteredRatio(0.65f); };
		topBar.AddChild(expBtn);

		_regImportBtn = new Button { Text = "Import Pack (.json)" };
		_regImportBtn.Pressed += () => _importPackDialog.PopupCenteredRatio(0.65f);
		topBar.AddChild(_regImportBtn);

		_regSaveBtn = new Button { Text = "Save & Sync Registry" };
		_regSaveBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.62f));
		_regSaveBtn.Pressed += OnSaveRegistry;
		topBar.AddChild(_regSaveBtn);
		tab.AddChild(topBar);

		TabContainer subTabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		tab.AddChild(subTabs);

		// Sub-tab A: ASCII Seals
		VBoxContainer sealTab = new VBoxContainer { Name = "ASCII Seals" };
		sealTab.AddThemeConstantOverride("separation", 8);
		subTabs.AddChild(sealTab);

		HBoxContainer sealSelRow = new HBoxContainer();
		sealSelRow.AddThemeConstantOverride("separation", 6);
		_regSealSel = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_regSealSel.ItemSelected += (_) => LoadSelectedSealToEditor();
		Button addSealBtn = new Button { Text = "+ New Seal" };
		addSealBtn.Pressed += () =>
		{
			CommitCurrentSealEdit();
			_workingPack.Seals.Add(new AsciiSealDef { Name = "New Faction Seal", AsciiArt = "╔═══════════╗\n║  [ SEAL ] ║\n╚═══════════╝" });
			RefreshSealDropdown(_workingPack.Seals.Count - 1);
		};
		Button delSealBtn = new Button { Text = "Delete" };
		delSealBtn.Pressed += () =>
		{
			int idx = _regSealSel.Selected;
			if (idx >= 0 && idx < _workingPack.Seals.Count)
			{
				_workingPack.Seals.RemoveAt(idx);
				RefreshSealDropdown(0);
			}
		};
		sealSelRow.AddChild(_regSealSel);
		sealSelRow.AddChild(addSealBtn);
		sealSelRow.AddChild(delSealBtn);
		sealTab.AddChild(sealSelRow);

		HBoxContainer sealMetaRow = new HBoxContainer();
		sealMetaRow.AddThemeConstantOverride("separation", 8);
		_regSealName = new LineEdit { PlaceholderText = "Seal Name...", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_regSealFac = new LineEdit { PlaceholderText = "Restrict to Faction (blank = any)...", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_regSealGm = new CheckBox { Text = "GM Only" };
		_regSealName.TextChanged += (_) => CommitCurrentSealEdit();
		_regSealFac.TextChanged += (_) => CommitCurrentSealEdit();
		_regSealGm.Toggled += (_) => CommitCurrentSealEdit();
		sealMetaRow.AddChild(_regSealName);
		sealMetaRow.AddChild(_regSealFac);
		sealMetaRow.AddChild(_regSealGm);
		sealTab.AddChild(sealMetaRow);

		HSplitContainer sealSplit = new HSplitContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		sealTab.AddChild(sealSplit);

		_regSealArt = new TextEdit { PlaceholderText = "Paste ASCII / Unicode block seal here...", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
		_regSealArt.AddThemeFontOverride("font", _monoFont);
		_regSealArt.AddThemeFontSizeOverride("font_size", 13);
		_regSealArt.TextChanged += () => { _regSealPreview.Text = _regSealArt.Text; CommitCurrentSealEdit(); };
		sealSplit.AddChild(_regSealArt);

		PanelContainer sealPrevPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
		_regSealPreview = new Godot.Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
		_regSealPreview.AddThemeFontOverride("font", _monoFont);
		_regSealPreview.AddThemeFontSizeOverride("font_size", 13);
		sealPrevPanel.AddChild(_regSealPreview);
		sealSplit.AddChild(sealPrevPanel);

		// Sub-tab B: Rubber Stamps
		VBoxContainer stampTab = new VBoxContainer { Name = "Rubber Stamps" };
		stampTab.AddThemeConstantOverride("separation", 8);
		subTabs.AddChild(stampTab);

		HBoxContainer stSelRow = new HBoxContainer();
		stSelRow.AddThemeConstantOverride("separation", 6);
		_regStampSel = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_regStampSel.ItemSelected += (_) => LoadSelectedStampToEditor();
		Button addStBtn = new Button { Text = "+ New Stamp" };
		addStBtn.Pressed += () =>
		{
			CommitCurrentStampEdit();
			_workingPack.Stamps.Add(new StampDef { Label = "NEW STAMP", SubText = "VERIFIED", ColorHex = "#55ccff" });
			RefreshStampDropdown(_workingPack.Stamps.Count - 1);
		};
		Button delStBtn = new Button { Text = "Delete" };
		delStBtn.Pressed += () =>
		{
			int idx = _regStampSel.Selected;
			if (idx >= 0 && idx < _workingPack.Stamps.Count)
			{
				_workingPack.Stamps.RemoveAt(idx);
				RefreshStampDropdown(0);
			}
		};
		stSelRow.AddChild(_regStampSel);
		stSelRow.AddChild(addStBtn);
		stSelRow.AddChild(delStBtn);
		stampTab.AddChild(stSelRow);

		GridContainer stGrid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		stGrid.AddThemeConstantOverride("h_separation", 8);
		stGrid.AddThemeConstantOverride("v_separation", 6);
		stampTab.AddChild(stGrid);

		stGrid.AddChild(new Godot.Label { Text = "Stamp Text:" });
		_regStampLabel = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		stGrid.AddChild(_regStampLabel);

		stGrid.AddChild(new Godot.Label { Text = "Sub-Text (optional):" });
		_regStampSub = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		stGrid.AddChild(_regStampSub);

		stGrid.AddChild(new Godot.Label { Text = "Ink Color (Hex, e.g. #ff5555):" });
		_regStampColor = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		stGrid.AddChild(_regStampColor);

		stGrid.AddChild(new Godot.Label { Text = "Restrict to Faction (blank = any):" });
		_regStampFac = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		stGrid.AddChild(_regStampFac);

		stGrid.AddChild(new Godot.Label { Text = "GM Only:" });
		_regStampGm = new CheckBox { Text = "Only Game Master can slam this stamp" };
		stGrid.AddChild(_regStampGm);

		void OnStampFieldEdited() { CommitCurrentStampEdit(); UpdateStampPreview(); }
		_regStampLabel.TextChanged += (_) => OnStampFieldEdited();
		_regStampSub.TextChanged += (_) => OnStampFieldEdited();
		_regStampColor.TextChanged += (_) => OnStampFieldEdited();
		_regStampFac.TextChanged += (_) => OnStampFieldEdited();
		_regStampGm.Toggled += (_) => OnStampFieldEdited();

		CenterContainer stPrevWrap = new CenterContainer { CustomMinimumSize = new Vector2(0, 120) };
		_regStampPreviewCard = new PanelContainer { CustomMinimumSize = new Vector2(210, 62) };
		_regStampPreviewLbl = new Godot.Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
		_regStampPreviewLbl.AddThemeFontOverride("font", _monoFont);
		_regStampPreviewCard.AddChild(_regStampPreviewLbl);
		stPrevWrap.AddChild(_regStampPreviewCard);
		stampTab.AddChild(stPrevWrap);

		// Sub-tab C: News Outlets
		VBoxContainer outTab = new VBoxContainer { Name = "News Outlets" };
		outTab.AddThemeConstantOverride("separation", 8);
		subTabs.AddChild(outTab);

		HBoxContainer outSelRow = new HBoxContainer();
		outSelRow.AddThemeConstantOverride("separation", 6);
		_regOutletSel = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_regOutletSel.ItemSelected += (_) => LoadSelectedOutletToEditor();
		Button addOutBtn = new Button { Text = "+ New Outlet" };
		addOutBtn.Pressed += () =>
		{
			CommitCurrentOutletEdit();
			_workingPack.NewsOutlets.Add(new NewsOutletDef { Name = "New Network", Tagline = "Broadcast Desk", AccentHex = "#55ccff" });
			RefreshOutletDropdown(_workingPack.NewsOutlets.Count - 1);
		};
		Button delOutBtn = new Button { Text = "Delete" };
		delOutBtn.Pressed += () =>
		{
			int idx = _regOutletSel.Selected;
			if (idx >= 0 && idx < _workingPack.NewsOutlets.Count)
			{
				_workingPack.NewsOutlets.RemoveAt(idx);
				RefreshOutletDropdown(0);
			}
		};
		outSelRow.AddChild(_regOutletSel);
		outSelRow.AddChild(addOutBtn);
		outSelRow.AddChild(delOutBtn);
		outTab.AddChild(outSelRow);

		GridContainer outGrid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		outGrid.AddThemeConstantOverride("h_separation", 8);
		outGrid.AddThemeConstantOverride("v_separation", 6);
		outTab.AddChild(outGrid);

		outGrid.AddChild(new Godot.Label { Text = "Outlet Name:" });
		_regOutletName = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		outGrid.AddChild(_regOutletName);

		outGrid.AddChild(new Godot.Label { Text = "Tagline / Desk:" });
		_regOutletTag = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		outGrid.AddChild(_regOutletTag);

		outGrid.AddChild(new Godot.Label { Text = "Accent Color (Hex):" });
		_regOutletColor = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		outGrid.AddChild(_regOutletColor);

		void OnOutletFieldEdited() { CommitCurrentOutletEdit(); UpdateOutletPreview(); }
		_regOutletName.TextChanged += (_) => OnOutletFieldEdited();
		_regOutletTag.TextChanged += (_) => OnOutletFieldEdited();
		_regOutletColor.TextChanged += (_) => OnOutletFieldEdited();

		_regOutletPreview = new Godot.Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
		_regOutletPreview.AddThemeFontSizeOverride("font_size", 15);
		outTab.AddChild(_regOutletPreview);
	}

	// =========================================================================
	// PUBLIC API & SYNC
	// =========================================================================

	public void SyncContext(CampaignLedger ledger, PlayerAccount account, bool isGm)
	{
		_ledger = ledger;
		_localAccount = account;
		_isGm = isGm;
		_ledger?.Bureaucracy?.EnsureDefaults();

		if (!_readStateSeeded && _ledger?.Bureaucracy != null)
		{
			foreach (var d in _ledger.Bureaucracy.Dispatches) _readIds.Add(d.Id);
			foreach (var n in _ledger.Bureaucracy.NewsIssues) _readIds.Add(n.Id);
			_readStateSeeded = true;
		}

		if (Visible)
			RefreshAllTabs();
	}

	public int GetUnreadCount(CampaignLedger ledger, PlayerAccount account, bool isGm)
	{
		if (ledger?.Bureaucracy == null) return 0;
		int count = 0;
		foreach (var d in ledger.Bureaucracy.Dispatches)
		{
			if (BureaucracyConfig.IsScopeVisibleTo(d.AccessScope, account, isGm, d.AuthorCallsign) && !_readIds.Contains(d.Id))
				count++;
		}
		foreach (var n in ledger.Bureaucracy.NewsIssues)
		{
			if (BureaucracyConfig.IsScopeVisibleTo(n.AudienceScope, account, isGm) && !_readIds.Contains(n.Id))
				count++;
		}
		return count;
	}

	public void OpenModal(CampaignLedger ledger, PlayerAccount account, bool isGm, int tabIndex = 0, string focusId = "")
	{
		SyncContext(ledger, account, isGm);
		if (_ledger == null) return;

		_mainTabs.CurrentTab = Math.Clamp(tabIndex, 0, 2);
		if (tabIndex == 0 && !string.IsNullOrEmpty(focusId)) _selectedDispatchId = focusId;
		if (tabIndex == 1 && !string.IsNullOrEmpty(focusId)) _selectedNewsId = focusId;

		_dispComposerScroll.Visible = false;
		_dispViewPanel.Visible = true;
		_newsComposerScroll.Visible = false;
		_newsViewPanel.Visible = true;

		LoadRegistryWorkingCopy();
		RefreshAllTabs();
		Visible = true;
	}

	public void NotifyStampApplied(string docId)
	{
		_animateStampDocId = docId;
		if (Visible && _selectedDispatchId == docId)
			RedrawDispatchViewer(animateLastStamp: true);
	}

	public void ShowFeedback(bool ok, string msg)
	{
		SetStatus(msg, ok ? new Color(0.45f, 1f, 0.62f) : new Color(1f, 0.45f, 0.45f));
	}

	private void SetStatus(string text, Color col)
	{
		_statusLabel.Text = text;
		_statusLabel.AddThemeColorOverride("font_color", col);
	}

	private void SendBureauAction(BureauActionRequest req)
	{
		NetworkManager.Instance?.RequestBureauAction(req);
	}

	private void RefreshAllTabs()
	{
		if (_ledger == null) return;
		_ledger.Bureaucracy ??= new BureaucracyConfig();
		_ledger.Bureaucracy.EnsureDefaults();

		_headerTitle.Text = _isGm
			? "COMMAND BUREAUCRACY // DISPATCHES & GALACTIC NEWS  [GM]"
			: "COMMAND BUREAUCRACY // DISPATCHES & GALACTIC NEWS";

		_newNewsBtn.Visible = _isGm;
		_deleteDispBtn.Visible = _isGm;
		_deleteNewsBtn.Visible = _isGm;
		_regSaveBtn.Visible = _isGm;
		_regImportBtn.Visible = _isGm;

		RedrawDispatchList();
		RedrawDispatchViewer(animateLastStamp: !string.IsNullOrEmpty(_animateStampDocId) && _animateStampDocId == _selectedDispatchId);
		_animateStampDocId = "";

		RedrawNewsList();
		RedrawNewsReader();
		RefreshRegistryTabUI();
	}

	// =========================================================================
	// DISPATCHES LOGIC
	// =========================================================================

	private List<OfficialDispatch> GetVisibleDispatches()
	{
		if (_ledger?.Bureaucracy?.Dispatches == null) return new List<OfficialDispatch>();
		string filter = (_dispSearchEdit?.Text ?? "").Trim();

		return _ledger.Bureaucracy.Dispatches
			.Where(d => BureaucracyConfig.IsScopeVisibleTo(d.AccessScope, _localAccount, _isGm, d.AuthorCallsign))
			.Where(d => string.IsNullOrEmpty(filter) ||
						(d.Title ?? "").Contains(filter, StringComparison.OrdinalIgnoreCase) ||
						(d.SenderName ?? "").Contains(filter, StringComparison.OrdinalIgnoreCase) ||
						(d.Id ?? "").Contains(filter, StringComparison.OrdinalIgnoreCase))
			.OrderByDescending(d => d.Cycle)
			.ThenByDescending(d => d.TimestampUtc)
			.ToList();
	}

	private OfficialDispatch GetSelectedDispatch()
	{
		return _ledger?.Bureaucracy?.Dispatches?.FirstOrDefault(d => d.Id == _selectedDispatchId);
	}

	private void RedrawDispatchList()
	{
		foreach (Node c in _dispListBox.GetChildren()) c.QueueFree();
		var docs = GetVisibleDispatches();

		if (docs.Count == 0)
		{
			_dispListBox.AddChild(new Godot.Label { Text = "(No official dispatches yet)" });
			return;
		}

		if (!docs.Any(d => d.Id == _selectedDispatchId))
			_selectedDispatchId = docs[0].Id;

		foreach (OfficialDispatch doc in docs)
		{
			OfficialDispatch local = doc;
			bool unread = !_readIds.Contains(local.Id);
			string prefix = unread ? "● " : "";
			string stampCount = local.Stamps != null && local.Stamps.Count > 0 ? $" [{local.Stamps.Count} stamp]" : "";

			Button btn = new Button
			{
				Text = $"{prefix}{local.Id}  (C{local.Cycle}){stampCount}\n  {local.Title}\n  From: {local.SenderName}",
				Alignment = HorizontalAlignment.Left,
				SizeFlagsHorizontal = SizeFlags.ExpandFill
			};

			if (local.Id == _selectedDispatchId)
				btn.Modulate = WarRoomUX.PrimaryColor;
			else if (unread)
				btn.Modulate = new Color(1f, 0.86f, 0.40f);

			btn.Pressed += () =>
			{
				_selectedDispatchId = local.Id;
				_dispComposerScroll.Visible = false;
				_dispViewPanel.Visible = true;
				if (_readIds.Add(local.Id)) OnUnreadChanged?.Invoke();
				RedrawDispatchList();
				RedrawDispatchViewer(animateLastStamp: false);
			};
			_dispListBox.AddChild(btn);
		}
	}

	private void RedrawDispatchViewer(bool animateLastStamp)
	{
		OfficialDispatch doc = GetSelectedDispatch();
		foreach (Node c in _stampsTray.GetChildren()) c.QueueFree();
		PopulateStampPicker();

		if (doc == null)
		{
			_paperworkText.Text = "[color=#88a0b8]Select a dispatch on the left or click '+ Compose' to draft official paperwork.[/color]";
			_slamStampBtn.Disabled = true;
			_replyBtn.Disabled = true;
			return;
		}

		if (_readIds.Add(doc.Id)) OnUnreadChanged?.Invoke();

		CampaignRules rules = _ledger.Rules ?? new CampaignRules();
		_slamStampBtn.Disabled = _stampPickerDefs.Count == 0 || (!_isGm && !rules.AllowPlayerStamps);
		_replyBtn.Disabled = !_isGm && !rules.AllowPlayerDispatches;

		StringBuilder sb = new StringBuilder();
		if (!string.IsNullOrWhiteSpace(doc.SealSnapshot))
		{
			sb.AppendLine($"[color=#d8e6f4]{EscapeBb(doc.SealSnapshot)}[/color]");
			sb.AppendLine();
		}

		string classColor = doc.Classification switch
		{
			"TOP SECRET" => "#ff5555",
			"CONFIDENTIAL" => "#ffaa44",
			"RESTRICTED" => "#ffdd55",
			_ => "#78a8c8"
		};

		sb.AppendLine("[color=#7088a0]========================================================[/color]");
		sb.AppendLine($"[b][color=#ffffff]   {EscapeBb(doc.Title.ToUpper())}[/color][/b]");
		sb.AppendLine("[color=#7088a0]========================================================[/color]");
		sb.AppendLine($"[color=#9ab2c8]Serial:[/color] {EscapeBb(doc.Id)}    [color=#9ab2c8]Date:[/color] Cycle {doc.Cycle}    [color={classColor}][{EscapeBb(doc.Classification)}][/color]");
		sb.AppendLine($"[color=#9ab2c8]Sender:[/color] {EscapeBb(doc.SenderName)}");
		if (!string.IsNullOrWhiteSpace(doc.SenderOrg))
			sb.AppendLine($"[color=#9ab2c8]Organization:[/color] {EscapeBb(doc.SenderOrg)}");
		sb.AppendLine($"[color=#9ab2c8]Recipient:[/color] {EscapeBb(doc.RecipientText)}    [color=#9ab2c8]Access:[/color] {EscapeBb(doc.AccessScope)}");
		if (!string.IsNullOrWhiteSpace(doc.ParentId))
			sb.AppendLine($"[color=#6ea8d0]In Reply To:[/color] {EscapeBb(doc.ParentId)}");
		sb.AppendLine("[color=#556b80]--------------------------------------------------------[/color]");
		sb.AppendLine();
		sb.AppendLine(EscapeBb(doc.Body));

		_paperworkText.Text = sb.ToString();

		// Render tilted rubber stamps
		if (doc.Stamps != null && doc.Stamps.Count > 0)
		{
			for (int i = 0; i < doc.Stamps.Count; i++)
			{
				bool slamThis = animateLastStamp && i == doc.Stamps.Count - 1;
				Control stampVisual = CreateStampBadge(doc.Stamps[i], slamThis);
				_stampsTray.AddChild(stampVisual);
			}

			if (animateLastStamp)
				PlayPaperworkMicroShake();
		}
	}

	private Control CreateStampBadge(AppliedStamp st, bool animateSlam)
	{
		Color ink = ParseHexColor(st.ColorHex, new Color(0.35f, 0.92f, 0.55f));

		Control holder = new Control { CustomMinimumSize = new Vector2(185, 68) };
		PanelContainer badge = new PanelContainer
		{
			CustomMinimumSize = new Vector2(175, 56),
			Position = new Vector2(5, 6),
			PivotOffset = new Vector2(87, 28),
			RotationDegrees = st.AngleDegrees
		};

		StyleBoxFlat style = new StyleBoxFlat
		{
			BgColor = new Color(ink.R, ink.G, ink.B, 0.12f),
			BorderColor = ink,
			BorderWidthTop = 3,
			BorderWidthBottom = 3,
			BorderWidthLeft = 3,
			BorderWidthRight = 3,
			CornerRadiusTopLeft = 4,
			CornerRadiusTopRight = 4,
			CornerRadiusBottomLeft = 4,
			CornerRadiusBottomRight = 4,
			ContentMarginLeft = 8,
			ContentMarginRight = 8,
			ContentMarginTop = 4,
			ContentMarginBottom = 4
		};
		badge.AddThemeStyleboxOverride("panel", style);

		VBoxContainer inner = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		Godot.Label mainLbl = new Godot.Label
		{
			Text = st.StampLabel.ToUpper(),
			HorizontalAlignment = HorizontalAlignment.Center
		};
		mainLbl.AddThemeFontOverride("font", _monoFont);
		mainLbl.AddThemeFontSizeOverride("font_size", 14);
		mainLbl.AddThemeColorOverride("font_color", ink);
		inner.AddChild(mainLbl);

		string subLine = string.IsNullOrWhiteSpace(st.SubText)
			? $"{st.AppliedBy} • C{st.Cycle}"
			: $"{st.SubText} • {st.AppliedBy} (C{st.Cycle})";
		Godot.Label subLbl = new Godot.Label
		{
			Text = subLine,
			HorizontalAlignment = HorizontalAlignment.Center,
			ClipText = true
		};
		subLbl.AddThemeFontOverride("font", _monoFont);
		subLbl.AddThemeFontSizeOverride("font_size", 9);
		subLbl.AddThemeColorOverride("font_color", new Color(ink.R, ink.G, ink.B, 0.90f));
		inner.AddChild(subLbl);

		badge.AddChild(inner);
		holder.AddChild(badge);

		if (animateSlam)
		{
			badge.Scale = new Vector2(2.3f, 2.3f);
			badge.Modulate = new Color(1.5f, 1.5f, 1.5f, 0f);
			Tween tw = CreateTween().SetParallel(true);
			tw.TweenProperty(badge, "scale", Vector2.One, 0.24f)
				.SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
			tw.TweenProperty(badge, "modulate", Colors.White, 0.22f);
		}

		return holder;
	}

	private void PlayPaperworkMicroShake()
	{
		Vector2 orig = _paperworkCard.Position;
		Tween shake = CreateTween();
		shake.TweenProperty(_paperworkCard, "position", orig + new Vector2(4, 3), 0.03f);
		shake.TweenProperty(_paperworkCard, "position", orig + new Vector2(-4, -2), 0.035f);
		shake.TweenProperty(_paperworkCard, "position", orig + new Vector2(2, -2), 0.035f);
		shake.TweenProperty(_paperworkCard, "position", orig, 0.04f);
	}

	private void PopulateStampPicker()
	{
		_stampPicker.Clear();
		_stampPickerDefs.Clear();
		if (_ledger?.Bureaucracy?.Stamps == null) return;

		foreach (StampDef st in _ledger.Bureaucracy.Stamps)
		{
			if (st.GmOnly && !_isGm) continue;
			if (!string.IsNullOrWhiteSpace(st.AllowedFaction) && !_isGm)
			{
				if (_localAccount == null || !st.AllowedFaction.Equals(_localAccount.Faction, StringComparison.OrdinalIgnoreCase))
					continue;
			}
			_stampPickerDefs.Add(st);
			_stampPicker.AddItem(st.Label);
		}
		if (_stampPickerDefs.Count > 0) _stampPicker.Select(0);
	}

	private void OnSlamStampPressed()
	{
		OfficialDispatch doc = GetSelectedDispatch();
		if (doc == null || _stampPicker.Selected < 0 || _stampPicker.Selected >= _stampPickerDefs.Count) return;

		StampDef def = _stampPickerDefs[_stampPicker.Selected];
		_animateStampDocId = doc.Id;

		SendBureauAction(new BureauActionRequest
		{
			ActionType = "ApplyStamp",
			TargetId = doc.Id,
			PayloadJson = JsonSerializer.Serialize(def)
		});
	}

	private void OpenDispatchComposer(OfficialDispatch replyTo)
	{
		CampaignRules rules = _ledger?.Rules ?? new CampaignRules();
		if (!_isGm && !rules.AllowPlayerDispatches)
		{
			SetStatus("High Command has disabled Commander dispatches in Campaign Rules.", new Color(1f, 0.55f, 0.45f));
			return;
		}

		_dispViewPanel.Visible = false;
		_dispComposerScroll.Visible = true;
		_replyParentId = replyTo?.Id ?? "";

		// Populate Seals
		_sealSel.Clear();
		_sealPickerDefs.Clear();
		_sealSel.AddItem("(No Seal)");
		foreach (AsciiSealDef s in _ledger.Bureaucracy.Seals)
		{
			if (s.GmOnly && !_isGm) continue;
			if (!string.IsNullOrWhiteSpace(s.AllowedFaction) && !_isGm)
			{
				if (_localAccount == null || !s.AllowedFaction.Equals(_localAccount.Faction, StringComparison.OrdinalIgnoreCase))
					continue;
			}
			_sealPickerDefs.Add(s);
			_sealSel.AddItem(s.Name);
		}
		_sealSel.Select(_sealPickerDefs.Count > 0 ? 1 : 0);
		UpdateComposerSealPreview();

		// Populate Audience Options
		PopulateAudienceOptionButton(_audienceSel, _audienceValues);

		string senderDefault = "High Command";
		if (_localAccount != null)
		{
			senderDefault = string.Equals(_localAccount.RankTitle?.Trim(), _localAccount.Callsign?.Trim(), StringComparison.OrdinalIgnoreCase)
				? (_localAccount.Callsign ?? "High Command").Trim()
				: $"{_localAccount.RankTitle} {_localAccount.Callsign}".Trim();
		}
		_compSenderEdit.Text = senderDefault;
		_compOrgEdit.Text = _localAccount?.Faction ?? "Operations Command";
		_compTitleEdit.Text = replyTo != null ? (replyTo.Title.StartsWith("RE:", StringComparison.OrdinalIgnoreCase) ? replyTo.Title : $"RE: {replyTo.Title}") : "";
		_compRecipEdit.Text = replyTo != null ? $"{replyTo.SenderName} ({replyTo.SenderOrg})".Trim() : "All Commands";
		_compBodyEdit.Text = "";
		_classifSel.Select(0);
	}

	private void UpdateComposerSealPreview()
	{
		int idx = _sealSel.Selected - 1;
		if (idx >= 0 && idx < _sealPickerDefs.Count)
		{
			_sealPreviewLbl.Text = _sealPickerDefs[idx].AsciiArt;
			_sealPreviewLbl.Visible = true;
		}
		else
		{
			_sealPreviewLbl.Text = "";
			_sealPreviewLbl.Visible = false;
		}
	}

	private void ApplySelectedTemplate()
	{
		switch (_templateSel.Selected)
		{
			case 1:
				if (string.IsNullOrWhiteSpace(_compTitleEdit.Text)) _compTitleEdit.Text = "AFTER-ACTION ENGAGEMENT REPORT";
				_compBodyEdit.Text =
					"1. SUMMARY:\nState location, mission objective, and overall outcome of the engagement.\n\n" +
					"2. FORCES ENGAGED:\n- Friendly Forces:\n- Hostile Forces:\n\n" +
					"3. CHRONOLOGY:\n- 00:00 — Initial contact.\n- 00:00 — Key engagement milestone.\n\n" +
					"4. ASSESSMENT & STATUS:\nSummarize hull damage, tactical observations, and readiness.\n\n" +
					"5. CONCLUSION:\nAwaiting further directives. End of report.";
				break;
			case 2:
				if (string.IsNullOrWhiteSpace(_compTitleEdit.Text)) _compTitleEdit.Text = "DIPLOMATIC PROPOSAL";
				_compBodyEdit.Text =
					"On behalf of our command, we submit the following terms for consideration:\n\n" +
					"1. Term One:\n" +
					"2. Term Two:\n" +
					"3. Term Three:\n\n" +
					"We await your formal response within [X] cycles.\n\nEnd of transmission.";
				break;
			case 3:
				if (string.IsNullOrWhiteSpace(_compTitleEdit.Text)) _compTitleEdit.Text = "OPERATIONAL DIRECTIVE";
				_compBodyEdit.Text =
					"SITUATION:\nBrief strategic overview.\n\n" +
					"ORDERS:\n1. Primary objective.\n2. Rules of engagement / logistics constraints.\n\n" +
					"Acknowledge receipt immediately.";
				break;
			default:
				_compBodyEdit.Text = "";
				break;
		}
	}

	private void OnTransmitDispatch()
	{
		string title = _compTitleEdit.Text.Trim();
		string body = _compBodyEdit.Text.Trim();
		if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(body))
		{
			SetStatus("Please enter both a Document Title and Body before transmitting.", new Color(1f, 0.55f, 0.45f));
			return;
		}

		int sealIdx = _sealSel.Selected - 1;
		AsciiSealDef seal = (sealIdx >= 0 && sealIdx < _sealPickerDefs.Count) ? _sealPickerDefs[sealIdx] : null;
		string scope = (_audienceSel.Selected >= 0 && _audienceSel.Selected < _audienceValues.Count)
			? _audienceValues[_audienceSel.Selected]
			: "All";

		OfficialDispatch draft = new OfficialDispatch
		{
			ParentId = _replyParentId,
			Title = title,
			Classification = _classifSel.GetItemText(_classifSel.Selected),
			SealId = seal?.Id ?? "",
			SealSnapshot = seal?.AsciiArt ?? "",
			SenderName = string.IsNullOrWhiteSpace(_compSenderEdit.Text) ? "Command Officer" : _compSenderEdit.Text.Trim(),
			SenderOrg = _compOrgEdit.Text.Trim(),
			RecipientText = string.IsNullOrWhiteSpace(_compRecipEdit.Text) ? "All Commands" : _compRecipEdit.Text.Trim(),
			AccessScope = scope,
			Body = body
		};

		SendBureauAction(new BureauActionRequest
		{
			ActionType = "SendDispatch",
			PayloadJson = JsonSerializer.Serialize(draft)
		});

		_dispComposerScroll.Visible = false;
		_dispViewPanel.Visible = true;
	}

	private void OnCopyDispatchForDiscord()
	{
		OfficialDispatch doc = GetSelectedDispatch();
		if (doc == null) return;

		StringBuilder sb = new StringBuilder();
		sb.AppendLine("```");
		if (!string.IsNullOrWhiteSpace(doc.SealSnapshot))
		{
			sb.AppendLine(doc.SealSnapshot);
			sb.AppendLine();
		}
		sb.AppendLine("==========================================");
		sb.AppendLine($"   {doc.Title.ToUpper()}");
		sb.AppendLine("==========================================");
		sb.AppendLine($"Serial: {doc.Id} | Date: Cycle {doc.Cycle} | [{doc.Classification}]");
		sb.AppendLine($"Sender: {doc.SenderName}");
		if (!string.IsNullOrWhiteSpace(doc.SenderOrg)) sb.AppendLine($"Organization: {doc.SenderOrg}");
		sb.AppendLine($"Recipient: {doc.RecipientText}");
		sb.AppendLine("------------------------------------------");
		sb.AppendLine();
		sb.AppendLine(doc.Body);
		if (doc.Stamps != null && doc.Stamps.Count > 0)
		{
			sb.AppendLine();
			sb.AppendLine("------------------------------------------");
			foreach (var st in doc.Stamps)
				sb.AppendLine($"[STAMP: {st.StampLabel.ToUpper()}] — {st.AppliedBy} (Cycle {st.Cycle})");
		}
		sb.AppendLine("```");

		DisplayServer.ClipboardSet(sb.ToString());
		SetStatus($"Copied {doc.Id} to clipboard in Discord codeblock format.", new Color(0.45f, 1f, 0.62f));
		WarRoomUX.PlayNotifyFeedback();
	}

	// =========================================================================
	// GALACTIC NEWS LOGIC
	// =========================================================================

	private List<NewsIssue> GetVisibleNews()
	{
		if (_ledger?.Bureaucracy?.NewsIssues == null) return new List<NewsIssue>();
		return _ledger.Bureaucracy.NewsIssues
			.Where(n => BureaucracyConfig.IsScopeVisibleTo(n.AudienceScope, _localAccount, _isGm))
			.OrderByDescending(n => n.Cycle)
			.ThenByDescending(n => n.TimestampUtc)
			.ToList();
	}

	private NewsIssue GetSelectedNews()
	{
		return _ledger?.Bureaucracy?.NewsIssues?.FirstOrDefault(n => n.Id == _selectedNewsId);
	}

	private void RedrawNewsList()
	{
		foreach (Node c in _newsListBox.GetChildren()) c.QueueFree();
		var issues = GetVisibleNews();

		if (issues.Count == 0)
		{
			_newsListBox.AddChild(new Godot.Label { Text = "(No Galactic News broadcasts yet)" });
			return;
		}

		if (!issues.Any(n => n.Id == _selectedNewsId))
			_selectedNewsId = issues[0].Id;

		foreach (NewsIssue issue in issues)
		{
			NewsIssue local = issue;
			bool unread = !_readIds.Contains(local.Id);
			string prefix = unread ? "● " : "";
			string brk = local.IsBreaking ? "[BREAKING] " : "";
			string firstHeadline = local.Articles?.FirstOrDefault()?.Headline ?? local.BannerHeader;

			Button btn = new Button
			{
				Text = $"{prefix}{brk}Cycle {local.Cycle} — {local.Id}\n  {firstHeadline}",
				Alignment = HorizontalAlignment.Left,
				SizeFlagsHorizontal = SizeFlags.ExpandFill
			};

			if (local.Id == _selectedNewsId) btn.Modulate = WarRoomUX.PrimaryColor;
			else if (local.IsBreaking) btn.Modulate = new Color(1f, 0.58f, 0.48f);
			else if (unread) btn.Modulate = new Color(1f, 0.86f, 0.40f);

			btn.Pressed += () =>
			{
				_selectedNewsId = local.Id;
				_newsComposerScroll.Visible = false;
				_newsViewPanel.Visible = true;
				if (_readIds.Add(local.Id)) OnUnreadChanged?.Invoke();
				RedrawNewsList();
				RedrawNewsReader();
			};
			_newsListBox.AddChild(btn);
		}
	}

	private void RedrawNewsReader()
	{
		NewsIssue issue = GetSelectedNews();
		if (issue == null)
		{
			_newsReaderText.Text = "[color=#88a0b8]No news broadcasts published yet.[/color]";
			return;
		}

		if (_readIds.Add(issue.Id)) OnUnreadChanged?.Invoke();

		StringBuilder sb = new StringBuilder();
		string headerCol = issue.IsBreaking ? "#ff5555" : "#55ccff";
		string brkWrap = issue.IsBreaking ? "!!! " : "=== ";
		string brkEnd = issue.IsBreaking ? " !!!" : " ===";

		sb.AppendLine($"[b][color={headerCol}]{brkWrap}{EscapeBb(issue.BannerHeader.ToUpper())}{brkEnd}  |  Cycle {issue.Cycle}  |  Access: {EscapeBb(issue.AccessLabel)}[/color][/b]");
		sb.AppendLine("[color=#4a6075]━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━[/color]");
		sb.AppendLine();

		foreach (NewsArticleItem art in issue.Articles ?? new List<NewsArticleItem>())
		{
			string hex = string.IsNullOrWhiteSpace(art.AccentHex) ? "#55ccff" : art.AccentHex;
			string tag = string.IsNullOrWhiteSpace(art.OutletTagline) ? "" : $" ({EscapeBb(art.OutletTagline)})";
			sb.AppendLine($"[color={hex}]SOURCE: «{EscapeBb(art.OutletName)}»{tag}[/color]");
			sb.AppendLine($"[b][font_size=17]{EscapeBb(art.Headline)}[/font_size][/b]");
			sb.AppendLine();
			sb.AppendLine(EscapeBb(art.Body));
			sb.AppendLine();
			sb.AppendLine("[color=#394a5c]──────────────────────────────────────────────────────────────[/color]");
			sb.AppendLine();
		}

		_newsReaderText.Text = sb.ToString();
	}

	private void OpenNewsComposer()
	{
		if (!_isGm) return;
		_newsViewPanel.Visible = false;
		_newsComposerScroll.Visible = true;

		_newsBannerEdit.Text = "SECTOR NEWS NETWORK — SPECIAL BROADCAST";
		_newsAccessEdit.Text = "All Channels";
		_newsBreakingChk.ButtonPressed = true;
		PopulateAudienceOptionButton(_newsAudienceSel, _newsAudienceValues);

		foreach (Node c in _newsSegmentsBox.GetChildren()) c.QueueFree();
		_newsDrafts.Clear();
		AddNewsSegmentRow();
	}

	private void AddNewsSegmentRow()
	{
		PanelContainer card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		VBoxContainer box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 6);
		card.AddChild(box);

		NewsSegmentDraft draft = new NewsSegmentDraft { Root = card };

		HBoxContainer hdr = new HBoxContainer();
		hdr.AddThemeConstantOverride("separation", 8);
		hdr.AddChild(new Godot.Label { Text = "Outlet:" });
		draft.OutletSel = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		foreach (var o in _ledger.Bureaucracy.NewsOutlets)
			draft.OutletSel.AddItem($"{o.Name} ({o.Tagline})");
		if (_ledger.Bureaucracy.NewsOutlets.Count > 0)
			draft.OutletSel.Select(_newsDrafts.Count % _ledger.Bureaucracy.NewsOutlets.Count);
		hdr.AddChild(draft.OutletSel);

		Button remBtn = new Button { Text = "Remove" };
		remBtn.Pressed += () =>
		{
			if (_newsDrafts.Count <= 1) return;
			_newsDrafts.Remove(draft);
			card.QueueFree();
		};
		hdr.AddChild(remBtn);
		box.AddChild(hdr);

		draft.HeadlineEdit = new LineEdit { PlaceholderText = "Article Headline...", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		box.AddChild(draft.HeadlineEdit);

		draft.BodyEdit = new TextEdit
		{
			PlaceholderText = "Article body / faction reaction...",
			CustomMinimumSize = new Vector2(0, 95),
			WrapMode = TextEdit.LineWrappingMode.Boundary
		};
		box.AddChild(draft.BodyEdit);

		_newsDrafts.Add(draft);
		_newsSegmentsBox.AddChild(card);
	}

	private void OnPublishNews()
	{
		NewsIssue issue = new NewsIssue
		{
			BannerHeader = string.IsNullOrWhiteSpace(_newsBannerEdit.Text) ? "SECTOR NEWS BULLETIN" : _newsBannerEdit.Text.Trim(),
			AccessLabel = string.IsNullOrWhiteSpace(_newsAccessEdit.Text) ? "All Channels" : _newsAccessEdit.Text.Trim(),
			AudienceScope = (_newsAudienceSel.Selected >= 0 && _newsAudienceSel.Selected < _newsAudienceValues.Count)
				? _newsAudienceValues[_newsAudienceSel.Selected]
				: "All",
			IsBreaking = _newsBreakingChk.ButtonPressed
		};

		foreach (NewsSegmentDraft d in _newsDrafts)
		{
			string hl = d.HeadlineEdit.Text.Trim();
			string body = d.BodyEdit.Text.Trim();
			if (string.IsNullOrWhiteSpace(hl) && string.IsNullOrWhiteSpace(body)) continue;

			NewsOutletDef outlet = (d.OutletSel.Selected >= 0 && d.OutletSel.Selected < _ledger.Bureaucracy.NewsOutlets.Count)
				? _ledger.Bureaucracy.NewsOutlets[d.OutletSel.Selected]
				: new NewsOutletDef();

			issue.Articles.Add(new NewsArticleItem
			{
				OutletName = outlet.Name,
				OutletTagline = outlet.Tagline,
				AccentHex = outlet.AccentHex,
				Headline = string.IsNullOrWhiteSpace(hl) ? "Bulletin Update" : hl,
				Body = body
			});
		}

		if (issue.Articles.Count == 0)
		{
			SetStatus("Add at least one article headline/body before publishing.", new Color(1f, 0.55f, 0.45f));
			return;
		}

		SendBureauAction(new BureauActionRequest
		{
			ActionType = "PublishNews",
			PayloadJson = JsonSerializer.Serialize(issue)
		});

		_newsComposerScroll.Visible = false;
		_newsViewPanel.Visible = true;
	}

	private void OnCopyNewsForDiscord()
	{
		NewsIssue issue = GetSelectedNews();
		if (issue == null) return;

		StringBuilder sb = new StringBuilder();
		string mark = issue.IsBreaking ? "!!! " : "";
		string end = issue.IsBreaking ? " !!!" : "";
		sb.AppendLine($"```");
		sb.AppendLine($"{mark}{issue.BannerHeader.ToUpper()}{end} | Date: Cycle {issue.Cycle} | Access: {issue.AccessLabel}");
		sb.AppendLine("```");
		foreach (var art in issue.Articles ?? new List<NewsArticleItem>())
		{
			string tag = string.IsNullOrWhiteSpace(art.OutletTagline) ? "" : $" ({art.OutletTagline})";
			sb.AppendLine($"SOURCE: «{art.OutletName}»{tag}");
			sb.AppendLine($"**{art.Headline}**");
			sb.AppendLine(art.Body);
			sb.AppendLine();
		}

		DisplayServer.ClipboardSet(sb.ToString());
		SetStatus($"Copied broadcast {issue.Id} to clipboard for Discord.", new Color(0.45f, 1f, 0.62f));
		WarRoomUX.PlayNotifyFeedback();
	}

	// =========================================================================
	// REGISTRY EDITOR LOGIC
	// =========================================================================

	private void LoadRegistryWorkingCopy()
	{
		BureaucracyRegistryPack src = new BureaucracyRegistryPack
		{
			Seals = _ledger.Bureaucracy.Seals,
			Stamps = _ledger.Bureaucracy.Stamps,
			NewsOutlets = _ledger.Bureaucracy.NewsOutlets
		};
		_workingPack = JsonSerializer.Deserialize<BureaucracyRegistryPack>(JsonSerializer.Serialize(src));
	}

	private void RefreshRegistryTabUI()
	{
		RefreshSealDropdown(Math.Max(0, _regSealSel.Selected));
		RefreshStampDropdown(Math.Max(0, _regStampSel.Selected));
		RefreshOutletDropdown(Math.Max(0, _regOutletSel.Selected));
	}

	private void RefreshSealDropdown(int selectIdx)
	{
		_regSealSel.Clear();
		foreach (var s in _workingPack.Seals) _regSealSel.AddItem(s.Name);
		if (_workingPack.Seals.Count > 0)
			_regSealSel.Select(Math.Clamp(selectIdx, 0, _workingPack.Seals.Count - 1));
		LoadSelectedSealToEditor();
	}

	private void LoadSelectedSealToEditor()
	{
		int idx = _regSealSel.Selected;
		if (idx < 0 || idx >= _workingPack.Seals.Count)
		{
			_regSealName.Text = ""; _regSealFac.Text = ""; _regSealArt.Text = ""; _regSealPreview.Text = "";
			return;
		}
		var s = _workingPack.Seals[idx];
		_regSealName.Text = s.Name;
		_regSealFac.Text = s.AllowedFaction ?? "";
		_regSealGm.ButtonPressed = s.GmOnly;
		_regSealArt.Text = s.AsciiArt ?? "";
		_regSealPreview.Text = s.AsciiArt ?? "";
	}

	private void CommitCurrentSealEdit()
	{
		int idx = _regSealSel.Selected;
		if (idx < 0 || idx >= _workingPack.Seals.Count) return;
		var s = _workingPack.Seals[idx];
		s.Name = string.IsNullOrWhiteSpace(_regSealName.Text) ? "Unnamed Seal" : _regSealName.Text.Trim();
		s.AllowedFaction = _regSealFac.Text.Trim();
		s.GmOnly = _regSealGm.ButtonPressed;
		s.AsciiArt = _regSealArt.Text;
		_regSealSel.SetItemText(idx, s.Name);
	}

	private void RefreshStampDropdown(int selectIdx)
	{
		_regStampSel.Clear();
		foreach (var s in _workingPack.Stamps) _regStampSel.AddItem(s.Label);
		if (_workingPack.Stamps.Count > 0)
			_regStampSel.Select(Math.Clamp(selectIdx, 0, _workingPack.Stamps.Count - 1));
		LoadSelectedStampToEditor();
	}

	private void LoadSelectedStampToEditor()
	{
		int idx = _regStampSel.Selected;
		if (idx < 0 || idx >= _workingPack.Stamps.Count) return;
		var s = _workingPack.Stamps[idx];
		_regStampLabel.Text = s.Label;
		_regStampSub.Text = s.SubText ?? "";
		_regStampColor.Text = s.ColorHex ?? "#44dd88";
		_regStampFac.Text = s.AllowedFaction ?? "";
		_regStampGm.ButtonPressed = s.GmOnly;
		UpdateStampPreview();
	}

	private void CommitCurrentStampEdit()
	{
		int idx = _regStampSel.Selected;
		if (idx < 0 || idx >= _workingPack.Stamps.Count) return;
		var s = _workingPack.Stamps[idx];
		s.Label = string.IsNullOrWhiteSpace(_regStampLabel.Text) ? "STAMP" : _regStampLabel.Text.Trim();
		s.SubText = _regStampSub.Text.Trim();
		s.ColorHex = string.IsNullOrWhiteSpace(_regStampColor.Text) ? "#44dd88" : _regStampColor.Text.Trim();
		s.AllowedFaction = _regStampFac.Text.Trim();
		s.GmOnly = _regStampGm.ButtonPressed;
		_regStampSel.SetItemText(idx, s.Label);
	}

	private void UpdateStampPreview()
	{
		Color c = ParseHexColor(_regStampColor.Text, new Color(0.35f, 0.92f, 0.55f));
		StyleBoxFlat sb = new StyleBoxFlat
		{
			BgColor = new Color(c.R, c.G, c.B, 0.14f),
			BorderColor = c,
			BorderWidthTop = 3,
			BorderWidthBottom = 3,
			BorderWidthLeft = 3,
			BorderWidthRight = 3
		};
		_regStampPreviewCard.AddThemeStyleboxOverride("panel", sb);
		_regStampPreviewCard.PivotOffset = new Vector2(105, 31);
		_regStampPreviewCard.RotationDegrees = -4f;
		_regStampPreviewLbl.Text = string.IsNullOrWhiteSpace(_regStampSub.Text)
			? _regStampLabel.Text.ToUpper()
			: $"{_regStampLabel.Text.ToUpper()}\n{_regStampSub.Text.ToUpper()}";
		_regStampPreviewLbl.AddThemeColorOverride("font_color", c);
	}

	private void RefreshOutletDropdown(int selectIdx)
	{
		_regOutletSel.Clear();
		foreach (var o in _workingPack.NewsOutlets) _regOutletSel.AddItem(o.Name);
		if (_workingPack.NewsOutlets.Count > 0)
			_regOutletSel.Select(Math.Clamp(selectIdx, 0, _workingPack.NewsOutlets.Count - 1));
		LoadSelectedOutletToEditor();
	}

	private void LoadSelectedOutletToEditor()
	{
		int idx = _regOutletSel.Selected;
		if (idx < 0 || idx >= _workingPack.NewsOutlets.Count) return;
		var o = _workingPack.NewsOutlets[idx];
		_regOutletName.Text = o.Name;
		_regOutletTag.Text = o.Tagline ?? "";
		_regOutletColor.Text = o.AccentHex ?? "#55ccff";
		UpdateOutletPreview();
	}

	private void CommitCurrentOutletEdit()
	{
		int idx = _regOutletSel.Selected;
		if (idx < 0 || idx >= _workingPack.NewsOutlets.Count) return;
		var o = _workingPack.NewsOutlets[idx];
		o.Name = string.IsNullOrWhiteSpace(_regOutletName.Text) ? "News Wire" : _regOutletName.Text.Trim();
		o.Tagline = _regOutletTag.Text.Trim();
		o.AccentHex = string.IsNullOrWhiteSpace(_regOutletColor.Text) ? "#55ccff" : _regOutletColor.Text.Trim();
		_regOutletSel.SetItemText(idx, o.Name);
	}

	private void UpdateOutletPreview()
	{
		Color c = ParseHexColor(_regOutletColor.Text, WarRoomUX.PrimaryColor);
		_regOutletPreview.Text = $"SOURCE: «{_regOutletName.Text}» ({_regOutletTag.Text})";
		_regOutletPreview.AddThemeColorOverride("font_color", c);
	}

	private void CommitCurrentRegistryEdits()
	{
		CommitCurrentSealEdit();
		CommitCurrentStampEdit();
		CommitCurrentOutletEdit();
	}

	private void OnSaveRegistry()
	{
		if (!_isGm) return;
		CommitCurrentRegistryEdits();
		SendBureauAction(new BureauActionRequest
		{
			ActionType = "SaveRegistry",
			PayloadJson = JsonSerializer.Serialize(_workingPack)
		});
	}

	// =========================================================================
	// HELPERS
	// =========================================================================

	private void PopulateAudienceOptionButton(OptionButton sel, List<string> values)
	{
		sel.Clear();
		values.Clear();

		sel.AddItem("All Channels (Public)");
		values.Add("All");

		sel.AddItem("High Command (GM Only)");
		values.Add("GM Only");

		if (_ledger?.Accounts != null)
		{
			foreach (string fac in _ledger.Accounts
				.Select(a => a.Faction?.Trim())
				.Where(f => !string.IsNullOrWhiteSpace(f))
				.Distinct(StringComparer.OrdinalIgnoreCase))
			{
				sel.AddItem($"Faction: {fac}");
				values.Add($"Faction:{fac}");
			}

			foreach (var acc in _ledger.Accounts.Where(a => a.IsActive && !string.IsNullOrWhiteSpace(a.Callsign)))
			{
				sel.AddItem($"Commander: {acc.RankTitle} {acc.Callsign}".Trim());
				values.Add($"Callsign:{acc.Callsign.Trim()}");
			}
		}

		sel.Select(0);
	}

	private static Color ParseHexColor(string hex, Color fallback)
	{
		try
		{
			if (!string.IsNullOrWhiteSpace(hex) && Color.HtmlIsValid(hex.Trim()))
				return Color.FromHtml(hex.Trim());
		}
		catch { }
		return fallback;
	}

	private static string EscapeBb(string s)
	{
		return (s ?? "").Replace("[", "[lb]");
	}
}