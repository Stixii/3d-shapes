using System.Collections.Generic;
using UnityEngine;

public class CircleMesh : MonoBehaviour
{
    [SerializeField] private Material lineMat;
    [SerializeField] private Vector3 position = Vector3.zero;
    [SerializeField] private float scale = 1;
    [SerializeField] private float xRotation = 0;
    [SerializeField] private float yRotation = 0;

    [Range(3, 32)] [SerializeField] private int latitudeSegments = 8;
    [Range(3, 64)] [SerializeField] private int longitudeSegments = 16;
    [SerializeField] private bool hideBackLines = true;

    [Range(1, 500)] [SerializeField] private float focalLength = 20f;

    private Mesh mesh;
    private Vector3[] verts;
    private readonly List<int> edgePairs = new();     //every edge, built once per settings change
    private readonly List<int> visibleEdges = new();  //edges drawn this frame
    private readonly List<Vector3> actualPosition = new();
    private float[] depths;

    private int builtLat = -1;
    private int builtLon = -1;

    #region Unity Functions

    private void Awake()
    {
        mesh = new Mesh();
        gameObject.AddComponent<MeshFilter>().mesh = mesh;
        gameObject.AddComponent<MeshRenderer>().material = lineMat;
    }

    private void LateUpdate()
    {
        if (latitudeSegments != builtLat || longitudeSegments != builtLon)
            BuildSphere();

        actualPosition.Clear();
        for (int i = 0; i < verts.Length; i++)
        {
            var p = Project(verts[i], out depths[i]);
            actualPosition.Add(p);
        }

        mesh.vertices = actualPosition.ToArray();

        visibleEdges.Clear();
        for (int i = 0; i < edgePairs.Count; i += 2)
        {
            var a = edgePairs[i];
            var b = edgePairs[i + 1];

            //larger z = farther away, so the front hemisphere is z < position.z
            if (hideBackLines && (depths[a] + depths[b]) * 0.5f > position.z) continue;

            visibleEdges.Add(a);
            visibleEdges.Add(b);
        }

        mesh.SetIndices(visibleEdges, MeshTopology.Lines, 0);
        mesh.RecalculateBounds();
    }

    #endregion

    #region Helper

    private void BuildSphere()
    {
        builtLat = latitudeSegments;
        builtLon = longitudeSegments;

        int rings = latitudeSegments - 1;

        //0 = top pole, 1 = bottom pole, then ring vertices
        verts = new Vector3[2 + rings * longitudeSegments];
        depths = new float[verts.Length];
        verts[0] = new Vector3(0, 1, 0);
        verts[1] = new Vector3(0, -1, 0);

        for (int r = 1; r <= rings; r++)
        {
            var theta = r * Mathf.PI / latitudeSegments;
            var y = Mathf.Cos(theta);
            var radius = Mathf.Sin(theta);

            for (int j = 0; j < longitudeSegments; j++)
            {
                var phi = j * Mathf.PI * 2f / longitudeSegments;
                verts[RingIndex(r, j)] = new Vector3(radius * Mathf.Cos(phi), y, radius * Mathf.Sin(phi));
            }
        }

        edgePairs.Clear();

        //latitude rings (closed loops) X axis
        for (int r = 1; r <= rings; r++)
        {
            for (int j = 0; j < longitudeSegments; j++)
            {
                edgePairs.Add(RingIndex(r, j));
                edgePairs.Add(RingIndex(r, (j + 1) % longitudeSegments));
            }
        }

        //longitude meridians (pole to pole) Y axis
        for (int j = 0; j < longitudeSegments; j++)
        {
            edgePairs.Add(0);
            edgePairs.Add(RingIndex(1, j));

            for (int r = 1; r < rings; r++)
            {
                edgePairs.Add(RingIndex(r, j));
                edgePairs.Add(RingIndex(r + 1, j));
            }

            edgePairs.Add(RingIndex(rings, j));
            edgePairs.Add(1);
        }

        mesh.Clear();
    }

    //ring r (1-based) and column j to vertex index
    private int RingIndex(int r, int j)
    {
        return 2 + (r - 1) * longitudeSegments + j;
    }

    private Vector2 Project(Vector3 point, out float depth)
    {
        point *= .5f;

        //rotate X axis
        var cx = Mathf.Cos(xRotation * Mathf.Deg2Rad);
        var sx = Mathf.Sin(xRotation * Mathf.Deg2Rad);
        var yR = point.y * cx - point.z * sx;
        var zR = point.y * sx + point.z * cx;
        point = new Vector3(point.x, yR, zR);

        //rotate Y axis
        var cy = Mathf.Cos(yRotation * Mathf.Deg2Rad);
        var sy = Mathf.Sin(yRotation * Mathf.Deg2Rad);
        var xRot = point.x * cy - point.z * sy;
        var zRot = point.x * sy + point.z * cy;
        point = new Vector3(xRot, point.y, zRot);

        point += position;
        depth = point.z;

        //camera perspective
        var p = focalLength / (focalLength + point.z);

        return new Vector2(point.x, point.y) * scale * p;
    }

    #endregion
}