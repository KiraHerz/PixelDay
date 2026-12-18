'use strict';
// A 48 × 42 sprite. The white blaze, ear tufts and curled plume are separate layers.
function puppy(pose, rect) {
  const edge='#312d39', black='#353445', grey='#504d5a', frost='#93919e';
  const shadow='#b1aab2', pearl='#ded5c9', cream='#fff2dc', white='#fffdf3';
  const nose='#352836', rosy='#ecac9b', eye='#231d29';
  const nap=pose==='sleep', joy=pose==='happy';
  const yShift=nap?6:0;
  let dy=0;
  const r=(x,y,w,h,c)=>rect(x,y+dy,w,h,c);
  // Scanline polygons keep diagonals on the pixel grid.
  function poly(c, ...p) {
    for(let y=0;y<42;y++){
      const xs=[];
      for(let i=0,j=p.length-2;i<p.length;j=i,i+=2){
        if((p[i+1]>y)!==(p[j+1]>y))xs.push(p[i]+(y+.5-p[i+1])*(p[j]-p[i])/(p[j+1]-p[i+1]));
      }
      xs.sort((a,b)=>a-b);
      for(let n=0;n<xs.length;n+=2){
        const x=Math.floor(xs[n]),w=Math.ceil(xs[n+1])-x;
        if(w>0)r(x,y,w,1,c);
      }
    }
  }
  function both(c,...p){
    poly(c,...p);
    poly(c,...p.map((v,i)=>i%2?v:40-v));
  }
  // White-tipped tail curls over the back.
  poly(edge,26,34,32,24,33,12,30,7,36,9,36,7,41,9,45,13,47,19,45,18,47,24,45,23,45,30,43,33,38,36);
  poly(grey,28,34,34,19,38,12,44,16,46,22,44,21,44,28,39,34);
  poly(shadow,35,24,33,10,37,11,38,9,43,12,45,17,43,16,44,21,41,18,41,24,39,22);
  poly(white,34,17,32,9,38,11,38,9,43,13,44,16,41,14,42,18,38,15,37,20);
  poly(pearl,32,11,37,12,40,15,35,14,35,19);
  // Ruff, chest, and front paws.
  both(edge,20,20,9,21,7,30,10,35,11,39,12,41,18,41,19,38,20,38);
  both(pearl,20,25,10,24,10,31,12,35,12,39,18,39,18,35,20,36);
  both(cream,20,25,11,24,14,33,15,37,17,37,16,31,20,34);
  both(edge,20,25,12,35,10,38,11,41,18,41,20,39);
  both(pearl,20,30,12,31,12,38,18,38,18,35,20,36);
  both(cream,14,32,14,37,17,37,17,33);
  for(const x of [11,22]){
    r(x,37,7,3,cream);r(x+1,36,5,2,white);r(x,39,7,1,pearl);
    r(x+2,38,1,2,shadow);r(x+5,38,1,2,shadow);
  }
  dy=yShift;
  // Dark triangular ears with a cream interior.
  both(edge,4,16,6,6,9,1,11,2,16,8,20,8,20,23,4,24);
  both(grey,6,14,7,7,10,3,14,11,12,14);
  both(pearl,7,14,8,8,10,5,14,11,13,14);
  both(white,8,12,9,7,11,8,12,11,10,10);
  both(edge,20,7,13,9,8,12,5,12,6,14,3,17,4,17,1,22,3,22,1,26,4,25,4,29,6,28,9,32,9,30,12,33,14,32,20,36);
  both(grey,20,9,13,10,6,14,6,17,3,20,5,20,3,24,5,23,5,27,7,26,10,30,10,28,13,32,20,34);
  both(black,20,8,15,9,8,13,9,14,5,17,8,17,5,21,8,20,6,25,10,24,14,27,20,28);
  both(frost,20,25,7,21,7,26,10,25,11,29,13,28,16,32,20,34);
  both(pearl,20,18,13,17,10,20,7,22,9,22,9,25,11,24,12,28,14,27,16,31,17,30,20,34);
  both(cream,20,20,12,17,8,22,11,21,10,24,14,23,13,27,16,26,18,31,20,29);
  both(shadow,10,19,12,15,15,14,19,18,20,11,20,21,15,23);
  both(white,9,21,13,16,15,15,18,17,20,21,20,26,14,26,12,22);
  // Blaze narrowing between the eyes.
  both(pearl,20,9,17,12,19,17,18,20,20,22);
  both(white,20,10,18,12,19,15,19,18,20,22);
  both(white,20,19,16,21,14,24,17,26,20,26);
  for(const x of [11,24]){
    if(joy) {
      r(x,19,5,1,eye);r(x+1,18,3,1,eye);r(x,20,1,1,eye);r(x+4,20,1,1,eye);
    }else if(nap||pose==='blink'){
      r(x,19,5,1,eye);r(x+1,20,3,1,eye);
    }else{
      r(x,18,5,3,edge);r(x+1,17,3,5,edge);r(x+1,18,3,3,eye);
      r(x+1,20,3,1,'#744f42');r(x+1,18,2,1,white);r(x+1,19,1,1,white);
    }
  }
  if(joy){r(9,22,4,1,rosy);r(27,22,4,1,rosy);}
  r(18,22,4,2,nose);r(19,24,2,1,nose);r(19,22,2,1,'#a37470');
  r(17,25,2,1,nose);r(21,25,2,1,nose);
  if(joy){r(18,25,4,3,nose);r(19,26,2,3,'#ec8291');r(19,26,2,1,'#ffa0a7');}
  dy=0;
  if(nap){
    for(const [x,y] of [[2,6],[9,1]]){
      r(x,y,5,1,edge);r(x,y+4,5,1,edge);
      for(let n=1;n<4;n++)r(x+4-n,y+n,1,1,edge);
    }
  }
}
if(typeof module!=='undefined')module.exports=puppy;
