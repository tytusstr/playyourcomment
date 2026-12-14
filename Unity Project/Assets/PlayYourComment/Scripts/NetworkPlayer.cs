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

        // The world's edges (the floor's collider) and the fastest anyone really moves.
        const float WorldLimit = 100000f, LowestY = -20f, HighestY = 200f, TopSpeed = 8f;

        public bool IsLocal => Object != null && Object.HasStateAuthority;
        /// <summary>False for someone's extra (ignored) characters.</summary>
        public bool Shown => m_Body != null;
        /// <summary>The checked name to show above them.</summary>
        public string DisplayName { get; private set; } = NameRules.Fallback;
        /// <summary>Where their name tag goes (just above the head).</summary>
        public Vector3 TagPosition => transform.position + Vector3.up * 2.05f;

        CharacterBody m_Body;
        Player m_Me;
        bool m_Placed;
        string m_SharedName;
        ChangeDetector m_Changes;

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

            m_Body = CharacterBody.Create(transform, shadowOnly: false, CharacterBody.Valid(Character));
            transform.SetPositionAndRotation(SafePosition(transform.position), Quaternion.Euler(0f, SafeYaw(), 0f));
            m_Placed = true;
            m_Changes = GetChangeDetector(ChangeDetector.Source.SimulationState);
            DisplayName = NameRules.ForDisplay(Name.ToString());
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
            Character = (byte)m_Me.Character;
            Position = m_Me.transform.position;
            Yaw = m_Me.Yaw;
            Speed = m_Me.GroundSpeed;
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

            foreach (var change in m_Changes.DetectChanges(this))
            {
                if (change == nameof(Name)) DisplayName = NameRules.ForDisplay(Name.ToString());
                if (change == nameof(Character) && CharacterBody.Valid(Character) != m_Body.Character)
                {
                    Destroy(m_Body.gameObject);
                    m_Body = CharacterBody.Create(transform, shadowOnly: false, CharacterBody.Valid(Character));
                    if (m_Body == null) return;
                }
            }

            // Glide towards where they are (updates arrive many times a second); jump if far behind.
            Vector3 target = SafePosition(transform.position);
            if (!m_Placed || (transform.position - target).sqrMagnitude > 25f) transform.position = target;
            else transform.position = Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-14f * Time.deltaTime));
            m_Placed = true;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, SafeYaw(), 0f), 1f - Mathf.Exp(-12f * Time.deltaTime));
            float speed = Speed;
            m_Body.SetSpeed(float.IsFinite(speed) ? Mathf.Clamp(speed, 0f, TopSpeed) : 0f);
        }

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
