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
function page(a,b){w=a;h=b;buf=Buffer.alloc((4*w+1)*h)}
function word(v){let b=Buffer.alloc(4);b.writeUInt32BE(v);return b}
function chunk(k,data){let b=Buffer.concat([Buffer.from(k),data]);return Buffer.concat([word(data.length),b,word(crc32(b))])}
function save(name){writeFileSync(out+name+'.png',Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',Buffer.concat([word(w),word(h),Buffer.from([8,6,0,0,0])])),chunk('IDAT',deflateSync(buf)),chunk('IEND',Buffer.alloc(0))]))}
function rnd(n){seed=(Math.imul(seed,1664525)+1013904223)>>>0;return Math.floor(seed/4294967296*n)}
function p(x,y,c){x=Math.round(x+X);y=Math.round(y+Y);if(x<0||x>=w||y<0||y>=h)return;buf.writeUInt32BE(parseInt(c+'ff',16),(4*w+1)*y+1+x*4)}
function rect(x,y,a,b,c){for(let j=0;j<b;j++)for(let i=0;i<a;i++)p(x+i,y+j,c)}
function line(x,y,u,v,c,n=1){let len=Math.max(1,Math.abs(u-x),Math.abs(v-y));for(let i=0;i<=len;i++)rect(x+(u-x)*i/len-(n>>1),y+(v-y)*i/len-(n>>1),n,n,c)}
function poly(c,...a){let ys=a.filter((_,i)=>i%2);for(let y=Math.min(...ys);y<=Math.max(...ys);y++){
 let xs=[];for(let i=0,j=a.length-2;i<a.length;j=i,i+=2)if((a[i+1]>y)!=(a[j+1]>y))xs.push(a[i]+(y-a[i+1])*(a[j]-a[i])/(a[j+1]-a[i+1]));
 xs.sort((a,b)=>a-b);for(let i=0;i<xs.length;i+=2)line(Math.ceil(xs[i]),y,Math.floor(xs[i+1]),y,c)}}
function oval(x,y,a,b,c){for(let i=-b;i<=b;i++){let k=Math.round(a*Math.sqrt(1-i*i/(b*b)));rect(x-k,y+i,k*2+1,1,c)}}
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
page(768,768);for(let r=0;r<4;r++)for(let f=0;f<4;f++){X=f*192;Y=r*192;keep(r,f)}save('CrownSeats')

function figure(r,job,f){
 const [a,b,c,d,e,j,k,l]=palettes[r],step=f>=4&&f<12?[0,2,3,2,0,-2,-3,-2][f-4]:0,
 hit=f>=12?[0,-2,-3,2,5,4,2,0][f-12]:0,
 bob=step?Math.abs(step)>>1:f<4?(f==2?1:0):hit<0?1:0,
 t=22+Math.round(hit*.2),y=22+bob,queen=job==5,royal=job>=4, elite=job==3,
 metal=r==0?'9aabc2':l,skin=r==3?'c3a5d3':'ffca91',hair=queen?['9d3433','ebefdf','bf5226','3387a4'][r]:[j,'f1d784',b,c][r];
 if((r===3&&!royal)||job==6&&r!==0){
 let z=elite||job===6?3:0;
 for(let s of [-1,1])for(let i=0;i<3;i++){
 let n=16-i*4,u=36+i*3,leg=24+s*n;
 rod(23,30,leg,25+i*3,c,3);rod(leg,25+i*3,leg+s*4+step,u,j,2);p(leg+s*4+step,u,e)}
 bead(t-2,y+5,10+z,10+z,a,c,d);
 for(let s of [-1,1]){let x=t+s*10;
 poly(b,x,y+5,x+s*7,y-11-z,x+s*6,y+7,x,y+11);line(x,y+6,x+s*7,y-11-z,d,2);
 if(job===1||elite||job===6){rod(x,y+6,x+s*6,y+13,c,4);rod(x+s*6,y+13,x+s*8,y-hit,l,2)}
 if(job===2||job===6)gem(x,y-5-hit,4,10,j,k,l)}
 gem(t,y+1,6,10,a,c,d);bead(t,y+9,7,5,a,b,d);for(let i of [-4,0,4])rect(t+i,y+7,2,3,l);
 if(job===0)bead(t-5,y-5,7,5,j,k,l);if(elite)gem(t,y-7,5,10,j,k,l);
 return}
 if(r==2&&job===1){
 for(let s of [-1,1]){rod(t+s*4,35,t+s*6+step*s,43,j,5);rod(t+s*4,y,t+s*14,y+6-hit,k,6);bead(t+s*13,y+9-hit,6,6,j,k,l);foliage(t+s*10,y,6)}
 bead(t,y+3,9,14,j,k,l);foliage(t,y-9,10);rect(t-6,y,13,5,a);rect(t-4,y+1,2,3,e);rect(t+3,y+1,2,3,e);gem(t,y+10,3,4,b,d,e);return}
 if(royal||job===1||elite)poly(a,t-7,y-1,t+6,y-1,t+9,40,t-14-step,41,t-11,y+7);
 if(royal||job===1||elite)poly(b,t-7,y,t+5,y,t+8,38,t-12-step,39);
 for(let s of [-1,1]){let x=t+s*(4+step),z=43-(s*step>1?3:0);rod(t+s*3,34,x,z-1,j,4);rect(x-2,z-3,7,4,ink);rect(x-1,z-3,4,1,k)}
 if(queen||r==1)poly(c,t-6,25,t+6,25,t+9,40,t-9,40);
 bead(t,y+7,8,9,b,job===0?k:c,d);rect(t-6,y+10,14,3,dark);rect(t,y+10,3,2,gold);
 for(let s of [-1,1]){let x=t+s*8;rod(x-s*2,y+3,x+step*s,y+9-hit,k,4);bead(x+step*s,y+10-hit,3,3,j,skin,l);if(job)bead(x,y+3,5,4,j,metal,ivory)}
 if(queen){oval(t-3,y,10,9,hair);line(t-7,y,t-11,y+6,hair,4)}
 bead(t,y-5,10,10,j,hair,metal);oval(t+1,y-3,7,6,skin);
 rect(t-6,y-9,14,3,hair);line(t-6,y-8,t-5,y-4,hair,3);line(t+6,y-8,t+8,y-4,hair,2);
 for(let s of [-1,1]){
 if(r==1||r==2){poly(j,t+s*7,y-6,t+s*15,y-10,t+s*9,y-1);line(t+s*8,y-5,t+s*13,y-8,skin)}
 if(r==3||r==2&&royal){rod(t+s*7,y-8,t+s*12,y-16,c,2);rod(t+s*12,y-16,t+s*11,y-20,e,1)}
 let x=t+1+s*4;rect(x,y-3,2,f===3?1:3,dark);p(x,y-3,f===3?dark:ivory);rect(x-1,y,3,1,'ed906d')}
 rect(t+1,y+1,2,1,'9e4436');
 if(job===0){if(r==0){oval(t,y-10,9,6,b);oval(t-2,y-11,7,4,d);rect(t-11,y-8,24,3,gold);rect(t-10,y-8,20,1,light)}
 else {gem(t,y-12,5,6,b,d,e);if(r==2)for(let s of [-1,1])bead(t+s*6,y-14,4,5,j,k,skin)}
 rect(t-4,y+4,8,8,l);rect(t-3,y+7,6,4,k);return}
 if(royal){for(let i=-1;i<=1;i++)gem(t+i*6,y-13,3,i===0?6:4,gold,light,ivory);rect(t-8,y-11,17,3,gold);gem(t,y-10,3,4,b,d,e);gem(t,y+6,3,4,gold,light,ivory)}
 else if(job==1||r==0){bead(t,y-10,10,6,j,metal,ivory);rect(t-10,y-8,21,3,b);line(t,y-15,t,y-6,gold,2);line(t-1,y-15,t-6,y-19,c,3)}
 else gem(t,y-9,3,5,b,d,e);
 let u=t+9+Math.max(-2,Math.min(2,hit)),v=y+10-hit;
 if(job===2&&r!=0){rod(u,v-10,u+4,v,b,2);rod(u+4,v,u,v+10,b,2);line(u,v-10,u,v+10,light);rod(u-7,v,u+6,v,k,1);gem(u+6,v,2,2,b,d,e)}
 else if(r===0&&(job===2||elite)){rod(t-6,y+14,t+15,y+2-hit,'934936',4);line(t,y+10,t+15,y+1-hit,metal,2);if(!elite)rod(t+5,y,t+14,y+12,k,2);else if(hit>=4)star(t+16,y-hit,light)}
 else if(queen||elite||r==1&&royal){rod(u,v+9,u,v-13,gold,2);gem(u,v-15,4,7,b,d,e);if(f%3===1)star(u-3,v-19,ivory)}
 else {rod(u,v+4,u-4+hit,v-17,metal,3);line(u-1,v,u-5+hit,v-17,ivory);rod(u-5,v-2,u+3,v-3,gold,2);
 bead(t-8,y+10,7,8,j,metal,ivory);gem(t-8,y+10,5,6,b,c,e);rect(t-9,y+7,2,7,light);rect(t-11,y+9,6,2,light)}
 if(r==2&&elite){
 for(let s of [-1,1]){rod(t+s*6,37,t+s*9+step*s,44,j,2);gem(t+s*7,32,4,7,j,metal,ivory)}
 bead(t,37,12,6,j,metal,ivory);bead(t+7,37,7,6,j,k,l);rect(t+8,36,3,2,a);rect(t+12,38,4,2,a)}
}
page(960,1344);for(let i=0;i<28;i++)for(let f=0;f<20;f++){X=f*48;Y=i*48;seed=i+346;if(i<24)figure(Math.floor(i/6),i%6,f);else if(i<26){
 let dy=f%4===0?1:0;
 for(let s of [-1,1]){let u=23+13*s;rod(u,28,u+s*(3+(f%3)),41,'694252',3);rod(u,27,u+s*(7-f%3),32,'813747',3);
 poly('47223a',u,25,u+s*6,7+dy,u-s*10,20);line(u,25,u+s*6,8+dy,'e55b31',2)}
 bead(23,29+dy,15,12,'482242','98303b','ff7643');bead(23,25+dy,12,10,'4c2341','55283e','bd3f4a');
 for(let s of [-1,1]){line(23+s*4,27+dy,23+s*9,24+dy,light,2);gem(23+s*4,34,2,4,gold,ivory,light)}
 if(i==25){gem(23,14-dy,6,11,'94253f','fb622a',light);for(let s of [-1,1])rod(23+s*11,28,23+s*18,11+dy,gold,2)}
}else{figure(0,i-25,f);let y=f%4===2?1:0;oval(22,15+y,10,9,'432b47');poly('82405a',12,15+y,20,3+y,31,7+y,34,18+y);rect(15,16+y,15,5,ink);rect(18,17+y,3,2,gold);rect(25,17+y,3,2,gold)}}save('CrownFigures')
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
save('CrownHomes')

page(256,80);for(let i=0;i<4;i++){
 X=i*64;Y=0;seed=500+i;
 for(let s of [-1,1]){rod(32,68,32+s*12,73,'744639',4);rod(32,67,32+s*15,34,'6e4131',4)}
 rod(32,70,32,21,'5d3c32',7);line(30,68,30,35,'b17942',2);
 if(i===2){for(let j=0;j<4;j++){let y=57-j*11,v=27-j*4;poly('1c3937',32-v,y,32,y-26,32+v,y,32,y+5);poly('3c7151',32-v,y-3,32,y-27,32+v-3,y-3,32,y+2);poly('70a253',32-v,y-3,32,y-26,29,y-5)}}
 else for(let [x,y,m] of [[19,44,13],[43,41,15],[32,29,17],[15,33,11],[46,23,10],[29,15,12]])foliage(x,y,m,i);
 for(let q=0;q<7;q++){let x=10+rnd(42);line(x,73,x-2,69-rnd(4),'839d47',2);p(x,67,light)}
}save('CrownGrove')
page(32*12,32);Y=0;
for(let i=0;i<12;i++){X=32*i;
 if(!i)for(let [x,y] of [[19,21],[10,20],[14,13]]){rod(x-3,y,x+6,y-8,'93462a',9);bead(x-3,y,5,5,'9e5432','f6b55d',light);rect(x-4,y-1,2,2,'7d3526')}
 if(i===1||i===3)for(let [x,y] of [[4,22],[13,26],[10,16]]){poly(ink,x-2,y+1,x+1,y-9,x+10,y-12,x+16,y-4,x+12,y+1);poly(i===1?'847384':'45627c',x,y,x+2,y-8,x+10,y-10,x+14,y-4,x+11,y);poly(i===1?'c9bab3':'95d4e3',x,y,x+2,y-8,x+10,y-10,x+8,y-4);line(x+2,y-8,x+9,y-10,ivory)}
 if(i===2){bead(13,18,10,11,'a12d35','f35239',light);rod(13,11,17,4,'944232',2);oval(20,7,5,3,'94bd4d');rect(7,13,3,3,ivory)}
 if(i===4||i===6){bead(16,16,13,13,'af5c23',gold,light);bead(16,16,10,10,gold,i==4?'ffce4f':ivory,ivory);if(i==4)gem(16,16,4,6,'a66025',gold,light);else{line(16,16,16,8,ink,2);line(16,16,22,19,ink,2)}}
 if(i==5){for(let x of [8,23,15]){bead(x,22,7,6,'3c5071','6996a6',ivory);bead(x,x==15?10:12,6,6,'925138','fdc886',ivory)}}
 if(i==7){poly(gold,3,4,28,4,23,15,16,20,9,15);rect(14,18,4,8,gold);rect(8,25,16,3,light);gem(16,11,4,5,'0e776d','6fe8d2',light);line(4,5,27,5,light,2)}
 if(i>=8){let [a,b,c,d,e,j,k,l]=palettes[i-8];bead(16,16,14,14,j,a,gold);gem(16,16,10,12,b,c,d);if(i==8)poly(light,8,12,14,15,16,8,20,15,24,12,21,21,11,21);if(i==9)star(16,16,e);if(i==10){line(16,24,16,9,light,2);for(let s of [-1,1])line(16,18,16+6*s,12,e,3)}if(i==11)gem(16,16,4,8,j,k,l)}
}save('CrownIcons')
page(256,128);for(let r=0;r<4;r++)for(let i=0;i<8;i++){X=i*32;Y=r*32;rect(0,0,32,32,palettes[r][i])}save('CrownSwatches')

page(512,128)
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
}save('CrownEmber')
page(48,48);X=0;Y=0;
for(let i=0;i<7;i++)rect(i,i,48-2*i,48-2*i,['111725','8c6438','e5c486','503636','202735','34434b','132330'][i])
for(let x of [8,39])for(let y of [8,39]){
 let u=x<10?1:-1,v=y<10?1:-1;
 line(x,y,x+u*11,y,gold);line(x,y,x,y+v*11,gold);gem(x,y,4,5,'875233',gold,light);gem(x,y,2,3,'14646a','59d6bc',ivory)
}save('CrownFrame')
// Realm commands, patron portraits and civil districts. All coordinates in source pixels.
page(48*8,48*2);
for(let i=0;i<16;i++){
 X=i%8*48; Y=Math.floor(i/8)*48;
 const steel='87a9c0',blue='29597b',mint='86fce6',red='d8483a',oak='9a5035';
 if(i===0){rect(6,25,26,16,oak);rect(8,25,21,14,ivory);rect(15,30,7,10,dark);
 poly(dark,1,27,18,9,36,27);poly(red,5,24,18,11,32,24);rod(22,41,38,15,gold,4);rod(30,10,43,18,steel,7);line(29,6,42,14,ivory,2)}
 if(i===1){for(let j=0;j<3;j++){let x=13+j*11;bead(x,34,8,8,oak,gold,light)}
 rod(4,16,39,16,light,2);poly(gold,41,16,31,8,31,24);rod(10,23,10,10,light,1);bead(21,26,10,10,oak,gold,light);gem(21,26,4,6,red,light,ivory)}
 if(i===2){for(let s of [-1,1]){poly(blue,24,18,24+s*21,12,24+s*21,37,24,43);poly(ivory,24,18,24+s*18,10,24+s*18,33,24,40);for(let j=0;j<3;j++)line(24+s*4,25+j*5,24+s*15,21+j*5,oak)}
 gem(24,12,6,10,blue,mint,ivory);star(34,9,light)}
 if(i===3){for(let s of [-1,1]){rod(24+s*14,39,24+s*14,6,gold,2);bead(24+s*14,6,3,3,oak,gold,light);poly(s<0?red:blue,24+s*15,9,24+s*2,9,24+s*2,28,24+s*9,34,24+s*15,28);gem(24+s*9,19,4,7,gold,light,ivory)}}
 if(i===4){for(let s of [-1,1]){bead(24+s*11,16,9,9,oak,gold,light);oval(24+s*11,16,5,5,ink)}rect(21,25,6,15,gold);rect(12,38,24,4,light);poly(gold,10,8,38,8,34,24,24,33,13,24);line(10,8,38,8,light,3);gem(24,19,6,10,red,'ff734b',ivory)}
 if(i===5){for(let s of [-1,1])for(let j=0;j<3;j++)rod(24,29+j*4,24+s*(18-3*j),14+j*8,j==0?ivory:steel,3);
 gem(24,18,10,16,blue,'54d8c2',ivory);star(22,14,light);star(38,6,ivory)}
 if(i===6){rod(7,41,38,8,steel,5);line(8,38,38,6,ivory,2);rod(6,28,19,40,gold,3);poly(gold,19,16,42,16,41,32,31,42,20,32);poly(red,22,19,39,19,38,30,31,38,23,30);gem(31,27,4,8,oak,light,ivory)}
 if(i===7){bead(24,24,19,19,oak,gold,light);bead(24,24,15,15,blue,'387877',mint);poly(ivory,12,35,21,20,36,10,27,28);poly(red,21,20,36,10,27,28);star(24,24,light)}
 if(i>=8&&i<14){const col=['c85933','6464b1','459054','3b839b','727e9c','af3254'][i-8];
 bead(23,35,15,10,ink,col,light);bead(22,21,13,13,oak,'ffcb8e',ivory);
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
save('CrownCommands');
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
save('CrownDistricts');



// Nine heraldic palettes, stable portrait/field rows and 20 animation frames each.
page(960,432);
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
  const y=5+(f%4==2?1:0);
  gem(22,y,3,3,colors[1],colors[2],colors[3]);
  if(i==7){rod(36,17,36,33,gold,2);rect(32,15,9,3,ivory);rect(35,12,3,9,ivory)}
  if(i==2||i==5){rod(36,13,36,34,gold,2);gem(36,12,4,6,colors[1],colors[2],ivory)}
  if(i==6){rod(36,10,36,36,ivory,2);gem(36,9,3,6,colors[1],colors[2],ivory)}
  if(i==4){rod(35,28,42,21,colors[3],2);rod(12,28,5,21,colors[3],2)}
  if(f>=12)star(38,16+(f-12)*2,colors[3]);
 }
 palettes[race]=old;
}
save('CrownHeroes');
