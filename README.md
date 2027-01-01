# Nebulous War Room

A multiplayer campaign manager, XML save sanitizer/patcher, engineering & logistics ledger, and RP bureaucracy terminal built in **Godot 4 (.NET / C#)** for **NEBULOUS: Fleet Command** campaigns.

Designed to be **100% setting-agnostic.** Ship classes, campaign rules, tech trees, faction seals, and news outlets are all configurable in-app and exportable as JSON presets.

---

## Features

### Campaign Dashboard & Economy
- **Stations, Fleets & Modules:** Track Minerals, Gas, Components, Fuel, Global Credits, Global RP, warehouse capacities, and per-cycle income with a 25-step Undo stack.
- **Interactive Tech Tree:** Dual Research/Edit modes with draggable nodes, prerequisites, and live multiplayer unlocking.
- **Rule-Driven Balance (`Campaign Rules`):** 5-tab configuration modal covering field repair caps, Restore crafting, Wharf overhaul formulas, wreck rebuilds, towing penalties, scavenge rates, warehouse overflow, and player permissions - with JSON preset export/import.

### Multiplayer Command Uplink (ENet)
- **Host / Join / Offline GM:** Built-in ENet server with GM-managed Commander accounts (`Rank`, `Callsign`, `Access Code`, `Faction`) and a staged briefing boot screen.
- **Ownership & Permissions:** Assign fleets and stations to specific Commanders, Factions, Shared, or GM Only. Commanders can request logistics transfers, submit loadout updates, perform permitted field repairs, and file trades through a GM-validated inbox.
- **Direct `PersistentFleet.save` Distribution:** Push compressed, SHA-256 verified `PersistentFleet.save` files to all connected Commanders on demand or automatically on Battle Start, with live per-player delivery tracking and automatic `.bak` backups.

### Nebulous XML Save Editor, Catalog & Battle Resolver
- **Save Sanitizer (`.sksave` → `PersistentFleet.save`):** Strips `CraftHangarState`, `TrackPoolState`, `BulkObjects`, `Camera`, `ScenarioState`, and `Map`, resets timers, and supports `.fleet` carrier air-wing sync.
- **Catalog & Mod Support:** Reads `WarRoomCatalog.json` (Stock + Workshop hulls, internal compartments, components, munitions, and spaceframes) and prompts an **Unmapped Class Resolver** when importing modded hulls.
- **GUID-First Battle Resolver:** Synchronized Combat Lockout overlay, per-player `Campaign / NPC Ally / Enemy` role assignment, GUID-first damage/crew/Restore/wreck syncing across multi-player Task Forces, and a caliber-aware Scavenge Generator.
- **Fleet Engineering & Drydock:** Ship & Replenishment Tender field repairs (with locked `RepairFloor`/`MinHP` values compiled straight back into `PersistentFleet.save`), Restore crafting queues, Wharf overhauls, and Wreck towing/salvage/rebuilds.

### Command Bureaucracy & Galactic News
- **Official Dispatches:** Monospace CENTCOM-style paperwork with customizable Unicode/ASCII faction seals, classification headers, threaded `RE:` replies, templates, tilted animated rubber stamps, and 1-click **Copy for Discord**.
- **Galactic News Network:** Multi-outlet news broadcasts with live **Breaking News** banners, synthesized audio cues, unread badges, and exportable/importable Bureaucracy Registry packs (`.json`).

### Interface & Localization
- **5 Live Tactical Themes**, subtle starfield background, and procedurally synthesized CIC sound effects.
- **Live `EN / RU` Language Switcher** saved per client.

---

## Quick Start (Release Build)

1. Download the latest `NebulousWarRoom-vX.X-win64.zip` from the [**Releases**](../../releases) page.
2. Extract the **entire folder** (keep `NebulousWarRoom.exe` alongside its `data_NebulousWarRoom_windows_x86_64` folder).
3. Run `NebulousWarRoom.exe`:
   - **Game Master:** Choose **Offline GM** or **Host Campaign (GM)** (default UDP port `7777`; works over LAN, port-forwarding, Tailscale, or ZeroTier). Open **XML Save Editor → Nebulous Folder** to point War Room at your Nebulous install directory.
   - **Commander:** Choose **Join (Commander)** and enter the Host IP, Port, Callsign, and Access Code provided by your GM.

---

## Building from Source

- **Requirements:** [Godot 4.x (.NET edition)](https://godotengine.org/) and the **.NET 8 SDK**.
- Clone the repository, open `project.godot` in Godot 4 (.NET), build the C# solution (`Alt + B`), and press `F5`.

---

## Roadmap

- **Phase 1–2 (`v1.0` – `v2.5a`):** Core Ledger, Multiplayer Uplink, XML Sanitizer & Drydock Compiler, Battle Resolver, Engineering/Tenders/Wharfs, Bureaucracy & Galactic News, EN/RU Localization, and Network Save Distribution - **Complete**.
- **Phase 3 (Next):** Multi-Sector Node-and-Lane Strategic Map with X4-style Highways & Jump Gates, Fuel/Towing transit, Tech-gated Jump Drives, and Nebulous-style Electronic Warfare (Radar tiers, ELINT triangulation, active jamming, and host-authoritative Fog of War).