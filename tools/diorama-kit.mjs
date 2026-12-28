// Diorama kit: every 3D building, tree and rock of the HD-2D world, plus its pixel material atlas.
// Original work, no external art. Run from the repository root: node tools/diorama-kit.mjs
import {writeFileSync} from 'node:fs';
import {deflateSync,crc32} from 'node:zlib';
const OUT=process.env.ART_OUT||'game/Assets/Game/Resources/';
// ---------- PNG
const u32=v=>{const b=Buffer.alloc(4);b.writeUInt32BE(v>>>0);return b};
const chunk=(k,d)=>{const b=Buffer.concat([Buffer.from(k),d]);return Buffer.concat([u32(d.length),b,u32(crc32(b))])};
export function png(name,w,h,px){const raw=Buffer.alloc((4*w+1)*h);for(let y=0;y<h;y++)px.copy(raw,(4*w+1)*y+1,y*w*4,(y+1)*w*4);
 writeFileSync(OUT+name+'.png',Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',Buffer.concat([u32(w),u32(h),Buffer.from([8,6,0,0,0])])),chunk('IDAT',deflateSync(raw,{level:9})),chunk('IEND',Buffer.alloc(0))]))}
const hash=(x,y,s=0)=>{let n=Math.imul((x|0)*374761393+(y|0)*668265263^(s|0)*1274126177,1103515245);n^=n>>>13;n=Math.imul(n,1540483477);return((n^n>>>15)>>>0)/4294967296};
const vn=(x,y,s,per=0)=>{const i=Math.floor(x),j=Math.floor(y),f=t=>t*t*(3-2*t),u=f(x-i),v=f(y-j),m=a=>per?((a%per)+per)%per:a,h=(a,b)=>hash(m(a),m(b),s);
 return(h(i,j)*(1-u)+h(i+1,j)*u)*(1-v)+(h(i,j+1)*(1-u)+h(i+1,j+1)*u)*v};
// ---------- material atlas: 8 x 4 tiles of 128 px, 64 px per world unit, all tiles wrap
export const T=128,COLS=8,ROWS=4;
const atlas=Buffer.alloc(T*COLS*T*ROWS*4);
const M={brick:0,cobble:1,plaster:2,timber:3,slate:4,clay:5,plank:6,rock:7,grass:8,dirt:9,sand:10,snow:11,leaf:12,bark:13,cloth:14,gold:15,window:16,door:17,crystal:18,white:19,iron:20,thatch:21,flower:22,chitin:23,flesh:24,water:25,glow:26,pine:27,crop:28,ink:29,ivory:30,scale:31};
const hex=c=>[parseInt(c.slice(0,2),16),parseInt(c.slice(2,4),16),parseInt(c.slice(4,6),16)];
const ramp=s=>s.split(' ').map(hex);
function tile(m,f){const ox=m%COLS*T,oy=Math.floor(m/COLS)*T;for(let y=0;y<T;y++)for(let x=0;x<T;x++){const c=f(x,y);const o=((oy+y)*T*COLS+ox+x)*4;atlas[o]=c[0];atlas[o+1]=c[1];atlas[o+2]=c[2];atlas[o+3]=c[3]??255}}
const pick=(r,v)=>r[Math.max(0,Math.min(r.length-1,Math.floor(v)))];
// stones in rows: returns distance to joint, id
function courses(x,y,bw,bh,jit,s){const row=Math.floor(y/bh),n=Math.round(T/bw),off=(row&1)*bw/2+hash(row,0,s)*bw*.3;let xx=((x+off)%T+T)%T;const i=Math.floor(xx/bw);
 const cut=k=>k*bw+(k%n?((hash(k%n,row,s)-.5)*bw*jit):0);let a=i;if(xx<cut(i))a=i-1;else if(xx>=cut(i+1))a=i+1;const l=cut(a),r=cut(a+1);return{u:xx-l,w:r-l,v:y-row*bh,h:bh,id:hash(((a%n)+n)%n,row,s+7),row}}
function masonry(r,bw,bh,jit,s,wear=1){return(x,y)=>{const c=courses(x,y,bw,bh,jit,s),e=Math.min(c.u,c.w-1-c.u),t=c.v,b=c.h-1-c.v;
 if(e<1&&t>=0||b<1)return pick(r,0+(hash(x,y,s)>.7?1:0));
 let v=2.2+c.id*1.9;if(t<1)v+=1.6;if(c.u<2)v+=.7;if(b<2)v-=1.3;if(c.w-1-c.u<2)v-=.9;v+=(vn(x/5,y/5,s,0)-.5)*1.5*wear;if(hash(x,y,s+3)>.93)v-=1.2;if(t<2&&e<2&&hash(c.row,c.id*99,s)>.4)v=.6;return pick(r,v)}}
tile(M.brick,masonry(ramp('2f2a2c 4a4240 6b5f56 8b7c6a ab9a7f c9b896 e2d4b0'),21.34,12.8,.35,11));
tile(M.white,masonry(ramp('4b5563 6d7a88 94a2ab b6c2c4 d2dad6 e8ece2 fbf9ef'),32,16,.2,21,.5));
// cobbles: voronoi
function cobble(r,cell,s,flat=1){const n=T/cell;return(x,y)=>{let a=99,b=99,id=0,dx=0,dy=0;const cx=Math.floor(x/cell),cy=Math.floor(y/cell);
 for(let j=-1;j<=1;j++)for(let i=-1;i<=1;i++){const gx=((cx+i)%n+n)%n,gy=((cy+j)%n+n)%n,px=(cx+i+.15+.7*hash(gx,gy,s))*cell,py=(cy+j+.15+.7*hash(gx,gy,s+1))*cell,d=Math.hypot(x-px,(y-py)*1.25);if(d<a){b=a;a=d;id=hash(gx,gy,s+2);dx=x-px;dy=y-py}else if(d<b)b=d}
 const e=b-a;if(e<1.3)return pick(r,hash(x,y,s)>.6?1:0);let v=2+id*1.8*flat-(dx+dy*1.4)/cell*2.6;if(e<2.6)v-=.7;v+=(hash(x>>1,y>>1,s)-.5)*.9;return pick(r,v)}}
tile(M.cobble,cobble(ramp('2b2624 433b35 62574a 80725c 9c8d71 b7a888 d0c3a2'),10.6667,31));
tile(M.plaster,(x,y)=>{const r=ramp('8a7350 a98f63 c6ad7c dcc797 ecdcb2 f6ecca');let v=3.2+(vn(x/16,y/16,41,8)-.5)*2.4+(vn(x/4,y/4,42,32)-.5)*1.5;if(hash(x,y,43)>.95)v-=1.3;if(vn(x/9,y/26,44)>.78)v-=1.2;return pick(r,v)});
const grain=(r,s,pw)=>(x,y)=>{const p=Math.floor(x/pw),u=x-p*pw;if(u<1)return r[0];let v=2.1+hash(p,0,s)*1.4+(vn(x*.7,y/18+hash(p,1,s)*20,s)-.5)*2.4+(u<2?1:0)-(u>pw-2?1:0);const kx=pw/2,ky=hash(p,2,s)*T,d=Math.hypot(u-kx,(y-ky)*.5);if(d<2.6)v=d<1.2?.4:1;if((y+Math.floor(hash(p,3,s)*T))%64<1)v=.3;return pick(r,v)};
tile(M.timber,grain(ramp('1d1310 2e1d16 45291c 5e3a25 7a4e30 94653e'),51,16));
tile(M.plank,grain(ramp('2b1b14 47301f 65452b 835d39 a0774a b98f5d'),52,12.8));
function shingles(r,s,w,h){return(x,y)=>{const row=Math.floor(y/h),off=(row&1)*w/2,n=T/w,xx=(x+off)%T,i=Math.floor(xx/w),u=xx-i*w,v0=y-row*h,id=hash(i%n,row,s),lip=h-1-(id>.7?1:0);if(v0>=lip)return r[0];if(u<1)return pick(r,.6);
 let v=1.9+id*2.2+(v0/h)*1.7-(v0<2?1.7:0);if(v0>=lip-1)v+=1;if(u>w-2)v-=.8;if(hash(x,y,s+4)>.9)v-=1;if(id>.93)v-=1.6;return pick(r,v)}}
tile(M.slate,shingles(ramp('0e2028 18353f 235059 336d74 4c8b8d 73aca6 a3cbbd'),61,12.8,10.6667));
tile(M.clay,shingles(ramp('2a1014 48191a 6e2823 933c2c b4553a d07a52 e6a878'),62,12.8,10.6667));
tile(M.rock,(x,y)=>{const r=ramp('29242a 3f3840 585057 736a68 92877b b0a48e cdc1a4 e4dabd');const w=vn(x/18,y/18,71)*9,yy=(y+w+T)%T;const c=courses(x+vn(x/11,y/9,72)*7,yy,32,16,.7,73);let v=3.1+c.id*1.6-(c.v/c.h)*2.6+(vn(x/5,y/3,74)-.5)*2.4;if(c.v<2)v+=1.6;if(c.v>c.h-3)v=.8+hash(x,y,3);if(c.u<1.5)v-=1.6;if(hash(x>>1,y,75)>.92)v-=1;return pick(r,v)});
tile(M.grass,(x,y)=>{const r=ramp('1f2c1b 2b3d21 3a5028 4d642f 647a39 82924a a6ac62');let v=2.7+(vn(x/21.33,y/21.33,81,6)-.5)*2.2+(vn(x/5.333,y/5.333,82,24)-.5)*1.6;const bx=x>>1,by=Math.floor((y+hash(bx,0,84)*8)/5),bb=hash(bx,by,85);v+=bb>.72?((y+Math.floor(hash(bx,0,84)*8))%5<2?1.7:-.4):bb<.2?-1:0;const f=hash(x>>1,y>>1,83);if(f>.9978)return hex('d8cf9a');if(f>.9962)return hex('b98aa0');return pick(r,v)});
tile(M.dirt,(x,y)=>{const r=ramp('3a2a20 523c2b 6c5139 876847 a2805a bd9c72');let v=2.4+(vn(x/16,y/16,91,8)-.5)*2+(vn(x/4,y/4,92,32)-.5)*1.4;const p=hash(x>>2,y>>2,93);if(p>.93)v+=(x&3)<2&&(y&3)<2?1.9:-1.2;return pick(r,v)});
tile(M.sand,(x,y)=>{const r=ramp('8f6d42 ab8752 c4a268 d8ba80 e7cf9b f3e2b8');const d=Math.sin((y+Math.sin(x/T*Math.PI*4)*5+vn(x/16,y/16,94,8)*9)/T*Math.PI*2*9);return pick(r,2.7+d*1.05+(hash(x,y,95)-.5)*1.1+(vn(x/21.33,y/21.33,96,6)-.5)*1.4)});
tile(M.snow,(x,y)=>pick(ramp('8fa5c6 adc0da c9d8ea e0eaf5 f3f8fc ffffff'),3.4+(vn(x/16,y/10.67,97,0)-.5)*3+(hash(x,y,98)-.5)*.9));
// leaves: overlapping clumps with lit tops
function leaves(r,s,cell){const n=T/cell;return(x,y)=>{let best=-9,v=0;for(let j=-1;j<=2;j++)for(let i=-1;i<=1;i++){const cx=Math.floor(x/cell)+i,cy=Math.floor(y/cell)+j,gx=((cx%n)+n)%n,gy=((cy%n)+n)%n,px=(cx+.1+.8*hash(gx,gy,s))*cell,py=(cy+.1+.8*hash(gx,gy,s+1))*cell,R=cell*(.62+.3*hash(gx,gy,s+2)),d=Math.hypot(x-px,(y-py)*1.15);if(d<R){const z=cy*10+hash(gx,gy,s+3)*6;if(z>best){best=z;const lx=(px-x)/R,ly=(py-y)/R;v=2.5+lx*1.2+ly*2.4+(d>R-1.4?-1.7:0)+(hash(gx,gy,s+4)-.5)*1.2}}}
 if(best<-8)return r[0];if(hash(x,y,s+5)>.86)v+=hash(y,x,s)>.5?1:-1;return pick(r,v)}}
tile(M.leaf,leaves(ramp('141f19 20331f 324a25 4a6630 688338 8ea24c b9bf6c'),101,10.6667));
tile(M.pine,(x,y)=>{const r=ramp('0f2023 18332f 23493c 33634a 4a7f58 6f9f6c');const c=courses(x,y,8,10.6667,.5,103),k=Math.abs(c.u/c.w-.5)*2;let v=3.6-c.v/c.h*3+(c.v<c.h*(1-k)*.95?1:-1.3)+c.id;return pick(r,v)});
tile(M.flower,leaves(ramp('5b2a45 86395e b1527c d47a9c eaa5bb f8cfd8 fff0ec'),104,8));
tile(M.bark,(x,y)=>{const r=ramp('1f1613 35241c 4e3627 6a4b34 866446 a3805c');const w=x+Math.sin(y/T*Math.PI*4)*4;return pick(r,2.4+(vn(w/3.2,y/22,111)-.5)*4.4+(hash(x,y,112)-.5)*.8)});
tile(M.cloth,(x,y)=>{const r=ramp('4a1018 6d1720 93222a b83a36 d65b49');let v=2.2+Math.sin(x/T*Math.PI*8)*1.1+(hash(x,y,121)-.5)*.5;const cx=Math.abs((x%64)-32),cy=Math.abs((y%64)-30);if(cx+cy*.7<13&&cx+cy*.7>9||cx<1.5&&cy<15||cy<1.5&&cx<9)return pick(ramp('9a6a26 d9a441 f4d57c'),1.4+Math.sin(x/T*Math.PI*8));if((x%64)<3||(x%64)>60)return hex('d9a441');return pick(r,v)});
tile(M.gold,(x,y)=>pick(ramp('5a3514 8c581d c08a2e e5b94e f8de8a fff6cf'),2.6+(vn(x/6,y/6,131)-.5)*3+(y%16<2?1.4:y%16>13?-1.3:0)));
tile(M.iron,(x,y)=>{const r=ramp('17191f 262a33 3a404c 555d6b 78828f a4adb5');let v=2.1+(vn(x/6,y/6,141)-.5)*2;if(y%32<2)v+=1.6;if(y%32>29)v-=1.3;if(Math.hypot(x%16-8,y%32-8)<2)v+=1.8;return pick(r,v)});
tile(M.thatch,(x,y)=>{const r=ramp('3b2814 5d4220 82602e a7823f c8a556 e2c67a');const row=Math.floor(y/21.34),v0=y-row*21.34;return pick(r,2.4+(vn(x/1.6,y/14,151)-.5)*3.6+(v0>17?-2:v0<4?.9:0))});
tile(M.crystal,(x,y)=>{const r=ramp('0f4a5c 14748a 1ea6b4 4fd3d0 9df2e4 ebfff8');const a=Math.floor((x+y*.45)/14),b=Math.floor((x-y*.6+400)/19);return pick(r,1+hash(a,b,161)*4+((x+y*.45)%14<1.2?2:0))});
tile(M.chitin,(x,y)=>{const r=ramp('150f1e 251a33 3b2a4c 573d69 77578a a07fae');const c=courses(x,y,21.334,12.8,.3,171),k=(c.u/c.w-.5)*2;let v=3.6-(c.v/c.h)*2.8-Math.abs(k)*1.2+(1-k*k>c.v/c.h?.7:-1.4)+(hash(x,y,172)-.5)*.8;return pick(r,v)});
tile(M.flesh,(x,y)=>{const r=ramp('2b1026 4a183a 712850 9b4069 c46a86 e6a3a8');const v=vn(x/14,y/14,181)*4+Math.sin(vn(x/20,y/20,182)*22)*1.3;return pick(r,1.2+v)});
tile(M.water,(x,y)=>pick(ramp('16424f 1d5a66 2a7680 43959a 77bdb8 c8ebdc'),2+(vn(x/16,y/8,191,0)-.5)*2.4+(Math.sin((y+Math.sin(x/T*6.283*2)*6)/T*6.283*8)>.86?1.8:0)));
tile(M.glow,(x,y)=>pick(ramp('d98a2c f2b44a ffd978 fff0b4 fffbe6'),4.9-Math.hypot(x%32-16,y%32-16)/5));
tile(M.ink,(x,y)=>pick(ramp('0b0a10 14121b 1d1a26'),hash(x>>1,y>>1,1)*3));
tile(M.ivory,(x,y)=>pick(ramp('83735c a8967a c9b999 e3d7ba f5eed8'),2.7+(vn(x/7,y/3,201)-.5)*3));
tile(M.scale,shingles(ramp('300d15 531420 7d1f27 a8332d cd5337 ea8650 ffc285'),205,10.6667,8));
tile(M.crop,(x,y)=>{const r=ramp('5b3d1c 85612a ae8737 d3b04c ecd57a fbf0b4');const k=x%8,h=hash(x>>3,y>>4,211);return pick(r,1.7+(vn(x/1.4,y/9,212)-.5)*3+(k<4?1.3:-.4)+h)});
// window (64x64 panel repeated): leaded glass, green shutters, flower box
tile(M.window,(x,y)=>{x%=64;y%=64;const tb=ramp('2e1d16 5e3a25 8a5b38'),g=ramp('1c3f33 2c5f49 43805d 6ba274'),gl=ramp('27303f 4b5a63 8d8f73 d8c27a fbe9a8');
 if(y>50){if(y>58)return x>8&&x<55?pick(tb,hash(x,y,1)*2+.6):[0,0,0,0];const f=hash(x>>1,y>>1,221);return x>6&&x<57?(f>.62?pick(ramp('b1527c eaa5bb fff0ec'),hash(x,y,3)*3):f>.3?pick(g,1+f*3):tb[0]):[0,0,0,0]}
 if(y<4)return x>2&&x<61?tb[y<1?2:1]:[0,0,0,0];
 if(x<15||x>48){const u=x<15?x:63-x;if(u<2)return[0,0,0,0];if(u==2||u==14||y<6||y>48)return g[0];return pick(g,1.2+(y%5<1?-1:y%5<2?1.4:.4)+(x<15?.5:0))}
 if(x<18||x>45||y<7||y>47)return tb[x==18||y==6?2:1];if(x==31||x==32||y==26||y==27)return tb[1];
 const d=(x+y)%7==0||(x-y+70)%7==0;return d?gl[0]:pick(gl,1.6+(1-y/48)*2.1+hash(x>>2,y>>2,222)*1.2)});
// arched door
tile(M.door,(x,y)=>{x%=64;y%=64;const st=ramp('38322f 5b5148 83765f a89a7a cbbf9b'),w=ramp('1a1512 30241b 4b3724 6a5034'),dx=x-31.5,arc=y<26?Math.hypot(dx,(y-26)*1.0):Math.abs(dx);
 if(arc>30)return[0,0,0,0];if(arc>20.5){const a=y<26?Math.floor(Math.atan2(y-26,dx)*4.2):Math.floor(y/8)+(dx>0?9:0);const seam=y<26?((Math.atan2(y-26,dx)*4.2)%1+1)%1<.12:y%8<1;return seam||arc>29?st[0]:pick(st,1.7+hash(a,3,231)*1.8+(dx<0?.7:-.3)+(arc<22?-1:0))}
 if(arc>19)return hex('0d0b0d');const p=Math.floor((x+2)/7);if((x+2)%7<1)return w[0];if(y==18||y==19||y==46||y==47)return hex(y%2?'2b2f38':'6b7480');if(Math.hypot(x-43,y-36)<2)return hex('d9a441');return pick(w,1.3+hash(p,0,232)+(vn(x,y/9,233)-.5)*2)});
png('DioramaKit',T*COLS,T*ROWS,atlas);

// ---------- geometry
export const models={};
const UVU=1.28; // world units per 128 px tile
let V,I,ao=true,tint=[1,1,1];
const vsub=(a,b)=>[a[0]-b[0],a[1]-b[1],a[2]-b[2]],cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]],norm=a=>{const l=Math.hypot(...a)||1;return a.map(v=>v/l)};
let XF=[[0,0,0,1,0]]; // translate xyz, scale, yaw
const place=(p)=>{for(let i=XF.length-1;i>=0;i--){const[x,y,z,s,a]=XF[i],c=Math.cos(a),n=Math.sin(a);p=[x+s*(p[0]*c+p[2]*n),y+s*p[1],z+s*(-p[0]*n+p[2]*c)]}return p};
const at=(x,y,z,s,a,f)=>{XF.push([x,y,z,s,a]);f();XF.pop()};
const withTint=(c,f)=>{const o=tint;tint=c;f();tint=o};
// Polygon with outward side given by a point inside the solid; flat normal; uv from the face plane unless given.
function face(P,mat,{inside=null,uv=null,n=null,shade=1,double=false,up=false}={}){
 let W=P.map(place),N=n||norm(cross(vsub(W[1],W[0]),vsub(W[2],W[0])));
 if(inside){const c=place(inside);if(N[0]*(W[0][0]-c[0])+N[1]*(W[0][1]-c[1])+N[2]*(W[0][2]-c[2])<0){N=N.map(v=>-v)}}
 const base=V.length;
 let ux,uy;if(mat==M.rock||mat==M.snow){const a=N.map(Math.abs);if(a[1]>.74){ux=[1,0,0];uy=[0,0,-1]}else if(a[0]>a[2]){ux=[0,0,1];uy=[0,1,0]}else{ux=[1,0,0];uy=[0,1,0]}}else if(Math.abs(N[1])>.92){ux=[1,0,0];uy=[0,0,-1]}else{ux=norm(cross([0,1,0],N));uy=norm(cross(N,ux))}
 W.forEach((p,i)=>{const q=uv?uv[i]:[(p[0]*ux[0]+p[1]*ux[1]+p[2]*ux[2])/UVU,-(p[0]*uy[0]+p[1]*uy[1]+p[2]*uy[2])/UVU];
  let s=shade;if(ao)s*=.62+.38*Math.min(1,Math.max(0,p[1])/.42);V.push([...p,...(up?norm([N[0]*.5,Math.abs(N[1])*.5+.8,N[2]*.5]):N),q[0],q[1],mat,tint[0]*s,tint[1]*s,tint[2]*s])});
 const g=cross(vsub(W[1],W[0]),vsub(W[2],W[0])),f=g[0]*N[0]+g[1]*N[1]+g[2]*N[2]>0;
 // Unity front faces are clockwise when seen from outside (left-handed): cross product along +N with this order
 for(let i=1;i<P.length-1;i++)f?I.push(base,base+i,base+i+1):I.push(base,base+i+1,base+i);
 if(double){const b2=V.length;for(let i=0;i<P.length;i++){const v=[...V[base+i]];v[3]*=-1;v[4]*=-1;v[5]*=-1;V.push(v)}for(let i=1;i<P.length-1;i++)f?I.push(b2,b2+i+1,b2+i):I.push(b2,b2+i,b2+i+1)}}
function box(x0,y0,z0,x1,y1,z1,mat,o={}){const c=[(x0+x1)/2,(y0+y1)/2,(z0+z1)/2],k={inside:c,...o};
 face([[x0,y0,z0],[x1,y0,z0],[x1,y1,z0],[x0,y1,z0]],mat,k);face([[x0,y0,z1],[x1,y0,z1],[x1,y1,z1],[x0,y1,z1]],mat,k);
 face([[x0,y0,z0],[x0,y0,z1],[x0,y1,z1],[x0,y1,z0]],mat,k);face([[x1,y0,z0],[x1,y0,z1],[x1,y1,z1],[x1,y1,z0]],mat,k);
 face([[x0,y1,z0],[x1,y1,z0],[x1,y1,z1],[x0,y1,z1]],o.top??mat,k)}
const ring=(x,y,z,r,n,a=0)=>Array.from({length:n},(_,i)=>{const t=a+i/n*Math.PI*2;return[x+Math.cos(t)*r,y,z+Math.sin(t)*r]});
function drum(x,y0,z,r0,r1,h,n,mat,{cap=mat,smooth=true,a=Math.PI/n}={}){const A=ring(x,y0,z,r0,n,a),B=ring(x,y0+h,z,r1,n,a),c=[x,y0+h/2,z],R=Math.max(.5,Math.round((r0+r1)*Math.PI/UVU*2)/2)/n;
 for(let i=0;i<n;i++){const j=(i+1)%n;face([A[i],A[j],B[j],B[i]],mat,{inside:c,uv:[[i*R,h/UVU],[(i+1)*R,h/UVU],[(i+1)*R,0],[i*R,0]]})}
 if(cap>=0&&r1>.01)face(B,cap,{inside:c})}
function cone(x,y,z,r,h,n,mat,flare=0,a=Math.PI/n){const c=[x,y,z],mid=flare?.42:0,R=Math.max(.5,Math.round(r*2*Math.PI/UVU*2)/2)/n;const A=ring(x,y,z,r,n,a),B=ring(x,y+h*mid,z,r*(1-mid)*(1-flare),n,a);
 for(let i=0;i<n;i++){const j=(i+1)%n;if(flare)face([A[i],A[j],B[j],B[i]],mat,{inside:c,uv:[[i*R,h/UVU],[(i+1)*R,h/UVU],[(i+1)*R,h*(1-mid)/UVU],[i*R,h*(1-mid)/UVU]]});
 const P=flare?B:A;face([P[i],P[j],[x,y+h,z]],mat,{inside:c,uv:[[i*R,h*(1-mid)/UVU],[(i+1)*R,h*(1-mid)/UVU],[(i+.5)*R,0]]})}
 face(A.slice().reverse(),M.ink,{n:[0,-1,0]})}
const finial=(x,y,z,s=1,m=M.gold)=>{drum(x,y,z,.018*s,.012*s,.16*s,5,m);cone(x,y+.13*s,z,.045*s,.12*s,4,m);};
function flag(x,y,z,h=.55,w=.36,yaw=0){at(x,y,z,1,yaw,()=>{drum(0,0,0,.016,.012,h,5,M.gold);const n=5;for(let i=0;i<n;i++){const a=i/n,b=(i+1)/n,z0=Math.sin(a*6)*.045*a,z1=Math.sin(b*6)*.045*b,t=h-.03;face([[a*w,t-.02*a,z0],[b*w,t-.02*b,z1],[b*w,t-.24+.05*b,z1],[a*w,t-.24+.05*a,z0]],M.cloth,{double:true,uv:[[a*.5,0],[b*.5,0],[b*.5,.42],[a*.5,.42]]})}})}
function panel(cx,y0,z,w,h,mat,yaw=0,off=.012){at(cx,0,z,1,yaw,()=>face([[-w/2,y0,-off],[w/2,y0,-off],[w/2,y0+h,-off],[-w/2,y0+h,-off]],mat,{n:null,inside:[0,y0+h/2,1],uv:[[0.002,.498],[.498,.498],[.498,.002],[.002,.002]],shade:1.06}))}
const banner=(cx,y0,z,w,h,yaw=0)=>at(cx,0,z,1,yaw,()=>{face([[-w/2,y0+w*.4,-.03],[0,y0,-.035],[w/2,y0+w*.4,-.03],[w/2,y0+h,-.02],[-w/2,y0+h,-.02]],M.cloth,{inside:[0,y0+h/2,1],uv:[[0,.45],[.25,.5],[.5,.45],[.5,0],[0,0]]});box(-w/2-.03,y0+h-.02,-.045,w/2+.03,y0+h+.02,-.005,M.gold)});
// gable roof, ridge along x; half-width d in z
function gable(x0,x1,z0,z1,y,h,mat,{over=.1,th=.07,endMat=M.plaster,frame=true}={}){const zc=(z0+z1)/2,a=x0-over,b=x1+over,s0=z0-over,s1=z1+over,drop=h*over/((z1-z0)/2),yy=y-drop,L=Math.hypot(zc-s0,h+drop)/UVU,inside=[(a+b)/2,y,zc];
 face([[a,yy,s0],[b,yy,s0],[b,y+h,zc],[a,y+h,zc]],mat,{inside,uv:[[a/UVU,L],[b/UVU,L],[b/UVU,0],[a/UVU,0]]});
 face([[a,yy,s1],[b,yy,s1],[b,y+h,zc],[a,y+h,zc]],mat,{inside,uv:[[a/UVU,L],[b/UVU,L],[b/UVU,0],[a/UVU,0]]});
 for(const x of[x0,x1])face([[x,y,z0],[x,y,z1],[x,y+h*(1-0.02),zc]],endMat,{inside:[(x0+x1)/2,y,zc]});
 for(const x of[a,b]){const o=x==a?-1:1;for(const s of[s0,s1]){const N=[[x,yy-th,s],[x,y+h-th,zc],[x,y+h+.02,zc],[x,yy+.02,s]];face(N,M.timber,{inside:[x-o,y,zc],shade:1.15});face([[x,yy-th,s],[x-o*.05,yy-th,s],[x-o*.05,y+h-th,zc],[x,y+h-th,zc]],M.timber,{n:[0,-1,0]})}}
 face([[a,yy-th,s0],[b,yy-th,s0],[b,yy+.015,s0],[a,yy+.015,s0]],M.timber,{inside});
 box(a-.02,y+h-.03,zc-.04,b+.02,y+h+.045,zc+.04,mat==M.slate?M.iron:M.timber,{shade:.95});
 if(frame)for(const x of[x0,x1]){const o=x==x0?-.02:.02;const X=(z,yb,z2,y2,t=.035)=>{const d=norm([0,y2-yb,z2-z]),p=[0,-d[2],d[1]];face([[x+o,yb+p[1]*t,z+p[2]*t],[x+o,yb-p[1]*t,z-p[2]*t],[x+o,y2-p[1]*t,z2-p[2]*t],[x+o,y2+p[1]*t,z2+p[2]*t]],M.timber,{inside:[(x0+x1)/2,y,zc]})};
  X(z0,y+.03,z1,y+.03,.045);X(zc,y,zc,y+h*.95);X(z0+(zc-z0)*.45,y,zc,y+h*.5);X(z1-(z1-zc)*.45,y,zc,y+h*.5)}}
// timber-framed storey on the front/back/sides
function framed(x0,y0,z0,x1,y1,z1,n=3){box(x0,y0,z0,x1,y1,z1,M.plaster);const t=.045,o=.022;for(const z of[z0-o,z1+o-.0]){const c=[(x0+x1)/2,(y0+y1)/2,(z0+z1)/2];
  const q=(a,b,c2,d)=>box(a,b,Math.min(z,z+(z<c[2]?.03:-.03)),c2,d,Math.max(z,z+(z<c[2]?.03:-.03)),M.timber);
  q(x0-o,y0,x1+o,y0+t*1.6);q(x0-o,y1-t*1.6,x1+o,y1);for(let i=0;i<=n;i++){const x=x0+(x1-x0)*i/n;q(x-t,y0,x+t,y1)}}
 for(const x of[x0-o,x1+o]){const q=(a,b,c2,d)=>box(Math.min(x,x+(x<0?.03:-.03)),b,a,Math.max(x,x+(x<0?.03:-.03)),d,c2,M.timber);q(z0,y0,z1,y0+t*1.6);q(z0,y1-t*1.6,z1,y1);for(let i=0;i<=2;i++){const z=z0+(z1-z0)*i/2;q(z-t,y0,z+t,y1)}}}
function crenels(x0,x1,z0,z1,y,mat,step=.17){const w=.09,h=.11,t=.07;box(x0-.03,y-.05,z0-.03,x1+.03,y,z1+.03,mat);for(const z of[z0-.02,z1+.02-t])for(let x=x0-.03;x<x1;x+=step)box(x,y,z,Math.min(x+w,x1+.03),y+h,z+t,mat);for(const x of[x0-.02,x1+.02-t])for(let z=z0+step*.6;z<z1-.1;z+=step)box(x,y,z,x+t,y+h,z+w,mat)}
function roundCrenels(x,y,z,r,mat,n=9){drum(x,y-.08,z,r*.98,r*1.14,.08,12,mat);drum(x,y,z,r*1.14,r*1.14,.03,12,mat);for(let i=0;i<n;i++){const a=i/n*Math.PI*2;at(x+Math.cos(a)*r*1.05,y+.02,z+Math.sin(a)*r*1.05,1,-a,()=>box(-.035,0,-.05,.035,.11,.05,mat))}}
// ---------- foliage & rock blobs
function blob(x,y,z,rx,ry,rz,mat,seed,rough=.22,seg=9,rings=6){const P=[];for(let j=0;j<=rings;j++){const row=[];for(let i=0;i<seg;i++){const v=j/rings*Math.PI,u=(i+(j&1)*.5)/seg*Math.PI*2,k=1-rough/2+rough*hash(j==0||j==rings?0:i,j,seed);row.push([x+Math.sin(v)*Math.cos(u)*rx*k,y+Math.cos(v)*ry*k,z+Math.sin(v)*Math.sin(u)*rz*k])}P.push(row)}
 const c=[x,y,z];for(let j=0;j<rings;j++)for(let i=0;i<seg;i++){const k=(i+1)%seg,a=P[j][i],b=P[j][k],d=P[j+1][i],e=P[j+1][k];const S=p=>.66+.42*((p[1]-(y-ry))/(2*ry));
  const quad=(j&1)?[[a,b,e],[a,e,d]].map(t=>t):[[a,b,d],[b,e,d]];const t2=(j&1)?[[a,b,d],[b,e,d]]:quad;for(const t of(j&1?[[a,b,d],[b,e,d]]:[[a,b,d],[b,e,d]])){if(j==0&&t[0]===a&&t[1]===b)continue;if(j==rings-1&&t[1]===e)continue;const s=(S(t[0])+S(t[1])+S(t[2]))/3;face(t,mat,{inside:c,shade:s,up:mat==M.leaf||mat==M.flower})}}}
function trunk(x,z,h,r,lean=0,mat=M.bark){drum(x,0,z,r*1.7,r,h*.18,7,mat,{cap:-1});drum(x,h*.18,z,r,r*.72,h*.82,7,mat,{cap:-1});for(let i=0;i<4;i++){const a=i*1.57+.6;at(x,0,z,1,a,()=>face([[r*.8,0,-.03],[r*2.6,0,0],[r*.8,0,.05],[r*.7,h*.14,0]],mat,{double:true}))}}
function model(name,f){V=[];I=[];XF=[[0,0,0,1,0]];tint=[1,1,1];f();models[name]={V,I}}

// ---------- nature
for(let k=0;k<4;k++)model('tree'+k,()=>{ao=false;const h=.62+.14*hash(k,1,5);trunk(0,0,h,.062);const n=7;blob(0,h+.36,0,.40,.36,.38,M.leaf,k*31+1,.3);
 for(let i=0;i<n;i++){const a=i/n*6.283+k,r=.30+.06*hash(i,k,6);blob(Math.cos(a)*r,h+.10+.22*hash(i,k,7),Math.sin(a)*r,.25,.21,.24,M.leaf,k*31+i+3,.32,8,5)}blob(.05,h+.66,.02,.24,.21,.23,M.leaf,k*31+20,.3,8,5);ao=true});
for(let k=0;k<2;k++)model('blossom'+k,()=>{ao=false;const h=.6;trunk(0,0,h,.05);for(let i=0;i<7;i++){const a=i*2.4+k,r=i?.27:0;blob(Math.cos(a)*r,h+.2+.3*hash(i,k,8),Math.sin(a)*r,.27,.21,.26,M.flower,k*17+i,.34,8,5)}ao=true});
for(let k=0;k<3;k++)model('pine'+k,()=>{ao=false;const H=1.25+.25*k;trunk(0,0,.3,.05);for(let i=0;i<5;i++){const t=i/5,y=.2+t*(H-.35),r=.44*(1-t*.82)*(1+.08*hash(i,k,9));cone(0,y,0,r,(H-.2)*.36,9,M.pine,.12,hash(i,k,3)*3)}ao=true});
model('bush',()=>{ao=false;for(const[x,z,r,s]of[[0,0,.2,1],[.16,.05,.15,2],[-.15,-.03,.16,3]])blob(x,r*.7,z,r,r*.85,r,M.leaf,s*7,.34,8,5);ao=true});
model('stump',()=>{drum(0,0,0,.12,.09,.13,8,M.bark,{cap:M.plank})});
function boulders(seed,list){ao=false;for(const[x,y,z,r,h]of list)ledge(x,y,z,r,h,seed++);ao=true}
// stacked, rounded strata like weathered sea cliffs
function ledge(x,y,z,r,h,seed,mat=M.rock,top=mat){const n=9,layers=Math.max(2,Math.round(h/.2));let py=y;for(let l=0;l<layers;l++){const t=l/layers,rr=r*(1-t*.42)*(1-.12*hash(l,seed,1)),hh=h/layers,ox=(hash(l,seed,2)-.5)*r*.22,oz=(hash(l,seed,3)-.5)*r*.22;
  const A=[],B=[],C=[],D=[];for(let i=0;i<n;i++){const a=i/n*6.283,k=.84+.3*hash(i,l,seed);const p=(q,yy)=>[x+ox+Math.cos(a)*rr*k*q,yy,z+oz+Math.sin(a)*rr*k*q];A.push(p(.9,py));B.push(p(1.03,py+hh*.35));C.push(p(1,py+hh*.78));D.push(p(.84,py+hh*1.02))}
  const c=[x+ox,py+hh*.4,z+oz];for(let i=0;i<n;i++){const j=(i+1)%n;face([A[i],A[j],B[j],B[i]],mat,{inside:c,shade:.62});face([B[i],B[j],C[j],C[i]],mat,{inside:c,shade:.95});face([C[i],C[j],D[j],D[i]],top,{inside:c,shade:1.12})}face(D,top,{inside:c,shade:1.12});py+=hh*.96}}
model('rock0',()=>boulders(3,[[0,0,0,.27,.34],[.22,0,-.1,.15,.17],[-.2,0,-.12,.13,.14]]));
model('rock1',()=>boulders(13,[[0,0,0,.24,.5],[.2,0,.06,.17,.26],[-.19,0,-.06,.18,.22]]));
model('ore',()=>{boulders(23,[[0,0,0,.28,.3]]);withTint([1.1,1.25,1.5],()=>{for(let i=0;i<5;i++){const a=i*1.3;at(Math.cos(a)*.15,.14,Math.sin(a)*.13,1,a,()=>{cone(0,0,0,.05,.24+.08*hash(i,1,4),5,M.iron,0)})}})});
// mountains: a carved height field with ridges, cliffs, snow and scree
for(let k=0;k<5;k++)model('peak'+k,()=>{ao=false;const N=22,R=[1.02,.96,1.1,.9,1.0][k],H=[2.5,1.9,3.1,1.5,2.2][k],s=k*50+7,tops=[[0,0,1]];for(let i=0;i<3;i++)tops.push([(hash(i,k,31)-.5)*1.1*R,(hash(i,k,32)-.5)*.9*R,.45+.35*hash(i,k,33)]);
 const ht=(x,z)=>{let m=0;for(const[tx,tz,th]of tops){const dx=x-tx,dz=z-tz,a=Math.atan2(dz,dx),d=Math.hypot(dx,dz)/(R*(.62+.5*th));const rib=1+.20*Math.sin(a*5+hash(tx*9,2,k)*6)+.12*Math.sin(a*9+k);const v=th*Math.pow(Math.max(0,1-d*rib),1.22);m=Math.max(m,v)}
  let y=m*H*(1+.3*(vn(x*3.1+9,z*3.1+9,s)-.5));const step=.34,q=Math.floor(y/step+.2*vn(x*2,z*2,s+6)),f=Math.max(0,y/step-q);y=(q+Math.pow(Math.min(1,f),2.2))*step*.45+y*.55;return Math.hypot(x,z)>R*.99?-.05:y+(vn(x*7+3,z*7+3,s+1)-.5)*.07*Math.min(1,y*3)};
 const P=[];for(let j=0;j<=N;j++)for(let i=0;i<=N;i++){const jx=(hash(i,j,s)-.5)*.34,jz=(hash(i,j,s+2)-.5)*.34,x=((i+jx)/N*2-1)*R*1.04,z=((j+jz)/N*2-1)*R*1.04;P.push([x,ht(x,z),z])}
 for(let j=0;j<N;j++)for(let i=0;i<N;i++){const a=P[j*(N+1)+i],b=P[j*(N+1)+i+1],c=P[(j+1)*(N+1)+i],d=P[(j+1)*(N+1)+i+1];for(const t of(i+j)&1?[[a,b,c],[b,d,c]]:[[a,b,d],[a,d,c]]){const my=Math.max(t[0][1],t[1][1],t[2][1]);if(my<=.0)continue;const n=norm(cross(vsub(t[1],t[0]),vsub(t[2],t[0]))),up=Math.abs(n[1]),cy=(t[0][1]+t[1][1]+t[2][1])/3;
  const snow=cy>H*(.52+.22*(vn(t[0][0]*3+9,t[0][2]*3+9,s+3)-.5))&&up>.30,green=cy<.40&&up>.5;face(t,snow?M.snow:green?M.grass:M.rock,{inside:[t[0][0],-50,t[0][2]],shade:(snow?1:.80+.36*up)*(.78+.3*Math.min(1,cy/H*1.7))})}}ao=true});

// ---------- civic buildings per realm
const RACE=[
 {wall:M.brick,roof:M.clay,frame:true,trim:M.brick,n:12},
 {wall:M.white,roof:M.slate,frame:false,trim:M.white,n:8},
 {wall:M.bark,roof:M.thatch,frame:false,trim:M.bark,n:9},
 {wall:M.chitin,roof:M.chitin,frame:false,trim:M.chitin,n:7}];
const foundation=(x0,z0,x1,z1,h=.09)=>{box(x0,-.03,z0,x1,h,z1,M.brick,{top:M.cobble});};
const steps=(cx,z,w,n=3,h=.09)=>{for(let i=0;i<n;i++)box(cx-w/2-i*.03,-.02,z-(i+1)*.07,cx+w/2+i*.03,h*(n-i)/n,z-i*.07+.001,M.brick,{top:M.cobble})};
const barrel=(x,z,s=1)=>{drum(x,0,z,.07*s,.088*s,.1*s,9,M.plank,{cap:-1});drum(x,.1*s,z,.088*s,.07*s,.1*s,9,M.plank,{cap:M.timber});drum(x,.04*s,z,.086*s,.09*s,.018*s,9,M.iron,{cap:-1});drum(x,.14*s,z,.09*s,.086*s,.018*s,9,M.iron,{cap:-1})};
const crate=(x,z,s=.15,y=0)=>{box(x-s/2,y,z-s/2,x+s/2,y+s,z+s/2,M.plank);for(const a of[-1,1])box(x+a*s/2-.012,y,z-s/2-.01,x+a*s/2+.012,y+s,z-s/2+.01,M.timber)};
const sack=(x,z,m=M.ivory,s=1)=>{blob(x,.07*s,z,.075*s,.085*s,.07*s,m,x*99|0,.2,7,4)};
const lamp=(x,z,h=.42)=>{drum(x,0,z,.03,.018,h,6,M.iron);box(x-.035,h,z-.035,x+.035,h+.075,z+.035,M.glow,{shade:1.6});cone(x,h+.075,z,.06,.06,4,M.iron)};
const chimney=(x,y,z,h=.32)=>{box(x-.065,y,z-.065,x+.065,y+h,z+.065,M.brick);box(x-.085,y+h,z-.085,x+.085,y+h+.04,z+.085,M.brick)};
const vines=(x,y,z,n,seed)=>{ao=false;for(let i=0;i<n;i++)blob(x+(hash(i,seed,1)-.5)*.2,y-i*.07,z,.07,.06,.035,M.leaf,seed+i,.4,6,4);ao=true};
function cottage(w=.62,d=.5,roof=M.slate,tall=1){foundation(-w-.08,-d-.08,w+.08,d+.08);const y0=.09,y1=y0+.36,y2=y1+.36*tall;
 box(-w,y0,-d,w,y1,d,M.brick);framed(-w-.03,y1,-d-.03,w+.03,y2,d+.03,4);gable(-w,w,-d,d,y2,.52,roof);
 // cross gable facing the player
 at(-.22*w/.62,0,0,1,Math.PI/2,()=>{gable(-0+.0,d+.13,-.31,.31,y2-.10,.46,roof,{over:.07})});box(-.22*w/.62-.30,y0,-d-.12,-.22*w/.62+.30,y2-.1,-d+.05,M.plaster);
 for(const s of[-1,1])box(-.22*w/.62+s*.29-.035,y0,-d-.15,-.22*w/.62+s*.29+.035,y2-.08,-d-.11,M.timber);box(-.22*w/.62-.32,y1-.03,-d-.15,-.22*w/.62+.32,y1+.05,-d-.11,M.timber);
 panel(-.22*w/.62,y0,-d-.13,.32,.36,M.door,0,.02);panel(-.22*w/.62,y1+.06,-d-.13,.34,.3,M.window,0,.02);
 panel(w*.55,y0+.05,-d,.34,.31,M.window);panel(w*.55,y1+.03,-d-.03,.34,.31,M.window,0,.04);
 for(const s of[-1,1])panel(s*(w+.03),y1+.03,0,.34,.31,M.window,s<0?Math.PI/2:-Math.PI/2,.04);
 chimney(w*.6,y2+.1,d*.3,.5);steps(-.22*w/.62,-d-.14,.34,2);barrel(w+.0,-d-.12);crate(w-.2,-d-.14,.12)}
model('house0',()=>cottage(.5,.42,M.clay));
model('storage0',()=>{cottage(.56,.44,M.slate,.7);barrel(.28,-.66);barrel(.12,-.68,.9);sack(-.52,-.6);sack(-.62,-.5,M.cloth,.9);crate(.62,-.62,.17);crate(.62,-.62,.12,.17)});
model('house1',()=>{foundation(-.55,-.5,.55,.5);drum(0,.09,0,.42,.38,.62,8,M.white);cone(0,.69,0,.54,.72,8,M.slate,.2);finial(0,1.36,0,1.4,M.crystal);for(const a of[0,1,-1])at(0,0,0,1,a*.785*2,()=>panel(0,a?.22:.09,-.385,.3,.36,a?M.window:M.door));drum(.42,.09,.05,.16,.14,.8,8,M.white);cone(.42,.87,.05,.22,.5,8,M.slate,.2);finial(.42,1.33,.05);steps(0,-.46,.3,2)});
model('storage1',()=>{foundation(-.6,-.45,.6,.45);box(-.5,.09,-.34,.5,.52,.34,M.white);gable(-.5,.5,-.34,.34,.52,.46,M.slate,{endMat:M.white,frame:false});panel(-.12,.09,-.34,.34,.38,M.door);panel(.3,.16,-.34,.3,.3,M.window);for(const x of[-.5,.5]){drum(x,.09,-.34,.08,.07,.5,8,M.white);cone(x,.59,-.34,.12,.3,8,M.slate);finial(x,.86,-.34,.7)}for(const[x,z]of[[.5,-.55],[-.45,-.56]])cone(x,.02,z,.08,.3,5,M.crystal)});
model('house2',()=>{trunk(0,0,.4,.2);drum(0,.05,0,.40,.36,.46,10,M.bark);cone(0,.46,0,.60,.58,10,M.thatch,.1);at(0,0,0,1,0,()=>panel(0,.03,-.385,.28,.36,M.door));for(const s of[-1,1])at(0,0,0,1,s*.95,()=>panel(0,.16,-.37,.26,.25,M.window));ao=false;for(const[x,y,z,r]of[[.3,.9,.16,.26],[-.24,1.0,.12,.28],[.05,1.14,.05,.26],[.42,.62,-.1,.13]])blob(x,y,z,r,r*.8,r,M.leaf,x*50|0,.3);ao=true;drum(.46,0,-.36,.03,.025,.09,6,M.ivory);cone(.46,.08,-.36,.09,.08,8,M.cloth);lamp(-.46,-.36,.3)});
model('storage2',()=>{at(0,0,0,1,0,()=>{drum(0,0,0,.44,.40,.36,10,M.bark);cone(0,.34,0,.58,.42,10,M.thatch)});panel(0,.02,-.41,.32,.33,M.door);sack(.42,-.36);sack(.52,-.24);barrel(-.46,-.32);ao=false;blob(0,.74,0,.2,.16,.2,M.leaf,5,.3);ao=true});
model('house3',()=>{ao=false;blob(0,.26,0,.46,.40,.42,M.chitin,3,.16,10,7);blob(.34,.16,-.18,.22,.2,.2,M.flesh,4,.2);blob(-.36,.14,-.1,.2,.18,.2,M.flesh,5,.2);ao=true;for(let i=0;i<6;i++){const a=i*1.05+.5;at(Math.cos(a)*.34,.2,Math.sin(a)*.3,1,-a,()=>{at(0,0,0,1,0,()=>face([[-.05,0,-.05],[.05,0,.05],[.22,.42,0]],M.ivory,{double:true}))})}cone(0,.52,0,.12,.36,5,M.crystal);panel(0,.02,-.42,.26,.3,M.ink)});
model('storage3',()=>{ao=false;for(const[x,z,r]of[[0,0,.3],[.32,-.12,.2],[-.3,-.1,.22],[.08,-.34,.16]])blob(x,r*.8,z,r,r*.95,r,x?M.flesh:M.chitin,r*99|0,.16,9,6);ao=true;for(const x of[-.4,.42])cone(x,0,.14,.07,.6,5,M.ivory)});
model('field',()=>{box(-.62,-.02,-.6,.62,.05,.6,M.dirt);ao=false;for(let i=0;i<7;i++){const x=-.51+i*.17;for(let k=0;k<2;k++){const o=k*.06;face([[x+o,.04,-.52],[x+o,.04,.52],[x+o+.03,.31,.52],[x+o+.03,.31,-.52]],M.crop,{double:true,uv:[[0,.25],[1,.25],[1,0],[0,0]],up:true})}for(let j=0;j<6;j++){const z=-.5+j*.2;face([[x-.05,.04,z],[x+.11,.04,z],[x+.11,.33,z],[x-.05,.33,z]],M.crop,{double:true,uv:[[0,.25],[.1,.25],[.1,0],[0,0]],up:true})}}ao=true;fence(.68);at(.42,0,-.5,1,.2,()=>{drum(0,0,0,.018,.018,.5,5,M.timber);box(-.17,.34,-.015,.17,.37,.015,M.timber);blob(0,.52,0,.065,.075,.06,M.ivory,2,.1,7,5);cone(0,.56,0,.13,.12,8,M.thatch);face([[-.13,.36,-.02],[.13,.36,-.02],[.09,.14,-.02],[-.09,.14,-.02]],M.cloth,{double:true})})});
function fence(r,gate=true){const pts=[];for(let i=0;i<=6;i++){const t=-r+i*r/3;pts.push([t,-r],[t,r],[-r,t],[r,t])}for(const[x,z]of pts){if(gate&&z==-r&&Math.abs(x)<.1)continue;box(x-.018,0,z-.018,x+.018,.22,z+.018,M.timber)}for(const y of[.08,.16]){box(-r,y,r-.01,r,y+.025,r+.01,M.plank);box(-r-.01,y,-r,-r+.01,y+.025,r,M.plank);box(r-.01,y,-r,r+.01,y+.025,r,M.plank);box(-r,y,-r-.01,r,y+.025,-r+.01,M.plank)}}
model('pen',()=>{box(-.62,-.02,-.6,.62,.03,.6,M.dirt);fence(.66);at(.2,0,.22,.6,0,()=>{box(-.4,0,-.3,.4,.4,.3,M.plank);gable(-.4,.4,-.3,.3,.4,.34,M.thatch,{endMat:M.plank,frame:false});panel(0,0,-.3,.3,.32,M.ink)});withTint([1.25,.92,.86],()=>{for(const[x,z,a]of[[-.35,-.25,.3],[-.1,-.42,-.5],[-.42,.2,1]])at(x,0,z,1,a,()=>{ao=false;blob(0,.12,0,.14,.09,.085,M.ivory,3,.1,8,5);blob(-.13,.14,0,.06,.055,.055,M.ivory,4,.1,7,4);ao=true;for(const q of[-.07,.07])for(const w of[-.04,.04])box(q-.012,0,w-.012,q+.012,.07,w+.012,M.ivory)})})});
model('pool',()=>{drum(0,-.02,0,.62,.62,.1,14,M.white,{cap:M.white});drum(0,.08,0,.60,.62,.07,14,M.white,{cap:-1});face(ring(0,.13,0,.52,14),M.water,{n:[0,1,0]});drum(0,.08,0,.09,.07,.34,8,M.white);drum(0,.40,0,.06,.24,.08,10,M.white,{cap:M.water});cone(0,.46,0,.06,.32,5,M.crystal);for(let i=0;i<4;i++){const a=i*1.57+.785;at(Math.cos(a)*.62,0,Math.sin(a)*.62,1,0,()=>{drum(0,0,0,.06,.05,.34,8,M.white);cone(0,.34,0,.055,.2,5,M.crystal)})}});
model('orchard',()=>{box(-.6,-.02,-.6,.6,.04,.6,M.grass);for(const[x,z]of[[-.3,-.24],[.3,-.2],[0,.28]])at(x,0,z,.62,x*9,()=>{ao=false;trunk(0,0,.5,.05);for(let i=0;i<5;i++){const a=i*2.4,r=i?.2:0;blob(Math.cos(a)*r,.66+.12*hash(i,3,8),Math.sin(a)*r,.24,.2,.23,x?M.leaf:M.flower,i+9,.3,8,5)}for(let i=0;i<7;i++){const a=i*.9;blob(Math.cos(a)*.33,.58+.1*(i%3),Math.sin(a)*.33,.035,.035,.035,M.gold,i,.05,6,4)}ao=true});fence(.64)});
model('druidtree',()=>{at(0,0,0,1.05,0,()=>{ao=false;trunk(0,0,.9,.15);for(let i=0;i<9;i++){const a=i*2.4,r=i?.42:0;blob(Math.cos(a)*r,1.12+.26*hash(i,4,8),Math.sin(a)*r,.33,.27,.32,M.leaf,i+60,.3,9,6)}for(let i=0;i<8;i++){const a=i*.8;drum(Math.cos(a)*.5,.66,Math.sin(a)*.5,.004,.004,.26,4,M.timber);blob(Math.cos(a)*.5,.64,Math.sin(a)*.5,.04,.05,.04,M.glow,i,.05,6,4)}ao=true})});
model('nutrient',()=>{ao=false;blob(0,.1,0,.5,.16,.46,M.flesh,8,.2,11,6);for(let i=0;i<5;i++){const a=i*1.26;blob(Math.cos(a)*.34,.2,Math.sin(a)*.3,.15,.17,.15,M.flesh,i+3,.15,8,6)}ao=true;cone(0,.16,0,.14,.5,5,M.crystal);for(let i=0;i<5;i++){const a=i*1.26+.6;cone(Math.cos(a)*.5,0,Math.sin(a)*.46,.05,.44,5,M.ivory)}});
model('guild_market',()=>{box(-.68,-.02,-.6,.68,.04,.6,M.cobble);at(0,0,.3,.85,0,()=>cottage(.56,.32,M.clay,.6));for(const[x,c]of[[-.38,M.cloth],[.38,M.slate]]){for(const[a,b]of[[-.24,-.62],[.24,-.62],[-.24,-.32],[.24,-.32]])box(x+a-.014,0,b-.014,x+a+.014,b<-.5?.4:.52,b+.014,M.timber);face([[x-.28,.39,-.68],[x+.28,.39,-.68],[x+.28,.54,-.28],[x-.28,.54,-.28]],c,{double:true});box(x-.24,.0,-.6,x+.24,.17,-.42,M.plank);ao=false;for(let i=0;i<6;i++)blob(x-.18+i*.072,.2,-.52+.03*(i%2),.034,.032,.034,[M.cloth,M.gold,M.leaf][(i+(x>0?1:0))%3],i,.1,6,4);ao=true}barrel(0,-.58,.9);sack(.02,-.4)});
model('public_bath',()=>{foundation(-.68,-.62,.68,.62,.12);box(-.56,.12,.08,.56,.56,.54,M.white);gable(-.56,.56,.08,.54,.56,.32,M.slate,{endMat:M.white,frame:false});for(let i=0;i<5;i++)drum(-.5+i*.25,.12,-.06,.045,.04,.44,8,M.white);box(-.58,.55,-.12,.58,.62,.12,M.white);drum(0,.10,-.36,.44,.44,.08,14,M.white,{cap:-1});face(ring(0,.16,-.36,.4,14),M.water,{n:[0,1,0]});panel(0,.12,.08,.26,.34,M.door);for(const x of[-.56,.56]){drum(x,.12,-.5,.05,.04,.2,7,M.white);ao=false;blob(x,.36,-.5,.09,.08,.09,M.flower,x*9|0,.3,7,5);ao=true}});
model('sun_garden',()=>{box(-.64,-.02,-.62,.64,.08,.62,M.brick,{top:M.grass});box(-.62,.081,-.09,.62,.09,.09,M.cobble);box(-.09,.082,-.6,.09,.092,.6,M.cobble);drum(0,.08,0,.24,.24,.12,12,M.white,{cap:M.water});drum(0,.2,0,.05,.04,.26,8,M.white);cone(0,.44,0,.05,.22,5,M.gold);ao=false;for(const[x,z,m]of[[-.38,-.36,M.flower],[.38,-.36,M.leaf],[-.38,.36,M.leaf],[.38,.36,M.flower]]){blob(x,.2,z,.17,.13,.17,m,x*9+z*5|0,.35,8,5);blob(x+.13,.16,z+.05,.1,.09,.1,m==M.leaf?M.flower:M.leaf,3,.35,7,4)}ao=true;for(const x of[-.56,.56])lamp(x,-.54,.34)});
model('study_hall',()=>{foundation(-.66,-.54,.66,.54);box(-.54,.09,-.36,.42,.74,.4,M.brick);gable(-.54,.42,-.36,.4,.74,.5,M.slate,{endMat:M.brick,frame:false});drum(.46,.09,-.2,.24,.22,1.18,10,M.brick);cone(.46,1.26,-.2,.32,.62,10,M.slate,.15);finial(.46,1.84,-.2,1.3);for(const x of[-.36,-.02])panel(x,.36,-.36,.3,.32,M.window);panel(-.19,.09,-.36,.0001,.0001,M.ink);at(.46,0,-.2,1,0,()=>{panel(0,.09,-.225,.28,.38,M.door);panel(0,.78,-.22,.26,.28,M.window)});banner(-.19,.42,-.37,.16,.44);lamp(-.58,-.46,.4)});
model('barracks',()=>{foundation(-.72,-.56,.72,.56);box(-.6,.09,-.4,.6,.56,.42,M.brick);framed(-.63,.56,-.43,.63,.86,.45,4);gable(-.6,.6,-.42,.42,.86,.48,M.clay);panel(0,.09,-.4,.4,.44,M.door,0,.02);for(const x of[-.42,.42]){banner(x,.2,-.44,.2,.56);}for(const s of[-1,1]){box(s*.66-.1,.09,-.5,s*.66+.1,1.0,-.3,M.brick);crenels(s*.66-.1,s*.66+.1,-.5,-.3,1.0,M.brick,.1)}flag(.66,1.1,-.4);for(let i=0;i<4;i++)at(-.3+i*.09,0,-.62,1,0,()=>{drum(0,0,0,.01,.01,.5,4,M.timber);cone(0,.48,0,.025,.09,4,M.iron)})});
model('outpost',()=>{foundation(-.42,-.42,.42,.42);for(const[x,z]of[[-.3,-.3],[.3,-.3],[-.3,.3],[.3,.3]])box(x-.04,.08,z-.04,x+.04,1.12,z+.04,M.timber);box(-.26,.08,-.26,.26,.5,.26,M.brick);box(-.4,1.06,-.4,.4,1.12,.4,M.plank);for(const[a,b,c,d]of[[-.4,-.4,.4,-.36],[-.4,.36,.4,.4],[-.4,-.4,-.36,.4],[.36,-.4,.4,.4]])box(a,1.12,b,c,1.28,d,M.plank);for(const[x,z]of[[-.32,-.32],[.32,-.32],[-.32,.32],[.32,.32]])box(x-.025,1.28,z-.025,x+.025,1.6,z+.025,M.timber);at(0,1.58,0,1,Math.PI/4,()=>cone(0,0,0,.66,.42,4,M.clay,0,0));panel(0,.08,-.26,.26,.36,M.door);flag(0,1.96,0,.4,.3);banner(0,.62,-.41,.22,.42)});
model('site',()=>{box(-.56,-.02,-.56,.56,.05,.56,M.dirt);for(const[x,z]of[[-.48,-.48],[.48,-.48],[-.48,.48],[.48,.48]])box(x-.03,0,z-.03,x+.03,.86,z+.03,M.timber);for(const y of[.4,.82]){box(-.5,y,-.51,.5,y+.04,-.46,M.plank);box(-.51,y,-.5,-.46,y+.04,.5,M.plank);box(.46,y,-.5,.51,y+.04,.5,M.plank)}box(-.34,.05,-.3,.34,.26,.3,M.brick);crate(.3,-.62,.14);sack(-.3,-.62);barrel(-.1,-.62,.9)});
model('ruin',()=>{foundation(-.5,-.42,.5,.42,.07);drum(-.34,.07,0,.11,.1,.86,9,M.white);drum(.34,.07,0,.11,.1,.5,9,M.white);box(-.48,.92,-.1,.1,1.04,.1,M.white);at(.28,.07,-.3,1,.5,()=>box(-.2,0,-.07,.2,.13,.07,M.white));vines(-.34,.9,-.12,6,4);vines(.34,.5,-.12,4,8);ao=false;blob(-.42,.12,-.28,.13,.1,.13,M.leaf,3,.35);ao=true;cone(0,.07,0,.08,.36,5,M.crystal)});
model('lair',()=>{ao=false;for(let i=0;i<11;i++){const a=.55+i*.46;if(Math.abs(a-4.71)<.5)continue;ledge(Math.cos(a)*.86,0,Math.sin(a)*.72,.3+.09*hash(i,2,2),.45+.65*hash(i,1,2)*(Math.sin(a)>0?1.5:.6),i+40)}ao=true;withTint([1.1,.72,.6],()=>{for(let i=0;i<9;i++){const a=i*2.4,r=.18+.05*i;box(Math.cos(a)*r-.05,0,Math.sin(a)*r*.7-.04,Math.cos(a)*r+.05,.05,Math.sin(a)*r*.7+.04,M.ivory)}});for(let i=0;i<6;i++){const a=i*1.05;cone(Math.cos(a)*.62,0,Math.sin(a)*.52,.05,.42,5,M.ivory)}});
model('gate',()=>{for(const s of[-1,1]){box(s*.36-.13,0,-.13,s*.36+.13,.86,.13,M.brick);crenels(s*.36-.13,s*.36+.13,-.13,.13,.86,M.brick,.12)}box(-.24,.52,-.09,.24,.76,.09,M.brick);crenels(-.23,.23,-.09,.09,.76,M.brick);banner(0,.36,-.1,.18,.34);flag(-.36,.96,0,.4,.28)});

// ---------- Elden Ring x Octopath dark-fantasy field landmarks & props (R30)
model('brazier',()=>{drum(0,0,0,.14,.11,.08,8,M.brick);drum(0,.08,0,.07,.055,.32,6,M.iron);drum(0,.38,0,.06,.17,.12,8,M.iron,{cap:M.glow});cone(0,.49,0,.11,.24,6,M.glow);ao=false;blob(0,.56,0,.08,.11,.08,M.glow,91,.15,7,5);ao=true});
model('gold_vein',()=>{boulders(77,[[0,0,0,.32,.40],[.22,0,.08,.20,.26],[-.21,0,-.08,.18,.22]]);for(let i=0;i<6;i++){const a=i*1.08+.3;at(Math.cos(a)*.17,.16+(i%2)*.07,Math.sin(a)*.15,1,a,()=>{cone(0,0,0,.062,.28+.11*hash(i,4,7),5,M.gold,0)})}cone(0,.30,0,.08,.36,5,M.glow,0)});
model('grace_shrine',()=>{
 // Stepped weathered stone dais + mossy broken Gothic arches + floating Site of Grace flame
 drum(0,-.02,0,.78,.74,.09,12,M.brick,{cap:M.cobble});
 drum(0,.07,0,.56,.54,.08,12,M.white,{cap:M.cobble});
 for(const s of[-1,1]){
  at(s*.46,.08,.26,1,s*.18,()=>{
   box(-.11,0,-.11,.11,.95,.11,M.white);
   box(-.14,.92,-.14,.14,1.02,.14,M.brick);
   vines(0,.84,-.12,5,s>0?11:19);
  });
 }
 box(-.52,1.04,.16,.18,1.18,.36,M.white);
 at(.38,.08,-.28,1,.45,()=>box(-.24,0,-.09,.24,.15,.09,M.white));
 ao=false;
 blob(-.52,.16,-.22,.16,.12,.16,M.leaf,31,.35,7,5);
 blob(.50,.15,.36,.15,.11,.15,M.leaf,37,.35,7,5);
 ao=true;
 // Twisted dark grace roots + hovering radiant golden grace flame
 for(let i=0;i<5;i++){const a=i*1.25;at(Math.cos(a)*.09,.15,Math.sin(a)*.09,1,a,()=>drum(0,0,0,.028,.012,.22,5,M.bark))}
 cone(0,.44,0,.11,.46,6,M.glow);
 at(0,.44,0,1,0,()=>{const A=ring(0,0,0,.11,6,Math.PI/6);for(let q=0;q<6;q++)face([A[q],A[(q+1)%6],[0,-.16,0]],M.gold,{inside:[0,.1,0]})});
});
model('ruin_arch',()=>{
 // Mossy Gothic Limgrave ruin archway with broken lancet pillars & warm brazier
 foundation(-.66,-.48,.66,.48,.08);
 for(const s of[-1,1]){
  box(s*.46-.14,.08,-.16,s*.46+.14,1.15+(s<0?.22:0),.16,M.brick);
  box(s*.46-.17,1.12+(s<0?.22:0),-.19,s*.46+.17,1.22+(s<0?.22:0),.19,M.white);
  vines(s*.46,1.05,-.17,6,s<0?41:53);
 }
 box(-.60,1.24,-.14,.26,1.42,.14,M.brick);
 at(.32,.08,-.28,1,.38,()=>box(-.22,0,-.1,.22,.14,.1,M.brick));
 ao=false;blob(-.54,.16,-.3,.16,.13,.16,M.leaf,61,.35,7,5);ao=true;
 at(0,.08,-.26,.72,0,()=>{drum(0,0,0,.09,.07,.24,6,M.iron);drum(0,.22,0,.07,.15,.09,8,M.iron,{cap:M.glow});cone(0,.31,0,.09,.19,6,M.glow)});
});
model('stone_bridge',()=>{
 // Arched cobblestone & brick crossing with low parapets and corner lanterns
 box(-.68,.0,-.42,.68,.18,.42,M.brick,{top:M.cobble});
 box(-.52,.14,-.38,.52,.24,.38,M.cobble);
 for(const z of[-.40,.40]){
  box(-.68,.16,z-.06,.68,.40,z+.06,M.brick);
  for(const x of[-.62,0,.62])box(x-.08,.36,z-.08,x+.08,.48,z+.08,M.white);
 }
 for(const s of[-1,1])at(s*.62,.46,-.40,.65,0,()=>{drum(0,0,0,.03,.02,.28,6,M.iron);box(-.04,.28,-.04,.04,.38,.04,M.glow,{shade:1.6});cone(0,.38,0,.06,.06,4,M.iron)});
});

// ---------- seats of power: four realms, five ages. Each age keeps the last one's parts and outgrows it.
function tower(x,z,r,h,R,roofH,o={}){const n=R.n;drum(x,0,z,r*1.24,r*1.06,.16,n,R.trim,{cap:-1});drum(x,.16,z,r*1.04,r*.96,h-.16,n,R.wall,{cap:-1});for(const y of[h*.55])drum(x,y,z,r*1.06,r*1.06,.05,n,R.trim,{cap:-1});
 roundCrenels(x,h,z,r,R.trim,Math.max(7,Math.round(r*46)));if(roofH){drum(x,h,z,r*.8,r*.78,.16,n,R.wall,{cap:-1});cone(x,h+.14,z,r*1.12,roofH,n,R.roof,.18);finial(x,h+.1+roofH,z,1.1+r)}
 const ws=Math.min(.26,r*1.1);at(x,0,z,1,o.face||0,()=>{for(let y=.34;y<h-.25;y+=.46)panel(0,y,-r*1.0,ws,ws*1.02,M.window,0,.02)});if(o.flag)flag(x,h+.14+roofH,z,.46,.34)}
function wallRun(x0,z0,x1,z1,h,R){const L=Math.hypot(x1-x0,z1-z0),a=Math.atan2(-(z1-z0),x1-x0);at(x0,0,z0,1,a,()=>{box(0,0,-.075,L,h,.075,R.wall);crenels(.02,L-.02,-.075,.075,h,R.trim,.16)})}
function gatehouse(z,h,R){for(const s of[-1,1])tower(s*.27,z,.135,h*1.32,R,.34);box(-.2,0,z-.1,.2,h,z+.12,R.wall);crenels(-.2,.2,z-.1,z+.12,h,R.trim,.13);panel(0,0,z-.1,.36,.44,M.door,0,.02);banner(0,h-.34,z-.11,.16,.3)}
function humanKeep(L,R){const g=1+.0*L;foundation(-1.16,-1.02,1.16,1.02,.1);steps(0,-1.02,.5,3,.1);
 at(0,.1,.18,1,0,()=>{
 if(L==1){at(0,-.1,-.05,1.5,0,()=>cottage(.56,.42,M.clay,1));for(const s of[-1,1]){at(s*.98,0,-.72,1,0,()=>{lamp(0,0,.42)})}flag(.5,1.7,.1);return}
 // hall
 const hh=.86+.16*L,w=.56+.03*L;box(-w,0,-.34,w,hh,.42,R.wall);for(const s of[-1,0,1]){box(s*w*.98-.05,0,-.4,s*w*.98+.05,hh*.86,-.32,R.trim)}
 gable(-w,w,-.34,.42,hh,.56,R.roof,{endMat:R.wall,frame:false});for(const x of[-.34,.34]){panel(x,.52,-.34,.3,.34,M.window);panel(x,.12,-.34,.26,.28,M.window)}
 at(0,0,0,1,Math.PI/2,()=>gable(.2,.56,-.25,.25,hh*.9,.5,R.roof,{endMat:R.wall,frame:false,over:.06}));box(-.25,0,-.56,.25,hh*.9,-.3,R.wall);panel(0,0,-.56,.38,.46,M.door,0,.02);panel(0,.56,-.56,.3,.32,M.window,0,.02);for(const s of[-1,1])box(s*.25-.04,0,-.6,s*.25+.04,hh*.84,-.54,R.trim);
 tower(-w-.12,-.3,.2,1.22+.18*L,R,.62,{flag:L>2});tower(w+.12,-.3,.2,1.22+.18*L,R,.62,{flag:L>2});
 if(L>=3){tower(0,.34,.34,1.95+.26*(L-3),R,.86,{flag:true});tower(-.62,.5,.19,1.75+.2*(L-3),R,.6);tower(.62,.5,.19,1.75+.2*(L-3),R,.6)}
 if(L>=4){for(const s of[-1,1]){tower(s*.30,.1,.13,2.15+.2*(L-4),R,.6);banner(s*.42,.5,-.36,.17,.62)}}
 if(L>=5){drum(0,2.6,.34,.42,.42,.05,12,M.gold);for(const s of[-1,1]){finial(s*.66,1.55,.04,2);at(s*(w+.12),2.86,-.3,1,0,()=>finial(0,0,0,2.4))}withTint([1.25,1.2,1.1],()=>{for(let i=0;i<5;i++){const a=Math.PI*(1.15+.175*i);at(Math.cos(a)*.6,3.0+Math.sin(a+Math.PI)*.0,.34,1,0,()=>{})}})}
 });
 if(L>=2){const h=.34+.06*L;for(const s of[-1,1]){tower(s*1.04,-.9,.16,h+.36,R,L>=3?.42:0);tower(s*1.04,.86,.16,h+.36,R,L>=3?.42:0);wallRun(s*1.04,-.9,s*1.04,.86,h,R)}wallRun(-1.04,-.9,-.3,-.9,h,R);wallRun(.3,-.9,1.04,-.9,h,R);wallRun(-1.04,.86,1.04,.86,h,R);gatehouse(-.9,h+.16,R)}
 if(L>=3)for(const s of[-1,1])lamp(s*.5,-1.12,.42)}
function elfKeep(L,R){foundation(-1.12,-1.0,1.12,1.0,.1);steps(0,-1.0,.5,3,.1);const sp=(x,z,r,h,c)=>{tower(x,z,r,h,R,r*4.2);if(c)at(x,h+.3+r*4.2,z,1,0,()=>{cone(0,0,0,r*.5,r*1.7,5,M.crystal);})};
 at(0,.1,0,1,0,()=>{sp(0,.1,.32,1.15+.32*L,L>1);panel(0,0,-.24,.38,.5,M.door);if(L>=1)for(const s of[-1,1])sp(s*.5,-.05,.17,.72+.26*L,L>2);
 if(L>=2)for(const s of[-1,1]){sp(s*.86,.3,.15,.7+.3*L,L>3);wallRun(s*.5,-.05,s*.86,.3,.5+.1*L,R)}
 if(L>=3)for(const s of[-1,1]){sp(s*.36,.56,.18,1.3+.32*L,true);for(let i=0;i<4;i++){const t=i/3;box(s*(.3+t*.56)-.05,.95+Math.sin(t*3.14)*.16,.02+t*.3,s*(.3+t*.56)+.05,1.03+Math.sin(t*3.14)*.16,.16+t*.3,M.white)}}
 if(L>=4)for(let i=0;i<6;i++){const a=i*1.047+.5;at(Math.cos(a)*.95,1.6+.3*(i%2),Math.sin(a)*.75+.1,1,i,()=>{cone(0,.0,0,.08,.26,5,M.crystal);at(0,0,0,1,0,()=>{const n=5;const A=ring(0,0,0,.08,n,Math.PI/n);for(let q=0;q<n;q++)face([A[q],A[(q+1)%n],[0,-.2,0]],M.crystal,{inside:[0,.1,0]})})})}
 if(L>=5){drum(0,2.4,.1,.5,.52,.05,16,M.gold,{cap:-1});drum(0,2.9,.1,.36,.38,.04,16,M.gold,{cap:-1})}
 for(const s of[-1,1]){cone(s*.86,0,-.72,.13,.5+.08*L,5,M.crystal);cone(s*.98,0,-.58,.07,.3,5,M.crystal)}});if(L>=2){for(const s of[-1,1]){tower(s*1.0,-.86,.12,.66,R,.4)}}}
function druidKeep(L,R){const s=.86+.12*L;drum(0,-.02,0,1.12,1.06,.12,16,M.bark,{cap:M.grass});at(0,.1,.12,s,0,()=>{ao=false;const h=1.0+.12*L;drum(0,0,0,.52,.34,h*.45,11,M.bark,{cap:-1});drum(0,h*.45,0,.34,.3,h*.55,11,M.bark,{cap:-1});for(let i=0;i<8;i++){const a=i*.785+.2;at(0,0,0,1,a,()=>{for(const q of[-.06,.06])face([[.38,0,q],[.92,0,0],[.36,.42,0]],M.bark,{double:true})})}
 const n=[7,10,13,16,20][L-1];for(let i=0;i<n;i++){const a=i*2.4,r=i?.2+.62*Math.sqrt(i/n):0;blob(Math.cos(a)*r,h+.34+(.5-.42*Math.sqrt(i/n))*(1+.1*L)+.1*hash(i,L,8),Math.sin(a)*r*.86,.36,.28,.34,L>=5&&i%4==0?M.flower:M.leaf,i+L*40,.3,9,6)}
 for(let i=0;i<3+L*2;i++){const a=i*1.9;drum(Math.cos(a)*.66,h-.12,Math.sin(a)*.6,.004,.004,.34,4,M.timber);blob(Math.cos(a)*.66,h-.16,Math.sin(a)*.6,.045,.055,.045,M.glow,i,.05,6,4)}ao=true;
 at(0,0,0,1,0,()=>panel(0,0,-.5,.42,.5,M.door,0,.04));if(L>=2)for(const q of[-1,1])at(q*.36,h*.5,-.26,1,0,()=>{drum(0,0,0,.26,.26,.04,9,M.plank);drum(0,.04,0,.17,.16,.26,8,M.bark);cone(0,.3,0,.26,.3,9,M.thatch);panel(0,.05,-.17,.18,.2,M.window)});
 if(L>=4)for(const q of[-1,1])at(q*.6,h*.92,.0,1,0,()=>{drum(0,0,0,.22,.22,.04,9,M.plank);drum(0,.04,0,.14,.13,.22,8,M.bark);cone(0,.26,0,.22,.3,9,M.thatch)})});
 for(const q of[-1,1]){at(q*.86,.08,-.6,1,0,()=>{drum(0,0,0,.05,.045,.16,7,M.ivory);cone(0,.14,0,.17,.14,10,M.cloth)});if(L>=2)at(q*.98,.08,-.2,.8,0,()=>{drum(0,0,0,.05,.045,.22,7,M.ivory);cone(0,.2,0,.17,.14,10,M.cloth)});if(L>=3)at(q*.9,.08,.6,1,0,()=>{drum(0,0,0,.09,.07,1.1,7,M.bark);cone(0,1.08,0,.14,.3,5,M.crystal)});lamp(q*.4,-.96,.4)}}
function hiveKeep(L,R){drum(0,-.02,0,1.14,1.08,.1,15,M.flesh,{cap:M.flesh});at(0,.06,.1,.9+.09*L,0,()=>{ao=false;for(let i=0;i<3+L;i++)blob(0,.24+i*.27,0,.74-i*.1*(6/(3+L)),.3,.62-i*.085*(6/(3+L)),i&1?M.flesh:M.chitin,i+L*9,.14,12,6);ao=true;
 const n=4+L*2;for(let i=0;i<n;i++){const a=i/n*6.283+.25,H=.9+.24*L+.3*hash(i,L,3);if(Math.abs(a-4.71)<.32)continue;at(Math.cos(a)*.72,0,Math.sin(a)*.6,1,-a,()=>{for(const q of[-.07,.07])for(const[mat,o]of[[M.chitin,0]]){face([[0,0,q*2],[-.02,H*.5,q],[.14,H*.5,q*.6],[.24,0,q]],mat,{double:true});face([[-.02,H*.5,q],[-.26,H,0],[.14,H*.5,q*.6]],M.ivory,{double:true})}})}
 cone(0,.2+(3+L)*.27,0,.16,.36+.12*L,6,M.crystal);if(L>=3)for(const q of[-1,1])cone(q*.34,.75+L*.1,-.1,.1,.5,5,M.crystal);if(L>=5)for(let i=0;i<6;i++){const a=i*1.047;cone(Math.cos(a)*.95,0,Math.sin(a)*.86,.09,.7,5,M.crystal)}});at(0,0,-.62,1,0,()=>panel(0,.06,-.02,.44,.46,M.ink));for(const q of[-1,1])cone(q*.32,.04,-.74,.07,.5,5,M.ivory)}
for(let L=1;L<=5;L++){model('seat0_'+L,()=>humanKeep(L,RACE[0]));model('seat1_'+L,()=>elfKeep(L,RACE[1]));model('seat2_'+L,()=>druidKeep(L,RACE[2]));model('seat3_'+L,()=>hiveKeep(L,RACE[3]))}
// ---------- write: count, then per model name, bounds-free vertex and index streams (little endian)
const parts=[];const i32=v=>{const b=Buffer.alloc(4);b.writeInt32LE(v);return b};const names=Object.keys(models);parts.push(i32(0x4B495431),i32(names.length));let tris=0;
for(const n of names){const m=models[n],nb=Buffer.from(n);parts.push(i32(nb.length),nb,i32(m.V.length),i32(m.I.length));const b=Buffer.alloc(m.V.length*24);m.V.forEach((v,i)=>{const o=i*24;for(let k=0;k<3;k++)b.writeFloatLE(v[k],o+k*4);for(let k=0;k<3;k++)b.writeInt8(Math.round(Math.max(-1,Math.min(1,v[3+k]))*127),o+12+k);b.writeUInt8(v[8],o+15);b.writeInt16LE(Math.round(Math.max(-31,Math.min(31,v[6]))*1024),o+16);b.writeInt16LE(Math.round(Math.max(-31,Math.min(31,v[7]))*1024),o+18);for(let k=0;k<3;k++)b.writeUInt8(Math.max(0,Math.min(255,Math.round(v[9+k]*128))),o+20+k);b.writeUInt8(255,o+23)});parts.push(b);const ib=Buffer.alloc(m.I.length*2);if(m.V.length>65535)throw new Error(n);m.I.forEach((v,i)=>ib.writeUInt16LE(v,i*2));parts.push(ib);tris+=m.I.length/3}
writeFileSync(OUT+'DioramaKit.bytes',Buffer.concat(parts));
console.log(names.length+' models, '+tris+' triangles, '+Math.round(Buffer.concat(parts).length/1024)+' KB');
