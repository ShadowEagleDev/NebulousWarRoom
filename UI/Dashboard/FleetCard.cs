using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public partial class FleetCard : PanelContainer
{
	public Action<Fleet> OnEditRequested;

	private static readonly HashSet<string> ExpandedFleets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private const int CollapsedShipLimit = 4;
	private const float CardWidth = 460f;

	private Fleet _myFleet;
	private bool _isOwnedByLocalCommander = false;

	private VBoxContainer _mainVBox;
	private Godot.Label _nameLabel;
	private Godot.Label _resourceLabel;
	private Godot.Label _fuelLabel;
	private VBoxContainer _shipRowsContainer;
	private Button _editOverlayBtn;

	private Godot.Label _towingLabel;
	private HBoxContainer _cardFooterBar;
	private Button _detailsToggleBtn;
	private Button _engineeringBtn;
	private PanelContainer _detailsDrawer;
	private RichTextLabel _detailsText;

	public override void _Ready()
	{
		CustomMinimumSize = new Vector2(CardWidth, 0);

		_mainVBox = GetNode<VBoxContainer>("VBoxContainer");
		_nameLabel = GetNode<Godot.Label>("VBoxContainer/HeaderBox/FleetNameLabel");
		_resourceLabel = GetNode<Godot.Label>("VBoxContainer/HBoxContainer/ResourceLabel");
		_fuelLabel = GetNode<Godot.Label>("VBoxContainer/HBoxContainer/FuelLabel");
		_shipRowsContainer = GetNode<VBoxContainer>("VBoxContainer/ShipRowsContainer");
		_editOverlayBtn = GetNode<Button>("EditOverlayBtn");

		if (_nameLabel.GetParent() is Control headerBox)
			headerBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;

		_nameLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		_nameLabel.HorizontalAlignment = HorizontalAlignment.Center;
		_nameLabel.ClipText = true;
		_nameLabel.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;

		_shipRowsContainer.SizeFlagsHorizontal = SizeFlags.ExpandFill;

		MoveChild(_editOverlayBtn, 0);
		SetNonButtonsMouseIgnore(_mainVBox);

		BuildDropdownUI();

		_editOverlayBtn.Pressed += () => OnEditRequested?.Invoke(_myFleet);
	}

	private void BuildDropdownUI()
	{
		_towingLabel = new Godot.Label
		{
			Name = "TowingLabel",
			Visible = false,
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			MouseFilter = MouseFilterEnum.Ignore
		};
		_towingLabel.AddThemeFontSizeOverride("font_size", 11);
		_towingLabel.AddThemeColorOverride("font_color", new Color(1f, 0.78f, 0.30f));
		_mainVBox.AddChild(_towingLabel);
		_mainVBox.MoveChild(_towingLabel, _shipRowsContainer.GetIndex());

		_cardFooterBar = new HBoxContainer
		{
			Name = "CardFooterBar",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Ignore
		};
		_cardFooterBar.AddThemeConstantOverride("separation", 6);
		_mainVBox.AddChild(_cardFooterBar);

		_detailsToggleBtn = new Button
		{
			Name = "DetailsToggleBtn",
			Visible = false,
			Alignment = HorizontalAlignment.Left,
			MouseFilter = MouseFilterEnum.Stop,
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		_detailsToggleBtn.AddThemeFontSizeOverride("font_size", 12);
		_detailsToggleBtn.Pressed += OnToggleExpanded;
		_cardFooterBar.AddChild(_detailsToggleBtn);

		_engineeringBtn = new Button
		{
			Name = "EngineeringBtn",
			Text = "⚙ Engineering",
			Visible = false,
			MouseFilter = MouseFilterEnum.Stop,
			SizeFlagsHorizontal = SizeFlags.ShrinkEnd
		};
		_engineeringBtn.AddThemeFontSizeOverride("font_size", 12);
		_engineeringBtn.Pressed += () =>
		{
			if (_myFleet != null)
				FleetEngineeringModal.RequestOpen?.Invoke(_myFleet, _isOwnedByLocalCommander);
		};
		_cardFooterBar.AddChild(_engineeringBtn);

		_detailsDrawer = new PanelContainer
		{
			Name = "DetailsDrawer",
			Visible = false,
			MouseFilter = MouseFilterEnum.Ignore,
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};

		StyleBoxFlat drawerStyle = new StyleBoxFlat
		{
			BgColor = new Color(0.03f, 0.045f, 0.075f, 0.85f),
			BorderColor = new Color(0.22f, 0.36f, 0.50f, 0.55f),
			ContentMarginLeft = 8,
			ContentMarginRight = 8,
			ContentMarginTop = 6,
			ContentMarginBottom = 6
		};
		drawerStyle.SetBorderWidthAll(1);
		drawerStyle.SetCornerRadiusAll(4);
		_detailsDrawer.AddThemeStyleboxOverride("panel", drawerStyle);

		_detailsText = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = true,
			ScrollActive = false,
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			CustomMinimumSize = new Vector2(CardWidth - 44f, 0),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Ignore
		};
		_detailsText.AddThemeFontSizeOverride("normal_font_size", 12);
		_detailsText.AddThemeFontSizeOverride("bold_font_size", 12);

		_detailsDrawer.AddChild(_detailsText);
		_mainVBox.AddChild(_detailsDrawer);
	}

	private void OnToggleExpanded()
	{
		if (_myFleet == null) return;

		string key = _myFleet.Name ?? "";
		if (!ExpandedFleets.Add(key))
		{
			ExpandedFleets.Remove(key);
		}

		RenderCardContents();
	}

	public void SetupCard(Fleet fleetData, bool isOwnedByLocalCommander = false)
	{
		_myFleet = fleetData;
		_isOwnedByLocalCommander = isOwnedByLocalCommander;
		RenderCardContents();
	}

	private void RenderCardContents()
	{
		if (_myFleet == null) return;

		string ownerTag = string.IsNullOrWhiteSpace(_myFleet.Owner) || _myFleet.Owner == "Unassigned"
			? ""
			: $"  [{_myFleet.Owner}]";

		_nameLabel.Text = _isOwnedByLocalCommander
			? $"★ {_myFleet.Name}{ownerTag}"
			: $"{_myFleet.Name}{ownerTag}";

		if (_isOwnedByLocalCommander)
		{
			_nameLabel.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
			_editOverlayBtn.TooltipText = "Click card to update ship loadout / ammo notes";
		}
		else
		{
			_nameLabel.RemoveThemeColorOverride("font_color");
			_editOverlayBtn.TooltipText = "";
		}

		_resourceLabel.Text = $"Min: {_myFleet.TotalMinerals} | Gas: {_myFleet.TotalGas} | Comp: {_myFleet.TotalComponents}";
		_fuelLabel.Text = $"Fuel: {_myFleet.TotalFuel}";

		int towCount = _myFleet.TowedWreckNames?.Count ?? 0;
		if (towCount > 0)
		{
			_towingLabel.Text = $"⚓ TOWING: {string.Join(", ", _myFleet.TowedWreckNames)}";
			_towingLabel.Visible = true;
		}
		else
		{
			_towingLabel.Visible = false;
		}

		int totalShips = _myFleet.Ships.Count;
		int shipsWithDetails = _myFleet.Ships.Count(HasDetailedLoadout);
		bool hasAttention = _myFleet.Ships.Any(s =>
			(!string.IsNullOrWhiteSpace(s.WreckStatus) && !s.WreckStatus.Equals("Operational", StringComparison.OrdinalIgnoreCase)) ||
			(s.DamagedParts != null && s.DamagedParts.Count > 0));

		_engineeringBtn.Visible = totalShips > 0;
		_engineeringBtn.Text = hasAttention ? "⚙ Repairs!" : "⚙ Engineering";
		_engineeringBtn.AddThemeColorOverride("font_color",
			hasAttention ? new Color(1f, 0.80f, 0.30f) : new Color(0.76f, 0.86f, 0.96f));

		bool isBigFleet = totalShips > CollapsedShipLimit;
		bool needsDropdown = isBigFleet || shipsWithDetails > 0;
		bool isExpanded = needsDropdown && ExpandedFleets.Contains(_myFleet.Name ?? "");

		foreach (Node child in _shipRowsContainer.GetChildren())
		{
			_shipRowsContainer.RemoveChild(child);
			child.QueueFree();
		}

		int visibleCount = isExpanded ? totalShips : Math.Min(totalShips, CollapsedShipLimit);
		for (int i = 0; i < visibleCount; i++)
		{
			_shipRowsContainer.AddChild(BuildCompactShipRow(_myFleet.Ships[i]));
		}

		_detailsToggleBtn.Visible = needsDropdown;
		if (!needsDropdown)
		{
			_detailsDrawer.Visible = false;
			return;
		}

		int hiddenShips = Math.Max(0, totalShips - visibleCount);
		if (isExpanded)
		{
			_detailsToggleBtn.Text = shipsWithDetails > 0
				? $"▼ Hide Fleet Details ({totalShips} ships)"
				: $"▼ Collapse Roster ({totalShips} ships)";
			_detailsToggleBtn.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
		}
		else
		{
			List<string> summaryBits = new List<string>();
			if (hiddenShips > 0) summaryBits.Add($"+{hiddenShips} more ships");
			if (shipsWithDetails > 0) summaryBits.Add($"{shipsWithDetails} loadout/air-wing");

			_detailsToggleBtn.Text = $"▶ Fleet Details ({string.Join(", ", summaryBits)})";
			_detailsToggleBtn.AddThemeColorOverride("font_color", new Color(0.75f, 0.86f, 0.96f));
		}

		if (isExpanded && shipsWithDetails > 0)
		{
			_detailsText.Text = BuildFormattedLoadouts(_myFleet.Ships);
			_detailsDrawer.Visible = true;
		}
		else
		{
			_detailsDrawer.Visible = false;
		}
	}

	private static HBoxContainer BuildCompactShipRow(Ship ship)
	{
		HBoxContainer row = new HBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Ignore
		};
		row.AddThemeConstantOverride("separation", 8);

		Godot.Label nameLbl = new Godot.Label
		{
			Text = $"↳ {ship.Name}",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			ClipText = true,
			TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
			MouseFilter = MouseFilterEnum.Ignore
		};
		row.AddChild(nameLbl);

		string wreck = ship.WreckStatus ?? "Operational";
		string status = ship.DamageStatus ?? "Operational";
		if (!wreck.Equals("Operational", StringComparison.OrdinalIgnoreCase) || !status.Equals("Operational", StringComparison.OrdinalIgnoreCase))
		{
			string tag;
			Color col;
			if (wreck.Equals("Annihilated", StringComparison.OrdinalIgnoreCase))
			{
				tag = "[ANNIHILATED]";
				col = new Color(1f, 0.28f, 0.28f);
			}
			else if (wreck.Equals("Wreck", StringComparison.OrdinalIgnoreCase) || status.Contains("Destroyed", StringComparison.OrdinalIgnoreCase))
			{
				tag = "[WRECK]";
				col = new Color(1f, 0.45f, 0.35f);
			}
			else if (wreck.Equals("Towed", StringComparison.OrdinalIgnoreCase))
			{
				tag = "[TOWED]";
				col = new Color(1f, 0.72f, 0.28f);
			}
			else
			{
				tag = "[DMG]";
				col = new Color(1f, 0.80f, 0.30f);
			}

			Godot.Label dmgLbl = new Godot.Label
			{
				Text = tag,
				TooltipText = status,
				SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
				MouseFilter = MouseFilterEnum.Ignore
			};
			dmgLbl.AddThemeColorOverride("font_color", col);
			row.AddChild(dmgLbl);
		}
		else if (ship.IsReplenishmentVessel)
		{
			Godot.Label tendLbl = new Godot.Label
			{
				Text = ship.IsVirtualOffMap ? "[AUX-OFFMAP]" : "[TENDER]",
				TooltipText = $"Replenishment Vessel — Tender Restores: {ship.TenderRestorePool}",
				SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
				MouseFilter = MouseFilterEnum.Ignore
			};
			tendLbl.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
			row.AddChild(tendLbl);
		}

		Godot.Label classLbl = new Godot.Label
		{
			Text = $"[{ship.ShipClass}]",
			SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
			MouseFilter = MouseFilterEnum.Ignore
		};
		classLbl.AddThemeColorOverride("font_color", new Color(0.68f, 0.80f, 0.92f));

		Godot.Label cargoLbl = new Godot.Label
		{
			Text = $"M:{ship.Minerals} G:{ship.Gas} C:{ship.Components} F:{ship.Fuel}",
			SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
			MouseFilter = MouseFilterEnum.Ignore
		};
		cargoLbl.AddThemeColorOverride("font_color", new Color(0.78f, 0.84f, 0.90f));

		row.AddChild(classLbl);
		row.AddChild(cargoLbl);
		return row;
	}

	private static bool HasDetailedLoadout(Ship ship)
	{
		if (ship == null) return false;
		bool hasNotes = !string.IsNullOrWhiteSpace(ship.AmmoLoad) &&
						!ship.AmmoLoad.Trim().Equals("Standard", StringComparison.OrdinalIgnoreCase);
		bool hasDamage = (ship.DamagedParts != null && ship.DamagedParts.Count > 0) ||
						 (!string.IsNullOrWhiteSpace(ship.WreckStatus) && !ship.WreckStatus.Equals("Operational", StringComparison.OrdinalIgnoreCase));
		return hasNotes || hasDamage;
	}

	private static string BuildFormattedLoadouts(List<Ship> ships)
	{
		StringBuilder sb = new StringBuilder();
		bool first = true;

		foreach (Ship ship in ships)
		{
			if (!HasDetailedLoadout(ship)) continue;
			if (!first) sb.AppendLine();
			first = false;

			sb.AppendLine($"[b][color=#d8ecff]{ship.Name}[/color][/b] [color=#88a2bc][{ship.ShipClass}][/color]");

			if (ship.DamagedParts != null && ship.DamagedParts.Count > 0)
			{
				string structText = ship.MaxStructureHP > 0f
					? $"{Math.Round(100f * ship.StructureHP / ship.MaxStructureHP)}% Hull"
					: $"Struct {ship.StructureHP:0}";
				string restoreText = ship.FieldRestoresCapacity > 0
					? $", Restores {ship.FieldRestoresAvailable}/{ship.FieldRestoresCapacity}"
					: "";
				var topParts = ship.DamagedParts.Take(6).Select(p =>
					p.Destroyed
						? $"[color=#ff6666]{p.DisplayName} (DESTR)[/color]"
						: $"[color=#ffbb44]{p.DisplayName} ({p.HP:0}/{p.EstimatedMaxHP:0})[/color]");
				string more = ship.DamagedParts.Count > 6 ? $" (+{ship.DamagedParts.Count - 6} more)" : "";
				sb.AppendLine($"  [color=#ffaa55]• {ship.WreckStatus} ({structText}{restoreText}):[/color] {string.Join(", ", topParts)}{more}");
			}

			string[] segments = ship.AmmoLoad.Split('|', StringSplitOptions.RemoveEmptyEntries);
			foreach (string rawSeg in segments)
			{
				string seg = rawSeg.Trim();
				if (string.IsNullOrEmpty(seg)) continue;

				if (seg.StartsWith("Craft", StringComparison.OrdinalIgnoreCase))
					sb.AppendLine($"  [color=#ffcc55]• {seg}[/color]");
				else if (seg.StartsWith("Ammo:", StringComparison.OrdinalIgnoreCase))
					sb.AppendLine($"  [color=#95b8d8]• {seg}[/color]");
				else
					sb.AppendLine($"  [color=#c0d4e6]• {seg}[/color]");
			}
		}

		return sb.ToString().TrimEnd();
	}

	private static void SetNonButtonsMouseIgnore(Node node)
	{
		if (node is BaseButton) return;
		if (node is Control ctrl)
			ctrl.MouseFilter = MouseFilterEnum.Ignore;

		foreach (Node child in node.GetChildren())
		{
			SetNonButtonsMouseIgnore(child);
		}
	}
}
