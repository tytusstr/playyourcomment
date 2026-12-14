using UnityEngine;

namespace PlayYourComment
{
    /// <summary>
    /// A floor that never ends: a big square of grid that quietly follows the player one grid
    /// tile at a time (so the lines never seem to move), fading into the fog at the horizon.
    /// Underneath, a huge flat collider that you can't walk off.
    /// </summary>
    public class EndlessFloor : MonoBehaviour
    {
        public const float Tile = 4f;        // metres per grid square
        const float Size = 800f;             // visible square, metres per side (the fog hides its edge)
        const float ColliderSize = 200000f;  // 200 km per side

        public Transform follow;

        public static EndlessFloor Create(Material material)
        {
            var go = new GameObject("Endless Floor");
            var floor = go.AddComponent<EndlessFloor>();

            var visual = new GameObject("Floor Picture");
            visual.transform.SetParent(go.transform, false);
            visual.AddComponent<MeshFilter>().sharedMesh = BuildMesh();
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            floor.m_Visual = visual.transform;

            if (material != null) material.SetTexture("_BaseMap", GridTexture());

            var solid = new GameObject("Floor Collider");
            solid.transform.position = new Vector3(0f, -0.5f, 0f);
            solid.AddComponent<BoxCollider>().size = new Vector3(ColliderSize, 1f, ColliderSize);
            return floor;
        }

        Transform m_Visual;

        void LateUpdate()
        {
            if (follow == null || m_Visual == null) return;
            Vector3 p = follow.position;
            m_Visual.position = new Vector3(Mathf.Round(p.x / Tile) * Tile, 0f, Mathf.Round(p.z / Tile) * Tile);
        }

        // A flat square lying on the ground, with one texture repeat per grid tile.
        static Mesh BuildMesh()
        {
            float h = Size / 2f, uv = Size / Tile;
            var mesh = new Mesh { name = "Endless Floor" };
            mesh.vertices = new[] { new Vector3(-h, 0, -h), new Vector3(-h, 0, h), new Vector3(h, 0, h), new Vector3(h, 0, -h) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, uv), new Vector2(uv, uv), new Vector2(uv, 0) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(Size, 0.1f, Size));
            return mesh;
        }

        // Plain light grey floor with a thin, faint line along two edges (making a grid when
        // repeated). Lit by the sun and sky it shows as about 78% grey.
        static Texture2D GridTexture()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Floor Grid", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var pixels = new Color32[n * n];
            var floor = new Color32(172, 172, 172, 255);
            var line = new Color32(150, 150, 150, 255);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    pixels[y * n + x] = (x < 2 || y < 2) ? line : floor;
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }
    }
}
