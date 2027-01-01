using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class UnknownClassResolverModal : ColorRect
{
	// Static hook so DashboardUI (SaveEditor imports) and FleetEditorModal (+ Append .fleet) share one resolver
	public static Action<List<Ship>, Action> RequestResolve;

	private CampaignLedger _ledger;
	private Action<int, int> _onCompleted;
	private VBoxContainer _rowsBox;
	private Godot.Label _summaryLabel;

	private class PendingClassEntry
	{
		public string RawClassName;
		public List<Ship> Ships = new List<Ship>();
		public OptionButton ModeSelector;      // 0 = Assign Existing, 1 = Add to Ruleset
		public OptionButton ExistingSelector;
		public Control NewClassBox;
		public LineEdit NewNameEdit;
		public SpinBox MaxMin, MaxGas, MaxComp, MaxFuel, ScavMult;
		public CheckBox IsTender, IsOffMap;
		public SpinBox TenderRestores;
	}

	private readonly List<PendingClassEntry> _entries = new List<PendingClassEntry>();

	public override void _Ready()
	{
		Name = "UnknownClassResolverModal";
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		Color = new Color(0.01f, 0.015f, 0.025f, 0.82f);
		MouseFilter = MouseFilterEnum.Stop;
		Visible = false;
		ZIndex = 55;

		BuildUI();
	}

	private void BuildUI()
	{
		CenterContainer center = new CenterContainer();
		center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(center);

		PanelContainer win = new PanelContainer { CustomMinimumSize = new Vector2(820, 480) };
		center.AddChild(win);

		VBoxContainer root = new VBoxContainer();
		root.AddThemeConstantOverride("separation", 10);
		win.AddChild(root);

		Godot.Label title = new Godot.Label
		{
			Text = "UNMAPPED SHIP CLASS DETECTED",
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		title.AddThemeFontSizeOverride("font_size", 18);
		title.AddThemeColorOverride("font_color", new Color(1f, 0.80f, 0.32f));
		root.AddChild(title);

		_summaryLabel = new Godot.Label
		{
			Text = "One or more imported ships use a class not found in your Campaign Ruleset. Assign each to an existing class or add it as a new rule.",
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		_summaryLabel.AddThemeFontSizeOverride("font_size", 12);
		_summaryLabel.AddThemeColorOverride("font_color", new Color(0.76f, 0.84f, 0.92f));
		root.AddChild(_summaryLabel);

		root.AddChild(new HSeparator());

		ScrollContainer scroll = new ScrollContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		root.AddChild(scroll);

		_rowsBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_rowsBox.AddThemeConstantOverride("separation", 10);
		scroll.AddChild(_rowsBox);

		HBoxContainer footer = new HBoxContainer();
		footer.AddThemeConstantOverride("separation", 8);
		footer.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

		Button skipBtn = new Button { Text = "Keep Unmapped", CustomMinimumSize = new Vector2(140, 34) };
		skipBtn.Pressed += () =>
		{
			Visible = false;
			_onCompleted?.Invoke(0, 0);
		};
		footer.AddChild(skipBtn);

		Button applyBtn = new Button { Text = "Apply Class Rules", CustomMinimumSize = new Vector2(170, 34) };
		applyBtn.AddThemeColorOverride("font_color", new Color(0.45f, 1f, 0.62f));
		applyBtn.Pressed += OnApply;
		footer.AddChild(applyBtn);

		root.AddChild(footer);
	}

	public void OpenIfNeeded(List<Ship> importedShips, CampaignLedger ledger, Action<int, int> onCompleted)
	{
		if (importedShips == null || importedShips.Count == 0 || ledger == null)
		{
			onCompleted?.Invoke(0, 0);
			return;
		}

		HashSet<string> knownClasses = new HashSet<string>(
			(ledger.ShipClasses ?? new List<ShipClassDef>())
				.Where(c => !string.IsNullOrWhiteSpace(c.ClassName))
				.Select(c => c.ClassName.Trim()),
			StringComparer.OrdinalIgnoreCase);

		var unknownGroups = importedShips
			.Where(s => !string.IsNullOrWhiteSpace(s.ShipClass) && !knownClasses.Contains(s.ShipClass.Trim()))
			.GroupBy(s => s.ShipClass.Trim(), StringComparer.OrdinalIgnoreCase)
			.ToList();

		if (unknownGroups.Count == 0)
		{
			onCompleted?.Invoke(0, 0);
			return;
		}

		_ledger = ledger;
		_onCompleted = onCompleted;
		_entries.Clear();
		foreach (Node c in _rowsBox.GetChildren()) c.QueueFree();

		bool hasExisting = ledger.ShipClasses != null && ledger.ShipClasses.Count > 0;

		foreach (var group in unknownGroups)
		{
			PendingClassEntry entry = new PendingClassEntry
			{
				RawClassName = group.Key,
				Ships = group.ToList()
			};

			PanelContainer card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			VBoxContainer cardBox = new VBoxContainer();
			cardBox.AddThemeConstantOverride("separation", 6);
			card.AddChild(cardBox);

			string shipNames = string.Join(", ", entry.Ships.Take(4).Select(s => s.Name));
			if (entry.Ships.Count > 4) shipNames += $" (+{entry.Ships.Count - 4} more)";

			Godot.Label hdr = new Godot.Label
			{
				Text = $"Unknown Class: [{entry.RawClassName}]   —   Affects {entry.Ships.Count} ship(s): {shipNames}",
				AutowrapMode = TextServer.AutowrapMode.WordSmart
			};
			hdr.AddThemeColorOverride("font_color", WarRoomUX.PrimaryColor);
			cardBox.AddChild(hdr);

			HBoxContainer modeRow = new HBoxContainer();
			modeRow.AddThemeConstantOverride("separation", 8);

			modeRow.AddChild(new Godot.Label { Text = "Action:" });
			entry.ModeSelector = new OptionButton { CustomMinimumSize = new Vector2(210, 0) };
			entry.ModeSelector.AddItem("Assign to Existing Class");
			entry.ModeSelector.AddItem("Add New Class to Ruleset");
			if (!hasExisting)
			{
				entry.ModeSelector.SetItemDisabled(0, true);
				entry.ModeSelector.Select(1);
			}
			else
			{
				entry.ModeSelector.Select(0);
			}
			modeRow.AddChild(entry.ModeSelector);

			entry.ExistingSelector = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			if (hasExisting)
			{
				int bestIdx = 0;
				for (int i = 0; i < ledger.ShipClasses.Count; i++)
				{
					string cn = ledger.ShipClasses[i].ClassName;
					entry.ExistingSelector.AddItem(cn);
					if (entry.RawClassName.Contains(cn, StringComparison.OrdinalIgnoreCase))
						bestIdx = i;
				}
				entry.ExistingSelector.Select(bestIdx);
			}
			modeRow.AddChild(entry.ExistingSelector);
			cardBox.AddChild(modeRow);

			// Inline New Class definition panel
			VBoxContainer newBox = new VBoxContainer { Visible = !hasExisting };
			newBox.AddThemeConstantOverride("separation", 6);
			entry.NewClassBox = newBox;

			HBoxContainer r1 = new HBoxContainer();
			r1.AddThemeConstantOverride("separation", 6);
			r1.AddChild(new Godot.Label { Text = "Rule Name:" });
			entry.NewNameEdit = new LineEdit { Text = entry.RawClassName, CustomMinimumSize = new Vector2(150, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };
			entry.MaxMin = MakeCapSpin("M: ", 100);
			entry.MaxGas = MakeCapSpin("G: ", 100);
			entry.MaxComp = MakeCapSpin("C: ", 100);
			entry.MaxFuel = MakeCapSpin("F: ", 100);
			r1.AddChild(entry.NewNameEdit);
			r1.AddChild(entry.MaxMin);
			r1.AddChild(entry.MaxGas);
			r1.AddChild(entry.MaxComp);
			r1.AddChild(entry.MaxFuel);
			newBox.AddChild(r1);

			HBoxContainer r2 = new HBoxContainer();
			r2.AddThemeConstantOverride("separation", 8);
			r2.AddChild(new Godot.Label { Text = "Scav Mult:" });
			entry.ScavMult = new SpinBox
			{
				MinValue = 0.1,
				MaxValue = 6.0,
				Step = 0.05,
				Suffix = "x",
				Value = EngineeringMath.GetDefaultScavengeMultiplier(entry.RawClassName),
				CustomMinimumSize = new Vector2(90, 0)
			};
			entry.IsTender = new CheckBox { Text = "Tender / Aux" };
			entry.IsOffMap = new CheckBox { Text = "Off-Map" };
			entry.TenderRestores = new SpinBox
			{
				Prefix = "Restores: ",
				MinValue = 0,
				MaxValue = 200,
				Rounded = true,
				Value = 0,
				Editable = false,
				CustomMinimumSize = new Vector2(125, 0)
			};
			entry.IsTender.Toggled += (on) => entry.TenderRestores.Editable = on;

			r2.AddChild(entry.ScavMult);
			r2.AddChild(entry.IsTender);
			r2.AddChild(entry.IsOffMap);
			r2.AddChild(entry.TenderRestores);
			newBox.AddChild(r2);

			cardBox.AddChild(newBox);

			PendingClassEntry localEntry = entry;
			entry.ModeSelector.ItemSelected += (idx) =>
			{
				bool addNew = (int)idx == 1;
				localEntry.ExistingSelector.Visible = !addNew;
				localEntry.NewClassBox.Visible = addNew;
			};
			entry.ExistingSelector.Visible = hasExisting;

			_entries.Add(entry);
			_rowsBox.AddChild(card);
		}

		Visible = true;
		WarRoomUX.PlayNotifyFeedback();
	}

	private static SpinBox MakeCapSpin(string prefix, int defaultVal)
	{
		return new SpinBox
		{
			Prefix = prefix,
			MinValue = 0,
			MaxValue = 99999,
			Step = 10,
			Rounded = true,
			Value = defaultVal,
			CustomMinimumSize = new Vector2(92, 0)
		};
	}

	private void OnApply()
	{
		int addedClasses = 0;
		int reassignedShips = 0;
		int defaultTenderCap = _ledger.Rules?.DefaultTenderRestoreCapacity ?? 12;

		foreach (PendingClassEntry entry in _entries)
		{
			ShipClassDef chosenDef = null;

			if (entry.ModeSelector.Selected == 1)
			{
				string newName = string.IsNullOrWhiteSpace(entry.NewNameEdit.Text)
					? entry.RawClassName
					: entry.NewNameEdit.Text.Trim();

				chosenDef = _ledger.ShipClasses.FirstOrDefault(c =>
					c.ClassName != null && c.ClassName.Equals(newName, StringComparison.OrdinalIgnoreCase));

				if (chosenDef == null)
				{
					chosenDef = new ShipClassDef
					{
						ClassName = newName,
						MaxMinerals = (int)entry.MaxMin.Value,
						MaxGas = (int)entry.MaxGas.Value,
						MaxComponents = (int)entry.MaxComp.Value,
						MaxFuel = (int)entry.MaxFuel.Value,
						ScavengeMultiplier = (float)entry.ScavMult.Value,
						IsReplenishmentVessel = entry.IsTender.ButtonPressed,
						IsVirtualOffMap = entry.IsOffMap.ButtonPressed,
						DefaultTenderRestores = (int)entry.TenderRestores.Value
					};
					_ledger.ShipClasses.Add(chosenDef);
					addedClasses++;
				}
			}
			else if (entry.ExistingSelector.Selected >= 0 && entry.ExistingSelector.Selected < _ledger.ShipClasses.Count)
			{
				chosenDef = _ledger.ShipClasses[entry.ExistingSelector.Selected];
			}

			if (chosenDef == null) continue;

			foreach (Ship sh in entry.Ships)
			{
				sh.ShipClass = chosenDef.ClassName;
				if (chosenDef.IsReplenishmentVessel && !sh.IsReplenishmentVessel)
				{
					int cap = chosenDef.DefaultTenderRestores > 0 ? chosenDef.DefaultTenderRestores : defaultTenderCap;
					sh.IsReplenishmentVessel = true;
					sh.IsVirtualOffMap = chosenDef.IsVirtualOffMap;
					sh.TenderRestoreCapacity = cap;
					sh.TenderRestorePool = cap;
				}
				reassignedShips++;
			}
		}

		Visible = false;
		WarRoomUX.PlayConfirmFeedback();
		_onCompleted?.Invoke(addedClasses, reassignedShips);
	}
}