using Godot;
using System;
using System.Text.Json;

public static class CpgnSaveManager
{
	public static void SaveCampaign(CampaignLedger ledger, string filePath)
	{
		var options = new JsonSerializerOptions { WriteIndented = true };
		string json = JsonSerializer.Serialize(ledger, options);
		System.IO.File.WriteAllText(ProjectSettings.GlobalizePath(filePath), json);
		GD.Print($"Campaign saved to: {filePath}");
	}

	public static CampaignLedger LoadCampaign(string filePath)
	{
		string globalPath = ProjectSettings.GlobalizePath(filePath);
		if (System.IO.File.Exists(globalPath))
		{
			string json = System.IO.File.ReadAllText(globalPath);
			return JsonSerializer.Deserialize<CampaignLedger>(json);
		}

		GD.PrintErr("File not found! Creating a new blank campaign.");
		return new CampaignLedger();
	}
}
