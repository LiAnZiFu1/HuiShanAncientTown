// 惠山泥人铺 · 掌灯。按原像素绘制，保留硬边与有限色阶。
const W=352,H=240,b=Buffer.alloc(W*H*3),fs=require("fs"),z=require("zlib");
// node 掌灯动画.cjs 按帧画出同一座店面。重新设置种子，避免墙瓦和树叶随机跳动。
const count=40,columns=5,rows=count/columns,sheet=Buffer.alloc(W*H*3*count)
for(let frame=0;frame<count;frame++){
const a=2*Math.PI*frame/count
const wave=(amplitude,phase=0,tempo=1)=>Math.round(amplitude*Math.sin(tempo*a+phase))
let state=87;const rand=n=>((state=state*16807%2147483647)%n);
const ink="252431",black="1d1d29",wine="432f38",wd="634041",red="a34740",sun="e2ad71",milk="faedca",gold="bf7c51",clay="92583f",roof="212d3a",teal="416866",foam="84aea0";
function p(x,y,c){x=Math.round(x);y=Math.round(y);if(x>=0&&x<W&&y>=0&&y<H)b.writeUIntBE(parseInt(c,16),3*(y*W+x),3)}
function r(x,y,w,h,c){for(let j=0;j<h;j++)for(let i=0;i<w;i++)p(x+i,y+j,c)}
function l(x,y,X,Y,c){let n=Math.max(1,Math.abs(X-x),Math.abs(Y-y));for(let i=0;i<=n;i++)p(x+(X-x)*i/n,y+(Y-y)*i/n,c)}
function path(c,...a){for(let i=2;i<a.length;i+=2)l(...a.slice(i-2,i+2),c)}
function e(x,y,w,h,c){for(let j=-h;j<=h;j++){let s=Math.round(w*Math.sqrt(1-j*j/(h+.25)**2));r(x-s,y+j,2*s+1,1,c)}}
function dot(x,y,c){r(x-2,y,5,1,c);r(x,y-2,1,5,c)}
function light(x,y,s,c){for(let j=y-s;j<=y+s;j++)for(let i=x-s;i<=x+s;i++){if(i<0||j<0||i>=W||j>=H)continue;let k=3*(j*W+i),a=Math.max(0,1-Math.hypot(i-x,j-y)/s)**2;for(let m=0;m<3;m++)b[k+m]=Math.min(255,b[k+m]+a*c[m]*.62)}}
// 远山、月色与层云
let sky=["1a2437","233148","2c4159","39586e","486d81","678995","8b9ea0","c3b3a1","e4bc96"];
for(let y=0;y<140;y++)for(let x=0;x<W;x++)p(x,y,sky[Math.min(8,Math.floor((y+rand(5))/13))]);
for(let i=0;i<85;i++)p(rand(210),rand(81),i%3?"92abb4":milk)
for(let [x,y] of [[104,13],[140,31],[78,42],[63,60],[155,58],[40,33]]){
 const power=Math.sin(a*2+x)
 if(power>.5)dot(x,y,milk)
 else if(power>-.2){r(x-1,y,3,1,"ced1bf");r(x,y-1,1,3,"ced1bf")}
 else p(x,y,milk)
}
light(113,52,57,[75,63,35]);e(113,52,20,20,"e9cf9b");e(113,51,19,19,milk);e(109,47,11,11,"fff8df");
for(let [x,y,w] of [[19,50,48],[65,56,26],[87,65,39],[120,67,35],[140,42,52],[49,73,50],[6,36,63]]){
 x+=wave(4,y*.04);r(x,y,w,1,"96b3b8");r(x+9,y-2,w*.5,2,"93aab1");r(x+5,y,w*.6,1,"ecd9b3");r(x-6,y+3,w/3,1,"90acaf")}
for(let j=0;j<3;j++)for(let x=0;x<=223;x++){
 let y=Math.round(85+j*11+Math.sin(x/22+j*4.4)*7+Math.cos(x/7+j*2)*2+Math.cos(x/16)*4-rand(3));
 r(x,y,1,138-y,["567587","3b5465","273a49"][j])}
for(let i=0;i<4;i++){let y=75+6*i,x=77,w=5+i*2;r(x-w+3,y,2*w-5,7,roof);for(let j=-1;j<2;j++)r(x+j*2,y+2,1,2,sun);for(let j=-w;j<=w;j++){r(x+j,y-Math.floor(2*(j/w)**4),1,2,roof)}}
path(roof,77,66,77,76);r(76,70,3,2,roof);
// 沿岸屋脊
for(let x=-10;x<210;){let w=17+rand(23),y=101+rand(13);r(x,y,w,37,"b8aca1");r(x+1,y+5,w-2,17,"523943");
 for(let u=x+3;u<x+w-3;u+=5){r(u,y+6,3,8,gold);r(u,y+8,2,5,milk)}
 for(let h=0;h<2;h++)for(let i=0;i<w+5;i++){let d=Math.abs(i/(w+4)*2-1);let v=y+h*15-Math.floor(d**4*4);r(x+i-2,v-4,1,8,roof);r(x+i-2,v-4,1,1,"76929e");r(x+i-2,v-2,1,3,i%2?"354959":"2d3948");p(x+i-2,v+4,gold)}
 r(x+w-4,y-4,4,19,"eedab8");r(x+w-5,y-6,6,2,roof);x+=w}
r(0,133,226,6,roof);r(0,134,216,1,gold);
for(let i=0;i<27;i++){let x=rand(198),y=119+rand(14);e(x,y,2,2,"d16946");p(x,y,milk);light(x,y,8,[96,40,0])}
// 水巷与宝善桥
for(let y=139;y<H;y++)r(0,y,W,1,["4a667e","38596f","29485c","203648","1a2738"][Math.min(4,Math.floor((y-139)/17))]);
for(let i=0;i<460;i++){let y=139+rand(71);r(rand(220)+wave(3,y*.43,2),y,rand(12)+1,1,["496679","477385","26384a","558796"][rand(4)])}
for(let x=0;x<190;x+=8+rand(22))for(let i=0;i<43;i++){
 let u=x+rand(9),v=139+rand(21)+rand(29),length=rand(6)+1,c=rand(4)
 r(u+wave(2,v*.68,2),v,Math.max(1,length+wave(2,v+u*.25,3)),1,["d99060","efcd8b","cc7d5e","917777"][c])
}
for(let x=0;x<152;x++){let t=(x-83)/37, y=Math.round(114+Math.min(1,Math.abs(t)/2)**1.5*22);let bottom=Math.abs(t)<1?Math.round(149-28*Math.sqrt(1-t*t)):147;
 r(x,y,1,bottom-y,"392f3b");r(x,y,1,3,"b47654");r(x,y,1,1,milk);r(x,y-4,1,1,ink);if(x%6===0)r(x,y-6,2,6,ink);if(x%12===0){r(x,y+4,2,3,sun);light(x,y+6,8,[157,77,5])}
 if(Math.abs(t)<1){r(x,bottom-2,1,2,sun);p(x,bottom,milk);let v=297-bottom;r(x+rand(4)+wave(2,v*.39,2),v,2,1,gold)}
 else {r(x,145,1,2,clay);r(x,145,1,1,sun)}}
for(let i=0;i<70;i++){let u=43+rand(93),v=151+rand(35);r(u+wave(3,v*.2,2),v,rand(7)+1,1,i%3?"6893a1":sun)}
for(let y=153;y<196;y+=2)r(101+rand(18)+wave(4,y*.51,2),y,Math.max(1,1+rand(9)+wave(2,y*.36,3)),1,y%4===1?milk:gold);
// 一艘系在埠头的画舫，船舷和倒影随水起伏，窗光保持稳定。
function skiff(x,y){
 for(let j=2;j<19;j+=2){
  const dx=wave(3,j*.8,2)
  r(x-16+dx,y+j,30-j,1,"304356")
  r(x-9+dx,y+j,4+wave(2,j),1,j<11?gold:clay)
  r(x+1-dx,y+j,Math.max(1,3+wave(2,j*.5)),1,j<7?milk:sun)
 }
 for(let j=0;j<5;j++)r(x-25+j*2,y-4+j,50-j*4,1,j==1?clay:ink)
 r(x-23,y-4,46,1,sun)
 r(x-15,y-13,28,9,wd)
 for(let z=-13;z<=6;z+=6){
  r(x+z,y-12,4,6,sun);r(x+z+1,y-11,2,4,milk)
  r(x+z,y-9,4,1,gold)
 }
 for(let j=0;j<=5;j++)r(x-17+j,y-13-j,32-2*j,1,j==0?gold:j==5?clay:roof)
 path(ink,x-18,y-15,x-16,y-14,x+14,y-14,x+16,y-15)
 r(x-21,y-8,7,1,ink);r(x+13,y-8,8,1,ink)
 for(let j of [-21,-18,15,19])r(x+j,y-8,1,4,ink)
 r(x+11,y-14,1,6,wd);e(x+11,y-10,2,2,red);p(x+11,y-10,milk)
 light(x,y-9,18,[82,35,5])
 r(x-18+wave(2,1,2),y+2,19,1,"9dbac3")
}
skiff(93+wave(3,.3),163+wave(1,1.27,2))
function leaves(x,y,w,h,n){for(let i=0;i<n;i++){let a=x+rand(w),v=y+rand(h);e(a,v,3+rand(6),3+rand(5),"1b2733");for(let j=0;j<8;j++)r(a+rand(11)-6,v+rand(7)-6,2+rand(3),2,["27414b","385e59","466b64","2e4b4e"][rand(4)]);r(a+rand(4),v-7,3,1,i%4?"6a8e79":"bca475")}}
path(roof,15,129,33,68,89,20);leaves(-6,-8,63,31,80);leaves(-10,12,43,75,84);leaves(24,-5,65,14,36);leaves(147,61,44,37,35)
function lantern(x,y,s,u){
 let h=Math.round(s*1.34),t=a*2+x*.013,anchor=x
 x+=Math.round(Math.sin(t)*s*.17)
 for(let j=0;j<2;j++)l(anchor-j,u,x-j,y-h,ink)
 r(x-3,y+h,7,4,ink);r(x-2,y+h+3,5,3,sun)
 for(let j=0;j<s;j++){
  let dx=Math.round(Math.sin(t-.68)*j*.29)
  r(x+dx-2,y+h+6+j,5,1,red);p(x+dx,y+h+6+j,gold)
 }
 r(x-s*.52,y-h-3,s+2,5,ink);e(x,y,s+1,h+1,wine);e(x,y,s,h,"aa3c38");e(x-1,y,s-2,h-1,"cb5941");e(x-2,y,s-4,h-3,"e28e52");
 for(let i=-2;i<=2;i++)for(let j=1-h;j<h;j++)p(x+Math.round(i*s*.37*Math.sqrt(1-(j/h)**2*.6)),y+j,"b54f40")
 r(x-s/2,y-h,s+1,2,sun);r(x-s/2,y+h-1,s+1,2,sun);r(x-4,y-h+4,2,5,milk);light(x,y,s*2.8,[124+wave(44,x,3),56+wave(18,x,3),9])}
lantern(48,49,9,12);lantern(24,74,7,21);
// 店窗，檐椽与格扇
r(184,0,171,209,black);r(197,17,155,161,wd);r(203,48,149,123,"d49a61");
for(let x=207;x<360;x+=19){r(x,53,17,104,"edd09a");r(x+10,53,1,104,"ce955e");r(x,53,17,9,gold);r(x-3,51,3,116,wd);r(x-2,61,21,3,clay)}
for(let y of [79,88,124,143]){r(202,y,150,3,wd);r(203,y+3,150,1,gold)}
for(let x of [181,194,266,332,346]){r(x,38,10,142,ink);r(x+2,38,6,142,wd);r(x+2,38,2,142,clay);r(x,48,1,132,sun)}
for(let i=0;i<23;i++){let x=147+10*i,y=23-Math.round(12*(1-i/26)**4);
 r(x,y,10,9,wine);r(x+1,y+3,7,9,ink);r(x+2,y+4,4,7,wd);r(x+1,y,6,3,gold);
 r(x,0,10,y+1,roof);r(x,0,4,y,"354455");r(x,0,2,y,"5e7280");e(x+3,y,4,3,roof);path("6e8996",x,y,x+3,y+2,x+6,y)}
r(178,34,174,9,ink);r(178,35,174,2,clay);r(180,38,174,1,wd);
lantern(181,68,16,28);lantern(337,68,13,33);
r(203,24,118,36,ink);r(205,26,114,31,clay);r(206,27,112,28,sun);r(207,28,110,26,wine);r(209,30,106,22,ink);
// 手写点阵招牌
function han(x,y,...strokes){for(let a of strokes){let v=[];for(let t of a.split(" ")){v.push(x+parseInt(t[0],16),y+parseInt(t[1],16))}path("f5dcac",...v)}}
han(214,33,"02 f2","70 7a","24 29","24 d4 d9","26 d6","29 d9","0b ea","c9 fb","1c 0e","4c 4e 5f bf ce","7c 9d","dc fe");
han(234,33,"71 7d","25 2e de d5","35 3e","81 8d");
han(254,33,"01 23","05 27","0e 3a","51 59 4d 3f","51 e1 e5 55","93 9d ae ee fc","99 e7");
han(274,33,"71 77 69 4c 0f","77 ac ef","81 87 bd ff");
han(294,33,"30 03","24 54","06 56","36 3e 5c","72 f2","b0 bf","75 7e","75 f5 fe de","78 e8","7b eb","d0 e1")
// 柜台和泥人
r(117,182,235,58,ink);r(119,184,233,33,clay);
for(let y of [185,196,208,214,220,224]){r(118,y,234,2,wd);r(118,y-1,234,1,gold)}
for(let i=0;i<90;i++)r(123+rand(236),185+rand(29),rand(18),1,rand(2)?wd:gold);
r(121,217,231,3,"d69f6c");r(124,225,228,15,wine);
for(let i=130;i<W;i+=26){r(i,225,20,15,ink);r(i+2,227,16,13,clay);r(i+3,228,14,12,wine)}
function flower(x,y,c){for(let [u,v] of [[-3,0],[0,-3],[3,0],[2,3],[-2,3]])e(x+u,y+v,2,2,c);e(x,y,2,2,sun);p(x,y,milk)}
function kid(x,y,g){
 let dark=g?"72313c":"244d53",mid=g?"af3c3e":"42786f",hi=g?"d86653":"74a693",skin="edc9a0",blush="e69171";
 e(x,y+72,49,8,wine);e(x,y+70,39,6,black);e(x,y+45,37,29,ink);e(x,y+45,34,27,dark);e(x,y+42,32,25,mid);e(x,y+39,28,22,hi);
 for(let d of [-1,1]){e(x+d*24,y+65,14,9,ink);e(x+d*24,y+63,12,7,red);e(x+d*25,y+65,9,5,black);r(x+d*24-6,y+65,12,2,"584a54");e(x+d*29,y+45,11,15,ink);e(x+d*29,y+45,9,13,dark);e(x+d*30,y+42,7,10,mid);flower(x+d*31,y+41,milk)}
 e(x,y+36,20,13,wine);e(x,y+35,19,12,sun);e(x,y+33,17,12,red);
 for(let d of [-1,1]){e(x+d*34,y+5,7,10,ink);e(x+d*34,y+5,5,8,blush);e(x+d*35,y+4,3,5,skin)}
 e(x,y-1,36,34,ink);e(x,y,34,32,blush);e(x,y+1,33,29,skin);e(x,y+2,31,26,"f7dfb9");
 e(x-4,y+14,20,11,"ffeaca");
 for(let d of [-1,1]){
 let u=x+d*15;
 e(x+d*22,y+12,8,5,"f2b18c");e(x+d*22,y+12,6,4,"ea9174");e(x+d*22,y+12,3,2,"e78069");
 path(wine,u-6,y-4,u-3,y-6,u+2,y-6,u+5,y-5);
 if(g || frame==21 || frame==22){path(ink,u-5,y+5,u-2,y+2,u+2,y+2,u+5,y+5);r(u-3,y+3,7,1,ink);p(u+5*d,y+2,ink)}
 else{
   const side=[12,13,14,15,16,17,18,19,20].includes(frame)?1:-2
   if(frame===20||frame===23){e(u+side,y+5,3,2,ink);p(u+side-1,y+4,milk)}
   else{e(u+side,y+4,3,5,ink);r(u+side-1,y+1,2,2,milk);p(u+side+1,y+6,"86685a")}
 }
 }
 path(blush,x-1,y+10,x+1,y+10);e(x,y+18,5,3,wd);e(x,y+19,3,2,"c46659");r(x-4,y+16,9,1,milk);r(x-5,y+15,11,1,skin);p(x,y-6,"a9483c");
 // 双髻与刘海
 for(let d of [-1,1]){let u=x+d*24,v=y-27+(g?0:4);e(u,v,12,12,wine);e(u,v-2,11,10,black);e(u-1,v-6,8,4,"393645");r(u-5,v-8,6,1,"665a68");r(u-7,v+6,14,3,red);r(u-4,v+6,6,1,sun)}
 for(let i=-34;i<=34;i++){
 let m=Math.abs(i),a=-Math.round(35*Math.sqrt(1-(i/35)**2)),v=g?Math.round(-11+15*(m/34)**5):Math.round(-28+35*(m/34)**3);
 r(x+i,y+a,1,v-a+1,black);if(v-a>6)r(x+i,y+a+3,1,3,"37323e");if(v-a>10&&i%4===0)r(x+i,y+a+6,1,4,"493e49")}
 if(!g){e(x,y-22,12,9,black);e(x,y-19,7,8,black);r(x-7,y-25,12,2,"484251")}
 else{for(let i=-19;i<=16;i+=8)e(x+i,y-12,4,3,black);flower(x-27,y-22,"d7796a");flower(x+27,y-22,"da846d");flower(x+32,y-14,milk)}
 if(!g){ // 吉祥小兽
 for(let d of [-1,1]){e(x+13*d,y+40,6,6,ink);e(x+13*d,y+40,4,4,red)}
 e(x,y+52,18,15,ink);e(x,y+52,16,13,gold);r(x-1,y+39,3,9,ink);
 for(let j=41;j<48;j+=3)r(x-5,y+j,11,1,ink);
 for(let d of [-1,1]){e(x+8*d,y+51,5,5,milk);e(x+8*d,y+51,3,3,ink);p(x+8*d,y+50,milk);e(x+4*d,y+58,6,4,milk)}
 e(x,y+55,3,2,wine)
 }else{for(let d of [-1,1]){e(x+d*9,y+58,7,9,teal);path(foam,x,y+62,x+10*d,y+56)}e(x,y+50,10,10,wine);flower(x-5,y+48,"e5a695");flower(x+5,y+49,milk);flower(x,y+54,"d9806c")}
 for(let d of [-1,1]){e(x+22*d,y+54,8,9,wine);e(x+22*d,y+53,7,8,sun);e(x+19*d,y+53,6,7,blush);e(x+19*d,y+51,5,5,skin)}
}
kid(289,119,true);kid(209,130,false);
leaves(-6,186,72,56,71);leaves(44,219,108,30,60);leaves(334,170,24,82,40)
for(let [x,y] of [[20,204],[53,222],[90,227],[75,233],[350,198],[342,218],[35,192]])flower(x,y,"d9816c")
for(let [x,y] of [[48,171],[62,165],[142,111],[155,142],[118,193],[136,181],[82,206],[161,48],[319,77],[228,73],[262,98],[157,165],[146,21]]){
 const strength=Math.sin(2*a+x*1.1)
 if(strength>.1)dot(x,y,sun)
 p(x,y,strength<-.4?sun:milk)
 light(x,y,10,[116+60*strength,65+30*strength,10])
}
// 萤火绕过桥和花丛，保持招牌和脸部的留白。
for (let [x,y,phi] of [[129,91,2],[65,100,1],[135,165,4],[104,200,3],[317,79,5],[41,173,6]]){
 x+=wave(9,phi);y+=wave(6,phi,2)
 const strength=(1+Math.sin(a*3+phi))/2
 p(x,y,strength>.32?milk:gold)
 light(x,y,7,[170*strength,117*strength,26*strength])
}
for(let j=0;j<H;j++){
 const dest=((Math.floor(frame/columns)*H+j)*W*columns+frame%columns*W)*3
 b.copy(sheet,dest,j*W*3,(j+1)*W*3)
}
}
function num(i){let t=Buffer.alloc(4);t.writeUInt32BE(i);return t}
function chunk(name,v){let a=Buffer.concat([Buffer.from(name),v]);return Buffer.concat([num(v.length),a,num(z.crc32(a))])}

const width=W*columns,height=H*rows,scan=[]
for(let y=0;y<height;y++)scan.push(Buffer.from([0]),sheet.subarray(y*width*3,(y+1)*width*3))
fs.writeFileSync(__dirname+'/掌灯动画.png',Buffer.concat([Buffer.from("89504e470d0a1a0a","hex"),
 chunk("IHDR",Buffer.concat([num(width),num(height),Buffer.from([8,2,0,0,0])])),
 chunk("IDAT",z.deflateSync(Buffer.concat(scan),{level:9})),chunk("IEND",Buffer.alloc(0))]))
