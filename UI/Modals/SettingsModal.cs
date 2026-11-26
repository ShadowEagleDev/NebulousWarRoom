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
			ClassName = newName, MaxMinerals = 100, MaxGas = 100, MaxComponents = 100, MaxFuel = 100 
		});
		
		_newClassNameInput.Text = ""; 
		RedrawRows(); 
	}

	public void SetupModal(List<ShipClassDef> originalClasses)
	{
		// Deep Clone the ENTIRE list of rules so we can cancel safely!
		string json = JsonSerializer.Serialize(originalClasses);
		_workingClasses = JsonSerializer.Deserialize<List<ShipClassDef>>(json);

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
			ClassEditRow newRow = _classRowScene.Instantiate<ClassEditRow>();
			_classesContainer.AddChild(newRow);
			
			newRow.OnDeleteRequested += (classToDelete) =>
			{
				_workingClasses.Remove(classToDelete);
				RedrawRows(); 
			};

			newRow.SetupRow(classDef);
		}
	}
}
