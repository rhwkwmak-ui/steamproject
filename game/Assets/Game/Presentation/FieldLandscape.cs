using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;
using UnityEngine;

namespace LivingNation.Presentation
{
    // HD-2D diorama ground (R03): a real 3D height field on the XZ plane (IsoProjection.MapToGround),
    // lit by the sun with shadows. Passable land stays at height 0 so picking and sprites stand on
    // y = 0; impassable rock gathers into rounded massifs, water sits slightly below its banks, and
    // the map edge drops into earthen cliff skirts so the city reads as a miniature block.
    internal sealed class FieldLandscape : IDisposable
    {
        private const float BaseDepth = 1.6f;
        private readonly Mesh ground;
        private readonly Material surface;
        private readonly Texture2D biomes;
        private readonly Texture2D tiles;

        internal FieldLandscape(Transform root, GridMap map, Cell[] capitals=null)
        {
            var shader = Resources.Load<Shader>("HighlandField");
            if (!shader) throw new InvalidOperationException("HighlandField shader missing.");
            surface = new Material(shader);
            int w = map.Width, h = map.Height;
            biomes = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            biomes.wrapMode = TextureWrapMode.Clamp;
            biomes.filterMode = FilterMode.Bilinear;
            var samples = new Color32[w*h];
            var rock = new float[w*h];
            var wet = new float[w*h];
            for (int y=0; y<h; y++)
                for (int x=0; x<w; x++)
                {
                    string id = map.TerrainAt(new Cell(x,y)).Id;
                    byte border=0;
                    if(capitals!=null && id!="sea" && id!="water"){
                        float nearest=float.MaxValue,second=float.MaxValue;
                        foreach(var c in capitals){
                            float d=Mathf.Sqrt((c.X-x)*(c.X-x)+(c.Y-y)*(c.Y-y));
                            if(d<nearest){second=nearest;nearest=d;}
                            else if(d<second)second=d;
                        }
                        border=(byte)(255*Mathf.Clamp01(1-(second-nearest)*1.6f));
                    }
                    samples[x+y*w] = new Color32((byte)(id=="sea"?255:id=="water"?165:0),
                        (byte)(id=="desert"?255:0), (byte)(id=="rock"?255:0), border);
                    rock[x+y*w] = id=="rock" ? 1f : 0f;
                    wet[x+y*w] = id=="sea"||id=="water" ? 1f : 0f;
                }
            biomes.SetPixels32(samples);
            biomes.Apply(false, true);
            surface.SetTexture("_Biomes", biomes);
            surface.SetVector("_Extent", new Vector4(w,h,0,0));
            tiles = SpriteFactory.GroundAtlas();
            if (tiles != null) { surface.SetTexture("_Ground", tiles); surface.SetFloat("_UseGround", 1f); }

            // Height samples on a half-cell lattice. A vertex rises only when every cell touching it
            // is rock (passable cells keep flat corners), scaled by how deep it sits in the massif.
            int columns = w*2+1, rows = h*2+1;
            var heights = new float[columns*rows];
            for (int y=0; y<rows; y++)
                for (int x=0; x<columns; x++)
                {
                    int i0=Mathf.Max(0,(x-1)/2), i1=Mathf.Min(w-1,x/2), j0=Mathf.Max(0,(y-1)/2), j1=Mathf.Min(h-1,y/2);
                    bool allRock=true, allWet=true;
                    for (int j=j0;j<=j1;j++) for (int i=i0;i<=i1;i++) { if (rock[i+j*w]<.5f) allRock=false; if (wet[i+j*w]<.5f) allWet=false; }
                    float mx=x*.5f, my=y*.5f, z=0;
                    if (allRock)
                    {
                        float depth = Mathf.Min(4f, Depth(rock,w,h,mx,my));
                        float lump = Mathf.PerlinNoise(mx*.43f+3.1f,my*.47f+7.7f);
                        z = (.05f + .13f*depth) * (.7f + .6f*lump);
                    }
                    else if (allWet) z = -.09f;
                    heights[x+y*columns]=z;
                }

            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var normals = new List<Vector3>();
            var indices = new List<int>();
            Func<int,int,Vector3> point = (x,y) => { Vector3 g = IsoProjection.MapToGround(x*.5f, y*.5f); g.y = heights[x+y*columns]; return g; };
            Action<Vector3,Vector3,Vector3> triangle = (a,b,c) => {
                Vector3 n = Vector3.Cross(b-a, c-a).normalized;
                if (n.y < 0) { n = -n; Vector3 t=b; b=c; c=t; }
                foreach (var v in new[]{a,b,c})
                {
                    indices.Add(vertices.Count); vertices.Add(v); normals.Add(n);
                    Vector2 m = IsoProjection.GroundToMap(v); uv.Add(m);
                }
            };
            for(int y=0; y<rows-1; y++)
                for(int x=0; x<columns-1; x++)
                {
                    Vector3 a=point(x,y), b=point(x+1,y), c=point(x,y+1), d=point(x+1,y+1);
                    if(((x+y)&1)==0){triangle(a,c,d);triangle(a,d,b);}
                    else{triangle(a,c,b);triangle(b,c,d);}
                }
            // Earthen skirt around the whole block (normals face outward, uv.y carries the depth).
            Action<Vector3,Vector3,Vector3> wall = (top0, top1, outward) => {
                Vector3 bottom0 = new Vector3(top0.x, -BaseDepth, top0.z), bottom1 = new Vector3(top1.x, -BaseDepth, top1.z);
                foreach (var v in new[]{top0, bottom0, top1, top1, bottom0, bottom1})
                {
                    indices.Add(vertices.Count); vertices.Add(v); normals.Add(outward);
                    Vector2 m = IsoProjection.GroundToMap(v); uv.Add(new Vector2(m.x + m.y, -v.y - 50f));
                }
            };
            for (int x=0; x<columns-1; x++) { wall(point(x,0), point(x+1,0), Vector3.back); wall(point(x+1,rows-1), point(x,rows-1), Vector3.forward); }
            for (int y=0; y<rows-1; y++) { wall(point(0,y+1), point(0,y), Vector3.left); wall(point(columns-1,y), point(columns-1,y+1), Vector3.right); }

            ground=new Mesh {name="Diorama terrain",indexFormat=vertices.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16};
            ground.SetVertices(vertices);ground.SetNormals(normals);ground.SetUVs(0,uv);ground.SetTriangles(indices,0);
            ground.RecalculateBounds();
            var obj=new GameObject("지형");
            obj.transform.SetParent(root,false);
            obj.AddComponent<MeshFilter>().sharedMesh=ground;
            var renderer=obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=surface;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows=true;
        }

        // Distance (in cells) from a lattice point to the nearest non-rock cell centre, capped small.
        private static float Depth(float[] rock, int w, int h, float mx, float my)
        {
            float best = 9f;
            int cx = Mathf.FloorToInt(mx), cy = Mathf.FloorToInt(my);
            for (int j = cy - 4; j <= cy + 4; j++)
                for (int i = cx - 4; i <= cx + 4; i++)
                {
                    bool open = i < 0 || j < 0 || i >= w || j >= h || rock[i + j * w] < .5f;
                    if (!open) continue;
                    float dx = Mathf.Max(0f, Mathf.Abs(i + .5f - mx) - .5f), dy = Mathf.Max(0f, Mathf.Abs(j + .5f - my) - .5f);
                    best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dy * dy));
                }
            return best;
        }

        public void Dispose()
        {
            foreach(var asset in new UnityEngine.Object[]{ground,surface,biomes,tiles})
                UnityEngine.Object.Destroy(asset);
        }
    }
}
