using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Xml.Linq;

public class SanitizeOptions
{
	public bool StripCraftHangars { get; set; } = true;
	public bool StripTrackPool { get; set; } = true;
	public bool StripBulkObjects { get; set; } = true;
	public bool StripCamera { get; set; } = false;
	public bool StripScenarioState { get; set; } = false;
	public bool StripMap { get; set; } = false;
	public bool ResetElapsedTime { get; set; } = false;
}

public class HangarExtractEntry
{
	public string ParentContext { get; set; } = "Unknown Carrier";
	public string SocketName { get; set; } = "Hangar";
	public int StoredCraftCount { get; set; }
	public string Summary { get; set; } = "";
}

public class SaveProcessReport
{
	public int NodesBefore { get; set; }
	public int NodesAfter { get; set; }
	public int HangarsStripped { get; set; }
	public int TrackPoolNodesRemoved { get; set; }
	public int BulkObjectNodesRemoved { get; set; }
	public bool CameraStripped { get; set; }
	public bool ScenarioStripped { get; set; }
	public bool MapStripped { get; set; }
	public bool TimerReset { get; set; }
	public int PlayerCount { get; set; }
	public List<HangarExtractEntry> ExtractedHangars { get; } = new List<HangarExtractEntry>();
}

public class CraftTemplateInfo
{
	public string Nickname { get; set; } = "";
	public string DesignationSuffix { get; set; } = "";
	public string FrameModel { get; set; } = "";
	public string FrameClass { get; set; } = "";
	public int Cost { get; set; }
	public List<string> Loadouts { get; } = new List<string>();
}

public class FleetImportResult
{
	public Fleet ParsedFleet { get; set; }
	public string FactionKey { get; set; } = "";
	public int TotalPoints { get; set; }
	public List<string> ShipLines { get; } = new List<string>();
	public List<string> CraftTemplateLines { get; } = new List<string>();
	public bool HasCarriersOrCraft { get; set; }
}

// --- 2.3b POST-BATTLE DEBRIEF & REPAIR MODELS ---

public class DamagedPartInfo
{
	public string PartKey { get; set; } = "";
	public string DisplayName { get; set; } = "";
	public bool IsComponent { get; set; }
	public bool Destroyed { get; set; }
	public float HP { get; set; }
	public float RepairFloor { get; set; }
	public float MinHP { get; set; }
	public float EstimatedMaxHP { get; set; }
	public float FunctioningThreshold { get; set; }
	public bool IsFunctional => !Destroyed && (FunctioningThreshold <= 0f || HP >= FunctioningThreshold);
}

public class AmmoStateInfo
{
	public string MagazineKey { get; set; } = "";
	public string MunitionKey { get; set; } = "";
	public string DisplayName { get; set; } = "";
	public int InitialQty { get; set; }
	public int Expended { get; set; }
	public float TemplatePointCost { get; set; } = 0f;
	public int Remaining => Math.Max(0, InitialQty - Expended);
}

public class ParsedShipState
{
	public string ShipKey { get; set; } = "";
	public string PlayerName { get; set; } = "";
	public string Team { get; set; } = "";
	public bool IsBot { get; set; }
	public string FleetName { get; set; } = "";

	public string Name { get; set; } = "Unnamed";
	public string Number { get; set; } = "";
	public string HullType { get; set; } = "";
	public string MappedClass { get; set; } = "Corvette";
	public int PointCost { get; set; }

	public string EliminatedRaw { get; set; } = "NotEliminated";
	public bool LaunchedLifeboats { get; set; }
	public bool ActiveSelf { get; set; } = true;
	public bool IsDestroyed { get; set; }
	public bool IsRetired { get; set; }

	public bool IsEvacuated { get; set; }
	public bool IsAnnihilated { get; set; }
	public bool IsSalvageableByDefault { get; set; }
	public int TotalSocketComponents { get; set; }
	public int DestroyedSocketComponents { get; set; }
	public List<string> QueuedRestoreKeys { get; } = new List<string>();
	public string HullSaveKey { get; set; } = "";
	public float MaxStructureHP { get; set; } = 0f;
	public int TotalRestoreCapacity { get; set; } = 0;
	public int RemainingRestores => Math.Max(0, TotalRestoreCapacity - DcRestoresUsed);

	public string WreckStateLabel
	{
		get
		{
			if (IsAnnihilated) return "Annihilated";
			if (IsDestroyed) return "Wreck";
			if (HasAnyDamage) return "Damaged";
			return "Operational";
		}
	}

	public float StructureHP { get; set; }
	public float ConsumedFuel { get; set; }
	public int CrewLost { get; set; }
	public int DcRestoresUsed { get; set; }
	public int TotalParts { get; set; }
	public int HangarBlockCount { get; set; }

	public List<DamagedPartInfo> DamagedParts { get; } = new List<DamagedPartInfo>();
	public List<AmmoStateInfo> Magazines { get; } = new List<AmmoStateInfo>();

	public int DestroyedPartCount => DamagedParts.Count(p => p.Destroyed);
	public int TotalExpendedMunitions => Magazines.Sum(m => m.Expended);
	public bool HasAnyDamage => IsDestroyed || DamagedParts.Count > 0 || CrewLost > 0 || DcRestoresUsed > 0;

	public int EstimatedRepairComponents { get; set; }
	public int EstimatedRepairCredits { get; set; }
	public int EstimatedResupplyComponents { get; set; }
	public int EstimatedResupplyCredits { get; set; }

	public string StatusBadge
	{
		get
		{
			if (IsAnnihilated) return "ANNIHILATED";
			if (IsDestroyed) return IsEvacuated ? "WRECK (EVAC)" : "WRECK";
			if (DamagedParts.Count > 0 || CrewLost > 0) return IsRetired ? "RETIRED / DMG" : "DAMAGED";
			if (IsRetired) return "RETIRED";
			return "INTACT";
		}
	}

	public string ShortDamageSummary
	{
		get
		{
			if (IsDestroyed) return "Destroyed";
			if (DamagedParts.Count == 0 && CrewLost == 0) return "Operational";

			List<string> bits = new List<string>();
			if (DestroyedPartCount > 0) bits.Add($"{DestroyedPartCount} destr");
			int partial = DamagedParts.Count - DestroyedPartCount;
			if (partial > 0) bits.Add($"{partial} dmg");
			if (CrewLost > 0) bits.Add($"-{CrewLost} crew");
			return $"Damaged ({string.Join(", ", bits)})";
		}
	}
}

public class ParsedPlayerReport
{
	public string Name { get; set; } = "Unknown";
	public string Team { get; set; } = "";
	public bool IsBot { get; set; }
	public string FleetName { get; set; } = "";
	public string FactionKey { get; set; } = "";
	public List<ParsedShipState> Ships { get; } = new List<ParsedShipState>();
}

public class SkirmishBattleAnalysis
{
	public string MapKey { get; set; } = "Unknown";
	public float ElapsedTime { get; set; }
	public List<ParsedPlayerReport> Players { get; } = new List<ParsedPlayerReport>();
	public List<ParsedShipState> AllShips => Players.SelectMany(p => p.Ships).ToList();
}

// --- CARRIER .FLEET AIR-WING MODELS ---

public class CarrierCraftGroup
{
	public string RawKey { get; set; } = "";
	public string DisplayName { get; set; } = "";
	public int CurrentCount { get; set; }
}

public class CarrierAirWingInfo
{
	public string ShipKey { get; set; } = "";
	public string ShipName { get; set; } = "";
	public string HullType { get; set; } = "";
	public int HangarSocketCount { get; set; }
	public List<CarrierCraftGroup> CraftGroups { get; } = new List<CarrierCraftGroup>();
}

// --- 2.3c SCAVENGE GENERATOR MODELS ---

public class SalvagedMunitionEntry
{
	public string MunitionKey { get; set; } = "";
	public string DisplayName { get; set; } = "";
	public int Quantity { get; set; }
	public bool IsCompatible { get; set; }
}

public class ScavengeRollResult
{
	public int Minerals { get; set; }
	public int Gas { get; set; }
	public int Components { get; set; }
	public int Fuel { get; set; }
	public int Credits { get; set; }
	public List<SalvagedMunitionEntry> Consumables { get; } = new List<SalvagedMunitionEntry>();
	public List<string> BreakdownLines { get; } = new List<string>();

	public string FormatConsumablesNote()
	{
		if (Consumables.Count == 0) return "";
		return string.Join(", ", Consumables.Select(c =>
			$"{c.Quantity}x {c.DisplayName}" + (c.IsCompatible ? "" : " [Foreign]")));
	}
}

public static class NebulousSaveProcessor
{
	// --- 1. SANITIZE .sksave -> PersistentFleet.save ---

	public static bool IsCraftHangarStateElement(XElement e)
	{
		if (e == null) return false;
		if (e.Name.LocalName == "CraftHangarState") return true;
		if (e.Name.LocalName == "StateElement")
		{
			string poly = e.Attribute("PolyType")?.Value;
			if (string.Equals(poly, "CraftHangarState", StringComparison.OrdinalIgnoreCase))
				return true;
		}
		return false;
	}

	public static SaveProcessReport SanitizeSkirmishSave(XDocument doc, SanitizeOptions opts)
	{
		SaveProcessReport report = new SaveProcessReport();
		if (doc?.Root == null) return report;

		report.NodesBefore = doc.Descendants().Count();
		report.PlayerCount = doc.Descendants().Count(e => e.Name.LocalName == "PlayerInfo");

		// Build GUID -> Ship Name and Socket Key -> Component Name maps before stripping
		Dictionary<string, string> shipNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, string> socketNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		BuildNameLookups(doc, shipNames, socketNames);

		if (opts.StripCraftHangars)
		{
			List<XElement> hangars = doc.Descendants()
				.Where(IsCraftHangarStateElement)
				.ToList();

			foreach (XElement hangar in hangars)
			{
				report.ExtractedHangars.Add(ExtractHangarTelemetry(hangar, shipNames, socketNames));
				hangar.Remove();
				report.HangarsStripped++;
			}
		}

		if (opts.StripTrackPool)
		{
			List<XElement> trackPools = doc.Descendants()
				.Where(e => e.Name.LocalName == "TrackPoolState")
				.ToList();

			foreach (XElement tp in trackPools)
			{
				report.TrackPoolNodesRemoved += tp.DescendantsAndSelf().Count();
				tp.Remove();
			}
		}

		if (opts.StripBulkObjects)
		{
			List<XElement> bulkBlocks = doc.Descendants()
				.Where(e => e.Name.LocalName == "BulkObjects")
				.ToList();

			foreach (XElement b in bulkBlocks)
			{
				report.BulkObjectNodesRemoved += b.DescendantsAndSelf().Count();
				b.Remove();
			}
		}

		if (opts.StripCamera)
		{
			List<XElement> cams = doc.Descendants().Where(e => e.Name.LocalName == "Camera").ToList();
			foreach (XElement c in cams) { c.Remove(); report.CameraStripped = true; }
		}

		if (opts.StripScenarioState)
		{
			List<XElement> scen = doc.Descendants().Where(e => e.Name.LocalName == "ScenarioState").ToList();
			foreach (XElement s in scen) { s.Remove(); report.ScenarioStripped = true; }
		}

		if (opts.StripMap)
		{
			List<XElement> maps = doc.Descendants()
				.Where(e => string.Equals(e.Name.LocalName, "Map", StringComparison.OrdinalIgnoreCase))
				.ToList();
			foreach (XElement m in maps) { m.Remove(); report.MapStripped = true; }
		}

		if (opts.ResetElapsedTime)
		{
			XElement elapsed = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "ElapsedTime");
			if (elapsed != null)
			{
				elapsed.Value = "0";
				report.TimerReset = true;
			}
		}

		report.NodesAfter = doc.Descendants().Count();
		return report;
	}

	private static void BuildNameLookups(XDocument doc, Dictionary<string, string> shipNames, Dictionary<string, string> socketNames)
	{
		foreach (XElement fleetEl in doc.Descendants("Fleet"))
		{
			XElement shipsEl = fleetEl.Element("Ships");
			if (shipsEl == null) continue;

			foreach (XElement shipEl in shipsEl.Elements("Ship"))
			{
				string key = shipEl.Element("Key")?.Value?.Trim();
				string name = shipEl.Element("Name")?.Value?.Trim();
				if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(name))
					shipNames[key] = name;

				XElement socketMap = shipEl.Element("SocketMap");
				if (socketMap == null) continue;
				foreach (XElement sock in socketMap.Elements("HullSocket"))
				{
					string sk = sock.Element("Key")?.Value?.Trim();
					string comp = CleanModPrefix(sock.Element("ComponentName")?.Value?.Trim() ?? "");
					if (!string.IsNullOrEmpty(sk) && !string.IsNullOrEmpty(comp))
						socketNames[sk] = comp;
				}
			}
		}
	}

	private static HangarExtractEntry ExtractHangarTelemetry(
		XElement hangar,
		Dictionary<string, string> shipNames,
		Dictionary<string, string> socketNames)
	{
		string shipName = "Unknown Carrier";
		string socketName = "Hangar";

		XElement compEl = hangar.Ancestors("Component").FirstOrDefault();
		string compKey = compEl?.Element("Key")?.Value?.Trim();
		if (!string.IsNullOrEmpty(compKey) && socketNames.TryGetValue(compKey, out string foundSock))
			socketName = foundSock;

		XElement stateShipEl = hangar.Ancestors("Ship").FirstOrDefault();
		string shipKey = stateShipEl?.Element("Key")?.Value?.Trim();
		if (!string.IsNullOrEmpty(shipKey) && shipNames.TryGetValue(shipKey, out string foundShip))
			shipName = foundShip;

		XElement storedCraftEl = hangar.Element("StoredCraft");
		int craftCount = storedCraftEl?.Elements().Count() ?? 0;

		List<string> craftPreview = new List<string>();
		if (storedCraftEl != null && storedCraftEl.HasElements)
		{
			var keys = storedCraftEl.Descendants()
				.Where(d => d.Name.LocalName.Contains("Key", StringComparison.OrdinalIgnoreCase) && !d.HasElements && !string.IsNullOrWhiteSpace(d.Value))
				.Select(d => CleanModPrefix(d.Value.Trim()))
				.GroupBy(k => k)
				.Select(g => $"{g.Count()}x {g.Key}");
			craftPreview.AddRange(keys);
		}

		string summary = craftPreview.Count > 0
			? $"{socketName}: {string.Join(", ", craftPreview)}"
			: (craftCount > 0 ? $"{socketName}: {craftCount} stored craft entry(s)" : $"{socketName}: Empty (0 stored in hangar at save time)");

		return new HangarExtractEntry
		{
			ParentContext = shipName,
			SocketName = socketName,
			StoredCraftCount = craftCount,
			Summary = summary
		};
	}

	// --- 2. POST-BATTLE .sksave ANALYZER (Damage, Losses, Ammo & Repair Estimates) ---

	// Fallback MaxHP scan only for modular hulls or if WarRoomCatalog.json hasn't been generated yet
	private static Dictionary<string, float> InferFallbackMaxHpFromSave(XDocument doc)
	{
		var maxHpByKey = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

		foreach (XElement playerEl in doc.Descendants("PlayerInfo"))
		{
			var shipSockets = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
			XElement shipsEl = playerEl.Element("Fleet")?.Element("Ships");
			if (shipsEl != null)
			{
				foreach (XElement s in shipsEl.Elements("Ship"))
				{
					string sKey = s.Element("Key")?.Value?.Trim();
					if (string.IsNullOrEmpty(sKey)) continue;
					var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
					foreach (XElement sock in s.Element("SocketMap")?.Elements("HullSocket") ?? Enumerable.Empty<XElement>())
					{
						string sk = sock.Element("Key")?.Value?.Trim();
						string rawComp = sock.Element("ComponentName")?.Value?.Trim() ?? "";
						if (!string.IsNullOrEmpty(sk) && !string.IsNullOrEmpty(rawComp)) map[sk] = rawComp;
					}
					shipSockets[sKey] = map;
				}
			}

			XElement fs = playerEl.Element("FleetState");
			if (fs == null) continue;
			foreach (XElement stShip in fs.Elements("Ship"))
			{
				string sKey = stShip.Element("Key")?.Value?.Trim();
				if (string.IsNullOrEmpty(sKey) || !shipSockets.TryGetValue(sKey, out var map)) continue;

				foreach (XElement part in stShip.Element("Value")?.Element("Damage")?.Element("Parts")?.Elements("SerializedPartDamage") ?? Enumerable.Empty<XElement>())
				{
					string pk = part.Element("Key")?.Value?.Trim();
					if (string.IsNullOrEmpty(pk) || !map.TryGetValue(pk, out string rawComp)) continue;

					float peak = Math.Max(ParseFloat(part.Element("HP")?.Value), ParseFloat(part.Element("RepairFloor")?.Value));
					if (peak > 0f && (!maxHpByKey.TryGetValue(rawComp, out float cur) || peak > cur))
						maxHpByKey[rawComp] = peak;
				}
			}
		}

		return maxHpByKey;
	}

	public static SkirmishBattleAnalysis AnalyzeSkirmishSave(
			XDocument doc,
			List<ShipClassDef> availableClasses,
			CampaignRules rules = null)
	{
		WarRoomCatalog.EnsureLoaded();
		rules ??= new CampaignRules();

		SkirmishBattleAnalysis analysis = new SkirmishBattleAnalysis();
		if (doc?.Root == null) return analysis;

		analysis.MapKey = CleanModPrefix(doc.Descendants("MapKey").FirstOrDefault()?.Value?.Trim() ?? "Unknown");
		analysis.ElapsedTime = ParseFloat(doc.Descendants("ElapsedTime").FirstOrDefault()?.Value);

		Dictionary<string, float> fallbackMaxHp = InferFallbackMaxHpFromSave(doc);

		foreach (XElement playerEl in doc.Descendants("PlayerInfo"))
		{
			ParsedPlayerReport player = new ParsedPlayerReport
			{
				Name = playerEl.Element("Name")?.Value?.Trim() ?? "Unknown Player",
				Team = playerEl.Element("Team")?.Value?.Trim() ?? "Unknown",
				IsBot = string.Equals(playerEl.Element("Bot")?.Value?.Trim(), "true", StringComparison.OrdinalIgnoreCase),
				FleetName = playerEl.Element("Fleet")?.Element("Name")?.Value?.Trim() ?? "Unnamed Fleet",
				FactionKey = CleanModPrefix(playerEl.Element("Fleet")?.Element("FactionKey")?.Value?.Trim() ?? "")
			};

			var stateByKey = new Dictionary<string, XElement>(StringComparer.OrdinalIgnoreCase);
			XElement fleetStateEl = playerEl.Element("FleetState");
			if (fleetStateEl != null)
			{
				foreach (XElement stShip in fleetStateEl.Elements("Ship"))
				{
					string k = stShip.Element("Key")?.Value?.Trim();
					XElement val = stShip.Element("Value");
					if (!string.IsNullOrEmpty(k) && val != null)
						stateByKey[k] = val;
				}
			}

			var missileCosts = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
			XElement missileTypesEl = playerEl.Element("Fleet")?.Element("MissileTypes");
			if (missileTypesEl != null)
			{
				foreach (XElement mt in missileTypesEl.Elements("MissileTemplate"))
				{
					string saveKey = mt.Element("SaveKey")?.Value?.Trim() ?? "";
					float mCost = ParseFloat(mt.Element("Cost")?.Value);
					if (!string.IsNullOrEmpty(saveKey) && mCost > 0f)
						missileCosts[saveKey] = mCost;
				}
			}

			XElement fleetShipsEl = playerEl.Element("Fleet")?.Element("Ships");
			if (fleetShipsEl != null)
			{
				foreach (XElement shipEl in fleetShipsEl.Elements("Ship"))
				{
					string shipKey = shipEl.Element("Key")?.Value?.Trim() ?? "";
					string hullRawKey = shipEl.Element("HullType")?.Value?.Trim() ?? "Unknown";
					int.TryParse(shipEl.Element("Cost")?.Value, out int cost);

					CatalogHull hullDef = WarRoomCatalog.GetHull(hullRawKey);

					// Map socket key -> raw component SaveKey so catalog lookups work for all Stock + Workshop mods
					var socketRawLookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
					bool hasHangarModule = false;
					int totalRestoreCap = 0;

					XElement socketMap = shipEl.Element("SocketMap");
					if (socketMap != null)
					{
						foreach (XElement sock in socketMap.Elements("HullSocket"))
						{
							string sk = sock.Element("Key")?.Value?.Trim();
							string rawComp = sock.Element("ComponentName")?.Value?.Trim() ?? "";
							if (string.IsNullOrEmpty(sk)) continue;

							socketRawLookup[sk] = rawComp;
							if (rawComp.Contains("Hangar", StringComparison.OrdinalIgnoreCase))
								hasHangarModule = true;

							// Exact DC Restore capacity from WarRoomCatalog (respecting dcCanRestore == true!)
							CatalogComponent compDef = WarRoomCatalog.GetComponent(rawComp);
							if (compDef != null && compDef.IsDCLocker && compDef.DcCanRestore)
							{
								totalRestoreCap += compDef.DcRestoreCapacity;
							}
						}
					}

					string mappedClass = MapHullToShipClass(
						hullDef != null && !string.IsNullOrWhiteSpace(hullDef.Classification) ? hullDef.Classification : hullRawKey,
						availableClasses,
						hasHangarModule || hullRawKey.Contains("Carrier", StringComparison.OrdinalIgnoreCase));

					ParsedShipState s = new ParsedShipState
					{
						ShipKey = shipKey,
						PlayerName = player.Name,
						Team = player.Team,
						IsBot = player.IsBot,
						FleetName = player.FleetName,
						Name = shipEl.Element("Name")?.Value?.Trim() ?? "Unnamed Ship",
						Number = shipEl.Element("Number")?.Value?.Trim() ?? "",
						HullSaveKey = hullRawKey,
						HullType = hullDef != null && !string.IsNullOrWhiteSpace(hullDef.ClassName) ? hullDef.ClassName : CleanModPrefix(hullRawKey),
						MappedClass = mappedClass,
						PointCost = cost > 0 ? cost : (hullDef?.PointCost ?? 0),
						MaxStructureHP = hullDef?.StructureHP ?? 0f,
						TotalSocketComponents = socketRawLookup.Count,
						TotalRestoreCapacity = totalRestoreCap
					};

					if (stateByKey.TryGetValue(shipKey, out XElement valEl))
					{
						ParseShipRuntimeState(s, valEl, hullDef, socketRawLookup, fallbackMaxHp, rules);
						if (missileCosts.Count > 0)
						{
							foreach (AmmoStateInfo mag in s.Magazines)
							{
								if (missileCosts.TryGetValue(mag.MunitionKey, out float mCost))
									mag.TemplatePointCost = mCost;
							}
						}
					}

					EstimateRepairAndResupplyCosts(s, rules);
					player.Ships.Add(s);
				}
			}

			analysis.Players.Add(player);
		}

		return analysis;
	}

	private static void ParseShipRuntimeState(
			ParsedShipState ship,
			XElement valEl,
			CatalogHull hullDef,
			Dictionary<string, string> socketRawLookup,
			Dictionary<string, float> fallbackMaxHp,
			CampaignRules rules)
	{
		// 1. GameState (NotEliminated / Destroyed / Retired / Evacuated + Lifeboats + DC RestoreParts)
		XElement gs = valEl.Element("GameState");
		if (gs != null)
		{
			ship.EliminatedRaw = gs.Element("Eliminated")?.Value?.Trim() ?? "NotEliminated";
			ship.LaunchedLifeboats = string.Equals(gs.Element("LaunchedLifeboats")?.Value?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
			ship.ActiveSelf = !string.Equals(gs.Element("ActiveSelf")?.Value?.Trim(), "false", StringComparison.OrdinalIgnoreCase);

			ship.IsRetired = string.Equals(ship.EliminatedRaw, "Retired", StringComparison.OrdinalIgnoreCase) ||
							 string.Equals(ship.EliminatedRaw, "Withdrawn", StringComparison.OrdinalIgnoreCase);

			ship.IsEvacuated = string.Equals(ship.EliminatedRaw, "Evacuated", StringComparison.OrdinalIgnoreCase) ||
							   ship.LaunchedLifeboats;

			bool notElim = string.Equals(ship.EliminatedRaw, "NotEliminated", StringComparison.OrdinalIgnoreCase);
			ship.IsDestroyed = (!notElim && !ship.IsRetired) || ship.IsEvacuated || !ship.ActiveSelf;

			XElement restoreParts = gs.Element("DCState")?.Element("RestoreParts");
			if (restoreParts != null)
			{
				foreach (XElement rk in restoreParts.Elements("string"))
				{
					if (!string.IsNullOrWhiteSpace(rk.Value))
						ship.QueuedRestoreKeys.Add(rk.Value.Trim());
				}
			}
		}

		// 2. Hull & Component Damage (using exact WarRoomCatalog MaxHP & FunctioningThreshold)
		XElement dmgEl = valEl.Element("Damage");
		if (dmgEl != null)
		{
			ship.StructureHP = ParseFloat(dmgEl.Element("StructureHP")?.Value);

			XElement partsEl = dmgEl.Element("Parts");
			if (partsEl != null)
			{
				int modularFallbackIdx = 0;
				foreach (XElement part in partsEl.Elements("SerializedPartDamage"))
				{
					ship.TotalParts++;
					string pKey = part.Element("Key")?.Value?.Trim() ?? "";
					bool destroyedFlag = string.Equals(part.Element("Destroyed")?.Value?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
					float hp = ParseFloat(part.Element("HP")?.Value);
					float repairFloor = ParseFloat(part.Element("RepairFloor")?.Value);
					float minHp = ParseFloat(part.Element("MinHP")?.Value);

					bool isComp = socketRawLookup.TryGetValue(pKey, out string rawCompKey);
					string displayName;
					float knownMax = 0f;
					float funcThresh = 0f;

					if (isComp)
					{
						CatalogComponent compDef = WarRoomCatalog.GetComponent(rawCompKey);
						if (compDef != null)
						{
							displayName = !string.IsNullOrWhiteSpace(compDef.Name) ? compDef.Name : CleanModPrefix(rawCompKey);
							knownMax = compDef.MaxHP;
							funcThresh = compDef.FunctioningThreshold;
						}
						else
						{
							displayName = CleanModPrefix(rawCompKey);
							fallbackMaxHp.TryGetValue(rawCompKey, out knownMax);
						}
					}
					else
					{
						CatalogInternalPart intPart = (hullDef != null && !hullDef.IsModular)
							? WarRoomCatalog.GetInternalPart(hullDef.SaveKey, pKey)
							: null;

						if (intPart != null)
						{
							displayName = !string.IsNullOrWhiteSpace(intPart.Name) ? intPart.Name : $"Internal Part ({pKey})";
							knownMax = intPart.MaxHP;
							funcThresh = intPart.FunctioningThreshold;
						}
						else
						{
							modularFallbackIdx++;
							displayName = $"Hull Compartment #{modularFallbackIdx}";
						}
					}

					// Zero-HP edge case on destroyed ships (Destroyed=false, HP=0) counts as destroyed
					bool effectivelyDestroyed = destroyedFlag || hp <= 0.01f;
					if (isComp && effectivelyDestroyed)
						ship.DestroyedSocketComponents++;

					bool belowKnownMax = knownMax > 0f && hp < knownMax - 0.5f;
					bool floorMismatch = Math.Abs(hp - repairFloor) > 0.05f || Math.Abs(minHp - repairFloor) > 0.05f;
					bool zeroedFloor = repairFloor <= 0.01f && hp > 0.01f;
					bool queuedForRestore = ship.QueuedRestoreKeys.Contains(pKey);

					// When catalog MaxHP is known, trust actual missing HP; only use floor heuristics on unknown/modular parts
					bool isDamaged = knownMax > 0f
						? (effectivelyDestroyed || belowKnownMax || queuedForRestore)
						: (effectivelyDestroyed || floorMismatch || zeroedFloor || queuedForRestore);

					if (isDamaged)
					{
						ship.DamagedParts.Add(new DamagedPartInfo
						{
							PartKey = pKey,
							DisplayName = displayName,
							IsComponent = isComp,
							Destroyed = effectivelyDestroyed,
							HP = hp,
							RepairFloor = repairFloor,
							MinHP = minHp,
							EstimatedMaxHP = knownMax > 0f ? knownMax : Math.Max(hp, repairFloor),
							FunctioningThreshold = funcThresh
						});
					}
				}
			}
		}

		// Annihilated vs. Salvageable Wreck
		if (ship.IsDestroyed)
		{
			float compDestroyedRatio = ship.TotalSocketComponents > 0
				? (float)ship.DestroyedSocketComponents / ship.TotalSocketComponents
				: 1f;

			ship.IsAnnihilated = ship.StructureHP <= 0.5f && !ship.IsEvacuated && compDestroyedRatio >= rules.AnnihilatedModuleRatio;
			ship.IsSalvageableByDefault = !ship.IsAnnihilated;
		}
		else
		{
			ship.IsAnnihilated = false;
			ship.IsSalvageableByDefault = false;
		}

		// 3. Crew Casualties
		XElement crewEl = valEl.Element("CrewState")?.Element("Assignments");
		if (crewEl != null)
		{
			foreach (XElement assign in crewEl.Elements("Assignment"))
			{
				int.TryParse(assign.Element("Remove")?.Value, out int removed);
				if (removed > 0) ship.CrewLost += removed;
			}
		}

		// 4. Components: Magazines, DC Lockers & Craft Hangars
		XElement compsEl = valEl.Element("Components");
		if (compsEl != null)
		{
			foreach (XElement comp in compsEl.Elements("Component"))
			{
				XElement elements = comp.Element("Elements");
				if (elements == null) continue;

				foreach (XElement se in elements.Elements("StateElement"))
				{
					string poly = se.Attribute("PolyType")?.Value ?? "";

					if (string.Equals(poly, "CraftHangarState", StringComparison.OrdinalIgnoreCase))
					{
						ship.HangarBlockCount++;
					}
					else if (string.Equals(poly, "DCLockerState", StringComparison.OrdinalIgnoreCase))
					{
						int.TryParse(se.Element("RestoresConsumed")?.Value, out int used);
						ship.DcRestoresUsed += Math.Max(0, used);
					}
					else if (string.Equals(poly, "SavedComponentMagazineState", StringComparison.OrdinalIgnoreCase))
					{
						var expendedMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
						XElement statesEl = se.Element("States");
						if (statesEl != null)
						{
							foreach (XElement st in statesEl.Elements("State"))
							{
								string mk = st.Element("MagazineKey")?.Value?.Trim();
								int.TryParse(st.Element("Expended")?.Value, out int exp);
								if (!string.IsNullOrEmpty(mk)) expendedMap[mk] = exp;
							}
						}

						XElement magsEl = se.Element("Mags");
						if (magsEl != null)
						{
							foreach (XElement mag in magsEl.Elements("Mag"))
							{
								string mk = mag.Element("MagazineKey")?.Value?.Trim() ?? "";
								string munKey = mag.Element("MunitionKey")?.Value?.Trim() ?? "";
								int.TryParse(mag.Element("Quantity")?.Value, out int qty);
								expendedMap.TryGetValue(mk, out int exp);

								CatalogMunition munDef = WarRoomCatalog.GetMunition(munKey);
								string munName = munDef != null && !string.IsNullOrWhiteSpace(munDef.Name)
									? munDef.Name
									: CleanModPrefix(munKey);

								ship.Magazines.Add(new AmmoStateInfo
								{
									MagazineKey = mk,
									MunitionKey = munKey,
									DisplayName = munName,
									InitialQty = qty,
									Expended = Math.Max(0, exp)
								});
							}
						}
					}
				}
			}
		}

		ship.ConsumedFuel = ParseFloat(valEl.Element("Resources")?.Element("ConsumedFuel")?.Value);
	}

	private static void EstimateRepairAndResupplyCosts(ParsedShipState s, CampaignRules rules)
	{
		rules ??= new CampaignRules();
		if (s.IsDestroyed)
		{
			s.EstimatedRepairComponents = 0;
			s.EstimatedRepairCredits = 0;
			s.EstimatedResupplyComponents = 0;
			s.EstimatedResupplyCredits = 0;
			return;
		}

		float basePts = Math.Max(1f, rules.RepairSizeScaleBasePoints);
		float minScale = Math.Max(0.1f, rules.RepairSizeScaleMin);
		float maxScale = Math.Max(minScale, rules.RepairSizeScaleMax);
		float sizeScale = Math.Clamp(s.PointCost / basePts, minScale, maxScale);
		double roundStep = Math.Max(1.0, rules.CreditRoundingStep);

		int destParts = s.DestroyedPartCount;
		int dmgParts = s.DamagedParts.Count - destParts;

		double rawComp = (destParts * rules.RepairCompPerDestroyedPart +
						  dmgParts * rules.RepairCompPerDamagedPart +
						  s.DcRestoresUsed * rules.RepairCompPerDcRestore) * sizeScale;

		double rawCred = (destParts * rules.RepairCreditsPerDestroyedPart +
						  dmgParts * rules.RepairCreditsPerDamagedPart +
						  s.CrewLost * rules.RepairCreditsPerCrewLost) * sizeScale;

		s.EstimatedRepairComponents = s.HasAnyDamage ? Math.Max(1, (int)Math.Ceiling(rawComp)) : 0;
		s.EstimatedRepairCredits = s.HasAnyDamage ? Math.Max((int)roundStep, (int)(Math.Ceiling(rawCred / roundStep) * roundStep)) : 0;

		double spentPoints = 0;
		foreach (AmmoStateInfo mag in s.Magazines)
		{
			if (mag.Expended <= 0) continue;

			if (mag.TemplatePointCost > 0f)
			{
				spentPoints += mag.Expended * mag.TemplatePointCost;
				continue;
			}

			CatalogMunition munDef = WarRoomCatalog.GetMunition(mag.MunitionKey);
			if (munDef != null && munDef.PointCost > 0)
			{
				spentPoints += mag.Expended * munDef.PointsPerRound;
			}
			else
			{
				bool isMissileOrBomb =
					mag.MunitionKey.Contains("$MODMIS$", StringComparison.OrdinalIgnoreCase) ||
					mag.DisplayName.Contains("Missile", StringComparison.OrdinalIgnoreCase) ||
					mag.DisplayName.Contains("Bomb", StringComparison.OrdinalIgnoreCase) ||
					mag.DisplayName.Contains("Rocket", StringComparison.OrdinalIgnoreCase) ||
					mag.DisplayName.Contains("Torpedo", StringComparison.OrdinalIgnoreCase) ||
					mag.DisplayName.Contains("Decoy", StringComparison.OrdinalIgnoreCase);

				if (isMissileOrBomb) spentPoints += mag.Expended * 2.0;
				else if (mag.InitialQty >= 1000) spentPoints += mag.Expended / 250.0;
				else spentPoints += mag.Expended / 25.0;
			}
		}

		s.EstimatedResupplyComponents = spentPoints > 0 ? Math.Max(1, (int)Math.Ceiling(spentPoints * rules.ResupplyCompPerMunitionPoint)) : 0;
		s.EstimatedResupplyCredits = spentPoints > 0 ? Math.Max((int)roundStep, (int)(Math.Ceiling(spentPoints * rules.ResupplyCreditsPerMunitionPoint / roundStep) * roundStep)) : 0;
	}

	// --- 3. XML REPAIR & RESUPPLY PATCHER (Debuff-Safe + Exact StructureHP Clamp) ---

	public static string PatchShipInSave(
		XDocument doc,
		string shipKey,
		bool repairHullAndParts,
		bool resupplyAmmo,
		bool fullResetToFleet)
	{
		if (doc?.Root == null || string.IsNullOrEmpty(shipKey)) return "Invalid save or ship key.";

		XElement stateShip = doc.Descendants("FleetState")
			.SelectMany(fs => fs.Elements("Ship"))
			.FirstOrDefault(s => string.Equals(s.Element("Key")?.Value?.Trim(), shipKey, StringComparison.OrdinalIgnoreCase));

		if (stateShip == null)
			return "Ship entry was not found in <FleetState> (already clean or factory-fresh).";

		if (fullResetToFleet)
		{
			stateShip.Remove();
			return "Removed ship from <FleetState> (will spawn factory-fresh from .fleet).";
		}

		XElement valEl = stateShip.Element("Value");
		if (valEl == null) return "Ship <Value> block missing.";

		// Resolve HullType from matching <Fleet>/<Ships>/<Ship> so we can restore exact StructureHP
		string hullKey = doc.Descendants("Fleet")
			.SelectMany(f => f.Element("Ships")?.Elements("Ship") ?? Enumerable.Empty<XElement>())
			.FirstOrDefault(s => string.Equals(s.Element("Key")?.Value?.Trim(), shipKey, StringComparison.OrdinalIgnoreCase))
			?.Element("HullType")?.Value?.Trim() ?? "";
		CatalogHull hullDef = WarRoomCatalog.GetHull(hullKey);

		List<string> actions = new List<string>();

		if (repairHullAndParts)
		{
			XElement dmgEl = valEl.Element("Damage");
			if (dmgEl != null)
			{
				dmgEl.Element("Parts")?.RemoveNodes();
				dmgEl.Element("Armor")?.RemoveNodes();
				if (hullDef != null && hullDef.StructureHP > 0f && dmgEl.Element("StructureHP") != null)
					dmgEl.Element("StructureHP").Value = hullDef.StructureHP.ToString(CultureInfo.InvariantCulture);
			}

			XElement gs = valEl.Element("GameState");
			if (gs != null)
			{
				if (gs.Element("Eliminated") != null) gs.Element("Eliminated").Value = "NotEliminated";
				if (gs.Element("ActiveSelf") != null) gs.Element("ActiveSelf").Value = "true";
				if (gs.Element("LaunchedLifeboats") != null) gs.Element("LaunchedLifeboats").Value = "false";
				if (gs.Element("LifeboatsDisabled") != null) gs.Element("LifeboatsDisabled").Value = "false";
				gs.Element("DCState")?.Element("RestoreParts")?.RemoveNodes();
				gs.Element("DCState")?.Element("PriorityParts")?.RemoveNodes();
			}

			XElement crewAssigns = valEl.Element("CrewState")?.Element("Assignments");
			if (crewAssigns != null)
			{
				foreach (XElement rem in crewAssigns.Descendants("Remove"))
					rem.Value = "0";
			}

			foreach (XElement dc in valEl.Descendants("StateElement")
				.Where(se => string.Equals(se.Attribute("PolyType")?.Value, "DCLockerState", StringComparison.OrdinalIgnoreCase)))
			{
				XElement rc = dc.Element("RestoresConsumed");
				if (rc != null) rc.Value = "0";
			}

			// Clear component debuffs (fires, shorts, criticals) so repaired parts don't spawn burning
			foreach (XElement debuffState in valEl.Descendants("StateElement")
				.Where(se => string.Equals(se.Attribute("PolyType")?.Value, "SavedComponentDebuffState", StringComparison.OrdinalIgnoreCase)))
			{
				foreach (XElement child in debuffState.Elements().Where(e => e.Name.LocalName != "NextDebuffID").ToList())
					child.Remove();
				XElement nextId = debuffState.Element("NextDebuffID");
				if (nextId != null) nextId.Value = "0";
			}

			actions.Add("repaired hull/parts/armor, cleared debuffs & restored crew/DC");
		}

		if (resupplyAmmo)
		{
			int magsReset = 0;
			foreach (XElement magState in valEl.Descendants("StateElement")
				.Where(se => string.Equals(se.Attribute("PolyType")?.Value, "SavedComponentMagazineState", StringComparison.OrdinalIgnoreCase)))
			{
				foreach (XElement exp in magState.Descendants("Expended"))
				{
					if (exp.Value != "0")
					{
						exp.Value = "0";
						magsReset++;
					}
				}
			}
			actions.Add($"resupplied {magsReset} magazine(s)");
		}

		return actions.Count > 0 ? string.Join("; ", actions) : "No changes applied.";
	}

	// --- 3B. PRE-BATTLE COMPILER: APPLY ALL DASHBOARD REPAIRS & FIELD PATCHES TO XML (2.4) ---

	public static List<string> CompileLedgerRepairsToSave(XDocument doc, CampaignLedger ledger)
	{
		List<string> log = new List<string>();
		if (doc?.Root == null || ledger == null) return log;

		CampaignRules rules = ledger.Rules ?? new CampaignRules();

		// 1. Remove scrapped/towed ships marked in RemovedXmlShipKeys
		if (ledger.RemovedXmlShipKeys != null && ledger.RemovedXmlShipKeys.Count > 0)
		{
			foreach (string deadKey in ledger.RemovedXmlShipKeys.ToList())
			{
				XElement stShip = FindFleetStateShip(doc, deadKey);
				if (stShip != null)
				{
					stShip.Remove();
					log.Add($"Removed scrapped/towed ship key '{deadKey}' from <FleetState>.");
				}
			}
			ledger.RemovedXmlShipKeys.Clear();
		}

		// 2. Patch every tracked ship in CampaignLedger
		foreach (Fleet fl in ledger.Fleets)
		{
			foreach (Ship sh in fl.Ships)
			{
				if (string.IsNullOrWhiteSpace(sh.LastXmlShipKey)) continue;

				if (sh.PendingXmlRemoveFromSave)
				{
					XElement rm = FindFleetStateShip(doc, sh.LastXmlShipKey);
					if (rm != null)
					{
						rm.Remove();
						log.Add($"{sh.Name}: removed from <FleetState> (towed/removed).");
					}
					sh.PendingXmlRemoveFromSave = false;
					continue;
				}

				if (sh.PendingXmlFullOverhaul)
				{
					string msg = PatchShipInSave(doc, sh.LastXmlShipKey, repairHullAndParts: true, resupplyAmmo: sh.PendingXmlAmmoResupply, fullResetToFleet: false);
					log.Add($"{sh.Name}: Wharf overhaul compiled ({msg}).");
					sh.PendingXmlFullOverhaul = false;
					sh.PendingXmlAmmoResupply = false;
					sh.PendingXmlSyncRestores = false;
					foreach (ShipPartStatus p in sh.DamagedParts) p.NeedsXmlPatch = false;
					continue;
				}

				XElement stateShip = FindFleetStateShip(doc, sh.LastXmlShipKey);
				XElement valEl = stateShip?.Element("Value");
				if (valEl == null) continue;

				// A. Field-repaired individual parts (verified RepairFloor/MinHP lock + debuff wipe)
				int partsPatched = 0;
				XElement partsRoot = valEl.Element("Damage")?.Element("Parts");
				if (partsRoot != null && sh.DamagedParts != null)
				{
					foreach (ShipPartStatus p in sh.DamagedParts.Where(x => x.NeedsXmlPatch))
					{
						XElement partEl = partsRoot.Elements("SerializedPartDamage")
							.FirstOrDefault(e => string.Equals(e.Element("Key")?.Value?.Trim(), p.PartKey, StringComparison.OrdinalIgnoreCase));
						if (partEl == null) continue;

						float maxHp = p.EstimatedMaxHP > 0f ? p.EstimatedMaxHP : p.HP;
						float targetHp = Math.Clamp(p.HP, 0f, maxHp);
						float lockedFloor = (targetHp >= maxHp - 0.05f)
							? maxHp
							: Math.Max(0f, targetHp - maxHp * rules.NebulousRepairBoundPercent);

						if (partEl.Element("Destroyed") != null) partEl.Element("Destroyed").Value = p.Destroyed ? "true" : "false";
						if (partEl.Element("HP") != null) partEl.Element("HP").Value = targetHp.ToString("0.###", CultureInfo.InvariantCulture);
						if (partEl.Element("RepairFloor") != null) partEl.Element("RepairFloor").Value = lockedFloor.ToString("0.###", CultureInfo.InvariantCulture);
						if (partEl.Element("MinHP") != null) partEl.Element("MinHP").Value = lockedFloor.ToString("0.###", CultureInfo.InvariantCulture);

						ClearComponentDebuffs(valEl, p.PartKey);
						p.NeedsXmlPatch = false;
						partsPatched++;
					}
				}

				if (partsPatched > 0)
					log.Add($"{sh.Name}: compiled {partsPatched} field-repaired part(s) with locked DC repair caps.");

				// B. Sync DC Locker RestoresConsumed after field repairs or Restore crafting
				if (sh.PendingXmlSyncRestores || partsPatched > 0)
				{
					SyncShipDcLockerRestores(doc, valEl, sh);
					sh.PendingXmlSyncRestores = false;
				}

				// C. Ammo resupply only
				if (sh.PendingXmlAmmoResupply)
				{
					string msg = PatchShipInSave(doc, sh.LastXmlShipKey, repairHullAndParts: false, resupplyAmmo: true, fullResetToFleet: false);
					log.Add($"{sh.Name}: {msg}.");
					sh.PendingXmlAmmoResupply = false;
				}
			}
		}

		return log;
	}

	private static XElement FindFleetStateShip(XDocument doc, string shipKey)
	{
		return doc.Descendants("FleetState")
			.SelectMany(fs => fs.Elements("Ship"))
			.FirstOrDefault(s => string.Equals(s.Element("Key")?.Value?.Trim(), shipKey, StringComparison.OrdinalIgnoreCase));
	}

	private static void ClearComponentDebuffs(XElement shipValEl, string componentKey)
	{
		XElement comp = shipValEl.Element("Components")?.Elements("Component")
			.FirstOrDefault(c => string.Equals(c.Element("Key")?.Value?.Trim(), componentKey, StringComparison.OrdinalIgnoreCase));
		if (comp == null) return;

		foreach (XElement debuffState in comp.Descendants("StateElement")
			.Where(se => string.Equals(se.Attribute("PolyType")?.Value, "SavedComponentDebuffState", StringComparison.OrdinalIgnoreCase)))
		{
			foreach (XElement child in debuffState.Elements().Where(e => e.Name.LocalName != "NextDebuffID").ToList())
				child.Remove();
			XElement nextId = debuffState.Element("NextDebuffID");
			if (nextId != null) nextId.Value = "0";
		}
	}

	private static void SyncShipDcLockerRestores(XDocument doc, XElement shipValEl, Ship ship)
	{
		var socketCompMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		XElement fleetShip = doc.Descendants("Fleet")
			.SelectMany(f => f.Element("Ships")?.Elements("Ship") ?? Enumerable.Empty<XElement>())
			.FirstOrDefault(s => string.Equals(s.Element("Key")?.Value?.Trim(), ship.LastXmlShipKey, StringComparison.OrdinalIgnoreCase));

		foreach (XElement sock in fleetShip?.Element("SocketMap")?.Elements("HullSocket") ?? Enumerable.Empty<XElement>())
		{
			string sk = sock.Element("Key")?.Value?.Trim();
			string cn = sock.Element("ComponentName")?.Value?.Trim();
			if (!string.IsNullOrEmpty(sk) && !string.IsNullOrEmpty(cn)) socketCompMap[sk] = cn;
		}

		int consumedToDistribute = Math.Max(0, ship.FieldRestoresCapacity - ship.FieldRestoresAvailable);

		foreach (XElement comp in shipValEl.Element("Components")?.Elements("Component") ?? Enumerable.Empty<XElement>())
		{
			XElement dcState = comp.Descendants("StateElement")
				.FirstOrDefault(se => string.Equals(se.Attribute("PolyType")?.Value, "DCLockerState", StringComparison.OrdinalIgnoreCase));
			if (dcState == null) continue;

			string sk = comp.Element("Key")?.Value?.Trim() ?? "";
			CatalogComponent compDef = socketCompMap.TryGetValue(sk, out string rawKey) ? WarRoomCatalog.GetComponent(rawKey) : null;
			if (compDef != null && !compDef.DcCanRestore) continue;

			int lockerCap = compDef != null && compDef.DcRestoreCapacity > 0 ? compDef.DcRestoreCapacity : 5;
			int assign = Math.Min(lockerCap, consumedToDistribute);
			consumedToDistribute -= assign;

			XElement rc = dcState.Element("RestoresConsumed");
			if (rc != null) rc.Value = assign.ToString(CultureInfo.InvariantCulture);
		}
	}

	// --- 4. CARRIER .FLEET AIR-WING READER & PATCHER ---

	public static List<CarrierAirWingInfo> ReadCarrierAirWings(XDocument fleetDoc)
	{
		List<CarrierAirWingInfo> carriers = new List<CarrierAirWingInfo>();
		if (fleetDoc?.Root == null || fleetDoc.Root.Name.LocalName != "Fleet") return carriers;

		XElement shipsEl = fleetDoc.Root.Element("Ships");
		if (shipsEl == null) return carriers;

		foreach (XElement shipEl in shipsEl.Elements("Ship"))
		{
			List<XElement> hangars = shipEl.Descendants("ComponentData")
				.Where(cd => cd.Attributes().Any(a => a.Name.LocalName == "type" && a.Value == "CraftHangarData"))
				.ToList();

			if (hangars.Count == 0) continue;

			CarrierAirWingInfo info = new CarrierAirWingInfo
			{
				ShipKey = shipEl.Element("Key")?.Value?.Trim() ?? "",
				ShipName = shipEl.Element("Name")?.Value?.Trim() ?? "Unnamed Carrier",
				HullType = CleanModPrefix(shipEl.Element("HullType")?.Value?.Trim() ?? ""),
				HangarSocketCount = hangars.Count
			};

			Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			foreach (XElement stored in hangars.SelectMany(h => h.Descendants("SavedStoredCraft")))
			{
				string rawKey = stored.Element("CraftTemplateKey")?.Value?.Trim();
				if (string.IsNullOrEmpty(rawKey)) continue;
				counts[rawKey] = counts.TryGetValue(rawKey, out int cur) ? cur + 1 : 1;
			}

			foreach (var kv in counts.OrderByDescending(k => k.Value))
			{
				info.CraftGroups.Add(new CarrierCraftGroup
				{
					RawKey = kv.Key,
					DisplayName = CleanModPrefix(kv.Key),
					CurrentCount = kv.Value
				});
			}

			carriers.Add(info);
		}

		return carriers;
	}

	public static string PatchCarrierAirWing(XDocument fleetDoc, string shipKey, Dictionary<string, int> targetCounts)
	{
		if (fleetDoc?.Root == null) return "No .fleet document loaded.";

		XElement shipEl = fleetDoc.Root.Element("Ships")?.Elements("Ship")
			.FirstOrDefault(s => string.Equals(s.Element("Key")?.Value?.Trim(), shipKey, StringComparison.OrdinalIgnoreCase));

		if (shipEl == null) return "Carrier ship not found in .fleet file.";

		List<XElement> storedContainers = shipEl.Descendants("ComponentData")
			.Where(cd => cd.Attributes().Any(a => a.Name.LocalName == "type" && a.Value == "CraftHangarData"))
			.Select(cd =>
			{
				XElement sc = cd.Element("StoredCraft");
				if (sc == null) { sc = new XElement("StoredCraft"); cd.Add(sc); }
				return sc;
			})
			.ToList();

		if (storedContainers.Count == 0) return "No CraftHangarData sockets found on carrier.";

		int totalRemoved = 0;
		int totalAdded = 0;

		foreach (var kv in targetCounts)
		{
			string rawKey = kv.Key;
			int desired = Math.Max(0, kv.Value);

			List<XElement> existing = storedContainers
				.SelectMany(sc => sc.Elements("SavedStoredCraft"))
				.Where(e => string.Equals(e.Element("CraftTemplateKey")?.Value?.Trim(), rawKey, StringComparison.OrdinalIgnoreCase))
				.ToList();

			int diff = desired - existing.Count;
			if (diff < 0)
			{
				int toRemove = -diff;
				for (int i = existing.Count - 1; i >= 0 && toRemove > 0; i--)
				{
					existing[i].Remove();
					toRemove--;
					totalRemoved++;
				}
			}
			else if (diff > 0)
			{
				// Prefer adding into a hangar that already hosts this craft type, else the first hangar
				XElement preferredContainer = existing.FirstOrDefault()?.Parent ?? storedContainers[0];
				for (int i = 0; i < diff; i++)
				{
					preferredContainer.Add(new XElement("SavedStoredCraft",
						new XElement("CraftTemplateKey", rawKey)));
					totalAdded++;
				}
			}
		}

		return $"Patched carrier air wing (-{totalRemoved} lost, +{totalAdded} added).";
	}

	// --- 4B. SCAVENGE GENERATOR (2.3c / 2.4 — Catalog-Aware & Rule-Driven) ---

	public static ScavengeRollResult GenerateEnemyScavenge(
		List<ParsedShipState> enemyShips,
		HashSet<string> enabledShipKeys,
		List<ParsedShipState> alliedShips,
		string outcome,
		Random rng = null,
		CampaignRules rules = null,
		List<ShipClassDef> availableClasses = null)
	{
		WarRoomCatalog.EnsureLoaded();
		rng ??= new Random();
		rules ??= new CampaignRules();
		ScavengeRollResult result = new ScavengeRollResult();

		double outcomeMult = outcome switch
		{
			"Victory" => rules.ScavengeVictoryMult,
			"Withdrawal" => rules.ScavengeWithdrawalMult,
			"Defeat" => rules.ScavengeDefeatMult,
			_ => 0.75
		};

		var alliedMunKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var alliedAmmoSigs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		if (alliedShips != null)
		{
			foreach (ParsedShipState ally in alliedShips)
			{
				foreach (AmmoStateInfo mag in ally.Magazines)
				{
					alliedMunKeys.Add(mag.MunitionKey);
					alliedMunKeys.Add(mag.DisplayName);

					CatalogMunition def = WarRoomCatalog.GetMunition(mag.MunitionKey);
					if (def != null && !string.IsNullOrWhiteSpace(def.CompatibilitySignature))
						alliedAmmoSigs.Add(def.CompatibilitySignature);
				}
			}
		}

		var ammoPool = new Dictionary<string, SalvagedMunitionEntry>(StringComparer.OrdinalIgnoreCase);

		foreach (ParsedShipState enemy in enemyShips)
		{
			if (enabledShipKeys == null || !enabledShipKeys.Contains(enemy.ShipKey))
				continue;

			double classMult = EngineeringMath.GetEffectiveScavengeMultiplier(enemy.MappedClass, availableClasses);

			double structRatio = (enemy.MaxStructureHP > 0f)
				? Math.Clamp(enemy.StructureHP / enemy.MaxStructureHP, 0f, 1f)
				: (enemy.StructureHP > 1000f ? 0.75 : 0.45);

			double hullIntegrityMult = enemy.IsAnnihilated
				? rules.ScavengeAnnihilatedMult
				: (enemy.IsEvacuated ? rules.ScavengeEvacuatedMult : (rules.ScavengeDamagedBaseMult + rules.ScavengeDamagedStructScale * structRatio));

			double intactCompRatio = enemy.TotalSocketComponents > 0
				? Math.Max(0.15, 1.0 - (double)enemy.DestroyedSocketComponents / enemy.TotalSocketComponents)
				: 0.35;

			double varSpan = Math.Max(0.01, rules.ScavengeVarianceMax - rules.ScavengeVarianceMin);
			double Variance() => rules.ScavengeVarianceMin + rng.NextDouble() * varSpan;
			double ptsFactor = Math.Max(150, enemy.PointCost) / 100.0;
			double roundStep = Math.Max(1.0, rules.CreditRoundingStep);

			int min = (int)Math.Round(ptsFactor * rules.ScavengeMineralsPer100Pts * classMult * hullIntegrityMult * outcomeMult * Variance());
			int comp = (int)Math.Round(ptsFactor * rules.ScavengeComponentsPer100Pts * classMult * (0.45 + intactCompRatio) * hullIntegrityMult * outcomeMult * Variance());
			int fuel = (int)Math.Round(ptsFactor * rules.ScavengeFuelPer100Pts * classMult * hullIntegrityMult * outcomeMult * Variance());
			int gas = (int)Math.Round(ptsFactor * rules.ScavengeGasPer100Pts * classMult * hullIntegrityMult * outcomeMult * Variance());
			int cred = (int)(Math.Round((ptsFactor * rules.ScavengeCreditsPer100Pts * classMult * outcomeMult * Variance()) / roundStep) * roundStep);

			result.Minerals += Math.Max(0, min);
			result.Components += Math.Max(0, comp);
			result.Fuel += Math.Max(0, fuel);
			result.Gas += Math.Max(0, gas);
			result.Credits += Math.Max(0, cred);

			List<string> shipAmmoNotes = new List<string>();
			foreach (AmmoStateInfo mag in enemy.Magazines)
			{
				if (mag.Remaining <= 0) continue;

				CatalogMunition munDef = WarRoomCatalog.GetMunition(mag.MunitionKey);
				bool sigMatch = munDef != null &&
								!string.IsNullOrWhiteSpace(munDef.CompatibilitySignature) &&
								alliedAmmoSigs.Contains(munDef.CompatibilitySignature);

				bool isCompatible = alliedMunKeys.Count == 0 ||
									alliedMunKeys.Contains(mag.MunitionKey) ||
									alliedMunKeys.Contains(mag.DisplayName) ||
									sigMatch;

				double baseChance = isCompatible ? rules.ScavengeCompatibleAmmoChance : rules.ScavengeForeignAmmoChance;
				double recoveryChance = baseChance * hullIntegrityMult * outcomeMult;
				if (rng.NextDouble() > recoveryChance) continue;

				double yieldSpan = Math.Max(0.0, rules.ScavengeAmmoYieldMax - rules.ScavengeAmmoYieldMin);
				double yieldFrac = (rules.ScavengeAmmoYieldMin + rng.NextDouble() * yieldSpan) * hullIntegrityMult;
				int qty = Math.Max(1, (int)Math.Round(mag.Remaining * yieldFrac));

				if (qty > 100) qty = (qty / 50) * 50;
				else if (qty > 20) qty = (qty / 5) * 5;

				if (!ammoPool.TryGetValue(mag.DisplayName, out SalvagedMunitionEntry entry))
				{
					entry = new SalvagedMunitionEntry
					{
						MunitionKey = mag.MunitionKey,
						DisplayName = mag.DisplayName,
						IsCompatible = isCompatible
					};
					ammoPool[mag.DisplayName] = entry;
				}
				entry.Quantity += qty;
				shipAmmoNotes.Add($"{qty}x {mag.DisplayName}");
			}

			string ammoStr = shipAmmoNotes.Count > 0 ? $" | Ammo: {string.Join(", ", shipAmmoNotes.Take(3))}" : "";
			result.BreakdownLines.Add(
				$"[b]{enemy.Name}[/b] [{enemy.MappedClass}, {enemy.StatusBadge}] → " +
				$"M:{min} G:{gas} C:{comp} F:{fuel} Cr:{cred}{ammoStr}");
		}

		result.Consumables.AddRange(ammoPool.Values
			.OrderByDescending(c => c.IsCompatible)
			.ThenByDescending(c => c.Quantity));

		return result;
	}

	// --- 5. PARSE .fleet XML -> CampaignLedger Fleet ---

	public static FleetImportResult ParseFleetFile(XDocument doc, List<ShipClassDef> availableClasses)
	{
		WarRoomCatalog.EnsureLoaded();
		if (doc?.Root == null || doc.Root.Name.LocalName != "Fleet")
			return null;

		XElement root = doc.Root;
		string fleetName = root.Element("Name")?.Value?.Trim();
		if (string.IsNullOrEmpty(fleetName)) fleetName = "Imported Fleet";

		int.TryParse(root.Element("TotalPoints")?.Value, out int totalPts);
		string factionKey = root.Element("FactionKey")?.Value?.Trim() ?? "Unknown";

		FleetImportResult result = new FleetImportResult
		{
			ParsedFleet = new Fleet { Name = fleetName },
			FactionKey = factionKey,
			TotalPoints = totalPts
		};

		List<CraftTemplateInfo> templates = ParseCraftTemplates(root);
		foreach (CraftTemplateInfo tpl in templates)
		{
			string framePart = !string.IsNullOrEmpty(tpl.FrameModel)
				? $"{tpl.FrameModel}" + (string.IsNullOrEmpty(tpl.FrameClass) ? "" : $" / {tpl.FrameClass}")
				: "Spacecraft";
			string loadoutsPart = tpl.Loadouts.Count > 0
				? $" | Loadouts: {string.Join(", ", tpl.Loadouts)}"
				: "";
			result.CraftTemplateLines.Add($"[b]{tpl.Nickname}[/b] ({framePart}, {tpl.Cost} pts/craft){loadoutsPart}");
		}

		XElement shipsRoot = root.Element("Ships");
		if (shipsRoot == null) return result;

		foreach (XElement shipEl in shipsRoot.Elements("Ship"))
		{
			string shipName = shipEl.Element("Name")?.Value?.Trim() ?? "Unnamed Ship";
			string hullType = shipEl.Element("HullType")?.Value?.Trim() ?? "Unknown";
			string shipNum = shipEl.Element("Number")?.Value?.Trim() ?? "";
			int.TryParse(shipEl.Element("Cost")?.Value, out int cost);

			Dictionary<string, int> craftTotals = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			foreach (XElement storedCraft in shipEl.Descendants("SavedStoredCraft"))
			{
				string key = CleanModPrefix(storedCraft.Element("CraftTemplateKey")?.Value?.Trim() ?? "");
				if (!string.IsNullOrEmpty(key))
				{
					craftTotals[key] = craftTotals.TryGetValue(key, out int cur) ? cur + 1 : 1;
				}
			}

			bool hasHangarModule = shipEl.Descendants("ComponentData")
				.Any(cd => cd.Attributes().Any(a => a.Name.LocalName == "type" && a.Value == "CraftHangarData"));

			bool isCarrierShip = craftTotals.Count > 0 ||
								 hasHangarModule ||
								 shipEl.Element("TemplateSpacecraftTypes")?.HasElements == true ||
								 hullType.Contains("Carrier", StringComparison.OrdinalIgnoreCase);

			if (isCarrierShip) result.HasCarriersOrCraft = true;

			CatalogHull hullDef = WarRoomCatalog.GetHull(hullType);
			string classLookupKey = hullDef != null && !string.IsNullOrWhiteSpace(hullDef.Classification)
				? hullDef.Classification
				: hullType;
			string mappedClass = MapHullToShipClass(classLookupKey, availableClasses, isCarrierShip);

			int totalRestoreCap = 0;
			XElement socketMap = shipEl.Element("SocketMap");
			if (socketMap != null)
			{
				foreach (XElement sock in socketMap.Elements("HullSocket"))
				{
					string rawComp = sock.Element("ComponentName")?.Value?.Trim() ?? "";
					CatalogComponent compDef = WarRoomCatalog.GetComponent(rawComp);
					if (compDef != null && compDef.IsDCLocker && compDef.DcCanRestore)
						totalRestoreCap += compDef.DcRestoreCapacity;
				}
			}

			Dictionary<string, int> ammoTotals = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			foreach (XElement mag in shipEl.Descendants("MagSaveData"))
			{
				string munition = CleanModPrefix(mag.Element("MunitionKey")?.Value?.Trim() ?? "");
				int.TryParse(mag.Element("Quantity")?.Value, out int qty);
				if (!string.IsNullOrEmpty(munition) && qty > 0)
				{
					ammoTotals[munition] = ammoTotals.TryGetValue(munition, out int cur) ? cur + qty : qty;
				}
			}

			List<string> craftParts = new List<string>();
			int totalCraftCount = 0;
			foreach (var kv in craftTotals.OrderByDescending(k => k.Value))
			{
				totalCraftCount += kv.Value;
				CraftTemplateInfo matchedTpl = MatchCraftTemplate(kv.Key, templates);
				if (matchedTpl != null && !string.IsNullOrEmpty(matchedTpl.FrameModel))
					craftParts.Add($"{kv.Value}x {kv.Key} ({matchedTpl.FrameModel})");
				else
					craftParts.Add($"{kv.Value}x {kv.Key}");
			}

			List<string> ammoParts = ammoTotals
				.OrderByDescending(kv => kv.Value)
				.Select(kv => $"{kv.Value}x {kv.Key}")
				.ToList();

			string hullShort = CleanModPrefix(hullType);
			List<string> noteSegments = new List<string> { $"{hullShort} ({cost} pts)" };
			if (craftParts.Count > 0) noteSegments.Add($"Craft ({totalCraftCount}): {string.Join(", ", craftParts)}");
			if (ammoParts.Count > 0) noteSegments.Add($"Ammo: {string.Join(", ", ammoParts)}");

			string xmlShipKey = shipEl.Element("Key")?.Value?.Trim() ?? "";
			ShipClassDef classDef = availableClasses?.FirstOrDefault(c => c.ClassName.Equals(mappedClass, StringComparison.OrdinalIgnoreCase));
			bool isTender = classDef?.IsReplenishmentVessel ?? false;
			int tenderCap = isTender ? (classDef.DefaultTenderRestores > 0 ? classDef.DefaultTenderRestores : 12) : 0;

			Ship importedShip = new Ship
			{
				Name = string.IsNullOrEmpty(shipNum) ? shipName : $"{shipName} ({shipNum})",
				ShipClass = mappedClass,
				AmmoLoad = string.Join(" | ", noteSegments),
				LastXmlShipKey = xmlShipKey,
				SourceFleetName = result.ParsedFleet.Name ?? "",
				HullSaveKey = hullType,
				PointCost = cost > 0 ? cost : (hullDef?.PointCost ?? 0),
				MaxStructureHP = hullDef?.StructureHP ?? 0f,
				StructureHP = hullDef?.StructureHP ?? 0f,
				FieldRestoresCapacity = totalRestoreCap,
				FieldRestoresAvailable = totalRestoreCap,
				IsReplenishmentVessel = isTender,
				IsVirtualOffMap = classDef?.IsVirtualOffMap ?? false,
				TenderRestoreCapacity = tenderCap,
				TenderRestorePool = tenderCap
			};

			result.ParsedFleet.Ships.Add(importedShip);

			StringBuilder line = new StringBuilder();
			line.Append($"[b]{importedShip.Name}[/b]  [{mappedClass}]  ({hullShort}, {cost} pts)");
			if (craftParts.Count > 0)
				line.Append($"\n    [color=#ffcc55]Air Wing ({totalCraftCount}):[/color] {string.Join(", ", craftParts)}");
			if (ammoParts.Count > 0)
				line.Append($"\n    [color=#9bb4cc]Ammo:[/color] {string.Join(", ", ammoParts)}");

			result.ShipLines.Add(line.ToString());
		}

		return result;
	}

	private static List<CraftTemplateInfo> ParseCraftTemplates(XElement fleetRoot)
	{
		List<CraftTemplateInfo> list = new List<CraftTemplateInfo>();
		XElement craftTypes = fleetRoot.Element("CraftTypes");
		if (craftTypes == null) return list;

		foreach (XElement tpl in craftTypes.Elements("CraftTemplate"))
		{
			CraftTemplateInfo info = new CraftTemplateInfo
			{
				Nickname = tpl.Element("Nickname")?.Value?.Trim() ?? "Unnamed Craft",
				DesignationSuffix = tpl.Element("DesignationSuffix")?.Value?.Trim() ?? ""
			};
			int.TryParse(tpl.Element("Cost")?.Value, out int cost);
			info.Cost = cost;

			string longDesc = tpl.Element("LongDescription")?.Value ?? "";
			info.FrameModel = ExtractDescStat(longDesc, "$CRAFTSTAT_FRAMEMODEL:");
			info.FrameClass = ExtractDescStat(longDesc, "$CRAFTSTAT_FRAMECLASS:");
			if (string.IsNullOrEmpty(info.FrameModel))
			{
				info.FrameModel = CleanModPrefix(tpl.Element("FrameKey")?.Value?.Trim() ?? "");
			}

			XElement loadoutsEl = tpl.Element("Loadouts");
			if (loadoutsEl != null)
			{
				foreach (XElement lo in loadoutsEl.Elements("CraftLoadout"))
				{
					string loName = lo.Element("LoadoutName")?.Value?.Trim();
					if (!string.IsNullOrWhiteSpace(loName))
						info.Loadouts.Add(loName);
				}
			}

			list.Add(info);
		}

		return list;
	}

	private static string ExtractDescStat(string longDesc, string prefix)
	{
		if (string.IsNullOrEmpty(longDesc)) return "";
		foreach (string rawLine in longDesc.Split('\n'))
		{
			string line = rawLine.Trim();
			if (line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
				return line.Substring(prefix.Length).Trim();
		}
		return "";
	}

	private static CraftTemplateInfo MatchCraftTemplate(string craftKey, List<CraftTemplateInfo> templates)
	{
		if (string.IsNullOrWhiteSpace(craftKey) || templates == null) return null;
		foreach (CraftTemplateInfo tpl in templates)
		{
			if (!string.IsNullOrWhiteSpace(tpl.Nickname) &&
				(craftKey.Equals(tpl.Nickname, StringComparison.OrdinalIgnoreCase) ||
				 craftKey.EndsWith(" " + tpl.Nickname, StringComparison.OrdinalIgnoreCase)))
			{
				return tpl;
			}
		}
		return null;
	}

	public static Fleet BuildFleetFromParsedPlayer(
		ParsedPlayerReport player,
		List<ShipClassDef> availableClasses,
		CampaignRules rules = null)
	{
		if (player == null) return null;
		rules ??= new CampaignRules();

		string fleetName = string.IsNullOrWhiteSpace(player.FleetName)
			? $"{player.Name} Fleet"
			: player.FleetName;

		Fleet fleet = new Fleet { Name = fleetName };

		foreach (ParsedShipState parsed in player.Ships)
		{
			ShipClassDef classDef = availableClasses?.FirstOrDefault(c =>
				c.ClassName != null && c.ClassName.Equals(parsed.MappedClass, StringComparison.OrdinalIgnoreCase));
			bool isTender = classDef?.IsReplenishmentVessel ?? false;
			int tenderCap = isTender
				? (classDef.DefaultTenderRestores > 0 ? classDef.DefaultTenderRestores : rules.DefaultTenderRestoreCapacity)
				: 0;

			List<string> ammoSummary = parsed.Magazines
				.Where(m => m.Remaining > 0)
				.GroupBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase)
				.Select(g => $"{g.Sum(x => x.Remaining)}x {g.Key}")
				.ToList();

			List<string> noteSegments = new List<string> { $"{parsed.HullType} ({parsed.PointCost} pts)" };
			if (ammoSummary.Count > 0)
				noteSegments.Add($"Ammo: {string.Join(", ", ammoSummary)}");

			Ship ship = new Ship
			{
				Name = string.IsNullOrEmpty(parsed.Number) ? parsed.Name : $"{parsed.Name} ({parsed.Number})",
				ShipClass = parsed.MappedClass,
				AmmoLoad = string.Join(" | ", noteSegments),
				LastXmlShipKey = parsed.ShipKey,
				Commander = player.IsBot ? "" : (player.Name ?? ""),
				SourceFleetName = fleetName,
				HullSaveKey = parsed.HullSaveKey,
				PointCost = parsed.PointCost,
				DamageStatus = parsed.ShortDamageSummary,
				WreckStatus = parsed.WreckStateLabel,
				StructureHP = parsed.StructureHP,
				MaxStructureHP = parsed.MaxStructureHP,
				CrewLost = parsed.CrewLost,
				DcRestoresConsumed = parsed.DcRestoresUsed,
				FieldRestoresCapacity = parsed.TotalRestoreCapacity,
				FieldRestoresAvailable = parsed.RemainingRestores,
				IsReplenishmentVessel = isTender,
				IsVirtualOffMap = classDef?.IsVirtualOffMap ?? false,
				TenderRestoreCapacity = tenderCap,
				TenderRestorePool = tenderCap,
				DamagedParts = parsed.DamagedParts.Select(p => new ShipPartStatus
				{
					PartKey = p.PartKey,
					DisplayName = p.DisplayName,
					IsComponent = p.IsComponent,
					Destroyed = p.Destroyed,
					HP = p.HP,
					RepairFloor = p.RepairFloor,
					EstimatedMaxHP = p.EstimatedMaxHP,
					FunctioningThreshold = p.FunctioningThreshold
				}).ToList(),
				MagazineStates = parsed.Magazines.Select(m => new ShipMagazineStatus
				{
					MagazineKey = m.MagazineKey,
					MunitionKey = m.MunitionKey,
					DisplayName = m.DisplayName,
					InitialQty = m.InitialQty,
					Expended = m.Expended
				}).ToList()
			};

			fleet.Ships.Add(ship);
		}

		return fleet;
	}

	public static string CleanModPrefix(string key)
	{
		if (string.IsNullOrEmpty(key)) return "";
		int slash = key.IndexOf('/');
		return slash >= 0 && slash < key.Length - 1 ? key.Substring(slash + 1) : key;
	}

	private static float ParseFloat(string raw)
	{
		if (string.IsNullOrWhiteSpace(raw)) return 0f;
		if (float.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
			return v;
		return 0f;
	}

	private static string MapHullToShipClass(string hullType, List<ShipClassDef> availableClasses, bool isCarrierShip)
	{
		string clean = CleanModPrefix(hullType);

		if (availableClasses != null)
		{
			foreach (ShipClassDef def in availableClasses)
			{
				if (!string.IsNullOrWhiteSpace(def.ClassName) &&
					clean.Contains(def.ClassName, StringComparison.OrdinalIgnoreCase))
				{
					return def.ClassName;
				}
			}
		}

		if (isCarrierShip)
		{
			if (availableClasses == null || availableClasses.Any(c => c.ClassName.Equals("Carrier", StringComparison.OrdinalIgnoreCase)))
				return "Carrier";
		}

		string[] standard = { "Corvette", "Frigate", "Destroyer", "Cruiser", "Battleship", "Carrier" };
		foreach (string cls in standard)
		{
			if (clean.Contains(cls, StringComparison.OrdinalIgnoreCase))
				return cls;
		}

		return string.IsNullOrEmpty(clean) ? "Corvette" : clean;
	}

	// --- 6. COMPACT SCHEMA DUMPER ---

	public static string ExtractCompactSchema(XDocument doc)
	{
		if (doc?.Root == null) return "No XML loaded.";

		StringBuilder sb = new StringBuilder();
		sb.AppendLine($"=== ROOT: <{doc.Root.Name.LocalName}> (Total Nodes: {doc.Descendants().Count()}) ===");

		XElement firstPlayer = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "PlayerInfo");
		if (firstPlayer != null)
		{
			sb.AppendLine("\n--- SAMPLE <PlayerInfo> STRUCTURE ---");
			AppendCompactXml(sb, firstPlayer, depth: 0, maxDepth: 6, maxSameTagSiblings: 2);
		}
		else
		{
			sb.AppendLine("\n--- TOP-LEVEL STRUCTURE ---");
			AppendCompactXml(sb, doc.Root, depth: 0, maxDepth: 4, maxSameTagSiblings: 2);
		}

		XElement firstHangar = doc.Descendants().FirstOrDefault(IsCraftHangarStateElement);
		if (firstHangar != null)
		{
			sb.AppendLine("\n--- SAMPLE <CraftHangarState> ---");
			AppendCompactXml(sb, firstHangar, depth: 0, maxDepth: 5, maxSameTagSiblings: 2);
		}
		else
		{
			sb.AppendLine("\n--- No <CraftHangarState> found in this file ---");
		}

		string output = sb.ToString();
		if (output.Length > 12000)
			output = output.Substring(0, 12000) + "\n... [truncated at 12,000 chars]";
		return output;
	}

	private static void AppendCompactXml(StringBuilder sb, XElement el, int depth, int maxDepth, int maxSameTagSiblings)
	{
		string indent = new string(' ', depth * 2);
		string attrs = el.HasAttributes
			? " " + string.Join(" ", el.Attributes().Select(a => $"{a.Name.LocalName}=\"{a.Value}\""))
			: "";

		if (!el.HasElements)
		{
			string val = el.Value.Trim();
			if (val.Length > 60) val = val.Substring(0, 60) + "...";
			sb.AppendLine($"{indent}<{el.Name.LocalName}{attrs}>{val}</{el.Name.LocalName}>");
			return;
		}

		if (depth >= maxDepth)
		{
			sb.AppendLine($"{indent}<{el.Name.LocalName}{attrs}> <!-- {el.Elements().Count()} child elements --> </{el.Name.LocalName}>");
			return;
		}

		sb.AppendLine($"{indent}<{el.Name.LocalName}{attrs}>");

		Dictionary<string, int> tagCounts = new Dictionary<string, int>();
		Dictionary<string, int> skippedCounts = new Dictionary<string, int>();

		foreach (XElement child in el.Elements())
		{
			string name = child.Name.LocalName;
			tagCounts[name] = tagCounts.TryGetValue(name, out int c) ? c + 1 : 1;

			if (tagCounts[name] <= maxSameTagSiblings)
				AppendCompactXml(sb, child, depth + 1, maxDepth, maxSameTagSiblings);
			else
				skippedCounts[name] = skippedCounts.TryGetValue(name, out int sc) ? sc + 1 : 1;
		}

		foreach (var kv in skippedCounts)
			sb.AppendLine($"{indent}  <!-- +{kv.Value} more <{kv.Key}> elements -->");

		sb.AppendLine($"{indent}</{el.Name.LocalName}>");
	}
}
