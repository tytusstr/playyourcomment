using System.Collections;
using Fusion;
using UnityEngine;

namespace PlayYourComment
{
    /// <summary>
    /// One person on the online server (Photon Fusion, shared mode). Yours shares where you are,
    /// which way you face, how fast you're moving and your name; everyone else's shows up as the
    /// character with their name above it, gliding smoothly between updates.
    ///
    /// In shared mode each player's own game decides what it shares, so a changed copy of the
    /// game could send anything. Everything received is checked before it's used: positions must
    /// be real numbers inside the world, speeds are capped, names go through NameRules, and each
    /// player only ever gets one character (extra ones they make are ignored).
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class NetworkPlayer : NetworkBehaviour
    {
        [Networked] public Vector3 Position { get; set; }
        [Networked] public float Yaw { get; set; }
        [Networked] public float Speed { get; set; }
        [Networked] public NetworkString<_16> Name { get; set; }
        /// <summary>Which character they are (CharacterBody.Characters); checked before use.</summary>
        [Networked] public byte Character { get; set; }
        /// <summary>What they're driving (0: on foot, Car.Kind: the F1 car).</summary>
        [Networked] public byte Vehicle { get; set; }

        // The world's edges (the floor's collider) and the fastest anyone really moves.
        const float WorldLimit = 100000f, LowestY = -20f, HighestY = 200f, TopSpeed = 8f;

        public bool IsLocal => Object != null && Object.HasStateAuthority;
        /// <summary>False for someone's extra (ignored) characters.</summary>
        public bool Shown => m_Body != null;
        /// <summary>The checked name to show above them.</summary>
        public string DisplayName { get; private set; } = "";
        /// <summary>True for the owner, proved (Online.OwnerInfo): a crown next to their name.</summary>
        public bool Crown { get; private set; }
        public int PlayerId => Object != null ? Object.StateAuthority.PlayerId : 0;
        /// <summary>Where their name tag goes (just above the head).</summary>
        public Vector3 TagPosition => transform.position + Vector3.up * (m_Car != null ? 1.75f : 2.05f);

        CharacterBody m_Body;
        CarBody m_Car;            // shown while they're driving
        Player m_Me;
        bool m_Placed;
        string m_SharedName;
        ChangeDetector m_Changes;
        int m_OwnerVersion = -1;
        bool m_Unproved;          // has the owner's name, not (yet) proved to be them
        // Proved to be the owner, once: stays so while they're here (their page's proof can go
        // stale for a while, e.g. while their browser tab is in the background).
        bool m_Proved;
        float m_OwnerSkinSince = -1f; // when they put on the owner's character (unproved, they're hidden a moment first)
        bool m_Hidden;
        string m_ShownName;       // the name everyone last saw (null until it has settled)
        bool m_ShownCrown;
        float m_SpawnedAt;
        // Chat from this player: at most a few messages every few seconds.
        readonly System.Collections.Generic.Queue<float> m_ChatTimes = new System.Collections.Generic.Queue<float>();

        public override void Spawned()
        {
            Online.Players.Add(this);
            if (HasStateAuthority)
            {
                m_Me = FindAnyObjectByType<Player>();
                Online.Local = this;
                Share();
                return;
            }

            // Someone else. One character each, and never more than the server holds.
            int shown = 0;
            foreach (var other in Online.Players)
            {
                if (other == this || !other.Shown) continue;
                shown++;
                if (other.Object.StateAuthority == Object.StateAuthority) return; // they already have one
            }
            if (shown >= Online.DefaultMaxPlayers) return;

            m_Body = CharacterBody.Create(transform, shadowOnly: false, ShownCharacter());
            transform.SetPositionAndRotation(SafePosition(transform.position), Quaternion.Euler(0f, SafeYaw(), 0f));
            m_Placed = true;
            m_Changes = GetChangeDetector(ChangeDetector.Source.SimulationState);
            m_SpawnedAt = Time.unscaledTime;
            RefreshName();
            // Someone arriving while you're here: a notice in the chat once their name is in, and
            // if you've been here longest, what's been said so far.
            if (Online.RoomReady)
            {
                StartCoroutine(AnnounceJoin());
                var me = Online.Local;
                if (me != null && me.IsOldest()) me.StartCoroutine(me.SendChatTo(Object.StateAuthority, Time.realtimeSinceStartup));
            }
        }

        bool ProvedOwner
        {
            get
            {
                if (!m_Proved && Online.OwnerActor > 0 && PlayerId == Online.OwnerActor) m_Proved = true;
                return m_Proved;
            }
        }

        // Their character; the owner's special one only once they're proved to be the owner.
        int ShownCharacter() => CharacterBody.Valid(Character, ProvedOwner);

        // The name to show: theirs if it passes NameRules; the owner's name only once proved.
        void RefreshName()
        {
            m_OwnerVersion = Online.OwnerVersion;
            string name = NameRules.ForDisplay(Name.ToString());
            bool owner = ProvedOwner;
            m_Unproved = NameRules.Reserved(name) && !owner;
            if (m_Unproved) name = "";
            Crown = owner;
            DisplayName = name;
        }

        IEnumerator AnnounceJoin()
        {
            // (Names arrive a moment after the player; the owner's proof a moment after that.)
            float until = Time.unscaledTime + 1.5f;
            while (Time.unscaledTime < until && Name.Length == 0) yield return null;
            until = Time.unscaledTime + 4f;
            while (Time.unscaledTime < until && m_Unproved) { Online.Instance?.NeedOwnerCheck(); yield return null; }
            if (Object == null || !Object.IsValid) yield break;
            Chat.Joined(DisplayName, Crown);
            m_ShownName = DisplayName;
            m_ShownCrown = Crown;
        }

        // A changed name after joining goes in the chat (not the owner's being proved, though).
        void CheckRename(bool nameChanged)
        {
            if (m_ShownName == null)
            {
                if (Time.unscaledTime - m_SpawnedAt > 6f) { m_ShownName = DisplayName; m_ShownCrown = Crown; }
                return;
            }
            if (DisplayName == m_ShownName) { m_ShownCrown = Crown; return; }
            if (nameChanged) Chat.Renamed(m_ShownName, m_ShownCrown, DisplayName, Crown);
            m_ShownName = DisplayName;
            m_ShownCrown = Crown;
        }

        // ---- Chat ----

        /// <summary>Your message, to everyone (you included, so it shows in your own chat too).</summary>
        public void Say(string text)
        {
            if (text.Length > 0 && Object != null && Object.IsValid && HasStateAuthority) RPC_Chat(text);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        void RPC_Chat(string message)
        {
            if (HasStateAuthority) { if (AllowChat()) Chat.Message(Online.MyName, Online.IAmOwner, message); return; }
            if (!Shown || !AllowChat()) return;
            Chat.Message(DisplayName, Crown, message);
        }

        // Three messages every ten seconds each (a changed copy of the game sending more: ignored).
        bool AllowChat()
        {
            float now = Time.unscaledTime;
            while (m_ChatTimes.Count > 0 && now - m_ChatTimes.Peek() >= Chat.Window) m_ChatTimes.Dequeue();
            if (m_ChatTimes.Count >= Chat.MaxPerWindow) return false;
            m_ChatTimes.Enqueue(now);
            return true;
        }

        // Someone new: what's been said so far (only the one who's been here longest sends it).
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        void RPC_ChatFor([RpcTarget] PlayerRef player, byte kind, string name, NetworkBool crown, string oldName, NetworkBool oldCrown, string text, float age)
        {
            if (HasStateAuthority || !Shown) return;
            Chat.Old((Chat.Kind)kind, OldName(name, crown, out bool c1), c1, OldName(oldName, oldCrown, out bool c2), c2, text, age);
        }

        // A name in the chat history someone sent: checked like any name, the owner's only while they're here.
        static string OldName(string raw, bool crown, out bool shownCrown)
        {
            string name = NameRules.ForDisplay(raw);
            bool ownerHere = Online.OwnerActor > 0 || Online.IAmOwner; // (or it's your own name)
            shownCrown = crown && ownerHere && NameRules.Reserved(name);
            if (NameRules.Reserved(name) && !ownerHere) name = "";
            return name;
        }

        bool IsOldest()
        {
            int mine = PlayerId;
            foreach (var p in Online.Players)
                if (p != null && p != this && (p.Shown || p.IsLocal) && p.Object != null && p.PlayerId < mine) return false;
            return true;
        }

        // Everything said before they arrived (what's said after that reaches them as it happens).
        IEnumerator SendChatTo(PlayerRef player, float arrived)
        {
            yield return new WaitForSeconds(2f); // (give them a moment to finish joining)
            var lines = new System.Collections.Generic.List<Chat.Line>(Chat.History);
            int sent = 0;
            foreach (var l in lines)
            {
                if (Object == null || !Object.IsValid) yield break;
                if (l.time >= arrived - 0.05f) continue;
                RPC_ChatFor(player, (byte)l.kind, l.name ?? "", l.crown, l.oldName ?? "", l.oldCrown, l.text ?? "", Chat.Age(l));
                if (++sent % 10 == 0) yield return null;
            }
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            Online.Players.Remove(this);
            if (Online.Local == this) Online.Local = null;
        }

        public override void FixedUpdateNetwork()
        {
            if (HasStateAuthority) Share();
        }

        void Share()
        {
            if (m_Me == null) return;
            Character = (byte)m_Me.SharedCharacter;
            Position = m_Me.transform.position;
            Yaw = m_Me.Yaw;
            Speed = m_Me.GroundSpeed;
            Vehicle = m_Me.Vehicle;
            string name = Online.MyName;
            if (name != m_SharedName)
            {
                m_SharedName = name;
                Name = name;
            }
        }

        public override void Render()
        {
            if (HasStateAuthority || m_Body == null) return;

            bool nameChanged = false;
            foreach (var change in m_Changes.DetectChanges(this))
            {
                if (change == nameof(Name)) { RefreshName(); nameChanged = true; }
            }

            if (m_OwnerVersion != Online.OwnerVersion) RefreshName();
            if (m_Unproved || (CharacterBody.OwnerOnly(Character) && !ProvedOwner)) Online.Instance?.NeedOwnerCheck();
            if (ShownCharacter() != m_Body.Character) // (a new character, or the owner just proved)
            {
                Destroy(m_Body.gameObject);
                m_Body = CharacterBody.Create(transform, shadowOnly: false, ShownCharacter());
                m_Hidden = false;
                if (m_Body == null) return;
            }
            // Someone in the owner's character who isn't proved yet: hidden for a few seconds while
            // the proof arrives (so the owner never shows up as someone else), then shown as usual.
            bool waiting = false;
            if (CharacterBody.OwnerOnly(Character) && !ProvedOwner)
            {
                if (m_OwnerSkinSince < 0f) m_OwnerSkinSince = Time.unscaledTime;
                waiting = Time.unscaledTime - m_OwnerSkinSince < 8f;
            }
            else m_OwnerSkinSince = -1f;
            if (waiting != m_Hidden)
            {
                m_Hidden = waiting;
                foreach (var r in m_Body.GetComponentsInChildren<Renderer>()) r.enabled = !waiting;
            }
            CheckRename(nameChanged);

            // In the car: the car instead of them (made the first time they get in).
            bool driving = Vehicle == Car.Kind;
            if (driving && m_Car == null) m_Car = CarBody.Create(transform);
            if (m_Car != null && m_Car.gameObject.activeSelf != driving) m_Car.gameObject.SetActive(driving);
            if (m_Body.gameObject.activeSelf == driving) m_Body.gameObject.SetActive(!driving);

            // Glide towards where they are (updates arrive many times a second); jump if far behind.
            // A car is followed a little ahead of its last update (it moves a long way between them).
            float speed = float.IsFinite(Speed) ? Speed : 0f;
            speed = driving ? Mathf.Clamp(speed, -CarReverse, Car.TopSpeed) : Mathf.Clamp(speed, 0f, TopSpeed);
            Vector3 target = SafePosition(transform.position);
            if (driving) target += Quaternion.Euler(0f, SafeYaw(), 0f) * Vector3.forward * (speed * 0.06f);
            float jumpIfFurther = driving ? 400f : 25f;
            if (!m_Placed || (transform.position - target).sqrMagnitude > jumpIfFurther) transform.position = target;
            else transform.position = Vector3.Lerp(transform.position, target, 1f - Mathf.Exp((driving ? -18f : -14f) * Time.deltaTime));
            m_Placed = true;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, SafeYaw(), 0f), 1f - Mathf.Exp(-12f * Time.deltaTime));
            if (driving) m_Car.Drive(speed, 0f, Time.deltaTime);
            else m_Body.SetSpeed(speed);
        }
        const float CarReverse = 12f;

        // Their shared position, if it's a real place in the world (otherwise stay where they were).
        Vector3 SafePosition(Vector3 fallback)
        {
            Vector3 p = Position;
            if (!float.IsFinite(p.x) || !float.IsFinite(p.y) || !float.IsFinite(p.z)) return fallback;
            return new Vector3(Mathf.Clamp(p.x, -WorldLimit, WorldLimit), Mathf.Clamp(p.y, LowestY, HighestY), Mathf.Clamp(p.z, -WorldLimit, WorldLimit));
        }

        float SafeYaw()
        {
            float yaw = Yaw;
            return float.IsFinite(yaw) ? Mathf.Repeat(yaw, 360f) : transform.eulerAngles.y;
        }
    }
}
