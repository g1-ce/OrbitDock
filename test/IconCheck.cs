using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Runtime.InteropServices;
using System.Windows.Interop;
class IconCheck {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern uint PrivateExtractIcons(string file,int index,int w,int h,out IntPtr icon,IntPtr ids,uint count,uint flags);
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
    static BitmapSource Direct(string file,int index){
        if(!File.Exists(file))return null;
        IntPtr h;
        if(PrivateExtractIcons(file,index,96,96,out h,IntPtr.Zero,1,0)!=1||h==IntPtr.Zero)return null;
        try{return Imaging.CreateBitmapSourceFromHIcon(h,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());}
        finally{DestroyIcon(h);}
    }
    [STAThread]static void Main(string[] args){
        var a=Assembly.Load(File.ReadAllBytes(args[0]));
        var icons=a.GetType("Orbit.Icons");
        var flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
        var extract=icons.GetMethod("Extract",flags);
        var fixedIcon=icons.GetMethod("ResolveIcon",flags);
        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrbitDock");
        var xml=new XmlDocument();xml.Load(Path.Combine(dir,"library.xml"));
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        var items=xml.SelectNodes("//Items/Item");
        int rows=(items.Count+2)/3;
        var visual=new DrawingVisual();
        int width=1071,height=rows*56+30;
        using(var g=visual.RenderOpen()){
            g.DrawRectangle(new SolidColorBrush(Color.FromRgb(27,35,51)),null,new Rect(0,0,width,height));
            Action<string,int,int> label=(s,x,y)=>g.DrawText(new FormattedText(s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Microsoft YaHei UI"),12,Brushes.White,1){MaxTextWidth=114,MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis},new Point(x,y));
            for(int j=0;j<3;j++){
                int col=j*357;label("快捷方式",col+4,5);label("副本",col+123,5);label("目标",col+179,5);label("指定",col+235,5);label("新版",col+291,5);
            }
            for(int i=0;i<items.Count;i++){
                var node=items[i];
                string source=node["Source"].InnerText,name=node["Name"].InnerText;
                string ext=Path.GetExtension(source);
                string file=ext==".lnk"||ext==".url"?Path.Combine(dir,"Links",node["Id"].InnerText+ext):source;
                int x=i/rows*357+4,y=i%rows*56+28;
                label(name,x,y+12);
                Action<int,BitmapSource> draw=(n,b)=>{if(b!=null)g.DrawImage(b,new Rect(x+117+n*56,y,42,42));};
                try{
                    draw(0,(BitmapSource)extract.Invoke(null,new object[]{file}));
                    if(ext==".lnk"&&File.Exists(file)){
                        dynamic shortcut=shell.CreateShortcut(file);
                        string target=shortcut.TargetPath,info=shortcut.IconLocation;
                        draw(1,Direct(target,0));
                        int index=info.LastIndexOf(',');
                        if(index>0)draw(2,Direct(Environment.ExpandEnvironmentVariables(info.Substring(0,index).Trim('"')),int.Parse(info.Substring(index+1))));
                        Marshal.FinalReleaseComObject(shortcut);
                    }
                    if(fixedIcon!=null)draw(3,(BitmapSource)fixedIcon.Invoke(null,new object[]{file}));
                }catch(Exception ex){Console.WriteLine(name+" "+ex.GetBaseException().Message);}
            }
        }
        var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bmp.Render(visual);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(args[1]))png.Save(f);
    }
}
