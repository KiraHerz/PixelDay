using System;
using System.Collections.Generic;
namespace PixelDay {
internal sealed partial class Pixels {
    // All assets are drawn on an integer grid. The clock uses the same grid at every hour.
    static readonly string[] Digits={
        "01110/11011/11011/11011/11011/11011/01110",
        "00110/01110/00110/00110/00110/00110/01111",
        "01110/11011/00011/00110/01100/11000/11111",
        "11110/00011/00011/01110/00011/00011/11110",
        "00011/00111/01011/10011/11111/00011/00011",
        "11111/11000/11000/11110/00011/00011/11110",
        "01110/11000/11000/11110/11011/11011/01110",
        "11111/00011/00011/00110/01100/01100/01100",
        "01110/11011/11011/01110/11011/11011/01110",
        "01110/11011/11011/01111/00011/00011/01110",
        "00/00/11/00/00/11/00"
    };
    void DigitsAt(string text,int x,int y,string c) {
        foreach(char ch in text){
            string[] glyph=Digits[ch==':'?10:ch-'0'].Split('/');
            for(int j=0;j<7;j++)for(int i=0;i<glyph[j].Length;i++)
                if(glyph[j][i]=='1')R(x+3*i,y+3*j,3,3,c);
            x+=glyph[0].Length*3+4;
        }
    }
    public static byte[] ClockFace(string text,bool dark) {
        using(var p=new Pixels(84,23)){
            p.DigitsAt(text,0,2,dark?"453960":"FFF9F7");
            p.DigitsAt(text,0,0,dark?"FFF6DD":"42395C");return p.Bytes();
        }
    }
    void Puff(int x,int y,string edge,string body,string light) {
        R(x,y,28,2,edge);R(x+3,y-2,21,3,body);R(x+6,y-4,9,3,body);
        R(x+12,y-6,9,6,body);R(x+14,y-7,5,1,light);R(x+12,y-6,3,1,light);
        R(x+20,y-3,5,4,body);R(x+25,y-1,4,2,body);R(x+29,y,5,1,light);
        R(x+7,y-4,5,1,light);R(x+1,y,8,1,light);R(x-4,y+1,3,1,body);
    }
    void Disk(int x,int y,int radius,string color){
        for(int j=-radius;j<=radius;j++) {
            int k=(int)Math.Sqrt((radius+.22)*(radius+.22)-j*j);R(x-k,y+j,2*k+1,1,color);
        }
    }
    void Sun(int x,int y,bool dawn,bool dusk){
        string beam=dusk?"FFE99F":"FFF7C6";
        for(int a=0;a<8;a++){
            double t=a*Math.PI/4;
            int dx=(int)Math.Round(Math.Cos(t)*11),dy=(int)Math.Round(Math.Sin(t)*11);
            R(x+dx-1,y+dy-1,2,2,beam);
        }
        Disk(x,y,8,dusk?"C97487":"D69770");Disk(x,y,7,beam);
        Disk(x,y+1,6,dusk?"FFAD77":dawn?"FFD48E":"FFDE83");
        R(x-4,y-4,4,1,"FFFFEA");R(x-5,y-3,2,2,"FFFFEA");Dot(x+4,y+3,"FFF9C9");
    }
    void Moon(int x,int y){
        for(int j=-9;j<=9;j++)for(int i=-9;i<=9;i++){
            int d=i*i+j*j,cut=(i-4)*(i-4)+(j+4)*(j+4);
            if(d<=81&&cut>61)Dot(x+i,y+j,d>=68||cut<80?"D19BBC":j>4?"FFCF93":"FFF1AC");
        }
        R(x-7,y-2,1,4,"FFFFE7");Twinkle(x+5,y-4,"FFEED2");Dot(x+8,y-7,"FFEBFE");
    }
    void Harbor(Phase time) {
        bool night=time==Phase.Night,evening=time==Phase.Evening,dawn=time==Phase.Morning;
        string[][] colors={
            new[]{"FFDCE5","FFE7DE","FFF1CA","FFDAE4","FFF4EB","FFFFFF","D59DB5","AC93B7","BFB5E1","EEE2FF","FFF3D1"},
            new[]{"C5DEFF","D8EBFF","FBEAFF","CFCAED","FFF4FC","FFFFFF","A2B0D5","929BCC","91C7E6","D1EBFF","FFF9F1"},
            new[]{"F2BAD0","FFCCD1","FFDCA7","E4A1BE","FFDFDA","FFF0CE","AC81AB","936D9A","BD96C0","ECBBD1","FFE4B6"},
            new[]{"444377","5A5691","9982B6","766DA3","988DC7","C7BDEB","686092","514C7A","504E83","8F85BE","FDD4BC"}
        };
        var c=colors[(int)time];
        for(int y=0;y<35;y++){
            string color=y<10?c[0]:y<25?c[1]:c[2];
            R(0,y,166,1,color);
        }
        if(night) {
            var rand=new Random(16);for(int i=0;i<45;i++){
                int x=rand.Next(165),y=rand.Next(29);
                if(y<=3||x>81||x>50&&y<17)Dot(x,y,i%3==0?"FFE9A7":"D2C6FF");
            }
            Moon(66,10);
        } else Sun(dawn?65:evening?82:63,dawn?13:evening?15:10,dawn,evening);
        Puff(-25,5,c[3],c[4],c[5]); Puff(evening?95:78,7,c[3],c[4],c[5]);Puff(136,20,c[3],c[4],c[5]);
        Puff(58,31,c[3],c[4],c[5]);Puff(-11,32,c[3],c[4],c[5]);
        string glint=night?"FFE4B3":"FFFDF4";
        Twinkle(52,5,glint);Twinkle(95,18,glint);Twinkle(151,6,glint);
        Dot(50,3,"FFFFFF");Dot(98,17,glint);Dot(149,8,glint);
        if(night||evening) {Twinkle(57,16,glint);Twinkle(81,12,"FFF1B6");}
        // Low headlands, beacon and a path of light on the water.
        for(int i=0;i<166;i+=2){
            int h=(int)Math.Max(0,2.4*Math.Cos(i*.19)+1.4*Math.Sin(i*.13)+1);
            R(i,32-h,2,h+1,c[6]);if(i>72&&i<109)R(i,32-(i%7)/2,2,1+(i%7)/2,c[7]);
        }
        if(evening||dawn)Puff(evening?79:53,23,c[3],c[4],c[5]);
        using(var shade=new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(230,System.Drawing.ColorTranslator.FromHtml("#"+c[1])))){
            g.FillRectangle(shade,3,20,74,9);
            g.FillRectangle(shade,1,21,78,7);
        }
        R(88,22,4,10,c[7]);R(89,22,2,9,night?"B7AADA":"FFF3EB");R(89,25,2,2,"E68B9F");R(89,29,2,2,"E68B9F");
        R(87,22,6,1,"74618B");R(88,19,4,3,"74618B");R(89,20,2,2,"FFF9AC");R(89,18,2,1,"AB7396");
        if(night||evening){
            R(84,20,3,1,"FFE3AE");R(93,20,3,1,"FFE3AE");Dot(82,20,"FFEEC9");
            foreach(int x in new[]{3,6,8,26,81,98,149,154,157,161})Dot(x,31,"FFE79B");
        }
        R(0,33,166,8,c[8]);R(0,33,166,1,c[9]);
        var rng=new Random(331);
        for(int i=0;i<31;i++)R(rng.Next(162),rng.Next(34,41),rng.Next(1,7),1,c[9]);
        int mid=evening?77:63;
        for(int j=0;j<6;j++)R(mid-4+rng.Next(-3,4),j+34,rng.Next(3,10),1,c[10]);
        R(104,38,38,2,c[7]);R(100,39,45,2,c[7]);
        R(100,38,42,1,night?"C4B6DE":"FFE3D8");
        R(0,40,166,1,c[7]);
    }
    public static byte[] Scene(Phase t) {using(var p=new Pixels(166,41)){p.Harbor(t);return p.Bytes();}}
}
}

