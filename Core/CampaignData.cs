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
}

// 2. THE FLEET
public class Fleet
{
	public string Name { get; set; } = "New Fleet";
	public string Owner { get; set; } = "Unassigned";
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
	public List<PlayerAccount> Accounts { get; set; } = new List<PlayerAccount>();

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
		List<string> report = new List<string>();
		CurrentCycle++;

		report.Add($"\n[b]--- CYCLE {CurrentCycle} STARTED ---[/b]");

		if (Stations != null)
		{
			foreach (var station in Stations)
			{
				if (station == null) continue;

				// 1. Process Mineral Refineries
				int minAvailable = station.StoredMinerals + station.TotalMineralIncome;
				int minUpkeep = station.TotalMineralUpkeep;
				if (minAvailable >= minUpkeep && minUpkeep > 0)
				{
					station.StoredMinerals -= minUpkeep;
					station.StoredComponents += station.TotalComponentIncome;
					report.Add($"- {station.Name} refined {minUpkeep} Min into {station.TotalComponentIncome} Comp.");
				}
				else if (minUpkeep > 0)
				{
					report.Add($"[color=orange]- {station.Name} lacked Minerals to run refineries![/color]");
				}

				// 2. Process Fuel Refineries
				int gasAvailable = station.StoredGas + station.TotalGasIncome;
				int gasUpkeep = station.TotalGasUpkeep;
				if (gasAvailable >= gasUpkeep && gasUpkeep > 0)
				{
					station.StoredGas -= gasUpkeep;
					station.StoredFuel += station.TotalFuelIncome;
					report.Add($"- {station.Name} refined {gasUpkeep} Gas into {station.TotalFuelIncome} Fuel.");
				}
				else if (gasUpkeep > 0)
				{
					report.Add($"[color=orange]- {station.Name} lacked Gas to run fuel refineries![/color]");
				}

				// 3. Add standard incomes
				station.StoredMinerals += station.TotalMineralIncome;
				station.StoredGas += station.TotalGasIncome;

				if (station.TotalCreditIncome > 0)
				{
					GlobalCredits += station.TotalCreditIncome;
					report.Add($"- {station.Name} generated {station.TotalCreditIncome} Cr.");
				}
				if (station.TotalRPIncome > 0)
				{
					GlobalRP += station.TotalRPIncome;
					report.Add($"- {station.Name} generated {station.TotalRPIncome} RP.");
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

					report.Add($"[color=red]- WARNING: {station.Name} warehouse overflowed! {lost} units lost.[/color]");
				}
			}
		}

		return report;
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
