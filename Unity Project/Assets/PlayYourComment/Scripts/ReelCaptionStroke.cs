#if UNITY_EDITOR
// Editor only (the reels): not part of the website build.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PlayYourComment
{
    /// <summary>A round, solid black edge round each letter (copies of it nudged all the way round)
    /// and a soft shadow under it all.</summary>
    public class ReelCaptionStroke : BaseMeshEffect
    {
        const float Width = 2.1f;   // CSS px
        const int Around = 20;
        static readonly List<UIVertex> s_In = new List<UIVertex>(), s_Out = new List<UIVertex>();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            s_In.Clear(); s_Out.Clear();
            vh.GetUIVertexStream(s_In);
            Copy(new Vector2(0f, -2.6f), Width + 1.0f, new Color32(0, 0, 0, 70)); // shadow
            for (int ring = 0; ring < 2; ring++)
            {
                float r = ring == 0 ? Width : Width * 0.5f;
                for (int i = 0; i < Around; i++)
                {
                    float a = (i + ring * 0.5f) / Around * Mathf.PI * 2f;
                    Copy(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, 0f, new Color32(0, 0, 0, 255));
                }
            }
            s_Out.AddRange(s_In);
            vh.Clear();
            vh.AddUIVertexTriangleStream(s_Out);
        }

        static void Copy(Vector2 offset, float spread, Color32 color)
        {
            int n = spread > 0f ? 12 : 1;
            for (int j = 0; j < n; j++)
            {
                Vector2 o = offset;
                if (spread > 0f) { float a = j / (float)n * Mathf.PI * 2f; o += new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * spread; }
                byte alpha = spread > 0f ? (byte)Mathf.Max(1, color.a / 4) : color.a;
                foreach (var v0 in s_In)
                {
                    var v = v0;
                    v.position += (Vector3)o;
                    v.color = new Color32(color.r, color.g, color.b, (byte)(alpha * v0.color.a / 255));
                    s_Out.Add(v);
                }
            }
        }
    }
}
#endif
