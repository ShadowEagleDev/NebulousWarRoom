using Godot;
using System;
using System.Linq; // FIX: Added this so C# knows how to use .Count()
using System.Xml.Linq;
using System.Collections.Generic;

public partial class SaveEditor : Control
{
	private Tree _xmlTree;
	private FileDialog _loadFileDialog;
	private FileDialog _saveFileDialog;
	private XDocument _currentSave;
	private VBoxContainer _inspector;
	private Dictionary<TreeItem, XElement> _nodeMap = new Dictionary<TreeItem, XElement>();

	private XElement _clipboardNode = null;

	public override void _Ready()
	{
		// Notice we added "TabContainer/XML Save Editor/" to the start of these paths!
		_xmlTree = GetNode<Tree>("TabContainer/XML Save Editor/VBoxContainer/HSplitContainer/Tree");
		_inspector = GetNode<VBoxContainer>("TabContainer/XML Save Editor/VBoxContainer/HSplitContainer/ScrollContainer/VBoxContainer");

		// These stayed the same because they are still at the root of the scene
		_loadFileDialog = GetNode<FileDialog>("FileDialog");
		_saveFileDialog = GetNode<FileDialog>("SaveFileDialog");

		Button loadButton = GetNode<Button>("TabContainer/XML Save Editor/VBoxContainer/HBoxContainer/LoadButton");
		Button exportButton = GetNode<Button>("TabContainer/XML Save Editor/VBoxContainer/HBoxContainer/ExportButton");

		loadButton.Pressed += () => _loadFileDialog.PopupCenteredRatio(0.7f);

		exportButton.Pressed += () =>
		{
			if (_currentSave != null) _saveFileDialog.PopupCenteredRatio(0.7f);
		};

		_loadFileDialog.FileSelected += LoadXmlFile;
		_saveFileDialog.FileSelected += SaveXmlFile;

		_xmlTree.ItemSelected += OnTreeItemSelected;
	}

	private void SaveXmlFile(string filePath)
	{
		if (_currentSave != null)
		{
			_currentSave.Save(ProjectSettings.GlobalizePath(filePath));
			GD.Print($"Save exported successfully to: {filePath}");
		}
	}

	public void LoadXmlFile(string filePath)
	{
		try
		{
			_xmlTree.Clear();
			_nodeMap.Clear();
			_currentSave = XDocument.Load(ProjectSettings.GlobalizePath(filePath));

			TreeItem rootItem = _xmlTree.CreateItem();
			_xmlTree.HideRoot = true;

			if (_currentSave.Root != null)
			{
				ParseXmlNode(_currentSave.Root, rootItem);
			}
			GD.Print("Save file loaded successfully!");
		}
		catch (Exception e)
		{
			GD.PrintErr($"Failed to load XML: {e.Message}");
		}
	}

	private void ParseXmlNode(XElement xmlElement, TreeItem parentTreeItem)
	{
		TreeItem currentItem = _xmlTree.CreateItem(parentTreeItem);
		_nodeMap[currentItem] = xmlElement;

		if (xmlElement.HasElements)
		{
			currentItem.SetText(0, xmlElement.Name.LocalName);
			currentItem.Collapsed = true;

			foreach (XElement child in xmlElement.Elements())
			{
				ParseXmlNode(child, currentItem);
			}
		}
		else
		{
			string displayValue = string.IsNullOrEmpty(xmlElement.Value) ? "EMPTY" : xmlElement.Value;
			currentItem.SetText(0, $"{xmlElement.Name.LocalName}: {displayValue}");
		}
	}

	private void OnTreeItemSelected()
	{
		TreeItem selected = _xmlTree.GetSelected();
		if (selected == null || !_nodeMap.ContainsKey(selected)) return;

		XElement xmlNode = _nodeMap[selected];

		foreach (Node child in _inspector.GetChildren())
		{
			child.QueueFree();
		}

		if (!xmlNode.HasElements)
		{
			HBoxContainer row = new HBoxContainer();

			// FIX: Explicitly declared as Godot.Label
			Godot.Label nameLabel = new Godot.Label { Text = xmlNode.Name.LocalName + ": " };
			row.AddChild(nameLabel);

			LineEdit valueEdit = new LineEdit { Text = xmlNode.Value, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
			valueEdit.TextChanged += (newText) =>
			{
				xmlNode.Value = newText;
				selected.SetText(0, $"{xmlNode.Name.LocalName}: {newText}");
			};

			row.AddChild(valueEdit);
			_inspector.AddChild(row);
		}

		_inspector.AddChild(new HSeparator { CustomMinimumSize = new Vector2(0, 10) });

		HBoxContainer clipboardRow = new HBoxContainer();
		Button copyBtn = new Button { Text = "Copy Branch" };

		copyBtn.Pressed += () =>
		{
			_clipboardNode = new XElement(xmlNode);
			GD.Print($"Copied '{xmlNode.Name.LocalName}' to clipboard.");
			OnTreeItemSelected();
		};
		clipboardRow.AddChild(copyBtn);

		if (_clipboardNode != null)
		{
			Button pasteBtn = new Button { Text = $"Paste '{_clipboardNode.Name.LocalName}' Here" };
			pasteBtn.Modulate = new Color(0.5f, 1f, 0.5f);

			pasteBtn.Pressed += () =>
			{
				XElement newPastedNode = new XElement(_clipboardNode);
				xmlNode.Add(newPastedNode);

				selected.SetText(0, xmlNode.Name.LocalName);

				ParseXmlNode(newPastedNode, selected);
				selected.Collapsed = false;
			};
			clipboardRow.AddChild(pasteBtn);
		}
		_inspector.AddChild(clipboardRow);

		_inspector.AddChild(new HSeparator { CustomMinimumSize = new Vector2(0, 10) });

		// FIX: Explicitly declared as Godot.Label
		Godot.Label addLabel = new Godot.Label { Text = "Add New Child Node:" };
		_inspector.AddChild(addLabel);

		HBoxContainer addRow = new HBoxContainer();
		LineEdit newNameEdit = new LineEdit { PlaceholderText = "Tag Name", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		LineEdit newValueEdit = new LineEdit { PlaceholderText = "Value (Optional)", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		Button addBtn = new Button { Text = "Add" };

		addRow.AddChild(newNameEdit);
		addRow.AddChild(newValueEdit);
		addRow.AddChild(addBtn);
		_inspector.AddChild(addRow);

		addBtn.Pressed += () =>
		{
			string tagName = newNameEdit.Text.Trim();

			if (string.IsNullOrEmpty(tagName) || tagName.Contains(" "))
			{
				GD.PrintErr("Invalid XML Tag Name! Cannot be empty or contain spaces.");
				return;
			}

			try
			{
				XElement newElement;
				if (string.IsNullOrEmpty(newValueEdit.Text))
				{
					newElement = new XElement(tagName);
				}
				else
				{
					newElement = new XElement(tagName, newValueEdit.Text);
				}

				xmlNode.Add(newElement);

				selected.SetText(0, xmlNode.Name.LocalName);

				ParseXmlNode(newElement, selected);
				selected.Collapsed = false;

				newNameEdit.Text = "";
				newValueEdit.Text = "";
			}
			catch (System.Xml.XmlException ex)
			{
				GD.PrintErr($"XML Error: {ex.Message}");
			}
		};

		_inspector.AddChild(new HSeparator { CustomMinimumSize = new Vector2(0, 20) });

		Button deleteBtn = new Button { Text = "Delete This XML Node" };
		deleteBtn.Modulate = new Color(1, 0.3f, 0.3f);

		deleteBtn.Pressed += () =>
		{
			if (xmlNode.Parent == null) return;

			TreeItem parentTreeItem = selected.GetParent();
			if (parentTreeItem != null && _nodeMap.ContainsKey(parentTreeItem))
			{
				XElement parentXml = _nodeMap[parentTreeItem];

				// FIX: .Count() now works because we added using System.Linq; at the top!
				if (parentXml.Elements().Count() == 1)
				{
					string displayVal = string.IsNullOrEmpty(parentXml.Value) ? "EMPTY" : parentXml.Value;
					parentTreeItem.SetText(0, $"{parentXml.Name.LocalName}: {displayVal}");
				}
			}

			xmlNode.Remove();
			selected.Free();

			foreach (Node child in _inspector.GetChildren())
			{
				child.QueueFree();
			}
		};

		_inspector.AddChild(deleteBtn);
	}
}
