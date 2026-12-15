using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Tower.Unity.View
{
    internal sealed partial class DistrictRoofs
    {
        // Exported by harbor.py from the editable Blender kit. One indexed mesh per
        // module, shared by every lot. Append to the district's existing draw call.
        sealed class Module
        {
            public readonly Vector3[] local;
            public readonly Color32[] paint;
            public readonly byte[] finish;
            public readonly int[] indices;

            public Module(BinaryReader reader)
            {
                int count = reader.ReadUInt16();
                indices = new int[reader.ReadUInt16() * 3];
                local = new Vector3[count];
                paint = new Color32[count];
                finish = new byte[count];
                for (int i = 0; i < count; i++)
                {
                    local[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    paint[i] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), 255);
                    finish[i] = reader.ReadByte();
                }
                for (int i = 0; i < indices.Length; i++) indices[i] = reader.ReadUInt16();
            }
        }

        public Material[] QuayMaterials { get; private set; }
        readonly Dictionary<string, Module> modules = new();
        void ReadKit()
        {
            var wall = new Material(Resources.Load<Shader>("TowerHarborQuay")) { name = "Saltwater limestone" };
            wall.SetFloat("_PlanetRadius", radius);
            QuayMaterials = new[] { wall, wall, wall };
            var kit = Resources.Load<TextAsset>("HarborKit");
            using var r = new BinaryReader(new MemoryStream(kit.bytes));
            if (r.ReadUInt32() != 0x31524248) throw new InvalidDataException("Expected HarborKit HBR1");
            int count = r.ReadUInt16();
            for (int i = 0; i < count; i++) modules.Add(r.ReadString(), new Module(r));
        }

        static Color32 Paint(int c) => new((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);

        void Stamp(string name, float x, float z, float w, float depth, int variant = 0, float height = 1)
        {
            Site(x, z);
            if (w > 0) Shade(x, z, w, depth);
            var model = modules[name];
            var cloth = Paint(Cloth(variant));
            int start = points.Count;
            int mood = ((int)(x * 3 + z * 7) + variant + (alternate ? 1 : 0)) % 3;
            for (int i = 0; i < model.local.Length; i++)
            {
                var v = model.local[i];
                v.y *= height;
                int finish = model.finish[i];
                Color32 tint = model.paint[i];
                if (finish == 13) tint = cloth;
                if (finish == 9 && mood != 0)
                {
                    tint.r = (byte)(tint.r * (mood == 1 ? .93f : 1.025f));
                    tint.g = (byte)(tint.g * (mood == 1 ? .84f : 1.12f));
                }
                if (finish == 14 && alternate) tint.b = (byte)(tint.b * .92f);
                if (name == "Cargo" && variant == 1 && tint.g < 180) tint.g += 35;
                Vertex(v, tint, finish);
            }
            foreach (var index in model.indices) indices.Add(start + index);
        }

        // A small shared contact-occlusion map for each of the nine fixed layouts.
        // Neighbour rebuilds and rotations reuse it. Project in the tangent frame
        // so the shade also falls on the procedural lanes under the eaves.
        const int Pitch = 128, Size = Pitch * 3;
        readonly Texture2D shadeAtlas = new(Size, Size, TextureFormat.Alpha8, false, true)
            { name = "Harbor contact shadows", wrapMode = TextureWrapMode.Clamp };
        readonly byte[] shadePixels = new byte[Size * Size];
        readonly bool[] baked = new bool[9];
        int LayoutIndex => (type - 1) * 3 + (int)lot;
        int OffsetX => (int)lot * Pitch + 14;
        int OffsetZ => (type - 1) * Pitch + 14;

        void Shade(float x, float z, float w, float depth)
        {
            if (baked[LayoutIndex]) return;
            float halfW = w * .427f, halfD = depth * .427f;
            int maxX = Mathf.CeilToInt(x + halfW + 6), maxZ = Mathf.CeilToInt(z + halfD + 6);
            for (int j = Mathf.FloorToInt(z - halfD - 6); j <= maxZ; j++)
                for (int i = Mathf.FloorToInt(x - halfW - 6); i <= maxX; i++)
                {
                    float dx = Mathf.Max(0, Mathf.Abs(i + .5f - x) - halfW);
                    float dz = Mathf.Max(0, Mathf.Abs(j + .5f - z) - halfD);
                    float value = 1 - Mathf.SmoothStep(0, 1, Mathf.Sqrt(dx*dx + dz*dz) / 4.3f);
                    int index = (OffsetZ + j) * Size + OffsetX + i;
                    if (value * 255 > shadePixels[index]) shadePixels[index] = (byte)(255 * value);
                }
        }

        void CommitShade()
        {
            if (baked[LayoutIndex]) return;
            baked[LayoutIndex] = true;
            shadeAtlas.LoadRawTextureData(shadePixels);
            shadeAtlas.Apply(false, false);
        }
    }
}
