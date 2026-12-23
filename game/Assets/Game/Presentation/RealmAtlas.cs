using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using LivingNation.Core;
using LivingNation.Core.Sim;

namespace LivingNation.Presentation
{
    internal sealed class RealmAtlas : IDisposable
    {
        private const int Size=54;
        private static readonly Cell[] Seats={new Cell(13,18),new Cell(23,10),new Cell(11,31),new Cell(24,40),
            new Cell(30,27),new Cell(41,35),new Cell(35,13),new Cell(43,23)};
        private static readonly string[] Capitals={"회백성","남풍항","녹음성","서리첨탑","이끼정원","새벽수림","적사성","동녘보루"};
        private readonly IntegratedWorld world;
        private readonly Action<int> visit;
        private readonly VisualElement panel,root;
        private readonly Camera camera;
        private readonly Transform host;
        private readonly Label info;
        private readonly Button audience;
        private readonly List<Button> markers=new List<Button>();
        private readonly Dictionary<VisualElement,StyleEnum<DisplayStyle>> previous=new Dictionary<VisualElement,StyleEnum<DisplayStyle>>();
        private GameObject scenery;
        private SpriteFactory sprites;
        private FieldLandscape field;
        private Vector3 originalPosition;
        private Quaternion originalRotation;
        private bool originalOverview;
        private float originalFocus,originalShadow;
        private Material standMaterial;
        // R03: the atlas is its own diorama far behind the city camera; it frames it with the same view.
        private static readonly Vector3 Offset=new Vector3(-600f,0f,-600f);
        private int selected;
        internal bool IsOpen {get;private set;}

        internal RealmAtlas(Transform host,VisualElement root,Camera camera,IntegratedWorld world,Action<int> visit)
        {
            this.host=host;this.root=root;this.camera=camera;this.world=world;this.visit=visit;
            root.Q("integrated-toolbar").Insert(1,new Button(Open){text="대륙 지도",name="open-atlas"});
            panel=new VisualElement{name="realm-atlas",focusable=true};
            panel.style.position=Position.Absolute;panel.style.left=0;panel.style.right=0;panel.style.top=0;panel.style.bottom=0;
            panel.style.display=DisplayStyle.None;root.Add(panel);
            panel.RegisterCallback<KeyDownEvent>(e=>{if(e.keyCode==KeyCode.Escape)Close();e.StopPropagation();});
            for(int i=0;i<Seats.Length;i++){
                int n=i;var b=new Button(()=>Select(n)){text=Capitals[i],name="capital-"+i};
                b.style.position=Position.Absolute;b.style.width=66;b.style.marginLeft=-33;b.style.fontSize=12;
                b.style.backgroundColor=new Color(.13f,.18f,.16f,.95f);b.style.color=new Color(.98f,.91f,.73f);
                panel.Add(b);markers.Add(b);
            }
            var bar=new VisualElement();bar.style.position=Position.Absolute;bar.style.left=12;bar.style.right=12;bar.style.bottom=10;
            bar.style.height=44;bar.style.paddingLeft=12;bar.style.paddingRight=8;bar.style.alignItems=Align.Center;
            bar.style.flexDirection=FlexDirection.Row;bar.style.backgroundColor=new Color(.10f,.14f,.14f,.97f);
            info=new Label();info.style.flexGrow=1;info.style.color=new Color(1,.92f,.75f);bar.Add(info);
            audience=new Button(()=>{int n=selected;Close();if(n!=world.PlayerIndex)visit(n);});bar.Add(audience);
            bar.Add(new Button(Close){text="닫기 (Esc)"});panel.Add(bar);
            panel.RegisterCallback<GeometryChangedEvent>(e=>{if(IsOpen)Layout();});
        }
        private void Select(int n){
            selected=n;info.text=Capitals[n]+"  ·  "+world.Nations[n].Race.name+"  ·  "+world.CourtName(n)
                +"     식량 "+world.Nations[n].City.Stock.Amount("food")+"  ·  대외신인도 "+world.Diplomacy.Credibility(n);
            audience.text=n==world.PlayerIndex?"내 도시 열기":"지도자와 교섭";
            for(int i=0;i<markers.Count;i++)markers[i].style.color=i==n?new Color(1,.78f,.30f):new Color(.96f,.90f,.75f);
        }
        private void Open(){
            if(IsOpen)return;
            if(scenery==null)Build();
            originalPosition=camera.transform.position;originalRotation=camera.transform.rotation;var lens=camera.GetComponent<FieldLens>();originalOverview=lens.Overview;
            originalFocus=lens.FocusDistance;originalShadow=DioramaStage.ShadowDistance;lens.Overview=true;
            foreach(var child in root.Children())if(child!=panel){previous.Add(child,child.style.display);child.style.display=DisplayStyle.None;}
            IsOpen=true;scenery.SetActive(true);panel.style.display=DisplayStyle.Flex;panel.Focus();Select(world.PlayerIndex);Layout();
        }
        private void Layout(){
            float half=Mathf.Max(13.5f,25.5f/camera.aspect),distance=half/Mathf.Tan(camera.fieldOfView*.5f*Mathf.Deg2Rad);
            Vector3 focus=scenery.transform.TransformPoint(IsoProjection.ToGround(new Vector3(0,Size*.25f,0)));
            camera.transform.SetPositionAndRotation(focus-IsoProjection.Forward*distance,IsoProjection.Billboard);
            camera.GetComponent<FieldLens>().FocusDistance=distance;DioramaStage.ShadowDistance=distance+half*3.2f+10f;
            for(int i=0;i<Seats.Length;i++){
                Vector3 v=camera.WorldToViewportPoint(scenery.transform.TransformPoint(IsoProjection.ToGround(IsoProjection.CellCentre(Seats[i]))));
                markers[i].style.left=Length.Percent(100*v.x);markers[i].style.top=Length.Percent(100*(1-v.y));
            }
        }
        private void Close(){
            if(!IsOpen)return;
            IsOpen=false;scenery.SetActive(false);camera.transform.SetPositionAndRotation(originalPosition,originalRotation);
            var lens=camera.GetComponent<FieldLens>();lens.Overview=originalOverview;lens.FocusDistance=originalFocus;DioramaStage.ShadowDistance=originalShadow;
            panel.style.display=DisplayStyle.None;foreach(var entry in previous)entry.Key.style.display=entry.Value;previous.Clear();root.Q("world-input").Focus();
        }
        private void Build(){
            scenery=new GameObject("Continental relief");scenery.transform.SetParent(host,false);scenery.transform.localPosition=Offset;standMaterial=SpriteMaterials.Stand();
            var cells=new TerrainDef[Size*Size];var defs=world.Player.City.Definitions;
            for(int y=0;y<Size;y++)for(int x=0;x<Size;x++){
                float u=(x-27)/23f,v=(y-26)/22f;
                float coast=u*u+v*v+(Mathf.PerlinNoise(x*.14f,y*.14f)-.5f)*.65f;
                float river=x-24-4*Mathf.Sin(y*.17f)-y*.08f;
                char terrain='.';
                if(coast>1 || (x>40 && y<15 && coast>.7f))terrain='O';
                else if(Mathf.Abs(river)<1.05f || (x<26 && Mathf.Abs(y-17-x*.14f-Mathf.Sin(x*.32f)*2)<.85f))terrain='~';
                else if(x>30 && y<25+3*Mathf.Sin(x*.5f))terrain=':';
                else if(Mathf.Abs(x+y*.62f-32)<2.7f && Mathf.PerlinNoise(x*.31f,y*.25f)>.32f)terrain='#';
                foreach(var s in Seats)if(Math.Abs(x-s.X)<=1 && Math.Abs(y-s.Y)<=1 && terrain!=':')terrain='.';
                cells[y*Size+x]=defs.TerrainBySymbol(terrain);
            }
            field=new FieldLandscape(scenery.transform,new GridMap(Size,Size,cells),Seats);sprites=new SpriteFactory();
            for(int y=3;y<Size-3;y++)for(int x=3;x<Size-3;x++){
                if(cells[y*Size+x].Id!="grass" || (x*13+y*17)%5>1 || Mathf.PerlinNoise(x*.13f,y*.12f)<.53f)continue;
                bool clear=false;foreach(var s in Seats)if(Math.Abs(x-s.X)+Math.Abs(y-s.Y)<5)clear=true;
                if(!clear)Stamp((x+y)%3==0?sprites.GoldTree:sprites.Tree,new Cell(x,y),1.4f);
            }
            for(int i=0;i<Seats.Length;i++){
                var nation=world.Nations[i];
                Stamp(sprites.Structure(nation.Race.castle,3,34),Seats[i],1.05f);
                Stamp(CrownArt.Actor(CrownArt.Race(nation.Race.id)*6+(nation.Leader.gender=="f"?5:4),0),
                    new Cell(Seats[i].X+2,Seats[i].Y-2),1.82f);
            }
            foreach(var site in new[]{new Cell(31,19),new Cell(19,32),new Cell(34,32)})
                if(cells[site.X+site.Y*Size].Passable)Stamp(sprites.Ruin,site,1.3f);
        }
        private void Stamp(Sprite sprite,Cell cell,float scale){
            var go=new GameObject(sprite.name);go.transform.SetParent(scenery.transform,false);
            Vector3 iso=IsoProjection.CellCentre(cell);IsoProjection.Stand(go.transform,iso);go.transform.localScale=Vector3.one*scale;
            var r=go.AddComponent<SpriteRenderer>();r.sprite=sprite;
            // Capital representatives should remain legible above nearby decorative tree crowns.
            r.sortingOrder=sprite.name.StartsWith("CrownFigures",StringComparison.Ordinal) ? 20200 :
                sprite.name.StartsWith("CrownSeats",StringComparison.Ordinal) ? 20100 : IsoProjection.SortOrder(iso.y,0);
            if(standMaterial!=null){r.sharedMaterial=standMaterial;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;}
        }
        public void Dispose(){if(standMaterial!=null)UnityEngine.Object.Destroy(standMaterial);if(field!=null)field.Dispose();if(sprites!=null)sprites.Dispose();if(scenery!=null)UnityEngine.Object.Destroy(scenery);}
    }
}
