using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class TechTreeTab : VBoxContainer
{
	public Action OnBeforeMutate;
	public Action<string> OnLedgerChanged;
	public Action OnSilentSync;

	private CampaignLedger _ledger;
	private TechNodeData _selectedNode;
	private bool _editMode = false;
	private bool _allowEditing = true;
	private bool _isPopulatingInspector = false;

	// Drag state
	private TechNodeData _dragNode;
	private Vector2 _rawDragPos;
	private bool _didDrag = false;
	private bool _isPanning = false;
	private ConfirmationDialog _researchConfirmDialog;
	private TechNodeData _pendingResearchNode;

	private const float CardWidth = 210f;
	private const float CardHeight = 96f;
	private const float GridSnap = 20f;

	// Top Bar
	private Godot.Label _rpLabel;
	private Godot.Label _statusLabel;
	private Button _modeToggleBtn;
	private Button _addTechBtn;
	private Button _autoLayoutBtn;

	// Canvas
	private ScrollContainer _scroll;
	private Control _canvas;

	// Side Inspector (Edit Mode)
	private PanelContainer _inspectorPanel;
	private VBoxContainer _inspectorFields;
	private Godot.Label _inspectorHint;
	private LineEdit _nameInput;
	private LineEdit _categoryInput;
	private SpinBox _costInput;
	private CheckBox _unlockedCheck;
	private TextEdit _descInput;
	private VBoxContainer _prereqList;
	private Button _deleteTechBtn;

	public override void _Ready()
	{
		AddThemeConstantOverride("separation", 6);
		BuildTopBar();
		BuildMainArea();
		UpdateModeUI();

		_researchConfirmDialog = new ConfirmationDialog
		{
			Title = "Confirm Technology Research",
			OkButtonText = "Confirm Research"
		};
		_researchConfirmDialog.Confirmed += OnConfirmClientResearch;
		AddChild(_researchConfirmDialog);
	}

	private void BuildTopBar()
	{
		HBoxContainer topBar = new HBoxContainer();
		topBar.AddThemeConstantOverride("separation", 10);
		AddChild(topBar);

		_rpLabel = new Godot.Label { Text = "Available RP: 0" };
		_rpLabel.AddThemeFontSizeOverride("font_size", 16);
		topBar.AddChild(_rpLabel);

		_modeToggleBtn = new Button { Text = "Mode: Research (Switch to Edit)" };
		_modeToggleBtn.Pressed += () =>
		{
			_editMode = !_editMode;
			if (!_editMode) _selectedNode = null;
			UpdateModeUI();
			RedrawCanvas();
			PopulateInspector();
		};
		topBar.AddChild(_modeToggleBtn);

		_addTechBtn = new Button { Text = "+ Add Tech" };
		_addTechBtn.Pressed += OnAddTech;
		topBar.AddChild(_addTechBtn);

		_autoLayoutBtn = new Button { Text = "Auto-Layout by Category" };
		_autoLayoutBtn.Pressed += OnAutoLayout;
		topBar.AddChild(_autoLayoutBtn);

		_statusLabel = new Godot.Label
		{
			Text = "Click an available (blue) tech to research it.",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			HorizontalAlignment = HorizontalAlignment.Right
		};
		_statusLabel.AddThemeColorOverride("font_color", new Color(0.75f, 0.85f, 0.95f));
		topBar.AddChild(_statusLabel);
	}

	private void BuildMainArea()
	{
		HSplitContainer split = new HSplitContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		AddChild(split);

		// Left: Scrollable Tech Canvas
		_scroll = new ScrollContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill
		};
		split.AddChild(_scroll);

		_canvas = new Control
		{
			CustomMinimumSize = new Vector2(1800, 1200)
		};
		_canvas.Draw += OnCanvasDraw;
		_canvas.GuiInput += OnCanvasGuiInput;
		_scroll.AddChild(_canvas);

		// Right: CRUD Inspector
		_inspectorPanel = new PanelContainer
		{
			CustomMinimumSize = new Vector2(340, 0),
			SizeFlagsVertical = SizeFlags.ExpandFill
		};
		StyleBoxFlat inspBg = new StyleBoxFlat
		{
			BgColor = new Color(0.13f, 0.14f, 0.16f)
		};
		inspBg.SetContentMarginAll(10);
		_inspectorPanel.AddThemeStyleboxOverride("panel", inspBg);
		split.AddChild(_inspectorPanel);

		VBoxContainer inspRoot = new VBoxContainer();
		inspRoot.AddThemeConstantOverride("separation", 8);
		_inspectorPanel.AddChild(inspRoot);

		Godot.Label title = new Godot.Label { Text = "Tech Node Editor" };
		title.AddThemeFontSizeOverride("font_size", 16);
		inspRoot.AddChild(title);

		_inspectorHint = new Godot.Label
		{
			Text = "Select a tech card to edit, or drag cards on the canvas to arrange your trees.",
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		_inspectorHint.AddThemeColorOverride("font_color", new Color(0.7f, 0.7f, 0.7f));
		inspRoot.AddChild(_inspectorHint);

		_inspectorFields = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		_inspectorFields.AddThemeConstantOverride("separation", 6);
		inspRoot.AddChild(_inspectorFields);

		_inspectorFields.AddChild(new Godot.Label { Text = "Name:" });
		_nameInput = new LineEdit();
		_nameInput.TextChanged += (t) =>
		{
			if (_isPopulatingInspector || _selectedNode == null) return;
			_selectedNode.Name = t;
			RedrawCanvas();
			OnSilentSync?.Invoke();
		};
		_inspectorFields.AddChild(_nameInput);

		_inspectorFields.AddChild(new Godot.Label { Text = "Category:" });
		_categoryInput = new LineEdit();
		_categoryInput.TextChanged += (t) =>
		{
			if (_isPopulatingInspector || _selectedNode == null) return;
			_selectedNode.Category = t;
			
			RedrawCanvas();
			OnSilentSync?.Invoke();
		};
		_inspectorFields.AddChild(_categoryInput);

		_inspectorFields.AddChild(new Godot.Label { Text = "RP Cost:" });
		_costInput = new SpinBox { MinValue = 0, MaxValue = 999999, Rounded = true };
		_costInput.ValueChanged += (v) =>
		{
			if (_isPopulatingInspector || _selectedNode == null) return;
			_selectedNode.RpCost = (int)v;
			
			RedrawCanvas();
			OnSilentSync?.Invoke();
		};
		_inspectorFields.AddChild(_costInput);

		_unlockedCheck = new CheckBox { Text = "Unlocked (GM Override)" };
		_unlockedCheck.Toggled += (on) =>
		{
			if (_isPopulatingInspector || _selectedNode == null) return;
			OnBeforeMutate?.Invoke();
			_selectedNode.IsUnlocked = on;
			RedrawCanvas();
			OnSilentSync?.Invoke();
		};
		_inspectorFields.AddChild(_unlockedCheck);

		_inspectorFields.AddChild(new Godot.Label { Text = "Description / Notes:" });
		_descInput = new TextEdit
		{
			CustomMinimumSize = new Vector2(0, 70),
			WrapMode = TextEdit.LineWrappingMode.Boundary
		};
		_descInput.TextChanged += () =>
		{
			if (_isPopulatingInspector || _selectedNode == null) return;
			_selectedNode.Description = _descInput.Text;
			
			RedrawCanvas();
			OnSilentSync?.Invoke();
		};
		_inspectorFields.AddChild(_descInput);

		_inspectorFields.AddChild(new Godot.Label { Text = "Prerequisites (Requires ALL checked):" });
		ScrollContainer prereqScroll = new ScrollContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			CustomMinimumSize = new Vector2(0, 140),
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		_inspectorFields.AddChild(prereqScroll);

		// Margin keeps wrapped checkbox labels clear of the vertical scrollbar
		MarginContainer prereqMargin = new MarginContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		prereqMargin.AddThemeConstantOverride("margin_right", 14);
		prereqScroll.AddChild(prereqMargin);

		_prereqList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_prereqList.AddThemeConstantOverride("separation", 4);
		prereqMargin.AddChild(_prereqList);

		_deleteTechBtn = new Button { Text = "Delete Tech Node" };
		_deleteTechBtn.AddThemeColorOverride("font_color", new Color(1f, 0.45f, 0.45f));
		_deleteTechBtn.Pressed += OnDeleteSelectedTech;
		_inspectorFields.AddChild(_deleteTechBtn);
	}

	public void Refresh(CampaignLedger ledger)
	{
		_ledger = ledger;
		if (_canvas == null || _ledger == null) return;

		_ledger.TechTree ??= new List<TechNodeData>();

		if (_selectedNode != null && !_ledger.TechTree.Contains(_selectedNode))
		{
			_selectedNode = null;
		}

		_rpLabel.Text = $"Available RP: {_ledger.GlobalRP}";
		UpdateModeUI();
		RedrawCanvas();
		PopulateInspector();
	}

	public void SetGameMasterPermissions(bool isGm)
	{
		_allowEditing = isGm;
		if (!_allowEditing && _editMode)
		{
			_editMode = false;
			_selectedNode = null;
		}
		if (_modeToggleBtn != null) _modeToggleBtn.Visible = _allowEditing;
		UpdateModeUI();
		RedrawCanvas();
		PopulateInspector();
	}

	private void UpdateModeUI()
	{
		_modeToggleBtn.Text = _editMode ? "Mode: EDITING (Back to Research)" : "Mode: Research (Switch to Edit)";
		_addTechBtn.Visible = _editMode;
		_autoLayoutBtn.Visible = _editMode;
		_inspectorPanel.Visible = _editMode;

		if (_editMode)
			SetStatus("Edit Mode: Click a card to edit or drag cards to arrange.", new Color(1f, 0.85f, 0.4f));
		else
			SetStatus("Research Mode: Click a blue card to spend RP and unlock it.", new Color(0.75f, 0.85f, 0.95f));
	}

	private void SetStatus(string text, Color color)
	{
		_statusLabel.Text = text;
		_statusLabel.AddThemeColorOverride("font_color", color);
	}

	private bool ArePrerequisitesMet(TechNodeData node)
	{
		if (node.PrerequisiteIds == null || node.PrerequisiteIds.Count == 0) return true;

		foreach (string reqId in node.PrerequisiteIds)
		{
			TechNodeData req = _ledger.TechTree.FirstOrDefault(t => t.Id == reqId);
			if (req != null && !req.IsUnlocked) return false;
		}
		return true;
	}

	private void RedrawCanvas()
	{
		if (_ledger == null) return;

		foreach (Node child in _canvas.GetChildren())
		{
			_canvas.RemoveChild(child);
			child.QueueFree();
		}

		float maxX = 1600f;
		float maxY = 1000f;

		foreach (TechNodeData node in _ledger.TechTree)
		{
			PanelContainer card = CreateTechCard(node);
			_canvas.AddChild(card);

			maxX = Math.Max(maxX, node.PosX + CardWidth + 120f);
			maxY = Math.Max(maxY, node.PosY + CardHeight + 120f);
		}

		_canvas.CustomMinimumSize = new Vector2(maxX, maxY);
		_canvas.QueueRedraw();
	}

	private PanelContainer CreateTechCard(TechNodeData node)
	{
		bool prereqsMet = ArePrerequisitesMet(node);
		bool canAfford = _ledger.GlobalRP >= node.RpCost;
		bool isSelected = _editMode && _selectedNode == node;

		Color bg, border;
		string badge;

		if (node.IsUnlocked)
		{
			bg = new Color(0.11f, 0.32f, 0.17f);
			border = new Color(0.25f, 0.88f, 0.42f);
			badge = "UNLOCKED";
		}
		else if (prereqsMet && canAfford)
		{
			bg = new Color(0.13f, 0.22f, 0.34f);
			border = new Color(0.30f, 0.78f, 1.0f);
			badge = $"{node.RpCost} RP (Ready)";
		}
		else if (prereqsMet)
		{
			bg = new Color(0.19f, 0.18f, 0.15f);
			border = new Color(0.85f, 0.65f, 0.22f);
			badge = $"{node.RpCost} RP";
		}
		else
		{
			bg = new Color(0.12f, 0.12f, 0.14f);
			border = new Color(0.32f, 0.32f, 0.36f);
			badge = $"LOCKED ({node.RpCost} RP)";
		}

		if (isSelected)
		{
			border = new Color(1.0f, 0.95f, 0.45f);
		}

		StyleBoxFlat style = new StyleBoxFlat
		{
			BgColor = bg,
			BorderColor = border
		};
		style.SetBorderWidthAll(isSelected ? 3 : 2);
		style.SetCornerRadiusAll(6);
		style.SetContentMarginAll(8);

		PanelContainer card = new PanelContainer
		{
			Position = new Vector2(node.PosX, node.PosY),
			Size = new Vector2(CardWidth, CardHeight),
			CustomMinimumSize = new Vector2(CardWidth, CardHeight),
			TooltipText = string.IsNullOrWhiteSpace(node.Description) ? node.Name : $"{node.Name}\n{node.Description}"
		};
		card.AddThemeStyleboxOverride("panel", style);

		VBoxContainer box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		box.AddThemeConstantOverride("separation", 2);
		card.AddChild(box);

		Godot.Label catLbl = new Godot.Label
		{
			Text = string.IsNullOrWhiteSpace(node.Category) ? "GENERAL" : node.Category.ToUpper(),
			ClipText = true,
			MouseFilter = MouseFilterEnum.Ignore
		};
		catLbl.AddThemeFontSizeOverride("font_size", 10);
		catLbl.AddThemeColorOverride("font_color", new Color(0.7f, 0.78f, 0.85f));
		box.AddChild(catLbl);

		// Explicit minimum width + max lines prevents pre-layout height spikes
		Godot.Label nameLbl = new Godot.Label
		{
			Text = node.Name,
			CustomMinimumSize = new Vector2(CardWidth - 20f, 0),
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			MaxLinesVisible = 2,
			TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Ignore
		};
		nameLbl.AddThemeFontSizeOverride("font_size", 14);
		box.AddChild(nameLbl);

		Godot.Label costLbl = new Godot.Label
		{
			Text = badge,
			ClipText = true,
			MouseFilter = MouseFilterEnum.Ignore
		};
		costLbl.AddThemeFontSizeOverride("font_size", 12);
		costLbl.AddThemeColorOverride("font_color", node.IsUnlocked ? new Color(0.55f, 1f, 0.65f) : border);
		box.AddChild(costLbl);

		card.GuiInput += (ev) => OnCardGuiInput(ev, node, card);
		return card;
	}

	private void OnCardGuiInput(InputEvent @event, TechNodeData node, PanelContainer card)
	{
		if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
		{
			if (mb.Pressed)
			{
				_dragNode = _editMode ? node : null;
				_rawDragPos = new Vector2(node.PosX, node.PosY);
				_didDrag = false;
			}
			else
			{
				if (!_didDrag)
				{
					OnCardClicked(node);
				}
				else if (_dragNode != null)
				{
					float minX = Math.Max(_canvas.CustomMinimumSize.X, _dragNode.PosX + CardWidth + 120f);
					float minY = Math.Max(_canvas.CustomMinimumSize.Y, _dragNode.PosY + CardHeight + 120f);
					_canvas.CustomMinimumSize = new Vector2(minX, minY);

					OnSilentSync?.Invoke();
				}
				_dragNode = null;
			}
			card.AcceptEvent();
		}
		else if (@event is InputEventMouseMotion mm && _editMode && _dragNode == node)
		{
			_rawDragPos += mm.Relative;
			if ((_rawDragPos - new Vector2(node.PosX, node.PosY)).Length() > 4f)
			{
				_didDrag = true;
			}

			if (_didDrag)
			{
				float snappedX = Mathf.Max(20f, Mathf.Round(_rawDragPos.X / GridSnap) * GridSnap);
				float snappedY = Mathf.Max(20f, Mathf.Round(_rawDragPos.Y / GridSnap) * GridSnap);
				node.PosX = snappedX;
				node.PosY = snappedY;
				card.Position = new Vector2(snappedX, snappedY);
				_canvas.QueueRedraw();
			}
			card.AcceptEvent();
		}
	}

	private void OnCanvasGuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton mb && (mb.ButtonIndex == MouseButton.Middle || mb.ButtonIndex == MouseButton.Right))
		{
			_isPanning = mb.Pressed;
			_canvas.AcceptEvent();
		}
		else if (@event is InputEventMouseMotion mm && _isPanning)
		{
			if (!Input.IsMouseButtonPressed(MouseButton.Middle) && !Input.IsMouseButtonPressed(MouseButton.Right))
			{
				_isPanning = false;
				return;
			}
			_scroll.ScrollHorizontal = Math.Max(0, _scroll.ScrollHorizontal - (int)mm.Relative.X);
			_scroll.ScrollVertical = Math.Max(0, _scroll.ScrollVertical - (int)mm.Relative.Y);
			_canvas.AcceptEvent();
		}
	}

	private void OnCardClicked(TechNodeData node)
	{
		if (_editMode)
		{
			_selectedNode = node;
			RedrawCanvas();
			PopulateInspector();
			return;
		}

		// Research Mode
		if (node.IsUnlocked)
		{
			SetStatus($"{node.Name} is already unlocked.", new Color(0.55f, 1f, 0.65f));
			return;
		}

		if (!ArePrerequisitesMet(node))
		{
			var missing = node.PrerequisiteIds
				.Select(id => _ledger.TechTree.FirstOrDefault(t => t.Id == id))
				.Where(t => t != null && !t.IsUnlocked)
				.Select(t => t.Name);
			SetStatus($"Locked — requires: {string.Join(", ", missing)}", new Color(1f, 0.45f, 0.45f));
			return;
		}

		if (_ledger.GlobalRP < node.RpCost)
		{
			SetStatus($"Not enough RP for {node.Name} (need {node.RpCost}, have {_ledger.GlobalRP}).", new Color(1f, 0.78f, 0.3f));
			return;
		}

		// Commander Client -> confirm dialog before sending GM-validated RPC
		if (!_allowEditing)
		{
			if (!_ledger.AllowPlayerResearch)
			{
				SetStatus("Tech Tree unlocks are currently restricted to the Game Master.", new Color(1f, 0.75f, 0.35f));
				return;
			}

			_pendingResearchNode = node;
			int remainingRp = _ledger.GlobalRP - node.RpCost;
			_researchConfirmDialog.DialogText =
				$"Submit research order for '{node.Name}'?\n\nCost: {node.RpCost} Global RP  (Remaining: {remainingRp} RP)";
			_researchConfirmDialog.PopupCentered(new Vector2I(420, 145));
			return;
		}

		OnBeforeMutate?.Invoke();
		_ledger.GlobalRP -= node.RpCost;
		node.IsUnlocked = true;
		WarRoomUX.PlayResearchFeedback();

		SetStatus($"Researched {node.Name} (-{node.RpCost} RP)!", new Color(0.35f, 1f, 0.5f));
		OnLedgerChanged?.Invoke($"[color=lime]- Researched Tech: {node.Name} (-{node.RpCost} RP).[/color]");
	}

	private void OnConfirmClientResearch()
	{
		if (_pendingResearchNode == null) return;
		TechNodeData node = _pendingResearchNode;
		_pendingResearchNode = null;

		SetStatus($"Submitting research request for {node.Name}...", new Color(0.45f, 0.85f, 1f));
		NetworkManager.Instance?.RequestResearchTech(node.Id);
	}

	private void OnCanvasDraw()
	{
		if (_ledger == null) return;

		Vector2 cardSize = new Vector2(CardWidth, CardHeight);

		foreach (TechNodeData node in _ledger.TechTree)
		{
			if (node.PrerequisiteIds == null) continue;

			Vector2 tPos = new Vector2(node.PosX, node.PosY);
			Vector2 tCenter = tPos + cardSize * 0.5f;

			foreach (string reqId in node.PrerequisiteIds)
			{
				TechNodeData req = _ledger.TechTree.FirstOrDefault(t => t.Id == reqId);
				if (req == null) continue;

				Vector2 sPos = new Vector2(req.PosX, req.PosY);
				Vector2 sCenter = sPos + cardSize * 0.5f;
				Vector2 delta = tCenter - sCenter;

				Vector2 start, end;
				if (Mathf.Abs(delta.Y) >= Mathf.Abs(delta.X))
				{
					bool down = delta.Y >= 0;
					start = new Vector2(sCenter.X, down ? sPos.Y + CardHeight : sPos.Y);
					end = new Vector2(tCenter.X, down ? tPos.Y : tPos.Y + CardHeight);
				}
				else
				{
					bool right = delta.X >= 0;
					start = new Vector2(right ? sPos.X + CardWidth : sPos.X, sCenter.Y);
					end = new Vector2(right ? tPos.X : tPos.X + CardWidth, tCenter.Y);
				}

				Color lineColor;
				if (req.IsUnlocked && node.IsUnlocked)
					lineColor = new Color(0.25f, 0.88f, 0.42f);
				else if (req.IsUnlocked)
					lineColor = new Color(0.35f, 0.78f, 1.0f);
				else
					lineColor = new Color(0.4f, 0.42f, 0.46f);

				_canvas.DrawLine(start, end, lineColor, 2.5f, true);

				Vector2 dir = (end - start).Normalized();
				if (dir.LengthSquared() > 0.01f)
				{
					Vector2 perp = new Vector2(-dir.Y, dir.X);
					Vector2[] arrow =
					{
						end,
						end - dir * 11f + perp * 5.5f,
						end - dir * 11f - perp * 5.5f
					};
					_canvas.DrawColoredPolygon(arrow, lineColor);
				}
			}
		}
	}

	private void PopulateInspector()
	{
		bool hasSelection = _editMode && _selectedNode != null;
		_inspectorHint.Visible = !hasSelection;
		_inspectorFields.Visible = hasSelection;
		if (!hasSelection) return;

		_isPopulatingInspector = true;

		_nameInput.Text = _selectedNode.Name;
		_categoryInput.Text = _selectedNode.Category;
		_costInput.SetValueNoSignal(_selectedNode.RpCost);
		_unlockedCheck.SetPressedNoSignal(_selectedNode.IsUnlocked);
		_descInput.Text = _selectedNode.Description ?? "";

		foreach (Node child in _prereqList.GetChildren())
		{
			_prereqList.RemoveChild(child);
			child.QueueFree();
		}

		foreach (TechNodeData candidate in _ledger.TechTree.OrderBy(t => t.Category).ThenBy(t => t.Name))
		{
			if (candidate == _selectedNode) continue;

			string labelText = $"[{candidate.Category}] {candidate.Name}";
			CheckBox cb = new CheckBox
			{
				Text = labelText,
				TooltipText = labelText,
				ButtonPressed = _selectedNode.PrerequisiteIds.Contains(candidate.Id),
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
				AutowrapMode = TextServer.AutowrapMode.WordSmart
			};
			string candidateId = candidate.Id;
			cb.Toggled += (checkedOn) =>
			{
				if (_isPopulatingInspector || _selectedNode == null) return;
				if (checkedOn && !_selectedNode.PrerequisiteIds.Contains(candidateId))
					_selectedNode.PrerequisiteIds.Add(candidateId);
				else if (!checkedOn)
					_selectedNode.PrerequisiteIds.Remove(candidateId);

				RedrawCanvas();
				OnSilentSync?.Invoke();
			};
			_prereqList.AddChild(cb);
		}

		_isPopulatingInspector = false;
	}

	private void OnAddTech()
	{
		if (_ledger == null) return;

		TechNodeData newNode = new TechNodeData
		{
			Name = "New Tech",
			Category = _selectedNode != null ? _selectedNode.Category : "General",
			RpCost = 50,
			PosX = _selectedNode != null ? _selectedNode.PosX : 60f,
			PosY = _selectedNode != null ? _selectedNode.PosY + 140f : 60f
		};

		if (_selectedNode != null)
		{
			newNode.PrerequisiteIds.Add(_selectedNode.Id);
		}

		_ledger.TechTree.Add(newNode);
		_selectedNode = newNode;
		RedrawCanvas();
		OnSilentSync?.Invoke();
		PopulateInspector();
	}

	private void OnDeleteSelectedTech()
	{
		if (_ledger == null || _selectedNode == null) return;

		string removedId = _selectedNode.Id;
		_ledger.TechTree.Remove(_selectedNode);

		foreach (TechNodeData node in _ledger.TechTree)
		{
			node.PrerequisiteIds.Remove(removedId);
		}

		_selectedNode = null;
		RedrawCanvas();
		OnSilentSync?.Invoke();
		PopulateInspector();
	}

	private void OnAutoLayout()
	{
		if (_ledger == null) return;

		var groups = _ledger.TechTree
			.GroupBy(t => string.IsNullOrWhiteSpace(t.Category) ? "General" : t.Category)
			.ToList();

		int col = 0;
		foreach (var group in groups)
		{
			var ordered = group.OrderBy(GetDepth).ThenBy(t => t.RpCost).ToList();
			for (int row = 0; row < ordered.Count; row++)
			{
				ordered[row].PosX = 40f + col * 250f;
				ordered[row].PosY = 40f + row * 140f;
			}
			col++;
		}

		RedrawCanvas();
		OnSilentSync?.Invoke();
	}

	private int GetDepth(TechNodeData node)
	{
		HashSet<string> visited = new HashSet<string>();
		int Calc(TechNodeData n)
		{
			if (n == null || n.PrerequisiteIds == null || n.PrerequisiteIds.Count == 0) return 0;
			if (!visited.Add(n.Id)) return 0;
			int maxParent = 0;
			foreach (string id in n.PrerequisiteIds)
			{
				TechNodeData p = _ledger.TechTree.FirstOrDefault(t => t.Id == id);
				if (p != null) maxParent = Math.Max(maxParent, Calc(p) + 1);
			}
			return maxParent;
		}
		return Calc(node);
	}
}
