using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

[DisallowMultipleComponent]
[RequireComponent(typeof(UIDocument), typeof(Game))]
public class Network : MonoBehaviourPunCallbacks
{
    private const byte RoomCapacity = 2;

    [SerializeField] private global::Player localPlayer;
    [SerializeField] private ThirdPersonCamera localCamera;
    [SerializeField] private Transform spawnPointA;
    [SerializeField] private Transform spawnPointB;

    private const string RoomPlayerPrefabName = "NetworkPlayer";
    private global::Player roomPlayer;
    private Transform roomSpawnPoint;

    private global::Player ControlledPlayer => roomPlayer != null ? roomPlayer : localPlayer;

    public bool TryGetLocalInteractionPlayer(out global::Player player)
    {
        player = roomPlayer;

        if (!isActiveAndEnabled ||
            panelOpen ||
            game == null ||
            !game.IsLocalRoundPlaying ||
            player == null ||
            !player.isActiveAndEnabled ||
            !player.TryGetComponent<PunPlayerAvatar>(out var avatar) ||
            !avatar.IsLocallyOwned)
        {
            player = null;
            return false;
        }

        return true;
    }

    private Game game;
    private Label lobbyStatus;
    private Button startRoundButton;
    private Button hidePanelButton;
    private Label controlsHelp;

    private bool wasLocalRoundPlaying;
    private bool rejectedStartedRoom;

    private VisualElement panel;
    private TextField roomName;
    private Button connectButton;
    private Button createButton;
    private Button joinButton;
    private Button leaveButton;
    private Button disconnectButton;
    private Label connectionStatus;
    private Label status;

    private bool panelOpen;
    private bool resumePlayer;
    private bool resumeCamera;
    private bool roomRequestPending;
    private bool disconnectRequested;

    private static bool CanConnect =>
        !PhotonNetwork.IsConnected &&
        (PhotonNetwork.NetworkClientState == ClientState.PeerCreated ||
         PhotonNetwork.NetworkClientState == ClientState.Disconnected);

    private static bool CanDisconnect =>
        PhotonNetwork.IsConnected &&
        PhotonNetwork.NetworkClientState != ClientState.Disconnecting;

    private bool CanUseMatchmaking =>
        !roomRequestPending &&
        !PhotonNetwork.OfflineMode &&
        PhotonNetwork.IsConnectedAndReady &&
        PhotonNetwork.NetworkClientState == ClientState.ConnectedToMasterServer;

    internal bool CanLeaveRoom =>
        !roomRequestPending &&
        PhotonNetwork.InRoom &&
        PhotonNetwork.IsConnectedAndReady;

    public override void OnEnable()
    {
        base.OnEnable();
        UIDocument document = GetComponent<UIDocument>();
        game = GetComponent<Game>();

        if (game == null ||
            !game.enabled ||
            localPlayer == null ||
            localCamera == null ||
            document.panelSettings == null ||
            document.rootVisualElement == null)
        {
            Debug.LogError(
                "PhotonSession의 Game, Local Player, Local Camera 및 Panel Settings를 확인하세요.",
                this);
            enabled = false;
            return;
        }

        CreatePanel(document.rootVisualElement);
        controlsHelp = new Label("WASD  Move\nLeft Shift  Sprint\nHold E  Interact\nEsc or F2  Resume")
        {
            pickingMode = PickingMode.Ignore
        };
        controlsHelp.style.whiteSpace = WhiteSpace.Normal;
        controlsHelp.style.marginTop = 8;
        controlsHelp.style.display = DisplayStyle.None;
        hidePanelButton.parent.Add(controlsHelp);
        SetPanelOpen(true);
    }

    public override void OnDisable()
    {
        base.OnDisable();

        if (panel == null)
        {
            return;
        }

        if (CanDisconnect)
        {
            PhotonNetwork.Disconnect();
        }

        roomRequestPending = false;
        disconnectRequested = false;
        RestoreScenePlayer();
        SetPanelOpen(false);
        panel.RemoveFromHierarchy();
        panel = null;
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (Application.isFocused && keyboard != null &&
            (keyboard.f2Key.wasPressedThisFrame ||
             (game.IsLocalRoundPlaying && keyboard.escapeKey.wasPressedThisFrame)))
        {
            SetPanelOpen(!panelOpen);
        }

        RefreshRoundFlow();

        bool showingResults = game.Outcome != Game.RoundOutcome.None &&
                              TryGetComponent<UI>(out var roundUi) &&
                              roundUi.ShowsRoundResults;
        panel.style.display = panelOpen && !showingResults
            ? DisplayStyle.Flex
            : DisplayStyle.None;

        if (panelOpen)
        {
            connectButton.SetEnabled(CanConnect);
            createButton.SetEnabled(CanUseMatchmaking);
            joinButton.SetEnabled(CanUseMatchmaking);
            roomName.SetEnabled(CanUseMatchmaking);
            leaveButton.SetEnabled(CanLeaveRoom);
            disconnectButton.SetEnabled(CanDisconnect);
        }
    }

    private void RefreshRoundFlow()
    {
        bool inRoom = PhotonNetwork.InRoom;
        bool started = game.HasStarted;
        bool localPlaying = game.IsLocalRoundPlaying;

        if (started && !game.IsLocalRoundParticipant)
        {
            RejectStartedRoom();
        }
        else if (localPlaying && !wasLocalRoundPlaying)
        {
            SetPanelOpen(false);
        }
        else if (started && !localPlaying)
        {
            SetPanelOpen(true);
        }

        wasLocalRoundPlaying = localPlaying;
        if (!panelOpen)
        {
            return;
        }

        controlsHelp.style.display = localPlaying ? DisplayStyle.Flex : DisplayStyle.None;
        bool showStart = inRoom && !started && PhotonNetwork.IsMasterClient;
        startRoundButton.style.display = showStart ? DisplayStyle.Flex : DisplayStyle.None;
        startRoundButton.SetEnabled(showStart && game.CanStartRound);
        hidePanelButton.SetEnabled(!inRoom || localPlaying);
        lobbyStatus.style.display = inRoom ? DisplayStyle.Flex : DisplayStyle.None;

        if (!inRoom)
        {
            return;
        }

        if (game.Outcome != Game.RoundOutcome.None)
        {
            lobbyStatus.text = "Round finished.";
        }
        else if (started)
        {
            lobbyStatus.text = localPlaying ? "Round in progress." : "Confirming round result.";
        }
        else if (game.StartPending)
        {
            lobbyStatus.text = "Waiting for Photon to confirm the round start.";
        }
        else if (!string.IsNullOrEmpty(game.StartError))
        {
            lobbyStatus.text = game.StartError;
        }
        else
        {
            string instruction = PhotonNetwork.IsMasterClient
                ? "Start when everyone is ready."
                : "Waiting for the Master Client to start.";
            lobbyStatus.text = $"Ready {game.ReadyPlayerCount}/{Game.MinimumPlayers}. {instruction}";
        }
    }

    private void RejectStartedRoom()
    {
        if (rejectedStartedRoom)
        {
            return;
        }

        rejectedStartedRoom = true;
        SetPanelOpen(true);
        roomRequestPending = PhotonNetwork.LeaveRoom(false);
        status.text = roomRequestPending
            ? "Round already started. Returning to matchmaking."
            : "Round already started. Select Leave Room.";
    }

    private void CreatePanel(VisualElement root)
    {
        panel = new VisualElement();
        panel.style.position = Position.Absolute;
        panel.style.left = 16;
        panel.style.top = 16;
        panel.style.width = 360;
        panel.style.paddingTop = 12;
        panel.style.paddingBottom = 12;
        panel.style.paddingLeft = 12;
        panel.style.paddingRight = 12;
        panel.style.backgroundColor = new Color(0.08f, 0.10f, 0.13f, 0.94f);
        panel.style.color = Color.white;

        roomName = new TextField("Room name");
        connectButton = new Button(ConnectToCloud) { text = "Connect to Photon Cloud" };
        createButton = new Button(() => RequestRoom(true)) { text = "Create Room" };
        joinButton = new Button(() => RequestRoom(false)) { text = "Join Room" };
        leaveButton = new Button(LeaveCurrentRoom) { text = "Leave Room" };
        disconnectButton = new Button(DisconnectFromCloud) { text = "Cancel / Disconnect" };

        connectionStatus = new Label("Photon Cloud disconnected.");
        connectionStatus.style.whiteSpace = WhiteSpace.Normal;
        status = new Label { enableRichText = false };
        status.style.whiteSpace = WhiteSpace.Normal;

        panel.Add(new Label("Photon Cloud"));
        panel.Add(connectionStatus);
        panel.Add(connectButton);
        panel.Add(roomName);
        panel.Add(createButton);
        panel.Add(joinButton);
        panel.Add(new Button(() => Application.Quit()) { text = "Quit Game" });
        panel.Add(leaveButton);
        panel.Add(disconnectButton);
        panel.Add(status);

        lobbyStatus = new Label();
        lobbyStatus.style.whiteSpace = WhiteSpace.Normal;
        startRoundButton = new Button(game.RequestStartRound) { text = "Start Round" };
        hidePanelButton = new Button(() => SetPanelOpen(false)) { text = "Hide panel (F2)" };

        panel.Add(lobbyStatus);
        panel.Add(startRoundButton);
        panel.Add(hidePanelButton);
        root.Add(panel);
    }

    private void SetPanelOpen(bool open)
    {
        if (!open && isActiveAndEnabled && PhotonNetwork.InRoom && !game.IsLocalRoundPlaying)
        {
            return;
        }
        if (panelOpen == open)
        {
            return;
        }

        panelOpen = open;
        panel.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
        global::Player player = ControlledPlayer;

        if (open)
        {
            resumePlayer = player != null && player.enabled;
            resumeCamera = localCamera != null && localCamera.enabled;

            if (resumePlayer)
            {
                player.enabled = false;
            }

            if (resumeCamera)
            {
                localCamera.enabled = false;
            }

            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            return;
        }

        if (resumePlayer && player != null)
        {
            player.enabled = true;
        }

        if (resumeCamera && localCamera != null)
        {
            localCamera.enabled = true;
        }
    }

    private bool TrySpawnRoomPlayer()
    {
        if (roomPlayer != null)
        {
            return true;
        }

        if (spawnPointA == null || spawnPointB == null)
        {
            status.text = "Assign Spawn Point A and Spawn Point B in the scene.";
            return false;
        }

        GameObject prefab = Resources.Load<GameObject>(RoomPlayerPrefabName);
        if (prefab == null ||
            !prefab.TryGetComponent<PhotonView>(out _) ||
            !prefab.TryGetComponent<PunPlayerAvatar>(out _))
        {
            status.text = "Set up the NetworkPlayer prefab in a Resources folder.";
            return false;
        }

        Transform spawnPoint = ChooseSpawnPoint();
        GameObject instance = PhotonNetwork.Instantiate(
            RoomPlayerPrefabName,
            spawnPoint.position,
            spawnPoint.rotation);

        if (instance == null ||
            !instance.TryGetComponent<PunPlayerAvatar>(out var avatar) ||
            !avatar.IsLocallyOwned ||
            !instance.TryGetComponent<global::Player>(out var movement))
        {
            if (instance != null &&
                instance.TryGetComponent<PhotonView>(out var view) &&
                view.IsMine)
            {
                PhotonNetwork.Destroy(instance);
            }

            status.text = "Could not spawn the local network player.";
            return false;
        }

        roomPlayer = movement;
        roomSpawnPoint = spawnPoint;
        localPlayer.gameObject.SetActive(false);
        BindLocalPlayer(roomPlayer);
        return true;
    }

    private Transform ChooseSpawnPoint()
    {
        PunPlayerAvatar existingAvatar = FindAnyObjectByType<PunPlayerAvatar>();
        if (existingAvatar != null)
        {
            Vector3 position = existingAvatar.transform.position;
            float distanceA = (position - spawnPointA.position).sqrMagnitude;
            float distanceB = (position - spawnPointB.position).sqrMagnitude;
            return distanceA >= distanceB ? spawnPointA : spawnPointB;
        }

        return PhotonNetwork.LocalPlayer.ActorNumber % 2 == 1 ? spawnPointA : spawnPointB;
    }

    private void RestoreScenePlayer()
    {
        if (roomPlayer != null)
        {
            roomPlayer.gameObject.SetActive(false);
        }

        roomPlayer = null;
        roomSpawnPoint = null;
        if (localPlayer == null || localCamera == null || localPlayer.gameObject.activeSelf)
        {
            return;
        }

        localPlayer.gameObject.SetActive(true);
        BindLocalPlayer(localPlayer);
    }

    private void BindLocalPlayer(global::Player player)
    {
        player.SetMovementCamera(localCamera);
        localCamera.SetTarget(player.transform);
        player.enabled = !panelOpen;
        localCamera.enabled = !panelOpen;

        if (panelOpen)
        {
            resumePlayer = true;
            resumeCamera = true;
        }
    }

    private void ConnectToCloud()
    {
        if (!CanConnect)
        {
            return;
        }

        status.text = string.Empty;
        ServerSettings settings = PhotonNetwork.PhotonServerSettings;

        if (settings == null ||
            settings.AppSettings == null ||
            string.IsNullOrWhiteSpace(settings.AppSettings.AppIdRealtime))
        {
            status.text = "Set the PUN AppId in PhotonServerSettings.";
            return;
        }

        disconnectRequested = false;
        connectionStatus.text = "Connecting to Photon Cloud.";

        if (!PhotonNetwork.ConnectUsingSettings())
        {
            connectionStatus.text = "Could not start the Photon connection.";
            status.text = "Check PhotonServerSettings and try again.";
        }
    }

    private void RequestRoom(bool create)
    {
        if (!CanUseMatchmaking)
        {
            return;
        }

        string name = roomName.value.Trim();
        if (string.IsNullOrEmpty(name))
        {
            status.text = "Enter a room name.";
            return;
        }

        string action = create ? "Create room" : "Join room";
        roomRequestPending = create
            ? PhotonNetwork.CreateRoom(name, new RoomOptions
            {
                MaxPlayers = RoomCapacity,
                IsOpen = true,
                IsVisible = false,
                CustomRoomProperties = Game.CreateLobbyProperties()
            })
            : PhotonNetwork.JoinRoom(name);

        status.text = roomRequestPending
            ? $"{action} request sent for '{name}'."
            : $"{action} request could not be sent.";
    }

    internal void LeaveCurrentRoom()
    {
        if (!CanLeaveRoom)
        {
            return;
        }

        roomRequestPending = PhotonNetwork.LeaveRoom(false);
        status.text = roomRequestPending
            ? "Leaving the room."
            : "Could not send the leave request.";
    }

    private void DisconnectFromCloud()
    {
        if (!CanDisconnect)
        {
            return;
        }

        disconnectRequested = true;
        connectionStatus.text = "Disconnecting from Photon Cloud.";
        status.text = string.Empty;
        PhotonNetwork.Disconnect();
    }

    public override void OnConnectedToMaster()
    {
        connectionStatus.text = $"Photon Cloud ready ({PhotonNetwork.CloudRegion}).";
    }

    public override void OnJoinedRoom()
    {
        roomRequestPending = false;
        rejectedStartedRoom = false;
        wasLocalRoundPlaying = false;
        connectionStatus.text = $"In a Photon room ({PhotonNetwork.CloudRegion}).";
        SetPanelOpen(true);

        if (game.HasStarted && !game.IsLocalRoundParticipant)
        {
            RejectStartedRoom();
            return;
        }

        if (TrySpawnRoomPlayer())
        {
            UpdateRoomStatus();
            if (!game.HasStarted && !game.MarkLocalAvatarReady())
            {
                status.text = "Could not mark the avatar ready. Leave and join again.";
            }
        }
    }

    public override void OnRoomPropertiesUpdate(Hashtable changedProperties)
    {
        if (!Game.IsResetLobby(changedProperties) || roomPlayer == null || roomSpawnPoint == null ||
            !roomPlayer.TryGetComponent<PunPlayerAvatar>(out var avatar) || !avatar.IsLocallyOwned)
        {
            return;
        }

        SetPanelOpen(true);
        CharacterController controller = roomPlayer.GetComponent<CharacterController>();
        bool wasEnabled = controller.enabled;
        controller.enabled = false;
        roomPlayer.transform.SetPositionAndRotation(roomSpawnPoint.position, roomSpawnPoint.rotation);
        controller.enabled = wasEnabled;
        if (!game.MarkLocalAvatarReady())
        {
            status.text = "Could not mark the avatar ready. Leave and join again.";
        }
    }

    public override void OnCreateRoomFailed(short returnCode, string message)
    {
        roomRequestPending = false;
        status.text = $"Could not create room ({returnCode}). {message}";
    }

    public override void OnJoinRoomFailed(short returnCode, string message)
    {
        roomRequestPending = false;
        status.text = $"Could not join room ({returnCode}). {message}";
    }

    public override void OnLeftRoom()
    {
        RestoreScenePlayer();
        roomRequestPending = false;
        connectionStatus.text = "Returning to Photon matchmaking.";
            status.text = rejectedStartedRoom
            ? "Round already started. Returned to matchmaking."
            : "Left the room.";
        rejectedStartedRoom = false;
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        RestoreScenePlayer();
        roomRequestPending = false;
        connectionStatus.text = "Photon Cloud disconnected.";
        status.text = disconnectRequested
            ? "Disconnected."
            : $"Connection ended ({cause}). Check the internet and Photon settings.";
        disconnectRequested = false;
    }

    public override void OnPlayerEnteredRoom(Photon.Realtime.Player newPlayer)
    {
        UpdateRoomStatus();
    }

    public override void OnPlayerLeftRoom(Photon.Realtime.Player otherPlayer)
    {
        UpdateRoomStatus();
    }

    private void UpdateRoomStatus()
    {
        Room room = PhotonNetwork.CurrentRoom;
        if (!roomRequestPending && room != null && roomPlayer != null)
        {
            status.text = $"Room '{room.Name}' ({room.PlayerCount}/{room.MaxPlayers}).";
        }
    }
}   
