using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace PlayYourComment
{
    /// <summary>
    /// The online server: everyone playing online shares one room (Photon Fusion, shared mode)
    /// and sees each other. You start online whenever you press Enter, unless the server is full
    /// (or can't be reached), in which case a notice says so and you play offline, on your own.
    /// Settings on the page switch between the two (online only while there's room). The page's
    /// bottom-left corner shows how many people are online.
    /// </summary>
    public class Online : MonoBehaviour, INetworkRunnerCallbacks
    {
        /// <summary>The most people the online server takes at once: the Photon app is on the free 20 CCU plan (everyone connected counts).</summary>
        public const int DefaultMaxPlayers = 20;
        /// <summary>Bump whenever NetworkPlayer's shared data changes, so old and new copies of the site never share a room.</summary>
        public const int NetworkVersion = 5;
        const string SessionName = "play-your-comment";
        // Away this long without touching anything while online: you're moved offline, so you
        // don't hold a place someone else could use.
        const float IdleLimit = 600f;
        // While offline, how often to look up how many people are online.
        const float CheckEvery = 30f;

        public static Online Instance { get; private set; }
        /// <summary>Everyone in the online room, you included.</summary>
        public static readonly List<NetworkPlayer> Players = new List<NetworkPlayer>();
        /// <summary>Your own stand-in while online.</summary>
        public static NetworkPlayer Local { get; internal set; }

        /// <summary>Your name, as others see it ("" until you've given one). Set by the page (SetName).</summary>
        public static string MyName { get; private set; } = "";

        /// <summary>True when this page has proved it's the owner's (their private link): the owner's name and the crown.</summary>
        public static bool IAmOwner { get; private set; }
        /// <summary>Who the owner is in this room right now (from the page; -1: not here or not known).</summary>
        public static int OwnerActor { get; private set; } = -1;
        /// <summary>Goes up whenever OwnerActor changes, so names are checked again.</summary>
        public static int OwnerVersion { get; private set; }
        /// <summary>True once you've been online a couple of seconds (anyone appearing after that has just joined).</summary>
        public static bool RoomReady => Instance != null && Instance.Current == Mode.Online && Time.unscaledTime - Instance.m_OnlineSince > 2f;
        float m_OnlineSince, m_NextOwnerCheck;

        public enum Mode { Offline, Connecting, Online }
        public Mode Current { get; private set; } = Mode.Offline;

        NetworkRunner m_Runner, m_Lobby;
        int m_Count = -1; // people on the online server (-1: not known yet)
        int m_MaxPlayers = DefaultMaxPlayers;
        string m_Session;
        bool m_Started, m_Leaving, m_Checking;
        float m_NextCheck, m_LastInput;
        string m_Reported;

        bool Full => m_Count >= m_MaxPlayers;

        public static Online Create()
        {
            var go = new GameObject("Online"); // the page sends SetMode to "Online"
            return go.AddComponent<Online>();
        }

        void Awake()
        {
            Instance = this;
            Chat.Prepare();
            // A test room (only possible on a test copy of the site on this computer; see index.html).
            int testRoom = WebPage.TestRoom;
            m_Session = SessionName + "-v" + NetworkVersion + (testRoom > 0 ? "-test" + testRoom : "");
            if (testRoom > 0 && WebPage.TestMaxPlayers > 0) m_MaxPlayers = WebPage.TestMaxPlayers;
        }

        void Update()
        {
            if (WebPage.Covered) return; // still on the Enter screen
            if (!m_Started)
            {
                // The page asks to join ("join") as soon as you press Enter, unless people are
                // already waiting in line for a place (then it shows the waiting screen first).
                m_Started = true;
                m_LastInput = Time.unscaledTime;
                m_NextCheck = Time.unscaledTime + CheckEvery;
                return;
            }

            if (Current == Mode.Online && m_Runner != null && m_Runner.IsRunning)
            {
                int n = 0;
                foreach (var _ in m_Runner.ActivePlayers) n++;
                m_Count = n;
                if (AnyInput()) m_LastInput = Time.unscaledTime;
                else if (Time.unscaledTime - m_LastInput > IdleLimit)
                {
                    GoOffline(null);
                    WebPage.Lost("away"); // the page asks: reconnect, or play offline?
                }
            }
            else if (Current == Mode.Offline && !m_Checking && Time.unscaledTime >= m_NextCheck)
            {
                CheckCount();
            }
            Report();
        }

        // ---- Your name ----

        /// <summary>
        /// From the page: your name. Kept only if it passes NameRules; the page gets the result.
        /// No name at all is fine too: then others see no name tag over you.
        /// </summary>
        public void SetName(string raw)
        {
            string name = NameRules.Check(raw);
            if (NameRules.Reserved(name) && !IAmOwner) { WebPage.NameChecked("#taken"); return; } // (the page says it's taken)
            if (name.Length > 0 || NameRules.Clean(raw).Length == 0) MyName = name;
            WebPage.NameChecked(name);
        }

        /// <summary>From the page: would this name be allowed? (The answer comes straight back.)</summary>
        public void CheckName(string raw)
        {
            string name = NameRules.Check(raw);
            WebPage.NameChecked(NameRules.Reserved(name) && !IAmOwner ? "#taken" : name);
        }

        /// <summary>From the page, once it has signed in with the owner's private link ("1").</summary>
        public void SetOwner(string yes) => IAmOwner = yes == "1";

        /// <summary>
        /// From the page: who the owner is in this room ("actor|session", or "" if they aren't).
        /// The owner's page writes it to the database, which only the owner's account may do.
        /// </summary>
        public void OwnerInfo(string info)
        {
            int actor = -1;
            var parts = (info ?? "").Split('|');
            if (parts.Length == 2 && parts[1] == m_Session && int.TryParse(parts[0], out int a) && a > 0) actor = a;
            if (actor == OwnerActor) return;
            OwnerActor = actor;
            OwnerVersion++;
        }

        /// <summary>A player whose name is the owner's but who hasn't been proved: look the owner up (now and then).</summary>
        public void NeedOwnerCheck()
        {
            if (Time.unscaledTime < m_NextOwnerCheck) return;
            m_NextOwnerCheck = Time.unscaledTime + 5f;
            WebPage.CheckOwner();
        }

        // ---- Chat (drawn by the page) ----

        /// <summary>From the page: send a chat message to everyone online.</summary>
        public void SendChat(string text)
        {
            if (Current != Mode.Online || Local == null || !Chat.Enabled) return;
            Local.Say(Chat.Clean(text));
        }

        /// <summary>From the page's Settings: the Chat switch ("1" on, "0" off).</summary>
        public void SetChat(string on) => Chat.Enabled = on != "0";

        // ---- Name tags (drawn by the page over the game, so they stay sharp) ----

        readonly float[] m_TagData = new float[DefaultMaxPlayers * 4];
        readonly Dictionary<int, string> m_TagNames = new Dictionary<int, string>();
        int m_TagsShown;

        void LateUpdate()
        {
            var cam = Camera.main;
            int n = 0;
            if (cam != null && Current == Mode.Online)
            {
                foreach (var p in Players)
                {
                    if (n >= DefaultMaxPlayers) break;
                    if (p == null || !p.Shown || p.Object == null || p.DisplayName.Length == 0) continue; // no name, no tag
                    Vector3 v = cam.WorldToViewportPoint(p.TagPosition);
                    if (v.z < 0.3f || v.z > 60f || v.x < -0.2f || v.x > 1.2f || v.y < -0.2f || v.y > 1.2f) continue;
                    int id = (int)p.Object.Id.Raw;
                    string tag = p.Crown ? "\u0001" + p.DisplayName : p.DisplayName; // (the page draws a crown for \u0001)
                    if (!m_TagNames.TryGetValue(id, out var sent) || sent != tag)
                    {
                        m_TagNames[id] = tag;
                        WebPage.TagName(id, tag);
                    }
                    m_TagData[n * 4] = id;
                    m_TagData[n * 4 + 1] = v.x;
                    m_TagData[n * 4 + 2] = v.y;
                    m_TagData[n * 4 + 3] = v.z;
                    n++;
                }
            }
            if (n > 0 || m_TagsShown > 0) WebPage.Tags(m_TagData, n);
            m_TagsShown = n;
            if (Current != Mode.Online && m_TagNames.Count > 0) m_TagNames.Clear();
        }

        // ---- Switching ----

        /// <summary>
        /// From the page: "join" (on Enter, and when it's your turn in the waiting line: tries to get
        /// in, and if it's full simply stays offline so the page can keep you waiting), or from Settings:
        /// "online" / "offline".
        /// </summary>
        public void SetMode(string mode)
        {
            if (Current == Mode.Connecting) return; // (the page waits too)
            if (mode == "join") { if (Current == Mode.Offline) { m_LastInput = Time.unscaledTime; GoOnline(quietIfFull: true); } return; }
            if (mode == "offline") { if (Current == Mode.Online) GoOffline(null); return; }
            if (mode != "online" || Current != Mode.Offline) return;
            if (Full) { WebPage.Notice("The online server is full right now. Try again in a bit."); return; }
            m_LastInput = Time.unscaledTime;
            GoOnline();
        }

        async void GoOnline(bool quietIfFull = false)
        {
            Current = Mode.Connecting;
            Report();
            await StopLobby();
            var go = new GameObject("Online Runner");
            var runner = go.AddComponent<NetworkRunner>();
            runner.ProvideInput = false;
            runner.AddCallbacks(this);
            m_Runner = runner;
            StartGameResult result;
            try
            {
                result = await runner.StartGame(new StartGameArgs
                {
                    GameMode = GameMode.Shared,
                    SessionName = m_Session,
                    PlayerCount = m_MaxPlayers,
                    SceneManager = go.AddComponent<NetworkSceneManagerDefault>(),
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("Online: couldn't connect: " + e.Message);
                result = null;
            }
            if (m_Runner != runner) return; // switched offline while connecting
            if (result == null || !result.Ok)
            {
                var reason = result != null ? result.ShutdownReason : ShutdownReason.Error;
                Debug.LogWarning("Online: couldn't join: " + reason);
                bool full = reason == ShutdownReason.GameIsFull || reason == ShutdownReason.MaxCcuReached;
                if (full) m_Count = m_MaxPlayers;
                Drop(runner);
                SetOffline(full && quietIfFull ? null : full
                    ? "The online server is full, so you're playing offline. You can switch back in Settings when there's room."
                    : "Couldn't reach the online server, so you're playing offline. You can try again in Settings.");
                return;
            }
            Current = Mode.Online;
            m_OnlineSince = Time.unscaledTime;
            WebPage.MyActor(runner.LocalPlayer.PlayerId, m_Session);
            // Online and offline are two separate worlds: you always arrive in the middle.
            var me = FindAnyObjectByType<Player>();
            if (me != null) me.ReturnToStart();
            var prefab = Resources.Load<NetworkObject>("NetworkPlayer");
            runner.Spawn(prefab, Vector3.zero, Quaternion.identity, runner.LocalPlayer);
            Chat.Joined(MyName, IAmOwner); // "[you joined]" and the bell, on your own screen too
            Report();
        }

        void GoOffline(string notice)
        {
            var runner = m_Runner;
            m_Runner = null;
            if (runner != null)
            {
                m_Leaving = true;
                Drop(runner);
                m_Leaving = false;
            }
            SetOffline(notice);
        }

        void SetOffline(string notice)
        {
            bool wasOnline = Current == Mode.Online;
            Current = Mode.Offline;
            if (wasOnline) { Chat.Clear(); WebPage.MyActor(-1, ""); }
            OwnerActor = -1;
            OwnerVersion++;
            m_Runner = null;
            Players.Clear();
            Local = null;
            if (wasOnline)
            {
                // Back in the offline world, starting from its middle.
                var me = FindAnyObjectByType<Player>();
                if (me != null) me.ReturnToStart();
                // You've left: the count goes down by you now, and is looked up again shortly.
                m_Count = Mathf.Max(0, m_Count - 1);
                m_NextCheck = Time.unscaledTime + 5f;
            }
            else m_NextCheck = Time.unscaledTime + CheckEvery; // (the server just said it's full)
            if (notice != null) WebPage.Notice(notice);
            Report();
        }

        static void Drop(NetworkRunner runner)
        {
            if (runner == null) return;
            if (runner.IsRunning) runner.Shutdown();
            else Destroy(runner.gameObject);
        }

        // ---- How many are online (while you're offline) ----

        async void CheckCount()
        {
            m_Checking = true;
            m_NextCheck = Time.unscaledTime + CheckEvery;
            var go = new GameObject("Online Count");
            var lobby = go.AddComponent<NetworkRunner>();
            lobby.AddCallbacks(this);
            m_Lobby = lobby;
            m_ListArrived = false;
            try
            {
                var result = await lobby.JoinSessionLobby(SessionLobby.Shared);
                if (!result.Ok)
                {
                    // Every place on the Photon plan taken: that's full too.
                    if (result.ShutdownReason == ShutdownReason.MaxCcuReached) m_Count = m_MaxPlayers;
                }
                else
                {
                    float until = Time.unscaledTime + 5f;
                    while (!m_ListArrived && Time.unscaledTime < until && m_Lobby == lobby) await Task.Yield();
                }
            }
            catch (Exception e) { Debug.LogWarning("Online: couldn't look up the count: " + e.Message); }
            if (m_Lobby == lobby) await StopLobby();
            m_Checking = false;
            Report();
        }

        bool m_ListArrived;

        async Task StopLobby()
        {
            var lobby = m_Lobby;
            m_Lobby = null;
            if (lobby == null) return;
            if (lobby.IsRunning) await lobby.Shutdown();
            if (lobby != null) Destroy(lobby.gameObject);
        }

        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList)
        {
            if (runner != m_Lobby) return;
            int count = 0;
            foreach (var s in sessionList) if (s.Name == m_Session) count = s.PlayerCount;
            m_Count = count;
            m_ListArrived = true;
        }

        public void OnShutdown(NetworkRunner runner, ShutdownReason reason)
        {
            if (runner != m_Runner || m_Leaving) return;
            // Dropped out of the room (the connection went, or the page was out of sight too long).
            if (Current == Mode.Online)
            {
                SetOffline(null);
                WebPage.Lost("lost"); // the page asks: reconnect, or play offline?
            }
        }

        // ---- The page ----

        void Report()
        {
            string mode = Current == Mode.Online ? "online" : Current == Mode.Connecting ? "connecting" : "offline";
            string state = mode + "|" + m_Count + "|" + m_MaxPlayers;
            if (state == m_Reported) return;
            m_Reported = state;
            WebPage.OnlineState(mode, m_Count, m_MaxPlayers);
        }

        // Any key, mouse movement or click, or touch counts as playing.
        static bool AnyInput()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.anyKey.isPressed) return true;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 0f || mouse.leftButton.isPressed)) return true;
            var touch = UnityEngine.InputSystem.Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.isPressed) return true;
            return false;
        }

        void OnDestroy()
        {
            if (m_Runner != null && m_Runner.IsRunning) m_Runner.Shutdown();
            if (m_Lobby != null && m_Lobby.IsRunning) m_Lobby.Shutdown();
        }

        // ---- Photon events this doesn't need ----
        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) { }
        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) { }
        public void OnInput(NetworkRunner runner, NetworkInput input) { }
        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        public void OnConnectedToServer(NetworkRunner runner) { }
        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
        public void OnSceneLoadDone(NetworkRunner runner) { }
        public void OnSceneLoadStart(NetworkRunner runner) { }
    }
}
