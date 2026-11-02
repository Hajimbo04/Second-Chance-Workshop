// using System.Collections.Generic;
// using UnityEngine;

// /// <summary>
// /// Precomputes smoothed vertex normals in tangent space to eliminate inverted-hull outline tears/gaps on hard-surface edges.
// /// </summary>
// public static class MeshNormalSmoother
// {
//     private static readonly Dictionary<Mesh, Mesh> smoothedMeshCache = new Dictionary<Mesh, Mesh>();

//     public static Mesh GetSmoothedMesh(Mesh originalMesh)
//     {
//         if (originalMesh == null) return null;

//         if (smoothedMeshCache.TryGetValue(originalMesh, out Mesh cached))
//         {
//             if (cached != null) return cached;
//         }

//         Mesh smoothMesh = Object.Instantiate(originalMesh);
//         smoothMesh.name = originalMesh.name + "_SmoothNormals";

//         Vector3[] vertices = originalMesh.vertices;
//         Vector3[] normals = originalMesh.normals;

//         if (normals == null || normals.Length == 0)
//         {
//             originalMesh.RecalculateNormals();
//             normals = originalMesh.normals;
//         }

//         // Group normals by vertex position
//         Dictionary<Vector3, Vector3> normalByPosition = new Dictionary<Vector3, Vector3>(new ApproxVectorComparer());

//         for (int i = 0; i < vertices.Length; i++)
//         {
//             Vector3 v = vertices[i];
//             if (normalByPosition.TryGetValue(v, out Vector3 sum))
//             {
//                 normalByPosition[v] = sum + normals[i];
//             }
//             else
//             {
//                 normalByPosition[v] = normals[i];
//             }
//         }

//         // Write the averaged normals into UV2 / Tangents
//         Vector4[] smoothedTangents = new Vector4[vertices.Length];
//         for (int i = 0; i < vertices.Length; i++)
//         {
//             Vector3 smoothNormal = normalByPosition[vertices[i]].normalized;
//             smoothedTangents[i] = new Vector4(smoothNormal.x, smoothNormal.y, smoothNormal.z, 0f);
//         }

//         smoothMesh.tangents = smoothedTangents;
//         smoothedMeshCache[originalMesh] = smoothMesh;

//         return smoothMesh;
//     }

//     private class ApproxVectorComparer : IEqualityComparer<Vector3>
//     {
//         public bool Equals(Vector3 a, Vector3 b)
//         {
//             return (a - b).sqrMagnitude < 0.000001f;
//         }

//         public int GetHashCode(Vector3 obj)
//         {
//             // Quantize to ~0.001 precision
//             int x = Mathf.RoundToInt(obj.x * 1000f);
//             int y = Mathf.RoundToInt(obj.y * 1000f);
//             int z = Mathf.RoundToInt(obj.z * 1000f);
//             return x.GetHashCode() ^ (y.GetHashCode() << 2) ^ (z.GetHashCode() >> 2);
//         }
//     }
// }