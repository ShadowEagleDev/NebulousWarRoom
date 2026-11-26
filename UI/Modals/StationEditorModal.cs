using Godot;
using System;
using System.Text.Json;

public partial class StationEditorModal : ColorRect
{
	public Action<Station, Station> OnSaveRequested; 
	public Action<Station> OnDeleteStationRequested;
	public Action OnCancelRequested;

	private Station _originalStation;
	private Station _workingStation; 

	private PackedScene _moduleRowScene = GD.Load<PackedScene>(ScenePaths.ModuleEditRow);

	private PanelContainer _windowNode;
	private LineEdit _stationNameInput;
	private VBoxContainer _modulesContainer;

	private LineEdit _newModuleNameInput;
	private OptionButton _newModuleTypeSelector;
	private Button _addModuleBtn;

	private Button _deleteStationBtn;
	private Button _cancelBtn;
	private Button _saveBtn;

	// --- INVENTORY SPINBOXES ---
	private SpinBox _minStore, _gasStore, _compStore, _fuelStore;

	private bool _isDragging = false;

	public override void _Ready()
	{
		_windowNode = GetNode<PanelContainer>("Window");
		_stationNameInput = GetNode<LineEdit>("Window/VBoxContainer/StationNameInput"); 
		_modulesContainer = GetNode<VBoxContainer>("Window/VBoxContainer/ScrollContainer/ModulesContainer"); 
		
		_newModuleNameInput = GetNode<LineEdit>("Window/VBoxContainer/AddModuleBox/NewModuleName");
		_newModuleTypeSelector = GetNode<OptionButton>("Window/VBoxContainer/AddModuleBox/NewModuleType");
		_addModuleBtn = GetNode<Button>("Window/VBoxContainer/AddModuleBox/AddModuleBtn");

		_deleteStationBtn = GetNode<Button>("Window/VBoxContainer/BottomButtons/DeleteStationBtn"); 
		_cancelBtn = GetNode<Button>("Window/VBoxContainer/BottomButtons/CancelBtn");
		_saveBtn = GetNode<Button>("Window/VBoxContainer/BottomButtons/SaveBtn");

		// GRAB THE INVENTORY NODES
		_minStore = GetNode<SpinBox>("Window/VBoxContainer/InventoryGrid/MinStore");
		_gasStore = GetNode<SpinBox>("Window/VBoxContainer/InventoryGrid/GasStore");
		_compStore = GetNode<SpinBox>("Window/VBoxContainer/InventoryGrid/CompStore");
		_fuelStore = GetNode<SpinBox>("Window/VBoxContainer/InventoryGrid/FuelStore");

		// Force ceilings open!
		_minStore.MaxValue = 999999; 
		_gasStore.MaxValue = 999999; 
		_compStore.MaxValue = 999999; 
		_fuelStore.MaxValue = 999999;

		_windowNode.GuiInput += OnWindowGuiInput;
		
		// Bind text/values directly to the clone
		_stationNameInput.TextChanged += (newText) => _workingStation.Name = newText;
		_minStore.ValueChanged += (val) => _workingStation.StoredMinerals = (int)val;
		_gasStore.ValueChanged += (val) => _workingStation.StoredGas = (int)val;
		_compStore.ValueChanged += (val) => _workingStation.StoredComponents = (int)val;
		_fuelStore.ValueChanged += (val) => _workingStation.StoredFuel = (int)val;

		_addModuleBtn.Pressed += OnAddModule;
		_deleteStationBtn.Pressed += () => OnDeleteStationRequested?.Invoke(_originalStation);
		_cancelBtn.Pressed += () => OnCancelRequested?.Invoke();
		_saveBtn.Pressed += () => OnSaveRequested?.Invoke(_originalStation, _workingStation);
	}

	private void OnWindowGuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
			_isDragging = mb.Pressed;
		else if (@event is InputEventMouseMotion mm && _isDragging)
			_windowNode.Position += mm.Relative; 
	}

	private void OnAddModule()
	{
		string newName = _newModuleNameInput.Text.Trim();
		if (string.IsNullOrEmpty(newName)) return;

		string selectedType = _newModuleTypeSelector.GetItemText(_newModuleTypeSelector.Selected);
		Module newModule = new Module { Name = newName, ModuleType = selectedType };
		
		// Pre-fill some default stats when generating a new module
		if (selectedType == "Production") newModule.MineralIncome = 100;
		if (selectedType == "Gas") newModule.GasIncome = 50;
		if (selectedType == "City") newModule.CreditIncome = 1000;
		if (selectedType == "Research") newModule.RPIncome = 5;
		if (selectedType == "Warehouse") newModule.WarehouseSize = 1000;
		if (selectedType == "Refinery") { newModule.MineralCost = 50; newModule.ComponentIncome = 10; }
		if (selectedType == "Fuel Refinery") { newModule.GasCost = 50; newModule.FuelIncome = 50; }

		_workingStation.Modules.Add(newModule);
		_newModuleNameInput.Text = ""; 
		RedrawRows(); 
	}

	public void SetupModal(Station stationData)
	{
		_originalStation = stationData;
		
		string json = JsonSerializer.Serialize(stationData);
		_workingStation = JsonSerializer.Deserialize<Station>(json);

		_stationNameInput.Text = _workingStation.Name;
		
		Vector2 screenSize = GetViewportRect().Size;
		_windowNode.Position = new Vector2((screenSize.X - 600) / 2, (screenSize.Y - 400) / 2);

		// Pre-fill the SpinBoxes with the loaded data
		_minStore.Value = _workingStation.StoredMinerals;
		_gasStore.Value = _workingStation.StoredGas;
		_compStore.Value = _workingStation.StoredComponents;
		_fuelStore.Value = _workingStation.StoredFuel;

		// Populate the dropdown with all new types
		_newModuleTypeSelector.Clear();
		_newModuleTypeSelector.AddItem("Production");
		_newModuleTypeSelector.AddItem("Gas");
		_newModuleTypeSelector.AddItem("Refinery");
		_newModuleTypeSelector.AddItem("Warehouse");
		_newModuleTypeSelector.AddItem("City");
		_newModuleTypeSelector.AddItem("Research");
		_newModuleTypeSelector.AddItem("RP");
		_newModuleTypeSelector.AddItem("Fuel Refinery");

		RedrawRows();
	}

	private void RedrawRows()
	{
		foreach (Node child in _modulesContainer.GetChildren())
		{
			_modulesContainer.RemoveChild(child);
			child.QueueFree();
		}

		foreach (var mod in _workingStation.Modules)
		{
			ModuleEditRow newRow = _moduleRowScene.Instantiate<ModuleEditRow>();
			_modulesContainer.AddChild(newRow);
			
			newRow.OnDeleteRequested += (moduleToDelete) =>
			{
				_workingStation.Modules.Remove(moduleToDelete);
				RedrawRows(); 
			};

			newRow.SetupRow(mod);
		}
	}
}
