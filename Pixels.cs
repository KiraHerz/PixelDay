using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;

namespace PixelDay {
internal sealed partial class Pixels : IDisposable
{
    readonly Bitmap image;
    readonly Graphics g;
    readonly Dictionary<string,SolidBrush> brushes = new Dictionary<string,SolidBrush>();
    const string Ink = "34304C";
    Pixels(int w,int h) { image = new Bitmap(w,h,PixelFormat.Format32bppArgb); g = Graphics.FromImage(image); }
    void R(int x,int y,int w,int h,string color) {
        SolidBrush b;
        if(!brushes.TryGetValue(color, out b)) brushes[color] = b = new SolidBrush(ColorTranslator.FromHtml("#"+color));
        g.FillRectangle(b,x,y,w,h);
    }
    void Dot(int x, int y,string c) { R(x,y,1,1,c); }
    void Twinkle(int x,int y,string c) {R(x-1,y,3,1,c); R(x,y-2,1,5,c);}
    byte[] Bytes() { using(var ms=new MemoryStream()) {image.Save(ms,ImageFormat.Png);return ms.ToArray();} }
    public void Dispose() {foreach(var b in brushes.Values)b.Dispose(); g.Dispose(); image.Dispose();}
    void Kitten(int pose) {
        // 0 attentive, 1 celebration, 2 sleeping, 3 blink
        string k="302B45",f="48445C",h="68647C",w="FFFBEF",s="D7D1E6",p="FFADBD",b="525D8D",a="94A7DE",y="FFDB7F";
        bool nap=pose==2, joy=pose==1;
        int offset=nap?6:0;
        Action<int,int,int,int,string> r=(x,t,ww,hh,c)=>R(x,t+offset,ww,hh,c);
        // curled tail
        R(26,28,10,5,k);R(32,26,6,5,k);R(34,23,5,6,k);R(33,21,5,4,k);
        R(28,29,8,2,f);R(34,27,3,3,f);R(35,24,3,4,f);R(34,22,3,3,w);R(35,25,3,1,s);
        if(nap){
            R(6,23,26,10,k);R(8,21,21,12,k);R(9,22,20,10,f);R(5,29,26,4,k);
        }else{
            R(10,20,17,13,k);R(8,25,21,8,k);R(9,24,19,8,k);R(9,26,19,6,f);R(10,24,17,7,f);
            R(12,25,12,5,w);R(14,29,8,3,s);R(10,30,4,2,h);R(23,29,4,3,h);
            R(11,23,15,2,b);R(12,25,13,1,a);R(16,25,4,3,k);R(17,25,2,2,y);
        }
        // ears
        for(int i=0;i<11;i++){
            int x=i<4?5:4, width=2+(i*3)/4;
            r(x,2+i,width,1,k);r(36-x-width,2+i,width,1,k);
            if(width>2){r(x+1,2+i,width-2,1,f);r(37-x-width,2+i,width-2,1,f);}
            if(i>=3 && i<=8){int span=1+(i-3)/2;r(6,2+i,span,1,p);r(30-span,2+i,span,1,p);}
        }
        r(5,10,26,11,k);r(4,13,28,7,k);r(6,20,24,2,k);r(8,22,20,1,k);r(11,23,14,1,k);
        r(6,11,24,9,f);r(5,14,26,5,f);r(7,19,22,2,f);r(9,21,18,1,f);
        r(5,16,2,2,h);r(29,16,2,2,h);
        r(16,12,3,8,w);r(15,16,5,5,w);r(14,18,7,4,w);
        r(9,19,18,2,w);r(12,21,12,2,s);r(10,21,16,1,w);r(8,18,4,2,w);r(24,18,4,2,w);
        r(7,18,4,1,p);r(25,18,4,1,p);
        for(int i=0;i<2;i++) {
            int x=i==0?10:22;
            if(joy) {r(x,15,1,2,"FFF4DC");r(x+1,14,2,1,"FFF4DC");r(x+3,15,1,2,"FFF4DC");}
            else if(nap||pose==3){r(x,15,4,1,"131020");r(x+1,16,2,1,"131020");r(x+1,17,2,1,h);}
            else {r(x,13,4,5,k);r(x+1,13,2,4,"181724");r(x,16,1,1,y);r(x+3,16,1,1,y);r(x+1,17,2,1,y);r(x,13,2,2,w);}
        }
        r(16,18,3,1,k);r(17,19,1,1,k);r(15,20,2,1,k);r(18,20,2,1,k);
        if(joy){r(16,20,3,2,k);r(17,21,1,1,p);}
        r(2,17,4,1,k);r(3,20,4,1,k);r(30,17,4,1,k);r(29,20,4,1,k);
        // Navy officer's cap with a gold badge and glossy visor.
        r(11,2,14,8,k);r(13,1,10,1,k);r(9,3,18,4,k);r(10,6,16,2,k);
        r(11,3,14,3,b);r(13,2,10,1,a);r(10,4,16,2,b);r(11,3,5,1,a);r(10,4,2,1,a);
        r(12,6,12,2,"263456");r(11,7,14,1,y);r(16,3,4,5,k);r(15,4,6,2,k);r(17,3,2,4,y);r(16,4,4,2,y);r(17,4,1,1,w);
        r(10,8,16,2,k);r(11,10,14,1,k);r(13,11,10,1,k);r(11,9,14,1,"454966");r(12,9,4,1,a);
        // white paws
        foreach(int x in new int[]{10,20}){R(x,30,7,4,k);R(x+1,29,5,5,k);R(x+1,30,5,3,s);R(x+1,31,5,1,w);R(x+2,30,3,1,w);R(x+3,32,1,1,h);}
        if(nap){R(4,5,4,1,k);Dot(6,6,k);Dot(5,7,k);R(4,8,4,1,k);R(10,1,3,1,k);Dot(11,2,k);R(10,3,3,1,k);}
        if(joy){Twinkle(3,9,"FFFCDA");Twinkle(34,6,"FFE59F");}
    }
    public static byte[] Cat(int pose){using(var p=new Pixels(40,35)){p.Kitten(pose);return p.Bytes();}}
    public static void MakeIco(string path) {
        var png=Cat(0);
        using(var wr = new BinaryWriter(File.Create(path))) {
            wr.Write((short)0);wr.Write((short)1);wr.Write((short)1);wr.Write((byte)40);wr.Write((byte)35);
            wr.Write((short)0);wr.Write((short)1);wr.Write((short)32);wr.Write(png.Length);wr.Write(22);wr.Write(png);
        }
    }
}
}

