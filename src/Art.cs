using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

// Draw the artwork at build time. Coordinates below are in a 1200 x 300 landscape.
class Art {
    static Random rng = new Random(9912);
    static double Rand() => rng.NextDouble();
    static int Byte(double v) => Math.Min(255,Math.Max(0,(int)v));
    static Color RGB(double r,double g,double b) => Color.FromArgb(Byte(r),Byte(g),Byte(b));
    static double Sq(double x)=>x*x;
    static double Noise(double x) => .42*Math.Sin(x)+.30*Math.Cos(1.82*x)+.16*Math.Sin(4.2*x)+.12*Math.Cos(8.73*x);
    static PointF P(double x,double y) => new PointF((float)x,(float)y);
    static void Main() {
        using(var b=new Bitmap(2400,600)){
            for(int j=0;j<b.Height;j++) for(int i=0;i<b.Width;i++) {
                double x=i*.5,y=j*.5,dx=x-830,dy=y-123,d=Math.Sqrt(dx*dx+dy*dy),h=y/300;
                double dawn=Math.Exp(-Sq((x-847)/245)-Sq((y-187)/89));
                double cloud=Math.Max(0,Noise(x/127+y/37+Noise(y/14+x/160)*.47)+.5*Noise(y/10+x/80));
                double dust=(.36+cloud)*Math.Exp(-Sq((y-183+.24*(x-730))/91)-Sq((x-825)/335));
                double light=Math.Exp(-Math.Abs(d-93)/12)*.53 + Math.Exp(-Math.Abs(d-93)/55)*.48;
                double r=12+56*h+117*dawn+31*dust+64*light;
                double g=21+91*h+57*dawn+33*dust+61*light;
                double bl=55+131*h+36*dawn+66*dust+53*light;
                if(d<93) {
                    double z=Math.Sqrt(1-Sq(d/93)), t=dy+dx*.32+2*Noise(x/30+y/22)+z*13;
                    double rim=Math.Pow(d/93,7)*(.52+.49*(dx+dy)/132)+.32*Math.Pow(d/93,2);
                    double band=(Noise(t/6)+.6*Noise(t/.95)+.3*Noise(t/.36))*rim;
                    double edge=Math.Exp((d-93)/1.45);
                    r=30+110*rim+15*band+120*edge;
                    g=41+88*rim+16*band+136*edge;
                    bl=100+110*rim+17*band+100*edge;
                }
                double grain=Rand()*4-2;
                b.SetPixel(i,j,RGB(r+grain,g+grain,bl+grain));
            }
            using(var g=Graphics.FromImage(b)){
                g.ScaleTransform(2,2);g.SmoothingMode=SmoothingMode.AntiAlias;
                for(int i=0;i<1250;i++){
                    double x=Rand()*1200,y=Rand()*210;
                    if(Sq(x-830)+Sq(y-123)<94*94)continue;
                    float size=(float)(.35+Math.Pow(Rand(),6)*1.6);
                    using(var brush=new SolidBrush(Color.FromArgb(60+(int)(Rand()*175),218,232,255)))
                        g.FillEllipse(brush,(float)x,(float)y,size,size);
                    if(i%66==1) {
                        using(var p=new Pen(Color.FromArgb(145,180,215,255),.65f)) {
                            g.DrawLine(p,P(x-3,y),P(x+3,y));g.DrawLine(p,P(x,y-3),P(x,y+3));
                        }
                    }
                }
                for(int i=0;i<4;i++){
                    int x=new[]{577,987,668,1060}[i],y=new[]{98,76,42,101}[i],len=new[]{96,139,52,64}[i];
                    using(var grad=new LinearGradientBrush(P(x,y),P(x+len,y-len*.32),Color.FromArgb(225,205,235,255),Color.Transparent))
                        g.FillPolygon(grad,new[]{P(x,y),P(x+len,y-len*.32),P(x+2,y+1.3)});
                }
                // Narrow orbital rings, with a gap on the far side of the planet.
                g.TranslateTransform(830,123);g.RotateTransform(-14);
                for (int k=0;k<36;k++) {
                    float a=164+k*.94f;
                    using(var pen=new Pen(Color.FromArgb(k%8==0?155:16+(int)(Rand()*44),246,220,255),k%8==0?.9f:.6f)){
                        g.DrawArc(pen,-a,-a*.115f,2*a,.23f*a,-11,202);
                    }
                }
                g.ResetTransform();g.ScaleTransform(2,2);
                using(var haze=new LinearGradientBrush(new Rectangle(0,96,1200,125),Color.FromArgb(0,255,197,184),Color.FromArgb(245,255,178,138),90f))
                    g.FillRectangle(haze,0,97,1200,123);
                int[] heights={193,208,222,239,263,286};
                string[] shades={"#9D7EB8","#665EAA","#424B95","#263972","#152651","#0C1836"};
                for(int l=0;l<6;l++) {
                    var line=new PointF[1203];double off=Rand()*100;
                    for(int x=0;x<=1200;x++){
                        double y=heights[l]-Math.Abs(x-827)*(.13+.027*l)+ (14+2*l)*Noise(off+x/40.0)+6*Noise(x/8.0+off)+Rand()*2;
                        if(l==4 && x>948 && x<1056)y=Math.Min(y,192+Sq((x-997)/11)+Rand()*2);
                        line[x]=P(x,y);
                    }
                    line[1201]=P(1200,310);line[1202]=P(0,310);
                    using(var brush=new SolidBrush(ColorTranslator.FromHtml(shades[l])))g.FillPolygon(brush,line);
                    if(l==1) {
                        using(var sea=new LinearGradientBrush(new Rectangle(0,210,1200,91),Color.FromArgb(193,159,203),Color.FromArgb(61,91,167),90f))
                            g.FillRectangle(sea,0,211,1200,90);
                        for(int t=0;t<330;t++){
                            double y=Rand()*80, x=827+(Rand()-.5)*(58+2.5*y);
                            using(var pen=new Pen(Color.FromArgb(40+(int)(Rand()*160),255,213,185),.5f))g.DrawLine(pen,P(x,211+y),P(x+12*Rand(),211+y));
                        }
                    }
                    if(l==4){
                        using(var brush=new SolidBrush(Color.FromArgb(20,32,75))){
                            g.FillRectangle(brush,979,182,31,14);g.FillRectangle(brush,987,161,10,25);
                            g.FillRectangle(brush,983,160,18,6);g.FillRectangle(brush,991,129,1,31);
                            g.FillRectangle(brush,989,151,5,12);g.FillRectangle(brush,1005,159,1,29);
                            g.FillRectangle(Brushes.LightSalmon,984,161,12,2);
                            g.FillEllipse(Brushes.LightSalmon,990,129,2.5f,2.5f);
                        }
                    }
                }
                using(var shade=new LinearGradientBrush(new Rectangle(0,0,1201,300),Color.Black,Color.Transparent,0f)){
                    shade.InterpolationColors=new ColorBlend{Positions=new[]{0f,.25f,.58f,1f},Colors=new[]{Color.FromArgb(255,19,32,61),Color.FromArgb(233,22,36,70),Color.FromArgb(9,18,27,47),Color.FromArgb(16,12,22,40)}};
                    g.FillRectangle(shade,0,0,1200,300);
                }
            }
            b.Save("sky.jpg",ImageCodecInfo.GetImageEncoders().First(a=>a.MimeType=="image/jpeg"),new EncoderParameters{Param=new[]{new EncoderParameter(Encoder.Quality,94L)}});
        }
        using(var b=new Bitmap(256,256))
        using(var g=Graphics.FromImage(b)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(128,128);g.RotateTransform(-31);
            using(var grad=new LinearGradientBrush(P(0,-94),P(0,94),Color.FromArgb(104,219,255),Color.FromArgb(72,87,255)))
                g.FillEllipse(grad,-90,-90,180,180);
            using(var pen=new Pen(Color.FromArgb(22,36,88),18))g.DrawArc(pen,-133,-42,266,84,43,94);
            using(var pen=new Pen(Color.FromArgb(189,240,255),14))g.DrawArc(pen,-133,-37,266,74,-12,204);
            g.FillEllipse(Brushes.White,78,-53,25,25);
            b.Save("brand.png",ImageFormat.Png);
            var bytes=File.ReadAllBytes("brand.png");
            using(var w=new BinaryWriter(File.Create("brand.ico"))){
                w.Write(new byte[]{0,0,1,0,1,0,0,0,0,0,1,0,32,0}); w.Write(bytes.Length); w.Write(22); w.Write(bytes);
            }
        }
    }
}

