using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

public class CatalogRoot
{
	public int SchemaVersion { get; set; }
	public string GeneratedUtc { get; set; } = "";
	public List<CatalogHull> Hulls { get; set; } = new List<CatalogHull>();
	public List<CatalogComponent> Components { get; set; } = new List<CatalogComponent>();
	public List<CatalogMunition> Munitions { get; set; } = new List<CatalogMunition>();
	public List<CatalogSpaceframe> Spaceframes { get; set; } = new List<CatalogSpaceframe>();
}

public class CatalogInternalPart
{
	public string PartKey { get; set; } = "";
	public string Name { get; set; } = "";
	public float MaxHP { get; set; }
	public float FunctioningThreshold { get; set; }
	public float DamageThreshold { get; set; }
	public bool Reinforced { get; set; }
}

public class CatalogHull
{
	public string SaveKey { get; set; } = "";
	public string ClassName { get; set; } = "";
	public string Classification { get; set; } = "";
	public string SizeClass { get; set; } = "";
	public string FactionKey { get; set; } = "";
	public int PointCost { get; set; }
	public int BaseCrew { get; set; }
	public float StructureHP { get; set; }
	public bool IsModular { get; set; }
	public List<CatalogInternalPart> InternalParts { get; set; } = new List<CatalogInternalPart>();
}

public class CatalogComponent
{
	public string SaveKey { get; set; } = "";
	public string Name { get; set; } = "";
	public string Category { get; set; } = "";
	public string SocketType { get; set; } = "";
	public int PointCost { get; set; }
	public bool CompoundingCost { get; set; }
	public bool FirstInstanceFree { get; set; }
	public bool CanTile { get; set; }
	public int SizeX { get; set; }
	public int SizeY { get; set; }
	public int SizeZ { get; set; }
	public float MaxHP { get; set; }
	public float FunctioningThreshold { get; set; }
	public float DamageThreshold { get; set; }
	public bool Reinforced { get; set; }
	public bool IsDCLocker { get; set; }
	public int DcTeams { get; set; }
	public bool DcCanRestore { get; set; }
	public int DcRestoreCapacity { get; set; }
}

public class CatalogMunition
{
	public string SaveKey { get; set; } = "";
	public string Name { get; set; } = "";
	public string FactionKey { get; set; } = "";
	public string Type { get; set; } = "";
	public string Role { get; set; } = "";
	public string TagClass { get; set; } = "";
	public string TagSubclass { get; set; } = "";
	public int PointCost { get; set; }
	public int PointDivision { get; set; } = 1;

	public float PointsPerRound => PointCost <= 0 ? 0f : (float)PointCost / Math.Max(1, PointDivision);
	public string CompatibilitySignature =>
		string.IsNullOrWhiteSpace(TagSubclass) ? TagClass ?? "" : $"{TagClass}|{TagSubclass}";
}

public class CatalogSpaceframe
{
	public string FrameKey { get; set; } = "";
	public string FrameName { get; set; } = "";
	public string DesignationBase { get; set; } = "";
	public string FrameClass { get; set; } = "";
	public string FactionKey { get; set; } = "";
	public int BasePointCost { get; set; }
	public float MaxHP { get; set; }
	public int StorageUnits { get; set; }
}

public static class WarRoomCatalog
{
	private const string PathsConfig = "user://nebulous_paths.cfg";

	public static bool IsLoaded { get; private set; }
	public static string LoadedPath { get; private set; } = "";
	public static string GeneratedUtc { get; private set; } = "";
	public static string LastError { get; private set; } = "";

	public static Dictionary<string, CatalogHull> HullsByKey { get; } = new Dictionary<string, CatalogHull>(StringComparer.OrdinalIgnoreCase);
	public static Dictionary<string, Dictionary<string, CatalogInternalPart>> InternalPartsByHull { get; } = new Dictionary<string, Dictionary<string, CatalogInternalPart>>(StringComparer.OrdinalIgnoreCase);
	public static Dictionary<string, CatalogComponent> ComponentsByKey { get; } = new Dictionary<string, CatalogComponent>(StringComparer.OrdinalIgnoreCase);
	public static Dictionary<string, CatalogMunition> MunitionsByKey { get; } = new Dictionary<string, CatalogMunition>(StringComparer.OrdinalIgnoreCase);
	public static Dictionary<string, CatalogSpaceframe> SpaceframesByKey { get; } = new Dictionary<string, CatalogSpaceframe>(StringComparer.OrdinalIgnoreCase);

	private static readonly JsonSerializerOptions JsonOpts = new JsonSerializerOptions
	{
		PropertyNameCaseInsensitive = true
	};

	public static string GetSummaryText()
	{
		if (!IsLoaded)
			return string.IsNullOrEmpty(LastError)
				? "Catalog: Not loaded (set Nebulous Folder to load Saves\\WarRoomCatalog.json)"
				: $"Catalog: {LastError}";

		return $"Catalog Loaded: {HullsByKey.Count} hulls, {ComponentsByKey.Count} components, {MunitionsByKey.Count} munitions, {SpaceframesByKey.Count} spaceframes";
	}

	public static bool EnsureLoaded()
	{
		if (IsLoaded) return true;
		return TryAutoLoad();
	}

	public static bool TryAutoLoad()
	{
		ConfigFile cfg = new ConfigFile();
		if (cfg.Load(PathsConfig) != Error.Ok) return false;

		string baseDir = (string)cfg.GetValue("nebulous", "base_dir", "");
		if (string.IsNullOrWhiteSpace(baseDir)) return false;

		string candidate1 = Path.Combine(baseDir, "Saves", "WarRoomCatalog.json");
		string candidate2 = Path.Combine(baseDir, "WarRoomCatalog.json");
		string candidate3 = Path.Combine(Directory.GetParent(baseDir)?.FullName ?? "", "WarRoomCatalog.json");

		if (File.Exists(candidate1)) return LoadFromFile(candidate1);
		if (File.Exists(candidate2)) return LoadFromFile(candidate2);
		if (File.Exists(candidate3)) return LoadFromFile(candidate3);

		LastError = $"WarRoomCatalog.json not found in '{Path.Combine(baseDir, "Saves")}'";
		return false;
	}

	public static bool LoadFromFile(string filePath)
	{
		try
		{
			string globalPath = ProjectSettings.GlobalizePath(filePath);
			if (!File.Exists(globalPath))
			{
				LastError = $"File not found: {globalPath}";
				return false;
			}

			string json = File.ReadAllText(globalPath);
			CatalogRoot root = JsonSerializer.Deserialize<CatalogRoot>(json, JsonOpts);
			if (root == null)
			{
				LastError = "Failed to deserialize WarRoomCatalog.json.";
				return false;
			}

			HullsByKey.Clear();
			InternalPartsByHull.Clear();
			ComponentsByKey.Clear();
			MunitionsByKey.Clear();
			SpaceframesByKey.Clear();

			foreach (CatalogHull hull in root.Hulls ?? new List<CatalogHull>())
			{
				if (string.IsNullOrWhiteSpace(hull.SaveKey)) continue;
				HullsByKey[hull.SaveKey] = hull;

				var partMap = new Dictionary<string, CatalogInternalPart>(StringComparer.OrdinalIgnoreCase);
				if (hull.InternalParts != null)
				{
					foreach (CatalogInternalPart ip in hull.InternalParts)
					{
						if (!string.IsNullOrWhiteSpace(ip.PartKey))
							partMap[ip.PartKey] = ip;
					}
				}
				InternalPartsByHull[hull.SaveKey] = partMap;
			}

			foreach (CatalogComponent comp in root.Components ?? new List<CatalogComponent>())
			{
				if (!string.IsNullOrWhiteSpace(comp.SaveKey))
					ComponentsByKey[comp.SaveKey] = comp;
			}

			foreach (CatalogMunition mun in root.Munitions ?? new List<CatalogMunition>())
			{
				if (!string.IsNullOrWhiteSpace(mun.SaveKey))
					MunitionsByKey[mun.SaveKey] = mun;
			}

			foreach (CatalogSpaceframe sf in root.Spaceframes ?? new List<CatalogSpaceframe>())
			{
				if (!string.IsNullOrWhiteSpace(sf.FrameKey))
					SpaceframesByKey[sf.FrameKey] = sf;
			}

			IsLoaded = true;
			LoadedPath = globalPath;
			GeneratedUtc = root.GeneratedUtc ?? "";
			LastError = "";
			return true;
		}
		catch (Exception ex)
		{
			LastError = $"Error loading catalog: {ex.Message}";
			GD.PrintErr(LastError);
			return false;
		}
	}

	public static CatalogHull GetHull(string hullSaveKey)
	{
		if (string.IsNullOrWhiteSpace(hullSaveKey)) return null;
		return HullsByKey.TryGetValue(hullSaveKey.Trim(), out CatalogHull h) ? h : null;
	}

	public static CatalogInternalPart GetInternalPart(string hullSaveKey, string partKey)
	{
		if (string.IsNullOrWhiteSpace(hullSaveKey) || string.IsNullOrWhiteSpace(partKey)) return null;
		if (InternalPartsByHull.TryGetValue(hullSaveKey.Trim(), out var map) &&
			map.TryGetValue(partKey.Trim(), out CatalogInternalPart part))
			return part;
		return null;
	}

	public static CatalogComponent GetComponent(string compSaveKey)
	{
		if (string.IsNullOrWhiteSpace(compSaveKey)) return null;
		return ComponentsByKey.TryGetValue(compSaveKey.Trim(), out CatalogComponent c) ? c : null;
	}

	public static CatalogMunition GetMunition(string munitionSaveKey)
	{
		if (string.IsNullOrWhiteSpace(munitionSaveKey)) return null;
		return MunitionsByKey.TryGetValue(munitionSaveKey.Trim(), out CatalogMunition m) ? m : null;
	}

	public static CatalogSpaceframe GetSpaceframe(string frameKey)
	{
		if (string.IsNullOrWhiteSpace(frameKey)) return null;
		return SpaceframesByKey.TryGetValue(frameKey.Trim(), out CatalogSpaceframe sf) ? sf : null;
	}
}
