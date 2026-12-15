using System.Collections.Generic;
using UnityEngine;

// 扇形（リングの一部）を頂点カラー付きで積み上げていく動的メッシュ。
public class RingMesh
{
    readonly List<Vector3> verts = new();
    readonly List<Color> cols = new();
    readonly List<int> tris = new();
    readonly bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
    public readonly Mesh Mesh;

    public RingMesh(string name)
    {
        Mesh = new Mesh { name = name };
        Mesh.MarkDynamic();
    }

    public void Clear()
    {
        verts.Clear();
        cols.Clear();
        tris.Clear();
    }

    // 半径 r0..r1、角度 a0..a1（ラジアン）の扇形を追加する。
    public void Arc(float r0, float r1, float a0, float a1, Color c, int segs = 6)
    {
        if (r1 <= r0 || a1 <= a0) return;
        if (linear) c = c.linear;
        int b = verts.Count;
        for (int i = 0; i <= segs; i++)
        {
            float a = Mathf.Lerp(a0, a1, i / (float)segs);
            var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
            verts.Add(d * r0);
            verts.Add(d * r1);
            cols.Add(c);
            cols.Add(c);
        }
        for (int i = 0; i < segs; i++)
        {
            int k = b + i * 2;
            tris.Add(k); tris.Add(k + 1); tris.Add(k + 3);
            tris.Add(k); tris.Add(k + 3); tris.Add(k + 2);
        }
    }

    public void Apply()
    {
        Mesh.Clear();
        Mesh.SetVertices(verts);
        Mesh.SetColors(cols);
        Mesh.SetTriangles(tris, 0);
        Mesh.RecalculateBounds();
    }
}
