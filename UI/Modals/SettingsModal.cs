using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

public partial class SettingsModal : ColorRect
{
	// Shouts the ENTIRE updated list back to the dashboard!
	public Action<List<ShipClassDef>> OnSaveRequested; 
	public Action OnCancelRequested;

	private List<ShipClassDef> _workingClasses; 
	private PackedScene _classRowScene = GD.Load<PackedScene>(ScenePaths.ClassEditRow);

	private PanelContainer _windowNode;
	private VBoxContainer _classesContainer;
	
	private LineEdit _newClassNameInput;
	private Button _addClassBtn;
	
	private Button _cancelBtn;
	private Button _saveBtn;
	private bool _isDragging = false;

	public override void _Ready()
	{
		_windowNode = GetNode<PanelContainer>("Window");
		_classesContainer = GetNode<VBoxContainer>("Window/VBoxContainer/ScrollContainer/ClassesContainer");
		
		_newClassNameInput = GetNode<LineEdit>("Window/VBoxContainer/AddModuleBox/NewClassName"); // Check your path!
		_addClassBtn = GetNode<Button>("Window/VBoxContainer/AddModuleBox/AddClassBtn");

		_cancelBtn = GetNode<Button>("Window/VBoxContainer/BottomButtons/CancelBtn");
		_saveBtn = GetNode<Button>("Window/VBoxContainer/BottomButtons/SaveBtn");

		_windowNode.GuiInput += OnWindowGuiInput;
		
		_addClassBtn.Pressed += OnAddClass;
		_cancelBtn.Pressed += () => OnCancelRequested?.Invoke();
		_saveBtn.Pressed += () => OnSaveRequested?.Invoke(_workingClasses);
	}

	private void OnWindowGuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
			_isDragging = mb.Pressed;
		else if (@event is InputEventMouseMotion mm && _isDragging)
			_windowNode.Position += mm.Relative; 
	}

	private void OnAddClass()
	{
		string newName = _newClassNameInput.Text.Trim();
		if (string.IsNullOrEmpty(newName)) return;

		// Create a default ship class
		_workingClasses.Add(new ShipClassDef
		{
			ClassName = newName,
			MaxMinerals = 100,
			MaxGas = 100,
			MaxComponents = 100,
			MaxFuel = 100,
			ScavengeMultiplier = EngineeringMath.GetDefaultScavengeMultiplier(newName)
		});
		
		_newClassNameInput.Text = ""; 
		RedrawRows(); 
	}

	public void SetupModal(List<ShipClassDef> originalClasses)
	{
		// Deep Clone the ENTIRE list of rules so we can cancel safely!
		string json = JsonSerializer.Serialize(originalClasses);
		_workingClasses = JsonSerializer.Deserialize<List<ShipClassDef>>(json);

		foreach (var def in _workingClasses)
		{
			if (def.ScavengeMultiplier <= 0.01f)
				def.ScavengeMultiplier = EngineeringMath.GetDefaultScavengeMultiplier(def.ClassName);
		}

		Vector2 screenSize = GetViewportRect().Size;
		_windowNode.Position = new Vector2((screenSize.X - 650) / 2, (screenSize.Y - 500) / 2);

		RedrawRows();
	}

	private void RedrawRows()
	{
		foreach (Node child in _classesContainer.GetChildren())
		{
			_classesContainer.RemoveChild(child);
			child.QueueFree();
		}

		foreach (var classDef in _workingClasses)
		{
			ShipClassDef localDef = classDef;
			VBoxContainer block = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			block.AddThemeConstantOverride("separation", 3);
			_classesContainer.AddChild(block);

			ClassEditRow newRow = _classRowScene.Instantiate<ClassEditRow>();
			block.AddChild(newRow);
			
			newRow.OnDeleteRequested += (classToDelete) =>
			{
				_workingClasses.Remove(classToDelete);
				RedrawRows(); 
			};

			newRow.SetupRow(localDef);

			// Rule extension row: Scavenge Multiplier + Replenishment Vessel / Tender capabilities
			HBoxContainer ruleRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			ruleRow.AddThemeConstantOverride("separation", 8);

			Godot.Label scavLbl = new Godot.Label { Text = "  ↳ Scav Mult:" };
			scavLbl.AddThemeFontSizeOverride("font_size", 12);
			scavLbl.AddThemeColorOverride("font_color", new Color(0.68f, 0.78f, 0.88f));
			ruleRow.AddChild(scavLbl);

			SpinBox scavSpin = new SpinBox
			{
				MinValue = 0.1,
				MaxValue = 6.0,
				Step = 0.05,
				Suffix = "x",
				Value = localDef.ScavengeMultiplier > 0.01f ? localDef.ScavengeMultiplier : EngineeringMath.GetDefaultScavengeMultiplier(localDef.ClassName),
				CustomMinimumSize = new Vector2(88, 0)
			};
			scavSpin.ValueChanged += (val) => localDef.ScavengeMultiplier = (float)val;
			ruleRow.AddChild(scavSpin);

			CheckBox tenderChk = new CheckBox
			{
				Text = "Tender / Aux",
				ButtonPressed = localDef.IsReplenishmentVessel,
				TooltipText = "Replenishment vessel: acts as a mobile field-repair tender for its fleet"
			};
			CheckBox offMapChk = new CheckBox
			{
				Text = "Off-Map",
				ButtonPressed = localDef.IsVirtualOffMap,
				TooltipText = "Virtual logistics vessel tracked in War Room without spawning in tactical battles"
			};
			SpinBox restSpin = new SpinBox
			{
				Prefix = "Restores: ",
				MinValue = 0,
				MaxValue = 200,
				Rounded = true,
				Value = localDef.DefaultTenderRestores,
				CustomMinimumSize = new Vector2(120, 0),
				Editable = localDef.IsReplenishmentVessel,
				TooltipText = "Default Tender Restore capacity (0 = use Campaign Rules default)"
			};

			tenderChk.Toggled += (on) =>
			{
				localDef.IsReplenishmentVessel = on;
				restSpin.Editable = on;
			};
			offMapChk.Toggled += (on) => localDef.IsVirtualOffMap = on;
			restSpin.ValueChanged += (val) => localDef.DefaultTenderRestores = (int)val;

			ruleRow.AddChild(tenderChk);
			ruleRow.AddChild(offMapChk);
			ruleRow.AddChild(restSpin);

			block.AddChild(ruleRow);
			block.AddChild(new HSeparator());
		}
	}
}
