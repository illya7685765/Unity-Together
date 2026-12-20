// Windows GDI+ projection of the paired samples from Tests/Loopback.
// This renders an illustration of the TCP trace. It does not capture an editor window.
using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;

class Replay {
    static Graphics g;
    static int actor;
    static bool editing;
    static float skew;
    const int width=1040,height=466;
    static Color C(int rgb){return Color.FromArgb((rgb>>16)&255,(rgb>>8)&255,rgb&255);}
    static void Box(int c,float x,float y,float w,float h,float r){
        using(var p=new GraphicsPath())using(var brush=new SolidBrush(C(c))){
            float d=2*r;
            p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
            p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);
            p.CloseFigure();g.FillPath(brush,p);
        }
    }
    static void Line(int c,float w,float x,float y,float a,float b){
        using(var p=new Pen(C(c),w)){p.StartCap=p.EndCap=LineCap.Round;g.DrawLine(p,x,y,a,b);}
    }
    static void Dot(int c,float x,float y,float r){
        using(var brush=new SolidBrush(C(c)))g.FillEllipse(brush,x-r,y-r,2*r,2*r);
    }
    static void Label(string value,float x,float y,int px,int color,bool mono=false){
        using(var f=new Font(mono?"Consolas":"Segoe UI Semibold",px,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(C(color)))g.DrawString(value,f,b,x,y,StringFormat.GenericTypographic);
    }
    static void Poly(int fill,int color,float stroke,params PointF[] pts){
        using(var b=new SolidBrush(C(fill)))g.FillPolygon(b,pts);
        if(stroke>0)using(var p=new Pen(C(color),stroke)){p.LineJoin=LineJoin.Round;g.DrawPolygon(p,pts);}
    }
    static PointF P(float x,float y,float z){
        return new PointF(247+x*55-z*skew,220-y*53+z*25+x*skew*.45455f);
    }
    static void Cube(float x,float y,int who){
        bool blue=who==1;
        float l=x-.5f,r=x+.5f,b=y-.5f,t=y+.5f;
        PointF a=P(l,t,-.5f),d=P(l,t,.5f),e=P(r,t,.5f),f=P(r,t,-.5f);
        PointF h=P(l,b,.5f),i=P(r,b,.5f),j=P(r,b,-.5f);
        int rim=blue?0xa0d3ff:0xffdea1;
        Poly(blue?0x3475f4:0xff862b,blue?0x5896ff:0xffab5f,1,d,e,i,h);
        Poly(blue?0x2149b7:0xc64d16,blue?0x5188eb:0xf09245,1,e,f,j,i);
        Poly(blue?0x77b6ff:0xffbf64,rim,1,a,f,e,d);
        if(who==actor){
            using(var p=new Pen(C(editing?0xffffff:rim),editing?2.2f:1.25f)){
                p.LineJoin=LineJoin.Round;
                g.DrawPolygon(p,new[]{a,f,j,i,h,d});
            }
        }
    }
    static void Pointer(float x,float y){
        var state=g.Save();
        var q=P(x+.2f,y,.25f);
        g.TranslateTransform(q.X,q.Y);
        Poly(0xffffff,0x142137,2,new PointF(0,0),new PointF(4,26),new PointF(10,20),new PointF(16,31),
            new PointF(22,28),new PointF(16,17),new PointF(25,16));
        g.Restore(state);
    }
    static void Monitor(int c){
        Box(c,18,17,24,16,3);Box(0x202733,20,19,20,12,1);
        Line(c,2,30,33,30,36);Line(c,2,25,36,35,36);
    }
    static void Grid(){
        var state=g.Save();
        g.SetClip(new Rectangle(1,52,492,270));
        using(var brush=new LinearGradientBrush(new Rectangle(0,51,494,272),C(0x192332),C(0x101725),90f))
            g.FillRectangle(brush,0,51,494,272);
        for(int i=-20;i<=20;i++){
            using(var p=new Pen(C(0x263141),.75f)){
                g.DrawLine(p,P(i,0,-20),P(i,0,20));g.DrawLine(p,P(-20,0,i),P(20,0,i));
            }
        }
        float L=-3.5f,R=3.5f,N=-1.5f,F=1.5f;
        Poly(0x293548,0x4a5c77,1,P(L,0,F),P(R,0,F),P(R,-.19f,F),P(L,-.19f,F));
        Poly(0x1d2637,0x435774,1,P(R,0,F),P(R,0,N),P(R,-.19f,N),P(R,-.19f,F));
        Poly(0x3c495e,0x75869e,1.2f,P(L,0,N),P(R,0,N),P(R,0,F),P(L,0,F));
        using(var p=new Pen(C(0x56667c),.9f)){
            for(float x=L+1;x<R;x++)g.DrawLine(p,P(x,0,N),P(x,0,F));
            for(float z=N+1;z<F;z++)g.DrawLine(p,P(L,0,z),P(R,0,z));
        }
        g.Restore(state);
    }
    static void Shadow(float x,float y){
        var q=P(x,0,0);
        using(var b=new SolidBrush(Color.FromArgb((int)(85/y),9,14,28))){
            var s=g.Save();g.TranslateTransform(q.X+4,q.Y+3);g.RotateTransform(skew*.45f);
            g.FillEllipse(b,-39,-13,81,26);g.Restore(s);
        }
    }
    static void Panel(int side,float[] v){
        var state=g.Save();
        g.TranslateTransform(side==1?18:528,65);
        editing=actor==side;skew=side==1?19:24;
        int c=actor==1?0x78b4ff:0xffb569;
        Box(editing?c:0x3a4659,0,0,494,383,13);
        Box(0x202733,1.4f,1.4f,491.2f,380.2f,12);
        Monitor(side==1?0x78b4ff:0xffb569);
        Label(side==1?"Host":"Guest",55,13,19,0xf2f6ff);
        Dot(editing?c:0x6be2ae,389,26,4);
        Label(editing?"Dragging":"Synced",401,16,15,editing?c:0x6be2ae);
        Grid();
        var i=side==1?2:8;
        float x=v[i],y=v[i+1],a=v[i+3],b=v[i+4];
        Shadow(x,y);Shadow(a,b);
        Cube(x,y,1);Cube(a,b,2);
        float u=actor==1?x:a,w=actor==1?y:b;
        if(editing)Pointer(u,w);
        Box(c,19,345,13,13,3);
        Label(actor==1?"Blue cube":"Orange cube",41,340,17,0xe6edf9);
        for(int j=0;j<3;j++){
            float value=j==0?u:j==1?w:0;
            int left=190+j*99;
            Label("XYZ"[j].ToString(),left,342,17,0x939fb2,true);
            Label(value.ToString("0.00"),left+21,342,17,0xf1f5ff,true);
        }
        g.Restore(state);
    }
    static void Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Directory.CreateDirectory(args[1]);
        foreach(var row in File.ReadLines(args[0]).Skip(1)){
            float[] v=row.Split(',').Select(float.Parse).ToArray();actor=(int)v[1];
            using(var bitmap=new Bitmap(width*2,height*2,PixelFormat.Format24bppRgb)){
                using(g=Graphics.FromImage(bitmap)){
                    g.ScaleTransform(2,2);g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.Clear(C(0x0d1117));
                    Label("Unity Together",20,15,25,0xf5f7fc);
                    Label("TCP loopback   /   Test replay",767,21,15,0x9eabbe,true);
                    Panel(1,v);Panel(2,v);
                }
                bitmap.Save(Path.Combine(args[1],((int)v[0]).ToString("000")+".png"),ImageFormat.Png);
            }
        }
    }
}
