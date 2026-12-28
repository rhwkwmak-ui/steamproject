// JRPG figures: hand-plotted low-resolution sprites, one dot = one source pixel, five-tone ramps.
// Rows come in pairs (front three-quarter, back). 20 frames: 0-3 stand, 4-11 walk, 12-19 strike.
// Run from the repository root after diorama-kit: node tools/actors.mjs
import {writeFileSync} from 'node:fs';import {deflateSync,crc32} from 'node:zlib';
const OUT=process.env.ART_OUT||'game/Assets/Game/Resources/';
const CW=48,CH=64;
const u32=v=>{const b=Buffer.alloc(4);b.writeUInt32BE(v>>>0);return b},chunk=(k,d)=>{const b=Buffer.concat([Buffer.from(k),d]);return Buffer.concat([u32(d.length),b,u32(crc32(b))])};
function png(name,w,h,px){const raw=Buffer.alloc((4*w+1)*h);for(let y=0;y<h;y++)px.copy(raw,(4*w+1)*y+1,y*w*4,(y+1)*w*4);writeFileSync(OUT+name+'.png',Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',Buffer.concat([u32(w),u32(h),Buffer.from([8,6,0,0,0])])),chunk('IDAT',deflateSync(raw,{level:9})),chunk('IEND',Buffer.alloc(0))]))}
const hex=c=>[parseInt(c.slice(0,2),16),parseInt(c.slice(2,4),16),parseInt(c.slice(4,6),16)],R=s=>s.split(' ').map(hex);
const hash=(x,y,s=0)=>{let n=Math.imul((x|0)*374761393+(y|0)*668265263^(s|0)*1274126177,1103515245);n^=n>>>13;n=Math.imul(n,1540483477);return((n^n>>>15)>>>0)/4294967296};
// ramps: outline, dark, mid, light, highlight
const C={steel:R('1e2230 454d60 747f92 a9b3bd e4e6dc'),iron:R('191a22 33363f 545a62 838988 b9bbae'),gold:R('3a2010 7d4d1c b98230 e3b659 fbe9a4'),leather:R('24140e 4a2b1b 74482b a06d42 cc9b66'),darkleather:R('17100f 30201a 4b3327 6d4e39 957452'),
 red:R('2a0b12 5f1720 93262b bf4a38 e2835a'),crimson:R('240812 4d0f22 7c1c30 a9363c d3664e'),white:R('38384a 807d8b b7b1b1 ddd6c9 f8f2e2'),cream:R('4a3524 8f6f4a bd9a6b dcc292 f3e4bf'),brown:R('20130f 432a1d 684329 90643c b98e5b'),
 teal:R('0b1f28 174550 2a6d73 4f9c97 93cdbb'),navy:R('0f1226 222a4f 3a4777 6070a2 9aaaca'),blue:R('101b35 22406b 3a679a 6596bd a6cadb'),green:R('10200f 264023 40623a 688a4d a0b56c'),moss:R('191c0f 383d1e 5b5f30 868549 b8b070'),purple:R('1c0f2a 3d2250 633a75 93609a c79bbd'),
 violet:R('1a1230 392b63 5c4a93 8b77bd c3b2df'),black:R('0d0c14 1f1d2b 343243 55536a 85839a'),skin:R('4a2320 9c5b40 cf8d63 efbd8d fde0b6'),pale:R('46303c 9a7472 cda596 ecd0ba fdeedd'),ash:R('2a2036 5b4a6c 8a7896 b6a7b8 ded4d4'),
 blond:R('3f2612 80552203'.slice(0,13)+' b5863a dcb863 f7e6a3'),hairbrown:R('1c100d 3c231a 5f3a27 87593a b48457'),hairred:R('2b0d0d 63201a 99382a c76342 e9a070'),silver:R('2c3043 666c84 9ba1b0 ccced0 f5f3ea'),hairblack:R('0c0b14 1e1c2e 353349 57546c 88859a'),hairgreen:R('10211c 264738 3f6d50 6b9a6c a9c791'),
 chitin:R('140c1d 31203f 523a61 7d5f88 b49ab4'),flesh:R('2a0d1d 5c1f39 91395a c06a80 e7a9a8'),bone:R('3a2d28 7c6a57 ad9a7c d6c7a3 f5ecd0'),cyan:R('08313a 0f6470 1fa0a2 63d6c8 d2fbea'),fire:R('4a1408 a43612 e4701f fbb040 fff0a8'),wood:R('21130c 47291a 6d4427 97683d c39761'),fur:R('16131d 312c3d 4f475b 766b7c a89ba1')};
C.blond=R('3f2612 805522 b5863a dcb863 f7e6a3');
class Pic{constructor(w=CW,h=CH){this.w=w;this.h=h;this.d=new Array(w*h).fill(null)}
 set(x,y,c){x=Math.round(x);y=Math.round(y);if(x>=0&&y>=0&&x<this.w&&y<this.h)this.d[y*this.w+x]=c}get(x,y){return x>=0&&y>=0&&x<this.w&&y<this.h?this.d[y*this.w+x]:null}}
let G; // current target
// ---- masks
const M=()=>new Set(),K=(x,y)=>(y+200)*1000+x+200,UX=k=>k%1000-200,UY=k=>Math.floor(k/1000)-200;
function poly(...a){const s=M(),ys=a.filter((_,i)=>i%2);for(let y=Math.floor(Math.min(...ys));y<=Math.max(...ys);y++){const xs=[],m=y+.5;for(let i=0,j=a.length-2;i<a.length;j=i,i+=2)if((a[i+1]>m)!=(a[j+1]>m))xs.push(a[i]+(m-a[i+1])*(a[j]-a[i])/(a[j+1]-a[i+1]));xs.sort((p,q)=>p-q);for(let i=0;i+1<xs.length;i+=2)for(let x=Math.round(xs[i]);x<Math.round(xs[i+1]);x++)s.add(K(x,y))}return s}
function oval(cx,cy,rx,ry){const s=M();for(let y=Math.floor(cy-ry);y<=cy+ry;y++)for(let x=Math.floor(cx-rx);x<=cx+rx;x++)if(((x+.5-cx)/rx)**2+((y+.5-cy)/ry)**2<=1)s.add(K(x,y));return s}
function limb(w,...p){const s=M();for(let i=0;i+3<p.length;i+=2){const[a,b,c,d]=p.slice(i,i+4),n=Math.max(1,Math.ceil(Math.hypot(c-a,d-b)*1.6));for(let k=0;k<=n;k++){const x=a+(c-a)*k/n,y=b+(d-b)*k/n,r=w/2;for(let j=0;j<w;j++)for(let q=0;q<w;q++)s.add(K(Math.floor(x-r+q+.5),Math.floor(y-r+j+.5)))}}return s}
const join=(...a)=>{const s=M();for(const t of a)for(const k of t)s.add(k);return s};
// Volume shading: light from the upper left, quantised to the ramp; dark own-colour outline.
function solid(s,r,{line=true,bias=0,fold=0,flat=false,seed=0}={}){if(!s.size)return;const rows={},cols={};for(const k of s){const x=UX(k),y=UY(k);(rows[y]??=[99,-99]);rows[y][0]=Math.min(rows[y][0],x);rows[y][1]=Math.max(rows[y][1],x);(cols[x]??=[99,-99]);cols[x][0]=Math.min(cols[x][0],y);cols[x][1]=Math.max(cols[x][1],y)}
 if(line)for(const k of s)for(const[i,j]of[[1,0],[-1,0],[0,1],[0,-1]]){const q=k+i+j*1000;if(!s.has(q))G.set(UX(q),UY(q),r[0])}
 for(const k of s){const x=UX(k),y=UY(k),[a,b]=rows[y],[c,d]=cols[x],u=(x-a+.5)/(b-a+1),v=(y-c+.5)/(d-c+1);let t=2.55-(u-.36)*2.3-(v-.4)*1.25+bias;if(u<.14&&b-a>4)t-=.5;if(flat)t=2.2+bias;if(fold)t+=Math.sin(x*fold+y*.35+seed)*.75;if(!s.has(k-1000)&&u<.7)t+=.7;if(!s.has(k+1000))t-=.8;G.set(x,y,r[Math.max(1,Math.min(4,Math.round(t)))])}}
const dot=(x,y,c)=>G.set(x,y,c),row=(x,y,n,c)=>{for(let i=0;i<n;i++)G.set(x+i,y,c)},stroke=(x,y,u,v,c)=>{const n=Math.max(1,Math.ceil(Math.max(Math.abs(u-x),Math.abs(v-y))));for(let i=0;i<=n;i++)G.set(x+(u-x)*i/n,y+(v-y)*i/n,c)};
const rod=(x,y,u,v,r,w=1)=>{solid(limb(w,x,y,u,v),r,{flat:w<3});if(w==2)stroke(x-.5,y-.5,u-.5,v-.5,r[4])};
// ---- heads (12 wide). H..L hair tones, s/t/u skin, k eye, o outline
const FACE=['....HIIH....','..HIJJKJIH..','.HIJKKJJJIH.','.IJKJJJIJJIH','HIJJIJJIIJIH','HIIJuIIJuIHH','HIHuuuuuuuHH','HHtkuuukuuH.','.HtkuuukutH.','.Httuuuuut..','..sttuutts..','....sts.....'];
const BACK=['....HIIH....','..HIJJKJIH..','.HIJKKJJJIH.','.IJKKJJJJJIH','HIJKJJIJJJIH','HIJJJIJJIJIH','HIJJIJJIJJIH','HIIJJIJJIIIH','.HIIJIIJIIH.','.HHIIHIIHHH.','..HHHssHHH..','....sss.....'];
const LONG=['HI........IH','HI........IH','HIJ......JIH','HIJ......JIH','.HI......IH.','.HI......IH.','..H......H..'];
function head(x,y,o){const m=o.back?BACK:FACE,h=o.hair,s=o.skin,map={H:h[1],I:h[2],J:h[3],K:h[4],s:s[1],t:s[2],u:s[3],k:hex('231722')};
 const mask=M();m.forEach((l,j)=>[...l].forEach((c,i)=>{if(c!='.')mask.add(K(x+i,y+j))}));for(const k of mask)for(const[i,j]of[[1,0],[-1,0],[0,-1]]){const q=k+i+j*1000;if(!mask.has(q)&&UY(q)<y+11)G.set(UX(q),UY(q),h[0])}
 if(o.long&&!o.back)LONG.forEach((l,j)=>[...l].forEach((c,i)=>{if(c!='.')G.set(x+i,y+8+j,map[c])}));
 m.forEach((l,j)=>[...l].forEach((c,i)=>{if(c!='.')G.set(x+i,y+j,map[c])}));
 if(!o.back){dot(x+3,y+7,hex('231722'));dot(x+7,y+7,hex('231722'));dot(x+3,y+8,o.eye||hex('3f5a86'));dot(x+7,y+8,o.eye||hex('3f5a86'));dot(x+4,y+8,s[4]);dot(x+6,y+9,s[4]);dot(x+6,y+10,s[1]);dot(x+5,y+10,s[1]);row(x+3,y+6,2,h[1]);row(x+7,y+6,2,h[1])}
 if(o.back&&o.long){for(let j=0;j<11;j++)for(let i=1;i<11-(j>7?1:0);i++)dot(x+i,y+8+j,h[1+((i*7+Math.floor(j/2))%4==0?0:i<4?2:i<8?1:0)+(i==3&&j<6?1:0)]);stroke(x,y+8,x+1,y+18,h[0]);stroke(x+11,y+8,x+10,y+18,h[0])}
 if(o.ears=='elf')for(const d of o.back?[-1,1]:[-1,1]){const e=d<0?x-1:x+11,yy=y+6;for(let i=0;i<5;i++){dot(e+d*i,yy-i*.55,s[3]);dot(e+d*i,yy+1-i*.45,s[2]);dot(e+d*i,yy-1-i*.55,s[0])}dot(e+d*5,yy-3,s[0])}}
// ---- pose shared by all humanoids
function pose(f){const w=f>=4&&f<12,k=f>=12?f-12:-1,a=w?(f-4)*Math.PI/4:0;return{w,k,a,bob:w?[1,0,-1,0,1,0,-1,0][f-4]:k>=0?[0,1,1,0,1,1,0,0][k]:[0,0,1,1][f],lean:k<0?0:[-1,-2,-2,2,3,2,1,0][k],
 leg:s=>{const g=a+(s>0?0:Math.PI);return w?{x:Math.cos(g)*4.4,y:Math.max(0,Math.sin(g))*3.4}:k>=0?{x:s>0?[0,-1,-1,4,4,4,2,0][k]:[-1,-2,-2,-3,-3,-3,-1,0][k],y:0}:{x:0,y:0}},arm:s=>w?-Math.cos(a+(s>0?0:Math.PI))*3.2:0,sw:k<0?-64:[-112,-150,-160,-58,14,34,0,-40][k]}}
function human(o,f,back){const P=pose(f),x=23+P.lean*.6,by=P.bob,hip=43+by*.5,sh=31+by,B=back?-1:1;
 const robe=o.body=='robe'||o.body=='gown',legR=o.legs||C.darkleather,boot=o.boots||C.leather;
 const cape=()=>{if(!o.cape)return;const s=P.w?Math.sin(P.a)*1.6+2.4:-P.lean*.8,l=o.capeLen||22;solid(poly(x-6,sh,x+6,sh,x+7-s*.3,sh+l,x-8-s,sh+l+Math.cos(P.a)*1),o.cape,{fold:1.15,seed:P.w?P.a:0,bias:back?.1:-.7});if(o.trim)for(let i=-8;i<8;i++)if(G.get(x+i-s*.7,sh+l-1))dot(x+i-s*.7,sh+l-1,o.trim[3])};
 if(!back)cape();
 // legs
 const leg=s=>{const g=P.leg(s),hx=x+s*2.4-P.lean*.4,fx=hx+g.x*(back?.7:1),fy=58-g.y,kx=(hx+fx)/2+(g.y>0?1.6:.4),ky=(hip+fy)/2-g.y*.35;solid(limb(4,hx,hip,kx,ky,fx,fy-4),legR,{bias:s*B>0?.1:-.7});solid(join(limb(4,kx+(fx-kx)*.5,ky+(fy-ky)*.45,fx,fy-1),poly(fx-2,fy-2,fx+(back?2:4),fy-1,fx+(back?2:4),fy+2,fx-2,fy+2)),boot,{bias:s*B>0?.2:-.6});if(o.greave){dot(kx,ky,o.greave[4]);row(fx-1,fy-5,3,o.greave[3])}};
 leg(-1);leg(1);
 // far arm, weapon hand geometry
 const S=(s)=>({x:x+s*5.6,y:sh+2.4});let hand={x:x+8,y:hip-2},off={x:x-8,y:hip-2};if(P.w){hand.x+=P.arm(1);hand.y-=Math.abs(P.arm(1))*.35;off.x+=P.arm(-1);off.y-=Math.abs(P.arm(-1))*.35}
 const q=P.sw*Math.PI/180;if(P.k>=0){if(o.weapon=='bow'){hand={x:x+10,y:sh+3};off={x:x+[6,2,-3,-4,5,4,1,-3][P.k],y:sh+3}}else if(o.weapon=='gun'){const r=[0,0,-1,-3,-2,-1,0,0][P.k];hand={x:x+8+r,y:sh+4};off={x:x-1+r,y:sh+6}}else if(o.weapon=='staff'||o.weapon=='orb'){const u=[1,4,8,10,9,6,3,0][P.k];hand={x:x+8,y:hip-4-u};off={x:x-4+u*.7,y:hip-3-u*.8}}else hand={x:x+4+Math.cos(q)*8,y:sh+4+Math.sin(q)*7}}
 if(back){const t=hand;hand={x:2*x-t.x,y:t.y};off={x:2*x-off.x,y:off.y}}
 const arm=(s,h,b)=>{const p=S(s),ex=(p.x+h.x)/2+s*1.4,ey=(p.y+h.y)/2+1.2;solid(limb(3,p.x,p.y,ex,ey),o.sleeve||o.main,{bias:b});solid(limb(3,ex,ey,h.x,h.y),o.fore||o.sleeve||o.main,{bias:b+.2});solid(oval(h.x+.5,h.y+1,1.7,1.7),o.glove||o.skin,{bias:.3});if(o.pauldron){solid(oval(p.x+s*.6,p.y-.6,3.3,2.8),o.pauldron,{bias:b+.3});dot(p.x-1,p.y-2,o.pauldron[4])}};
 const weapon=()=>{const d=back?-1:1;const hx=hand.x,hy=hand.y;
  if(o.weapon=='sword'||o.weapon=='great'||o.weapon=='pick'||o.weapon=='axe'||o.weapon=='dagger'){const a2=P.k<0?(o.weapon=='great'?-70:-58)+(P.w?Math.sin(P.a)*5:0):P.sw,z=a2*Math.PI/180,cx=Math.cos(z)*d,sy=Math.sin(z),L=o.weapon=='great'?21:o.weapon=='dagger'?9:o.weapon=='sword'?16:14;
   if((P.k==3||P.k==4)&&o.weapon!='pick'){const from=P.k==3?-150:-70;for(let g=from;g<P.sw+8;g+=2){const w=g*Math.PI/180,t=(g-from)/(P.sw+8-from),ox=x+4*d,oy=sh+4;for(let r=0;r<1+t*3;r++)dot(ox+Math.cos(w)*d*(L+5-r),oy+Math.sin(w)*(L+5-r),t>.55?hex('fffbe8'):(o.slash||C.steel)[3])}}
   if(o.weapon=='pick'||o.weapon=='axe'){rod(hx-cx*3,hy-sy*3,hx+cx*L,hy+sy*L,C.wood,2);const ex=hx+cx*L,ey=hy+sy*L;if(o.weapon=='pick')solid(limb(2,ex-sy*6-cx*3,ey+cx*6-sy*3,ex,ey,ex+sy*6-cx*3,ey-cx*6-sy*3),C.steel);else solid(poly(ex-sy*2,ey+cx*2,ex-sy*8+cx*3,ey+cx*8+sy*3,ex-sy*8-cx*7,ey+cx*8-sy*7,ex-sy*1-cx*4,ey+cx*1-sy*4),C.steel)}
   else{const wd=o.weapon=='great'?3:2;solid(limb(wd,hx+cx*2,hy+sy*2,hx+cx*L,hy+sy*L),o.blade||C.steel,{flat:true});stroke(hx+cx*3,hy+sy*3,hx+cx*L,hy+sy*L,(o.blade||C.steel)[4]);rod(hx-sy*3+cx*1.5,hy+cx*3+sy*1.5,hx+sy*3+cx*1.5,hy-cx*3+sy*1.5,C.gold,1);dot(hx-cx*2,hy-sy*2,C.gold[4])}}
  if(o.weapon=='spear'){const z=(P.k<0?-78:[-70,-40,-25,-8,-4,-6,-30,-60][P.k])*Math.PI/180,cx=Math.cos(z)*d,sy=Math.sin(z),t=P.k<0?0:[-3,-6,-7,6,8,5,2,0][P.k];rod(hx-cx*(13-t),hy-sy*(13-t),hx+cx*(15+t),hy+sy*(15+t),C.wood,1);const ex=hx+cx*(17+t),ey=hy+sy*(17+t);solid(poly(ex-sy*2,ey+cx*2,ex+cx*6,ey+sy*6,ex+sy*2,ey-cx*2,ex-cx*2,ey-sy*2),o.blade||C.steel);}
  if(o.weapon=='bow'){const pull=P.k<0?0:[2,6,9,10,0,0,0,0][P.k],bx=hx+1.5*d,h2=P.k<0?-1:0;for(const s of[-1,1]){rod(bx-3*d,hy+s*13+h2,bx+1.5*d,hy+s*7+h2,o.bow||C.wood,1);rod(bx+1.5*d,hy+s*7+h2,bx,hy+h2,o.bow||C.wood,1);stroke(bx-3*d,hy+s*12+h2,bx-(3+pull)*d,hy+h2,hex('d8cfae'))}dot(bx-3*d,hy-13,C.gold[3]);dot(bx-3*d,hy+13,C.gold[3]);if(P.k>=0&&P.k<4){stroke(bx-(3+pull)*d,hy,bx+(9-pull*.3)*d,hy,C.wood[4]);dot(bx+(10-pull*.3)*d,hy,hex('ffffff'));dot(bx+(9-pull*.3)*d,hy-1,C.steel[3]);dot(bx+(9-pull*.3)*d,hy+1,C.steel[2])}}
  if(o.weapon=='gun'){const u=P.k<0?.42:0,cx=Math.cos(u)*d,sy=-Math.sin(u);rod(hx-cx*9,hy-sy*9+1,hx+cx*3,hy+sy*3+1,C.wood,3);rod(hx-cx*2,hy-sy*2-.5,hx+cx*12,hy+sy*12-.5,C.iron,2);if(o.cross){rod(hx+cx*8-sy*7,hy+sy*8+cx*7,hx+cx*8+sy*7,hy+sy*8-cx*7,C.wood,1);stroke(hx+cx*8-sy*7,hy+sy*8+cx*7,hx-cx*1,hy-sy*1,hex('d8cfae'));stroke(hx+cx*8+sy*7,hy+sy*8-cx*7,hx-cx*1,hy-sy*1,hex('d8cfae'))}if(P.k==3&&!o.cross){for(let i=0;i<8;i++){const g=i*.785;stroke(hx+cx*15,hy-1,hx+cx*15+Math.cos(g)*(3+i%2*2),hy-1+Math.sin(g)*(3+i%2*2),C.fire[3+i%2])}dot(hx+cx*15,hy-1,hex('ffffff'))}}
  if(o.weapon=='staff'){rod(hx,hy+15>60?60:hy+15,hx,hy-15,o.pole||C.wood,2);const t=o.gem||C.cyan,gy=hy-19;solid(poly(hx,gy-5,hx+4,gy,hx,gy+5,hx-3,gy),t);dot(hx-1,gy-2,t[4]);for(const s of[-1,1]){dot(hx+s*4,gy+3,C.gold[3]);dot(hx+s*5,gy+1,C.gold[3]);dot(hx+s*5,gy-1,C.gold[4])}if(P.k>0&&P.k<7)for(let i=0;i<5+P.k;i++){const g=i*2.4+P.k*.7,r=5+((i*3+P.k)%5);dot(hx+Math.cos(g)*r,gy+Math.sin(g)*r,i%2?t[4]:t[3])}}
  if(o.weapon=='orb'&&P.k>0&&P.k<7){const t=o.gem||C.cyan,r=1.5+Math.min(3,P.k*.8);solid(oval(hx+3*d,hy-4,r,r),t);dot(hx+2*d,hy-5,hex('ffffff'));for(let i=0;i<7;i++){const g=i*.9+P.k;dot(hx+3*d+Math.cos(g)*(r+3),hy-4+Math.sin(g)*(r+3),t[4])}}};
 const shield=()=>{if(!o.shield)return;const a=off.x-(back?-1:1)*1.5,b=off.y-1;const m=o.shield=='round'?oval(a,b,5.4,6):poly(a-5,b-7,a+5,b-7,a+5,b+2,a,b+8,a-5,b+2);solid(m,o.shieldR||C.steel);if(!back){solid(o.shield=='round'?oval(a,b,3.4,4):poly(a-3,b-5,a+3,b-5,a+3,b+1,a,b+5,a-3,b+1),o.main,{line:false});stroke(a,b-4,a,b+4,C.gold[3]);stroke(a-2,b-1,a+2,b-1,C.gold[4])}};
 if(back){weapon();arm(1,back?off:hand,-.2);if(o.shield)shield()}else{arm(-1,off,-.7)}
 // torso
 const fw=o.fem?4.6:5.6;let torso=poly(x-fw-.4,sh,x+fw+.4,sh,x+fw-.6,sh+7,x+fw-.2,hip+1,x-fw+.2,hip+1,x-fw+.6,sh+7);solid(torso,o.main,{bias:.1});
 if(robe){const s=P.w?Math.sin(P.a)*1.3:-P.lean*.4;solid(poly(x-5,hip-2,x+5,hip-2,x+8+s,57,x-8+s,57),o.skirt||o.main,{fold:1.0,seed:P.a});for(let i=-8;i<9;i++)if(G.get(x+i+s,56))dot(x+i+s,56,(o.trim||C.gold)[i&1?3:2]);if(!back&&o.panel)solid(poly(x-1.5,hip-1,x+2.5,hip-1,x+3.5+s,56,x-2.5+s,56),o.panel,{line:false})}
 else if(o.tabard||o.body=='coat'){const s=P.w?Math.sin(P.a)*1.2:0,r=o.tabard||o.main,L=o.body=='coat'?11:7;solid(poly(x-5,hip-1,x+5,hip-1,x+6+s,hip+L,x+1.4,hip+L-1,x,hip+2,x-1.4,hip+L-1,x-6+s,hip+L),r,{fold:1.1,seed:P.a})}
 if(o.body=='plate'&&!back){solid(poly(x-4,sh+1,x+4,sh+1,x+4,sh+6,x,sh+9,x-4,sh+6),o.plate||C.steel,{line:false,bias:.3});stroke(x,sh+1,x,sh+8,(o.plate||C.steel)[1]);dot(x-3,sh+2,(o.plate||C.steel)[4]);row(x-3,sh+7,2,(o.plate||C.steel)[1])}
 if(o.body=='plate'&&back){solid(poly(x-4,sh+1,x+4,sh+1,x+4,sh+8,x-4,sh+8),o.plate||C.steel,{line:false});stroke(x,sh+1,x,sh+8,(o.plate||C.steel)[1])}
 if(o.apron&&!back){solid(poly(x-3.5,sh+4,x+3.5,sh+4,x+4,hip+8,x-4,hip+8),o.apron,{line:false,fold:.9});stroke(x-3,sh+4,x-4,sh,o.apron[2]);stroke(x+2,sh+4,x+4,sh,o.apron[2]);row(x-2,hip+3,3,o.apron[1])}
 if(o.straps&&!back){stroke(x-5,sh+1,x+4,hip-3,o.straps[2]);stroke(x-5,sh+2,x+3,hip-3,o.straps[1]);dot(x,sh+6,C.gold[4])}
 if(o.straps&&back){solid(poly(x-3,sh+1,x+3,sh+3,x+1,sh+13,x-4,sh+11),C.leather);for(let i=0;i<3;i++){dot(x-2+i*2,sh-2,C.white[4]);dot(x-2+i*2,sh-1,C.red[3])}}
 row(x-fw+.4,hip-2,Math.round(fw*2-.8),(o.belt||C.leather)[1]);row(x-fw+.4,hip-1,Math.round(fw*2-.8),(o.belt||C.leather)[3]);if(!back){dot(x,hip-2,C.gold[4]);dot(x,hip-1,C.gold[3]);dot(x+1,hip-1,C.gold[2])}
 if(o.trim){row(x-3,sh,7,o.trim[3]);if(!back)stroke(x,sh+1,x,sh+(robe?10:4),o.trim[2])}
 if(o.collar)solid(poly(x-6,sh-1,x+6,sh-1,x+4,sh+3,x-4,sh+3),o.collar,{fold:1.6});
 if(back)cape();
 const hx=Math.round(x-6),hy=Math.round(sh-12+(P.k>=3&&P.k<6?1:0));head(hx,hy,{back,...o});hat(hx,hy,o,back,P);
 if(back){arm(-1,hand,.1)}else{shield();weapon();arm(1,hand,.2)}
 if(o.extra)o.extra(x,sh,hip,P,back)}
function hat(x,y,o,back,P){const c=o.hatR||C.steel;switch(o.hat){
 case'cap':solid(poly(x,y+4,x+1,y,x+4,y-2,x+9,y-2,x+12,y+1,x+12,y+4),c);row(x-1,y+4,back?14:15,c[1]);row(x,y+3,12,c[3]);break;
 case'bandana':solid(poly(x,y+5,x+1,y+1,x+4,y-1,x+9,y-1,x+12,y+2,x+12,y+5),c);if(back)solid(poly(x+4,y+5,x+8,y+5,x+9,y+10,x+6,y+8,x+3,y+10),c);else{dot(x+3,y+1,c[4]);dot(x+7,y+2,c[4])}break;
 case'helm':solid(poly(x-1,y+6,x,y,x+4,y-2,x+9,y-2,x+13,y+1,x+13,y+6),c,{bias:.2});if(!back){row(x+1,y+5,12,c[1]);stroke(x+6,y-1,x+6,y+8,c[4]);stroke(x+7,y+4,x+7,y+8,c[1]);solid(limb(2,x-.5,y+6,x,y+10),c);solid(limb(2,x+12,y+6,x+11.5,y+10),c)}else{row(x,y+5,13,c[1]);solid(poly(x,y+6,x+12,y+6,x+11,y+10,x+1,y+10),c)}if(o.plume){const s=P.w?Math.sin(P.a)*1.5:0;solid(limb(3,x+6,y-3,x+1,y-6,x-4-s,y-3+s,x-6-s,y+3),o.plume,{bias:.3})}break;
 case'visor':solid(poly(x-1,y+11,x-1,y+2,x+3,y-2,x+9,y-2,x+13,y+2,x+13,y+9,x+9,y+12,x+3,y+12),c,{bias:.2});if(!back){row(x+2,y+6,10,C.black[0]);row(x+3,y+7,9,C.black[1]);dot(x+4,y+6,o.glow?.[3]||c[4]);dot(x+8,y+6,o.glow?.[3]||c[4]);stroke(x+6,y+8,x+6,y+11,c[1]);for(const i of[3,9])dot(x+i,y+9,c[1])}if(o.plume){const s=P.w?Math.sin(P.a)*1.5:0;solid(limb(3,x+6,y-3,x,y-6,x-5-s,y-2+s,x-7-s,y+5),o.plume,{bias:.3})}break;
 case'hood':solid(join(poly(x-1,y+11,x-1,y+3,x+3,y-3,x+8,y-3,x+13,y+3,x+13,y+11,x+10,y+13,x+2,y+13),poly(x-1,y+3,x+3,y-3,x-3,y-1)),c);if(!back){const s=o.skin;const inner=poly(x+2,y+11,x+2,y+5,x+5,y+3,x+9,y+3,x+11,y+6,x+11,y+11);for(const k of inner)dot(UX(k),UY(k),UY(k)<y+6?C.black[0]:UX(k)<x+4?s[1]:s[2]);dot(x+4,y+7,o.glow?.[4]||hex('231722'));dot(x+8,y+7,o.glow?.[4]||hex('231722'));dot(x+4,y+8,o.glow?.[3]||hex('231722'));dot(x+8,y+8,o.glow?.[3]||hex('231722'))}break;
 case'wizard':solid(poly(x+2,y+2,x+4,y-6,x+1,y-11,x-3,y-10,x+3,y-14,x+8,y-10,x+11,y+2),c);solid(poly(x-5,y+4,x+1,y+1,x+12,y+1,x+17,y+4,x+12,y+5,x,y+5),c,{bias:.2});row(x+2,y,9,C.gold[2]);row(x+2,y+1,9,C.gold[3]);break;
 case'circlet':row(x+1,y+3,11,C.gold[2]);row(x+1,y+2,11,C.gold[4]);if(!back){solid(poly(x+7,y-2,x+9,y+2,x+7,y+5,x+5,y+2),o.gem||C.cyan)}for(const i of[2,11]){dot(x+i,y+1,C.gold[3]);dot(x+i,y,C.gold[4])}break;
 case'crown':for(const i of[1,4,7,10]){solid(poly(x+i-1,y+3,x+i+.5,y-3,x+i+2,y+3),C.gold)}row(x,y+3,12,C.gold[1]);row(x,y+2,12,C.gold[4]);if(!back)dot(x+6,y+2,C.red[3]);break;
 case'antler':for(const d of[-1,1]){const a=d<0?x+2:x+10;solid(limb(1,a,y+1,a+d*3,y-5,a+d*2,y-10),C.bone);solid(limb(1,a+d*2,y-3,a+d*6,y-6,a+d*7,y-9),C.bone)}row(x+1,y+3,11,C.moss[3]);for(let i=1;i<12;i+=2)dot(x+i,y+2,C.green[4]);break;
 case'horn':for(const d of[-1,1]){const a=d<0?x+1:x+11;solid(limb(2,a,y+2,a+d*4,y-1,a+d*4,y-6),o.hornR||C.bone)}break;
 case'beast':solid(poly(x-1,y+6,x-1,y,x-2,y-5,x+3,y-2,x+9,y-2,x+14,y-5,x+13,y,x+13,y+6,x+10,y+4,x+2,y+4),c);if(!back){dot(x+2,y+1,C.gold[4]);dot(x+9,y+1,C.gold[4]);for(const i of[2,4,8,10])dot(x+i,y+5,C.bone[4])}break}}
// ---- four-legged beasts, insects
function beast(o,f,back){const P=pose(f),k=P.k,sq=k>=0&&k<3?2:0,lunge=k<0?0:[-1,-3,-4,5,7,5,2,0][k],by=(P.w?Math.sin(P.a*2)*1.2:[0,0,1,1][f&3]*(k<0?1:0))+sq,x=23+lunge*.6,gy=59,h=o.h||13,body=gy-h+by,L=o.len||10,d=1;
 const leg=(bx,ph,b,front)=>{const g=P.a+ph,sx=P.w?Math.cos(g)*4.5:k>=3&&k<6?(front?4:-3):0,up=P.w?Math.max(0,Math.sin(g))*4:0,fx=bx+sx+(front?1:-1),fy=gy-up;if(o.bug){const kx=bx+(front?5:-5)+sx*.5,ky=body-4;solid(limb(2,bx,body+1,kx,ky,fx+(front?5:-5),fy),o.limb,{bias:b});dot(fx+(front?5:-5),fy,C.bone[4])}else{const kx=bx+(front?-1:2)+sx*.4,ky=(body+gy)/2;solid(limb(4,bx,body+1,kx,ky),o.main,{bias:b});solid(limb(3,kx,ky,fx,fy-1),o.main,{bias:b});solid(poly(fx-1,fy-1,fx+4,fy,fx+4,fy+2,fx-2,fy+2),o.main,{bias:b+.2});for(const i of[0,2,4])dot(fx+i,fy+1,C.bone[3])}};
 const F=x+L*.72,H=x-L*.75;leg(F-2,2.2,-1,1);leg(H-1,.9,-1,0);if(o.bug)leg(x-2,3.6,-1,0);
 // tail
 const tw=P.w?Math.sin(P.a)*3:Math.sin(f)*1;if(o.tail=='sting'){const c=k<0?0:[-2,-5,-7,8,11,7,3,0][k];solid(limb(3,H-3,body-1,H-9,body-8,H-8+c*.2,body-18,H+1+c,body-23+Math.max(0,c)*.7),o.main);solid(poly(H+c,body-25+Math.max(0,c)*.7,H+8+c,body-22+Math.max(0,c)*.9,H+1+c,body-20+Math.max(0,c)*.7),C.cyan)}else solid(limb(3,H-3,body,H-9,body-3+tw*.4,H-14,body-6+tw,H-17,body-4+tw),o.main,{bias:-.2});
 solid(join(oval(H,body,o.bulk||6,(o.bulk||6)*.92),oval(x,body-.5,L*.7,(o.bulk||6)*.86),oval(F,body-1.5,(o.bulk||6)*1.06,(o.bulk||6)*1.04)),o.main,{bias:.1});
 if(o.belly)solid(poly(x-L*.6,body+3,x+L*.6,body+2,x+L*.5,body+5,x-L*.5,body+5),o.belly,{line:false});
 for(let i=0;i<7;i++){const a=H-3+i*(F-H+7)/6,s=(o.spike||5)*(.6+.5*Math.sin(i*.52));if(o.mane)solid(poly(a-2,body-4,a-3-s*.5,body-6-s,a+3,body-5),o.mane);else if(i&1)solid(poly(a-1.5,body-4,a-2-s*.3,body-5-s,a+2,body-4),o.spikeR||C.bone)}
 if(o.plates)for(let i=0;i<4;i++){const a=H-2+i*5;solid(poly(a-3,body-5,a+3,body-6,a+4,body+1,a,body+3,a-3,body),o.plates)}
 leg(F+1,-.6,.2,1);leg(H+2,3.6,.2,0);if(o.bug)leg(x+1,1.2,.2,1);
 const hx=F+7+(k<0?0:[-1,-3,-3,2,3,2,0,0][k]),hy=body-5+(k<0?0:[0,-2,-2,2,3,2,1,0][k]);
 solid(limb(5,F+2,body-3,hx,hy),o.main);
 if(back){solid(oval(hx-1,hy-1,5,4.6),o.main,{bias:-.3});for(const s of[-1,1])solid(poly(hx-3+s*2,hy-4,hx-1+s*4,hy-10,hx+1+s*2,hy-4),o.spikeR||o.main);if(o.mane)for(let i=0;i<4;i++)solid(poly(hx-5+i*2,hy-2,hx-7+i*2,hy-7,hx-1+i*2,hy-3),o.mane);return}
 const open=k>1&&k<6?3:k>=0?1:0;
 solid(poly(hx-3,hy+2,hx+7,hy+3+open,hx+6,hy+5+open,hx-2,hy+5+open*.6),o.main,{bias:-.6});if(open)solid(poly(hx,hy+2,hx+6,hy+2,hx+5,hy+3+open,hx,hy+3+open*.6),C.flesh,{line:false});
 solid(join(oval(hx-1,hy-1,5,4.6),poly(hx,hy-3,hx+8,hy-.5,hx+8,hy+2,hx-1,hy+4)),o.main,{bias:.3});for(let i=0;i<4;i++)dot(hx+2+i*2,hy+3,C.bone[4]);dot(hx+7,hy-.5,C.black[0]);
 for(const s of[0,1])if(o.horns)solid(limb(2,hx-3+s*3,hy-4,hx-6+s*2,hy-9,hx-3+s*3,hy-14),o.horns);else solid(poly(hx-4+s*3,hy-4,hx-5+s*3,hy-11,hx-1+s*3,hy-5),o.spikeR||o.main);
 dot(hx+1,hy-2,o.eye[4]);dot(hx+2,hy-2,o.eye[3]);dot(hx,hy-3,C.black[0]);dot(hx+1,hy-3,C.black[0]);if(o.mandible)for(const s of[0,1])solid(limb(1,hx+5,hy+2+s*2,hx+10,hy+1+s*4,hx+8,hy+4+s*2),C.bone)}
function treant(o,f,back){const P=pose(f),x=23+P.lean*.6,b=P.bob,g=s=>P.leg(s);for(const s of[-1,1]){const l=g(s);solid(limb(5,x+s*4,42,x+s*5+l.x*.7,50-l.y*.5,x+s*5+l.x,57-l.y),C.wood,{bias:s>0?0:-.6});for(const i of[-2,0,2])solid(limb(1,x+s*5+l.x+i,57-l.y,x+s*5+l.x+i*1.8,60-l.y),C.wood)}
 const up=P.k<0?0:[3,9,12,-3,-6,-5,-1,0][P.k],fx=P.k<0?0:[0,-1,-2,6,8,6,2,0][P.k];const arm=(s,q)=>{const ax=x+s*8,hx=x+s*13+(s>0?fx:0)+P.arm(s)*.6,hy=44-(s>0?up:0)+b;solid(limb(5,ax,28+b,(ax+hx)/2+s*2,(28+hy)/2+1,hx,hy),C.wood,{bias:q});solid(oval(hx,hy+2,5,4.6),C.wood,{bias:q+.2});for(const i of[-3,0,3])solid(limb(1,hx+i,hy+4,hx+i*1.3,hy+8),C.wood)};arm(-1,-.5);
 solid(poly(x-8,24+b,x+8,24+b,x+7,34+b,x+6,45,x-6,45,x-7,34+b),C.wood,{fold:1.3});for(let i=-5;i<6;i+=3)stroke(x+i,27+b,x+i*.8,43,C.wood[i%2?1:4]);if(!back){solid(oval(x-3,30+b,2,1.6),C.black);solid(oval(x+4,30+b,2,1.6),C.black);dot(x-3,30+b,C.gold[4]);dot(x+4,30+b,C.gold[4]);solid(poly(x-3,35+b,x+4,34+b,x+3,38+b,x-2,38+b),C.black)}for(let i=0;i<5;i++)dot(x-6+i*3,40-i%2*3,C.green[3+i%2]);
 const leaf=[[0,14,8,6],[-8,18,6,5],[8,18,6,5],[-4,10,6,5],[5,10,6,5],[0,20,9,4]];for(const[i,y,rx,ry]of leaf){solid(oval(x+i,y+b,rx,ry),C.green,{fold:2.1,seed:i});}for(let i=0;i<22;i++){const a=x-13+hash(i,1)*26,y=7+hash(i,2)*14+b;if(G.get(a,y))dot(a,y,C.green[hash(i,3)>.5?4:1])}arm(1,.2)}
function ogre(o,f,back){const P=pose(f),x=23+P.lean*.7,b=P.bob,sk=C.crimson;for(const s of[-1,1]){const l=P.leg(s);solid(limb(6,x+s*4,42,x+s*5+l.x*.6,49-l.y*.4,x+s*5+l.x,56-l.y),C.fur,{bias:s>0?0:-.6});solid(poly(x+s*5+l.x-3,56-l.y,x+s*5+l.x+4,56-l.y,x+s*5+l.x+5,60-l.y,x+s*5+l.x-3,60-l.y),C.black)}
 const q=(P.k<0?-72:P.sw)*Math.PI/180,d=back?-1:1;let hx=x+d*11+P.arm(1)*.5,hy=40+b;if(P.k>=0){hx=x+d*(4+Math.cos(q)*9);hy=28+Math.sin(q)*9}const cx=Math.cos(q)*d,sy=Math.sin(q);const wp=()=>{rod(hx-cx*6,hy-sy*6,hx+cx*16,hy+sy*16,C.wood,2);const ex=hx+cx*14,ey=hy+sy*14;for(const s of[-1,1])solid(poly(ex-sy*s*1,ey+cx*s*1,ex-sy*s*9+cx*5,ey+cx*s*9+sy*5,ex-sy*s*10-cx*3,ey+cx*s*10-sy*3,ex-sy*s*1-cx*4,ey+cx*s*1-sy*4),C.iron)};
 const am=(s,h,bi)=>{solid(limb(6,x+s*9,26+b,(x+s*9+h[0])/2+s*3,(26+b+h[1])/2+1),sk,{bias:bi});solid(limb(5,(x+s*9+h[0])/2+s*3,(26+b+h[1])/2+1,h[0],h[1]),sk,{bias:bi+.2});solid(oval(h[0],h[1],3,3),sk);solid(oval(x+s*9,24+b,5,4),C.iron,{bias:bi+.2});solid(poly(x+s*9-2,21+b,x+s*12,14+b,x+s*9+2,21+b),C.bone)};
 am(-d,[x-d*12-P.arm(1)*.5,41+b],-.5);if(back)wp();solid(poly(x-10,22+b,x+10,22+b,x+9,34+b,x+7,44,x-7,44,x-9,34+b),sk,{bias:.1});if(!back){stroke(x,25+b,x,38+b,sk[1]);row(x-6,31+b,5,sk[1]);row(x+2,31+b,5,sk[1]);row(x-4,35+b,3,sk[1]);row(x+2,35+b,3,sk[1])}stroke(x-9,24+b,x+7,40,C.leather[3]);stroke(x-9,25+b,x+6,40,C.leather[1]);solid(poly(x-8,42,x+8,42,x+7,50,x+2,48,x,52,x-3,48,x-7,50),C.leather,{fold:1.2});row(x-7,42,15,C.gold[2]);dot(x,42,C.bone[4]);dot(x+1,43,C.bone[4]);
 solid(join(oval(x,17+b,7,6.4),poly(x-5,19+b,x+6,19+b,x+4,25+b,x-3,25+b)),sk,{bias:.2});for(const s of[-1,1])solid(limb(3,x+s*5,13+b,x+s*11,10+b,x+s*12,3+b),C.bone);for(let i=0;i<4;i++)solid(poly(x-4+i*3,12+b,x-5+i*3,6+b-i%2*2,x-1+i*3,12+b),C.black);if(!back){row(x-4,16+b,3,C.black[0]);row(x+2,16+b,3,C.black[0]);dot(x-2,17+b,C.fire[4]);dot(x-3,17+b,C.fire[3]);dot(x+3,17+b,C.fire[4]);dot(x+4,17+b,C.fire[3]);row(x-3,22+b,7,C.black[0]);for(const i of[-3,3]){dot(x+i,21+b,C.bone[4]);dot(x+i,20+b,C.bone[3])}}am(d,[hx,hy],.2);if(!back){wp();solid(oval(hx,hy,3,3),sk)}}
const H={skin:C.skin};
const cast=[
 // human
 {...H,main:C.cream,sleeve:C.cream,fore:C.skin,legs:C.brown,boots:C.leather,apron:C.leather,hair:C.hairbrown,hat:'bandana',hatR:C.red,weapon:'pick'},
 {...H,main:C.red,body:'plate',sleeve:C.iron,pauldron:C.steel,glove:C.steel,legs:C.iron,boots:C.steel,greave:C.steel,tabard:C.red,hair:C.hairbrown,hat:'helm',plume:C.red,weapon:'sword',shield:'kite',cape:C.crimson,capeLen:19},
 {...H,main:C.navy,body:'coat',straps:C.leather,sleeve:C.navy,glove:C.leather,legs:C.darkleather,hair:C.hairblack,hat:'cap',hatR:C.leather,weapon:'gun',cross:true},
 {...H,main:C.crimson,body:'coat',sleeve:C.crimson,trim:C.gold,pauldron:C.steel,glove:C.white,legs:C.white,boots:C.darkleather,hair:C.hairred,hat:'helm',hatR:C.iron,plume:C.white,weapon:'gun',cape:C.navy},
 {...H,main:C.red,body:'plate',plate:C.gold,sleeve:C.steel,pauldron:C.gold,glove:C.steel,legs:C.iron,boots:C.steel,tabard:C.red,hair:C.hairbrown,hat:'crown',weapon:'great',cape:C.crimson,trim:C.gold,collar:C.white},
 {...H,fem:1,long:1,main:C.crimson,body:'gown',skirt:C.crimson,panel:C.cream,sleeve:C.white,trim:C.gold,hair:C.hairred,hat:'crown',weapon:'staff',gem:C.fire,cape:C.navy,collar:C.white},
 // elf
 {skin:C.pale,ears:'elf',main:C.teal,sleeve:C.white,fore:C.pale,legs:C.white,boots:C.leather,apron:C.white,hair:C.blond,weapon:'pick'},
 {skin:C.pale,ears:'elf',main:C.white,body:'plate',plate:C.silver,sleeve:C.white,pauldron:C.silver,glove:C.silver,legs:C.white,boots:C.silver,tabard:C.teal,hair:C.blond,long:1,hat:'circlet',weapon:'sword',shield:'kite',shieldR:C.silver,cape:C.teal},
 {skin:C.pale,ears:'elf',main:C.green,body:'coat',straps:C.leather,sleeve:C.teal,glove:C.leather,legs:C.brown,boots:C.leather,hair:C.blond,long:1,weapon:'bow',cape:C.green,capeLen:17},
 {skin:C.pale,ears:'elf',fem:1,main:C.white,body:'robe',panel:C.teal,sleeve:C.white,trim:C.gold,hair:C.silver,long:1,hat:'circlet',weapon:'staff',cape:C.teal},
 {skin:C.pale,ears:'elf',main:C.teal,body:'robe',skirt:C.white,panel:C.teal,sleeve:C.white,trim:C.gold,pauldron:C.gold,hair:C.silver,long:1,hat:'crown',weapon:'staff',cape:C.blue,collar:C.white},
 {skin:C.pale,ears:'elf',fem:1,main:C.white,body:'gown',panel:C.cyan,sleeve:C.pale,trim:C.gold,hair:C.blond,long:1,hat:'crown',weapon:'staff',cape:C.teal},
 // druid
 {skin:C.skin,main:C.moss,sleeve:C.brown,fore:C.skin,legs:C.brown,boots:C.fur,apron:C.leather,hair:C.hairgreen,hat:'antler',weapon:'axe'},
 {kind:treant},
 {skin:C.skin,ears:'elf',main:C.moss,body:'coat',straps:C.leather,sleeve:C.brown,glove:C.leather,legs:C.brown,boots:C.fur,hair:C.hairbrown,hat:'hood',hatR:C.green,weapon:'bow',cape:C.green,capeLen:16},
 {skin:C.skin,main:C.brown,body:'coat',sleeve:C.fur,pauldron:C.fur,glove:C.leather,legs:C.darkleather,boots:C.fur,hair:C.hairbrown,hat:'beast',hatR:C.fur,weapon:'spear',cape:C.fur,collar:C.fur,blade:C.bone},
 {skin:C.skin,main:C.green,body:'robe',panel:C.brown,sleeve:C.moss,trim:C.gold,hair:C.hairgreen,long:1,hat:'antler',weapon:'staff',gem:C.green,cape:C.moss,collar:C.fur},
 {skin:C.skin,fem:1,main:C.moss,body:'gown',panel:C.green,sleeve:C.skin,trim:C.gold,hair:C.hairred,long:1,hat:'antler',weapon:'staff',gem:C.green,cape:C.green},
 // brood
 {kind:beast,bug:1,main:C.flesh,limb:C.chitin,plates:C.chitin,h:10,len:8,bulk:5.4,spike:3,eye:C.cyan},
 {kind:beast,main:C.chitin,belly:C.flesh,h:14,len:10,bulk:5.6,spike:9,eye:C.fire,mandible:1,horns:C.bone},
 {kind:beast,bug:1,main:C.chitin,limb:C.chitin,belly:C.flesh,tail:'sting',h:13,len:9,bulk:5.6,spike:4,eye:C.cyan},
 {kind:beast,main:C.purple,plates:C.chitin,belly:C.flesh,h:16,len:12,bulk:7.6,spike:11,eye:C.fire,horns:C.bone,mandible:1},
 {skin:C.ash,main:C.chitin,body:'plate',plate:C.purple,sleeve:C.chitin,pauldron:C.bone,glove:C.bone,legs:C.chitin,boots:C.purple,hair:C.hairblack,hat:'horn',weapon:'great',blade:C.cyan,slash:C.cyan,cape:C.purple,eye:C.cyan[3]},
 {skin:C.ash,fem:1,long:1,main:C.purple,body:'gown',panel:C.flesh,sleeve:C.ash,trim:C.cyan,hair:C.violet,hat:'horn',weapon:'staff',gem:C.cyan,pole:C.bone,cape:C.chitin,eye:C.cyan[3]},
 // the Trials and roaming raiders
 {kind:beast,main:C.fur,mane:C.violet,h:15,len:11,bulk:6,spike:8,eye:C.fire},
 {kind:ogre},
 {skin:C.skin,main:C.black,body:'coat',straps:C.leather,sleeve:C.darkleather,pauldron:C.iron,glove:C.leather,legs:C.darkleather,hair:C.hairblack,hat:'hood',hatR:C.crimson,glow:C.fire,weapon:'axe',shield:'round',shieldR:C.wood,cape:C.crimson,capeLen:15},
 {skin:C.skin,main:C.darkleather,body:'coat',straps:C.leather,sleeve:C.black,glove:C.leather,legs:C.black,hair:C.hairblack,hat:'hood',hatR:C.purple,glow:C.fire,weapon:'bow',cape:C.purple,capeLen:15}];
const wings=(ra,rb)=>(x,sh,hip,P,back)=>{const old=G,t=new Pic();G=t;const fl=P.w?Math.sin(P.a)*2:P.k>=0?-3:0;for(const s of[-1,1]){solid(poly(x+s*3,sh+3,x+s*11,sh-12+fl,x+s*21,sh-9+fl,x+s*18,sh-1+fl,x+s*16,sh+5,x+s*11,sh+4,x+s*8,sh+10),ra);solid(limb(1,x+s*3,sh+3,x+s*11,sh-12+fl,x+s*21,sh-9+fl),rb);stroke(x+s*11,sh-11+fl,x+s*16,sh+4,rb[2]);stroke(x+s*11,sh-11+fl,x+s*10,sh+5,rb[2])}G=old;if(back){t.d.forEach((c,i)=>{if(c)G.d[i]=c})}else t.d.forEach((c,i)=>{if(c&&!G.d[i])G.d[i]=c})};
const heroes=[
 {...H,main:C.white,body:'plate',plate:C.gold,sleeve:C.steel,pauldron:C.gold,glove:C.gold,legs:C.white,boots:C.gold,tabard:C.white,hair:C.blond,weapon:'great',blade:C.fire,slash:C.fire,cape:C.red,trim:C.gold,capeLen:24},
 {skin:C.pale,ears:'elf',fem:1,long:1,main:C.navy,body:'coat',straps:C.leather,sleeve:C.violet,pauldron:C.silver,glove:C.leather,legs:C.navy,boots:C.silver,hair:C.silver,hat:'circlet',gem:C.blue,weapon:'bow',bow:C.silver,cape:C.violet,capeLen:23},
 {...H,main:C.navy,body:'robe',panel:C.violet,sleeve:C.navy,trim:C.gold,hair:C.silver,long:1,hat:'wizard',hatR:C.navy,weapon:'staff',gem:C.blue,cape:C.navy},
 {...H,skin:C.leather,main:C.brown,body:'plate',plate:C.iron,sleeve:C.leather,pauldron:C.iron,glove:C.iron,legs:C.darkleather,boots:C.iron,hair:C.hairblack,hat:'horn',weapon:'axe',shield:'round',shieldR:C.iron,cape:C.fur,collar:C.fur},
 {skin:C.pale,main:C.black,body:'coat',straps:C.purple,sleeve:C.black,glove:C.black,legs:C.black,boots:C.darkleather,hair:C.violet,hat:'hood',hatR:C.purple,glow:C.flesh,weapon:'sword',blade:C.violet,slash:C.violet,cape:C.purple,capeLen:21},
 {...H,main:C.white,body:'robe',panel:C.gold,sleeve:C.white,trim:C.gold,pauldron:C.gold,hair:C.blond,long:1,hat:'circlet',gem:C.fire,weapon:'staff',cape:C.cream},
 {...H,main:C.navy,body:'plate',plate:C.blue,sleeve:C.steel,pauldron:C.blue,glove:C.steel,legs:C.iron,boots:C.blue,tabard:C.navy,hair:C.hairblack,hat:'visor',hatR:C.blue,glow:C.fire,plume:C.gold,weapon:'spear',blade:C.gold,cape:C.violet},
 {skin:C.pale,fem:1,long:1,main:C.blue,body:'gown',panel:C.cyan,sleeve:C.white,trim:C.cyan,hair:C.teal,hat:'circlet',weapon:'staff',cape:C.teal,collar:C.white},
 {skin:C.ash,main:C.crimson,body:'plate',plate:C.red,sleeve:C.crimson,pauldron:C.bone,glove:C.red,legs:C.black,boots:C.red,hair:C.hairred,long:1,hat:'horn',weapon:'orb',gem:C.fire,extra:wings(C.crimson,C.bone),eye:C.fire[3]}];
function sheet(name,list){const rows=list.length*2,W=CW*20,HH=CH*rows,px=Buffer.alloc(W*HH*4);list.forEach((o,i)=>{for(const b of[0,1])for(let f=0;f<20;f++){G=new Pic();(o.kind||human)(o,f,!!b);G.d.forEach((c,k)=>{if(!c)return;const x=k%CW+f*CW,y=Math.floor(k/CW)+(i*2+b)*CH,q=(y*W+x)*4;px[q]=c[0];px[q+1]=c[1];px[q+2]=c[2];px[q+3]=255})}});png(name,W,HH,px)}
sheet('RealmActors',cast);sheet('RealmHeroes',heroes);
// ---- the ember dragon: 160 x 128, four breathing frames
{const W=160,HH=128,px=Buffer.alloc(W*4*HH*4),D=C.crimson,BL=R('3b1a10 8a4a26 c08243 e2b768 f8e6b0'),WG=R('1d0912 45101f 6f1c2b 9c3233 c65a45');
 for(let f=0;f<4;f++){G=new Pic(W,HH);const b=[0,1,2,1][f],w=[0,3,6,3][f];
 const curve=(pts,r0,r1,ramp,o={})=>{const n=26,at=t=>{const k=t*(pts.length-1),i=Math.min(pts.length-2,Math.floor(k)),u=k-i,p=pts[Math.max(0,i-1)],q=pts[i],r=pts[i+1],s=pts[Math.min(pts.length-1,i+2)],h=(a,b2,c,d)=>.5*(2*b2+(c-a)*u+(2*a-5*b2+4*c-d)*u*u+(3*b2-a-3*c+d)*u*u*u);return[h(p[0],q[0],r[0],s[0]),h(p[1],q[1],r[1],s[1])]};let m=M();for(let i=0;i<=n;i++){const t=i/n,[x,y]=at(t),r=r0+(r1-r0)*t;m=join(m,oval(x,y,r,r))}solid(m,ramp,o);if(o.spines)for(let i=2;i<n;i+=3){const t=i/n,[x,y]=at(t),[a,c]=at(Math.min(1,t+.03)),l=Math.hypot(a-x,c-y)||1,nx=(c-y)/l*o.spines,ny=-(a-x)/l*o.spines,r=r0+(r1-r0)*t;solid(poly(x+nx*r-3,y+ny*r+1,x+nx*(r+7),y+ny*(r+7),x+nx*r+3,y+ny*r+1),C.bone)}if(o.belly)for(let i=1;i<n;i++){const t=i/n,[x,y]=at(t),r=r0+(r1-r0)*t;solid(oval(x-o.belly*r*.35,y+r*.45,r*.5,r*.42),BL,{line:false});if(i%2)row(x-o.belly*r*.35-r*.4,y+r*.55,Math.round(r*.8),BL[1])}return at};
 const wing=(s,q)=>{const sx=78+s*8,sy=58+b,p=[[sx,sy],[sx+s*20,sy-34-w],[sx+s*62,sy-44-w*1.6],[sx+s*68,sy-8-w],[sx+s*56,sy+2],[sx+s*48,sy+20],[sx+s*36,sy+8],[sx+s*26,sy+26],[sx+s*16,sy+14]];solid(poly(...p.flat()),q?WG:WG,{bias:q?-.4:.1,fold:.35});for(const e of[2,3,5,7]){const a=p[1],c=p[e];stroke(a[0],a[1],c[0],c[1],D[1]);solid(limb(2,a[0],a[1],(a[0]+c[0])/2,(a[1]+c[1])/2,c[0],c[1]),D,{bias:.2})}solid(limb(5,sx,sy,sx+s*12,sy-18-w*.5,sx+s*20,sy-34-w),D,{bias:.3});solid(poly(sx+s*17,sy-33-w,sx+s*21,sy-46-w,sx+s*24,sy-33-w),C.bone)};
 wing(-1,1);wing(1,0);
 curve([[62,96],[30,108],[12,98],[18,80],[36,84]],9,2,D,{spines:1});solid(poly(33,79,46,82,36,91),C.bone);
 for(const s of[1,-1]){const x=78+s*19;solid(oval(x-s*4,92+b,13,14),D,{bias:s>0?.1:-.5});solid(limb(8,x,100,x+s*6,110,x+s*3,116),D,{bias:s>0?.1:-.5});solid(poly(x-6,113,x+s*3+9,113,x+s*3+12,120,x-8,120),D);for(let i=0;i<4;i++)solid(poly(x-8+i*6,117,x-10+i*6,123,x-4+i*6,119),C.bone)}
 solid(oval(78,82+b,24,28),D,{bias:.1});for(let i=0;i<8;i++){solid(oval(80,62+i*6.4+b,11+Math.sin(i*.45)*5,4.2),BL,{bias:.2-i*.12})}
 for(let y=60;y<106;y+=5)for(let x=54;x<104;x+=6){const o=(y/5&1)*3;const c=G.get(x+o,y+b);if(c===D[2]||c===D[3]){dot(x+o,y+b,D[1]);dot(x+o+1,y+b+1,D[1]);dot(x+o+1,y+b-1,D[4])}}
 for(const s of[1,-1]){solid(limb(7,78+s*18,66+b,78+s*30,78+b,78+s*24,90+b),D,{bias:s>0?.2:-.3});for(let i=-1;i<2;i++)solid(poly(76+s*24+i*4,90+b,75+s*24+i*5,99+b,80+s*24+i*4,91+b),C.bone)}
 curve([[78,66+b],[70,48+b],[78,32+b],[94,27+b]],13,8,D,{spines:1,belly:-1});
 const hx=98,hy=25+b;for(const s of[0,1])solid(limb(4,hx-4+s*5,hy-7,hx-16+s*5,hy-15,hx-24+s*7,hy-13,hx-30+s*8,hy-21),C.bone,{bias:s?.2:-.5});
 const op=[2,3,5,3][f];solid(poly(hx-4,hy+5,hx+25,hy+6+op,hx+22,hy+11+op,hx+4,hy+13+op*.5),D,{bias:-.4});solid(poly(hx+4,hy+4,hx+25,hy+3,hx+23,hy+7+op,hx+5,hy+8),C.fire,{line:false,bias:-.3});
 solid(join(oval(hx,hy,12,10),poly(hx+2,hy-8,hx+18,hy-4,hx+29,hy-2,hx+29,hy+4,hx+4,hy+6)),D,{bias:.3});for(let i=0;i<6;i++){solid(poly(hx+7+i*4,hy+4,hx+8+i*4,hy+8,hx+10+i*4,hy+4),C.bone);if(i<5)solid(poly(hx+7+i*4,hy+8+op,hx+8+i*4,hy+5+op,hx+10+i*4,hy+8+op),C.bone)}
 solid(poly(hx+1,hy-7,hx+12,hy-4,hx+3,hy-3),D,{bias:1});row(hx+4,hy-3,5,C.black[0]);row(hx+5,hy-2,4,C.fire[4]);dot(hx+7,hy-2,C.black[0]);row(hx+5,hy-1,3,C.fire[2]);dot(hx+26,hy-1,C.black[0]);dot(hx+25,hy-1,C.black[0]);for(const s of[-9,-5])solid(poly(hx+s,hy+2,hx+s-9,hy+6-s*.2,hx+s+2,hy+7),D,{bias:.2});
 for(let i=0;i<9;i++){const x=hx+27+hash(i,f,2)*20,y=hy+2-hash(i,f,3)*22;dot(x,y,C.fire[2+i%3])}
 G.d.forEach((c,k)=>{if(!c)return;const q=(Math.floor(k/W)*W*4+k%W+f*W)*4;px[q]=c[0];px[q+1]=c[1];px[q+2]=c[2];px[q+3]=255})}
 png('RealmDragon',W*4,HH,px)}
