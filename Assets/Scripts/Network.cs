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
    private const double ReconnectRetrySeconds = 3d;

    [SerializeField] private global::Player localPlayer;
    [SerializeField] private ThirdPersonCamera localCamera;
    [SerializeField] private Transform spawnPointA;
    [SerializeField] private Transform spawnPointB;

    private const string RoomPlayerPrefabName = "NetworkPlayer";
    private global::Player roomPlayer;
    private Transform roomSpawnPoint;
    private bool resumeRoundOnDisconnect;
    private string reconnectRoomName;
    private double reconnectUntil;
    private double nextReconnectAt;
    private double rejoinAvatarAt;
    private Transform recoverySpawnPoint;
    private Vector3 recoveryPosition;
    private Quaternion recoveryRotation;
    private bool hasRecoveryPose;

    private bool IsReconnecting => reconnectUntil > 0d;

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

    private enum MenuPage
    {
        Title,
        Matchmaking,
        CreateRoom,
        JoinRoom
    }

    private MenuPage menuPage;
    private VisualElement titleView;
    private VisualElement matchmakingView;
    private VisualElement roomView;
    private Label menuHeading;
    private Label roomDetails;
    private Button menuBackButton;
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
        !IsReconnecting &&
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
        UpdateReconnect();
        FinishRejoinAvatar();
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
            connectButton.SetEnabled(CanConnect && !IsReconnecting);
            createButton.SetEnabled(CanUseMatchmaking);
            joinButton.SetEnabled(CanUseMatchmaking);
            roomName.SetEnabled(CanUseMatchmaking);
            leaveButton.SetEnabled(CanLeaveRoom);
            disconnectButton.SetEnabled(CanDisconnect || IsReconnecting);
        }
    }

    private void RefreshRoundFlow()
    {
        bool inRoom = PhotonNetwork.InRoom;
        bool started = game.HasStarted;
        bool localPlaying = game.IsLocalRoundPlaying;
        if (inRoom)
        {
            resumeRoundOnDisconnect = started && game.IsLocalRoundParticipant && game.Outcome == Game.RoundOutcome.None;
            if (resumeRoundOnDisconnect)
            {
                reconnectRoomName = PhotonNetwork.CurrentRoom.Name;
                CaptureRecoveryPose();
            }
        }

        if (started && !game.IsLocalRoundParticipant)
        {
            RejectStartedRoom();
        }
        else if (localPlaying && !wasLocalRoundPlaying && rejoinAvatarAt == 0d)
        {
            SetPanelOpen(false);
        }
        else if (started && !localPlaying)
        {
            SetPanelOpen(true);
        }

        wasLocalRoundPlaying = localPlaying && rejoinAvatarAt == 0d;
        if (!panelOpen)
        {
            return;
        }

        RefreshLobbyView(inRoom, localPlaying);
        controlsHelp.style.display = localPlaying ? DisplayStyle.Flex : DisplayStyle.None;
        bool showStart = inRoom && !started && PhotonNetwork.IsMasterClient;
        startRoundButton.style.display = showStart ? DisplayStyle.Flex : DisplayStyle.None;
        startRoundButton.SetEnabled(showStart && game.CanStartRound);
        hidePanelButton.SetEnabled((!inRoom && !IsReconnecting) || localPlaying);
        lobbyStatus.style.display = inRoom ? DisplayStyle.Flex : DisplayStyle.None;

        if (!inRoom)
        {
            return;
        }

        if (game.IsWaitingForReconnect)
        {
            lobbyStatus.text = $"Waiting for your teammate to reconnect ({game.ReconnectSecondsRemaining}s). Round paused.";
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
        menuPage = MenuPage.Title;

        panel = new VisualElement();
        panel.style.position = Position.Absolute;
        panel.style.left = 0;
        panel.style.right = 0;
        panel.style.top = 0;
        panel.style.bottom = 0;
        panel.style.paddingLeft = 20;
        panel.style.paddingRight = 20;
        panel.style.justifyContent = Justify.Center;
        panel.style.alignItems = Align.Center;
        panel.style.backgroundColor = new Color(0.02f, 0.04f, 0.06f, 0.62f);

        var card = new VisualElement();
        card.style.width = Length.Percent(100);
        card.style.maxWidth = 420;
        card.style.paddingTop = 20;
        card.style.paddingBottom = 20;
        card.style.paddingLeft = 20;
        card.style.paddingRight = 20;
        card.style.backgroundColor = new Color(0.07f, 0.12f, 0.15f, 0.97f);
        card.style.color = Color.white;
        panel.Add(card);

        menuHeading = new Label();
        menuHeading.style.fontSize = 30;
        menuHeading.style.unityFontStyleAndWeight = FontStyle.Bold;
        menuHeading.style.marginBottom = 14;
        card.Add(menuHeading);

        titleView = new VisualElement();
        titleView.Add(CreateMenuButton("Start Game", () => OpenMatchmaking(MenuPage.Matchmaking)));
        titleView.Add(CreateMenuButton("Create Room", () => OpenMatchmaking(MenuPage.CreateRoom)));
        titleView.Add(CreateMenuButton("Join Room", () => OpenMatchmaking(MenuPage.JoinRoom)));
        titleView.Add(CreateMenuButton("Quit Game", () => Application.Quit()));
        card.Add(titleView);

        matchmakingView = new VisualElement();
        roomName = new TextField("Room name");
        roomName.style.marginBottom = 8;
        connectButton = CreateMenuButton("Connect to Photon Cloud", ConnectToCloud);
        createButton = CreateMenuButton("Create Room", () => RequestRoom(true));
        joinButton = CreateMenuButton("Join Room", () => RequestRoom(false));
        menuBackButton = CreateMenuButton("Back", () =>
        {
            menuPage = MenuPage.Title;
            status.text = string.Empty;
        });

        matchmakingView.Add(connectButton);
        matchmakingView.Add(roomName);
        matchmakingView.Add(createButton);
        matchmakingView.Add(joinButton);
        matchmakingView.Add(menuBackButton);
        card.Add(matchmakingView);

        roomView = new VisualElement();
        roomDetails = new Label { enableRichText = false };
        roomDetails.style.whiteSpace = WhiteSpace.Normal;
        roomDetails.style.marginBottom = 8;
        lobbyStatus = new Label();
        lobbyStatus.style.whiteSpace = WhiteSpace.Normal;
        startRoundButton = CreateMenuButton("Start Round", game.RequestStartRound);
        hidePanelButton = CreateMenuButton("Resume (Esc / F2)", () => SetPanelOpen(false));
        leaveButton = CreateMenuButton("Leave Room", LeaveCurrentRoom);
        roomView.Add(roomDetails);
        roomView.Add(lobbyStatus);
        roomView.Add(startRoundButton);
        roomView.Add(hidePanelButton);
        roomView.Add(leaveButton);
        card.Add(roomView);

        connectionStatus = new Label("Photon Cloud disconnected.");
        connectionStatus.style.whiteSpace = WhiteSpace.Normal;
        status = new Label { enableRichText = false };
        status.style.whiteSpace = WhiteSpace.Normal;
        disconnectButton = CreateMenuButton("Cancel / Disconnect", DisconnectFromCloud);
        card.Add(connectionStatus);
        card.Add(status);
        card.Add(disconnectButton);

        root.Add(panel);
        RefreshLobbyView(PhotonNetwork.InRoom, game.IsLocalRoundPlaying);
    }

    private static Button CreateMenuButton(string text, System.Action clicked)
    {
        var button = new Button(clicked) { text = text };
        button.style.minHeight = 36;
        button.style.marginBottom = 6;
        return button;
    }

    private void OpenMatchmaking(MenuPage page)
    {
        menuPage = page;
        if (CanConnect)
        {
            ConnectToCloud();
        }
    }

    private void RefreshLobbyView(bool inRoom, bool localPlaying)
    {
        bool showTitle = !inRoom && menuPage == MenuPage.Title;
        titleView.style.display = showTitle ? DisplayStyle.Flex : DisplayStyle.None;
        matchmakingView.style.display = !showTitle && !inRoom ? DisplayStyle.Flex : DisplayStyle.None;
        roomView.style.display = inRoom ? DisplayStyle.Flex : DisplayStyle.None;

        menuHeading.text = inRoom ? "Room Lobby" : menuPage switch
        {
            MenuPage.CreateRoom => "Create Room",
            MenuPage.JoinRoom => "Join Room",
            MenuPage.Matchmaking => "Find a Room",
            _ => "Treasure Island"
        };

        connectButton.style.display = CanConnect ? DisplayStyle.Flex : DisplayStyle.None;
        createButton.style.display = menuPage == MenuPage.JoinRoom ? DisplayStyle.None : DisplayStyle.Flex;
        joinButton.style.display = menuPage == MenuPage.CreateRoom ? DisplayStyle.None : DisplayStyle.Flex;
        menuBackButton.SetEnabled(!roomRequestPending);
        connectionStatus.style.display = showTitle ? DisplayStyle.None : DisplayStyle.Flex;
        status.style.display = !showTitle && !string.IsNullOrEmpty(status.text)
            ? DisplayStyle.Flex
            : DisplayStyle.None;
        disconnectButton.style.display = !showTitle && CanDisconnect ? DisplayStyle.Flex : DisplayStyle.None;
        hidePanelButton.style.display = localPlaying ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private void SetPanelOpen(bool open)
    {
        if (!open && (IsReconnecting || rejoinAvatarAt > 0d
            || isActiveAndEnabled && PhotonNetwork.InRoom && !game.IsLocalRoundPlaying))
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

        Transform spawnPoint = recoverySpawnPoint != null ? recoverySpawnPoint : ChooseSpawnPoint();
        GameObject instance = PhotonNetwork.Instantiate(
            RoomPlayerPrefabName,
            hasRecoveryPose ? recoveryPosition : spawnPoint.position,
            hasRecoveryPose ? recoveryRotation : spawnPoint.rotation);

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

        BindRoomPlayer(movement, spawnPoint);
        return true;
    }

    private void BindRoomPlayer(global::Player movement, Transform spawnPoint)
    {
        roomPlayer = movement;
        roomSpawnPoint = spawnPoint;
        localPlayer.gameObject.SetActive(false);
        BindLocalPlayer(roomPlayer);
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
        if (!CanConnect || IsReconnecting)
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
                PlayerTtl = Game.ReconnectGraceSeconds * 1000,
                EmptyRoomTtl = Game.ReconnectGraceSeconds * 1000,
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
        if (IsReconnecting)
        {
            CancelReconnect();
            status.text = "Reconnect cancelled.";
        }

        if (!CanDisconnect)
        {
            return;
        }

        disconnectRequested = true;
        if (PhotonNetwork.InRoom)
        {
            roomRequestPending = PhotonNetwork.LeaveRoom(false);
            disconnectRequested = roomRequestPending;
            status.text = roomRequestPending ? "Leaving the room before disconnecting."
                                             : "Could not leave the room.";
            return;
        }

        connectionStatus.text = "Disconnecting from Photon Cloud.";
        status.text = string.Empty;
        PhotonNetwork.Disconnect();
    }

    public override void OnConnectedToMaster()
    {
        if (disconnectRequested)
        {
            PhotonNetwork.Disconnect();
            return;
        }

        if (!IsReconnecting)
            CancelReconnect();
        connectionStatus.text = $"Photon Cloud ready ({PhotonNetwork.CloudRegion}).";
    }

    public override void OnJoinedRoom()
    {
        bool rejoined = PhotonNetwork.LocalPlayer?.HasRejoined == true;
        reconnectUntil = 0d;
        roomRequestPending = false;
        rejectedStartedRoom = false;
        wasLocalRoundPlaying = false;
        connectionStatus.text = $"In a Photon room ({PhotonNetwork.CloudRegion}).";
        SetPanelOpen(true);

        if (game.HasStarted && !game.IsLocalRoundParticipant)
        {
            CancelReconnect();
            RejectStartedRoom();
            return;
        }

        status.text = string.Empty;
        UpdateRoomStatus();
        if (rejoined)
        {
            rejoinAvatarAt = Time.unscaledTimeAsDouble + 1d;
            status.text = "Rejoined the room. Restoring your explorer.";
            return;
        }

        CancelReconnect();
        if (TrySpawnRoomPlayer() && !game.HasStarted && !game.MarkLocalAvatarReady())
        {
            status.text = "Could not mark the avatar ready. Leave and join again.";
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
        bool rejoinFailed = IsReconnecting;
        roomRequestPending = false;
        if (rejoinFailed && returnCode == Photon.Realtime.ErrorCode.JoinFailedFoundActiveJoiner)
        {
            nextReconnectAt = Time.unscaledTimeAsDouble + ReconnectRetrySeconds;
            return;
        }

        if (rejoinFailed)
            CancelReconnect();
        status.text = rejoinFailed ? $"Could not rejoin the round ({returnCode}). {message}"
            : $"Could not join room ({returnCode}). {message}";
    }

    public override void OnLeftRoom()
    {
        // PUN invokes OnLeftRoom before OnDisconnected when the game-server connection drops.
        if (!resumeRoundOnDisconnect || roomRequestPending || disconnectRequested || rejectedStartedRoom)
            CancelReconnect();

        RestoreScenePlayer();
        SetPanelOpen(true);
        roomRequestPending = false;
        connectionStatus.text = "Returning to Photon matchmaking.";
            status.text = rejectedStartedRoom
            ? "Round already started. Returned to matchmaking."
            : "Left the room.";
        rejectedStartedRoom = false;
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        bool retry = !disconnectRequested && IsRetryableDisconnect(cause)
            && (resumeRoundOnDisconnect || IsReconnecting);
        if (retry && !IsReconnecting)
        {
            double now = Time.unscaledTimeAsDouble;
            reconnectUntil = now + Game.ReconnectGraceSeconds;
            nextReconnectAt = now;
            CaptureRecoveryPose();
        }

        rejoinAvatarAt = 0d;
        RestoreScenePlayer();
        SetPanelOpen(true);
        roomRequestPending = false;
        connectionStatus.text = "Photon Cloud disconnected.";
        if (retry)
        {
            status.text = "Connection lost. Trying to rejoin the same round.";
            return;
        }

        CancelReconnect();
        status.text = disconnectRequested
            ? "Disconnected."
            : $"Connection ended ({cause}). Check the internet and Photon settings.";
        disconnectRequested = false;
    }

    private static bool IsRetryableDisconnect(DisconnectCause cause) => cause is
        DisconnectCause.ClientTimeout or DisconnectCause.ServerTimeout or DisconnectCause.Exception
        or DisconnectCause.SendException or DisconnectCause.ReceiveException
        or DisconnectCause.ExceptionOnConnect or DisconnectCause.DnsExceptionOnConnect;

    private void CaptureRecoveryPose()
    {
        if (roomPlayer == null)
            return;

        recoverySpawnPoint = roomSpawnPoint;
        roomPlayer.transform.GetPositionAndRotation(out recoveryPosition, out recoveryRotation);
        hasRecoveryPose = true;
    }

    private void UpdateReconnect()
    {
        if (!IsReconnecting)
            return;

        double now = Time.unscaledTimeAsDouble;
        if (now >= reconnectUntil)
        {
            CancelReconnect();
            if (!PhotonNetwork.InRoom && CanDisconnect)
            {
                disconnectRequested = true;
                PhotonNetwork.Disconnect();
            }

            status.text = "Reconnect time expired. Connect to Photon Cloud to join a new lobby.";
            return;
        }

        status.text = $"Reconnecting to the same round ({Mathf.CeilToInt((float)(reconnectUntil - now))}s).";
        if (now < nextReconnectAt)
            return;

        if (CanConnect)
        {
            nextReconnectAt = now + ReconnectRetrySeconds;
            PhotonNetwork.ReconnectAndRejoin();
            return;
        }

        if (PhotonNetwork.NetworkClientState == ClientState.ConnectedToMasterServer &&
            PhotonNetwork.IsConnectedAndReady && !string.IsNullOrEmpty(reconnectRoomName))
        {
            nextReconnectAt = now + ReconnectRetrySeconds;
            PhotonNetwork.RejoinRoom(reconnectRoomName);
        }
    }

    private void FinishRejoinAvatar()
    {
        if (rejoinAvatarAt == 0d || !PhotonNetwork.InRoom || !PhotonNetwork.IsConnectedAndReady)
            return;

        foreach (var avatar in FindObjectsByType<PunPlayerAvatar>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!avatar.IsLocallyOwned || !avatar.TryGetComponent<global::Player>(out var movement)
                || !avatar.TryGetComponent<PhotonView>(out var view) || PhotonView.Find(view.ViewID) != view)
                continue;

            if (hasRecoveryPose && movement.TryGetComponent<CharacterController>(out var controller))
            {
                bool enabledBeforeMove = controller.enabled;
                controller.enabled = false;
                movement.transform.SetPositionAndRotation(recoveryPosition, recoveryRotation);
                controller.enabled = enabledBeforeMove;
            }

            movement.gameObject.SetActive(true);
            BindRoomPlayer(movement, recoverySpawnPoint != null ? recoverySpawnPoint : ChooseSpawnPoint());
            FinishRejoin(true);
            return;
        }

        if (Time.unscaledTimeAsDouble < rejoinAvatarAt)
            return;

        // NetworkPlayer is the only object this actor instantiates. Remove a stale cached avatar before replacing it.
        PhotonNetwork.DestroyPlayerObjects(PhotonNetwork.LocalPlayer);
        FinishRejoin(TrySpawnRoomPlayer());
    }

    private void FinishRejoin(bool hasAvatar)
    {
        rejoinAvatarAt = 0d;
        recoverySpawnPoint = null;
        hasRecoveryPose = false;
        if (!hasAvatar)
            return;

        status.text = "Rejoined the same room.";
        if (!game.HasStarted)
            game.MarkLocalAvatarReady();
    }

    private void CancelReconnect()
    {
        resumeRoundOnDisconnect = false;
        reconnectRoomName = null;
        reconnectUntil = 0d;
        FinishRejoin(false);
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
        if (!roomRequestPending && room != null)
        {
            roomDetails.text = $"Room: {room.Name}\nPlayers: {room.PlayerCount}/{room.MaxPlayers}";
        }
    }
}   
