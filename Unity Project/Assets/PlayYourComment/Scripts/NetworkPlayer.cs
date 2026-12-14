using Fusion;
using UnityEngine;

namespace PlayYourComment
{
    /// <summary>
    /// One person on the online server (Photon Fusion, shared mode). Yours shares where you are,
    /// which way you face and how fast you're moving; everyone else's shows up as the character,
    /// gliding smoothly between updates and walking or running at their pace.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class NetworkPlayer : NetworkBehaviour
    {
        [Networked] public Vector3 Position { get; set; }
        [Networked] public float Yaw { get; set; }
        [Networked] public float Speed { get; set; }

        public bool IsLocal => Object != null && Object.HasStateAuthority;

        CharacterBody m_Body;
        Player m_Me;
        bool m_Placed;

        public override void Spawned()
        {
            Online.Players.Add(this);
            if (HasStateAuthority)
            {
                m_Me = FindAnyObjectByType<Player>();
                Online.Local = this;
                Share();
            }
            else
            {
                // Someone else: their character, seen in full.
                m_Body = CharacterBody.Create(transform, shadowOnly: false);
                transform.SetPositionAndRotation(Position, Quaternion.Euler(0f, Yaw, 0f));
                m_Placed = true;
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
            Position = m_Me.transform.position;
            Yaw = m_Me.Yaw;
            Speed = m_Me.GroundSpeed;
        }

        public override void Render()
        {
            if (HasStateAuthority || m_Body == null) return;
            // Glide towards where they are (updates arrive many times a second); jump if far behind.
            Vector3 target = Position;
            if (!m_Placed || (transform.position - target).sqrMagnitude > 25f) transform.position = target;
            else transform.position = Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-14f * Time.deltaTime));
            m_Placed = true;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, Yaw, 0f), 1f - Mathf.Exp(-12f * Time.deltaTime));
            m_Body.SetSpeed(Speed);
        }
    }
}
