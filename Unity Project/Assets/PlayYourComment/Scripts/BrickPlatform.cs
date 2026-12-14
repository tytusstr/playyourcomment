using System.Collections.Generic;
using UnityEngine;

namespace PlayYourComment
{
    /// <summary>
    /// Where everyone starts: an old brick platform in the middle of the world, a metre high,
    /// with a flight of steps down at the front and the back. Worn brick paving on top, weathered
    /// red brick walls (real photo-scanned textures, Resources/Platform). Each face is textured by
    /// its real size, so the bricks are the same size everywhere and the courses line up around corners.
    /// </summary>
    public static class BrickPlatform
    {
        public const float Top = 1f;          // height of the top, metres
        const float Half = 4f;                // the top is 8 x 8 m
        const float StairWidth = 3f;
        const int Steps = 5;                  // 0.2 m each
        const float Tread = 0.34f;
        const float Cap = 0.07f;              // the paving course on top (and on each tread)
        const float Lip = 0.04f;              // how far it sticks out
        const float WallTile = 1.5f;          // metres one copy of each texture covers (their real size)
        const float TopTile = 2f;

        /// <summary>Where you stand when you arrive: the middle of the top.</summary>
        public static Vector3 Start => new Vector3(0f, Top, 0f);

        public static GameObject Create()
        {
            var go = new GameObject("Brick Platform");
            var top = new List<Vector3>(); var topUv = new List<Vector2>(); var topTris = new List<int>();
            var wall = new List<Vector3>(); var wallUv = new List<Vector2>(); var wallTris = new List<int>();
            var boxes = new List<Bounds>();

            void Box(Vector3 min, Vector3 max, bool capSides = false, bool solid = true)
            {
                if (solid) boxes.Add(new Bounds((min + max) / 2f, max - min));
                // (A cap's sides are paving too: the edge course of the top.)
                var sides = capSides ? top : wall; var sidesUv = capSides ? topUv : wallUv; var sidesTris = capSides ? topTris : wallTris;
                float tile = capSides ? TopTile : WallTile;
                // Top: paving.
                Quad(top, topUv, topTris,
                    new Vector3(min.x, max.y, min.z), new Vector3(min.x, max.y, max.z), new Vector3(max.x, max.y, max.z), new Vector3(max.x, max.y, min.z),
                    p => new Vector2(p.x, p.z) / TopTile);
                // Sides: brick wall (u along the side, v up from the ground).
                Quad(sides, sidesUv, sidesTris, // front (-z)
                    new Vector3(min.x, min.y, min.z), new Vector3(min.x, max.y, min.z), new Vector3(max.x, max.y, min.z), new Vector3(max.x, min.y, min.z),
                    p => new Vector2(p.x, p.y) / tile);
                Quad(sides, sidesUv, sidesTris, // back (+z)
                    new Vector3(max.x, min.y, max.z), new Vector3(max.x, max.y, max.z), new Vector3(min.x, max.y, max.z), new Vector3(min.x, min.y, max.z),
                    p => new Vector2(-p.x, p.y) / tile);
                Quad(sides, sidesUv, sidesTris, // left (-x)
                    new Vector3(min.x, min.y, max.z), new Vector3(min.x, max.y, max.z), new Vector3(min.x, max.y, min.z), new Vector3(min.x, min.y, min.z),
                    p => new Vector2(-p.z, p.y) / tile);
                Quad(sides, sidesUv, sidesTris, // right (+x)
                    new Vector3(max.x, min.y, min.z), new Vector3(max.x, max.y, min.z), new Vector3(max.x, max.y, max.z), new Vector3(max.x, min.y, max.z),
                    p => new Vector2(p.z, p.y) / tile);
            }

            // The platform: brick walls, and a course of paving on top that sticks out a little
            // all round (so its edge throws a thin shadow, like old masonry).
            Box(new Vector3(-Half, 0f, -Half), new Vector3(Half, Top - Cap, Half));
            Box(new Vector3(-Half - Lip, Top - Cap, -Half - Lip), new Vector3(Half + Lip, Top, Half + Lip), capSides: true);
            // The steps: each a solid block down to the ground, its tread sticking out a little too.
            float rise = Top / Steps;
            for (int i = 0; i < Steps - 1; i++)
            {
                float h = Top - rise * (i + 1);
                float near = i == 0 ? Half : Half + Lip + Tread * i, far = Half + Lip + Tread * (i + 1); // (the first against the wall)
                foreach (float side in new[] { 1f, -1f })
                {
                    float a = side * near, b = side * far;
                    Box(new Vector3(-StairWidth / 2f, 0f, Mathf.Min(a, b)), new Vector3(StairWidth / 2f, h - Cap, Mathf.Max(a, b)));
                    Box(new Vector3(-StairWidth / 2f - Lip, h - Cap, Mathf.Min(a, b + side * Lip)), new Vector3(StairWidth / 2f + Lip, h, Mathf.Max(a, b + side * Lip)), capSides: true);
                }
            }

            var mesh = new Mesh { name = "Brick Platform" };
            var verts = new List<Vector3>(top); verts.AddRange(wall);
            var uvs = new List<Vector2>(topUv); uvs.AddRange(wallUv);
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(topTris, 0);
            for (int i = 0; i < wallTris.Count; i++) wallTris[i] += top.Count;
            mesh.SetTriangles(wallTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[]
            {
                Resources.Load<Material>("Platform/PlatformTop"),
                Resources.Load<Material>("Platform/PlatformWall"),
            };

            foreach (var b in boxes)
            {
                var c = go.AddComponent<BoxCollider>();
                c.center = b.center;
                c.size = b.size;
            }
            return go;
        }

        // One flat face (corners clockwise seen from outside), with its own corners so edges stay sharp.
        static void Quad(List<Vector3> v, List<Vector2> uv, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, System.Func<Vector3, Vector2> map)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            uv.Add(map(a)); uv.Add(map(b)); uv.Add(map(c)); uv.Add(map(d));
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }
    }
}
