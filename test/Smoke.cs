using System;
using System.Linq;
using System.Text;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Controls.Primitives;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;

namespace Orbit {
    class Smoke {
        static void Test(bool ok,string msg){
            if(!ok)throw new Exception("FAIL "+msg);
            Console.WriteLine("PASS "+msg);
        }
        static void Pump(){
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
        }
        static void Render(Launcher ui,string fn)=>Capture(ui.win,fn);
        static void Capture(FrameworkElement win,string fn){
            for(int i=0;i<3;i++){Pump();win.UpdateLayout();}
            var bmp=new RenderTargetBitmap((int)win.ActualWidth,(int)win.ActualHeight,96,96,PixelFormats.Pbgra32);
            bmp.Render(win);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using(var stream=File.Create(fn))png.Save(stream);
        }
        static void Click(Button b) {b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();}
        static bool SameIcon(BitmapSource a,BitmapSource b){
            if(a==null||b==null||!a.IsFrozen||!b.IsFrozen||a.PixelWidth!=b.PixelWidth||a.PixelHeight!=b.PixelHeight)return false;
            int stride=a.PixelWidth*4;
            var first=new byte[stride*a.PixelHeight];var second=new byte[first.Length];
            a.CopyPixels(first,stride,0);b.CopyPixels(second,stride,0);
            return first.SequenceEqual(second);
        }
        static IEnumerable<T> Children<T>(DependencyObject parent) where T:DependencyObject {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
                var c=VisualTreeHelper.GetChild(parent,i);
                if(c is T t)yield return t;
                foreach(var sub in Children<T>(c))yield return sub;
            }
        }
        static void Modal(Launcher ui,Action open,string label,Action<Window> run=null){
            bool visited=false;
            ui.win.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                var dialog=Application.Current.Windows.OfType<Window>().FirstOrDefault(t=>t.Owner==ui.win);
                if(dialog==null)return;
                visited=true;
                try{
                    if(run!=null)run(dialog);
                    if(dialog.IsVisible)Capture(dialog,label+".png");
                } finally{if(dialog.IsVisible)dialog.Close();}
            }));
            open();
            Test(visited,label);
        }
        [STAThread]static int Main(string[] args){
            if(args.Length==2&&args[0]=="--probe"){
                File.WriteAllText("probe-result.txt",args[1]);return 0;
            }
            try{Run();return 0;}catch(Exception ex){Console.WriteLine(ex);return 1;}
        }
        static void Run(){
            var application=new Application();
            string root=Path.GetFullPath("fixture-"+Guid.NewGuid().ToString("N"));
            Console.WriteLine(root);
            var ui=new Launcher();
            ui.Init(root,true);
            var win=ui.win;
            win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-14000;win.Top=-12000;win.ShowInTaskbar=false;win.ShowActivated=false;
            win.Show();
            var lib=ui.lib;
            Console.WriteLine("Imported "+lib.Data.Items.Count);
            Test(lib.Data.Items.Count>0,"initial import");
            var errors=new List<string>();
            Test(lib.Import(Library.FindLinks(false),null,errors)==0,"deduplicate");
            var sw=Stopwatch.StartNew();
            while(!ui.icons.Ready && sw.ElapsedMilliseconds<15000){Pump();Thread.Sleep(40);}
            Console.WriteLine("Icon time "+sw.ElapsedMilliseconds);
            Render(ui,"home.png");
            Test(ui.Get<Image>("HeroIcon").Source!=ui.icons.Logo,"shell icon");
            var input=ui.Get<TextBox>("Search");
            var sample=lib.Data.Items[0];
            input.Text=sample.Name.ToLowerInvariant();Pump();
            Test(ui.Get<WrapPanel>("Cards").Children.Count>=1,"search");
            input.Clear();Pump();Click(ui.Get<Button>("Star"));Test(sample.Star,"favorite");
            Click(ui.Get<Button>("Next"));Test(ui.Get<TextBlock>("HeroName").Text!=sample.Name,"carousel");
            Click(ui.Get<Button>("Rows"));
            win.Width=860;win.Height=590;Render(ui,"list.png");
            Click(ui.Get<Button>("Tiles"));Render(ui,"compact.png");
            Modal(ui,()=>Click(ui.Get<Button>("Settings")),"settings");
            Modal(ui,()=>Click(ui.Get<Button>("Import")),"batch",w=>Click(Children<Button>(w).First(b=>b.Content as string=="开始菜单")));
            Modal(ui,()=>Click(ui.Get<Button>("NewGroup")),"group");
            Click(ui.Get<Button>("Add"));
            var popup=(Popup)typeof(Launcher).GetField("popup",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(ui);
            Test(popup.IsOpen,"add menu");
            Capture((FrameworkElement)popup.Child,"add.png");
            var web=Children<Button>(popup.Child).ElementAt(2);
            Modal(ui,()=>Click(web),"web");
            int originalCount=lib.Data.Items.Count;
            var originalGroup=sample.Memberships.FirstOrDefault();
            if(originalGroup==null){sample.Join("工程设计");originalGroup="工程设计";}
            string target="PLC";
            lib.Data.Groups.Insert(lib.Data.Groups.Count-1,target);
            Click(ui.Get<Button>("Tiles"));
            var nav=ui.Get<StackPanel>("GroupNav");
            Click((Button)nav.Children[lib.Data.Groups.IndexOf(target)]);
            Test(ui.Get<Button>("FromLibrary").IsVisible,"group add button");
            Render(ui,"empty-group.png");
            Modal(ui,()=>Click(ui.Get<Button>("FromLibrary")),"library-picker",w=>{
                Capture(w,"library-picker.png");
                var box=Children<CheckBox>(w).First(c=>c.ToolTip.ToString().EndsWith("\n"+sample.Source));
                box.IsChecked=true;box.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Click(Children<Button>(w).Single(b=>b.IsDefault));
            });
            Test(lib.Results(target,"").Single()==sample&&lib.Results(originalGroup,"").Contains(sample),"keep previous group");
            Test(lib.Results("",target).Contains(sample)&&lib.Results("","").Count()==originalCount,"search additional group and total");
            Test(lib.Import(new[]{sample.Source},target,errors)==0&&lib.Import(new[]{sample.Source},null,errors)==0,"same group and global dedup");
            var stored=new Library(root);stored.Open(errors);
            Test(stored.Data.Items[0].InGroup(target)&&stored.Data.Items[0].InGroup(originalGroup)&&stored.Data.Items[0].Star,"multiple memberships survive restart");
            stored.ChangeGroup(target,"PLC2");
            Test(stored.Data.Items[0].InGroup("PLC2")&&stored.Data.Items[0].InGroup(originalGroup),"rename secondary group");
            stored.ChangeGroup("PLC2",null);
            Test(!stored.Data.Items[0].InGroup("PLC2")&&stored.Data.Items[0].InGroup(originalGroup),"delete secondary group");
            stored.ChangeGroup(originalGroup,null);
            Test(stored.Data.Items[0].InGroup(Library.Other),"ungroup last membership");
            Modal(ui,()=>Click(ui.Get<Button>("FromLibrary")),"filtered-picker",w=>{
                Test(!Children<CheckBox>(w).Any(c=>c.ToolTip.ToString().EndsWith("\n"+sample.Source)),"picker hides existing member");
            });
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            Modal(ui,()=>typeof(Launcher).GetMethod("Edit",flags).Invoke(ui,new object[]{sample}),"edit",w=>{
                Test(Children<CheckBox>(w).Count(c=>c.IsChecked==true)==2,"edit displays both groups");
                Capture(w,"edit.png");
                Children<CheckBox>(w).First(c=>c.IsChecked!=true).IsChecked=true;
                Click(Children<Button>(w).Single(b=>b.IsDefault));
            });
            Test(sample.Memberships.Count==3,"edit adds membership");
            Func<Item,Popup> showMenu=item=>{
                typeof(Launcher).GetMethod("ItemMenu",flags).Invoke(ui,new object[]{item,ui.Get<Button>("Add")});Pump();
                return (Popup)typeof(Launcher).GetField("popup",flags).GetValue(ui);
            };
            Func<Popup,string,Button> menuButton=(menu,label)=>Children<Button>(menu.Child).SingleOrDefault(b=>Children<TextBlock>(b).Any(t=>t.Text==label));
            Click(menuButton(showMenu(sample),"移出「PLC」"));
            Test(!sample.InGroup(target)&&sample.InGroup(originalGroup)&&sample.Memberships.Count==2&&sample.Star,"remove only from current group");
            var qq=lib.Data.Items.FirstOrDefault(x=>x.Name=="QQ游戏");
            if(qq==null){
                lib.Import(new[]{"https://example.org/game"},"游戏娱乐",errors,"QQ游戏");
                qq=lib.Data.Items.Last();
            }
            qq.Star=true;qq.Count=9;qq.Last=DateTime.UtcNow.AddHours(-1).Ticks;
            const string fullRemoval="从应用库及所有分组移除";
            foreach(string group in new[]{"办公学习","游戏娱乐"}){
                string other=group=="游戏娱乐"?"办公学习":"游戏娱乐";
                qq.Join(group);qq.Join(other);lib.Save();
                Click((Button)nav.Children[lib.Data.Groups.IndexOf(group)]);
                if(group=="游戏娱乐"){input.Text="QQ游戏";Pump();}
                var menu=showMenu(qq);
                Test(menuButton(menu,fullRemoval)==null && menuButton(menu,"从库中移除")==null,"no global delete in "+group);
                Click(menuButton(menu,"移出「"+group+"」"));
                var reload=new Library(root);reload.Open(errors);
                var retained=reload.Results(other,"").Single(x=>x.Id==qq.Id);
                Test(input.Text==""&&!reload.Results(group,"").Any(x=>x.Id==qq.Id)&&retained.Memberships.Count==1&&
                    retained.Count==9&&retained.Last==qq.Last&&retained.Star&&reload.Results("","").Count(x=>x.Id==qq.Id)==1,
                    "QQ游戏 survives restart in "+other+" after removal from "+group);
            }
            var mainNav=ui.Get<StackPanel>("MainNav");
            Click((Button)mainNav.Children[0]);
            var globalMenu=showMenu(qq);
            Test(menuButton(globalMenu,fullRemoval)!=null,"explicit full removal in all apps");globalMenu.IsOpen=false;
            input.Text="QQ游戏";Pump();
            var searchMenu=showMenu(qq);
            Test(menuButton(searchMenu,fullRemoval)==null,"no global delete in search");searchMenu.IsOpen=false;input.Clear();
            Click((Button)nav.Children[lib.Data.Groups.IndexOf("办公学习")]);
            Click(menuButton(showMenu(qq),"移出「办公学习」"));
            Test(lib.Results(Library.Other,"").Contains(qq)&&lib.Results("*","").Contains(qq),"last membership keeps item in library");
            string filename=Path.Combine(root,"启动测试 文件.txt");File.WriteAllText(filename,"test");
            Test(lib.Import(new[]{root,filename,"https://example.org/abc","https://example.org/ABC"},null,errors)==4,"folder, file and web");
            Test(!Library.IsWeb("file:///c:/abc")&&!Library.IsWeb("javascript:msg"),"web protocol filter");
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            string shortcut=Path.Combine(root,"带空格 测试.lnk");
            dynamic link=shell.CreateShortcut(shortcut);
            link.TargetPath=typeof(Smoke).Assembly.Location;link.Arguments="--probe \"hello world\"";link.WorkingDirectory=root;
            link.WindowStyle=7;link.Save();
            var embedded=Icons.ResolveIcon(typeof(Smoke).Assembly.Location);
            Test(SameIcon(embedded,Icons.ResolveIcon(shortcut)),"read icon directly from shortcut target");
            string alternate=Path.Combine(Environment.SystemDirectory,"notepad.exe");
            if(File.Exists(alternate)){
                link.IconLocation=alternate+",0";link.Save();
                Test(SameIcon(Icons.ResolveIcon(alternate),Icons.ResolveIcon(shortcut)),"honor custom shortcut icon");
            }
            link.IconLocation=Path.Combine(root,"missing.ico")+",0";link.Save();
            Test(SameIcon(embedded,Icons.ResolveIcon(shortcut)),"missing custom icon falls back to target");
            string url=Path.Combine(root,"custom.url");
            File.WriteAllText(url,"[InternetShortcut]\r\nURL=https://example.org\r\nIconFile="+typeof(Smoke).Assembly.Location+"\r\nIconIndex=0\r\n",Encoding.Unicode);
            Test(SameIcon(embedded,Icons.ResolveIcon(url)),"read Internet shortcut icon without opening URL");
            File.Delete(url);
            Test(lib.Import(new[]{shortcut},null,errors)==1,"add shortcut");
            File.Move(shortcut,shortcut+".moved");
            var probe=lib.Data.Items.Last();
            Test(SameIcon(embedded,Icons.ResolveIcon(lib.Resolve(probe))),"copied shortcut survives original removal with correct icon");
            Test(lib.Import(new[]{shortcut},target,errors)==1&&probe.InGroup(target),"reuse stored shortcut when original is gone");
            lib.Launch(probe);
            string marker=Path.Combine(root,"probe-result.txt");
            for(int i=0;i<100&&!File.Exists(marker);i++)Thread.Sleep(50);
            Test(File.Exists(marker)&&File.ReadAllText(marker)=="hello world","launch copy after original moved, arguments and working directory");
            Test(lib.Results("@","").First()==probe&&probe.Count==1,"history");
            lib.Save();
            var db=new Library(root);db.Open(errors);
            Test(db.Data.Items.Last().Count==1&&db.Data.Items[0].Star,"restart persistence");
            File.Move(filename,filename+".moved");
            try{lib.Launch(lib.Data.Items.First(x=>x.Source==filename));throw new Exception("Missing file accepted");}catch(FileNotFoundException){Console.WriteLine("PASS missing target");}
            Test(errors.Count==0,"no import errors");
            string legacy=Path.Combine(root,"legacy");
            Directory.CreateDirectory(legacy);
            File.WriteAllText(Path.Combine(legacy,"library.xml"),"<Shelf><Items><Item><Id>old</Id><Name>Example</Name><Source>https://example.org</Source><Group>PLC</Group><Count>42</Count><Star>true</Star></Item><Item><Id>old2</Id><Name>Example2</Name><Source>https://example.net</Source><Group>未分组</Group></Item></Items><Groups><string>PLC</string><string>未分组</string></Groups></Shelf>");
            var previous=new Library(legacy);previous.Open(errors);
            Test(previous.Results("PLC","").Single().Count==42&&previous.Data.Items[0].Star&&previous.Results(Library.Other,"").Single().Id=="old2","legacy single group and ungrouped");
            win.Width=1170;win.Height=780;Pump();
            const string engineering="工程设计",portal="工程设计 › 博图",simulation="工程设计 › 博图 › 仿真工具";
            if(sample.Name=="Steam")sample.Memberships.Remove(engineering);
            Func<string,Button> navButton=key=>nav.Children.OfType<Button>().FirstOrDefault(b=>(string)b.Tag==key);
            var tiles=ui.Get<WrapPanel>("Folders");
            Func<string,Button> folder=key=>tiles.Children.OfType<Button>().Single(b=>(string)b.Tag==key);
            Action<string> createChild=name=>Modal(ui,()=>Click(folder(null)),"create "+name,w=>{
                Children<TextBox>(w).Single().Text=name;
                Click(Children<Button>(w).Single(b=>b.IsDefault));
            });
            Click(navButton(engineering));
            createChild("博图");createChild("三菱");createChild("电气制图");
            Test(navButton(portal)!=null&&folder(portal).IsVisible,"tree and folder icons visible together");
            Test(lib.CreateGroup(engineering,"博图")!=null,"reject sibling duplicates");
            Test(lib.CreateGroup("办公学习","博图")==null,"allow same name under other parent");
            Click(navButton(engineering));
            Test(navButton(portal)==null&&folder(portal).IsVisible,"collapse keeps main pane");
            Click(navButton(engineering));
            Test(navButton(portal)!=null,"expand on second click");
            Click(folder(portal));createChild("仿真工具");
            Test(folder(simulation).IsVisible&&navButton(simulation)!=null,"third level");
            var appEntry=lib.Data.Items.FirstOrDefault(i=>i.Name.Contains("TIA Portal"))??sample;
            Modal(ui,()=>Click(ui.Get<Button>("FromLibrary")),"attach application in nested group",w=>{
                var box=Children<CheckBox>(w).First(c=>c.ToolTip.ToString().EndsWith("\n"+appEntry.Source));
                box.IsChecked=true;box.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Click(Children<Button>(w).Single(b=>b.IsDefault));
            });
            Test(appEntry.InGroup(portal)&&lib.Results(portal,"").Contains(appEntry),"child application");
            foreach(var item in lib.Data.Items){
                if(item.Name.Contains("PLCSIM"))item.Join(simulation);
                if(item.Name.Contains("GT ")||item.Name.Contains("GX "))item.Join("工程设计 › 三菱");
                if(item.Name.Contains("EPLAN")||item.Name.Contains("AutoCAD"))item.Join("工程设计 › 电气制图");
            }
            appEntry.Join(simulation);lib.Save();
            Click(folder(simulation));
            Test(ui.Get<WrapPanel>("Cards").Children.Count>0,"grandchild apps");
            Click(ui.Get<Button>("Up"));
            Test(folder(simulation).IsVisible,"back one level");
            ui.Get<Border>("Toast").Visibility=Visibility.Collapsed;
            Render(ui,"child.png");
            Click(ui.Get<WrapPanel>("Trail").Children.OfType<Button>().First());
            Test(folder(portal).IsVisible,"breadcrumb navigation");
            Render(ui,"tree.png");
            win.Width=800;win.Height=570;Click(ui.Get<Button>("Rows"));Render(ui,"tree-small.png");
            Click(folder(portal));
            Test(folder(simulation).IsVisible,"list-mode folder navigation");
            Modal(ui,()=>typeof(Launcher).GetMethod("MoveGroup",flags).Invoke(ui,new object[]{portal}),"move branch",w=>{
                var option=Children<RadioButton>(w).Single(b=>((TextBlock)b.Content).Text=="开发工具");
                option.IsChecked=true;
                Click(Children<Button>(w).Single(b=>b.IsDefault));
            });
            var nested=new Library(root);nested.Open(errors);
            var moved=nested.Data.Items.Single(i=>i.Id==appEntry.Id);
            Test(moved.InGroup("开发工具 › 博图")&&moved.InGroup("开发工具 › 博图 › 仿真工具"),"move and reload complete branch");
            Test(nested.ChangeGroup("开发工具","开发工具 › 博图 › 编程")!=null,"cycle prevented");
            Test(nested.ChangeGroup("开发工具 › 博图","办公学习 › 博图")!=null,"prevent merging on move");
            Test(nested.ChangeGroup("开发工具","程序设计")==null&&moved.InGroup("程序设计 › 博图 › 仿真工具"),"rename propagates through branch");
            Test(nested.ChangeGroup("程序设计 › 博图",null)==null&&moved.InGroup("程序设计 › 仿真工具")&&!moved.InGroup("程序设计 › 博图"),"deleting parent promotes children without removing apps");
            win.Width=1170;win.Height=780;Click(ui.Get<Button>("Tiles"));
            var surface=ui.Get<Grid>("Root");
            Func<FrameworkElement,Point> center=element=>element.TranslatePoint(new Point(element.ActualWidth/2,element.ActualHeight/2),surface);
            Func<string,Button> side=key=>{
                var b=navButton(key);b.BringIntoView();Pump();return b;
            };
            var sidebar=ui.Get<Border>("Sidebar");
            var rootDrop=ui.Get<Border>("RootDrop");
            var paneDrop=ui.Get<Border>("PaneDrop");
            var groupScroll=ui.Get<ScrollViewer>("GroupScroll");
            Point blank=sidebar.TranslatePoint(new Point(6,340),surface);
            Action<Button,Point,string> drop=(from,to,caption)=>{
                ui.BeginLibraryDrag(from);
                ui.PreviewLibraryDrop(to);
                Test(ui.Get<TextBlock>("DragDetail").Text.Contains(caption),"drag preview "+caption);
                ui.EndLibraryDrag(to);Pump();
                Test(!rootDrop.IsVisible&&!paneDrop.IsVisible&&from.Opacity==1,"clear drag highlights");
            };
            const string devGroup="开发工具 › 博图";
            drop(side(devGroup),blank,"松开移到顶层");
            Test(appEntry.InGroup("博图")&&appEntry.InGroup("博图 › 仿真工具"),"left child to blank sidebar keeps subtree");
            var source=side("博图");var dest=side(engineering);
            ui.BeginLibraryDrag(source);
            ui.PreviewLibraryDrop(center(dest));Pump();
            Render(ui,"drag-nest.png");
            ui.EndLibraryDrag(center(dest));Pump();
            Test(appEntry.InGroup(portal)&&appEntry.InGroup(simulation)&&folder(portal).IsVisible,"sidebar to sidebar nests and displays folder");
            drop(folder(portal),blank,"松开移到顶层");
            Test(navButton("博图")!=null&&appEntry.InGroup("博图 › 仿真工具"),"main folder to blank sidebar promotes branch");
            Click(side(engineering));
            var cards=ui.Get<WrapPanel>("Cards");
            var area=center((FrameworkElement)cards.Children[0]);
            ui.BeginLibraryDrag(side("博图"));ui.PreviewLibraryDrop(area);Pump();
            Test(paneDrop.IsVisible,"application pane highlights over application cards");
            Render(ui,"drag-pane.png");
            ui.EndLibraryDrag(area);Pump();
            Test(appEntry.InGroup(portal)&&appEntry.InGroup(simulation)&&folder(portal).IsVisible,"sidebar to current application pane");
            drop(folder(portal),center(side("办公学习")),"同名分组");
            Test(appEntry.InGroup(portal)&&!appEntry.InGroup("办公学习 › 博图"),"same-name destination rejected");
            drop(side(engineering),center(folder(portal)),"自己的子组");
            Test(appEntry.InGroup(simulation),"cannot drop parent on child");
            drop(folder(portal),center(folder("工程设计 › 三菱")),"松开移入「工程设计 › 三菱」");
            Test(appEntry.InGroup("工程设计 › 三菱 › 博图 › 仿真工具"),"folder to folder keeps descendants");
            var subFolder=folder("工程设计 › 三菱 › 博图");
            ui.BeginLibraryDrag(subFolder);ui.PreviewLibraryDrop(blank);
            win.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(win),0,System.Windows.Input.Key.Escape){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent});
            Test(!rootDrop.IsVisible&&appEntry.InGroup("工程设计 › 三菱 › 博图"),"Escape cancels drag");
            win.Width=800;win.Height=570;Click(ui.Get<Button>("Rows"));
            Test(groupScroll.ScrollableHeight>0,"overflow sidebar");
            ui.BeginLibraryDrag(folder("工程设计 › 三菱 › 博图"));
            ui.PreviewLibraryDrop(center(rootDrop));Pump();
            Render(ui,"drag-top.png");
            ui.EndLibraryDrag(center(rootDrop));Pump();
            var afterDrag=new Library(root);afterDrag.Open(errors);
            var result=afterDrag.Data.Items.Single(i=>i.Id==appEntry.Id);
            Test(result.InGroup("博图")&&result.InGroup("博图 › 仿真工具")&&result.InGroup(engineering),"top-level drop zone persists nested apps and unrelated memberships");
            Test(afterDrag.Data.Items.Count==lib.Data.Items.Count&&afterDrag.Data.Groups.Count==lib.Data.Groups.Count,"no app or group duplication");
            win.Width=1170;win.Height=900;Pump();
            Click(side(engineering));
            groupScroll.ScrollToTop();Pump();
            Func<Button,bool> glowing=b=>((Border)b.Template.FindName("DropGlow",b)).IsVisible;
            var app=lib.Results(engineering,"").FirstOrDefault(i=>i.Name=="AutoShop")??appEntry;
            int index=lib.Results(engineering,"").ToList().IndexOf(app);
            Func<Button> appCard=()=>(Button)((Grid)cards.Children[index]).Children[0];
            var originalGroups=app.Memberships.ToArray();
            var through=new[]{"游戏娱乐","办公学习","开发工具","影音社交","系统工具","博图"}.Where(g=>!app.InGroup(g)).Select(navButton).ToList();
            var initialColors=nav.Children.OfType<Button>().ToDictionary(b=>b,b=>b.Background);
            ui.BeginLibraryDrag(appCard(),app);
            foreach(var b in through){
                ui.PreviewLibraryDrop(center(b));Pump();
                Test(glowing(b)&&nav.Children.OfType<Button>().Count(glowing)==1&&initialColors.All(pair=>pair.Key.Background==pair.Value),"only current group highlighted "+b.Tag);
            }
            Render(ui,"app-hover.png");
            ui.PreviewLibraryDrop(blank);Pump();
            Test(!nav.Children.OfType<Button>().Any(glowing)&&initialColors.All(pair=>pair.Key.Background==pair.Value),"no lingering highlight when pointer leaves");
            ui.EndLibraryDrag(blank);Pump();
            Test(originalGroups.SequenceEqual(app.Memberships)&&!nav.Children.OfType<Button>().Any(glowing),"releasing on blank leaves app untouched");
            ui.BeginLibraryDrag(appCard(),app);
            ui.PreviewLibraryDrop(center(through[0]));
            win.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(win),0,System.Windows.Input.Key.Escape){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent});
            Test(originalGroups.SequenceEqual(app.Memberships)&&!nav.Children.OfType<Button>().Any(glowing)&&!ui.Get<Border>("DragBadge").IsVisible,"escape restores group colors and app");
            Render(ui,"app-release.png");
            ui.BeginLibraryDrag(appCard(),app);
            foreach(var b in through)ui.PreviewLibraryDrop(center(b));
            ui.EndLibraryDrag(center(through.Last()));Pump();
            Test(originalGroups.Concat(new[]{(string)through.Last().Tag}).SequenceEqual(app.Memberships)&&!nav.Children.OfType<Button>().Any(glowing),"app joins final group only");
            Click(ui.Get<Button>("Tiles"));
            ui.BeginLibraryDrag(appCard(),app);
            var childFolder=folder("工程设计 › 三菱");
            ui.PreviewLibraryDrop(center(childFolder));Pump();
            Test(glowing(childFolder),"grid app hover on folder");
            ui.EndLibraryDrag(center(childFolder));Pump();
            Test(app.InGroup("工程设计 › 三菱")&&app.InGroup(engineering),"folder drop adds without moving app");
            ui.BeginLibraryDrag(appCard(),app);
            var favorites=(Button)mainNav.Children[1];
            ui.PreviewLibraryDrop(center(favorites));ui.EndLibraryDrag(center(favorites));Pump();
            Test(app.Star&&app.InGroup(engineering),"dragging app to favorites still works");
            win.Close();
        }
    }
}

