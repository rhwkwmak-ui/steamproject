using System;
using UnityEngine;

namespace LivingNation.Presentation
{
    // Original pixel miniatures. Coordinates run down the canvas like a sprite editor.
    internal sealed class FieldPixelArt
    {
        private readonly Color32[] pixels;
        private readonly int width,height;
        private readonly System.Random rng;
        private FieldPixelArt(int w,int h,int seed){width=w;height=h;pixels=new Color32[w*h];rng=new System.Random(seed);}
        private void Dot(int x,int y,int color)
        {
            if(x>=0 && y>=0 && x<width && y<height)
                pixels[(height-1-y)*width+x]=new Color32((byte)(color>>16),(byte)(color>>8),(byte)color,255);
        }
        private void DotAlpha(int x,int y,int color,byte alpha)
        {
            if(x>=0 && y>=0 && x<width && y<height)
                pixels[(height-1-y)*width+x]=new Color32((byte)(color>>16),(byte)(color>>8),(byte)color,alpha);
        }
        private void Line(int x0,int y0,int x1,int y1,int c)
        {
            int dx=Math.Abs(x1-x0), sx=x0<x1?1:-1;
            int dy=-Math.Abs(y1-y0), sy=y0<y1?1:-1;
            int err=dx+dy;
            while(true)
            {
                Dot(x0,y0,c);
                if(x0==x1 && y0==y1) break;
                int e2=2*err;
                if(e2>=dy){err+=dy;x0+=sx;}
                if(e2<=dx){err+=dx;y0+=sy;}
            }
        }
        private void IsoDiamond(int cx,int cy,int rx,int ry,int c)
        { Polygon(c, cx, cy-ry, cx+rx, cy, cx, cy+ry, cx-rx, cy); }
        private void Rect(int x,int y,int w,int h,int c)
        {for(int j=y;j<y+h;j++)for(int i=x;i<x+w;i++)Dot(i,j,c);}
        private void Oval(int x,int y,int rx,int ry,int c)
        {
            for(int j=-ry;j<=ry;j++){
                int span=(int)(rx*Math.Sqrt(Math.Max(0,1-j*j/(double)(ry*ry))));
                Rect(x-span,y+j,span*2+1,1,c);
            }
        }
        private void Polygon(int c,params int[] v)
        {
            for(int y=0;y<height;y++){
                int left=width,right=-1;
                for(int i=0;i<v.Length;i+=2){
                    int k=(i+2)%v.Length, a=v[i+1],b=v[k+1];
                    if((a<=y && b>y)||(b<=y && a>y)){
                        int x=v[i]+(y-a)*(v[k]-v[i])/(b-a);
                        left=Math.Min(left,x);right=Math.Max(right,x);
                    }
                }
                if(right>=left)Rect(left,y,right-left+1,1,c);
            }
        }
        private void Outline(int color)
        {
            var solid=new bool[width*height];
            for(int i=0;i<pixels.Length;i++) solid[i]=pixels[i].a>0;
            var edge=new Color32((byte)(color>>16),(byte)(color>>8),(byte)color,255);
            for(int y=0;y<height;y++)
                for(int x=0;x<width;x++)
                {
                    int idx=y*width+x;
                    if(solid[idx]) continue;
                    bool touch=(x>0 && solid[idx-1]) || (x+1<width && solid[idx+1])
                        || (y>0 && solid[idx-width]) || (y+1<height && solid[idx+width]);
                    if(touch) pixels[idx]=edge;
                }
        }
        private Sprite Finish(string name,float ppu,float foot)
        {
            var tex=new Texture2D(width,height,TextureFormat.RGBA32,false){name=name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(pixels);tex.Apply(false,false);
            var sprite=Sprite.Create(tex,new UnityEngine.Rect(0,0,width,height),new Vector2(.5f,foot),ppu);
            sprite.name=name;return sprite;
        }
        private void Tower(int x,int y,int w,int h,int roof,int tiles)
        {
            int half=w/2;
            Oval(x,y+h-1,half,3,0x43443d);
            Rect(x-half,y,w,h,0x827e69);
            Rect(x-half+1,y,half+2,h,0xc6b89a);
            Rect(x-half+2,y,2,h,0xe2cea7);
            for(int j=y+3;j<y+h-1;j+=4)
                for(int k=x-half+2+(j%3);k<x+half-2;k+=6){Rect(k,j,3,1,k<x?0xafa287:0x737363);Dot(k-1,j-1,0x988f77);}
            Rect(x-2,y+h/3,4,7,0x4a493f);Rect(x-1,y+h/3+1,2,4,0xdaad61);
            Polygon(0x313f42,x-half-3,y+1,x,y-w,x+half+3,y+1,x+2,y+5);
            Polygon(roof,x-half-2,y,x,y-w+1,x+2,y+3);
            Polygon(tiles,x,y-w+1,x+half+2,y,x+2,y+3);
            for(int j=4;j<w;j+=4){int span=Math.Max(1,j*half/w);Rect(x-span,y-w+j,span,1,0x859a91);}
            Rect(x,y-w-5,1,5,0x4c5143);Polygon(0xad593c,x+1,y-w-5,x+8,y-w-4,x+1,y-w-2);
        }
        internal static Sprite Keep(string id,int size)
        {
            var a=new FieldPixelArt(104,94,31);
            if(id=="elf_castle")
            {
                a.Polygon(0x5d756c,5,71,51,52,99,68,55,87);
                a.Polygon(0xc0bda2,7,68,52,50,96,66,55,83);
                a.Polygon(0x477b77,17,69,48,58,84,65,53,78);
                a.Polygon(0x89b5a0,23,68,51,59,78,65,52,74);
                for(int k=0;k<5;k++){
                    int[] xs={28,73,39,64,51},ys={58,55,64,63,70},hs={28,31,40,36,53};
                    int x=xs[k],y=ys[k],h=hs[k];
                    a.Polygon(0x677f77,x-8,y+3,x-4,y-7,x-3,y-h/2,x,y-h,x+5,y-h/2,x+4,y-9,x+9,y,x+2,y+5);
                    a.Polygon(0xe4d8b5,x-7,y+1,x-3,y-8,x-2,y-h/2,x,y-h+4,x+1,y-9,x+3,y+2);
                    a.Polygon(0x407067,x-7,y-h/2+2,x,y-h-6,x+7,y-h/2,x+1,y-h/2+5);
                    a.Polygon(0x88a990,x-6,y-h/2+1,x,y-h-6,x,y-h/2+3);
                    a.Rect(x,y-h-10,1,5,0xd9c37e);
                    a.Oval(x+1,y-8,2,4,0x477773);a.Rect(x,y-10,1,4,0xc8e6c6);
                    if(k>1){a.Rect(x-4,y-16,2,4,0xe3bf73);a.Rect(x+3,y-17,1,5,0x859385);}
                }
                for(int k=0;k<5;k++)a.Polygon(0xada98d,40-k*2,72+k,52,75+k,62+k*2,71+k,52,77+k);
                return a.Finish(id,104f/size,.035f);
            }
            if(id=="druid_castle" || id=="zerg_castle")
            {
                bool grove=id=="druid_castle";
                a.Polygon(0x444d40,7,72,47,54,98,68,56,89);
                a.Polygon(grove?0x87905e:0x856e66,9,69,48,50,96,66,55,85);
                if(grove){
                    for(int k=0;k<9;k++){
                        int x=22+k*7;
                        a.Polygon(0x665a42,x,72,46,45,51,26,58,28,59,57,x+4,77);
                    }
                    a.Polygon(0x947a50,43,74,46,36,33,20,53,35,69,13,58,41,57,71);
                    for(int k=0;k<17;k++){
                        int x=18+k*4,y=29-(int)(Math.Sin(k*.21)*9);
                        a.Polygon(0x766346,49,48,47,40,x,y,x+2,y-1,54,37,58,46);
                    }
                    for(int k=0;k<65;k++){
                        int x=a.rng.Next(15,88),y=(int)(29-Math.Sin((x-12)*.041)*11)+a.rng.Next(-6,9);
                        a.Oval(x,y,7,5,0x66754b);a.Oval(x-2,y-2,5,3,k%3==0?0xc0a854:0x95a264);
                    }
                    a.Oval(52,64,5,7,0x44483c);a.Rect(47,64,10,9,0x44483c);
                    for(int k=0;k<13;k++){int x=25+k*4,y=57+(int)(4*Math.Sin(k*.4));a.Rect(x,y,3,3,0xb49a66);a.Rect(x,y-4,1,8,0x5c573c);}
                    for(int k=0;k<6;k++)a.Rect(44+k%2,71+k,13+k,1,k%2==0?0xad9970:0x877c5e);
                    for(int k=0;k<9;k++)a.Rect(31+k*5,48+(int)(4*Math.Sin(k*.4)),2,3,0xf4c477);
                }else{
                    for(int k=0;k<10;k++){
                        int x=14+k*8,h=20+(int)(24*Math.Sin(k*.37));
                        a.Polygon(0x594a57,x-6,68,x,69-h,x+6,65-h/2,x+10,71);
                        a.Polygon(0x95717d,x-5,66,x,69-h,x+1,61,x+3,68);
                    }
                    a.Oval(53,61,25,14,0x714f64);a.Oval(49,56,19,9,0xa17883);
                    for(int k=0;k<11;k++){
                        int x=17+k*7,y=59+(int)(7*Math.Sin(k*.34));
                        a.Polygon(0x493d4d,x-3,y,x+2,y-6,x+6,y-4,x+4,y+5,x+8,y+10,x+1,y+6);
                        a.Polygon(0xb28d8a,x-2,y,x+2,y-5,x+4,y-3,x+2,y+3);
                        if(k%2==0)a.Rect(x,y,2,2,0xedbc8d);
                    }
                    for(int k=0;k<6;k++)a.Oval(34+k*7,61+(k%2)*3,2,3,0xe3a17e);
                    a.Oval(54,70,6,7,0x393945);
                }
                return a.Finish(id,104f/size,.035f);
            }
            int roof=id.Contains("elf")?0x638071:0x536c77,dark=id.Contains("elf")?0x36594c:0x324d5b;
            a.Polygon(0x5c6256,3,73,50,54,100,71,54,91);
            a.Polygon(0xc1b292,4,70,50,51,99,68,53,86);
            a.Polygon(0x8e8774,5,71,53,85,53,90,5,77);
            a.Polygon(0x686d61,53,85,99,68,99,74,53,90);
            a.Tower(72,37,16,28,roof,dark);a.Tower(30,42,14,23,roof,dark);
            a.Polygon(0xd1bd95,29,46,58,52,58,76,29,65);
            a.Polygon(0x938d74,58,52,73,43,73,68,58,76);
            a.Polygon(roof,24,46,37,26,65,32,57,55);
            a.Polygon(dark,57,55,65,32,78,45);
            for(int j=0;j<5;j++)for(int k=0;k<5;k++)a.Rect(36-j*2+k*5,30+j*4+k,3,1,0x879d98);
            a.Tower(48,32,12,16,roof,dark);a.Tower(19,55,16,19,roof,dark);
            a.Tower(81,53,16,18,roof,dark);
            a.Polygon(0xb6a789,23,62,57,71,57,84,23,73);
            a.Polygon(0x868674,57,71,76,61,76,73,57,84);
            for(int k=0;k<7;k++){a.Rect(24+k*5,60+k,3,4,0xe1cfaa);a.Dot(26+k*5,65+k,0x7e7767);}
            a.Oval(48,74,4,5,0x4c5047);a.Rect(44,74,9,6,0x4c5047);
            a.Rect(45,74,2,5,0x78634e);a.Rect(34,63,3,7,0x9d4d39);
            return a.Finish(id,104f/size,.035f);
        }
        internal static Sprite Tree(int variant)
        {
            int v=((variant%4)+4)%4;
            if(v==2)
            {
                // Tall cheerful storybook emerald pine (26x42 @ 32 PPU).
                var p=new FieldPixelArt(26,42,302);
                p.Rect(11,29,4,10,0x6c4a30);p.Rect(11,29,2,10,0x986b42);p.Rect(10,37,6,2,0x5a3c26);
                int[] xs={13,13,13}, ys={26,18,10}, rxs={10,8,5}, rys={6,6,5};
                for(int t=0;t<3;t++)
                {
                    int cx=xs[t], cy=ys[t], rx=rxs[t], ry=rys[t];
                    p.Oval(cx,cy+1,rx,ry,0x215246);
                    p.Oval(cx-1,cy,rx-1,ry-1,0x347f58);
                    p.Oval(cx-2,cy-1,Math.Max(2,rx-3),Math.Max(2,ry-2),0x5bb86b);
                    p.Oval(cx-3,cy-2,Math.Max(1,rx-5),Math.Max(1,ry-3),0x94e07c);
                }
                p.Oval(13,5,3,3,0x347f58);p.Oval(12,4,2,2,0x94e07c);
                p.Dot(10,14,0xbeee96);p.Dot(9,23,0xbeee96);p.Dot(15,20,0x5bb86b);
                p.Outline(0x1f3128);
                return p.Finish("Tree_Pine",IsoProjection.PixelsPerUnit,.08f);
            }
            if(v==3)
            {
                // Wide plump blossom/spring orchard tree (32x34 @ 32 PPU).
                var b=new FieldPixelArt(32,34,303);
                b.Polygon(0x6e4a30,13,31,14,20,18,20,19,31);
                b.Rect(14,20,2,11,0x9d7046);b.Rect(12,30,8,2,0x5c3d26);
                int[,] puffs={{10,17,7,6},{22,17,7,6},{16,12,9,7},{12,11,6,5},{20,12,6,5}};
                for(int k=0;k<5;k++) b.Oval(puffs[k,0],puffs[k,1]+1,puffs[k,2],puffs[k,3],0x2e643e);
                for(int k=0;k<5;k++) b.Oval(puffs[k,0],puffs[k,1],puffs[k,2]-1,puffs[k,3]-1,0x4b994a);
                for(int k=0;k<5;k++) b.Oval(puffs[k,0]-1,puffs[k,1]-2,Math.Max(2,puffs[k,2]-3),Math.Max(2,puffs[k,3]-2),0x7ed05c);
                b.Oval(11,9,4,3,0xb4ec78);b.Oval(18,9,3,2,0xb4ec78);
                // Cheerful spring blossoms.
                int[,] blooms={{9,13},{15,9},{22,14},{13,18},{19,17},{24,18}};
                for(int k=0;k<6;k++){b.Dot(blooms[k,0],blooms[k,1],0xff9eb4);b.Dot(blooms[k,0]-1,blooms[k,1]-1,0xffdce6);}
                b.Outline(0x233326);
                return b.Finish("Tree_Blossom",IsoProjection.PixelsPerUnit,.08f);
            }
            // Variant 0: lush spring oak (30x38), Variant 1: sunlit golden tree (28x36).
            bool gold=v==1;
            int w=gold?28:30, h=gold?36:38, cx0=w/2;
            var a=new FieldPixelArt(w,h,300+v);
            // Trunk with root flare and top-left bark highlight.
            a.Polygon(gold?0x7b5b3c:0x66452b,cx0-3,h-3,cx0-2,h-16,cx0+2,h-16,cx0+3,h-3);
            a.Rect(cx0-2,h-16,2,13,gold?0xb58d5e:0x9c6e42);
            a.Dot(cx0-3,h-4,gold?0x9c764c:0x825936);
            int c0=gold?0x686a2a:0x275840;
            int c1=gold?0xa4a63a:0x408a48;
            int c2=gold?0xdcc448:0x6ec052;
            int c3=gold?0xfae87e:0xa8e468;
            int[,] lobes={{cx0-6,17,6,6},{cx0+6,17,6,6},{cx0,19,8,6},{cx0-4,11,6,6},{cx0+4,12,6,5},{cx0,9,7,5}};
            for(int k=0;k<6;k++) a.Oval(lobes[k,0],lobes[k,1]+1,lobes[k,2],lobes[k,3],c0);
            for(int k=0;k<6;k++) a.Oval(lobes[k,0],lobes[k,1],lobes[k,2]-1,lobes[k,3]-1,c1);
            for(int k=0;k<6;k++) a.Oval(lobes[k,0]-1,lobes[k,1]-2,Math.Max(2,lobes[k,2]-3),Math.Max(2,lobes[k,3]-2),c2);
            a.Oval(cx0-4,8,4,3,c3);a.Oval(cx0+1,7,3,2,c3);a.Oval(cx0-7,14,3,2,c3);
            a.Dot(cx0-2,14,c3);a.Dot(cx0+3,11,c3);a.Dot(cx0-5,18,c2);
            a.Outline(gold?0x382e1c:0x203226);
            return a.Finish(gold?"Tree_Gold":"Tree_Oak",IsoProjection.PixelsPerUnit,.08f);
        }
        internal static Sprite Worker()
        { return Worker(0); }
        internal static Sprite Worker(int frame)
        {
            // Cute chibi worker (16x22 @ 32 PPU). Neutral white/ivory base so renderer.color tints cleanly per race.
            int f=((frame%4)+4)%4;
            int bob=(f==1 || f==3)?-1:0;
            var a=new FieldPixelArt(16,22,f);
            // Tiny boots (alternating stride).
            if(f==1)
            {
                a.Rect(4,18,3,3,0x5e4e44);a.Dot(4,18,0x7c685a);
                a.Rect(9,17,3,2,0x473a33);
            }
            else if(f==3)
            {
                a.Rect(4,17,3,2,0x5e4e44);
                a.Rect(9,18,3,3,0x473a33);a.Dot(9,18,0x665448);
            }
            else if(f==2)
            {
                a.Rect(6,18,2,2,0x5e4e44);a.Rect(8,18,2,2,0x473a33);
            }
            else
            {
                a.Rect(5,18,2,2,0x5e4e44);a.Rect(9,18,2,2,0x473a33);
            }
            // Plump white tunic (top-left lit -> right shaded) + belt & buckle.
            a.Rect(4,13+bob,8,4,0xe8edf2);
            a.Rect(5,12+bob,6,6,0xe8edf2);
            a.Rect(4,13+bob,4,3,0xffffff);
            a.Rect(5,12+bob,3,2,0xffffff);
            a.Rect(9,13+bob,3,4,0xc2ccd8);
            a.Rect(4,15+bob,8,1,0x7c624e);
            a.Rect(7,15+bob,2,1,0xffe48c);
            // Little swinging hands.
            int ly=f==1?13+bob:f==3?15+bob:14+bob;
            int ry=f==1?15+bob:f==3?13+bob:14+bob;
            a.Rect(3,ly,1,2,0xfff2e4);
            a.Rect(12,ry,1,2,0xe6d2be);
            // Big round cute head (8x6 face + bright cap/hood).
            a.Rect(4,6+bob,8,6,0xf6e8d6);
            a.Rect(5,11+bob,6,1,0xe4d0ba);
            a.Rect(4,6+bob,4,4,0xfffaf2);
            // Expressive 2-dot eyes + rosy cheek pixels.
            a.Rect(6,8+bob,1,2,0x251d2a);
            a.Rect(10,8+bob,1,2,0x251d2a);
            a.Dot(5,10+bob,0xf7c2bc);
            a.Dot(11,10+bob,0xf2b4ae);
            // Cozy cap / hood crown (white base so race tint pops).
            a.Rect(5,2+bob,6,3,0xf2f6fa);
            a.Rect(4,3+bob,8,2,0xe2e8f0);
            a.Rect(5,2+bob,3,2,0xffffff);
            a.Rect(9,3+bob,3,2,0xc0cad6);
            a.Rect(3,5+bob,10,1,0xd4dce6);
            a.Rect(3,5+bob,4,1,0xffffff);
            a.Outline(0x2a222e);
            return a.Finish("Worker_"+f,IsoProjection.PixelsPerUnit,.05f);
        }
        internal static Sprite Rock()
        {
            // Mossy boulder cluster (26x20 @ 32 PPU, pivot 0.5, 0.25).
            var a=new FieldPixelArt(26,20,77);
            // Main boulder (left-center)
            a.Polygon(0x747882,4,15,6,7,11,4,16,6,18,14,12,17);
            a.Polygon(0xbcc0c4,5,13,6,7,11,4,15,6,13,12,8,15);
            a.Polygon(0xebeae4,6,8,11,4,14,6,10,9);
            // Secondary boulder (right-front)
            a.Polygon(0x6d727c,14,16,15,10,19,8,22,11,22,16,18,17);
            a.Polygon(0xb4b8bc,15,14,15,10,19,8,20,12,17,15);
            a.Polygon(0xe6e6e0,15,10,19,8,20,10,17,11);
            // Small pebble (left-front)
            a.Oval(6,15,3,2,0x8c9098);a.Oval(5,14,2,1,0xdad8d2);
            // Facet crevice accents
            a.Line(11,9,13,14,0x585c66);a.Line(17,12,19,15,0x585c66);
            // Lush spring moss patches draping over the sunlit tops and base.
            a.Oval(10,5,3,1,0x5eb248);a.Dot(9,4,0x9ae468);a.Dot(10,4,0x9ae468);a.Dot(12,6,0x428438);
            a.Oval(18,9,2,1,0x5eb248);a.Dot(17,8,0x9ae468);
            a.Rect(12,14,3,2,0x4c9440);a.Dot(12,14,0x86d45c);
            a.Outline(0x2c2e38);
            return a.Finish("MossyRock",IsoProjection.PixelsPerUnit,.25f);
        }
        internal static Sprite Crag(int variant)
        {
            int v=((variant%3)+3)%3;
            if(v==1)
            {
                // Tall snow-capped alpine crag (42x56 @ 32 PPU).
                var a=new FieldPixelArt(42,56,401);
                a.Polygon(0x4b5464,4,48,11,26,20,5,28,22,33,18,38,47,21,53);
                a.Polygon(0x7c8696,6,46,12,26,20,6,24,25,22,49);
                a.Polygon(0xc6c0b2,7,44,13,26,20,6,21,28,16,45);
                a.Polygon(0xe4ded0,11,27,20,6,20,19,15,28);
                // Right shoulder highlight
                a.Polygon(0x9ca2a8,27,26,33,19,33,35,28,38);
                a.Polygon(0xd2ccbe,28,25,33,19,32,27);
                // Darker rock strata near base
                a.Polygon(0x3c4352,5,48,14,42,27,43,37,47,21,53);
                a.Line(10,36,24,38,0x555e6e);a.Line(14,29,28,31,0x5a6373);
                // Snow cap & cleft frost
                a.Polygon(0xd6e6f2,16,16,20,6,24,15,22,19,19,16);
                a.Polygon(0xf7fbff,16,15,20,6,21,14,18,16);
                a.Polygon(0xeef6fc,30,22,33,19,35,23,32,24);
                // Grass tufts at base ledges
                a.Oval(11,45,4,2,0x4f9a46);a.Oval(10,44,2,1,0x88d65e);
                a.Oval(29,46,4,2,0x448640);a.Dot(28,45,0x78c456);
                a.Outline(0x262c36);
                return a.Finish("Crag_Tall",IsoProjection.PixelsPerUnit,.14f);
            }
            if(v==2)
            {
                // Wide mossy highland bluff (40x36 @ 32 PPU).
                var a=new FieldPixelArt(40,36,402);
                a.Polygon(0x4d5664,3,29,7,13,15,7,28,8,36,15,37,29,20,33);
                a.Polygon(0x808996,5,28,8,14,20,12,24,29,12,31);
                a.Polygon(0xc6c0b0,6,26,8,14,18,13,17,27,9,29);
                a.Polygon(0xe2dccb,7,20,9,14,16,14,14,20);
                // Darker strata bands
                a.Polygon(0x3e4552,4,29,16,26,35,28,20,33);
                a.Line(8,22,29,23,0x586170);a.Line(12,17,33,18,0x586170);
                // Lush grassy plateau cap + tiny wildflowers
                a.Polygon(0x4a9442,7,14,15,7,28,8,35,14,22,16);
                a.Polygon(0x6ec052,8,13,15,7,26,9,20,14);
                a.Polygon(0x9ee068,10,11,15,8,21,9,16,12);
                a.Dot(14,10,0xffe86b);a.Dot(22,11,0xfffdf5);a.Dot(18,12,0xffa6bd);
                a.Outline(0x262c36);
                return a.Finish("Crag_Bluff",IsoProjection.PixelsPerUnit,.14f);
            }
            // Variant 0: classic twin-shoulder highland crag (40x46 @ 32 PPU).
            var c=new FieldPixelArt(40,46,400);
            c.Polygon(0x4b5464,3,38,9,21,18,6,26,18,32,16,37,38,20,43);
            c.Polygon(0x7c8696,5,37,10,22,18,7,23,23,21,40);
            c.Polygon(0xc4beb0,6,35,11,22,18,7,19,25,14,37);
            c.Polygon(0xe4ded0,10,23,18,7,18,18,13,25);
            c.Polygon(0x9ca2aa,26,23,32,17,32,32,27,34);
            c.Polygon(0x3c4352,4,38,15,34,27,35,36,38,20,43);
            c.Line(9,29,26,31,0x565f70);
            // Snow dusting at summit
            c.Polygon(0xd6e6f2,14,15,18,7,22,14,19,16,17,14);
            c.Polygon(0xf7fbff,15,14,18,7,19,13,17,14);
            // Grass ledges at foot
            c.Oval(10,36,4,2,0x4e9a46);c.Oval(9,35,2,1,0x8ad860);
            c.Oval(27,37,4,2,0x448640);c.Dot(26,36,0x78c656);
            c.Outline(0x262c36);
            return c.Finish("Crag_Peak",IsoProjection.PixelsPerUnit,.14f);
        }
        internal static Sprite Building(string id,int size,int height)
        {
            int w=32*size, h=16*size+height;
            int cx=w/2, rx=w/2-2, ry=8*size-1, by=h-ry-2;
            var a=new FieldPixelArt(w,h,id.GetHashCode()&0x7fffffff);
            if(id=="house")
            {
                // Cozy timber-framed fantasy cottage (luminous warm tones work cleanly on both white and #D98C5F tint).
                a.IsoDiamond(cx,by+1,rx-3,ry-2,0xb8b0a0);
                a.IsoDiamond(cx,by,rx-5,ry-3,0xd8d0c0);
                // Walls (left sunlit cream, right shaded parchment)
                a.Polygon(0xfffaf0,cx-18,by-14,cx,by-6,cx,by+8,cx-18,by);
                a.Polygon(0xd8cfc2,cx,by-6,cx+18,by-14,cx+18,by,cx,by+8);
                // Timber corner & cross beams
                a.Line(cx-18,by-14,cx-18,by,0x8a6a50);a.Line(cx,by-6,cx,by+8,0x8a6a50);a.Line(cx+18,by-14,cx+18,by,0x705642);
                a.Line(cx-18,by-7,cx,by+1,0x9c7a5e);a.Line(cx,by+1,cx+18,by-7,0x7c5f48);
                // Cozy doorway & glowing windows
                a.Rect(cx-11,by-4,5,7,0x78563c);a.Rect(cx-10,by-3,3,6,0x9e7452);
                a.Rect(cx+6,by-7,5,5,0x78563c);a.Rect(cx+7,by-6,3,3,0xfff3a8);
                // Steep gabled cottage roof + chimney
                a.Rect(cx+6,by-28,5,10,0xc6bcb2);a.Rect(cx+6,by-28,2,10,0xebe4da);
                a.Polygon(0xfff2e6,cx-22,by-13,cx-3,by-29,cx+3,by-25,cx-1,by-4);
                a.Polygon(0xd2a896,cx+3,by-25,cx+22,by-13,cx-1,by-4);
                for(int k=0;k<4;k++) a.Line(cx-18+k*4,by-14-k*3,cx-2+k*1,by-6-k*4,0xe4c6b4);
                a.Outline(0x2d2326);
                return a.Finish(id,IsoProjection.PixelsPerUnit,0f);
            }
            if(id=="storage")
            {
                // Sturdy guild warehouse / granary with crates & barrels.
                a.IsoDiamond(cx,by+1,rx-2,ry-1,0xb0b8c2);
                a.IsoDiamond(cx,by,rx-4,ry-2,0xd2dae4);
                a.Polygon(0xf8fbff,cx-20,by-13,cx,by-4,cx,by+9,cx-20,by);
                a.Polygon(0xcad4e0,cx,by-4,cx+20,by-13,cx+20,by,cx,by+9);
                // Stone base trim & timber pillars
                a.Polygon(0xd0d8e2,cx-20,by-3,cx,by+6,cx,by+9,cx-20,by);
                a.Polygon(0xa4b0be,cx,by+6,cx+20,by-3,cx+20,by,cx,by+9);
                // Wide double barn doors with X-brace
                a.Polygon(0x887a6e,cx-14,by-8,cx-3,by-3,cx-3,by+7,cx-14,by+2);
                a.Line(cx-14,by-8,cx-3,by+7,0xb8aa9c);a.Line(cx-3,by-3,cx-14,by+2,0xb8aa9c);
                // Stacked crates outside right wall
                a.Rect(cx+6,by-2,6,6,0xdfd2ba);a.Rect(cx+6,by-2,3,6,0xfff6e4);a.Line(cx+6,by-2,cx+12,by+4,0xa08e76);
                // Hipped shingled roof
                a.Polygon(0xf6f9fc,cx-23,by-12,cx-6,by-26,cx+6,by-26,cx,by-3);
                a.Polygon(0xb8c6d6,cx+6,by-26,cx+23,by-12,cx,by-3);
                a.Line(cx-6,by-26,cx+6,by-26,0xffffff);
                a.Outline(0x282c36);
                return a.Finish(id,IsoProjection.PixelsPerUnit,0f);
            }
            if(id.Contains("field"))
            {
                // Golden crop field with wooden rail fence and lush plowed rows.
                a.IsoDiamond(cx,by,rx-2,ry-1,0xc6be78);
                a.IsoDiamond(cx,by-1,rx-5,ry-2,0xe4e08e);
                for(int r=-3;r<=3;r++)
                {
                    int ox=r*4, oy=r*2;
                    a.Line(cx-16+ox,by+oy,cx+2+ox,by-9+oy,r%2==0?0xfff6b8:0xb4b860);
                    a.Line(cx-15+ox,by+1+oy,cx+3+ox,by-8+oy,r%2==0?0xede894:0x969e4e);
                }
                // Fence posts & rails along back edges
                for(int k=0;k<5;k++)
                {
                    int fx=cx-24+k*6, fy=by-k*3;
                    a.Rect(fx,fy-6,2,6,0xb68a58);a.Dot(fx,fy-6,0xe2bd88);
                    int fx2=cx+k*6, fy2=by-12+k*3;
                    a.Rect(fx2,fy2-6,2,6,0x9a7246);
                }
                a.Line(cx-24,by-4,cx,by-16,0xd6ae78);a.Line(cx,by-16,cx+24,by-4,0xb8905c);
                // Tiny sunny wheat sheaf / scarecrow accent
                a.Rect(cx+8,by-12,2,8,0x8e6640);a.Rect(cx+5,by-10,8,2,0x8e6640);a.Oval(cx+9,by-13,2,2,0xfff2a8);
                a.Outline(0x323020);
                return a.Finish(id,IsoProjection.PixelsPerUnit,0f);
            }
            if(id.Contains("pigs"))
            {
                // Cozy pig paddock with mini shelter and 3 adorable plump piglets.
                a.IsoDiamond(cx,by,rx-2,ry-1,0xc6a89a);
                a.IsoDiamond(cx,by-1,rx-5,ry-2,0xe4c8bc);
                // Small roofed pig shelter at back-left
                a.Polygon(0xf2e4da,cx-18,by-12,cx-6,by-6,cx-6,by+2,cx-18,by-4);
                a.Polygon(0xfff0e6,cx-20,by-11,cx-10,by-20,cx-3,by-15,cx-6,by-6);
                a.Polygon(0xd6a69c,cx-10,by-20,cx,by-13,cx-6,by-6);
                // Three cute plump piglets
                int[,] pigs={{cx+2,by-2},{cx+11,by+1},{cx-3,by+5}};
                for(int k=0;k<3;k++)
                {
                    int px=pigs[k,0], py=pigs[k,1];
                    a.Oval(px,py,4,3,0xf4cbc6);
                    a.Oval(px-1,py-1,3,2,0xfff2f0);
                    a.Dot(px+3,py,0xe0a29c); // snout
                    a.Dot(px+2,py-1,0x362428); // eye
                    a.Dot(px-2,py+3,0x9e7c74);a.Dot(px+1,py+3,0x9e7c74);
                }
                // Wooden paddock rail along front-right
                a.Line(cx,by+11,cx+22,by,0xb88c66);a.Line(cx-22,by,cx,by+11,0xd4aa82);
                a.Outline(0x362426);
                return a.Finish(id,IsoProjection.PixelsPerUnit,0f);
            }
            if(id.Contains("pool"))
            {
                // Shimmering Elven Spirit Pool with pale marble rim and lantern stone.
                a.IsoDiamond(cx,by,rx-2,ry-1,0xc6dce4);
                a.Oval(cx,by-1,22,11,0xe4f4fa);
                a.Oval(cx,by-2,20,10,0xf8feff);
                a.Oval(cx,by-1,17,8,0x7ecce0);
                a.Oval(cx-2,by-2,14,6,0xb6f2ff);
                a.Oval(cx-5,by-3,7,3,0xe6ffff);
                // Floating lily pads & spirit sparkles
                a.Oval(cx+6,by-2,3,2,0x9ae2b8);a.Dot(cx+6,by-3,0xfff8d6);
                a.Oval(cx-7,by+2,3,1,0x88d4aa);
                a.Dot(cx-3,by-2,0xffffff);a.Dot(cx+3,by+2,0xffffff);
                // Slender glowing runestone spire at back edge
                a.Polygon(0xeaf8fc,cx-3,by-9,cx,by-24,cx+3,by-9);
                a.Polygon(0xffffff,cx-2,by-10,cx,by-23,cx,by-10);
                a.Dot(cx,by-16,0xfff6b0);a.Dot(cx,by-15,0xc6ffff);
                a.Outline(0x243844);
                return a.Finish(id,IsoProjection.PixelsPerUnit,0f);
            }
            if(id.Contains("orchard"))
            {
                // Enchanted Elven apple grove (3 luminous fruit trees + stepping stones).
                a.IsoDiamond(cx,by,rx-2,ry-1,0xb0d8b2);
                a.IsoDiamond(cx,by-1,rx-5,ry-2,0xd2f0d0);
                a.Oval(cx,by+5,3,2,0xf0f4ea);a.Oval(cx+5,by+2,2,1,0xf0f4ea);
                int[,] trees={{cx-11,by-4},{cx+10,by-3},{cx,by-10}};
                for(int k=0;k<3;k++)
                {
                    int tx=trees[k,0], ty=trees[k,1];
                    a.Rect(tx-1,ty-2,3,7,0xb8b0a0);a.Rect(tx-1,ty-2,1,7,0xe8e4d8);
                    a.Oval(tx,ty-7,8,6,0x7ec288);
                    a.Oval(tx-1,ty-8,6,5,0xb2e8b4);
                    a.Oval(tx-2,ty-10,4,3,0xe6ffe2);
                    a.Dot(tx-3,ty-6,0xffe898);a.Dot(tx+2,ty-8,0xffd0c4);a.Dot(tx,ty-5,0xffe898);
                }
                a.Outline(0x223828);
                return a.Finish(id,IsoProjection.PixelsPerUnit,0f);
            }
            if(id.Contains("druid") || id.Contains("tree"))
            {
                // Tall Druid Fruit Tree Sanctuary (uses generous height).
                a.IsoDiamond(cx,by,rx-2,ry-1,0xa4be78);
                a.IsoDiamond(cx,by-1,rx-5,ry-2,0xcce09a);
                // Gnarled sunlit trunk & roots
                a.Polygon(0x9a8060,cx-9,by+3,cx-5,by-24,cx+5,by-24,cx+9,by+3,cx+4,by+5,cx,by-2,cx-4,by+5);
                a.Polygon(0xd4ba8c,cx-6,by+2,cx-4,by-24,cx,by-24,cx-1,by);
                // Tiny wooden deck & ladder
                a.Rect(cx-8,by-14,16,3,0xe4cc98);a.Line(cx+5,by-11,cx+7,by+2,0xb89668);
                // Lush multi-tiered crown
                int top=Math.Max(14,by-38);
                int[,] puffs={{cx-14,top+10,10,8},{cx+14,top+10,10,8},{cx,top+13,13,9},{cx-8,top+3,10,8},{cx+8,top+4,10,7},{cx,top,11,7}};
                for(int k=0;k<6;k++) a.Oval(puffs[k,0],puffs[k,1]+1,puffs[k,2],puffs[k,3],0x7ca654);
                for(int k=0;k<6;k++) a.Oval(puffs[k,0],puffs[k,1],puffs[k,2]-1,puffs[k,3]-1,0xb2da78);
                for(int k=0;k<6;k++) a.Oval(puffs[k,0]-2,puffs[k,1]-2,Math.Max(3,puffs[k,2]-4),Math.Max(2,puffs[k,3]-3),0xe8fca6);
                // Glowing golden fruits
                int[,] fruits={{cx-12,top+10},{cx-4,top+5},{cx+7,top+7},{cx+13,top+11},{cx,top+13}};
                for(int k=0;k<5;k++){a.Oval(fruits[k,0],fruits[k,1],2,2,0xfff29a);a.Dot(fruits[k,0]-1,fruits[k,1]-1,0xffffff);}
                a.Outline(0x283622);
                return a.Finish(id,IsoProjection.PixelsPerUnit,0f);
            }
            // Zerg bio-nutrient basin (whimsical bright-fantasy organic pods).
            a.IsoDiamond(cx,by,rx-2,ry-1,0xa484ac);
            a.Oval(cx,by-2,22,12,0x9e7aa8);
            a.Oval(cx-1,by-3,20,10,0xd4b6dc);
            a.Oval(cx,by-2,14,7,0xebcaf4);
            a.Oval(cx-2,by-3,9,4,0xfff2ff);
            int[,] pods={{cx-11,by-8},{cx+10,by-7},{cx,by-13}};
            for(int k=0;k<3;k++)
            {
                int px=pods[k,0], py=pods[k,1];
                a.Oval(px,py,5,6,0xb28abc);
                a.Oval(px-1,py-1,3,4,0xe8ccf0);
                a.Dot(px-1,py-3,0xffffff);
            }
            a.Dot(cx-4,by-2,0xffffff);a.Dot(cx+4,by-1,0xffe8ff);
            a.Outline(0x322238);
            return a.Finish(id,IsoProjection.PixelsPerUnit,0f);
        }
        internal static Sprite RuinedArch()
        {
            var a=new FieldPixelArt(56,52,11);
            a.Polygon(0x6b7364,2,42,24,33,53,40,30,49);
            a.Polygon(0x9d9a7d,7,40,25,33,49,39,30,46);
            a.Polygon(0xa9a68b,9,18,16,13,39,20,39,38,34,40,34,28,30,23,23,20,19,22,17,28,17,42,9,39);
            a.Polygon(0x727c70,39,20,44,17,44,35,39,38);
            a.Polygon(0xc3bda1,9,17,15,10,18,13,20,11,32,15,34,11,39,14,44,17,39,21);
            for(int j=0;j<5;j++){a.Rect(10,21+j*4,6,1,0x858a76);a.Rect(35,23+j*3,4,1,0x7c8474);}
            a.Rect(12,9,4,6,0xb4b299);a.Rect(16,5,3,8,0xc5c0a3);
            a.Rect(34,11,3,4,0x8f986e);a.Rect(36,13,2,9,0x77875e);
            for(int k=0;k<7;k++){int x=a.rng.Next(8,46),y=a.rng.Next(40,46);a.Rect(x,y,3,2,0x828874);a.Dot(x,y,0xb6ae8e);}
            return a.Finish("Broken arcade",36,.12f);
        }

        // Seamless 128x16 terrain tileset (8 horizontal 16x16 tiles, Point filter, Repeat wrap):
        // 0 GrassA, 1 GrassB, 2 FlowerGrass, 3 DirtRoad, 4 SandA, 5 SandB(rippled), 6 CliffSide, 7 RockTop.
        public static Texture2D GroundAtlas()
        {
            const int tile=16, count=8, w=tile*count, h=tile;
            var pixels=new Color32[w*h];
            Action<int,int,int,int> put=(ti,tx,ty,rgb)=>
            {
                int x=((tx%tile)+tile)%tile;
                int y=((ty%tile)+tile)%tile;
                pixels[(h-1-y)*w + ti*tile + x]=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            };
            Func<int,int,int,int> hash=(x,y,s)=>
            {
                int n=x*374761393 + y*668265263 + s*1442695041;
                n=(n^(n>>13))*1274126177;
                return (n^(n>>16))&255;
            };

            // Tiles 0, 1, 2: shared bright spring meadow base so adjacent tiles blend seamlessly.
            for(int t=0;t<3;t++)
            {
                for(int y=0;y<tile;y++)
                    for(int x=0;x<tile;x++)
                    {
                        double wave=Math.Sin(x*Math.PI/8.0)*0.5 + Math.Cos(y*Math.PI/8.0)*0.5;
                        int n=hash(x,y,10+t);
                        int c=t==1?0x6cba52:0x66b54e;
                        if(wave>0.35 || n>212) c=t==1?0x7ec95c:0x74c256;
                        else if(wave<-0.45 || n<38) c=0x5aa645;
                        put(t,x,y,c);
                    }
            }
            // Tile 0 (GrassA): delicate spring grass tufts.
            int[,] tufts0={{3,4},{11,3},{7,10},{14,12},{2,14}};
            for(int k=0;k<5;k++)
            {
                int gx=tufts0[k,0], gy=tufts0[k,1];
                put(0,gx,gy,0x4a923c);put(0,gx-1,gy-1,0x88d660);put(0,gx+1,gy-1,0x78c658);
            }
            // Tile 1 (GrassB): sunlit clover clusters.
            int[,] clovers={{4,3},{12,6},{6,12},{13,14}};
            for(int k=0;k<4;k++)
            {
                int cx=clovers[k,0], cy=clovers[k,1];
                put(1,cx,cy,0x4d9840);put(1,cx-1,cy,0x8ad864);put(1,cx,cy-1,0x9ae26e);put(1,cx+1,cy,0x78c858);
            }
            // Tile 2 (FlowerGrass): cheerful yellow, white & pink spring wildflowers.
            int[,] flowers={{3,4,0xffe86b,0xe8a428},{11,3,0xfffdf5,0xffd64a},{7,11,0xffa6bd,0xffe6ee},{14,13,0xffe86b,0xfff6b8}};
            for(int k=0;k<4;k++)
            {
                int fx=flowers[k,0], fy=flowers[k,1], petal=flowers[k,2], core=flowers[k,3];
                put(2,fx,fy+1,0x448c38);
                put(2,fx-1,fy,petal);put(2,fx+1,fy,petal);put(2,fx,fy-1,petal);
                put(2,fx,fy,core);
            }

            // Tile 3 (DirtRoad): warm packed ochre earth with subtle pebbles.
            for(int y=0;y<tile;y++)
                for(int x=0;x<tile;x++)
                {
                    double wv=Math.Sin((x+y)*Math.PI/8.0);
                    int n=hash(x,y,33);
                    int c=0xc8a26c;
                    if(wv>0.4 || n>206) c=0xd8b67e;
                    else if(wv<-0.45 || n<44) c=0xb38b56;
                    put(3,x,y,c);
                }
            int[,] pebbles={{3,5},{10,3},{13,10},{6,13}};
            for(int k=0;k<4;k++)
            {
                int px=pebbles[k,0], py=pebbles[k,1];
                put(3,px,py,0xe0d2bc);put(3,px+1,py,0xb8a68e);put(3,px+1,py+1,0x94806a);
            }

            // Tile 4 (SandA): warm sunlit golden-cream sand.
            for(int y=0;y<tile;y++)
                for(int x=0;x<tile;x++)
                {
                    double wv=Math.Sin(x*Math.PI/8.0)*Math.Cos(y*Math.PI/8.0);
                    int n=hash(x,y,44);
                    int c=0xe4c886;
                    if(n>236) c=0xf8ecc0;
                    else if(wv>0.3 || n>198) c=0xf0da9e;
                    else if(wv<-0.35 || n<40) c=0xd2b06e;
                    put(4,x,y,c);
                }

            // Tile 5 (SandB): gentle seamless wind-ripple wave pattern.
            for(int y=0;y<tile;y++)
                for(int x=0;x<tile;x++)
                {
                    double rip=Math.Sin((y*2.0 + Math.Sin(x*Math.PI/8.0)*1.2)*Math.PI/8.0);
                    int n=hash(x,y,55);
                    int c=0xe4c886;
                    if(rip>0.42) c=n>200?0xf8ecc0:0xf2de9e;
                    else if(rip<-0.42) c=0xcda866;
                    put(5,x,y,c);
                }

            // Tile 6 (CliffSide): spring grassy top lip over warm earth & layered cliff stone (horizontally seamless).
            for(int y=0;y<tile;y++)
                for(int x=0;x<tile;x++)
                {
                    int lip=2 + ((x%5==1 || x%5==2)?1:0);
                    if(y<lip)
                    {
                        put(6,x,y,y==0?0x84d25e:y==lip-1?0x46883a:0x64b24c);
                    }
                    else if(y==lip)
                    {
                        put(6,x,y,0x5a402c); // undercut shadow under grass lip
                    }
                    else if(y<6)
                    {
                        int n=hash(x,y,61);
                        put(6,x,y,n>170?0xa87c52:n<60?0x765236:0x926842);
                    }
                    else
                    {
                        // Layered stone strata blocks wrapping seamlessly in X.
                        int row=(y-6)/5;
                        int localY=(y-6)%5;
                        int shift=row*4;
                        int localX=(x+shift)%8;
                        if(localY==4 || localX==7) put(6,x,y,0x484d58);
                        else if(localY==0) put(6,x,y,0xb6afa0);
                        else if(localX==0) put(6,x,y,0xa6a092);
                        else put(6,x,y,hash(x,y,66)>185?0x94928a:0x7c7e82);
                    }
                }

            // Tile 7 (RockTop): bright highland limestone plateau with subtle seams & moss specks.
            for(int y=0;y<tile;y++)
                for(int x=0;x<tile;x++)
                {
                    int n=hash(x,y,77);
                    bool seam=(y==7 && (x<6 || x>10)) || (y==15 && x>=4 && x<=12) || (x==8 && y>=2 && y<=11);
                    int c=0xb8b4a6;
                    if(seam) c=0x74777d;
                    else if((y==8 && (x<6 || x>10)) || (x==9 && y>=2 && y<=11) || n>200) c=0xd2cdc0;
                    else if(n<52) c=0x9c9a90;
                    put(7,x,y,c);
                }
            put(7,3,7,0x68b24c);put(7,4,6,0x8cd662);
            put(7,12,14,0x68b24c);put(7,11,14,0x8cd662);

            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false)
            {
                name="GroundAtlas",
                filterMode=FilterMode.Point,
                wrapMode=TextureWrapMode.Repeat
            };
            tex.SetPixels32(pixels);
            tex.Apply(false,false);
            return tex;
        }
    }
}
