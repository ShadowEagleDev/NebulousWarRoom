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
			}
		}

		return report;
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
