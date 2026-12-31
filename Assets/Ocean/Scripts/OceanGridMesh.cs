using UnityEngine;
using UnityEngine.Rendering;

/// 原点中心の分割グリッドを生成する。メッシュはシーンに保存せず毎回作る。
[ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class OceanGridMesh : MonoBehaviour
{
    [Min(10f)] public float size = 200f;
    [Range(16, 800)] public int segments = 400;
    [Tooltip("波の変位でカリングされないための余白(m)")] public float boundsMargin = 2f;

    Mesh mesh;
    bool dirty;

    void OnEnable() => Build();
    void OnValidate() => dirty = true;
    void Update() { if (dirty) Build(); }

    void OnDestroy()
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
    }

    void Build()
    {
        dirty = false;
        if (mesh == null) mesh = new Mesh { name = "OceanGrid", hideFlags = HideFlags.HideAndDontSave };
        mesh.Clear();
        mesh.indexFormat = IndexFormat.UInt32;

        int n = segments + 1;
        var vertices = new Vector3[n * n];
        var normals = new Vector3[n * n];
        var indices = new int[segments * segments * 6];

        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            int i = z * n + x;
            vertices[i] = new Vector3((x / (float)segments - 0.5f) * size, 0f, (z / (float)segments - 0.5f) * size);
            normals[i] = Vector3.up;
        }

        int t = 0;
        for (int z = 0; z < segments; z++)
        for (int x = 0; x < segments; x++)
        {
            int i = z * n + x;
            indices[t++] = i; indices[t++] = i + n; indices[t++] = i + 1;
            indices[t++] = i + 1; indices[t++] = i + n; indices[t++] = i + n + 1;
        }

        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.triangles = indices;
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(size + boundsMargin * 2, boundsMargin * 2, size + boundsMargin * 2));
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }
}
