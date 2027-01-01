using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

public class SaveOfferInfo
{
	public string TransferId { get; set; } = "";
	public string FileName { get; set; } = "PersistentFleet.save";
	public long RawBytes { get; set; } = 0;
	public long CompressedBytes { get; set; } = 0;
	public int TotalChunks { get; set; } = 0;
	public string Sha256Short { get; set; } = "";
	public string ContextNote { get; set; } = "";
	public string SenderName { get; set; } = "Game Master";
}

public class PeerTransferStatus
{
	public long PeerId { get; set; }
	public string DisplayName { get; set; } = "";
	public string State { get; set; } = "Offered";
	public int Percent { get; set; } = 0;
	public string Detail { get; set; } = "";
}

public partial class NetworkManager : Node
{
	public static NetworkManager Instance { get; private set; }

	public enum SessionMode { None, OfflineGM, HostGM, ClientPlayer }

	public SessionMode Mode { get; private set; } = SessionMode.None;
	public bool IsGameMaster => Mode == SessionMode.OfflineGM || Mode == SessionMode.HostGM || Mode == SessionMode.None;
	public bool IsHosting => Mode == SessionMode.HostGM;
	public bool IsClient => Mode == SessionMode.ClientPlayer;
	public int ActivePort { get; private set; } = 7777;

	public PlayerAccount LocalAccount { get; private set; }
	public Dictionary<long, PlayerAccount> ConnectedPlayers { get; } = new Dictionary<long, PlayerAccount>();
	public List<TradeOffer> PendingTrades { get; } = new List<TradeOffer>();
	public bool IsBattleActive { get; private set; } = false;
	public string ActiveBattleTitle { get; private set; } = "";

	// Provided by DashboardUI on the GM Host
	public Func<CampaignLedger> LedgerProvider;
	public Action OnBeforeHostMutation;
	public Action OnHostLedgerMutated;

	// Events consumed by UI
	public Action OnSessionChanged;
	public Action OnPeersChanged;
	public Action<string> OnLedgerReceived;
	public Action<string> OnLogMessage;
	public Action<PlayerAccount, string> OnAuthSucceeded;
	public Action<string> OnAuthFailed;
	public Action<bool, string> OnActionFeedback;
	public Action<List<string>, bool> OnCycleReportReceived;
	public Action<string, string> OnServerNotification;
	public Action<TradeOffer> OnTradeOfferReceived;
	public Action OnPendingTradesChanged;
	public Action<string> OnBattleStarted;
	public Action OnBattleAborted;
	public Action<BattleResolutionPayload> OnBattleResolved;
	public Action<long, EngineeringActionRequest> OnEngineeringRequestReceived;
	public Action<bool, string> OnEngineeringFeedback;
	public Action<long, BureauActionRequest> OnBureauRequestReceived;
	public Action<bool, string, string> OnBureauFeedback;
	public Action<BureauEventPayload> OnBureauEventReceived;

	// PersistentFleet.save chunked distribution events (2.5a)
	public Action<SaveOfferInfo> OnSaveOfferReceived;
	public Action<string, int, int> OnSaveTransferProgress;
	public Action<SaveOfferInfo, byte[]> OnSaveTransferReadyToWrite;
	public Action<string, string> OnSaveTransferFailed;
	public Action<SaveOfferInfo, List<PeerTransferStatus>> OnHostSaveDistributionUpdated;

	private const int SaveChunkSize = 32768;
	private SaveOfferInfo _activeHostSaveOffer;
	private readonly List<byte[]> _hostSaveChunks = new List<byte[]>();
	private readonly Dictionary<long, PeerTransferStatus> _hostSaveStatuses = new Dictionary<long, PeerTransferStatus>();
	private SaveOfferInfo _activeClientSaveOffer;
	private byte[][] _clientSaveChunks;

	private CampaignLedger _lastBroadcastLedger;
	private string _pendingCallsign = "";
	private string _pendingAccessCode = "";

	public override void _Ready()
	{
		Instance = this;

		Multiplayer.PeerConnected += OnPeerConnected;
		Multiplayer.PeerDisconnected += OnPeerDisconnected;
		Multiplayer.ConnectedToServer += OnConnectedToServer;
		Multiplayer.ConnectionFailed += OnConnectionFailed;
		Multiplayer.ServerDisconnected += OnServerDisconnected;
	}

	// --- SESSION LIFECYCLE ---

	public void StartOfflineGM()
	{
		Disconnect();
		Mode = SessionMode.OfflineGM;
		LocalAccount = new PlayerAccount { Callsign = "Game Master", RankTitle = "Game Master", Faction = "High Command" };
		SnapshotBroadcastBaseline(LedgerProvider?.Invoke());
		OnSessionChanged?.Invoke();
	}

	public Error StartHost(int port = 7777)
	{
		Disconnect();

		ENetMultiplayerPeer peer = new ENetMultiplayerPeer();
		Error err = peer.CreateServer(port, 32);
		if (err != Error.Ok)
		{
			OnLogMessage?.Invoke($"[color=#ff6666]Failed to host on port {port}: {err}[/color]");
			return err;
		}

		Multiplayer.MultiplayerPeer = peer;
		ActivePort = port;
		Mode = SessionMode.HostGM;
		LocalAccount = new PlayerAccount { Callsign = "Game Master", RankTitle = "Game Master", Faction = "High Command" };
		SnapshotBroadcastBaseline(LedgerProvider?.Invoke());

		OnLogMessage?.Invoke($"[color=#55ee88]Hosting War Room server on UDP port {port}.[/color]");
		OnSessionChanged?.Invoke();
		OnPeersChanged?.Invoke();
		return Error.Ok;
	}

	public Error JoinServer(string ip, int port, string callsign, string accessCode)
	{
		Disconnect();

		_pendingCallsign = callsign.Trim();
		_pendingAccessCode = accessCode.Trim();

		ENetMultiplayerPeer peer = new ENetMultiplayerPeer();
		Error err = peer.CreateClient(ip.Trim(), port);
		if (err != Error.Ok)
		{
			OnAuthFailed?.Invoke($"Could not initialize client ({err}).");
			return err;
		}

		Multiplayer.MultiplayerPeer = peer;
		ActivePort = port;
		Mode = SessionMode.ClientPlayer;
		return Error.Ok;
	}

	public void Disconnect()
	{
		if (Multiplayer.MultiplayerPeer != null && Multiplayer.MultiplayerPeer is not OfflineMultiplayerPeer)
		{
			Multiplayer.MultiplayerPeer.Close();
		}
		Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
		ConnectedPlayers.Clear();
		PendingTrades.Clear();
		_lastBroadcastLedger = null;
		LocalAccount = null;
		Mode = SessionMode.None;
		OnPeersChanged?.Invoke();
		OnPendingTradesChanged?.Invoke();
		IsBattleActive = false;
		ActiveBattleTitle = "";
		_activeHostSaveOffer = null;
		_hostSaveChunks.Clear();
		_hostSaveStatuses.Clear();
		_activeClientSaveOffer = null;
		_clientSaveChunks = null;
	}

	public void KickPeer(long peerId)
	{
		if (!IsHosting) return;
		if (ConnectedPlayers.TryGetValue(peerId, out PlayerAccount acc))
		{
			RpcId(peerId, MethodName.RpcForceDisconnect, "Disconnected by Game Master.");
			OnLogMessage?.Invoke($"[color=#ffaa44]Kicked {acc.RankTitle} {acc.Callsign}.[/color]");
		}
		if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer enet)
		{
			enet.DisconnectPeer((int)peerId);
		}
		ConnectedPlayers.Remove(peerId);
		OnPeersChanged?.Invoke();
	}

	// --- CLIENT -> HOST REQUEST API ---

	public void RequestTransfer(bool sourceIsStation, string sourceName, bool destIsStation, string destName, int min, int gas, int comp, int fuel)
	{
		if (!IsClient) return;
		RpcId(1, MethodName.RpcRequestTransfer, sourceIsStation, sourceName, destIsStation, destName, min, gas, comp, fuel);
	}

	public void RequestUpdateFleetLoadouts(string fleetName, List<ShipLoadoutEntry> updates)
	{
		if (!IsClient) return;
		RpcId(1, MethodName.RpcRequestUpdateLoadouts, fleetName, JsonSerializer.Serialize(updates));
	}

	public void RequestResearchTech(string techId)
	{
		if (!IsClient) return;
		RpcId(1, MethodName.RpcRequestResearchTech, techId);
	}

	public void RequestTrade(TradeOffer offer)
	{
		if (!IsClient || offer == null) return;
		RpcId(1, MethodName.RpcSubmitTradeOffer, JsonSerializer.Serialize(offer));
	}

	// --- GM TRADE RESOLUTION ---

	public bool RespondToTrade(string offerId, bool accept, out string errorMsg)
	{
		errorMsg = "";
		if (!IsHosting) return false;

		TradeOffer offer = PendingTrades.FirstOrDefault(t => t.Id == offerId);
		if (offer == null) { errorMsg = "Trade offer no longer pending."; return false; }

		CampaignLedger ledger = LedgerProvider?.Invoke();
		if (ledger == null) return false;

		if (accept)
		{
			OnBeforeHostMutation?.Invoke();
			if (!ledger.TryExecuteTrade(offer, out string summary))
			{
				errorMsg = summary;
				WarRoomUX.PlayAlertFeedback();
				return false;
			}

			PendingTrades.Remove(offer);
			OnPendingTradesChanged?.Invoke();

			string gmMsg = $"[color=#55ee88]Accepted trade from {offer.RequesterRank} {offer.RequesterCallsign}: {summary}[/color]";
			OnLogMessage?.Invoke(gmMsg);
			WarRoomUX.PlayConfirmFeedback();

			if (ConnectedPlayers.ContainsKey(offer.RequesterPeerId))
			{
				RpcId(offer.RequesterPeerId, MethodName.RpcNotifyEvent,
					$"[color=#55ee88]High Command ACCEPTED your trade request: {summary}[/color]", "confirm");
			}

			OnHostLedgerMutated?.Invoke();
			return true;
		}
		else
		{
			PendingTrades.Remove(offer);
			OnPendingTradesChanged?.Invoke();

			string summary = offer.BuildSummary();
			OnLogMessage?.Invoke($"[color=#ffaa44]Declined trade from {offer.RequesterRank} {offer.RequesterCallsign}: {summary}[/color]");
			WarRoomUX.PlayCancelFeedback();

			if (ConnectedPlayers.ContainsKey(offer.RequesterPeerId))
			{
				RpcId(offer.RequesterPeerId, MethodName.RpcNotifyEvent,
					$"[color=#ff6666]High Command DECLINED your trade request: {summary}[/color]", "cancel");
			}
			return true;
		}
	}

	// --- LIVE LEDGER BROADCASTS & DIFF NOTIFICATIONS ---

	private void SnapshotBroadcastBaseline(CampaignLedger ledger)
	{
		if (ledger == null) { _lastBroadcastLedger = null; return; }
		_lastBroadcastLedger = JsonSerializer.Deserialize<CampaignLedger>(JsonSerializer.Serialize(ledger));
	}

	public void BroadcastLedger(CampaignLedger ledger, bool emitDiffNotifications = true)
	{
		if (ledger == null) return;
		string json = JsonSerializer.Serialize(ledger);

		if (IsHosting && ConnectedPlayers.Count > 0)
		{
			foreach (long peerId in ConnectedPlayers.Keys.ToList())
			{
				RpcId(peerId, MethodName.RpcReceiveLedger, json);
			}

			if (emitDiffNotifications && _lastBroadcastLedger != null)
			{
				EmitDiffNotificationsToPeers(_lastBroadcastLedger, ledger);
			}
		}

		_lastBroadcastLedger = JsonSerializer.Deserialize<CampaignLedger>(json);
	}

	public void BroadcastCycleReport(CampaignLedger ledger, List<CycleLogEntry> entries)
	{
		if (ledger == null) return;
		BroadcastLedger(ledger, emitDiffNotifications: false);

		if (!IsHosting || ConnectedPlayers.Count == 0) return;

		foreach (var kv in ConnectedPlayers.ToList())
		{
			long peerId = kv.Key;
			PlayerAccount acc = kv.Value;

			List<string> lines = new List<string>();
			bool hasWarning = false;

			foreach (CycleLogEntry entry in entries)
			{
				bool visible = string.IsNullOrEmpty(entry.RelatedOwner) ||
							   CampaignLedger.CanAccountAccess(entry.RelatedOwner, acc);
				if (visible)
				{
					lines.Add(entry.Message);
					if (entry.IsWarning) hasWarning = true;
				}
			}

			RpcId(peerId, MethodName.RpcReceiveCycleReport, JsonSerializer.Serialize(lines), hasWarning);
		}
	}

	public void BroadcastUndo(CampaignLedger ledger)
	{
		if (ledger == null) return;
		BroadcastLedger(ledger, emitDiffNotifications: false);

		if (!IsHosting || ConnectedPlayers.Count == 0) return;

		string msg = $"[color=cyan]↩ High Command reverted campaign to Cycle {ledger.CurrentCycle}.[/color]";
		foreach (long peerId in ConnectedPlayers.Keys.ToList())
		{
			RpcId(peerId, MethodName.RpcNotifyEvent, msg, "undo");
		}
	}

	public void BroadcastCampaignLoaded(CampaignLedger ledger)
	{
		if (ledger == null) return;
		BroadcastLedger(ledger, emitDiffNotifications: false);

		if (!IsHosting || ConnectedPlayers.Count == 0) return;

		string msg = $"[color=#66ccff]High Command loaded a campaign save (Cycle {ledger.CurrentCycle}).[/color]";
		foreach (long peerId in ConnectedPlayers.Keys.ToList())
		{
			RpcId(peerId, MethodName.RpcNotifyEvent, msg, "notify");
		}
	}

	private void EmitDiffNotificationsToPeers(CampaignLedger prev, CampaignLedger curr)
	{
		foreach (var kv in ConnectedPlayers.ToList())
		{
			long peerId = kv.Key;
			PlayerAccount acc = kv.Value;

			// 1. Fleet ownership / creation / removal changes
			foreach (Fleet curF in curr.Fleets)
			{
				bool nowHas = CampaignLedger.CanAccountAccess(curF.Owner, acc);
				Fleet oldF = prev.Fleets.FirstOrDefault(f => f.Name == curF.Name);
				bool hadBefore = oldF != null && CampaignLedger.CanAccountAccess(oldF.Owner, acc);

				if (nowHas && !hadBefore)
				{
					string verb = oldF == null ? "New Fleet under your clearance" : "Fleet assigned to your clearance";
					RpcId(peerId, MethodName.RpcNotifyEvent, $"[color=#55ddff]{verb}: {curF.Name} [{curF.Owner}].[/color]", "notify");
				}
			}

			foreach (Fleet oldF in prev.Fleets)
			{
				if (!CampaignLedger.CanAccountAccess(oldF.Owner, acc)) continue;
				Fleet curF = curr.Fleets.FirstOrDefault(f => f.Name == oldF.Name);
				bool stillHas = curF != null && CampaignLedger.CanAccountAccess(curF.Owner, acc);

				if (!stillHas)
				{
					string verb = curF == null ? "removed from registry" : "reassigned away from your clearance";
					RpcId(peerId, MethodName.RpcNotifyEvent, $"[color=#ffaa44]Fleet '{oldF.Name}' was {verb}.[/color]", "cancel");
				}
			}

			// 2. Station clearance / creation / removal changes
			foreach (Station curS in curr.Stations)
			{
				bool nowHas = CampaignLedger.CanAccountAccess(curS.Owner, acc);
				Station oldS = prev.Stations.FirstOrDefault(s => s.Name == curS.Name);
				bool hadBefore = oldS != null && CampaignLedger.CanAccountAccess(oldS.Owner, acc);

				if (nowHas && !hadBefore)
				{
					string verb = oldS == null ? "New Station under your clearance" : "Station clearance granted";
					RpcId(peerId, MethodName.RpcNotifyEvent, $"[color=#55ddff]{verb}: {curS.Name} [{curS.Owner}].[/color]", "notify");
				}
			}

			foreach (Station oldS in prev.Stations)
			{
				if (!CampaignLedger.CanAccountAccess(oldS.Owner, acc)) continue;
				Station curS = curr.Stations.FirstOrDefault(s => s.Name == oldS.Name);
				bool stillHas = curS != null && CampaignLedger.CanAccountAccess(curS.Owner, acc);

				if (!stillHas)
				{
					string verb = curS == null ? "removed from registry" : "revoked from your clearance";
					RpcId(peerId, MethodName.RpcNotifyEvent, $"[color=#ffaa44]Station '{oldS.Name}' was {verb}.[/color]", "cancel");
				}
			}

			// 3. Tech unlock / GM override revert changes
			foreach (TechNodeData curT in curr.TechTree)
			{
				TechNodeData oldT = prev.TechTree.FirstOrDefault(t => t.Id == curT.Id);
				if (oldT == null) continue;

				if (curT.IsUnlocked && !oldT.IsUnlocked)
				{
					RpcId(peerId, MethodName.RpcNotifyEvent, $"[color=lime]Technology unlocked: {curT.Name}.[/color]", "research");
				}
				else if (!curT.IsUnlocked && oldT.IsUnlocked)
				{
					RpcId(peerId, MethodName.RpcNotifyEvent, $"[color=#ffaa44]Technology locked by High Command: {curT.Name}.[/color]", "undo");
				}
			}
		}
	}

	// --- MULTIPLAYER SIGNALS ---

	private void OnPeerConnected(long id)
	{
		if (IsHosting)
			OnLogMessage?.Invoke($"[color=#88aacc]Incoming connection (Peer #{id}) — awaiting credentials...[/color]");
	}

	private void OnPeerDisconnected(long id)
	{
		if (IsHosting && ConnectedPlayers.TryGetValue(id, out PlayerAccount acc))
		{
			ConnectedPlayers.Remove(id);
			if (_hostSaveStatuses.TryGetValue(id, out PeerTransferStatus pst))
			{
				pst.State = "Disconnected";
				pst.Detail = "Peer disconnected";
				NotifyHostSaveStatuses();
			}
			OnLogMessage?.Invoke($"[color=#ffaa44]{acc.RankTitle} {acc.Callsign} disconnected.[/color]");
			WarRoomUX.PlayCancelFeedback();

			foreach (long otherPeer in ConnectedPlayers.Keys.ToList())
			{
				RpcId(otherPeer, MethodName.RpcNotifyEvent,
					$"[color=#ffaa44]{acc.RankTitle} {acc.Callsign} closed uplink.[/color]", "cancel");
			}
			OnPeersChanged?.Invoke();
		}
	}

	private void OnConnectedToServer()
	{
		RpcId(1, MethodName.RpcSubmitLogin, _pendingCallsign, _pendingAccessCode);
	}

	private void OnConnectionFailed()
	{
		Disconnect();
		OnAuthFailed?.Invoke("Connection timed out or refused. Verify the GM's IP and port.");
	}

	private void OnServerDisconnected()
	{
		Disconnect();
		OnLogMessage?.Invoke("[color=#ff6666]Lost connection to the Game Master's server.[/color]");
		OnAuthFailed?.Invoke("Disconnected from host server.");
		OnSessionChanged?.Invoke();
	}

	// --- AUTH & SYNC RPCs ---

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcSubmitLogin(string callsign, string accessCode)
	{
		if (!IsHosting) return;

		int senderId = Multiplayer.GetRemoteSenderId();
		CampaignLedger ledger = LedgerProvider?.Invoke();
		if (ledger == null)
		{
			RpcId(senderId, MethodName.RpcLoginRejected, "Host campaign ledger is not initialized.");
			return;
		}

		PlayerAccount account = ledger.Accounts.FirstOrDefault(a =>
			a.IsActive &&
			string.Equals(a.Callsign.Trim(), callsign.Trim(), StringComparison.OrdinalIgnoreCase) &&
			string.Equals(a.AccessCode, accessCode, StringComparison.Ordinal));

		if (account == null)
		{
			OnLogMessage?.Invoke($"[color=#ff6666]Rejected login attempt for '{callsign}' (Peer #{senderId}).[/color]");
			WarRoomUX.PlayAlertFeedback();
			RpcId(senderId, MethodName.RpcLoginRejected, "Invalid Callsign or Access Code.");
			return;
		}

		var existing = ConnectedPlayers.FirstOrDefault(kv => kv.Value.Id == account.Id);
		if (existing.Value != null)
		{
			RpcId(senderId, MethodName.RpcLoginRejected, $"{account.Callsign} is already logged in.");
			return;
		}

		ConnectedPlayers[senderId] = account;
		string accountJson = JsonSerializer.Serialize(account);
		string ledgerJson = JsonSerializer.Serialize(ledger);

		RpcId(senderId, MethodName.RpcLoginApproved, accountJson, ledgerJson);
		if (IsBattleActive)
		{
			RpcId(senderId, MethodName.RpcBattleStarted, ActiveBattleTitle);
		}
		OnLogMessage?.Invoke($"[color=#55ee88]{account.RankTitle} {account.Callsign} connected (Peer #{senderId}).[/color]");
		WarRoomUX.PlayPeerJoined();

		// Notify all other connected Commanders with join sound + log entry
		foreach (long otherPeer in ConnectedPlayers.Keys.ToList())
		{
			if (otherPeer == senderId) continue;
			RpcId(otherPeer, MethodName.RpcNotifyEvent,
				$"[color=#55ee88]{account.RankTitle} {account.Callsign} joined the War Room.[/color]", "join");
		}

		OnPeersChanged?.Invoke();
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcLoginApproved(string accountJson, string ledgerJson)
	{
		LocalAccount = JsonSerializer.Deserialize<PlayerAccount>(accountJson);
		OnLedgerReceived?.Invoke(ledgerJson);
		OnAuthSucceeded?.Invoke(LocalAccount, ledgerJson);
		OnSessionChanged?.Invoke();
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcLoginRejected(string reason)
	{
		Disconnect();
		OnAuthFailed?.Invoke(reason);
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcForceDisconnect(string reason)
	{
		Disconnect();
		OnAuthFailed?.Invoke(reason);
		OnSessionChanged?.Invoke();
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcReceiveLedger(string ledgerJson)
	{
		if (!IsClient) return;
		OnLedgerReceived?.Invoke(ledgerJson);
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcReceiveCycleReport(string linesJson, bool hasWarning)
	{
		if (!IsClient) return;
		List<string> lines = JsonSerializer.Deserialize<List<string>>(linesJson) ?? new List<string>();
		OnCycleReportReceived?.Invoke(lines, hasWarning);
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcNotifyEvent(string bbcodeMessage, string soundType)
	{
		if (!IsClient) return;
		OnServerNotification?.Invoke(bbcodeMessage, soundType);
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcActionFeedback(bool success, string message)
	{
		OnActionFeedback?.Invoke(success, message);
	}

	// --- GAMEPLAY ACTION RPCs (HOST-VALIDATED) ---

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcRequestTransfer(bool sourceIsStation, string sourceName, bool destIsStation, string destName, int min, int gas, int comp, int fuel)
	{
		if (!IsHosting) return;
		int senderId = Multiplayer.GetRemoteSenderId();
		if (!ConnectedPlayers.TryGetValue(senderId, out PlayerAccount acc)) return;

		CampaignLedger ledger = LedgerProvider?.Invoke();
		if (ledger == null) return;

		OnBeforeHostMutation?.Invoke();
		if (ledger.TryExecuteTransfer(sourceIsStation, sourceName, destIsStation, destName, min, gas, comp, fuel, acc, out string msg))
		{
			OnLogMessage?.Invoke($"[color=#55ee88][{acc.Callsign}] {msg}[/color]");
			WarRoomUX.PlayNotifyFeedback();
			RpcId(senderId, MethodName.RpcActionFeedback, true, msg);
			OnHostLedgerMutated?.Invoke();
		}
		else
		{
			OnLogMessage?.Invoke($"[color=#ffaa44][{acc.Callsign}] Transfer denied: {msg}[/color]");
			RpcId(senderId, MethodName.RpcActionFeedback, false, msg);
		}
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcRequestUpdateLoadouts(string fleetName, string loadoutsJson)
	{
		if (!IsHosting) return;
		int senderId = Multiplayer.GetRemoteSenderId();
		if (!ConnectedPlayers.TryGetValue(senderId, out PlayerAccount acc)) return;

		CampaignLedger ledger = LedgerProvider?.Invoke();
		if (ledger == null) return;

		Fleet targetFleet = ledger.Fleets.FirstOrDefault(f => f.Name == fleetName);
		if (targetFleet == null)
		{
			RpcId(senderId, MethodName.RpcActionFeedback, false, $"Fleet '{fleetName}' no longer exists.");
			return;
		}

		if (!CampaignLedger.CanAccountAccess(targetFleet.Owner, acc))
		{
			RpcId(senderId, MethodName.RpcActionFeedback, false, $"Access denied: you do not command {fleetName}.");
			return;
		}

		List<ShipLoadoutEntry> updates = JsonSerializer.Deserialize<List<ShipLoadoutEntry>>(loadoutsJson);
		if (updates == null) return;

		OnBeforeHostMutation?.Invoke();
		int updatedCount = 0;

		foreach (ShipLoadoutEntry entry in updates)
		{
			Ship ship = null;
			if (entry.Index >= 0 && entry.Index < targetFleet.Ships.Count && targetFleet.Ships[entry.Index].Name == entry.ShipName)
				ship = targetFleet.Ships[entry.Index];
			else
				ship = targetFleet.Ships.FirstOrDefault(s => s.Name == entry.ShipName);

			if (ship != null)
			{
				string cleanLoadout = string.IsNullOrWhiteSpace(entry.AmmoLoad) ? "Standard" : entry.AmmoLoad.Trim();
				if (ship.AmmoLoad != cleanLoadout)
				{
					ship.AmmoLoad = cleanLoadout;
					updatedCount++;
				}
			}
		}

		string summary = updatedCount > 0
			? $"Updated loadout notes on {updatedCount} ship(s) in {fleetName}."
			: $"No loadout changes detected for {fleetName}.";

		OnLogMessage?.Invoke($"[color=#66ddff][{acc.Callsign}] {summary}[/color]");
		WarRoomUX.PlayNotifyFeedback();
		RpcId(senderId, MethodName.RpcActionFeedback, true, summary);
		OnHostLedgerMutated?.Invoke();
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcRequestResearchTech(string techId)
	{
		if (!IsHosting) return;
		int senderId = Multiplayer.GetRemoteSenderId();
		if (!ConnectedPlayers.TryGetValue(senderId, out PlayerAccount acc)) return;

		CampaignLedger ledger = LedgerProvider?.Invoke();
		if (ledger == null) return;

		if (!ledger.AllowPlayerResearch)
		{
			RpcId(senderId, MethodName.RpcActionFeedback, false, "Tech Tree research is currently restricted to the Game Master.");
			return;
		}

		TechNodeData node = ledger.TechTree.FirstOrDefault(t => t.Id == techId);
		if (node == null)
		{
			RpcId(senderId, MethodName.RpcActionFeedback, false, "Tech node not found.");
			return;
		}

		if (node.IsUnlocked)
		{
			RpcId(senderId, MethodName.RpcActionFeedback, false, $"{node.Name} is already unlocked.");
			return;
		}

		if (node.PrerequisiteIds != null)
		{
			foreach (string reqId in node.PrerequisiteIds)
			{
				TechNodeData req = ledger.TechTree.FirstOrDefault(t => t.Id == reqId);
				if (req != null && !req.IsUnlocked)
				{
					RpcId(senderId, MethodName.RpcActionFeedback, false, $"Missing prerequisite: {req.Name}.");
					return;
				}
			}
		}

		if (ledger.GlobalRP < node.RpCost)
		{
			RpcId(senderId, MethodName.RpcActionFeedback, false, $"Insufficient RP for {node.Name} (need {node.RpCost}, have {ledger.GlobalRP}).");
			return;
		}

		OnBeforeHostMutation?.Invoke();
		ledger.GlobalRP -= node.RpCost;
		node.IsUnlocked = true;

		string msg = $"Researched Tech: {node.Name} (-{node.RpCost} RP).";
		OnLogMessage?.Invoke($"[color=lime][{acc.Callsign}] {msg}[/color]");
		WarRoomUX.PlayResearchFeedback();
		RpcId(senderId, MethodName.RpcActionFeedback, true, msg);
		OnHostLedgerMutated?.Invoke();
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcSubmitTradeOffer(string offerJson)
	{
		if (!IsHosting) return;
		int senderId = Multiplayer.GetRemoteSenderId();
		if (!ConnectedPlayers.TryGetValue(senderId, out PlayerAccount acc)) return;

		TradeOffer offer = JsonSerializer.Deserialize<TradeOffer>(offerJson);
		if (offer == null) return;

		offer.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
		offer.RequesterPeerId = senderId;
		offer.RequesterCallsign = acc.Callsign;
		offer.RequesterRank = acc.RankTitle;
		offer.RequesterFaction = acc.Faction;

		PendingTrades.Add(offer);
		OnLogMessage?.Invoke($"[color=#ffcc44]Incoming Trade Request from {acc.RankTitle} {acc.Callsign}: {offer.BuildSummary()}[/color]");
		WarRoomUX.PlayTradeIncoming();

		RpcId(senderId, MethodName.RpcNotifyEvent,
			$"[color=#55ddff]Message sent — Trade request transmitted to High Command ({offer.BuildSummary()}).[/color]", "confirm");

		OnPendingTradesChanged?.Invoke();
		OnTradeOfferReceived?.Invoke(offer);
	}

	// --- BATTLE RESOLVER SYNCHRONIZATION (2.3c) ---

	public void StartBattle(string battleTitle)
	{
		if (!IsGameMaster) return;

		IsBattleActive = true;
		ActiveBattleTitle = string.IsNullOrWhiteSpace(battleTitle) ? "Sector Engagement" : battleTitle.Trim();

		OnLogMessage?.Invoke($"[color=#ff5555][b]⚔ BATTLE STATIONS — {ActiveBattleTitle} initiated. All terminals locked.[/b][/color]");
		OnBattleStarted?.Invoke(ActiveBattleTitle);

		if (IsHosting && ConnectedPlayers.Count > 0)
		{
			foreach (long peerId in ConnectedPlayers.Keys.ToList())
				RpcId(peerId, MethodName.RpcBattleStarted, ActiveBattleTitle);
		}
	}

	public void AbortBattle()
	{
		if (!IsGameMaster) return;

		IsBattleActive = false;
		ActiveBattleTitle = "";
		OnLogMessage?.Invoke("[color=#ffaa44]Combat lockout cancelled by High Command.[/color]");
		OnBattleAborted?.Invoke();

		if (IsHosting && ConnectedPlayers.Count > 0)
		{
			foreach (long peerId in ConnectedPlayers.Keys.ToList())
				RpcId(peerId, MethodName.RpcBattleAborted);
		}
	}

	public void BroadcastBattleResolved(CampaignLedger ledger, BattleResolutionPayload payload)
	{
		if (!IsGameMaster || payload == null) return;

		IsBattleActive = false;
		ActiveBattleTitle = "";

		BroadcastLedger(ledger, emitDiffNotifications: false);

		string payloadJson = JsonSerializer.Serialize(payload);
		OnBattleResolved?.Invoke(payload);

		if (IsHosting && ConnectedPlayers.Count > 0)
		{
			foreach (long peerId in ConnectedPlayers.Keys.ToList())
				RpcId(peerId, MethodName.RpcBattleResolved, payloadJson);
		}
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcBattleStarted(string battleTitle)
	{
		if (!IsClient) return;
		IsBattleActive = true;
		ActiveBattleTitle = battleTitle;
		OnBattleStarted?.Invoke(battleTitle);
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcBattleAborted()
	{
		if (!IsClient) return;
		IsBattleActive = false;
		ActiveBattleTitle = "";
		OnBattleAborted?.Invoke();
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcBattleResolved(string payloadJson)
	{
		if (!IsClient) return;
		IsBattleActive = false;
		ActiveBattleTitle = "";
		BattleResolutionPayload payload = JsonSerializer.Deserialize<BattleResolutionPayload>(payloadJson);
		if (payload != null)
			OnBattleResolved?.Invoke(payload);
	}

	// --- ENGINEERING & REPAIR RPCS (2.4b) ---

	public void RequestEngineeringAction(EngineeringActionRequest req)
	{
		if (req == null) return;
		if (IsGameMaster)
		{
			OnEngineeringRequestReceived?.Invoke(0, req);
			return;
		}
		if (IsClient)
		{
			string json = JsonSerializer.Serialize(req);
			RpcId(1, MethodName.RpcRequestEngineeringAction, json);
		}
	}

	public void SendEngineeringFeedback(long peerId, bool ok, string message)
	{
		if (peerId <= 0)
		{
			OnEngineeringFeedback?.Invoke(ok, message);
			return;
		}
		if (IsHosting)
		{
			RpcId(peerId, MethodName.RpcEngineeringFeedback, ok, message);
		}
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcRequestEngineeringAction(string reqJson)
	{
		if (!IsHosting) return;
		long senderId = Multiplayer.GetRemoteSenderId();
		EngineeringActionRequest req = JsonSerializer.Deserialize<EngineeringActionRequest>(reqJson);
		if (req != null)
			OnEngineeringRequestReceived?.Invoke(senderId, req);
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcEngineeringFeedback(bool ok, string message)
	{
		if (!IsClient) return;
		OnEngineeringFeedback?.Invoke(ok, message);
	}

	// --- BUREAUCRACY, DISPATCHES & GALACTIC NEWS RPCS (2.4c) ---

	public void RequestBureauAction(BureauActionRequest req)
	{
		if (req == null) return;
		if (IsGameMaster)
		{
			OnBureauRequestReceived?.Invoke(0, req);
			return;
		}
		if (IsClient)
		{
			string json = JsonSerializer.Serialize(req);
			RpcId(1, MethodName.RpcRequestBureauAction, json);
		}
	}

	public void SendBureauFeedback(long peerId, bool ok, string message, string targetId = "")
	{
		if (peerId <= 0)
		{
			OnBureauFeedback?.Invoke(ok, message, targetId ?? "");
			return;
		}
		if (IsHosting)
		{
			RpcId(peerId, MethodName.RpcBureauFeedback, ok, message, targetId ?? "");
		}
	}

	public void BroadcastBureauEvent(BureauEventPayload ev, long excludePeerId = -1)
	{
		if (!IsGameMaster || ev == null) return;

		if (excludePeerId != 0)
			OnBureauEventReceived?.Invoke(ev);

		if (IsHosting && ConnectedPlayers.Count > 0)
		{
			string evJson = JsonSerializer.Serialize(ev);
			foreach (var kv in ConnectedPlayers.ToList())
			{
				if (kv.Key == excludePeerId) continue;
				if (BureaucracyConfig.IsScopeVisibleTo(ev.AudienceScope, kv.Value, isGm: false, ev.AuthorCallsign))
				{
					RpcId(kv.Key, MethodName.RpcBureauEvent, evJson);
				}
			}
		}
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcRequestBureauAction(string reqJson)
	{
		if (!IsHosting) return;
		long senderId = Multiplayer.GetRemoteSenderId();
		BureauActionRequest req = JsonSerializer.Deserialize<BureauActionRequest>(reqJson);
		if (req != null)
			OnBureauRequestReceived?.Invoke(senderId, req);
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcBureauFeedback(bool ok, string message, string targetId)
	{
		if (!IsClient) return;
		OnBureauFeedback?.Invoke(ok, message, targetId);
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcBureauEvent(string evJson)
	{
		if (!IsClient) return;
		BureauEventPayload ev = JsonSerializer.Deserialize<BureauEventPayload>(evJson);
		if (ev != null)
			OnBureauEventReceived?.Invoke(ev);
	}

	// --- PERSISTENTFLEET.SAVE CHUNKED DISTRIBUTION (2.5a) ---

	public bool StartSaveDistribution(string filePath, string contextNote, out string error)
	{
		error = "";
		if (!IsHosting)
		{
			error = "You must be hosting a multiplayer session to distribute saves.";
			return false;
		}
		if (ConnectedPlayers.Count == 0)
		{
			error = "No Commanders are currently connected.";
			return false;
		}
		if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
		{
			error = "Selected save file does not exist.";
			return false;
		}

		try
		{
			byte[] raw = File.ReadAllBytes(filePath);
			if (raw.Length == 0)
			{
				error = "Selected save file is empty.";
				return false;
			}
			if (raw.Length > 50 * 1024 * 1024)
			{
				error = "Save file exceeds 50 MB transfer safety limit.";
				return false;
			}

			string shaShort = ComputeSha256Short(raw);
			byte[] compressed = GZipCompress(raw);

			_hostSaveChunks.Clear();
			for (int offset = 0; offset < compressed.Length; offset += SaveChunkSize)
			{
				int len = Math.Min(SaveChunkSize, compressed.Length - offset);
				byte[] slice = new byte[len];
				Buffer.BlockCopy(compressed, offset, slice, 0, len);
				_hostSaveChunks.Add(slice);
			}

			string srcName = Path.GetFileName(filePath);
			string fullNote = string.IsNullOrWhiteSpace(contextNote) ? "" : contextNote.Trim();
			if (!srcName.Equals("PersistentFleet.save", StringComparison.OrdinalIgnoreCase))
				fullNote = string.IsNullOrEmpty(fullNote) ? $"Source: {srcName}" : $"{fullNote} (Source: {srcName})";

			_activeHostSaveOffer = new SaveOfferInfo
			{
				TransferId = Guid.NewGuid().ToString("N").Substring(0, 10),
				FileName = "PersistentFleet.save",
				RawBytes = raw.Length,
				CompressedBytes = compressed.Length,
				TotalChunks = _hostSaveChunks.Count,
				Sha256Short = shaShort,
				ContextNote = fullNote,
				SenderName = LocalAccount?.Callsign ?? "Game Master"
			};

			_hostSaveStatuses.Clear();
			string offerJson = JsonSerializer.Serialize(_activeHostSaveOffer);
			foreach (var kv in ConnectedPlayers.ToList())
			{
				_hostSaveStatuses[kv.Key] = new PeerTransferStatus
				{
					PeerId = kv.Key,
					DisplayName = $"{kv.Value.RankTitle} {kv.Value.Callsign}".Trim(),
					State = "Offered",
					Percent = 0,
					Detail = "Awaiting Commander response..."
				};
				RpcId(kv.Key, MethodName.RpcSaveOffer, offerJson);
			}

			OnLogMessage?.Invoke($"[color=#55ddff]Offered PersistentFleet.save ({raw.Length / 1024} KB → {compressed.Length / 1024} KB gz) to {ConnectedPlayers.Count} Commander(s).[/color]");
			NotifyHostSaveStatuses();
			return true;
		}
		catch (Exception ex)
		{
			error = $"Could not prepare save file: {ex.Message}";
			return false;
		}
	}

	public void ResendSaveOfferToPeer(long peerId)
	{
		if (!IsHosting || _activeHostSaveOffer == null) return;
		if (!ConnectedPlayers.TryGetValue(peerId, out PlayerAccount acc)) return;

		_hostSaveStatuses[peerId] = new PeerTransferStatus
		{
			PeerId = peerId,
			DisplayName = $"{acc.RankTitle} {acc.Callsign}".Trim(),
			State = "Offered",
			Percent = 0,
			Detail = "Re-offered..."
		};
		RpcId(peerId, MethodName.RpcSaveOffer, JsonSerializer.Serialize(_activeHostSaveOffer));
		NotifyHostSaveStatuses();
	}

	public void ResendSaveOfferToAll()
	{
		if (!IsHosting || _activeHostSaveOffer == null) return;
		foreach (long peerId in ConnectedPlayers.Keys.ToList())
		{
			ResendSaveOfferToPeer(peerId);
		}
	}

	public void AcceptSaveOffer(string transferId)
	{
		if (!IsClient || _activeClientSaveOffer == null || _activeClientSaveOffer.TransferId != transferId) return;
		_clientSaveChunks = new byte[_activeClientSaveOffer.TotalChunks][];
		RpcId(1, MethodName.RpcSaveOfferResponse, transferId, true, "");
	}

	public void DeclineSaveOffer(string transferId)
	{
		if (!IsClient) return;
		_activeClientSaveOffer = null;
		_clientSaveChunks = null;
		RpcId(1, MethodName.RpcSaveOfferResponse, transferId, false, "Declined by Commander");
	}

	public void ReportSaveInstallResult(string transferId, bool ok, string detail)
	{
		if (!IsClient) return;
		RpcId(1, MethodName.RpcSaveInstallResult, transferId, ok, detail ?? "");
	}

	private void NotifyHostSaveStatuses()
	{
		if (_activeHostSaveOffer == null) return;
		OnHostSaveDistributionUpdated?.Invoke(_activeHostSaveOffer, _hostSaveStatuses.Values.ToList());
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcSaveOffer(string offerJson)
	{
		if (!IsClient) return;
		SaveOfferInfo offer = JsonSerializer.Deserialize<SaveOfferInfo>(offerJson);
		if (offer == null) return;
		_activeClientSaveOffer = offer;
		_clientSaveChunks = null;
		OnSaveOfferReceived?.Invoke(offer);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcSaveOfferResponse(string transferId, bool accepted, string reason)
	{
		if (!IsHosting || _activeHostSaveOffer == null || _activeHostSaveOffer.TransferId != transferId) return;
		long senderId = Multiplayer.GetRemoteSenderId();
		if (!_hostSaveStatuses.TryGetValue(senderId, out PeerTransferStatus st)) return;

		if (!accepted)
		{
			st.State = "Declined";
			st.Percent = 0;
			st.Detail = string.IsNullOrWhiteSpace(reason) ? "Declined" : reason;
			OnLogMessage?.Invoke($"[color=#ffaa44]{st.DisplayName} declined PersistentFleet.save.[/color]");
			NotifyHostSaveStatuses();
			return;
		}

		st.State = "Transferring";
		st.Percent = 0;
		st.Detail = "Streaming chunks...";
		NotifyHostSaveStatuses();

		if (_hostSaveChunks.Count > 0)
			RpcId(senderId, MethodName.RpcSaveChunk, transferId, 0, _hostSaveChunks[0]);
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcSaveChunk(string transferId, int chunkIndex, byte[] data)
	{
		if (!IsClient || _activeClientSaveOffer == null || _activeClientSaveOffer.TransferId != transferId || _clientSaveChunks == null)
			return;
		if (chunkIndex < 0 || chunkIndex >= _clientSaveChunks.Length)
			return;

		_clientSaveChunks[chunkIndex] = data ?? Array.Empty<byte>();
		OnSaveTransferProgress?.Invoke(transferId, chunkIndex + 1, _clientSaveChunks.Length);

		int nextIdx = chunkIndex + 1;
		if (nextIdx < _clientSaveChunks.Length)
		{
			RpcId(1, MethodName.RpcSaveChunkAck, transferId, nextIdx);
			return;
		}

		try
		{
			int totalLen = _clientSaveChunks.Sum(c => c?.Length ?? 0);
			byte[] compressed = new byte[totalLen];
			int pos = 0;
			foreach (byte[] part in _clientSaveChunks)
			{
				if (part == null || part.Length == 0) continue;
				Buffer.BlockCopy(part, 0, compressed, pos, part.Length);
				pos += part.Length;
			}

			byte[] raw = GZipDecompress(compressed);
			string actualHash = ComputeSha256Short(raw);
			if (!string.Equals(actualHash, _activeClientSaveOffer.Sha256Short, StringComparison.OrdinalIgnoreCase))
			{
				string err = $"Checksum mismatch (expected {_activeClientSaveOffer.Sha256Short}, got {actualHash})";
				OnSaveTransferFailed?.Invoke(transferId, err);
				ReportSaveInstallResult(transferId, false, err);
				return;
			}

			SaveOfferInfo doneOffer = _activeClientSaveOffer;
			_clientSaveChunks = null;
			OnSaveTransferReadyToWrite?.Invoke(doneOffer, raw);
		}
		catch (Exception ex)
		{
			OnSaveTransferFailed?.Invoke(transferId, $"Decompression failed: {ex.Message}");
			ReportSaveInstallResult(transferId, false, ex.Message);
		}
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcSaveChunkAck(string transferId, int nextChunkIndex)
	{
		if (!IsHosting || _activeHostSaveOffer == null || _activeHostSaveOffer.TransferId != transferId) return;
		long senderId = Multiplayer.GetRemoteSenderId();
		if (nextChunkIndex < 0 || nextChunkIndex >= _hostSaveChunks.Count) return;

		if (_hostSaveStatuses.TryGetValue(senderId, out PeerTransferStatus st))
		{
			st.State = "Transferring";
			st.Percent = (int)Math.Round(100.0 * nextChunkIndex / _hostSaveChunks.Count);
			NotifyHostSaveStatuses();
		}

		RpcId(senderId, MethodName.RpcSaveChunk, transferId, nextChunkIndex, _hostSaveChunks[nextChunkIndex]);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RpcSaveInstallResult(string transferId, bool ok, string detail)
	{
		if (!IsHosting || _activeHostSaveOffer == null || _activeHostSaveOffer.TransferId != transferId) return;
		long senderId = Multiplayer.GetRemoteSenderId();
		if (!_hostSaveStatuses.TryGetValue(senderId, out PeerTransferStatus st)) return;

		st.State = ok ? "Installed" : "Failed";
		st.Percent = ok ? 100 : 0;
		st.Detail = detail ?? "";
		NotifyHostSaveStatuses();

		if (ok)
		{
			OnLogMessage?.Invoke($"[color=#55ee88]✓ {st.DisplayName} installed PersistentFleet.save.[/color]");
			WarRoomUX.PlayConfirmFeedback();
		}
		else
		{
			OnLogMessage?.Invoke($"[color=#ff6666]✗ {st.DisplayName} failed to install PersistentFleet.save: {st.Detail}[/color]");
			WarRoomUX.PlayAlertFeedback();
		}
	}

	private static byte[] GZipCompress(byte[] raw)
	{
		using MemoryStream ms = new MemoryStream();
		using (GZipStream gz = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true))
		{
			gz.Write(raw, 0, raw.Length);
		}
		return ms.ToArray();
	}

	private static byte[] GZipDecompress(byte[] compressed)
	{
		using MemoryStream input = new MemoryStream(compressed);
		using GZipStream gz = new GZipStream(input, CompressionMode.Decompress);
		using MemoryStream output = new MemoryStream();
		gz.CopyTo(output);
		return output.ToArray();
	}

	private static string ComputeSha256Short(byte[] data)
	{
		using SHA256 sha = SHA256.Create();
		byte[] hash = sha.ComputeHash(data);
		return Convert.ToHexString(hash).Substring(0, 12);
	}
}
