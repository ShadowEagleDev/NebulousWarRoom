using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using Godot;

// 1. THE SHIP
public class Ship
{
	public string Name { get; set; } = "New Ship";
	public string Owner { get; set; } = "Player";
	public string ShipClass { get; set; } = "Corvette";

	public int Minerals { get; set; }
	public int Gas { get; set; }
	public int Components { get; set; }
	public int Fuel { get; set; }
	public string AmmoLoad { get; set; } = "Standard";
	public string DamageStatus { get; set; } = "Operational";
	public string WreckStatus { get; set; } = "Operational"; // Operational, Damaged, Wreck, Annihilated, Towed
	public string LastXmlShipKey { get; set; } = "";
	public float StructureHP { get; set; } = 0f;
	public int CrewLost { get; set; } = 0;
	public int DcRestoresConsumed { get; set; } = 0;
	public int FieldRestoresAvailable { get; set; } = 0;
	public List<ShipPartStatus> DamagedParts { get; set; } = new List<ShipPartStatus>();
	public List<ShipMagazineStatus> MagazineStates { get; set; } = new List<ShipMagazineStatus>();

	// Replenishment Vessel / Tender & Pre-Battle XML Compiler flags (2.4)
	public bool IsReplenishmentVessel { get; set; } = false;
	public bool IsVirtualOffMap { get; set; } = false;
	public int TenderRestoreCapacity { get; set; } = 0; // 0 = use CampaignRules.DefaultTenderRestoreCapacity
	public int TenderRestorePool { get; set; } = 0;
	public int PointCost { get; set; } = 0;

	public bool PendingXmlFullOverhaul { get; set; } = false;
	public bool PendingXmlAmmoResupply { get; set; } = false;
	public bool PendingXmlSyncRestores { get; set; } = false;
	public bool PendingXmlRemoveFromSave { get; set; } = false;

	public string Commander { get; set; } = "";
	public string SourceFleetName { get; set; } = "";
	public string HullSaveKey { get; set; } = "";

	public float MaxStructureHP { get; set; } = 0f;
	public int FieldRestoresCapacity { get; set; } = 0;
}

// 2. THE FLEET
public class Fleet
{
	public string Name { get; set; } = "New Fleet";
	public string Owner { get; set; } = "Unassigned";
	public List<string> TowedWreckNames { get; set; } = new List<string>();
	public List<Ship> Ships { get; set; } = new List<Ship>();

	[JsonIgnore] public int TotalMinerals => Ships.Sum(s => s.Minerals);
	[JsonIgnore] public int TotalGas => Ships.Sum(s => s.Gas);
	[JsonIgnore] public int TotalComponents => Ships.Sum(s => s.Components);
	[JsonIgnore] public int TotalFuel => Ships.Sum(s => s.Fuel);

	// Placeholders
	[JsonIgnore] public int Speed => 10;
	[JsonIgnore] public int PointCost => 1500;

	public int GetTransferCost()
	{
		return Ships.Count * 1;
	}

	public void ExecuteTransfer()
	{
		int cost = GetTransferCost();
		if (TotalFuel >= cost)
		{
			foreach (var ship in Ships)
			{
				if (cost == 0) break;
				if (ship.Fuel > 0)
				{
					int consumed = Math.Min(ship.Fuel, cost);
					ship.Fuel -= consumed;
					cost -= consumed;
				}
			}
			GD.Print($"{Name} executed transfer.");
		}
		else
		{
			GD.PrintErr($"{Name} does not have enough fuel to transfer!");
		}
	}
}

// 3. MODULES & STATIONS (And Planets)
public class Module
{
	public string Name { get; set; } = "Basic Factory";
	// Types: "Production", "Gas", "Refinery", "Fuel Refinery", "Warehouse", "City", "Research", "RP"
	public string ModuleType { get; set; } = "Production";

	public int MineralIncome { get; set; }
	public int GasIncome { get; set; }
	public int ComponentIncome { get; set; }
	public int MineralCost { get; set; }
	public int GasCost { get; set; }
	public int FuelIncome { get; set; }
	public int RPIncome { get; set; }
	public int CreditIncome { get; set; }
	public int WarehouseSize { get; set; }
}

public class Station
{
	public string Name { get; set; } = "New Station";
	public bool IsPlanet { get; set; } = false;
	public string Owner { get; set; } = "Shared";
	public List<Module> Modules { get; set; } = new List<Module>();

	public int StoredMinerals { get; set; }
	public int StoredGas { get; set; }
	public int StoredComponents { get; set; }
	public int StoredFuel { get; set; }

	[JsonIgnore] public int TotalMineralIncome => Modules.Sum(m => m.MineralIncome);
	[JsonIgnore] public int TotalGasIncome => Modules.Sum(m => m.GasIncome);
	[JsonIgnore] public int TotalComponentIncome => Modules.Sum(m => m.ComponentIncome);
	[JsonIgnore] public int TotalMineralUpkeep => Modules.Sum(m => m.MineralCost);
	[JsonIgnore] public int TotalGasUpkeep => Modules.Sum(m => m.GasCost);
	[JsonIgnore] public int TotalFuelIncome => Modules.Sum(m => m.FuelIncome);
	[JsonIgnore] public int TotalRPIncome => Modules.Sum(m => m.RPIncome);
	[JsonIgnore] public int TotalCreditIncome => Modules.Sum(m => m.CreditIncome);
	[JsonIgnore] public int MaxStorage => Modules.Sum(m => m.WarehouseSize);
}

// 4. THE CYCLE VIEW (Master Ledger)
public class CampaignLedger
{
	public int CurrentCycle { get; set; } = 1;
	public int GlobalCredits { get; set; } = 100000;
	public int GlobalRP { get; set; } = 0;

	public List<Fleet> Fleets { get; set; } = new List<Fleet>();
	public List<Station> Stations { get; set; } = new List<Station>();
	public List<ShipClassDef> ShipClasses { get; set; } = new List<ShipClassDef>();
	public List<TechNodeData> TechTree { get; set; } = new List<TechNodeData>();
	public string CampaignBriefing { get; set; } = "All battlegroups report ready. Check Fleet Logistics and await orders from Command.";
	public bool AllowPlayerResearch { get; set; } = true;
	public List<PlayerAccount> Accounts { get; set; } = new List<PlayerAccount>();
	public List<string> SalvagedConsumables { get; set; } = new List<string>();
	public CampaignRules Rules { get; set; } = new CampaignRules();
	public List<EngineeringWorkOrder> ActiveWorkOrders { get; set; } = new List<EngineeringWorkOrder>();
	public List<string> RemovedXmlShipKeys { get; set; } = new List<string>();
	public BureaucracyConfig Bureaucracy { get; set; } = new BureaucracyConfig();

	public CampaignLedger()
	{
		if (ShipClasses.Count == 0)
		{
			ShipClasses.Add(new ShipClassDef { ClassName = "Corvette", MaxMinerals = 100, MaxGas = 50, MaxComponents = 20, MaxFuel = 150 });
			ShipClasses.Add(new ShipClassDef { ClassName = "Frigate", MaxMinerals = 150, MaxGas = 100, MaxComponents = 30, MaxFuel = 300 });
			ShipClasses.Add(new ShipClassDef { ClassName = "Destroyer", MaxMinerals = 200, MaxGas = 150, MaxComponents = 50, MaxFuel = 500 });
			ShipClasses.Add(new ShipClassDef { ClassName = "Battleship", MaxMinerals = 300, MaxGas = 200, MaxComponents = 100, MaxFuel = 800 });
			ShipClasses.Add(new ShipClassDef { ClassName = "Carrier", MaxMinerals = 300, MaxGas = 200, MaxComponents = 100, MaxFuel = 1000 });
		}

		if (TechTree.Count == 0)
		{
			SeedDefaultTechTree();
		}

		if (Accounts.Count == 0)
		{
			Accounts.Add(new PlayerAccount
			{
				Callsign = "Vance",
				RankTitle = "Commander",
				AccessCode = "1234",
				Faction = "Alliance"
			});
		}
	}

	private void SeedDefaultTechTree()
	{
		TechTree.Add(new TechNodeData { Id = "hull_corvette", Name = "Corvette Hulls", Category = "Shipbuilding", RpCost = 0, IsUnlocked = true, PosX = 40, PosY = 40 });
		TechTree.Add(new TechNodeData { Id = "hull_frigate", Name = "Frigate Hulls", Category = "Shipbuilding", RpCost = 50, PosX = 40, PosY = 180, PrerequisiteIds = new List<string> { "hull_corvette" } });
		TechTree.Add(new TechNodeData { Id = "hull_destroyer", Name = "Destroyer Hulls", Category = "Shipbuilding", RpCost = 150, PosX = 40, PosY = 320, PrerequisiteIds = new List<string> { "hull_frigate" } });
		TechTree.Add(new TechNodeData { Id = "hull_cruiser", Name = "Cruiser Hulls", Category = "Shipbuilding", RpCost = 300, PosX = 40, PosY = 460, PrerequisiteIds = new List<string> { "hull_destroyer" } });
		TechTree.Add(new TechNodeData { Id = "hull_battleship", Name = "Battleship Hulls", Category = "Shipbuilding", RpCost = 500, PosX = 40, PosY = 600, PrerequisiteIds = new List<string> { "hull_cruiser" } });
		TechTree.Add(new TechNodeData { Id = "hull_carrier", Name = "Carrier Hulls", Category = "Shipbuilding", RpCost = 400, PosX = 280, PosY = 600, PrerequisiteIds = new List<string> { "hull_cruiser" } });

		TechTree.Add(new TechNodeData { Id = "st_research_1", Name = "Research Station (T1)", Category = "Station Tech", RpCost = 0, IsUnlocked = true, PosX = 520, PosY = 40 });
		TechTree.Add(new TechNodeData { Id = "st_wharf_1", Name = "Wharf Station (T1)", Category = "Station Tech", RpCost = 200, PosX = 520, PosY = 180, PrerequisiteIds = new List<string> { "st_research_1" } });
		TechTree.Add(new TechNodeData { Id = "st_research_2", Name = "Research Station (T2)", Category = "Station Tech", RpCost = 250, PosX = 760, PosY = 180, PrerequisiteIds = new List<string> { "st_research_1" } });

		TechTree.Add(new TechNodeData { Id = "wpn_kinetics_1", Name = "Kinetic Guns (C1-2)", Category = "Weaponry", RpCost = 0, IsUnlocked = true, PosX = 1000, PosY = 40 });
		TechTree.Add(new TechNodeData { Id = "wpn_missiles_2", Name = "Missiles (Class 2)", Category = "Weaponry", RpCost = 75, PosX = 1000, PosY = 180, PrerequisiteIds = new List<string> { "wpn_kinetics_1" } });
		TechTree.Add(new TechNodeData { Id = "wpn_missiles_3", Name = "Missiles (Class 3)", Category = "Weaponry", RpCost = 100, PosX = 1000, PosY = 320, PrerequisiteIds = new List<string> { "wpn_missiles_2" } });
	}

	public List<string> AdvanceCycle()
	{
		return AdvanceCycleDetailed().Select(e => e.Message).ToList();
	}

	public List<CycleLogEntry> AdvanceCycleDetailed()
	{
		List<CycleLogEntry> report = new List<CycleLogEntry>();
		CurrentCycle++;

		report.Add(new CycleLogEntry { Message = $"\n[b]--- CYCLE {CurrentCycle} STARTED ---[/b]" });

		if (Stations != null)
		{
			foreach (var station in Stations)
			{
				if (station == null) continue;
				string owner = station.Owner;

				// 1. Process Mineral Refineries
				int minAvailable = station.StoredMinerals + station.TotalMineralIncome;
				int minUpkeep = station.TotalMineralUpkeep;
				if (minAvailable >= minUpkeep && minUpkeep > 0)
				{
					station.StoredMinerals -= minUpkeep;
					station.StoredComponents += station.TotalComponentIncome;
					report.Add(new CycleLogEntry { Message = $"- {station.Name} refined {minUpkeep} Min into {station.TotalComponentIncome} Comp.", RelatedOwner = owner });
				}
				else if (minUpkeep > 0)
				{
					report.Add(new CycleLogEntry { Message = $"[color=orange]- {station.Name} lacked Minerals to run refineries![/color]", RelatedOwner = owner, IsWarning = true });
				}

				// 2. Process Fuel Refineries
				int gasAvailable = station.StoredGas + station.TotalGasIncome;
				int gasUpkeep = station.TotalGasUpkeep;
				if (gasAvailable >= gasUpkeep && gasUpkeep > 0)
				{
					station.StoredGas -= gasUpkeep;
					station.StoredFuel += station.TotalFuelIncome;
					report.Add(new CycleLogEntry { Message = $"- {station.Name} refined {gasUpkeep} Gas into {station.TotalFuelIncome} Fuel.", RelatedOwner = owner });
				}
				else if (gasUpkeep > 0)
				{
					report.Add(new CycleLogEntry { Message = $"[color=orange]- {station.Name} lacked Gas to run fuel refineries![/color]", RelatedOwner = owner, IsWarning = true });
				}

				// 3. Add standard incomes
				station.StoredMinerals += station.TotalMineralIncome;
				station.StoredGas += station.TotalGasIncome;

				if (station.TotalCreditIncome > 0)
				{
					GlobalCredits += station.TotalCreditIncome;
					report.Add(new CycleLogEntry { Message = $"- {station.Name} generated {station.TotalCreditIncome} Cr.", RelatedOwner = owner });
				}
				if (station.TotalRPIncome > 0)
				{
					GlobalRP += station.TotalRPIncome;
					report.Add(new CycleLogEntry { Message = $"- {station.Name} generated {station.TotalRPIncome} RP.", RelatedOwner = owner });
				}

				// 4. Enforce Warehouse Limits across all 4 resources (Min -> Gas -> Fuel -> Comp)
				int totalVolume = station.StoredMinerals + station.StoredGas + station.StoredComponents + station.StoredFuel;
				if (totalVolume > station.MaxStorage)
				{
					CampaignRules rules = Rules ?? new CampaignRules();
					if (rules.EnforceWarehouseOverflow)
					{
						int excess = totalVolume - station.MaxStorage;
						int lost = excess;

						int trimMin = Math.Min(station.StoredMinerals, excess);
						station.StoredMinerals -= trimMin;
						excess -= trimMin;

						int trimGas = Math.Min(station.StoredGas, excess);
						station.StoredGas -= trimGas;
						excess -= trimGas;

						int trimFuel = Math.Min(station.StoredFuel, excess);
						station.StoredFuel -= trimFuel;
						excess -= trimFuel;

						int trimComp = Math.Min(station.StoredComponents, excess);
						station.StoredComponents -= trimComp;

						report.Add(new CycleLogEntry { Message = $"[color=red]- WARNING: {station.Name} warehouse overflowed! {lost} units lost.[/color]", RelatedOwner = owner, IsWarning = true });
					}
					else
					{
						report.Add(new CycleLogEntry { Message = $"[color=orange]- WARNING: {station.Name} over warehouse capacity ({totalVolume}/{station.MaxStorage}).[/color]", RelatedOwner = owner, IsWarning = true });
					}
				}
			}
		}

		// 5. Process Engineering Work Orders (Restore Crafting, Wharf Overhauls, Wreck Rebuilds)
		if (ActiveWorkOrders != null && ActiveWorkOrders.Count > 0)
		{
			List<EngineeringWorkOrder> completed = new List<EngineeringWorkOrder>();
			foreach (EngineeringWorkOrder order in ActiveWorkOrders)
			{
				order.CyclesRemaining--;
				if (order.CyclesRemaining <= 0)
				{
					completed.Add(order);
				}
			}

			foreach (EngineeringWorkOrder done in completed)
			{
				ActiveWorkOrders.Remove(done);
				string msg = CompleteWorkOrder(done);
				if (!string.IsNullOrEmpty(msg))
				{
					report.Add(new CycleLogEntry
					{
						Message = $"[color=#55ee88]- {msg}[/color]",
						RelatedOwner = done.RelatedOwner
					});
				}
			}
		}

		return report;
	}

	public string CompleteWorkOrder(EngineeringWorkOrder order)
	{
		if (order == null) return "";
		Rules ??= new CampaignRules();

		Fleet fleet = Fleets.FirstOrDefault(f => f.Name == order.FleetName);
		Ship ship = fleet?.Ships.FirstOrDefault(s => s.Name == order.ShipName);
		if (ship == null)
			return $"Work order '{order.OrderType}' for '{order.ShipName}' cancelled (ship no longer in fleet).";

		if (order.OrderType == "CraftRestore")
		{
			if (order.TargetTenderPool && ship.IsReplenishmentVessel)
			{
				int cap = ship.TenderRestoreCapacity > 0 ? ship.TenderRestoreCapacity : Rules.DefaultTenderRestoreCapacity;
				ship.TenderRestorePool = Math.Min(cap, ship.TenderRestorePool + Math.Max(1, order.Quantity));
				return $"{ship.Name} fabricated +{order.Quantity} Tender Restore(s) ({ship.TenderRestorePool}/{cap}).";
			}
			else
			{
				int cap = Math.Max(ship.FieldRestoresCapacity, ship.FieldRestoresAvailable + order.Quantity);
				ship.FieldRestoresAvailable = Math.Min(cap, ship.FieldRestoresAvailable + Math.Max(1, order.Quantity));
				ship.DcRestoresConsumed = Math.Max(0, ship.FieldRestoresCapacity - ship.FieldRestoresAvailable);
				ship.PendingXmlSyncRestores = true;
				return $"{ship.Name} fabricated +{order.Quantity} Ship Restore(s) ({ship.FieldRestoresAvailable}/{ship.FieldRestoresCapacity}).";
			}
		}

		if (order.OrderType == "WharfOverhaul" || order.OrderType == "WreckRebuild")
		{
			ship.DamagedParts.Clear();
			ship.DamageStatus = "Operational";
			ship.WreckStatus = "Operational";
			if (ship.MaxStructureHP > 0f) ship.StructureHP = ship.MaxStructureHP;
			ship.CrewLost = 0;
			ship.DcRestoresConsumed = 0;
			ship.FieldRestoresAvailable = ship.FieldRestoresCapacity;
			if (ship.IsReplenishmentVessel)
				ship.TenderRestorePool = ship.TenderRestoreCapacity > 0 ? ship.TenderRestoreCapacity : Rules.DefaultTenderRestoreCapacity;

			if (order.IncludeAmmoResupply && ship.MagazineStates != null)
			{
				foreach (ShipMagazineStatus mag in ship.MagazineStates)
					mag.Expended = 0;
				ship.PendingXmlAmmoResupply = true;
			}

			ship.PendingXmlFullOverhaul = true;
			ship.PendingXmlRemoveFromSave = false;
			fleet?.TowedWreckNames?.RemoveAll(n => n.Equals(ship.Name, StringComparison.OrdinalIgnoreCase));

			string label = order.OrderType == "WreckRebuild" ? "Wreck rebuild complete" : "Wharf overhaul complete";
			return $"{label}: {ship.Name} is 100% operational at {order.StationName}.";
		}

		return "";
	}

	public static bool CanAccountAccess(string ownerField, PlayerAccount account)
	{
		if (account == null) return false;
		if (string.IsNullOrEmpty(ownerField)) return false;

		string trimmed = ownerField.Trim();
		if (trimmed.Equals("Shared", StringComparison.OrdinalIgnoreCase) ||
			trimmed.Equals("Shared (All)", StringComparison.OrdinalIgnoreCase))
			return true;

		if (trimmed.Equals(account.Callsign.Trim(), StringComparison.OrdinalIgnoreCase))
			return true;

		if (trimmed.StartsWith("Faction:", StringComparison.OrdinalIgnoreCase))
		{
			string targetFaction = trimmed.Substring("Faction:".Length).Trim();
			return !string.IsNullOrWhiteSpace(account.Faction) &&
					targetFaction.Equals(account.Faction.Trim(), StringComparison.OrdinalIgnoreCase);
		}

		return false;
	}

	public List<string> GetAssignableOwnerOptions(bool isStation)
	{
		List<string> options = new List<string>();
		if (isStation)
		{
			options.Add("Shared");
			options.Add("GM Only");
		}
		else
		{
			options.Add("Unassigned");
			options.Add("Shared");
			options.Add("GM Only");
		}

		if (Accounts != null)
		{
			foreach (string faction in Accounts
				.Select(a => a.Faction?.Trim())
				.Where(f => !string.IsNullOrWhiteSpace(f) && !f.Equals("Unassigned", StringComparison.OrdinalIgnoreCase))
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.OrderBy(f => f))
			{
				options.Add($"Faction: {faction}");
			}

			foreach (string callsign in Accounts
				.Select(a => a.Callsign?.Trim())
				.Where(c => !string.IsNullOrWhiteSpace(c))
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.OrderBy(c => c))
			{
				options.Add(callsign);
			}
		}

		return options;
	}

	public bool TryExecuteTransfer(
		bool sourceIsStation, string sourceName,
		bool destIsStation, string destName,
		int reqMin, int reqGas, int reqComp, int reqFuel,
		PlayerAccount requestingAccount,
		out string resultMessage)
	{
		resultMessage = "";
		if (reqMin < 0 || reqGas < 0 || reqComp < 0 || reqFuel < 0)
		{
			resultMessage = "Transfer amounts cannot be negative.";
			return false;
		}

		if (reqMin + reqGas + reqComp + reqFuel <= 0)
		{
			resultMessage = "Transfer amount must be greater than zero.";
			return false;
		}

		if (sourceIsStation == destIsStation && string.Equals(sourceName, destName, StringComparison.OrdinalIgnoreCase))
		{
			resultMessage = "Source and destination cannot be the same entity.";
			return false;
		}

		object source = sourceIsStation
			? (object)Stations.FirstOrDefault(s => s.Name == sourceName)
			: Fleets.FirstOrDefault(f => f.Name == sourceName);

		object dest = destIsStation
			? (object)Stations.FirstOrDefault(s => s.Name == destName)
			: Fleets.FirstOrDefault(f => f.Name == destName);

		if (source == null || dest == null)
		{
			resultMessage = "Source or destination no longer exists in the ledger.";
			return false;
		}

		// Server-side ownership verification for Commander requests
		if (requestingAccount != null)
		{
			string srcOwner = source is Station ss ? ss.Owner : ((Fleet)source).Owner;
			string dstOwner = dest is Station ds ? ds.Owner : ((Fleet)dest).Owner;

			if (!CanAccountAccess(srcOwner, requestingAccount))
			{
				resultMessage = $"Access denied: you do not have clearance to pull cargo from {sourceName}.";
				return false;
			}
			if (!CanAccountAccess(dstOwner, requestingAccount))
			{
				resultMessage = $"Access denied: you do not have clearance to deliver cargo to {destName}.";
				return false;
			}
		}

		// Verify source stock
		int sM = source is Station s1 ? s1.StoredMinerals : ((Fleet)source).TotalMinerals;
		int sG = source is Station s2 ? s2.StoredGas : ((Fleet)source).TotalGas;
		int sC = source is Station s3 ? s3.StoredComponents : ((Fleet)source).TotalComponents;
		int sF = source is Station s4 ? s4.StoredFuel : ((Fleet)source).TotalFuel;

		if (reqMin > sM || reqGas > sG || reqComp > sC || reqFuel > sF)
		{
			resultMessage = $"{sourceName} does not have enough resources for that transfer.";
			return false;
		}

		// Verify destination capacity
		if (dest is Station dSt)
		{
			int curVol = dSt.StoredMinerals + dSt.StoredGas + dSt.StoredComponents + dSt.StoredFuel;
			int incoming = reqMin + reqGas + reqComp + reqFuel;
			if (curVol + incoming > dSt.MaxStorage)
			{
				resultMessage = $"{dSt.Name} lacks warehouse space ({Math.Max(0, dSt.MaxStorage - curVol)} free).";
				return false;
			}
		}
		else if (dest is Fleet dFl)
		{
			if (dFl.Ships.Count == 0)
			{
				resultMessage = $"{dFl.Name} has no ships to hold cargo.";
				return false;
			}

			int capM = 0, capG = 0, capC = 0, capF = 0;
			foreach (Ship sh in dFl.Ships)
			{
				ShipClassDef r = ShipClasses.Find(c => c.ClassName == sh.ShipClass);
				capM += r?.MaxMinerals ?? 99999;
				capG += r?.MaxGas ?? 99999;
				capC += r?.MaxComponents ?? 99999;
				capF += r?.MaxFuel ?? 99999;
			}

			if (reqMin > Math.Max(0, capM - dFl.TotalMinerals) ||
				reqGas > Math.Max(0, capG - dFl.TotalGas) ||
				reqComp > Math.Max(0, capC - dFl.TotalComponents) ||
				reqFuel > Math.Max(0, capF - dFl.TotalFuel))
			{
				resultMessage = $"Transfer exceeds remaining cargo/fuel capacity of {dFl.Name}.";
				return false;
			}
		}

		// Execute deduction from source
		if (source is Station sSrc)
		{
			sSrc.StoredMinerals -= reqMin;
			sSrc.StoredGas -= reqGas;
			sSrc.StoredComponents -= reqComp;
			sSrc.StoredFuel -= reqFuel;
		}
		else if (source is Fleet fSrc)
		{
			int m = reqMin, g = reqGas, c = reqComp, f = reqFuel;
			foreach (Ship sh in fSrc.Ships)
			{
				if (m > 0) { int t = Math.Min(m, sh.Minerals); sh.Minerals -= t; m -= t; }
				if (g > 0) { int t = Math.Min(g, sh.Gas); sh.Gas -= t; g -= t; }
				if (c > 0) { int t = Math.Min(c, sh.Components); sh.Components -= t; c -= t; }
				if (f > 0) { int t = Math.Min(f, sh.Fuel); sh.Fuel -= t; f -= t; }
			}
		}

		// Execute delivery to destination
		if (dest is Station sDst)
		{
			sDst.StoredMinerals += reqMin;
			sDst.StoredGas += reqGas;
			sDst.StoredComponents += reqComp;
			sDst.StoredFuel += reqFuel;
		}
		else if (dest is Fleet fDst)
		{
			int m = reqMin, g = reqGas, c = reqComp, f = reqFuel;
			foreach (Ship sh in fDst.Ships)
			{
				ShipClassDef r = ShipClasses.Find(cl => cl.ClassName == sh.ShipClass);
				int maxM = r?.MaxMinerals ?? 99999;
				int maxG = r?.MaxGas ?? 99999;
				int maxC = r?.MaxComponents ?? 99999;
				int maxF = r?.MaxFuel ?? 99999;

				if (m > 0) { int a = Math.Min(m, Math.Max(0, maxM - sh.Minerals)); sh.Minerals += a; m -= a; }
				if (g > 0) { int a = Math.Min(g, Math.Max(0, maxG - sh.Gas)); sh.Gas += a; g -= a; }
				if (c > 0) { int a = Math.Min(c, Math.Max(0, maxC - sh.Components)); sh.Components += a; c -= a; }
				if (f > 0) { int a = Math.Min(f, Math.Max(0, maxF - sh.Fuel)); sh.Fuel += a; f -= a; }
			}
		}

		List<string> parts = new List<string>();
		if (reqMin > 0) parts.Add($"{reqMin} Min");
		if (reqGas > 0) parts.Add($"{reqGas} Gas");
		if (reqComp > 0) parts.Add($"{reqComp} Comp");
		if (reqFuel > 0) parts.Add($"{reqFuel} Fuel");

		resultMessage = $"Transferred {string.Join(", ", parts)} from {sourceName} to {destName}.";
		return true;
	}

	public bool TryExecuteTrade(TradeOffer offer, out string resultMessage)
	{
		resultMessage = "";
		if (offer == null) { resultMessage = "Invalid trade offer."; return false; }

		bool usesPhysicalGoods =
			offer.OfferMin + offer.OfferGas + offer.OfferComp + offer.OfferFuel +
			offer.ReqMin + offer.ReqGas + offer.ReqComp + offer.ReqFuel > 0;

		if (!usesPhysicalGoods && offer.OfferCredits == 0 && offer.ReqCredits == 0)
		{
			resultMessage = "Trade offer is empty.";
			return false;
		}

		if (offer.OfferCredits > GlobalCredits)
		{
			resultMessage = $"Insufficient Global Credits (need {offer.OfferCredits}, have {GlobalCredits}).";
			return false;
		}

		object hub = null;
		if (usesPhysicalGoods)
		{
			hub = offer.TargetIsStation
				? (object)Stations.FirstOrDefault(s => s.Name == offer.TargetEntityName)
				: Fleets.FirstOrDefault(f => f.Name == offer.TargetEntityName);

			if (hub == null)
			{
				resultMessage = $"Target '{offer.TargetEntityName}' no longer exists.";
				return false;
			}

			int sM = hub is Station s1 ? s1.StoredMinerals : ((Fleet)hub).TotalMinerals;
			int sG = hub is Station s2 ? s2.StoredGas : ((Fleet)hub).TotalGas;
			int sC = hub is Station s3 ? s3.StoredComponents : ((Fleet)hub).TotalComponents;
			int sF = hub is Station s4 ? s4.StoredFuel : ((Fleet)hub).TotalFuel;

			if (offer.OfferMin > sM || offer.OfferGas > sG || offer.OfferComp > sC || offer.OfferFuel > sF)
			{
				resultMessage = $"{offer.TargetEntityName} lacks the offered cargo.";
				return false;
			}

			if (hub is Station st)
			{
				int curVol = st.StoredMinerals + st.StoredGas + st.StoredComponents + st.StoredFuel;
				int netVol = curVol - (offer.OfferMin + offer.OfferGas + offer.OfferComp + offer.OfferFuel)
									+ (offer.ReqMin + offer.ReqGas + offer.ReqComp + offer.ReqFuel);
				if (netVol > st.MaxStorage)
				{
					resultMessage = $"{st.Name} lacks warehouse space for incoming trade goods ({netVol}/{st.MaxStorage}).";
					return false;
				}
			}
			else if (hub is Fleet fl)
			{
				if (fl.Ships.Count == 0) { resultMessage = $"{fl.Name} has no ships."; return false; }

				int capM = 0, capG = 0, capC = 0, capF = 0;
				foreach (Ship sh in fl.Ships)
				{
					ShipClassDef r = ShipClasses.Find(c => c.ClassName == sh.ShipClass);
					capM += r?.MaxMinerals ?? 99999;
					capG += r?.MaxGas ?? 99999;
					capC += r?.MaxComponents ?? 99999;
					capF += r?.MaxFuel ?? 99999;
				}

				if (fl.TotalMinerals - offer.OfferMin + offer.ReqMin > capM ||
					fl.TotalGas - offer.OfferGas + offer.ReqGas > capG ||
					fl.TotalComponents - offer.OfferComp + offer.ReqComp > capC ||
					fl.TotalFuel - offer.OfferFuel + offer.ReqFuel > capF)
				{
					resultMessage = $"{fl.Name} lacks ship capacity for incoming trade goods.";
					return false;
				}
			}
		}

		// Execute Credits
		GlobalCredits = GlobalCredits - offer.OfferCredits + offer.ReqCredits;

		// Execute Physical Goods
		if (hub is Station sHub)
		{
			sHub.StoredMinerals = sHub.StoredMinerals - offer.OfferMin + offer.ReqMin;
			sHub.StoredGas = sHub.StoredGas - offer.OfferGas + offer.ReqGas;
			sHub.StoredComponents = sHub.StoredComponents - offer.OfferComp + offer.ReqComp;
			sHub.StoredFuel = sHub.StoredFuel - offer.OfferFuel + offer.ReqFuel;
		}
		else if (hub is Fleet fHub)
		{
			int om = offer.OfferMin, og = offer.OfferGas, oc = offer.OfferComp, of = offer.OfferFuel;
			foreach (Ship sh in fHub.Ships)
			{
				if (om > 0) { int t = Math.Min(om, sh.Minerals); sh.Minerals -= t; om -= t; }
				if (og > 0) { int t = Math.Min(og, sh.Gas); sh.Gas -= t; og -= t; }
				if (oc > 0) { int t = Math.Min(oc, sh.Components); sh.Components -= t; oc -= t; }
				if (of > 0) { int t = Math.Min(of, sh.Fuel); sh.Fuel -= t; of -= t; }
			}

			int rm = offer.ReqMin, rg = offer.ReqGas, rc = offer.ReqComp, rf = offer.ReqFuel;
			foreach (Ship sh in fHub.Ships)
			{
				ShipClassDef r = ShipClasses.Find(c => c.ClassName == sh.ShipClass);
				int maxM = r?.MaxMinerals ?? 99999;
				int maxG = r?.MaxGas ?? 99999;
				int maxC = r?.MaxComponents ?? 99999;
				int maxF = r?.MaxFuel ?? 99999;

				if (rm > 0) { int a = Math.Min(rm, Math.Max(0, maxM - sh.Minerals)); sh.Minerals += a; rm -= a; }
				if (rg > 0) { int a = Math.Min(rg, Math.Max(0, maxG - sh.Gas)); sh.Gas += a; rg -= a; }
				if (rc > 0) { int a = Math.Min(rc, Math.Max(0, maxC - sh.Components)); sh.Components += a; rc -= a; }
				if (rf > 0) { int a = Math.Min(rf, Math.Max(0, maxF - sh.Fuel)); sh.Fuel += a; rf -= a; }
			}
		}

		resultMessage = offer.BuildSummary();
		return true;
	}

}

// 5. SHIP CLASS RULES
public class ShipClassDef
{
	public string ClassName { get; set; }
	public int MaxMinerals { get; set; }
	public int MaxGas { get; set; }
	public int MaxComponents { get; set; }
	public int MaxFuel { get; set; }
	public float ScavengeMultiplier { get; set; } = 0f; // 0 = auto fallback by class name
	public bool IsReplenishmentVessel { get; set; } = false;
	public bool IsVirtualOffMap { get; set; } = false;
	public int DefaultTenderRestores { get; set; } = 0; // 0 = use CampaignRules.DefaultTenderRestoreCapacity
}

// 6. TECH TREE NODE
public class TechNodeData
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
	public string Name { get; set; } = "New Tech";
	public string Category { get; set; } = "General";
	public string Description { get; set; } = "";
	public int RpCost { get; set; } = 50;
	public bool IsUnlocked { get; set; } = false;
	public float PosX { get; set; } = 40;
	public float PosY { get; set; } = 40;
	public List<string> PrerequisiteIds { get; set; } = new List<string>();
}

// 7. GM-MANAGED PLAYER ACCOUNT
public class PlayerAccount
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
	public string Callsign { get; set; } = "NewCommander";
	public string RankTitle { get; set; } = "Commander";
	public string AccessCode { get; set; } = "0000";
	public string Faction { get; set; } = "Unassigned";
	public bool IsActive { get; set; } = true;
}

// 8. COMMANDER LOADOUT UPDATE PAYLOAD
public class ShipLoadoutEntry
{
	public int Index { get; set; }
	public string ShipName { get; set; } = "";
	public string AmmoLoad { get; set; } = "";
}

// 9. STRUCTURED CYCLE LOG ENTRY
public class CycleLogEntry
{
	public string Message { get; set; } = "";
	public string RelatedOwner { get; set; } = null; // null = visible to all
	public bool IsWarning { get; set; } = false;
}

// 10. PLAYER -> GM TRADE REQUEST
public class TradeOffer
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
	public string RequesterCallsign { get; set; } = "";
	public string RequesterRank { get; set; } = "Commander";
	public string RequesterFaction { get; set; } = "";
	[JsonIgnore] public long RequesterPeerId { get; set; }

	public bool TargetIsStation { get; set; } = true;
	public string TargetEntityName { get; set; } = "";

	public int OfferCredits { get; set; }
	public int OfferMin { get; set; }
	public int OfferGas { get; set; }
	public int OfferComp { get; set; }
	public int OfferFuel { get; set; }

	public int ReqCredits { get; set; }
	public int ReqMin { get; set; }
	public int ReqGas { get; set; }
	public int ReqComp { get; set; }
	public int ReqFuel { get; set; }

	public string Notes { get; set; } = "";

	public string FormatSide(int cr, int m, int g, int c, int f)
	{
		List<string> parts = new List<string>();
		if (cr > 0) parts.Add($"{cr} Cr");
		if (m > 0) parts.Add($"{m} Min");
		if (g > 0) parts.Add($"{g} Gas");
		if (c > 0) parts.Add($"{c} Comp");
		if (f > 0) parts.Add($"{f} Fuel");
		return parts.Count > 0 ? string.Join(", ", parts) : "Nothing";
	}

	public string BuildSummary()
	{
		string give = FormatSide(OfferCredits, OfferMin, OfferGas, OfferComp, OfferFuel);
		string get = FormatSide(ReqCredits, ReqMin, ReqGas, ReqComp, ReqFuel);
		string hub = string.IsNullOrWhiteSpace(TargetEntityName) ? "" : $" @ {TargetEntityName}";
		return $"Give [{give}] for [{get}]{hub}";
	}
}

// 11. POST-BATTLE DAMAGE SYNC PAYLOAD
public class ShipDamageSyncEntry
{
	public string ShipName { get; set; } = "";
	public string DamageStatus { get; set; } = "Operational";
	public string DetailNote { get; set; } = "";
}

// 12. PERSISTENT SHIP DAMAGE & BATTLE RESOLUTION MODELS (2.3c / 2.4)
public class ShipPartStatus
{
	public string PartKey { get; set; } = "";
	public string DisplayName { get; set; } = "";
	public bool IsComponent { get; set; }
	public bool Destroyed { get; set; }
	public float HP { get; set; }
	public float RepairFloor { get; set; }
	public float EstimatedMaxHP { get; set; }
	public float FunctioningThreshold { get; set; }
	public bool NeedsXmlPatch { get; set; } = false;
}

public class ShipMagazineStatus
{
	public string MagazineKey { get; set; } = "";
	public string MunitionKey { get; set; } = "";
	public string DisplayName { get; set; } = "";
	public int InitialQty { get; set; }
	public int Expended { get; set; }
}

public class BattleResolutionPayload
{
	public string BattleTitle { get; set; } = "Sector Engagement";
	public string Outcome { get; set; } = "Victory"; // Victory, Defeat, Withdrawal
	public string SummaryText { get; set; } = "";

	public int AwardCredits { get; set; }
	public int AwardMinerals { get; set; }
	public int AwardGas { get; set; }
	public int AwardComponents { get; set; }
	public int AwardFuel { get; set; }
	public string TargetEntityName { get; set; } = "";
	public bool TargetIsStation { get; set; } = true;
	public string ConsumablesAwarded { get; set; } = "";
	public int AlliedShipsSynced { get; set; }
}

// 13. CONFIGURABLE CAMPAIGN RULES (GUI + JSON PRESET)
public class CampaignRules
{
	// --- A. Field Repairs & Restores ---
	public float ShipFieldRepairBonusPercent { get; set; } = 0.10f;  // target = functioningThreshold + maxHP * 10%
	public float NebulousRepairBoundPercent { get; set; } = 0.10f;   // vanilla BaseUpperRepairPercent for RepairFloor/MinHP lock
	public float TenderRepairCapPercent { get; set; } = 0.75f;       // max HP % a Replenishment Vessel can restore to
	public int DefaultTenderRestoreCapacity { get; set; } = 12;
	public int RestoreCraftComponents { get; set; } = 10;
	public int RestoreCraftCredits { get; set; } = 150;
	public int RestoreCraftCycles { get; set; } = 1;

	// --- B. Wharf Overhaul & Resupply ---
	public bool RequireWharfModule { get; set; } = true;
	public int WharfOverhaulCycles { get; set; } = 1;
	public float RepairCompPerDestroyedPart { get; set; } = 4.0f;
	public float RepairCompPerDamagedPart { get; set; } = 1.5f;
	public float RepairCompPerDcRestore { get; set; } = 1.0f;
	public float RepairCreditsPerDestroyedPart { get; set; } = 120.0f;
	public float RepairCreditsPerDamagedPart { get; set; } = 45.0f;
	public float RepairCreditsPerCrewLost { get; set; } = 15.0f;
	public float ResupplyCompPerMunitionPoint { get; set; } = 0.35f;
	public float ResupplyCreditsPerMunitionPoint { get; set; } = 15.0f;
	public float RepairSizeScaleBasePoints { get; set; } = 500.0f;
	public float RepairSizeScaleMin { get; set; } = 0.50f;
	public float RepairSizeScaleMax { get; set; } = 2.50f;
	public int CreditRoundingStep { get; set; } = 25;
	public float CraftReplacementCompPerPoint { get; set; } = 0.40f;
	public float CraftReplacementCreditsPerPoint { get; set; } = 20.0f;

	// --- C. Wrecks & Towing (Phase 3 ready) ---
	public float AnnihilatedModuleRatio { get; set; } = 0.85f;
	public float WreckRebuildCostPercent { get; set; } = 0.50f;
	public float WreckRebuildCompPerShipPoint { get; set; } = 0.12f;
	public float WreckRebuildCreditsPerShipPoint { get; set; } = 3.0f;
	public int WreckRebuildCycles { get; set; } = 2;
	public float TowingFuelPenaltyPercent { get; set; } = 0.35f;
	public int TowingExtraTransitCycles { get; set; } = 1;

	// --- D. Battle Scavenge Generator ---
	public float ScavengeVictoryMult { get; set; } = 1.00f;
	public float ScavengeWithdrawalMult { get; set; } = 0.45f;
	public float ScavengeDefeatMult { get; set; } = 0.15f;
	public float ScavengeMineralsPer100Pts { get; set; } = 14.0f;
	public float ScavengeComponentsPer100Pts { get; set; } = 2.6f;
	public float ScavengeFuelPer100Pts { get; set; } = 5.5f;
	public float ScavengeGasPer100Pts { get; set; } = 2.5f;
	public float ScavengeCreditsPer100Pts { get; set; } = 65.0f;
	public float ScavengeVarianceMin { get; set; } = 0.72f;
	public float ScavengeVarianceMax { get; set; } = 1.28f;
	public float ScavengeCompatibleAmmoChance { get; set; } = 0.65f;
	public float ScavengeForeignAmmoChance { get; set; } = 0.25f;
	public float ScavengeAnnihilatedMult { get; set; } = 0.25f;
	public float ScavengeEvacuatedMult { get; set; } = 1.15f;
	public float ScavengeDamagedBaseMult { get; set; } = 0.65f;
	public float ScavengeDamagedStructScale { get; set; } = 0.55f;
	public float ScavengeAmmoYieldMin { get; set; } = 0.15f;
	public float ScavengeAmmoYieldMax { get; set; } = 0.55f;

	// --- E. Economy & Player Permissions ---
	public bool EnforceWarehouseOverflow { get; set; } = true;
	public int DefaultStationWarehouseSize { get; set; } = 500;
	public bool AllowPlayerFieldRepairs { get; set; } = true;
	public bool AllowPlayerCraftRestores { get; set; } = true;
	public bool AllowPlayerWharfOrders { get; set; } = true;
	public bool AllowPlayerDispatches { get; set; } = true;
	public bool AllowPlayerStamps { get; set; } = true;
	public bool EnableIncomingDispatchPopups { get; set; } = true;
}

// 14. MULTI-CYCLE ENGINEERING WORK ORDER
public class EngineeringWorkOrder
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
	public string OrderType { get; set; } = "WharfOverhaul"; // CraftRestore, WharfOverhaul, WreckRebuild
	public string FleetName { get; set; } = "";
	public string ShipName { get; set; } = "";
	public string StationName { get; set; } = "";
	public string RelatedOwner { get; set; } = "";
	public int CyclesRemaining { get; set; } = 1;
	public int TotalCycles { get; set; } = 1;
	public int Quantity { get; set; } = 1;
	public bool TargetTenderPool { get; set; } = false;
	public bool IncludeAmmoResupply { get; set; } = true;
}

// 15. MULTIPLAYER ENGINEERING ACTION REQUEST (2.4b)
public class EngineeringActionRequest
{
	public string ActionType { get; set; } = "";
	public string FleetName { get; set; } = "";
	public string ShipName { get; set; } = "";
	public string PartKey { get; set; } = "";
	public string StationName { get; set; } = "";
	public bool UseFleetCargo { get; set; } = false;
	public bool TargetTenderPool { get; set; } = false;
	public bool IncludeAmmoResupply { get; set; } = true;
	public int Quantity { get; set; } = 1;

	// GM override payload fields
	public bool SetIsTender { get; set; } = false;
	public bool SetIsVirtual { get; set; } = false;
	public int SetShipRestoresAvail { get; set; } = -1;
	public int SetShipRestoresCap { get; set; } = -1;
	public int SetTenderRestoresAvail { get; set; } = -1;
	public int SetTenderRestoresCap { get; set; } = -1;
	public string SetCommander { get; set; } = null;
	public string SetShipClass { get; set; } = null;
	public string TargetFleetName { get; set; } = "";
	public bool MoveEntireDetachment { get; set; } = false;
}

// 16. RULE-DRIVEN ENGINEERING & FIELD REPAIR CALCULATOR
public static class EngineeringMath
{
	public static float GetDefaultScavengeMultiplier(string className)
	{
		if (string.IsNullOrWhiteSpace(className)) return 1.0f;
		if (className.Contains("Battleship", StringComparison.OrdinalIgnoreCase)) return 2.4f;
		if (className.Contains("Carrier", StringComparison.OrdinalIgnoreCase)) return 2.2f;
		if (className.Contains("Cruiser", StringComparison.OrdinalIgnoreCase)) return 1.65f;
		if (className.Contains("Destroyer", StringComparison.OrdinalIgnoreCase)) return 1.25f;
		if (className.Contains("Frigate", StringComparison.OrdinalIgnoreCase)) return 0.9f;
		if (className.Contains("Corvette", StringComparison.OrdinalIgnoreCase)) return 0.65f;
		return 1.0f;
	}

	public static float GetEffectiveScavengeMultiplier(string className, List<ShipClassDef> classes)
	{
		if (classes != null && !string.IsNullOrWhiteSpace(className))
		{
			ShipClassDef def = classes.FirstOrDefault(c => c.ClassName != null && c.ClassName.Equals(className, StringComparison.OrdinalIgnoreCase));
			if (def != null && def.ScavengeMultiplier > 0.01f)
				return def.ScavengeMultiplier;
		}
		return GetDefaultScavengeMultiplier(className);
	}

	public static float GetShipFieldRepairTargetHP(ShipPartStatus part, CampaignRules rules)
	{
		rules ??= new CampaignRules();
		float maxHp = part.EstimatedMaxHP > 0f ? part.EstimatedMaxHP : Math.Max(part.HP, 100f);
		float func = part.FunctioningThreshold > 0f ? part.FunctioningThreshold : maxHp * 0.15f;
		return Math.Clamp(func + maxHp * rules.ShipFieldRepairBonusPercent, func, maxHp);
	}

	public static float GetTenderFieldRepairTargetHP(ShipPartStatus part, CampaignRules rules)
	{
		rules ??= new CampaignRules();
		float maxHp = part.EstimatedMaxHP > 0f ? part.EstimatedMaxHP : Math.Max(part.HP, 100f);
		float func = part.FunctioningThreshold > 0f ? part.FunctioningThreshold : maxHp * 0.15f;
		return Math.Clamp(maxHp * rules.TenderRepairCapPercent, func, maxHp);
	}

	public static (int components, int credits) CalculateWharfOverhaulCost(Ship ship, CampaignRules rules, bool includeAmmo)
	{
		rules ??= new CampaignRules();
		if (ship == null) return (0, 0);

		float basePts = Math.Max(1f, rules.RepairSizeScaleBasePoints);
		float minScale = Math.Max(0.1f, rules.RepairSizeScaleMin);
		float maxScale = Math.Max(minScale, rules.RepairSizeScaleMax);
		int pts = ship.PointCost > 0 ? ship.PointCost : 500;
		float sizeScale = Math.Clamp(pts / basePts, minScale, maxScale);
		double roundStep = Math.Max(1.0, rules.CreditRoundingStep);

		int destParts = ship.DamagedParts?.Count(p => p.Destroyed) ?? 0;
		int dmgParts = (ship.DamagedParts?.Count ?? 0) - destParts;
		bool hasDmg = destParts > 0 || dmgParts > 0 || ship.CrewLost > 0 || ship.DcRestoresConsumed > 0 ||
					  (ship.MaxStructureHP > 0f && ship.StructureHP < ship.MaxStructureHP - 1f);

		int repComp = 0;
		int repCred = 0;
		if (hasDmg)
		{
			double rawComp = (destParts * rules.RepairCompPerDestroyedPart +
							  dmgParts * rules.RepairCompPerDamagedPart +
							  ship.DcRestoresConsumed * rules.RepairCompPerDcRestore) * sizeScale;
			double rawCred = (destParts * rules.RepairCreditsPerDestroyedPart +
							  dmgParts * rules.RepairCreditsPerDamagedPart +
							  ship.CrewLost * rules.RepairCreditsPerCrewLost) * sizeScale;
			repComp = Math.Max(1, (int)Math.Ceiling(rawComp));
			repCred = Math.Max((int)roundStep, (int)(Math.Ceiling(rawCred / roundStep) * roundStep));
		}

		int ammoComp = 0;
		int ammoCred = 0;
		if (includeAmmo && ship.MagazineStates != null)
		{
			double spentPoints = 0;
			foreach (ShipMagazineStatus mag in ship.MagazineStates)
			{
				if (mag.Expended <= 0) continue;
				CatalogMunition munDef = WarRoomCatalog.GetMunition(mag.MunitionKey);
				if (munDef != null && munDef.PointCost > 0)
					spentPoints += mag.Expended * munDef.PointsPerRound;
				else if (mag.MunitionKey.Contains("$MODMIS$", StringComparison.OrdinalIgnoreCase))
					spentPoints += mag.Expended * 2.0;
				else if (mag.InitialQty >= 1000)
					spentPoints += mag.Expended / 250.0;
				else
					spentPoints += mag.Expended / 25.0;
			}
			if (spentPoints > 0)
			{
				ammoComp = Math.Max(1, (int)Math.Ceiling(spentPoints * rules.ResupplyCompPerMunitionPoint));
				ammoCred = Math.Max((int)roundStep, (int)(Math.Ceiling(spentPoints * rules.ResupplyCreditsPerMunitionPoint / roundStep) * roundStep));
			}
		}

		return (repComp + ammoComp, repCred + ammoCred);
	}

	public static (int components, int credits) CalculateWreckRebuildCost(Ship ship, CampaignRules rules)
	{
		rules ??= new CampaignRules();
		int pts = ship != null && ship.PointCost > 0 ? ship.PointCost : 500;
		double roundStep = Math.Max(1.0, rules.CreditRoundingStep);

		double rawComp = pts * rules.WreckRebuildCompPerShipPoint * rules.WreckRebuildCostPercent;
		double rawCred = pts * rules.WreckRebuildCreditsPerShipPoint * rules.WreckRebuildCostPercent;

		int comp = Math.Max(1, (int)Math.Ceiling(rawComp));
		int cred = Math.Max((int)roundStep, (int)(Math.Ceiling(rawCred / roundStep) * roundStep));
		return (comp, cred);
	}

	public static (int minerals, int components, int fuel) CalculateAlliedWreckSalvage(Ship ship, CampaignRules rules, List<ShipClassDef> classes)
	{
		rules ??= new CampaignRules();
		int pts = ship != null && ship.PointCost > 0 ? ship.PointCost : 400;
		double ptsFactor = pts / 100.0;
		double classMult = GetEffectiveScavengeMultiplier(ship?.ShipClass, classes);
		double structRatio = (ship != null && ship.MaxStructureHP > 0f)
			? Math.Clamp(ship.StructureHP / ship.MaxStructureHP, 0.15f, 1f)
			: 0.55;
		double integ = rules.ScavengeDamagedBaseMult + rules.ScavengeDamagedStructScale * structRatio;

		int min = Math.Max(10, (int)Math.Round(ptsFactor * rules.ScavengeMineralsPer100Pts * classMult * integ));
		int comp = Math.Max(2, (int)Math.Round(ptsFactor * rules.ScavengeComponentsPer100Pts * classMult * integ * 0.85));
		int fuel = Math.Max(5, (int)Math.Round(ptsFactor * rules.ScavengeFuelPer100Pts * classMult * integ * 0.70));
		return (min, comp, fuel);
	}

	public static void RefreshShipDamageSummary(Ship ship)
	{
		if (ship == null) return;
		if (ship.WreckStatus == "Wreck" || ship.WreckStatus == "Annihilated" || ship.WreckStatus == "Towed")
			return;

		int destr = ship.DamagedParts?.Count(p => p.Destroyed) ?? 0;
		int total = ship.DamagedParts?.Count ?? 0;
		int partial = total - destr;

		if (total == 0 && ship.CrewLost == 0)
		{
			ship.DamageStatus = "Operational";
			ship.WreckStatus = "Operational";
			return;
		}

		List<string> bits = new List<string>();
		if (destr > 0) bits.Add($"{destr} destr");
		if (partial > 0) bits.Add($"{partial} dmg");
		if (ship.CrewLost > 0) bits.Add($"-{ship.CrewLost} crew");
		ship.DamageStatus = $"Damaged ({string.Join(", ", bits)})";
		ship.WreckStatus = "Damaged";
	}
}

// 17. BUREAUCRACY, OFFICIAL DISPATCHES & GALACTIC NEWS (2.4c — SETTING-AGNOSTIC)
public class AsciiSealDef
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
	public string Name { get; set; } = "Command Seal";
	public string AllowedFaction { get; set; } = ""; // empty = any faction
	public bool GmOnly { get; set; } = false;
	public string AsciiArt { get; set; } = "";
}

public class StampDef
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
	public string Label { get; set; } = "APPROVED";
	public string SubText { get; set; } = "";
	public string ColorHex { get; set; } = "#44dd88";
	public string AllowedFaction { get; set; } = ""; // empty = any faction
	public bool GmOnly { get; set; } = false;
}

public class AppliedStamp
{
	public string StampLabel { get; set; } = "";
	public string SubText { get; set; } = "";
	public string ColorHex { get; set; } = "#44dd88";
	public string AppliedBy { get; set; } = "";
	public int Cycle { get; set; } = 1;
	public float AngleDegrees { get; set; } = -3.5f;
}

public class OfficialDispatch
{
	public string Id { get; set; } = "";
	public string ParentId { get; set; } = "";
	public int Cycle { get; set; } = 1;
	public string TimestampUtc { get; set; } = "";
	public string Title { get; set; } = "OFFICIAL COMMUNIQUÉ";
	public string Classification { get; set; } = "UNCLASSIFIED";
	public string SealId { get; set; } = "";
	public string SealSnapshot { get; set; } = "";
	public string SenderName { get; set; } = "";
	public string SenderOrg { get; set; } = "";
	public string RecipientText { get; set; } = "";
	public string AccessScope { get; set; } = "All"; // All, GM Only, Faction:<Name>, Callsign:<Name>
	public string AuthorCallsign { get; set; } = "";
	public string Body { get; set; } = "";
	public List<AppliedStamp> Stamps { get; set; } = new List<AppliedStamp>();
}

public class NewsOutletDef
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
	public string Name { get; set; } = "Sector News Wire";
	public string Tagline { get; set; } = "Main Broadcast";
	public string AccentHex { get; set; } = "#55ccff";
}

public class NewsArticleItem
{
	public string OutletName { get; set; } = "Sector News Wire";
	public string OutletTagline { get; set; } = "Main Broadcast";
	public string AccentHex { get; set; } = "#55ccff";
	public string Headline { get; set; } = "";
	public string Body { get; set; } = "";
}

public class NewsIssue
{
	public string Id { get; set; } = "";
	public int Cycle { get; set; } = 1;
	public string TimestampUtc { get; set; } = "";
	public string BannerHeader { get; set; } = "SECTOR NEWS NETWORK — BULLETIN";
	public string AccessLabel { get; set; } = "All Channels";
	public string AudienceScope { get; set; } = "All";
	public bool IsBreaking { get; set; } = false;
	public List<NewsArticleItem> Articles { get; set; } = new List<NewsArticleItem>();
}

public class BureaucracyRegistryPack
{
	public List<AsciiSealDef> Seals { get; set; } = new List<AsciiSealDef>();
	public List<StampDef> Stamps { get; set; } = new List<StampDef>();
	public List<NewsOutletDef> NewsOutlets { get; set; } = new List<NewsOutletDef>();
}

public class BureaucracyConfig
{
	public int NextDocumentSequence { get; set; } = 1;
	public int NextNewsSequence { get; set; } = 1;
	public bool DefaultsSeeded { get; set; } = false;
	public List<AsciiSealDef> Seals { get; set; } = new List<AsciiSealDef>();
	public List<StampDef> Stamps { get; set; } = new List<StampDef>();
	public List<NewsOutletDef> NewsOutlets { get; set; } = new List<NewsOutletDef>();
	public List<OfficialDispatch> Dispatches { get; set; } = new List<OfficialDispatch>();
	public List<NewsIssue> NewsIssues { get; set; } = new List<NewsIssue>();

	public void EnsureDefaults()
	{
		Seals ??= new List<AsciiSealDef>();
		Stamps ??= new List<StampDef>();
		NewsOutlets ??= new List<NewsOutletDef>();
		Dispatches ??= new List<OfficialDispatch>();
		NewsIssues ??= new List<NewsIssue>();

		if (DefaultsSeeded) return;
		DefaultsSeeded = true;

		if (Seals.Count == 0)
		{
			Seals.Add(new AsciiSealDef
			{
				Id = "seal_hc",
				Name = "High Command",
				AsciiArt =
					"▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓\n" +
					"▓░░░░░▄█░░█▄░░░▄▄▄░░▓\n" +
					"▓░░░░█░█░░█░█░█░░░█░▓\n" +
					"▓░░░░█░████░█░█░░░░░▓\n" +
					"▓░░░░█░█░░█░█░█░░░█░▓\n" +
					"▓░░░░░▀█░░█▀░░░▀▀▀░░▓\n" +
					"▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓"
			});
			Seals.Add(new AsciiSealDef
			{
				Id = "seal_fleet",
				Name = "Fleet Operations",
				AsciiArt =
					"░░░░░░░░░░▲░░░░░░░░░░\n" +
					"░░░░░░░░░▲█▲░░░░░░░░░\n" +
					"░░░░░░░▲█████▲░░░░░░░\n" +
					"░░░░░▲███░░░███▲░░░░░\n" +
					"░░░▲███░░[FO]░░███▲░░\n" +
					"░░░░░▀▀▀▀▀▀▀▀▀▀▀▀▀░░░"
			});
			Seals.Add(new AsciiSealDef
			{
				Id = "seal_diplo",
				Name = "Diplomatic Corps",
				AsciiArt =
					"╔═══════════════════╗\n" +
					"║  ░░░  [ D C ]  ░░░║\n" +
					"║  ═══════╦═══════  ║\n" +
					"║   OFF.  ║  CABLE  ║\n" +
					"╚═══════════════════╝"
			});
		}

		if (Stamps.Count == 0)
		{
			Stamps.Add(new StampDef { Id = "st_approved", Label = "APPROVED", SubText = "AUTHORIZED", ColorHex = "#44dd88" });
			Stamps.Add(new StampDef { Id = "st_denied", Label = "DENIED", SubText = "REJECTED", ColorHex = "#ff5555" });
			Stamps.Add(new StampDef { Id = "st_classified", Label = "CLASSIFIED", SubText = "EYES ONLY", ColorHex = "#ffbb33", GmOnly = true });
			Stamps.Add(new StampDef { Id = "st_verified", Label = "VERIFIED", SubText = "LOGGED", ColorHex = "#55ccff" });
			Stamps.Add(new StampDef { Id = "st_urgent", Label = "URGENT", SubText = "PRIORITY", ColorHex = "#ff8844" });
			Stamps.Add(new StampDef { Id = "st_treaty", Label = "RATIFIED", SubText = "OFFICIAL SEAL", ColorHex = "#c888ff" });
		}

		if (NewsOutlets.Count == 0)
		{
			NewsOutlets.Add(new NewsOutletDef { Id = "out_snn", Name = "Sector News Wire", Tagline = "Primary Broadcast", AccentHex = "#55ccff" });
			NewsOutlets.Add(new NewsOutletDef { Id = "out_cmd", Name = "Command Press Office", Tagline = "Official Communiqué", AccentHex = "#ffaa44" });
			NewsOutlets.Add(new NewsOutletDef { Id = "out_trd", Name = "Trade & Freight Ticker", Tagline = "Commercial Bulletin", AccentHex = "#55ee88" });
			NewsOutlets.Add(new NewsOutletDef { Id = "out_ind", Name = "Independent Dispatch", Tagline = "Regional Desk", AccentHex = "#d088ff" });
		}
	}

	public static bool IsScopeVisibleTo(string scope, PlayerAccount account, bool isGm, string authorCallsign = "")
	{
		if (isGm) return true;
		if (string.IsNullOrWhiteSpace(scope) || scope.Equals("All", StringComparison.OrdinalIgnoreCase))
			return true;
		if (account == null) return false;

		if (!string.IsNullOrWhiteSpace(authorCallsign) &&
			authorCallsign.Equals(account.Callsign, StringComparison.OrdinalIgnoreCase))
			return true;

		if (scope.Equals("GM Only", StringComparison.OrdinalIgnoreCase))
			return false;

		if (scope.StartsWith("Faction:", StringComparison.OrdinalIgnoreCase))
		{
			string fac = scope.Substring("Faction:".Length).Trim();
			return !string.IsNullOrWhiteSpace(account.Faction) &&
				   account.Faction.Trim().Equals(fac, StringComparison.OrdinalIgnoreCase);
		}

		if (scope.StartsWith("Callsign:", StringComparison.OrdinalIgnoreCase))
		{
			string cs = scope.Substring("Callsign:".Length).Trim();
			return account.Callsign != null && account.Callsign.Trim().Equals(cs, StringComparison.OrdinalIgnoreCase);
		}

		return account.Callsign != null && account.Callsign.Trim().Equals(scope.Trim(), StringComparison.OrdinalIgnoreCase);
	}
}

public class BureauActionRequest
{
	public string ActionType { get; set; } = ""; // SendDispatch, ApplyStamp, DeleteDispatch, PublishNews, DeleteNews, SaveRegistry
	public string TargetId { get; set; } = "";
	public string PayloadJson { get; set; } = "";
}

public class BureauEventPayload
{
	public string EventType { get; set; } = ""; // NewDispatch, StampApplied, NewsPublished, BreakingNews
	public string TargetId { get; set; } = "";
	public string Title { get; set; } = "";
	public string Sender { get; set; } = "";
	public string AudienceScope { get; set; } = "All";
	public string AuthorCallsign { get; set; } = "";
	public bool IsBreaking { get; set; } = false;
	public string StampLabel { get; set; } = "";
	public string StampColorHex { get; set; } = "#44dd88";
}
