using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Serialization;

namespace Orbit {
    public class Item {
        public string Id, Name, Source;
        // Existing libraries use a single <Group>. Repeat that element for additional memberships.
        [XmlElement("Group")] public List<string> Memberships = new List<string>();
        public string GroupLabel => Memberships.Count==0 ? Library.Other : string.Join("、",Memberships);
        public bool InGroup(string name) => name==Library.Other ? Memberships.Count==0 : Memberships.Contains(name);
        public bool Join(string name){
            if(string.IsNullOrEmpty(name)||name==Library.Other||InGroup(name))return false;
            Memberships.Add(name);
            return true;
        }
        public bool Star;
        public long Last;
        public int Count;
        public bool Website => Library.IsWeb(Source);
        public bool Link => !Website && Library.IsLink(Source);
        public string Kind => Website ? "网站" : Link ? "快捷方式" : Directory.Exists(Source) ? "文件夹" :
            Path.GetExtension(Source).Equals(".exe",StringComparison.OrdinalIgnoreCase) ? "应用程序" : "文件";
        public string Recent => Last == 0 ? "尚未启动" : new DateTime(Last,DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd  HH:mm");
        public string Label => GroupLabel + "  ·  " + Kind;
        public string Key => Library.KeyOf(Source);
    }
    public class Shelf {
        public List<Item> Items = new List<Item>();
        public List<string> Groups = new List<string>();
        public bool ListMode, Tray, HideAfter;
        public bool Hotkey=true;
        public int Sort;
    }
    class Library {
        public const string Other = "未分组";
        // A top-level path is exactly the name used by earlier versions.
        public const string Divider=" › ";
        public static string Parent(string key){
            int at=key.LastIndexOf(Divider,StringComparison.Ordinal);
            return at<0?"":key.Substring(0,at);
        }
        public static string Leaf(string key){
            int at=key.LastIndexOf(Divider,StringComparison.Ordinal);
            return at<0?key:key.Substring(at+Divider.Length);
        }
        public static string Under(string parent,string name)=>parent==""?name:parent+Divider+name;
        public static bool Within(string key,string root)=>key==root||key.StartsWith(root+Divider,StringComparison.Ordinal);
        public IEnumerable<string> Children(string parent)=>Data.Groups.Where(g=>Parent(g)==parent);
        public IEnumerable<string> Ancestors(string key){
            for(string p=Parent(key);p!="";p=Parent(p))yield return p;
        }
        public IEnumerable<string> Tree(string parent=""){
            foreach(var key in Children(parent)){
                yield return key;
                foreach(var child in Tree(key))yield return child;
            }
        }
        public static readonly string[] Defaults = {"工程设计","游戏娱乐","办公学习","开发工具","影音社交","系统工具",Other};
        static readonly string[] Rules = {
            "TIA Portal|EPLAN|AutoCAD|GX Works|PLCSIM|InoTouch|CODESYS|STEP 7|GT Designer|GT Simulator|AutoShop|RobotStudio|西门子|工程|三菱|汇川",
            "Steam|Epic Games|Brotato|游戏|Battlestate|加速器|Xbox|战网|WeGame|Origin|Ubisoft|GOG|KOOK|Watt Toolkit",
            "Office|Excel|Word|PowerPoint|WPS|PDF|网盘|OneNote|学习|Outlook|飞书|钉钉|腾讯会议|笔记",
            "Visual Studio|VS Code|Python|JetBrains|GitHub|PyCharm|IntelliJ|DeepSeek|Codex|Terminal|Android Studio",
            "哔哩|抖音|微信|QQ|音乐|视频|Shotcut|剪映|Spotify|Discord|VLC|Telegram",
            "7-Zip|NVIDIA|Lenovo|联想|mspaint|Utility|MCHOSE|Karing|计算器|记事本|资源管理器|设置|控制面板|Chrome|Edge|Firefox|浏览器|WinRAR"
        };
        public readonly string Root;
        public Shelf Data=new Shelf();
        readonly string db,links;
        static readonly XmlSerializer Serializer=new XmlSerializer(typeof(Shelf));
        public Library(string root) {
            Root=root;db=Path.Combine(root,"library.xml");links=Path.Combine(root,"Links");
        }
        public static bool IsLink(string p){
            string ext=Path.GetExtension(p);
            return ext.Equals(".lnk",StringComparison.OrdinalIgnoreCase)||ext.Equals(".url",StringComparison.OrdinalIgnoreCase);
        }
        public static bool IsWeb(string p){
            Uri u;
            return Uri.TryCreate(p,UriKind.Absolute,out u) && (u.Scheme=="https"||u.Scheme=="http") && !string.IsNullOrWhiteSpace(u.Host);
        }
        public static string KeyOf(string s) => IsWeb(s)? new Uri(s).AbsoluteUri : Path.GetFullPath(s).TrimEnd('\\').ToUpperInvariant();
        public static string Title(string s) {
            if(IsWeb(s))return new Uri(s).Host;
            if(Directory.Exists(s)) return new DirectoryInfo(s).Name;
            string n=Path.GetFileNameWithoutExtension(s);
            return Regex.Replace(n,@"\s*-\s*(快捷方式|Shortcut)$| - 简体中文 \(Simplified Chinese\)$","",RegexOptions.IgnoreCase);
        }
        public string Classify(string name) {
            for(int i=0;i<Rules.Length;i++){
                if(!Regex.IsMatch(name,Rules[i],RegexOptions.IgnoreCase))continue;
                if(Data.Groups.Contains(Defaults[i]))return Defaults[i];
                var found=Data.Groups.Where(g=>Leaf(g)==Defaults[i]).Take(2).ToList();
                if(found.Count==1)return found[0];
            }
            return Other;
        }
        public static IEnumerable<string> FindLinks(bool menu) {
            var folders=menu? new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms}:
                new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory};
            var todo=new Stack<string>(folders.Select(f=>Environment.GetFolderPath(f)));
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while(todo.Count>0){
                string dir=todo.Pop();
                if(string.IsNullOrEmpty(dir)||!seen.Add(dir))continue;
                string[] fs;
                try {
                    fs=Directory.GetFiles(dir);
                    if(menu)foreach(string child in Directory.GetDirectories(dir))
                        if((File.GetAttributes(child)&FileAttributes.ReparsePoint)==0)todo.Push(child);
                } catch(IOException){continue;} catch(UnauthorizedAccessException){continue;}
                foreach(string f in fs)if(IsLink(f) && !Path.GetFileName(f).Equals("星港启动器.lnk",StringComparison.OrdinalIgnoreCase))yield return f;
            }
        }
        public static int Priority(string name) {
            var pinned=new[]{"Steam","TIA Portal V21","微信","Google Chrome","Visual Studio Code","Excel","Word","QQ","AutoCAD 2020","Epic Games Launcher","PowerPoint","GX Works3"};
            int n=Array.FindIndex(pinned,p=>string.Equals(p,name,StringComparison.OrdinalIgnoreCase));
            return n<0?100:n;
        }
        public string Resolve(Item item) => item.Link ? Path.Combine(links,item.Id+Path.GetExtension(item.Source)) : item.Source;
        public void Open(List<string> errors) {
            Directory.CreateDirectory(links);
            if(File.Exists(db)){
                try { Data=Read(db); }
                catch(InvalidOperationException){
                    Data=Read(db+".bak");
                    File.Copy(db,db+".invalid-"+DateTime.UtcNow.Ticks);
                    errors.Add("资料库读取失败，已恢复上一版备份。");
                }
                return;
            }
            Data.Groups.AddRange(Defaults);
            Import(FindLinks(false).OrderBy(s=>Priority(Title(s))).ThenBy(s=>s),null,errors);
            if(Data.Items.Count==0){
                string sys=Environment.SystemDirectory;
                foreach(var pair in new[]{new[]{"记事本","notepad.exe"},new[]{"计算器","calc.exe"},new[]{"画图","mspaint.exe"}}){
                    var file=Path.Combine(sys,pair[1]);
                    if(File.Exists(file))Import(new[]{file},"系统工具",errors,pair[0]);
                }
            }
            Save();
        }
        Shelf Read(string file){
            using(var stream=File.OpenRead(file)){
                var shelf=(Shelf)Serializer.Deserialize(stream);
                foreach(var item in shelf.Items)
                    item.Memberships=item.Memberships.Where(g=>g!=Other&&shelf.Groups.Contains(g)).Distinct().ToList();
                return shelf;
            }
        }
        public string CreateGroup(string parent,string name){
            if(parent==Other||(parent!=""&&!Data.Groups.Contains(parent)))return "请选择有效的上级分组";
            string key=Under(parent,name);
            if(Data.Groups.Contains(key))return "这里已经有同名分组";
            Data.Groups.Insert(Data.Groups.Count-1,key);
            return null;
        }
        // Rename or move an entire branch. Deleting a parent promotes its children.
        // Validate the full mapping before changing any membership.
        public string ChangeGroup(string old,string destination){
            if(!Data.Groups.Contains(old)||old==Other)return "无法修改该分组";
            if(destination==old)return null;
            if(destination!=null){
                string p=Parent(destination);
                if(Within(p,old))return "不能把分组移到自身或自己的子组中";
                if(p==Other||(p!=""&&!Data.Groups.Contains(p)))return "请选择有效的上级分组";
            }
            var map=new Dictionary<string,string>();
            foreach(string key in Data.Groups.Where(g=>Within(g,old))){
                if(destination!=null)map[key]=destination+key.Substring(old.Length);
                else map[key]=key==old?null:Under(Parent(old),key.Substring(old.Length+Divider.Length));
            }
            string[] names=Data.Groups.Select(g=>map.ContainsKey(g)?map[g]:g).Where(g=>g!=null).ToArray();
            if(names.Distinct().Count()!=names.Length)return "上级目录有同名分组，请先重命名或移动同名分组。";
            Data.Groups=names.ToList();
            foreach(var item in Data.Items)
                item.Memberships=item.Memberships.Select(g=>map.ContainsKey(g)?map[g]:g).Where(g=>g!=null).Distinct().ToList();
            return null;
        }
        public void Save(){
            string temp=db+".new";
            using(var stream=File.Create(temp)){
                Serializer.Serialize(stream,Data);
                stream.Flush(true);
            }
            if(File.Exists(db))File.Replace(temp,db,db+".bak");
            else File.Move(temp,db);
        }
        public int Import(IEnumerable<string> sources,string group,List<string> errors,string name=null) {
            int n=0;
            var existing=Data.Items.GroupBy(x=>x.Key).ToDictionary(g=>g.Key,g=>g.First());
            foreach(var s in sources) {
                try {
                    string key=KeyOf(s);
                    if(existing.TryGetValue(key,out Item found)){
                        if(found.Join(group))n++;
                        continue;
                    }
                    if(!IsWeb(s) && !Directory.Exists(s) && !File.Exists(s))throw new IOException("找不到文件或文件夹");
                    var obj=new Item{Id=Guid.NewGuid().ToString("N"),Name=name??Title(s),Source=s};
                    obj.Join(group??Classify(obj.Name));
                    if(obj.Link) File.Copy(s,Resolve(obj));
                    existing.Add(key,obj);Data.Items.Add(obj);n++;
                }catch(Exception ex){errors.Add(s+"  "+ex.Message);}
            }
            return n;
        }
        public void Launch(Item obj) {
            string target=Resolve(obj);
            var start=new ProcessStartInfo(target){UseShellExecute=true};
            if(!obj.Website){
                if(!File.Exists(target)&&!Directory.Exists(target))throw new FileNotFoundException("目标已被移动或删除。请从库中移除后重新添加。\n"+target);
                if(!obj.Link&&!Directory.Exists(target))start.WorkingDirectory=Path.GetDirectoryName(target);
            }
            using(Process p=Process.Start(start)){}
            obj.Count++;obj.Last=DateTime.UtcNow.Ticks;
        }
        public IEnumerable<Item> Results(string page,string q) {
            IEnumerable<Item> items=Data.Items;
            if(page=="*")items=items.Where(x=>x.Star);
            else if(page=="@")items=items.Where(x=>x.Last!=0);
            else if(page!="")items=items.Where(x=>x.InGroup(page));
            if(q!="")items=items.Where(x=>x.Name.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0||x.GroupLabel.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0);
            switch(page=="@"?2:Data.Sort) {
                case 1:return items.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase);
                case 2:return items.OrderByDescending(x=>x.Last);
                case 3:return items.OrderByDescending(x=>x.Count).ThenByDescending(x=>x.Last);
                case 4:return items.Reverse();
                default:return items;
            }
        }
    }
}
