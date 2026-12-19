using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Threading;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;

namespace Orbit {
    class Icons {
        [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFactory {
            [PreserveSig]int GetImage(Dim size, int flags, out IntPtr bitmap);
        }
        [StructLayout(LayoutKind.Sequential)] struct Dim {public int x,y;}
        [DllImport("shell32.dll", CharSet=CharSet.Unicode,PreserveSig=true)]
        static extern int SHCreateItemFromParsingName(string path,IntPtr bind,ref Guid id,[MarshalAs(UnmanagedType.Interface)]out IFactory factory);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern uint PrivateExtractIcons(string file,int index,int width,int height,out IntPtr icon,IntPtr ids,uint count,uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
        static BitmapSource ResourceIcon(string path,int index){
            if(string.IsNullOrWhiteSpace(path))return null;
            path=Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
            // Read resources only from a local file. Do not start the target.
            if(path.Length<3||path[1]!=':'||path[2]!='\\'||!File.Exists(path))return null;
            IntPtr handle=IntPtr.Zero;
            try {
                if(PrivateExtractIcons(path,index,128,128,out handle,IntPtr.Zero,1,0)!=1||handle==IntPtr.Zero)return null;
                var bitmap=Imaging.CreateBitmapSourceFromHIcon(handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                bitmap.Freeze();
                return bitmap;
            }finally{if(handle!=IntPtr.Zero)DestroyIcon(handle);}
        }
        static BitmapSource ShortcutIcon(string path){
            object shell=null,shortcut=null;
            try{
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                shortcut=((dynamic)shell).CreateShortcut(path);
                string location=((dynamic)shortcut).IconLocation;
                if(!string.IsNullOrWhiteSpace(location)){
                    int sep=location.LastIndexOf(','),index=0;
                    if(sep>=0&&int.TryParse(location.Substring(sep+1),out index))location=location.Substring(0,sep);
                    var specified=ResourceIcon(location,index);
                    if(specified!=null)return specified;
                }
                string target=((dynamic)shortcut).TargetPath;
                return ProgramIcon(target)??PackagedIcon(target);
            }finally{
                if(shortcut!=null)Marshal.ReleaseComObject(shortcut);
                if(shell!=null)Marshal.ReleaseComObject(shell);
            }
        }
        // Store apps can move to a different version directory after an update.
        // Use the installed application identity for artwork only, never for launching.
        static BitmapSource PackagedIcon(string target){
            const string marker=@"\WindowsApps\";
            if(string.IsNullOrEmpty(target))return null;
            int start=target.IndexOf(marker,StringComparison.OrdinalIgnoreCase);
            if(start<0)return null;
            string[] parts=target.Substring(start+marker.Length).Split('\\')[0].Split('_');
            if(parts.Length!=5||parts[0].Length==0||parts[4].Length==0)return null;
            string family=parts[0]+"_"+parts[4];
            return Extract(@"shell:AppsFolder\"+family+"!App");
        }
        static BitmapSource ProgramIcon(string path){
            if(string.IsNullOrWhiteSpace(path))return null;
            switch(Path.GetExtension(path).ToLowerInvariant()){
                case ".exe": case ".ico": case ".dll": case ".cpl": return ResourceIcon(path,0);
                default:return null;
            }
        }
        static BitmapSource InternetShortcutIcon(string path){
            string icon=null;int index=0;
            using(var r=new StreamReader(path,System.Text.Encoding.Default,true)){
                for(int i=0;i<128;i++){
                    string line=r.ReadLine();
                    if(line==null)break;
                    if(line.StartsWith("IconFile=",StringComparison.OrdinalIgnoreCase))icon=line.Substring(9).Trim();
                    if(line.StartsWith("IconIndex=",StringComparison.OrdinalIgnoreCase))int.TryParse(line.Substring(10),out index);
                }
            }
            return ResourceIcon(icon,index);
        }
        // Windows can return a successful, non-empty generic document bitmap for a
        // copied shortcut. Prefer the embedded artwork before querying that cache.
        internal static BitmapSource ResolveIcon(string file){
            try{
                BitmapSource direct;
                switch(Path.GetExtension(file).ToLowerInvariant()){
                    case ".lnk":direct=ShortcutIcon(file);break;
                    case ".url":direct=InternetShortcutIcon(file);break;
                    default:direct=ProgramIcon(file);break;
                }
                if(direct!=null)return direct;
            }catch(Exception){ /* Fall back to Shell for inaccessible or nonstandard links. */ }
            return Extract(file);
        }
        static BitmapSource Extract(string path) {
            Guid guid=typeof(IFactory).GUID;
            IFactory factory;
            if(SHCreateItemFromParsingName(path,IntPtr.Zero,ref guid,out factory)!=0)return null;
            IntPtr h=IntPtr.Zero;
            try {
                if(factory.GetImage(new Dim{x=96,y=96},4|1,out h)!=0||h==IntPtr.Zero)return null;
                using(var wrapper=System.Drawing.Image.FromHbitmap(h)){
                    var rect=new System.Drawing.Rectangle(0,0,wrapper.Width,wrapper.Height);
                    var raw=wrapper.LockBits(rect,System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                    try{
                        int stride=Math.Abs(raw.Stride);var data=new byte[stride*raw.Height];
                        for(int i=0;i<raw.Height;i++)Marshal.Copy(IntPtr.Add(raw.Scan0,i*raw.Stride),data,i*stride,stride);
                        bool alpha=false;
                        for(int i=3;i<data.Length;i+=4)if(data[i]!=0){alpha=true;break;}
                        var result=BitmapSource.Create(raw.Width,raw.Height,96,96,alpha?PixelFormats.Bgra32:PixelFormats.Bgr32,null,data,stride);
                        result.Freeze();return result;
                    }finally{wrapper.UnlockBits(raw);}
                }
            } finally { if(h!=IntPtr.Zero)DeleteObject(h);Marshal.ReleaseComObject(factory); }
        }
        readonly Dictionary<string,ImageSource> cache=new Dictionary<string,ImageSource>();
        readonly Dictionary<string,List<WeakReference>> pending=new Dictionary<string,List<WeakReference>>();
        readonly BlockingCollection<Action> jobs=new BlockingCollection<Action>();
        public readonly ImageSource Logo=Picture("brand.png"), Sky=Picture("sky.jpg");
        public static BitmapImage Picture(string resource){
            using(var stream=typeof(Icons).Assembly.GetManifestResourceStream(resource)){
                var img=new BitmapImage();
                img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.StreamSource=stream;img.EndInit();img.Freeze();return img;
            }
        }
        public Icons(){
            var thread=new Thread(()=>{foreach(var action in jobs.GetConsumingEnumerable())action();}){IsBackground=true};
            thread.SetApartmentState(ApartmentState.STA);thread.Start();
        }
        public void Bind(Image image,string file) {
            image.Tag=file;
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            ImageSource value;
            if(cache.TryGetValue(file,out value)){image.Source=value;return;}
            image.Source=Logo;
            if(Library.IsWeb(file))return;
            var reference=new WeakReference(image);
            if(pending.ContainsKey(file)){pending[file].Add(reference);return;}
            pending[file]=new List<WeakReference>{reference};
            var dispatcher=image.Dispatcher;
            jobs.Add(()=>{
                ImageSource src=null;
                try{src=ResolveIcon(file);}catch(Exception){}
                if(src==null)src=Logo;
                dispatcher.BeginInvoke(new Action(()=>{
                    if(src!=Logo)cache[file]=src;
                    foreach(var box in pending[file]){
                        var view=box.Target as Image;
                        if(view!=null && file.Equals(view.Tag))view.Source=src;
                    }
                    pending.Remove(file);
                }));
            });
        }
        public void Invalidate(string file)=>cache.Remove(file);
        public bool Ready=>pending.Count==0;
    }
}


