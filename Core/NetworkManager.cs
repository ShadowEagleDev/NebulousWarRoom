using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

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

	// Provided by DashboardUI so the Host can read/authenticate against the live ledger
	public Func<CampaignLedger> LedgerProvider;

	// Events consumed by UI
	public Action OnSessionChanged;
	public Action OnPeersChanged;
	public Action<string> OnLedgerReceived;
	public Action<string> OnLogMessage;
	public Action<PlayerAccount, string> OnAuthSucceeded;
	public Action<string> OnAuthFailed;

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
		LocalAccount = null;
		Mode = SessionMode.None;
		OnPeersChanged?.Invoke();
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

	// --- LIVE LEDGER BROADCAST ---

	public void BroadcastLedger(CampaignLedger ledger)
	{
		if (!IsHosting || ledger == null || ConnectedPlayers.Count == 0) return;

		string json = JsonSerializer.Serialize(ledger);
		foreach (long peerId in ConnectedPlayers.Keys.ToList())
		{
			RpcId(peerId, MethodName.RpcReceiveLedger, json);
		}
	}

	// --- MULTIPLAYER SIGNALS ---

	private void OnPeerConnected(long id)
	{
		if (IsHosting)
		{
			OnLogMessage?.Invoke($"[color=#88aacc]Incoming connection (Peer #{id}) — awaiting credentials...[/color]");
		}
	}

	private void OnPeerDisconnected(long id)
	{
		if (IsHosting && ConnectedPlayers.TryGetValue(id, out PlayerAccount acc))
		{
			ConnectedPlayers.Remove(id);
			OnLogMessage?.Invoke($"[color=#ffaa44]{acc.RankTitle} {acc.Callsign} disconnected.[/color]");
			OnPeersChanged?.Invoke();
		}
	}

	private void OnConnectedToServer()
	{
		// Connected at transport layer — now submit Commander credentials to GM Host (Peer 1)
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

	// --- RPCs ---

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
			RpcId(senderId, MethodName.RpcLoginRejected, "Invalid Callsign or Access Code.");
			return;
		}

		// Prevent duplicate simultaneous logins for the same account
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
		OnLogMessage?.Invoke($"[color=#55ee88]{account.RankTitle} {account.Callsign} connected (Peer #{senderId}).[/color]");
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
}
