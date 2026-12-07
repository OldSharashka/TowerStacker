using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tower.Unity.View
{
    internal readonly struct BuildingVertex
    {
        public readonly Vector3 Position, Normal;
        public readonly Vector4 Tangent;
        public readonly Vector2 UV;

        public BuildingVertex(Vector3 position, Vector3 normal, Vector4 tangent, Vector2 uv)
        {
            Position = position; Normal = normal; Tangent = tangent; UV = uv;
        }

        public static BuildingVertex Lerp(BuildingVertex a, BuildingVertex b, float t) =>
            new BuildingVertex(Vector3.LerpUnclamped(a.Position,b.Position,t),
                Vector3.LerpUnclamped(a.Normal,b.Normal,t), Vector4.LerpUnclamped(a.Tangent,b.Tangent,t),
                Vector2.LerpUnclamped(a.UV,b.UV,t));
    }

    internal static class BuildingMaterialSplit
    {
        public static Mesh CreateMesh(BuildingVertex[] vertices,int[] triangles,int[] types,
            Func<Vector3,Vector3> project)
        {
            int common = 0;
            bool mixed = false;
            foreach (int type in types)
            {
                if (type == 0) continue;
                mixed |= common != 0 && common != type;
                common = type;
            }

            var result = new List<BuildingVertex>();
            var batches = new[] { new List<int>(), new List<int>(), new List<int>() };
            if (!mixed)
            {
                result.AddRange(vertices);
                batches[common-1].AddRange(triangles);
            }
            else
            {
                var input = new List<BuildingVertex>(6);
                var temp = new List<BuildingVertex>(6);
                for (int i = 0; i < triangles.Length; i += 3)
                for (int quadrant = 0; quadrant < 4; quadrant++)
                {
                    input.Clear();
                    input.Add(vertices[triangles[i]]);
                    input.Add(vertices[triangles[i+1]]);
                    input.Add(vertices[triangles[i+2]]);
                    Clip(input,temp,0,quadrant >= 2);
                    Clip(temp,input,2,quadrant == 1 || quadrant == 2);
                    if (input.Count < 3) continue;
                    int type = types[quadrant] > 0 ? types[quadrant] : common;
                    var target = batches[type-1];
                    int first = result.Count;
                    result.AddRange(input);
                    for (int k = 1; k < input.Count - 1; k++)
                    {
                        target.Add(first); target.Add(first+k); target.Add(first+k+1);
                    }
                }
            }

            var positions = new List<Vector3>(result.Count);
            var normals = new List<Vector3>(result.Count);
            var tangents = new List<Vector4>(result.Count);
            var uvs = new List<Vector2>(result.Count);
            var quadrants = new List<Vector2>(result.Count);
            foreach (var vertex in result)
            {
                Vector3 p = project(vertex.Position);
                const float delta = .001f;
                Vector3 right = (project(vertex.Position + Vector3.right*delta) - p).normalized;
                Vector3 up = (project(vertex.Position + Vector3.up*delta) - p).normalized;
                Vector3 forward = (project(vertex.Position + Vector3.forward*delta) - p).normalized;
                positions.Add(p);
                normals.Add((right*vertex.Normal.x + up*vertex.Normal.y + forward*vertex.Normal.z).normalized);
                var tangent = (right*vertex.Tangent.x + up*vertex.Tangent.y + forward*vertex.Tangent.z).normalized;
                tangents.Add(new Vector4(tangent.x,tangent.y,tangent.z,vertex.Tangent.w));
                uvs.Add(vertex.UV);
                quadrants.Add(new Vector2(vertex.Position.x, vertex.Position.z));
            }
            var mesh = new Mesh {name = "Deformed Building Module"};
            if (result.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            mesh.SetUVs(0,uvs);
            mesh.SetUVs(1,quadrants);
            mesh.subMeshCount = batches.Length;
            for (int i = 0; i < batches.Length; i++) mesh.SetTriangles(batches[i],i,false);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void Clip(List<BuildingVertex> input,List<BuildingVertex> output,int axis,bool greater)
        {
            output.Clear();
            for (int i = 0; i < input.Count; i++)
            {
                var a = input[i];
                var b = input[(i+1)%input.Count];
                float da = a.Position[axis] - .5f;
                float db = b.Position[axis] - .5f;
                bool insideA = greater ? da >= 0 : da <= 0;
                bool insideB = greater ? db >= 0 : db <= 0;
                if (insideA) output.Add(a);
                if (insideA != insideB) output.Add(BuildingVertex.Lerp(a,b,da/(da-db)));
            }
        }
    }
}
