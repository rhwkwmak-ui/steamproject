// Reproducible original pixel sheets. Run from repository root with node tools/illuminate.mjs
import {writeFileSync} from 'node:fs';
import {deflateSync,crc32} from 'node:zlib';
const out='game/Assets/Game/Resources/', dark='251e31',gold='efad46',light='ffeb9e',ivory='fff1ce',ink='282439';
const palettes=[
 '462338 85253d c94240 f77d4c ffc963 565064 958381 e9d5ac',
 '142640 105060 168479 3ad8ae bffff1 506386 90b7cb f3ffec',
 '282635 264638 477338 8eb641 e6e766 663831 a45b2c f7b04b',
 '201830 47204c 704098 b05193 ff527a 394577 16b4b6 84ffe7'
].map(p=>p.split(' '));
let w,h,buf,X=0,Y=0,seed=14;
// S = fine pixels per design pixel. Shapes are rasterised at the fine resolution, so every sheet
// keeps its cell grid but carries S x S times the dots (R28 HD pass).
let S=2,CLIP=0; // CLIP keeps swung weapons inside their animation cell
function page(a,b){w=a*S;h=b*S;buf=Buffer.alloc((4*w+1)*h)}
function word(v){let b=Buffer.alloc(4);b.writeUInt32BE(v);return b}
function chunk(k,data){let b=Buffer.concat([Buffer.from(k),data]);return Buffer.concat([word(data.length),b,word(crc32(b))])}
function noise(x,y){let n=Math.imul(x*374761393+y*668265263^1274126177,1103515245);return((n^n>>>15)>>>0)/4294967296}
// One upper-left key light for every sheet: tinted outlines, edge light, violet core shade, fine dither.
function illuminate(cw,ch,grain=1){
 const src=Buffer.from(buf),at=(x,y)=>(4*w+1)*y+1+x*4,D=[0x25,0x1e,0x31];
 const alpha=(x,y,cx,cy)=>x<cx||y<cy||x>=cx+cw||y>=cy+ch?0:src[at(x,y)+3];
 for(let y=0;y<h;y++)for(let x=0;x<w;x++){
  const o=at(x,y);if(!src[o+3])continue;
  const cx=x-x%cw,cy=y-y%ch,c=[src[o],src[o+1],src[o+2]],isD=c[0]==D[0]&&c[1]==D[1]&&c[2]==D[2];
  const diff=(i,j)=>{if(!alpha(x+i,y+j,cx,cy))return 2;const k=at(x+i,y+j);return Math.abs(src[k]-c[0])+Math.abs(src[k+1]-c[1])+Math.abs(src[k+2]-c[2])>70?1:0};
  if(isD){ // outline inherits a dark tone of the material it wraps
   let n=0,m=[0,0,0];for(let j=-2;j<=2;j++)for(let i=-2;i<=2;i++){if(!alpha(x+i,y+j,cx,cy))continue;const k=at(x+i,y+j);
    if(src[k]==D[0]&&src[k+1]==D[1])continue;n++;for(let z=0;z<3;z++)m[z]+=src[k+z]}
   if(n)for(let z=0;z<3;z++)buf[o+z]=Math.round(D[z]*.62+m[z]/n*.24);
   continue}
  let l=0;
  if(diff(0,-1)||diff(-1,-1))l+=.13;else if(diff(0,-2)||diff(-2,-1))l+=.06;
  if(diff(0,1)||diff(1,1))l-=.17;else if(diff(1,2)||diff(2,1))l-=.09;else if(diff(2,3)||diff(3,2))l-=.04;
  l+=(noise(x,y)-.5)*.055*grain+(noise(x>>1,(y>>1)+91)-.5)*.05*grain;
  l+=.05-.11*((y-cy)/ch);
  for(let z=0;z<3;z++){let v=c[z];v=l>0?v+(255-v)*l*[1,.93,.74][z]:v*(1+l*[1.12,1.18,.72][z]);buf[o+z]=Math.max(0,Math.min(255,Math.round(v)))}}
}
function save(name,cw=0,ch=0,grain=1){if(cw)illuminate(cw*S,ch*S,grain);writeFileSync((process.env.ART_OUT||out)+name+'.png',Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',Buffer.concat([word(w),word(h),Buffer.from([8,6,0,0,0])])),chunk('IDAT',deflateSync(buf)),chunk('IEND',Buffer.alloc(0))]))}
function rnd(n){seed=(Math.imul(seed,1664525)+1013904223)>>>0;return Math.floor(seed/4294967296*n)}
let q=function(x,y,c){if(x<0||x>=w||y<0||y>=h)return;if(CLIP&&(x<X*S||x>=(X+CLIP)*S||y<Y*S||y>=(Y+CLIP)*S))return;buf.writeUInt32BE(parseInt(c+'ff',16),(4*w+1)*y+1+x*4)}
function fx(v){return Math.round((v+X)*S)}
function fy(v){return Math.round((v+Y)*S)}
function rect(x,y,a,b,c){let x0=fx(x),y0=fy(y),m=Math.round(a*S),n=Math.round(b*S);for(let j=0;j<n;j++)for(let i=0;i<m;i++)q(x0+i,y0+j,c)}
function p(x,y,c){rect(x,y,1,1,c)}
function line(x,y,u,v,c,n=1){
 const x0=(x+X+.5)*S,y0=(y+Y+.5)*S,x1=(u+X+.5)*S,y1=(v+Y+.5)*S,r=n*S/2,L=(x1-x0)**2+(y1-y0)**2;
 for(let j=Math.floor(Math.min(y0,y1)-r);j<=Math.max(y0,y1)+r;j++)for(let i=Math.floor(Math.min(x0,x1)-r);i<=Math.max(x0,x1)+r;i++){
  const a=i+.5-x0,b=j+.5-y0,t=L?Math.max(0,Math.min(1,(a*(x1-x0)+b*(y1-y0))/L)):0;
  if(Math.hypot(a-t*(x1-x0),b-t*(y1-y0))<=r+.05)q(i,j,c)}}
function poly(c,...a){a=a.map((v,i)=>((i%2?v+Y:v+X)+.5)*S);let ys=a.filter((_,i)=>i%2);
 for(let y=Math.floor(Math.min(...ys));y<=Math.max(...ys);y++){let m=y+.5,xs=[];
 for(let i=0,j=a.length-2;i<a.length;j=i,i+=2)if((a[i+1]>m)!=(a[j+1]>m))xs.push(a[i]+(m-a[i+1])*(a[j]-a[i])/(a[j+1]-a[i+1]));
 xs.sort((a,b)=>a-b);for(let i=0;i<xs.length;i+=2)for(let x=Math.round(xs[i]-.5);x<=Math.round(xs[i+1]-.5);x++)q(x,y,c)}}
function oval(x,y,a,b,c){const cx=(x+X+.5)*S,cy=(y+Y+.5)*S,m=(a+.5)*S,n=(b+.5)*S;
 for(let j=Math.floor(cy-n);j<=cy+n;j++)for(let i=Math.floor(cx-m);i<=cx+m;i++)if(((i+.5-cx)/m)**2+((j+.5-cy)/n)**2<=1)q(i,j,c)}
function bead(x,y,a,b,c,d,e){oval(x,y,a,b,dark);oval(x,y,a-1,b-1,c);oval(x-1,y-1,Math.max(1,a-2),Math.max(1,b-2),d);line(x-Math.floor(a*.5),y-Math.floor(b*.6),x-1,y-Math.floor(b*.6),e)}
function gem(x,y,a,b,c,d,e){poly(dark,x,y-b-2,x+a+1,y,x,y+b+2,x-a-1,y);poly(c,x,y-b,x+a,y,x,y+b,x-a,y);poly(d,x,y-b,x,y+b,x-a,y);line(x,y-b+1,x-a+1,y,e);p(x,y-1,ivory)}
function star(x,y,c){line(x-2,y,x+2,y,c);line(x,y-3,x,y+3,c);p(x,y,ivory)}
function rod(x,y,u,v,c,n){line(x,y,u,v,dark,n+2);line(x,y,u,v,c,n)}
function flag(x,y,f,c,d){rod(x,y,x,y+19,gold,1);bead(x,y,2,2,gold,light,ivory);for(let i=1;i<24;i++){let dy=Math.round(2*Math.sin(i*.27+f*1.57));rect(x+i,y+3+dy,1,10-Math.max(0,5-Math.abs(i-18)),dy>0?c:d);p(x+i,y+3+dy,light)}gem(x+7,y+7,2,3,gold,light,ivory)}
function foliage(x,y,r,k=0){
 let a=[['173833','27533a','49803e','88ac46','d6d969'],['53313a','9b4c2b','d57832','eda737','ffe081'],['192f36','204539','266451','4c9565','94c579'],['51253f','924465','cc6381','ef9c96','ffe7bd']][k];
 oval(x,y,r,Math.ceil(r*.72),a[0]);
 for(let j=0;j<32;j++){let u=rnd(2*r)-r,v=rnd(r)-r*.65;if(u*u+v*v>r*r*.92)continue;
 let m=Math.max(2,Math.floor(r*.27)),q=(u+v<0?2:1);
 oval(x+u,y+v,m,m-1,a[q]);oval(x+u-1,y+v-2,m-1,Math.max(1,m-2),a[q+1]);rect(x+u-2,y+v-3,2,1,a[q+2])}}
function keep(r,f){
 let [a,b,c,d,e,j,k,l]=palettes[r],t=[0,-2,0,2][f];seed=217+r;
 oval(96,155,89,24,'352d3a');oval(94,152,86,23,j);oval(93,149,84,22,k);
 for(let i=0;i<70;i++)rect(32+rnd(128),142+rnd(24),rnd(5)+1,1,l);
 function window(x,y){bead(x,y,4,8,a,b,d);rect(x-2,y-4,4,9,light);line(x,y-5,x,y+5,b);line(x-2,y,x+2,y,b);rect(x-4,y+7,9,2,l)}
 function arch(x,y){bead(x,y-19,16,18,j,k,l);rect(x-16,y-18,33,19,k);oval(x,y-19,12,14,a);rect(x-12,y-18,25,19,a);for(let i=-10;i<=10;i+=4)rect(x+i,y-22,3,23,b);rect(x-12,y-14,25,2,j);rect(x-12,y-6,25,2,j);gem(x,y-32,4,5,gold,light,ivory);for(let i=0;i<3;i++)rect(x-14-i*3,y+i*3,29+i*6,3,i==1?j:l)}
 function tower(x,y,w,h,roof){
 let z=y-h;rect(x-w-1,z,w*2+3,h+1,dark);rect(x-w,z,w*2,h,j);rect(x-w,z,w+5,h,k);rect(x-w+2,z,w-4,h,l);
 for(let i=0;i<h;i+=5)for(let u=-w;u<w-5;u+=7)if(rnd(4)==0)rect(x+u,z+i,5,2,u>0?k:'c4a584');
 for(let v of [z+3,y-8]){rect(x-w-2,v,w*2+4,5,j);rect(x-w-2,v,w+6,2,l)}
 if(roof){
 poly(dark,x,z-roof-3,x+w+6,z+3,x-w-6,z+3);
 for(let v=1;v<=roof;v++){let m=Math.floor((w+4)*Math.pow(v/roof,1.35)),u=z-roof+v;
 rect(x-m,u,m*2+1,1,v%5==0?b:c);rect(x+Math.floor(m*.22),u,Math.ceil(m*.78)+1,1,v%5==0?a:b);rect(x-m,u,Math.ceil(m*.46),1,v%5==0?c:d);if(v%5==1)rect(x-m,u,m,1,d)}
 rect(x-w-3,z,w*2+6,2,gold);bead(x,z-roof,3,4,b,gold,light)
 }else for(let i=-w;i<w-3;i+=8){rect(x+i,z-6,6,9,j);rect(x+i,z-6,5,6,l)}
 window(x-3,z+16);if(w>15)window(x+10,z+16);
 }
 if(r===0){
 flag(95,6,f,b,c);tower(95,124,26,53,43);
 for(let x of [53,137]){tower(x,136,18,49,39);flag(x,29,f,b,c)}
 tower(95,155,39,43,29);
 for(let x of [28,160]){tower(x,154,17,40,32);rect(x-7,136,12,15,b);gem(x-1,141,3,5,gold,light,ivory)}
 tower(95,169,22,36,22);arch(95,168);
 for(let x of [58,129]){rod(x,122,x,157,gold,1);flag(x,118,f,b,c);bead(x,158,6,5,b,c,d)}
 }else if(r===1){
 function spire(x,y,m,h){poly(a,x-m,y,x-6,y-h+28,x,y-h-4,x+8,y-h+28,x+m,y);poly(k,x-m+2,y,x-4,y-h+26,x,y-h,x+m-2,y);poly(l,x-m+2,y,x,y-h+2,x+2,y);gem(x,y-h+22,6,18,b,d,e);for(let i of [34,41])line(x-8,y-h+i,x+8,y-h+i,gold,2);window(x,y-21)}
 for(let s of [-1,1]){spire(96+s*46,140,21,106);spire(96+s*71,154,12,67);for(let i=0;i<46;i++){let x=96+s*(i+14),y=91+Math.round(Math.sqrt(i)*6);rect(x,y,1,31,j);rect(x,y,1,6,l);p(x,y-1,gold)}}
 spire(96,163,34,112);gem(96,30+t,11,21,b,d,e);
 for(let s of [-1,1]){poly(l,96+s*10,72,96+s*27,27,96+s*23,61,96+s*10,90);gem(96+s*22,36-t,4,10,b,d,e);star(96+s*33,76+t,e);spire(96+s*29,160,13,67)}
 arch(96,167);for(let x of [42,150])gem(x,146+t,7,15,b,d,e)
 }else if(r===2){
 for(let s of [-1,1])for(let i=0;i<4;i++){rod(96,130,96+s*(34+i*13),165-i*6,j,13-i);line(96,125,96+s*(34+i*13),161-i*6,k,3);rod(96,118,96+s*58,59+i*7,k,12)}
 for(let i=-30;i<30;i++){let x=96+i;for(let y=48;y<157;y++)p(x+Math.sin(y*.065+i*.04)*5,y,i%9===0?a:i%6===0?l:i>5?j:k)}
 for(let [x,y,m] of [[43,81,32],[145,75,35],[69,53,38],[120,47,35],[92,36,35],[57,92,27],[123,83,30]])foliage(x,y,m);
 for(let x of [42,68,130,148]){line(x,95,x,119+t,b);bead(x,122+t,4,6,k,gold,light)}
 arch(94,166);for(let x of [41,140,155]){rect(x,150,5,13,ivory);oval(x+2,149,10,5,'b94432');rect(x,146,4,2,ivory)}
 gem(93,104+t,8,12,b,gold,light)
 }else{
 for(let s of [-1,1])for(let i=0;i<4;i++){let x=96+s*(75-13*i),y=148-i*9;
 poly(a,x-s*32,167,x-s*12,y-53,x+s*6,y-73,x+s*3,y-24,x+s*16,y+14);
 poly(c,x-s*26,160,x-s*10,y-50,x+s*5,y-70,x,y-29);line(x,y-51,x-s*14,y+3,d,2);gem(x-s*7,y-25,4,12,j,k,l)}
 for(let i=0;i<5;i++)bead(96,138-i*14,55-i*6+t,31,a,b,c);
 for(let s of [-1,1]){poly(a,96+s*10,104,96+s*27,55,96+s*35,15,96+s*44,70);line(96+s*35,23,96+s*24,77,d,3)}
 gem(96,63,17+t,36,j,k,l);for(let i=0;i<4;i++){let y=99+i*14;for(let s of [-1,1])rod(96+s*(47-i*3),y-13,96+s*7,y+6,c,7);gem(96,y+3,5+t,8,b,e,l)}
 }
}
page(768,768);for(let r=0;r<4;r++)for(let f=0;f<4;f++){X=f*192;Y=r*192;keep(r,f)}save('CrownSeats',192,192)

// Shared 20-frame rig: 0-3 breathe, 4-11 full walk cycle, 12-19 wind-up / strike / recover.
function pose(f){
 const walk=f>=4&&f<12,a=walk?(f-4)*Math.PI/4:0,k=f>=12?f-12:-1;
 return{walk,a,k,bob:walk?Math.round(Math.abs(Math.sin(a))*-2)+1:f<4?[0,0,1,1][f]:[0,1,1,-1,0,1,0,0][k],
  lean:walk?1:k<0?0:[-1,-3,-3,1,2,2,1,0][k],
  leg:s=>{const g=a+(s>0?0:Math.PI);return walk?{x:Math.round(Math.cos(g)*7),y:Math.max(0,Math.sin(g))*5}:k>=0?{x:s>0?[0,-1,-1,5,6,5,3,0][k]:[0,-1,-2,-3,-4,-3,-1,0][k],y:0}:{x:0,y:0}},
  arm:s=>walk?Math.round(-Math.cos(a+(s>0?0:Math.PI))*5):0,
  // blade angle in degrees, 0 = pointing right, negative = up
  swing:k<0?-58:[-118,-150,-158,-60,18,30,-10,-45][k]}}
function figure(r,job,f){
 const [a,b,c,d,e,j,k,l]=palettes[r],P=pose(f),hit=f>=12?[0,-2,-3,4,6,4,2,0][f-12]:0,step=P.walk?Math.round(Math.cos(P.a)*3):0,
 bob=P.bob,t=22+P.lean,y=22+bob,queen=job==5,royal=job>=4,elite=job==3,
 metal=r==0?'9aabc2':l,skin=r==3?'c3a5d3':'ffca91',hair=queen?['9d3433','ebefdf','bf5226','3387a4'][r]:[j,'f1d784',b,c][r];
 if((r===3&&!royal)||job==6&&r!==0){
 let z=elite||job===6?3:0,m=22+P.lean*1.6;
 for(let s of [-1,1])for(let i=0;i<3;i++){
 const g=P.a*1+(i%2?Math.PI:0)+(s>0?0:Math.PI),dx=P.walk?Math.cos(g)*3.5:0,up=P.walk?Math.max(0,Math.sin(g))*4:0;
 let n=16-i*4,u=36+i*3-up,leg=24+s*n+dx;
 rod(m+1,30,leg,25+i*3-up*.6,c,3);rod(leg,25+i*3-up*.6,leg+s*4+dx*.6,u,j,2);p(leg+s*4+dx*.6,u,e)}
 bead(m-2,y+5,10+z,10+z,a,c,d);for(let i=0;i<4;i++)line(m-9+i*2,y+1+i*3,m+3+i,y-1+i*3,i%2?b:d);
 for(let s of [-1,1]){let x=m+s*10,o=hit*.8;
 poly(b,x,y+5,x+s*7,y-11-z+o,x+s*6,y+7,x,y+11);line(x,y+6,x+s*7,y-11-z+o,d,2);
 if(job===1||elite||job===6){rod(x,y+6,x+s*6,y+13,c,4);rod(x+s*6,y+13,x+s*(8-Math.abs(o)*.4)+o,y-hit*.5,l,2)}
 if(job===2||job===6)gem(x,y-5-hit,4,10,j,k,l)}
 gem(m,y+1,6,10,b,c,d);bead(m,y+9,7,5,a,b,d);for(let i of [-4,0,4]){rect(m+i,y+7,2,3,l);p(m+i,y+7,ivory)}
 if(job===0)bead(m-5,y-5,7,5,j,k,l);if(elite)gem(m,y-7,5,10,j,k,l);
 if(hit>3)star(m+13,y+6,e);
 return}
 if(r==2&&job===1){
 for(let s of [-1,1]){const g=P.leg(s);rod(t+s*4,33,t+s*6+g.x*.7,42-g.y,j,5);rod(t+s*4,y,t+s*14+P.arm(s)*.5+(s>0?hit:0),y+6-Math.abs(hit)*1.3,k,6);bead(t+s*13+P.arm(s)*.5+(s>0?hit:0),y+9-Math.abs(hit)*1.5,6,6,j,k,l);foliage(t+s*10,y,6)}
 bead(t,y+3,9,14,j,k,l);for(let i=0;i<5;i++)line(t-5+i*3,y+5,t-5+i*3,y+14,i%2?j:l);foliage(t,y-9,10);rect(t-6,y,13,5,a);rect(t-4,y+1,2,3,e);rect(t+3,y+1,2,3,e);gem(t,y+10,3,4,b,d,e);return}
 const sway=P.walk?Math.round(Math.sin(P.a)*2)-3:-P.lean*.6;
 if(royal||job===1||elite){poly(a,t-7,y-1,t+6,y-1,t+7+sway*.4,40,t-14+sway,41-Math.abs(sway)*.5,t-11,y+7);
 poly(b,t-7,y,t+5,y,t+6+sway*.4,38,t-12+sway,39-Math.abs(sway)*.5);for(let i of [-7,-3,2])line(t+i*.6,y+8,t+i+sway*.8,37,i==-3?c:a);line(t-11+sway,38,t+5+sway*.4,37,gold)}
 for(let s of [-1,1]){const g=P.leg(s),x=t-P.lean*.5+s*3+g.x,z=43-g.y;rod(t+s*3-1,33,(t+s*3+x)/2+(g.y?1:0),38-g.y*.4,j,4);rod((t+s*3+x)/2+(g.y?1:0),38-g.y*.4,x,z-2,s>0?k:j,4);
 oval(x+1,z-1,4,2,ink);rect(x-2,z-3,5,2,job==0?'6b3f2f':metal);line(x-2,z-1,x+4,z-1,dark)}
 if(queen||r==1){poly(a,t-7,25,t+7,25,t+9+sway*.3,41,t-9+sway*.5,41);poly(c,t-6,25,t+6,25,t+8+sway*.3,40,t-8+sway*.5,40);for(let i of [-4,0,4])line(t+i*.8,29,t+i*1.4+sway*.3,38,i?b:d);line(t-7+sway*.5,39,t+7+sway*.3,39,gold)}
 // far arm behind the torso
 const arm=(s,hx,hy)=>{rod(t+s*6,y+3,(t+s*8+hx)/2,(y+4+hy)/2+1,k,4);rod((t+s*8+hx)/2,(y+4+hy)/2+1,hx,hy,k,4);bead(hx,hy,3,3,j,skin,l);if(job)bead(t+s*9,y+5,4,3,j,metal,ivory)};
 const bow=job===2&&r!=0,gun=r===0&&(job===2||elite),staff=!bow&&!gun&&(queen||elite||r==1&&royal),melee=job&&!bow&&!gun&&!staff;
 let hx=t+10,hy=y+11,ox=t-8,oy=y+10;
 if(P.walk){hx+=P.arm(1)*.7;ox+=P.arm(-1)*.7;hy-=Math.abs(P.arm(1))*.3;oy-=Math.abs(P.arm(-1))*.3}
 if(P.k>=0){
  if(melee||job==0){const q=P.swing*Math.PI/180;hx=t+6+Math.cos(q)*7;hy=y+4+Math.sin(q)*7}
  if(staff){const u=[1,5,8,9,8,6,3,1][P.k];hx=t+10;hy=y+10-u;ox=t+3;oy=y+7-u*.6}
  if(bow){hx=t+12;hy=y+4;ox=t+[8,3,-2,-3,8,6,2,-2][P.k];oy=y+4}
 }
 arm(-1,ox,oy);
 bead(t,y+7,8,9,b,job===0?k:c,d);line(t-1,y+2,t-1,y+13,job===0?j:b);line(t-6,y+4,t-3,y+11,d);
 rect(t-7,y+10,15,3,dark);rect(t-7,y+10,15,1,'7b4934');rect(t,y+10,3,2,gold);p(t+1,y+10,light);
 if(queen){oval(t-3,y,10,9,hair);line(t-7,y,t-11+sway*.5,y+8,hair,4);line(t-6,y+1,t-10+sway*.5,y+7,ivory)}
 bead(t,y-5,10,10,j,hair,metal);oval(t+1,y-3,7,6,skin);oval(t-1,y-5,4,2,'ffe0b0');
 rect(t-6,y-9,14,3,hair);line(t-6,y-8,t-5,y-3,hair,3);line(t+6,y-8,t+8,y-4,hair,2);for(let i of [-3,1,4])line(t+i,y-8,t+i-1,y-5,hair);
 for(let s of [-1,1]){
 if(r==1||r==2){poly(j,t+s*7,y-6,t+s*15,y-10,t+s*9,y-1);poly(skin,t+s*8,y-5,t+s*13,y-8,t+s*9,y-2)}
 if(r==3||r==2&&royal){rod(t+s*7,y-8,t+s*12,y-16,c,2);rod(t+s*12,y-16,t+s*11,y-20,e,1)}
 let x=t+1+s*4,shut=f===3;
 if(shut)rect(x,y-2,2,.5,dark);else{rect(x,y-4,2,3.5,dark);rect(x,y-3,2,2,r==0?'4a3b7a':r==1?'14707c':r==2?'3d6b32':'b03060');rect(x,y-4,1,1,ivory)}
 line(x-.5,y-5.5,x+2,y-5.5-(P.k>1&&P.k<6?-s*.6:0),hair,.7);oval(x,y,1.2,.5,'f0957a')}
 rect(t+1,y+1,P.k>2&&P.k<6?3:2,P.k>2&&P.k<6?1.5:.5,'9e4436');
 if(job===0){if(r==0){oval(t,y-10,9,6,b);oval(t-2,y-11,7,4,d);oval(t-3,y-13,3,1,e);rect(t-11,y-8,24,3,gold);rect(t-10,y-8,20,1,light)}
 else {gem(t,y-12,5,6,b,d,e);if(r==2)for(let s of [-1,1])bead(t+s*6,y-14,4,5,j,k,skin)}
 rect(t-4,y+4,9,9,j);rect(t-4,y+4,8,8,l);rect(t-3,y+7,6,4,k);line(t-4,y+4,t-6,y+1,l);line(t+3,y+4,t+5,y+1,l);rect(t-2,y+8,1,2,ivory);
 if(P.k>=0){const q=P.swing*Math.PI/180,cs=Math.cos(q),sn=Math.sin(q),ex=hx+cs*12,ey=hy+sn*12;rod(hx-cs*3,hy-sn*3,ex,ey,'a9693c',2);
  rod(ex-sn*6-cs*2,ey+cs*6-sn*2,ex,ey,'9aa9bd',2);rod(ex,ey,ex+sn*6-cs*2,ey-cs*6-sn*2,'9aa9bd',2);line(ex-sn*4,ey+cs*4,ex+sn*4,ey-cs*4,ivory,.7);if(P.k==4)star(ex+2,ey+2,light)}
 arm(1,hx,hy);return}
 if(royal){for(let i=-1;i<=1;i++)gem(t+i*6,y-13,3,i===0?6:4,gold,light,ivory);rect(t-8,y-11,17,3,gold);rect(t-8,y-11,17,1,light);gem(t,y-10,3,4,b,d,e);gem(t,y+6,3,4,gold,light,ivory)}
 else if(job==1||r==0){bead(t,y-10,10,6,j,metal,ivory);rect(t-10,y-8,21,3,b);rect(t-10,y-8,21,1,d);line(t,y-15,t,y-6,gold,2);for(let i of [-7,-4,5,8])p(t+i,y-7,light);const w=P.walk?Math.sin(P.a)*2:0;line(t-1,y-15,t-6,y-19+w,c,3);line(t-2,y-16,t-8,y-18+w,d)}
 else gem(t,y-9,3,5,b,d,e);
 if(bow){const pull=P.k<0?0:[2,6,11,12,0,0,0,0][P.k],bx=hx+2,by=hy;arm(1,hx,hy);
 rod(bx-3,by-12,bx+3,by-5,b,2);rod(bx+3,by-5,bx+3,by+5,b,2);rod(bx+3,by+5,bx-3,by+12,b,2);gem(bx+3,by,2,2,b,d,e);
 line(bx-3,by-12,bx-3-pull,by,light,.6);line(bx-3-pull,by,bx-3,by+12,light,.6);
 if(P.k<4){line(bx-3-pull,by,bx+8-pull*.4,by,'c99a5a');gem(bx+9-pull*.4,by,2,1,d,e,ivory)}else if(P.k==4)star(bx+7,by,ivory)}
 else if(gun){const kick=P.k<0?0:[0,0,-1,-5,-3,-1,0,0][P.k],gy=P.k<0?0:-3;arm(1,t+7+kick,y+8+gy);rod(t-6+kick,y+14+gy*2,t+15+kick,y+2+gy,'934936',4);line(t+kick,y+10+gy,t+15+kick,y+1+gy,metal,2);line(t-4+kick,y+12+gy*2,t+8+kick,y+5+gy,'d28350');
 if(!elite)rod(t+5+kick,y+gy,t+14+kick,y+12+gy,k,2);if(P.k==3){star(t+18+kick,y-1+gy,light);oval(t+18+kick,y-1+gy,2,2,ivory)}}
 else if(staff){rod(hx,hy+11,hx,hy-15,gold,2);line(hx,hy+9,hx,hy-12,light,.6);gem(hx,hy-17,4,7,b,d,e);arm(1,hx,hy);
 if(P.k>=1&&P.k<6){const n=P.k;for(let i=0;i<4+n;i++){const g=i*2.4+n;p(hx+Math.cos(g)*(4+n),hy-17+Math.sin(g)*(3+n),i%2?e:ivory)}star(hx,hy-17,ivory)}else if(f%4==1)star(hx-3,hy-21,ivory)}
 else{const q=P.swing*Math.PI/180+(P.walk?Math.sin(P.a)*.12:0),cs=Math.cos(q),sn=Math.sin(q);
 if(P.k==3||P.k==4){const from=P.k==3?-150:-60;for(let g=from;g<P.swing;g+=2){const z=g*Math.PI/180,n=(g-from)/(P.swing-from);line(t+6+Math.cos(z)*(24-3*n),y+4+Math.sin(z)*(24-3*n),t+6+Math.cos(z)*25,y+4+Math.sin(z)*25,n>.6?ivory:e,.6+n)}}
 rod(hx-cs*3,hy-sn*3,hx+cs*15,hy+sn*15,metal,3);line(hx,hy,hx+cs*15,hy+sn*15,ivory,1);line(hx-sn*4+cs*2,hy+cs*4+sn*2,hx+sn*4+cs*2,hy-cs*4+sn*2,gold,2.4);bead(hx-cs*4,hy-sn*4,1,1,b,d,e);
 arm(1,hx,hy);
 const sx=ox-1,sy=oy;bead(sx,sy,7,8,j,metal,ivory);gem(sx,sy,5,6,b,c,e);rect(sx-1,sy-3,2,7,light);rect(sx-3,sy-1,6,2,light)}
 if(r==2&&elite){
 for(let s of [-1,1]){const g=P.leg(s);rod(t+s*6,37,t+s*9+g.x*.6,44-g.y,j,2);gem(t+s*7,32,4,7,j,metal,ivory)}
 bead(t,37,12,6,j,metal,ivory);bead(t+7,37,7,6,j,k,l);rect(t+8,36,3,2,a);rect(t+12,38,4,2,a)}
}
CLIP=48;page(960,1344);for(let i=0;i<28;i++)for(let f=0;f<20;f++){X=f*48;Y=i*48;seed=i+346;if(i<24)figure(Math.floor(i/6),i%6,f);else if(i<26){
 const P=pose(f),dy=P.walk?Math.round(Math.sin(P.a*2)*2):f%4===2?1:0,m=23+P.lean*1.3,bite=P.k>1&&P.k<6?4:0,squat=P.k>=0&&P.k<3?2:0;
 for(let s of [-1,1])for(let n=0;n<3;n++){const g=P.a+(n%2?Math.PI:0)+(s>0?0:Math.PI),gx=P.walk?Math.cos(g)*4:0,up=P.walk?Math.max(0,Math.sin(g))*5:0,u=m+(8+n*2)*s;
 rod(u,29+squat,u+s*(5+n)+gx*.5,33-up+n,'813747',3);rod(u+s*(5+n)+gx*.5,33-up+n,u+s*(4+n*2)+gx,42-up,'694252',2);gem(u+s*(4+n*2)+gx,42-up,1,2,'d9a06a',light,ivory)}
 for(let s of [-1,1]){const u=m+13*s;poly('47223a',u,25+squat,u+s*(6-squat),7+dy+squat,u-s*10,20+squat);poly('6a2b45',u-s*1,23+squat,u+s*(5-squat),10+dy+squat,u-s*6,20+squat);line(u,25+squat,u+s*(6-squat),8+dy+squat,'e55b31',2)}
 bead(m,29+dy+squat,15,12,'482242','98303b','ff7643');bead(m,25+dy+squat,12,10,'4c2341','6a2a43','bd3f4a');
 for(let n=0;n<7;n++)line(m-12+n*4,19+dy+squat+Math.abs(n-3),m-11+n*4,15+dy+squat+Math.abs(n-3),n%2?'bd3f4a':'7d3148',1.4);
 for(let s of [-1,1]){poly(light,m+s*3,27+dy+squat,m+s*10,22+dy+squat,m+s*9,27+dy+squat);rect(m+s*6-(s<0?1:0),24.5+dy+squat,1.5,2.5,'9c1f2a')}
 if(bite){oval(m,35+dy,9,bite+1,'2a1020');oval(m,37+dy,5,2,'d2485a')}
 for(let n of [-6,-2,2,6]){gem(m+n,33+dy+squat-(bite?1:0),1.5,3,gold,ivory,light);if(bite)gem(m+n,39+dy,1.3,2.5,gold,ivory,light)}
 if(i==25){gem(m,14+dy,6,11,'94253f','fb622a',light);for(let s of [-1,1]){rod(m+s*11,28+dy,m+s*18,11+dy,gold,2);gem(m+s*18,10+dy,2,4,gold,light,ivory)}}
}else{figure(0,i-25,f);let y=f%4===2?1:0;oval(22,15+y,10,9,'432b47');poly('82405a',12,15+y,20,3+y,31,7+y,34,18+y);rect(15,16+y,15,5,ink);rect(18,17+y,3,2,gold);rect(25,17+y,3,2,gold)}}save('CrownFigures',48,48,.45);CLIP=0;
page(96*4,96*4);
for(let r=0;r<4;r++)for(let i=0;i<4;i++){
 X=i*96;Y=r*96;
 let [a,b,c,d,e,j,k,l]=palettes[r];seed=r*7+i;
 oval(48,74,45,17,a);oval(48,71,44,16,j);oval(48,69,43,16,k);
 if(i>=2&&r==0){
 for(let q=0;q<6;q++){let x=10+q*13;line(x,57,x+11,79,j,4);for(let g=0;g<6;g++){let u=x+g*2,v=57+g*4;if(i==2){line(u,v,u-1,v-12,'85772e',2);line(u-1,v-13,u+2,v-17,light,3);line(u,v-5,u+4,v-9,gold,2)}}}
 if(i==3)for(let x of [24,49,71]){bead(x,59+x%7,10,7,'ae5356','f39c89','ffbd9f');bead(x+6,61+x%7,5,5,'ae5356','ffaca3',ivory);p(x+7,61+x%7,dark)}
 for(let x of [8,86])rod(x,52,x,77,j,3);rod(9,73,86,80,'a65e33',3);flag(14,27,1,b,c)
 }else if(i>=2&&r==1){oval(48,69,36,11,b);oval(48,67,30,9,d);oval(48,67,22,6,c);for(let x of [22,48,74]){gem(x,41,x===48?11:7,x===48?24:15,b,d,e);star(x,34,l);if(i==3)foliage(x,23,13,3)}}
 else if(i>=2&&r==2){rod(48,72,48,32,k,15);for(let x of [23,69,48]){rod(48,62,x,38,j,5);foliage(x,x==48?26:42,21);bead(x,47,4,4,b,gold,light)}}
 else if(r==3){for(let u of [23,73,48]){let y=u==48?45:59;bead(u,y,17,i==0?23:17,a,b,c);gem(u,y,i==1?9:5,i==2?14:9,j,k,l);if(i==3)star(u,y,l)}}
 else{
 rect(18,43,60,34,j);rect(19,44,42,31,l);for(let x of [19,40,56,74])rect(x,43,4,33,j);
 for(let x of [29,67])bead(x,57,5,7,a,gold,light);
 rect(39,58,15,20,a);rect(40,59,12,19,b);p(51,69,gold);
 if(r===2)for(let x of [26,56,70,43])foliage(x,x===43?27:37,17)
 else {poly(a,7,48,32,13,67,13,89,48);poly(c,10,46,32,15,66,15,86,46);for(let n=0;n<6;n++)line(31-3*n,16+n*5,65+3*n,16+n*5,n%2?b:d,2);poly(d,8,46,32,14,53,46);gem(32,35,6,9,j,k,l)}
 if(i==1)for(let x of [61,75]){bead(x,71,7,10,j,k,l);for(let y of [65,75])rect(x-6,y,13,2,a)}
 }
}
save('CrownHomes',96,96)

page(256,80);for(let i=0;i<4;i++){
 X=i*64;Y=0;seed=500+i;
 for(let s of [-1,1]){rod(32,68,32+s*12,73,'744639',4);rod(32,67,32+s*15,34,'6e4131',4)}
 rod(32,70,32,21,'5d3c32',7);line(30,68,30,35,'b17942',2);
 if(i===2){for(let j=0;j<4;j++){let y=57-j*11,v=27-j*4;poly('1c3937',32-v,y,32,y-26,32+v,y,32,y+5);poly('3c7151',32-v,y-3,32,y-27,32+v-3,y-3,32,y+2);poly('70a253',32-v,y-3,32,y-26,29,y-5)}}
 else for(let [x,y,m] of [[19,44,13],[43,41,15],[32,29,17],[15,33,11],[46,23,10],[29,15,12]])foliage(x,y,m,i);
 for(let q=0;q<7;q++){let x=10+rnd(42);line(x,73,x-2,69-rnd(4),'839d47',2);p(x,67,light)}
}save('CrownGrove',64,80)
page(32*12,32);Y=0;
for(let i=0;i<12;i++){X=32*i;
 if(!i)for(let [x,y] of [[19,21],[10,20],[14,13]]){rod(x-3,y,x+6,y-8,'93462a',9);bead(x-3,y,5,5,'9e5432','f6b55d',light);rect(x-4,y-1,2,2,'7d3526')}
 if(i===1||i===3)for(let [x,y] of [[4,22],[13,26],[10,16]]){poly(ink,x-2,y+1,x+1,y-9,x+10,y-12,x+16,y-4,x+12,y+1);poly(i===1?'847384':'45627c',x,y,x+2,y-8,x+10,y-10,x+14,y-4,x+11,y);poly(i===1?'c9bab3':'95d4e3',x,y,x+2,y-8,x+10,y-10,x+8,y-4);line(x+2,y-8,x+9,y-10,ivory)}
 if(i===2){bead(13,18,10,11,'a12d35','f35239',light);rod(13,11,17,4,'944232',2);oval(20,7,5,3,'94bd4d');rect(7,13,3,3,ivory)}
 if(i===4||i===6){bead(16,16,13,13,'af5c23',gold,light);bead(16,16,10,10,gold,i==4?'ffce4f':ivory,ivory);if(i==4)gem(16,16,4,6,'a66025',gold,light);else{line(16,16,16,8,ink,2);line(16,16,22,19,ink,2)}}
 if(i==5){for(let x of [8,23,15]){bead(x,22,7,6,'3c5071','6996a6',ivory);bead(x,x==15?10:12,6,6,'925138','fdc886',ivory)}}
 if(i==7){poly(gold,3,4,28,4,23,15,16,20,9,15);rect(14,18,4,8,gold);rect(8,25,16,3,light);gem(16,11,4,5,'0e776d','6fe8d2',light);line(4,5,27,5,light,2)}
 if(i>=8){let [a,b,c,d,e,j,k,l]=palettes[i-8];bead(16,16,14,14,j,a,gold);gem(16,16,10,12,b,c,d);if(i==8)poly(light,8,12,14,15,16,8,20,15,24,12,21,21,11,21);if(i==9)star(16,16,e);if(i==10){line(16,24,16,9,light,2);for(let s of [-1,1])line(16,18,16+6*s,12,e,3)}if(i==11)gem(16,16,4,8,j,k,l)}
}save('CrownIcons',32,32)
S=1;page(256,128);for(let r=0;r<4;r++)for(let i=0;i<8;i++){X=i*32;Y=r*32;rect(0,0,32,32,palettes[r][i])}save('CrownSwatches')

S=2;page(512,128)
for(let f=0;f<4;f++){
 X=f*128;Y=0;let dy=[0,4,7,3][f];oval(64,108,53,14,ink);
 for(let s of [-1,1]){
 let a=64+s*57,b=64+s*39;
 poly('472138',64,77,b,25+dy,a,12+dy,a-s*2,86,b,74,64+s*19,91);
 poly('b33832',64,77,b,28+dy,a,16+dy,b+s*15,78,b,68,64+s*19,88);
 for(let x of [19,38,54])rod(b,25+dy,64+s*x,81-(x%3)*4,'6f2639',3);
 rod(64+s*12,78,b,25+dy,'df6631',5);rod(b,25+dy,a,13+dy,gold,3);
 bead(64+s*23,95,14,15,'6d253b','bc3931',gold);
 for(let i=0;i<3;i++)gem(64+s*(13+8*i),106,4,7,gold,light,ivory)}
 bead(64,80,24,31,'7b2942','ce402a',gold);for(let i=0;i<4;i++)bead(64,99-i*7,13,6,'ac3927',gold,light)
 for(let s of [-1,1]){rod(64+s*14,54,64+s*26,14+dy,gold,7);line(64+s*14,52,64+s*26,14+dy,light,2)}
 bead(64,55+dy,23,21,'87243b','e34b2a',gold);
 for(let s of [-1,1]){rod(64+s*7,56+dy,64+s*17,50+dy,light,4);rect(63+s*11,51+dy,2,5,dark)}
 bead(64,69+dy,16,11,'792036','c13625',gold);for(let s of [-1,1]){oval(64+s*6,66+dy,2,3,ink);gem(64+s*10,76+dy,2,5,gold,light,ivory)}
 gem(64,40+dy,5,10,'a52b28',gold,light);for(let i=0;i<7;i++)star(16+i*16,97-(i*13+f*5)%35,gold)
}save('CrownEmber',128,128)
S=1;page(48,48);X=0;Y=0;
// R30 Elden Ring x Octopath Antique Gold & Obsidian Slate 9-slice UI frame (48x48)
for(let i=0;i<7;i++)rect(i,i,48-2*i,48-2*i,['0a0b12','6e5226','d9b364','463520','181c29','24293b','10121c'][i])
// Engraved inner antique gold hairline & corner filigree rivets
for(let i=9;i<39;i++){p(i,6,'a5813c');p(i,41,'7c5f2c');p(6,i,'a5813c');p(41,i,'7c5f2c')}
for(let x of [8,39])for(let y of [8,39]){
 let u=x<10?1:-1,v=y<10?1:-1;
 line(x,y,x+u*10,y,'d9b364');line(x,y,x,y+v*10,'d9b364');
 line(x+u*2,y+v*2,x+u*8,y+v*2,'7c5f2c');line(x+u*2,y+v*2,x+u*2,y+v*8,'7c5f2c');
 gem(x,y,4,4,'5c3d18','d9b364','ffeb9e');gem(x,y,2,2,'a86b1c','f5d684','fff8db')
}save('CrownFrame')
// Realm commands, patron portraits and civil districts. All coordinates in source pixels.
S=2;page(48*8,48*2);
for(let i=0;i<16;i++){
 X=i%8*48; Y=Math.floor(i/8)*48;
 // Subtle engraved obsidian-bronze crest backdrop for high contrast on dark UI buttons
 bead(24,24,21,21,'151722','212536','383e54');
 const steel='9cb3c9',blue='2a5d7c',mint='78f0dc',red='c43c35',oak='8f5232',brass='cfa44f';
 if(i===0){rect(7,25,24,15,oak);rect(9,25,19,13,'dcc79c');rect(16,30,6,9,dark);
 poly(dark,2,27,18,10,35,27);poly(red,6,24,18,12,31,24);rod(23,40,38,16,brass,4);rod(30,11,42,19,steel,6);line(29,8,41,15,ivory,2)}
 if(i===1){for(let j=0;j<3;j++){let x=13+j*11;bead(x,34,7,7,oak,brass,light)}
 rod(5,16,39,16,light,2);poly(brass,41,16,31,9,31,23);rod(10,23,10,11,light,1);bead(21,26,9,9,oak,brass,light);gem(21,26,4,5,red,light,ivory)}
 if(i===2){for(let s of [-1,1]){poly(blue,24,19,24+s*19,13,24+s*19,36,24,42);poly('e6d7b8',24,19,24+s*16,11,24+s*16,32,24,39);for(let j=0;j<3;j++)line(24+s*4,25+j*4,24+s*14,22+j*4,oak)}
 gem(24,13,6,9,blue,mint,ivory);star(34,10,light)}
 if(i===3){for(let s of [-1,1]){rod(24+s*13,38,24+s*13,7,brass,2);bead(24+s*13,7,3,3,oak,brass,light);poly(s<0?red:blue,24+s*14,10,24+s*2,10,24+s*2,28,24+s*8,34,24+s*14,28);gem(24+s*8,19,4,6,brass,light,ivory)}}
 if(i===4){for(let s of [-1,1]){bead(24+s*10,17,8,8,oak,brass,light);oval(24+s*10,17,4,4,ink)}rect(21,25,6,14,brass);rect(13,37,22,4,light);poly(brass,11,9,37,9,33,24,24,32,14,24);line(11,9,37,9,light,2);gem(24,19,5,9,red,'ff8248',ivory)}
 if(i===5){
 // Golden Site of Grace shrine / blessing altar icon
 rect(11,36,26,4,'7d746a');rect(15,32,18,4,'b3a796');
 for(let s of [-1,1])rod(24+s*12,34,24+s*9,16,'8b8175',3);
 gem(24,18,8,14,oak,brass,light);gem(24,18,4,9,gold,light,ivory);star(24,10,ivory);star(14,14,light);star(34,14,light)}
 if(i===6){rod(8,40,37,9,steel,4);line(9,37,37,7,ivory,2);rod(7,28,19,39,brass,3);poly(brass,19,16,41,16,40,31,30,41,20,31);poly(red,22,19,38,19,37,29,30,37,23,29);gem(30,27,4,7,oak,light,ivory)}
 if(i===7){bead(24,24,18,18,oak,brass,light);bead(24,24,14,14,blue,'2d686a',mint);poly(ivory,13,34,21,20,35,11,27,27);poly(red,21,20,35,11,27,27);star(24,24,light)}
 if(i>=8&&i<14){const col=['b84f2c','585aa6','3d8049','32748a','66728e','9e2c4b'][i-8];
 bead(23,35,14,9,ink,col,light);bead(22,21,12,12,oak,'f2c185',ivory);
 for(let x of [17,26]){rect(x,20,3,5,dark);p(x,20,ivory)}
 oval(21,14,14,9,col);rect(6,14,31,4,gold);gem(21,12,5,7,blue,light,ivory);
 if(i==8)rod(32,27,44,31,steel,5);
 if(i==9){for(let x of [18,27])bead(x,23,5,5,blue,mint,ivory);star(37,28,mint)}
 if(i==10){oval(37,27,6,4,'8bc347');oval(32,33,5,4,'549844');line(30,41,40,23,light)}
 if(i==11){poly(ivory,26,35,35,24,45,35);rect(30,35,12,8,oak);rect(34,36,4,7,dark)}
 if(i==12)gem(36,33,9,11,blue,steel,ivory);
 if(i==13){rod(33,42,42,19,ivory,3);rod(29,31,42,36,gold,3);line(22,8,30,3,red,4)}
 }
 if(i==14){for(let x of [10,23,36])gem(x,29,6,13,red,gold,light);poly(ivory,24,1,39,16,28,14,28,26,20,26,20,14,9,16)}
 if(i==15){bead(24,24,18,18,blue,steel,light);gem(24,23,8,15,blue,mint,ivory)}
}
save('CrownCommands',48,48);
page(384,96);Y=0;
for(let i=0;i<4;i++){
 X=96*i;oval(48,74,44,16,ink);oval(48,71,42,15,'876247');oval(47,68,39,14,'be9263');
 if(i===0){for(let x of [16,77])rod(x,71,x,29,'81422c',4);
 rect(15,60,65,15,'8f5035');rect(14,59,67,4,light);
 for(let j=0;j<8;j++){let x=9+j*10,c=j%2?'ec5340':ivory;
 poly(c,17+j*8,18,25+j*8,18,x+10,44,x,44);oval(x+5,44,5,6,c);
 bead(x+5,57,4,5,'722d3a',j%2?gold:'6aa13d',light)}
 flag(44,2,2,'a6383b','de563d')}
 if(i===1){bead(48,63,37,19,'6a5564','c2aa99',ivory);
 oval(48,57,31,12,'226379');oval(47,55,26,9,'72ced0');
 for(let x of [28,47,64]){for(let y=0;y<28;y++)rect(x+3*Math.sin(y*.27),20+y,3,1,'eaf6e6');line(x-5,57,x+5,57,ivory)}}
 if(i===2){for(let x of [24,48,72]){bead(x,50,16,29,'254354','5caaa4','cef7e0');line(x,21,x,76,ivory,2);line(x-13,46,x+13,46,light,2);
 for(let j=0;j<5;j++)bead(x-10+5*j,70-j%2*4,5,6,'37652d','96be38',light)}
 gem(48,23,6,11,'ad5629',gold,light)}
 if(i===3){rect(16,40,63,36,'956253');rect(18,40,42,34,ivory);
 for(let x of [26,41,56,70])bead(x,59,4,10,'643c47',gold,light);
 poly('252948',5,45,27,15,65,15,90,45);poly('4b568c',9,42,28,16,62,16,85,42);
 for(let y=0;y<4;y++)line(28-y*5,17+7*y,63+5*y,17+7*y,'8e90ba',2);
 gem(49,26,9,16,'36608a','53ebce',ivory);star(56,12,light)}
}
save('CrownDistricts',96,96);



// Nine heraldic palettes, stable portrait/field rows and 20 animation frames each.
CLIP=48;page(960,432);
const champions=[
 [0,4,'8a2525 d9441e ff8938 ffde66'],[1,2,'293369 5457ae aeb3ff e4ebff'],
 [1,5,'293779 556fc6 79cbff e6fcff'],[2,3,'61392a 9b592a ca8736 ffd372'],
 [3,4,'261b40 552572 9e4eca fa7dff'],[0,5,'a35733 e68932 ffda74 fff9d7'],
 [0,3,'332d63 5160bf 989aff fff693'],[1,4,'005371 038eb2 39e3dc c1fff6'],
 [3,3,'631431 b12b41 fe5332 ffb744']
];
for(let i=0;i<9;i++){
 const [race,job,pal]=champions[i],colors=pal.split(' '),old=palettes[race];
 palettes[race]=[old[0],...colors,...old.slice(5)];
 for(let f=0;f<20;f++){
  X=f*48;Y=i*48;seed=i*99+101;
  if(i==8)for(let s of [-1,1]){
   let tip=5+Math.round(Math.sin(f*1.57)*3);
   poly(dark,22,19,22+s*20,tip,22+s*21,29,22+s*15,26,22+s*9,33);
   poly(colors[1],22,21,22+s*19,tip+3,22+s*19,25,22+s*14,23,22+s*9,30);
   line(22+s*19,tip+4,22+s*13,21,colors[2],2)
  }
  figure(race,job,f);
  const y=5+pose(f).bob;
  gem(22,y,3,3,colors[1],colors[2],colors[3]);
  if(i==7){const u=22+pose(f).lean;rect(u-1,27+pose(f).bob,2,7,ivory);rect(u-3,29+pose(f).bob,6,2,ivory)}
  if(i==6){rod(36,10,36,36,ivory,2);gem(36,9,3,6,colors[1],colors[2],ivory)}
  if(i==4){const u=pose(f).lean;rod(9+u,34,3+u,27,colors[3],2);gem(3+u,26,1,3,colors[2],colors[3],ivory)}
  if(f>=12)star(38,16+(f-12)*2,colors[3]);
 }
 palettes[race]=old;
}
save('CrownHeroes',48,48,.45);CLIP=0;


// Mountain ranges: ridge-lit massifs with snowline, scree, pines. Drawn at output resolution.
S=1;page(144*4,152);
function hill(seed0,base,peaks){
 const N=(x,y)=>{const i=Math.floor(x),j=Math.floor(y),u=x-i,v=y-j,s=t=>t*t*(3-2*t),z=(a,b)=>noise(a+seed0*31,b+seed0*17);
  return (z(i,j)*(1-s(u))+z(i+1,j)*s(u))*(1-s(v))+(z(i,j+1)*(1-s(u))+z(i+1,j+1)*s(u))*s(v)};
 const lit=['5f5672','7f7488','a3949c','c8b7ad','ecdcc4'],shade=['2f2c4a','3d3b5e','4f4f76','656890','7f86aa'],snowL=['c9d9f2','e6f1ff','fffdf6'],snowS=['7f93c8','9cb1de','bccdee'];
 for(const [px,py,wl,wr,snow] of peaks)for(let y=py;y<base;y++){
  const d=y-py,H=base-py,g=d/H,rag=(N(y*.13,px)-.5)*8*Math.min(1,g*3),L=px-wl*Math.pow(g,.86)+rag,R=px+wr*Math.pow(g,.9)+(N(y*.19,px+40)-.5)*9*Math.min(1,g*3);
  const bend=(y-py)/13,b0=Math.floor(bend),z=k=>(noise(k+px,seed0)-.5)*11,ridge=px+(z(b0)+(z(b0+1)-z(b0))*(bend-b0))*Math.min(1,g*2.2)+d*.12;
  for(let x=Math.round(L);x<=R;x++){
   const left=x<ridge,edge=left?(ridge-x)/Math.max(1,ridge-L):(x-ridge)/Math.max(1,R-ridge);
   // secondary spurs fall away from the main ridge
   const wide=Math.abs(x-ridge),spur=wide/(3+d*.17)+N(x*.05,y*.025)*1.3+N(x*.3,y*.2)*.35,fold=spur-Math.floor(spur);
   let v=(left?3.1:2.5)+(fold<.5?.75:-.75)+(N(x*.4,y*.16)-.5)*1.5-edge*(left?.5:.8)-g*.55;
   if((y+Math.floor(N(x*.13,y*.03)*9))%13==0&&noise(x>>2,y)>.35)v-=.9;
   if(noise(x,y)>.94)v-=1;
   const line=snow*H*(.75+.5*N(x*.16,px))+(fold<.42?7:-7);
   const set=d<line?(left?snowL:snowS):(left?lit:shade);
   if(d<line)v=v*.55;
   q(x,y,set[Math.max(0,Math.min(set.length-1,Math.floor(v)))]);
   if(x==Math.round(L)||x>=R-1)q(x,y,left?'4a415e':'25223c');
   if(d>=line&&d<line+1.5)q(x,y,left?'8a7f9a':'39385a')}
  if(d>2)q(Math.round(ridge),y,d<snow*H*.8?'ffffff':'f3e3c8')}
}
function pine(x,y,n){for(let k=0;k<n;k++){const m=Math.round((k%5+1)*(.5+k/n)*1.1);for(let i=-m;i<=m;i++)q(x+i,y-n+k,i<-m*.2?'6fae62':i<m*.3?'3c7a55':'1f4a48')}for(let k=0;k<3;k++){q(x,y+k,'5d3c32');q(x+1,y+k,'3e2a2e')}}
function apron(x0,x1,base,seed0){for(let x=x0;x<=x1;x++){const top=base-4-Math.round(6*Math.sin((x-x0)/(x1-x0)*Math.PI)*(.5+noise(x>>2,seed0)));for(let y=top;y<base+3-Math.abs(x-72)/14;y++)q(x,y,y<top+2?'a9cf62':noise(x,y)>.8?'8bbb55':y>base-1?'3b6b43':'579049')}
 for(let k=0;k<26;k++){const x=x0+Math.floor(noise(k,seed0)*(x1-x0)),y=base-3+Math.floor(noise(k,seed0+5)*4);q(x,y,'d9cdbd');q(x+1,y,'a3949c');q(x,y+1,'5f5672');q(x+1,y+1,'4f4f76')}}
const ranges=[
 [[104,48,34,32,.30],[40,60,30,34,.22],[70,8,44,46,.42]],
 [[36,38,28,36,.34],[98,22,42,38,.40],[66,64,34,34,.10]],
 [[112,58,28,24,.18],[60,4,40,50,.46],[30,72,24,30,.05],[88,66,30,34,.08]],
 [[76,30,46,48,.36],[42,46,32,30,.26],[108,54,30,28,.20]]];
for(let i=0;i<4;i++){X=0;Y=0;const old=q;const dx=i*144;q=(x,y,c)=>{if(x>=0&&x<144)old(x+dx,y,c)};
 hill(i+3,138,ranges[i]);apron(12,132,140,i+60);
 for(let k=0;k<7;k++){const x=18+Math.floor(noise(k,i+200)*108);pine(x,134+Math.floor(noise(k,i+210)*6),11+Math.floor(noise(k,i+220)*9))}
 q=old}
save('CrownPeaks');

// Dream magic: 0-2 arrows/bolts, 3 orb, 4-7 petals, 8 rune ring, 9 light column, 10 mote, 11 dust puff.
page(64*12,64);
function glow(cx,cy,rx,ry,c,power=2,peak=1){for(let y=0;y<64;y++)for(let x=0;x<64;x++){const d=Math.hypot((x+.5-cx)/rx,(y+.5-cy)/ry);if(d<1)mix(x,y,c,Math.pow(1-d,power)*peak)}}
function mix(x,y,c,a){x+=X;if(x<X||x>=X+64||y<0||y>63||a<=.004)return;const o=(4*w+1)*y+1+x*4,n=parseInt(c,16),s=[n>>16,n>>8&255,n&255],b=buf[o+3]/255,z=a+b*(1-a);
 for(let i=0;i<3;i++)buf[o+i]=Math.round((s[i]*a+buf[o+i]*b*(1-a))/z);buf[o+3]=Math.round(z*255)}
function seg(x0,y0,x1,y1,c,n){for(let y=0;y<64;y++)for(let x=0;x<64;x++){const L=(x1-x0)**2+(y1-y0)**2,t=Math.max(0,Math.min(1,((x+.5-x0)*(x1-x0)+(y+.5-y0)*(y1-y0))/L));if(Math.hypot(x+.5-x0-t*(x1-x0),y+.5-y0-t*(y1-y0))<=n/2)mix(x,y,c,1)}}
for(let i=0;i<12;i++){X=i*64;Y=0;
 if(i===0){seg(8,32,50,32,'3a2632',5);seg(9,31.5,50,31.5,'d9a566',2.4);for(let k=0;k<4;k++){seg(8+k*3,32,4+k*3,26,'fff4e0',2);seg(8+k*3,32,4+k*3,38,'d86a5c',2)}seg(48,32,60,32,'eef6ff',3);seg(50,28,60,32,'aebbd6',2.4);seg(50,36,60,32,'6f7ba0',2.4)}
 if(i===1){glow(38,32,24,13,'7fffe6',1.6,.75);seg(8,32,56,32,'58d7d2',4);seg(12,32,58,32,'f4ffff',2);seg(46,26,60,32,'d5fff8',2.4);seg(46,38,60,32,'8af0e4',2.4);for(let k=0;k<5;k++)glow(6+k*7,32+Math.sin(k*2)*6,3,3,'e9ddff',1,.9)}
 if(i===2){glow(40,32,20,14,'b6ff72',1.6,.7);seg(16,32,52,32,'5d3c5c',6);seg(18,31,54,31,'c6f06a',3);seg(44,26,58,32,'f3ffc0',3)}
 if(i===3){glow(32,32,31,31,'b79bff',2.2,.8);glow(32,32,19,19,'8fe8ff',1.5,.9);glow(30,29,10,10,'ffffff',.8,1);for(let k=0;k<7;k++)glow(32+Math.cos(k*.9)*22,32+Math.sin(k*.9)*22,2.6,2.6,'fff0c8',1,1)}
 if(i>=4&&i<8){const a=(i-4)*.8,cs=Math.cos(a),sn=Math.sin(a),n=[1,.62,.35,.75][i-4];for(let y=0;y<64;y++)for(let x=0;x<64;x++){const u=((x-32)*cs+(y-32)*sn)/24,v=(-(x-32)*sn+(y-32)*cs)/(13*n);if(u*u+v*v*(1.4+u)<1&&!(u>.75&&Math.abs(v)<.35))mix(x,y,v<-.25?'fff3fb':v<.25?'ffc4e4':'c998f0',1)}}
 if(i===8)for(let y=0;y<64;y++)for(let x=0;x<64;x++){const u=(x+.5-32)/30,v=(y+.5-32)/15,d=Math.hypot(u,v),g=Math.atan2(v,u),k=Math.abs(d-.9),m=Math.abs(d-.62);let a=Math.max(0,1-k*16)+Math.max(0,.9-m*18);if(d>.66&&d<.86&&Math.sin(g*12)>.72)a=.85;if(d<.6)a=Math.max(a,Math.max(0,1-Math.abs(Math.abs(u*.87+v*.5)-.3)*26)*.6,Math.max(0,1-Math.abs(Math.abs(-u*.87+v*.5)-.3)*26)*.6,Math.max(0,1-Math.abs(Math.abs(v)-.3)*26)*.6);if(d<1)a+=(1-d)*.16;mix(x,y,'ffffff',Math.min(1,a))}
 if(i===9)for(let y=0;y<64;y++)for(let x=0;x<64;x++){const u=Math.abs(x+.5-32)/30,g=Math.pow(Math.max(0,1-u),2.2),v=y/63;mix(x,y,'ffffff',g*Math.pow(v,.8)*(.72+.28*Math.sin(x*.9)))}
 if(i===10){glow(32,32,30,30,'ffffff',2.6,.7);glow(32,32,8,8,'ffffff',.7,1)}
 if(i===11)for(const [x,y,n] of [[22,40,13],[38,42,15],[31,32,12],[48,46,9],[13,46,8]]){glow(x,y,n,n*.8,'fff2dc',.6,.62);glow(x-3,y-3,n*.5,n*.4,'ffffff',.8,.6)}
}
save('CrownMystic');
