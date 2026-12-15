using System.Collections.Generic;
using UnityEngine;

namespace PlayYourComment
{
    /// <summary>
    /// The Day 2 addition (the top comment: "Max Verstappen in the RB19"): an F1 car you can get
    /// into and drive. One waits by the platform; get in (E, or the Drive button on a phone) and
    /// it's yours. Leave it anywhere and it stays there (for you); a new one is waiting by the
    /// platform once you've driven yours away. Simple, forgiving driving: no spins or flips,
    /// stopped by walls, never leaves the ground.
    /// </summary>
    public class Car : MonoBehaviour
    {
        public const byte Kind = 1;          // the networked "vehicle" number for this car
        public const float TopSpeed = 88f;   // m/s (about 320 km/h)
        const float ReverseTop = 11f;
        const float Accel = 14f;             // m/s² pulling away (0–100 km/h in about 2 s), less near top speed
        const float Brake = 38f;
        const float ReverseAccel = 7f;
        const float Coast = 2.5f;            // slowing by itself with your foot off
        const float Wheelbase = 3.6f;
        // The car's size, for bumping into things (half width, half height, half length).
        static readonly Vector3 Half = new Vector3(0.98f, 0.45f, 2.78f);
        const float CastHeight = 0.62f;      // (the box's middle: above the floor, so the floor isn't a wall)

        /// <summary>Where the waiting car stands: in front of the platform's back steps (you see it as you arrive).</summary>
        public static readonly Vector3 ParkSpot = new Vector3(0.6f, 0f, 11.5f);
        public const float ParkYaw = 34f;

        public static readonly List<Car> All = new List<Car>();

        public CarBody Body { get; private set; }
        public float Speed { get; private set; }
        public float Steer { get; private set; }
        public float Yaw { get; private set; }
        /// <summary>Waiting at the park spot (nobody's taken it yet).</summary>
        public bool Waiting { get; set; }
        BoxCollider m_Collider;

        public static Car Create(Vector3 position, float yaw, bool waiting)
        {
            var go = new GameObject("F1 Car");
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var car = go.AddComponent<Car>();
            car.Yaw = yaw;
            car.Waiting = waiting;
            car.Body = CarBody.Create(go.transform);
            // Solid, so people walk round it, not through it.
            car.m_Collider = go.AddComponent<BoxCollider>();
            car.m_Collider.center = new Vector3(0f, 0.55f, 0.05f);
            car.m_Collider.size = new Vector3(Half.x * 2f, 1.1f, Half.z * 2f);
            return car;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>How far you are from getting in: 0 right beside it (measured from its sides, not its middle).</summary>
        public float DistanceFrom(Vector3 p)
        {
            Vector3 local = transform.InverseTransformPoint(p);
            var nearest = new Vector3(Mathf.Clamp(local.x, -Half.x, Half.x), 0f, Mathf.Clamp(local.z, -Half.z, Half.z));
            return Vector2.Distance(new Vector2(local.x, local.z), new Vector2(nearest.x, nearest.z));
        }

        /// <summary>The nearest car you can get into from here (null if none is close enough).</summary>
        public static Car Near(Vector3 p, float reach)
        {
            Car best = null;
            float bestDistance = reach;
            foreach (var car in All)
            {
                float d = car.DistanceFrom(p);
                if (d <= bestDistance) { best = car; bestDistance = d; }
            }
            return best;
        }

        /// <summary>Where you stand when you get out: beside the cockpit, on the driver's left.</summary>
        public Vector3 GetOutSpot => transform.position - transform.right * (Half.x + 0.75f) + transform.forward * 0.4f;

        /// <summary>While you're in it the car's own box doesn't stop it; otherwise it's solid.</summary>
        public void SetDriven(bool driven) { m_Collider.enabled = !driven; Waiting &= !driven; }

        /// <summary>
        /// One step of driving. throttle: 1 full speed ahead, -1 brake (then reverse); steer: -1 left to 1 right.
        /// </summary>
        public void Drive(float throttle, float steer, float dt)
        {
            float v = Speed;
            // Steering: quick at a crawl, gentle at speed (so it stays drivable at 300 km/h).
            float maxSteer = Mathf.Lerp(26f, 4.5f, Mathf.Clamp01(Mathf.Abs(v) / 70f));
            Steer = Mathf.MoveTowards(Steer, steer * maxSteer, 140f * dt);

            if (throttle > 0.01f)
            {
                if (v < -0.3f) v = Mathf.Min(0f, v + Brake * throttle * dt);
                else v += Accel * throttle * (1f - (v / TopSpeed) * (v / TopSpeed)) * dt;
            }
            else if (throttle < -0.01f)
            {
                if (v > 0.3f) v = Mathf.Max(0f, v + Brake * throttle * dt);
                else v = Mathf.Max(-ReverseTop, v + ReverseAccel * throttle * dt);
            }
            else v = Mathf.MoveTowards(v, 0f, (Coast + 0.0012f * v * v) * dt);
            v = Mathf.Clamp(v, -ReverseTop, TopSpeed);

            // Turning like a real car: the faster and the more the wheels are turned, the quicker.
            Yaw = Mathf.Repeat(Yaw + v / Wheelbase * Mathf.Tan(Steer * Mathf.Deg2Rad) * Mathf.Rad2Deg * dt, 360f);
            var rotation = Quaternion.Euler(0f, Yaw, 0f);
            Vector3 move = rotation * Vector3.forward * (v * dt);
            Vector3 position = transform.position;

            // Walls (the platform, other cars) stop it with a little bounce back.
            float distance = move.magnitude;
            if (distance > 1e-5f)
            {
                Vector3 direction = move / distance;
                var hits = Physics.BoxCastAll(position + Vector3.up * CastHeight, Half, direction, rotation, distance + 0.05f, ~0, QueryTriggerInteraction.Ignore);
                float allowed = distance;
                foreach (var hit in hits)
                {
                    if (hit.collider == m_Collider || hit.collider.isTrigger) continue;
                    if (hit.distance <= 0f && hit.point == Vector3.zero) continue; // (already touching at the start: let it drive away)
                    if (Vector3.Dot(hit.normal, direction) > -0.05f) continue;
                    allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - 0.05f));
                }
                if (allowed < distance)
                {
                    move = direction * allowed;
                    v = -v * 0.2f;
                }
            }
            position += move;
            position.y = 0f;
            transform.SetPositionAndRotation(position, rotation);
            Speed = v;
            if (Body != null) Body.Drive(v, Steer, dt);
        }

        /// <summary>Stopped where it is (you got out).</summary>
        public void Park() { Speed = 0f; }
    }
}
