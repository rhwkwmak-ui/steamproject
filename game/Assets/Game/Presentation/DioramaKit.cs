using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace LivingNation.Presentation
{
    // R30 HD-2D 3D Diorama Mesh & Material Kit:
    // Loads DioramaKit.bytes (KIT1 binary stream of 68 pixel-textured 3D models) and DioramaKit.png
    // (8x4 128px tiled material atlas) from Resources, caching immutable Unity Mesh instances and a
    // single shared URP DioramaSolid material for low draw-call overhead and crisp shadow casting.
    public sealed class DioramaKit : IDisposable
    {
        private const int MagicKit1 = 0x4B495431;
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>(72);
        private readonly Material solidMaterial;
        private readonly MaterialPropertyBlock propBlock = new MaterialPropertyBlock();

        public bool Available { get { return solidMaterial != null && meshes.Count > 0; } }
        public int ModelCount { get { return meshes.Count; } }

        public DioramaKit()
        {
            TextAsset asset = Resources.Load<TextAsset>("DioramaKit");
            Texture2D atlas = Resources.Load<Texture2D>("DioramaKit");
            Shader shader = Resources.Load<Shader>("DioramaSolid");
            if (asset == null || atlas == null || shader == null) return;

            solidMaterial = new Material(shader) { name = "DioramaSolidMat" };
            solidMaterial.SetTexture("_MainTex", atlas);
            LoadBinary(asset.bytes);
        }

        private void LoadBinary(byte[] data)
        {
            if (data == null || data.Length < 8) return;
            using (var ms = new MemoryStream(data, false))
            using (var br = new BinaryReader(ms, Encoding.UTF8))
            {
                int magic = br.ReadInt32();
                if (magic != MagicKit1) return;
                int count = br.ReadInt32();
                for (int m = 0; m < count; m++)
                {
                    int nameLen = br.ReadInt32();
                    string name = Encoding.UTF8.GetString(br.ReadBytes(nameLen));
                    int vCount = br.ReadInt32();
                    int iCount = br.ReadInt32();

                    var verts = new Vector3[vCount];
                    var norms = new Vector3[vCount];
                    var uv0 = new List<Vector3>(vCount);
                    var cols = new Color32[vCount];

                    for (int i = 0; i < vCount; i++)
                    {
                        float x = br.ReadSingle();
                        float y = br.ReadSingle();
                        float z = br.ReadSingle();
                        float nx = br.ReadSByte() / 127f;
                        float ny = br.ReadSByte() / 127f;
                        float nz = br.ReadSByte() / 127f;
                        byte mat = br.ReadByte();
                        float u = br.ReadInt16() / 1024f;
                        float v = br.ReadInt16() / 1024f;
                        byte r = br.ReadByte();
                        byte g = br.ReadByte();
                        byte b = br.ReadByte();
                        byte a = br.ReadByte();

                        verts[i] = new Vector3(x, y, z);
                        norms[i] = new Vector3(nx, ny, nz).normalized;
                        uv0.Add(new Vector3(u, v, mat));
                        cols[i] = new Color32(r, g, b, a);
                    }

                    var indices = new int[iCount];
                    for (int i = 0; i < iCount; i++) indices[i] = br.ReadUInt16();

                    var mesh = new Mesh
                    {
                        name = "Diorama_" + name,
                        indexFormat = vCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
                    };
                    mesh.SetVertices(verts);
                    mesh.SetNormals(norms);
                    mesh.SetUVs(0, uv0);
                    mesh.SetColors(cols);
                    mesh.SetTriangles(indices, 0);
                    mesh.RecalculateBounds();
                    meshes[name] = mesh;
                }
            }
        }

        public Mesh GetMesh(string modelName)
        {
            if (string.IsNullOrEmpty(modelName)) return null;
            Mesh mesh;
            return meshes.TryGetValue(modelName, out mesh) ? mesh : null;
        }

        public MeshRenderer Spawn(
            Transform parent,
            string objectName,
            string modelName,
            Vector3 localPos,
            float scale,
            float yawDegrees = 0f,
            bool castShadows = true)
        {
            Mesh mesh = GetMesh(modelName);
            if (mesh == null || solidMaterial == null) return null;
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yawDegrees, 0f);
            go.transform.localScale = Vector3.one * scale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = solidMaterial;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return mr;
        }

        public void SwapMesh(MeshRenderer renderer, string modelName)
        {
            if (renderer == null) return;
            Mesh mesh = GetMesh(modelName);
            if (mesh == null) return;
            MeshFilter mf = renderer.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != mesh) mf.sharedMesh = mesh;
        }

        public void SetStyle(MeshRenderer renderer, Color tint, float fade)
        {
            if (renderer == null) return;
            propBlock.Clear();
            propBlock.SetColor(ColorId, tint);
            propBlock.SetFloat(FadeId, Mathf.Clamp01(fade));
            renderer.SetPropertyBlock(propBlock);
        }

        public static string BuildingModel(string buildingId, int race, int seatTier = 3)
        {
            int r = Mathf.Clamp(race, 0, 3);
            int tier = Mathf.Clamp(seatTier, 1, 5);
            switch (buildingId)
            {
                case "town_center": return "seat" + r + "_" + tier;
                case "human_castle": return "seat0_" + tier;
                case "elf_castle": return "seat1_" + tier;
                case "druid_castle": return "seat2_" + tier;
                case "zerg_castle": return "seat3_" + tier;
                case "house": return "house" + r;
                case "storage": return "storage" + r;
                case "human_field": return "field";
                case "human_pigs": return "pen";
                case "elf_pool": return "pool";
                case "elf_orchard": return "orchard";
                case "druid_tree": return "druidtree";
                case "zerg_nutrient": return "nutrient";
                case "guild_market": return "guild_market";
                case "public_bath": return "public_bath";
                case "sun_garden": return "sun_garden";
                case "study_hall": return "study_hall";
                default: return null;
            }
        }

        public static float BuildingScale(string buildingId, int size)
        {
            if (size >= 3 || buildingId == "town_center" || buildingId.EndsWith("_castle", StringComparison.Ordinal))
                return 1.04f;
            if (size == 2) return 0.96f;
            return 0.65f;
        }

        public static string TreeModel(int cellX, int cellY, int race)
        {
            int mix = (cellX * 19349663) ^ (cellY * 73856093);
            int pick = ((mix ^ (mix >> 7)) & 7);
            if (race == 1 && pick == 0) return "blossom" + ((mix >> 3) & 1);
            if (pick <= 2) return "pine" + (pick % 3);
            if (pick == 7) return "blossom0";
            return "tree" + (pick & 3);
        }

        public static string RockModel(string resourceId, int cellX, int cellY)
        {
            if (resourceId == "gold") return "gold_vein";
            if (resourceId == "iron") return "ore";
            int mix = (cellX * 374761393) ^ (cellY * 668265263);
            return ((mix >> 4) & 1) == 0 ? "rock0" : "rock1";
        }

        public void Dispose()
        {
            foreach (Mesh mesh in meshes.Values) DestroySafe(mesh);
            meshes.Clear();
            DestroySafe(solidMaterial);
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
