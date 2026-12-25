using UnityEngine;
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
#endif

// Edit in Prefab Mode and use Rebuild Railing to update the shared baked meshes.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class StairRailing : MonoBehaviour
{
    [Header("Flight dimensions in local units")]
    public bool bottomFlight;
    public bool openOuterEdge;
    [Min(2)] public float run = 13.4f;
    [Min(0)] public float rise = 10.94f;
    [Min(1)] public float width = 7.87f;
    [Min(0)] public float landingReturn = 0.65f;
    [Min(1.5f)] public float height = 3.45f;
    [Min(0.32f)] public float spacing = 0.65f;
    [Min(0.02f)] public float balusterRadius = 0.052f;
    [Min(0.06f)] public float handrailRadius = 0.13f;

    public Material iron;
    public Material wood;
    public Material rust;

#if UNITY_EDITOR
    [ContextMenu("Rebuild Railing")]
    public void Rebuild()
    {
        var filter = GetComponent<MeshFilter>();
        var barrier = GetComponent<MeshCollider>();
        if (!filter.sharedMesh || !barrier.sharedMesh || !iron || !wood || !rust)
        {
            Debug.LogError("Assign the railing mesh, collider mesh and all three materials before rebuilding.", this);
            return;
        }

        var detail = new Geometry(3);
        var solid = new Geometry(1);
        float half = run * 0.5f;
        float edge = width * 0.5f - 0.4f;
        // The top tread is deeper than the others. Level off at its nosing.
        Vector3 foot = new Vector3(-half + 0.3f, 0, edge);
        Vector3 head = new Vector3(half - 1.06f, rise, edge);
        Vector3 lower = new Vector3(-half - landingReturn, 0, edge);
        Vector3 upper = new Vector3(half + landingReturn, rise, edge);
        if (bottomFlight)
            Panel(detail, solid, foot - Vector3.forward * (edge * 2), foot);
        else
            Panel(detail, solid, lower, foot);
        Panel(detail, solid, foot, head);
        Panel(detail, solid, head, upper);
        // Each flight supplies half the flat turn around the stairwell.
        foreach (Vector3 corner in bottomFlight ? new[] { upper } : new[] { lower, upper })
        {
            Vector3 end = corner + Vector3.forward * 0.4f;
            Rails(detail, corner, end);
            solid.Barrier(corner, end, height);
        }

        // The top flight extends above the outer wall and needs a second guard.
        foot.z = head.z = -edge;
        Vector3 wallEnd = new Vector3(half, rise, -edge);
        if (openOuterEdge)
        {
            Panel(detail, solid, foot, head);
            Panel(detail, solid, head, wallEnd);
        }
        else
        {
            WallRail(detail, solid, foot, head);
            detail.Rod(head + Vector3.up * height, wallEnd + Vector3.up * height, handrailRadius, 1, 10);
            solid.Barrier(head, wallEnd, height);
        }

        detail.Bake(filter.sharedMesh);
        Mesh collision = barrier.sharedMesh;
        barrier.sharedMesh = null;
        solid.Bake(collision);
        barrier.sharedMesh = collision;
        GetComponent<MeshRenderer>().sharedMaterials = new[] { iron, wood, rust };
        EditorUtility.SetDirty(GetComponent<MeshRenderer>());
        AssetDatabase.SaveAssets();
    }

    void WallRail(Geometry detail, Geometry solid, Vector3 foot, Vector3 head)
    {
        Vector3 up = Vector3.up * height;
        detail.Rod(foot + up, head + up, handrailRadius, 1, 10);
        solid.Barrier(foot, head, height);
        for (int i = 0; i <= 5; i++)
        {
            Vector3 p = Vector3.Lerp(foot, head, i / 5f) + up;
            Vector3 elbow = p - Vector3.up * 0.42f;
            detail.Rod(p, elbow, 0.055f);
            detail.Rod(elbow, elbow + Vector3.back * 0.82f, 0.055f);
        }
    }

    void Rails(Geometry mesh, Vector3 a, Vector3 b)
    {
        Vector3 top = Vector3.up * height;
        mesh.Rod(a + top, b + top, handrailRadius, 1, 10);
        mesh.Rod(a + top * 0.95f, b + top * 0.95f, 0.082f);
        mesh.Rod(a + top * 0.14f, b + top * 0.14f, 0.067f);
    }

    void Panel(Geometry mesh, Geometry solid, Vector3 a, Vector3 b)
    {
        Rails(mesh, a, b);
        solid.Barrier(a, b, height);
        int count = Mathf.Max(1, Mathf.RoundToInt(Vector3.ProjectOnPlane(b - a, Vector3.up).magnitude / spacing));
        Vector3 step = (b - a) / count;
        Vector3 up = Vector3.up;
        for (int i = 0; i <= count; i++)
        {
            Vector3 p = a + step * i;
            bool post = i == 0 || i == count;
            // Shared junction posts belong to the level landing panels.
            if (!post || a.y == b.y || (openOuterEdge && a.z < 0 && i == 0))
            {
                float r = balusterRadius * (post ? 2.2f : 1f);
                mesh.Rod(p - up * 0.57f, p + up * (height + (post ? 0.13f : -0.13f)), r, 0, post ? 8 : 5);
                Vector3 collar = p + up * height * 0.52f;
                mesh.Rod(collar - up * 0.09f, collar + up * 0.09f, r * 1.48f);
                mesh.Rod(collar, collar + up * 0.048f, r * 1.95f, 2);
                if (post)
                {
                    mesh.Rod(p, p + up * 0.24f, r * 1.38f, 0, 8);
                    mesh.Rod(p + up * (height + 0.1f), p + up * (height + 0.2f), r * 1.35f, 1, 8);
                }
            }

            if (i == count) break;
            // Semicircular iron tracery, sheared to follow the pitch of the rail.
            Vector3 previous = p + up * (height - 0.62f);
            for (int j = 1; j <= 6; j++)
            {
                float angle = Mathf.PI * j / 6;
                Vector3 next = p + step * (0.5f - Mathf.Cos(angle) * 0.5f)
                    + up * (height - 0.62f + Mathf.Sin(angle) * 0.38f);
                mesh.Rod(previous, next + (next - previous).normalized * 0.016f, balusterRadius * 0.68f, 0, 4, false);
                previous = next;
            }
        }
    }

    // All geometry is built in the editor. No per-baluster objects or runtime mesh work.
    class Geometry
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int>[] indices;

        public Geometry(int groups)
        {
            indices = new List<int>[groups];
            for (int i = 0; i < groups; i++) indices[i] = new List<int>();
        }

        public void Rod(Vector3 a, Vector3 b, float radius, int material = 0, int sides = 6, bool caps = true)
        {
            Vector3 axis = (b - a).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.z) > 0.9f ? Vector3.up : Vector3.forward);
            u.Normalize();
            Vector3 v = Vector3.Cross(axis, u);
            int start = vertices.Count;
            float length = Vector3.Distance(a, b);
            for (int i = 0; i < sides; i++)
            {
                float angle = 2 * Mathf.PI * i / sides;
                Vector3 offset = radius * (u * Mathf.Cos(angle) + v * Mathf.Sin(angle));
                vertices.Add(a + offset);
                vertices.Add(b + offset);
                uv.Add(new Vector2(0, (float)i / sides));
                uv.Add(new Vector2(length * 0.35f, (float)i / sides));
            }
            Join(start, sides, material, caps);
        }

        public void Barrier(Vector3 a, Vector3 b, float height)
        {
            Vector3 side = Vector3.Cross(Vector3.up, b - a).normalized * 0.12f;
            int start = vertices.Count;
            foreach (Vector3 offset in new[] { side - Vector3.up * 0.55f, side + Vector3.up * height,
                         -side + Vector3.up * height, -side - Vector3.up * 0.55f })
            {
                vertices.Add(a + offset);
                vertices.Add(b + offset);
            }
            Join(start, 4, 0, true);
        }

        void Join(int start, int sides, int material, bool caps)
        {
            var t = indices[material];
            for (int i = 0; i < sides; i++)
            {
                int a = start + i * 2;
                int b = start + (i + 1) % sides * 2;
                t.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 });
                if (caps && i > 0 && i < sides - 1)
                    t.AddRange(new[] { start, b, a, start + 1, a + 1, b + 1 });
            }
        }

        public void Bake(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.subMeshCount = indices.Length;
            for (int i = 0; i < indices.Length; i++) mesh.SetTriangles(indices[i], i);
            if (uv.Count > 0)
            {
                mesh.SetUVs(0, uv);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
            }
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
        }
    }
#endif
}

