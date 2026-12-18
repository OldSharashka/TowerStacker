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
            public readonly float top;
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
                    top = Mathf.Max(top, local[i].y);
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
            if (proposedCell < 0 && w > 0) Shade(x, z, w, depth);
            var model = modules[name];
            ActionTag role = name switch
            {
                "Workshop" or "Funnel" when secondHall => ActionTag.SecondHall,
                "Lantern" => ActionTag.Tower,
                "Apartment" or "Store" => ActionTag.Shop,
                "Stall" => ActionTag.Stall,
                "Orchard" when type == 2 => ActionTag.Tree,
                "Glasshouse" => ActionTag.Glass,
                "Cistern" or "Cargo" or "Orchard" or "Shed" => ActionTag.Fixture,
                _ => ActionTag.Static
            };
            if (proposedCell < 0 && name == "Funnel")
            {
                Vector3 lip = up * (Floor + model.top * height * Level);
                if (secondHall) secondStacks[cell] = lip;
                else chimneys[cell] = lip;
            }

            // One phase per module. Place the shops in two bands around the actual tower.
            byte phase = 255;
            if (role == ActionTag.Shop || role == ActionTag.Stall)
            {
                Vector2 tower = lot switch
                {
                    Lot.Centre => new Vector2(47.5f,42),
                    Lot.Edge => new Vector2(53.5f,37),
                    _ => new Vector2(54.5f,35)
                };
                float distance = Vector2.Distance(new Vector2(x,z), tower);
                phase = Phase(Mathf.InverseLerp(15, lot == Lot.Centre ? 56 : 44, distance));
            }
            else if (role == ActionTag.Tree || role == ActionTag.Glass)
                phase = Phase(Mathf.InverseLerp(8, 88, x));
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
                tint.a = phase;
                Vertex(v, tint, finish, role);
            }
            foreach (var index in model.indices) indices.Add(start + index);
            if (role == ActionTag.Tower && proposedCell < 0) Pennant(model.top * height);
        }

        // Grow from the actual brass finial. Keep the mast and linen in the roof draw call.
        void Pennant(float top)
        {
            Vector3 breeze = new(.8f, .28f, -.56f);
            Vector2 wind = new(Vector3.Dot(breeze, right), Vector3.Dot(breeze, forward));
            if (wind.sqrMagnitude < .04f) wind = Vector2.right;
            wind.Normalize();
            Vector3 along = new(wind.x, 0, wind.y);
            Vector3 across = new(-wind.y, 0, wind.x);
            Color32 brass = Paint(0xD99144);
            void Strip(int start)
            {
                indices.Add(start); indices.Add(start+1); indices.Add(start+2);
                indices.Add(start+2); indices.Add(start+1); indices.Add(start+3);
            }
            void Spar(Vector3 axis)
            {
                int mast = points.Count;
                Vertex(Vector3.up*(top-1) - axis*.43f, brass, 15);
                Vertex(Vector3.up*(top-1) + axis*.43f, brass, 15);
                Vertex(Vector3.up*(top+11) - axis*.35f, brass, 15);
                Vertex(Vector3.up*(top+11) + axis*.35f, brass, 15);
                Strip(mast);
            }
            Spar(along);
            Spar(across);
            for (int i = 0; i < 6; i++)
            {
                int start = points.Count;
                var tint = Paint(i == 1 ? 0xFFF1CD : alternate ? 0xF39A32 : 0xF4573C);
                for (int j = i; j <= i+1; j++)
                {
                    float t = j/6f;
                    tint.a = Phase(t);
                    var p = along*(14*t) + across*(1.4f*Mathf.Sin(t*Mathf.PI)) + Vector3.up*(top+6.5f-1.1f*t);
                    Vertex(p-Vector3.up*(4f-3.5f*t), tint, 13, ActionTag.Pennant);
                    Vertex(p+Vector3.up*(4f-3.5f*t), tint, 13, ActionTag.Pennant);
                }
                Strip(start);
            }
        }

        // A small shared contact-occlusion map for each of the eighteen fixed layouts.
        // Neighbour rebuilds and rotations reuse it. Project in the tangent frame
        // so the shade also falls on the procedural lanes under the eaves.
        const int Pitch = 128, Size = Pitch * 3, AtlasHeight = Size * 2;
        readonly Texture2D shadeAtlas = new(Size, AtlasHeight, TextureFormat.RGBA32, false, true)
            { name = "Harbor contact shadows", wrapMode = TextureWrapMode.Clamp };
        readonly Color32[] shadePixels = new Color32[Size * AtlasHeight];
        readonly bool[] baked = new bool[18];
        int AtlasRow => type - 1 + (secondPlan ? 3 : 0);
        int LayoutIndex => AtlasRow * 3 + (int)lot;
        int OffsetX => (int)lot * Pitch + 14;
        int OffsetZ => AtlasRow * Pitch + 14;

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
                    if (value * 255 > shadePixels[index].a) shadePixels[index].a = (byte)(255 * value);
                }
        }

        // Built into the same mesh as the street. The spare RGB channels of the
        // contact atlas store falloff, ignition order and lamp colour respectively.
        void Pool(float x, float z, float reach, byte order, byte green)
        {
            if (baked[LayoutIndex]) return;
            int extent = Mathf.CeilToInt(reach);
            int cx = Mathf.FloorToInt(x), cz = Mathf.FloorToInt(z);
            for (int j = cz - extent; j <= cz + extent; j++)
            for (int i = cx - extent; i <= cx + extent; i++)
            {
                float dx = i + .5f - x, dz = j + .5f - z;
                float d = Mathf.Clamp01(1 - (dx*dx + dz*dz) / (reach*reach));
                int pixel = (j + OffsetZ) * Size + i + OffsetX;
                byte strength = (byte)(255 * d * d);
                if (strength <= shadePixels[pixel].r) continue;
                shadePixels[pixel] = new Color32(strength, order, green, shadePixels[pixel].a);
            }
        }

        // A compact post with a faceted glass shade. The market version hangs
        // directly under the canopy, so there is no second support.
        void Lamp(float x, float z, float height, byte order, bool hanging = false)
        {
            if (proposedCell >= 0) return;
            Site(x, z);
            bool farm = type == 2;
            Pool(x, z, hanging ? 6f : 9.5f, order, farm ? (byte)255 : (byte)0);
            float size = hanging ? .97f : farm ? 1.14f : 1.32f;
            void Ring(float y, float width, int surface)
            {
                var color = new Color32(63, 62, 58, order);
                for (int i = 0; i < 4; i++)
                {
                    float dx = i == 0 || i == 3 ? -width : width;
                    float dz = i < 2 ? -width : width;
                    Vertex(new Vector3(dx, y, dz), color, surface);
                }
            }

            void Band(float y, float w, float end, float top, int surface)
            {
                int first = points.Count;
                Ring(y, w, surface);
                Ring(end, top, surface);
                for (int i = 0; i < 4; i++)
                {
                    int a = first + i, b = first + ((i+1) & 3);
                    indices.Add(a); indices.Add(b); indices.Add(b+4);
                    if (top == 0) continue;
                    indices.Add(a); indices.Add(b+4); indices.Add(a+4);
                }
            }
            if (!hanging)
            {
                Band(-.65f, .43f, height, .32f, 19);
                Band(height-.42f, .38f, height, size*.82f, 19);
            }
            int glass = hanging ? 18 : farm ? 17 : 16;
            Band(height, size*.78f, height+size*1.18f, size, glass);
            Band(height+size*1.18f, size, height+size*1.61f, 0, glass);
        }

        void DistrictLamps()
        {
            // Stay on the banks of the irrigation lanes (see Mouth and Beds).
            if (type == 2)
            {
                if (lot == Lot.Centre)
                {
                    Lamp(31, 40, 4.6f, 46); Lamp(46.5f, 63, 4.6f, 170);
                    Lamp(71, 48, 4.6f, 128); Lamp(67, 77, 4.6f, 83);
                }
                else if (lot == Lot.Edge)
                {
                    Lamp(41, 54, 4.6f, 48); Lamp(60, 54, 4.6f, 173);
                    Lamp(46.2f, 65, 4.6f, 117);
                }
                else
                {
                    Lamp(41, 66.8f, 4.6f, 74); Lamp(58.5f, 59, 4.6f, 144);
                }
            }
            else if (type == 3)
            {
                if (lot == Lot.Centre)
                {
                    Lamp(33, 25, 6, 176); Lamp(24, 57, 6, 51);
                    Lamp(61, 56, 6, 163); Lamp(86, 57, 6, 93);
                }
                else if (lot == Lot.Edge)
                {
                    Lamp(42, 52, 6, 67); Lamp(67, 54, 6, 139); Lamp(27, 60, 6, 197);
                }
                else
                {
                    Lamp(37, 55.7f, 6, 157); Lamp(62, 56, 6, 61);
                }
            }
        }

        void CommitShade()
        {
            if (baked[LayoutIndex]) return;
            baked[LayoutIndex] = true;
            shadeAtlas.SetPixels32(shadePixels);
            shadeAtlas.Apply(false, false);
        }
    }
}
