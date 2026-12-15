using UnityEngine;

namespace PlayYourComment
{
    /// <summary>
    /// The F1 car's looks (Resources/Car: an RB19 with every logo and word painted out, CC BY,
    /// see Car/Sources.txt): the body, and four wheels that roll with the speed and whose front
    /// pair turns with the steering. Used for your own car and for other players' cars.
    /// </summary>
    public class CarBody : MonoBehaviour
    {
        public const float WheelRadius = 0.365f;
        const float MaxSteerShown = 26f;

        static readonly string[] k_Wheels = { "Tire_FL", "Tire_FR", "Tire_RL", "Tire_RR" };
        readonly Transform[] m_Spin = new Transform[4];
        readonly Transform[] m_Turn = new Transform[2];
        float m_Roll;

        public static CarBody Create(Transform parent)
        {
            var prefab = Resources.Load<GameObject>("Car/RB19");
            if (prefab == null) { Debug.LogError("The car model is missing (Resources/Car/RB19)."); return null; }
            var go = Instantiate(prefab, parent, false);
            go.name = "RB19";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            var body = go.AddComponent<CarBody>();
            var paint = Resources.Load<Material>("Car/RB19Paint");
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                if (paint != null) r.sharedMaterial = paint;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }

            // Each wheel gets a pivot at its middle (the model's parts are all placed from the car's
            // middle): an outer one that steers (front wheels) and an inner one that rolls.
            for (int i = 0; i < k_Wheels.Length; i++)
            {
                var wheel = Find(go.transform, k_Wheels[i]);
                if (wheel == null || !wheel.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;
                Vector3 middle = go.transform.InverseTransformPoint(wheel.TransformPoint(mf.sharedMesh.bounds.center));
                var turn = new GameObject(k_Wheels[i] + " Turn").transform;
                turn.SetParent(go.transform, false);
                turn.localPosition = middle;
                var spin = new GameObject(k_Wheels[i] + " Spin").transform;
                spin.SetParent(turn, false);
                wheel.SetParent(spin, true);
                body.m_Spin[i] = spin;
                if (i < 2) body.m_Turn[i] = turn;
            }
            Driver(go.transform);
            return body;
        }

        // The driver: just a helmet showing above the cockpit, visor down (no face). Plain
        // colours, no real helmet design.
        static void Driver(Transform car)
        {
            var helmet = Part(car, "Helmet", new Vector3(0f, 0.78f, -0.06f), new Vector3(0.27f, 0.28f, 0.31f), "Car/Helmet");
            Part(helmet, "Visor", new Vector3(0f, 0.06f, 0.2f), new Vector3(0.86f, 0.36f, 0.72f), "Car/Visor");
            Part(helmet, "Stripe", new Vector3(0f, 0.02f, -0.02f), new Vector3(0.18f, 1.02f, 1.02f), "Car/HelmetStripe");
        }

        static Transform Part(Transform parent, string name, Vector3 position, Vector3 size, string material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var hit = go.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(hit); else DestroyImmediate(hit);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            var mat = Resources.Load<Material>(material);
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name || t.name.StartsWith(name)) return t;
            return null;
        }

        /// <summary>Rolls the wheels at this speed (m/s, negative going backwards) and turns the front ones (degrees).</summary>
        public void Drive(float speed, float steer, float dt)
        {
            m_Roll = Mathf.Repeat(m_Roll + speed * dt / WheelRadius * Mathf.Rad2Deg, 360f);
            steer = Mathf.Clamp(steer, -MaxSteerShown, MaxSteerShown);
            for (int i = 0; i < 4; i++)
                if (m_Spin[i] != null) m_Spin[i].localRotation = Quaternion.Euler(m_Roll, 0f, 0f);
            for (int i = 0; i < 2; i++)
                if (m_Turn[i] != null) m_Turn[i].localRotation = Quaternion.Euler(0f, steer, 0f);
        }
    }
}
