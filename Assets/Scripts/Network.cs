using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

[DisallowMultipleComponent]
[RequireComponent(typeof(UIDocument))]
public class Network : MonoBehaviourPunCallbacks
{
    private const byte RoomCapacity = 2;

    [SerializeField] private global::Player localPlayer;
    [SerializeField] private ThirdPersonCamera localCamera;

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

    private bool CanLeaveRoom =>
        !roomRequestPending &&
        PhotonNetwork.InRoom &&
        PhotonNetwork.IsConnectedAndReady;

    public override void OnEnable()
    {
        base.OnEnable();
        UIDocument document = GetComponent<UIDocument>();

        if (localPlayer == null ||
            localCamera == null ||
            document.panelSettings == null ||
            document.rootVisualElement == null)
        {
            Debug.LogError(
                "Network의 Local Player, Local Camera, Panel Settings를 확인하세요.",
                this);
            enabled = false;
            return;
        }

        CreatePanel(document.rootVisualElement);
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
        SetPanelOpen(false);
        panel.RemoveFromHierarchy();
        panel = null;
    }

    private void Update()
    {
        if (Application.isFocused && Keyboard.current?.f2Key.wasPressedThisFrame == true)
        {
            SetPanelOpen(!panelOpen);
        }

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
        panel.Add(leaveButton);
        panel.Add(disconnectButton);
        panel.Add(status);
        panel.Add(new Button(() => SetPanelOpen(false)) { text = "Hide panel (F2)" });
        root.Add(panel);
    }

    private void SetPanelOpen(bool open)
    {
        if (panelOpen == open)
        {
            return;
        }

        panelOpen = open;
        panel.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;

        if (open)
        {
            resumePlayer = localPlayer != null && localPlayer.enabled;
            resumeCamera = localCamera != null && localCamera.enabled;

            if (resumePlayer)
            {
                localPlayer.enabled = false;
            }

            if (resumeCamera)
            {
                localCamera.enabled = false;
            }

            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            return;
        }

        if (resumePlayer && localPlayer != null)
        {
            localPlayer.enabled = true;
        }

        if (resumeCamera && localCamera != null)
        {
            localCamera.enabled = true;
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
                IsVisible = false
            })
            : PhotonNetwork.JoinRoom(name);

        status.text = roomRequestPending
            ? $"{action} request sent for '{name}'."
            : $"{action} request could not be sent.";
    }

    private void LeaveCurrentRoom()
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
        connectionStatus.text = $"In a Photon room ({PhotonNetwork.CloudRegion}).";
        UpdateRoomStatus();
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
        roomRequestPending = false;
        connectionStatus.text = "Returning to Photon matchmaking.";
        status.text = "Left the room.";
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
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
        if (!roomRequestPending && room != null)
        {
            status.text = $"Room '{room.Name}' ({room.PlayerCount}/{room.MaxPlayers}).";
        }
    }
}   