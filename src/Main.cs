using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Shell;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Threading;
using Forms=System.Windows.Forms;

namespace Orbit {
    partial class Launcher {
        public Window win;
        public Library lib;
        public Icons icons=new Icons();
        Shelf data=>lib.Data;
        string page="", selected="";
        List<Item> results,quick;
        Item current;
        DispatcherTimer timer;
        IntPtr handle;
        Forms.NotifyIcon tray;
        bool registered,quitting;
        const int HotId=763;
        static readonly string[] SortNames={"默认排序","名称排序","最近启动","启动次数","最近添加"};
        static readonly Dictionary<string,string> Glyphs=new Dictionary<string,string>{
            {"","\uECA5"},{"*","\uE734"},{"@","\uE81C"},{"工程设计","\uE90F"},{"游戏娱乐","\uE7FC"},
            {"办公学习","\uE8A5"},{"开发工具","\uE943"},{"影音社交","\uE8D6"},{"系统工具","\uE770"},{"未分组","\uE8B7"}
        };
        [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
        [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string name);
        [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
        [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
        [STAThread]public static void Main(){
            using(var mutex=new Mutex(true,@"Local\OrbitDock.Starlight.8710",out bool first)){
                if(!first){
                    var hwnd=FindWindow(null,"星港启动器");
                    if(hwnd!=IntPtr.Zero){PostMessage(hwnd,0x8108,IntPtr.Zero,IntPtr.Zero);SetForegroundWindow(hwnd);}
                    return;
                }
                try {
                    var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                    var ui=new Launcher();
                    ui.Init(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrbitDock"),false);
                    app.Run(ui.win);
                } catch(Exception ex){ MessageBox.Show(ex.Message,"星港启动器",MessageBoxButton.OK,MessageBoxImage.Error); }
            }
        }
        public T Get<T>(string name) where T:FrameworkElement => (T)win.FindName(name);
        Button Btn(string name)=>Get<Button>(name);
        TextBox Search=>Get<TextBox>("Search");
        static SolidColorBrush Ink(string hex){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));b.Freeze();return b;}
        static Visibility Visible(bool yes)=>yes?Visibility.Visible:Visibility.Collapsed;
        static TextBlock Txt(string text,int size=14,string color=null){
            var t=new TextBlock{Text=text,FontSize=size,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
            if(color!=null)t.Foreground=Ink(color);
            return t;
        }
        static TextBlock Ico(string code,int size=16,string color=null){
            var t=Txt(code,size,color);t.FontFamily=new FontFamily("Segoe MDL2 Assets");t.TextTrimming=TextTrimming.None;return t;
        }
        static StackPanel Line(params UIElement[] children){
            var p=new StackPanel{Orientation=Orientation.Horizontal};
            foreach(var child in children)p.Children.Add(child);
            return p;
        }
        static StackPanel Caption(string glyph,string title,int size=14){
            var t=Txt(title,size);t.Margin=new Thickness(10,0,0,0);
            return Line(Ico(glyph,size+1),t);
        }
        static Button ActionButton(object content,Action action,int height=36){
            var b=new Button{Content=content,Height=height};
            b.Click+=(s,e)=>{e.Handled=true;action();};return b;
        }
        void Connect(string id,object content,Action action){
            var b=Btn(id);b.Content=content;b.Click+=(s,e)=>action();
        }
        public void Init(string root,bool testing){
            lib=new Library(root);
            var errors=new List<string>();
            lib.Open(errors);
            using(var stream=typeof(Launcher).Assembly.GetManifestResourceStream("Main.xaml"))win=(Window)XamlReader.Load(stream);
            win.Icon=icons.Logo;
            WindowChrome.SetWindowChrome(win,new WindowChrome{CaptionHeight=68,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
            if(!testing) {
                var area=SystemParameters.WorkArea;
                win.MinWidth=Math.Min(win.MinWidth,area.Width);win.MinHeight=Math.Min(win.MinHeight,area.Height);
                win.Width=Math.Min(win.Width,area.Width*.93);win.Height=Math.Min(win.Height,area.Height*.93);
                win.SourceInitialized+=(s,e)=>{
                    handle=new WindowInteropHelper(win).Handle;
                    HwndSource.FromHwnd(handle).AddHook(Hook);
                    Configure();
                };
                win.Closing+=(s,e)=>{if(data.Tray&&!quitting && tray!=null){e.Cancel=true;win.Hide();}};
                win.Closed+=(s,e)=>{if(registered)UnregisterHotKey(handle,HotId);tray?.Dispose();};
            }
            Get<Image>("Logo").Source=icons.Logo;
            Get<Border>("Hero").Background=new ImageBrush(icons.Sky){Stretch=Stretch.Fill};
            Connect("Min",Ico("\uE921",12),()=>win.WindowState=WindowState.Minimized);
            Connect("Max",Ico("\uE922",12),()=>win.WindowState=win.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized);
            Connect("Close",Ico("\uE8BB",12),()=>win.Close());
            win.StateChanged+=(s,e)=>{
                bool max=win.WindowState==WindowState.Maximized;
                Btn("Max").Content=Ico(max?"\uE923":"\uE922",12);Btn("Max").ToolTip=max?"还原":"最大化";
                Get<Grid>("Root").Margin=new Thickness(max?7:0);
            };
            Connect("Add",Caption("\uE710","添加"),()=>AddMenu(Btn("Add")));
            Connect("EmptyAdd","添加项目",()=>AddMenu(Btn("EmptyAdd")));
            Connect("Import",Caption("\uE8B5","批量导入"),()=>Picker(false));
            Connect("FromLibrary",Caption("\uE710","从库中添加",13),()=>Picker(true));
            Connect("GroupAdd","添加项目",()=>AddMenu(Btn("GroupAdd")));
            Connect("Up",Ico("\uE72B",15),Up);
            Connect("Settings",Caption("\uE713","设置"),Settings);
            Connect("NewGroup",Ico("\uE710",14),()=>GroupEditor(null));
            Connect("Clear",Ico("\uE711",12),()=>{Search.Clear();Search.Focus();});
            Connect("Prev",Ico("\uE76B",13),()=>Shift(-1));
            Connect("Next",Ico("\uE76C",13),()=>Shift(1));
            Connect("Launch",Caption("\uE768","启动"),()=>Run(current));
            Connect("Star",null,()=>Favorite(current));
            Connect("Tiles",Ico("\uECA5",15),()=>SetMode(false));
            Connect("Rows",Ico("\uE8FD",16),()=>SetMode(true));
            Connect("Sort",null,()=>{
                var choices=SortNames.Select((n,i)=>Choice(i==data.Sort?"\uE73E":"",""+n,()=>{data.Sort=i;Commit();})).ToArray();
                Menu(Btn("Sort"),choices);
            });
            Search.TextChanged+=(s,e)=>Refresh(true);
            Get<Grid>("SearchArea").MouseLeftButtonDown+=(s,e)=>Search.Focus();
            InitLibraryDragging();
            win.PreviewKeyDown+=(s,e)=>{
                if(dragSource!=null){
                    e.Handled=true;
                    if(e.Key==Key.Escape)EndLibraryDrag(null);
                    return;
                }
                if((e.Key==Key.K||e.Key==Key.F)&&Keyboard.Modifiers==ModifierKeys.Control){Search.Focus();Search.SelectAll();e.Handled=true;}
                else if(e.Key==Key.Escape){Search.Clear();Keyboard.ClearFocus();}
                else if(e.Key==Key.Enter&&Search.IsKeyboardFocusWithin&&results.Count>0){e.Handled=true;Run(results[0]);}
                else if(e.Key==Key.N&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;AddMenu(Btn("Add"));}
                else if(e.Key==Key.System&&e.SystemKey==Key.Left&&ActiveGroup!=null){e.Handled=true;Up();}
            };
            win.PreviewDragLeave+=(s,e)=>HighlightButton(null);
            win.PreviewDrop+=(s,e)=>HighlightButton(null);
            win.DragOver+=(s,e)=>{
                HighlightButton(null);
                e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
                e.Handled=true;
            };
            win.Drop+=(s,e)=>{
                if(e.Data.GetData(DataFormats.FileDrop) is string[] paths){e.Handled=true;AddFiles(paths);}
            };
            timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2.6)};
            timer.Tick+=(s,e)=>{Get<Border>("Toast").Visibility=Visibility.Collapsed;timer.Stop();};
            Get<StackPanel>("Body").SizeChanged+=(s,e)=>{if(e.WidthChanged)Layout();};
            Refresh(true);
            if(errors.Count>0)win.Loaded+=(s,e)=>Warn(string.Join("\n",errors.Take(4)));
        }
        IntPtr Hook(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
            if((msg==0x312&&w.ToInt32()==HotId)||msg==0x8108){handled=true;ShowWindow();}
            return IntPtr.Zero;
        }
        void ShowWindow(){
            win.Show();if(win.WindowState==WindowState.Minimized)win.WindowState=WindowState.Normal;
            win.Activate();SetForegroundWindow(handle);Search.Focus();Search.SelectAll();
        }
        void Configure(){
            if(data.Hotkey&&!registered){
                registered=RegisterHotKey(handle,HotId,0x4003,32);
                if(!registered)Notice("Ctrl + Alt + 空格 已被占用，无法注册快捷键");
            }
            if(!data.Hotkey&&registered){UnregisterHotKey(handle,HotId);registered=false;}
            if(data.Tray && tray==null){
                tray=new Forms.NotifyIcon{Text="星港启动器",Icon=System.Drawing.Icon.ExtractAssociatedIcon(typeof(Launcher).Assembly.Location)};
                var menu=new Forms.ContextMenuStrip();
                menu.Items.Add("打开星港",null,(s,e)=>ShowWindow());
                menu.Items.Add("退出",null,(s,e)=>{quitting=true;win.Close();});
                tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>ShowWindow();tray.Visible=true;
            } else if(!data.Tray&&tray!=null){tray.Dispose();tray=null;}
        }
        void Notice(string msg){
            Get<TextBlock>("Notice").Text=msg;Get<Border>("Toast").Visibility=Visibility.Visible;
            timer.Stop();timer.Start();
        }
        void Warn(string text)=>MessageBox.Show(win,text,"星港启动器",MessageBoxButton.OK,MessageBoxImage.Warning);
        bool Confirm(string text)=>MessageBox.Show(win,text,"星港启动器",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
        void Commit(bool top=false){
            try{lib.Save();}catch(Exception ex){Warn("保存失败，本次变更仅在当前窗口有效。\n"+ex.Message);}
            Refresh(top);
        }
        void Go(string target){
            if(data.Groups.Contains(target)){
                expanded.UnionWith(lib.Ancestors(target));
                if(lib.Children(target).Any())expanded.Add(target);
            }
            page=target;
            if(Search.Text!="")Search.Clear();else Refresh(true);
        }
        void SetMode(bool list){data.ListMode=list;Commit();}
        void Run(Item item){
            if(item==null)return;
            try{lib.Launch(item);}catch(Exception ex){Warn("无法启动「"+item.Name+"」\n"+ex.Message);return;}
            selected=item.Id;Commit();Notice("已启动  "+item.Name);
            if(data.HideAfter)win.WindowState=WindowState.Minimized;
        }
        void Favorite(Item item){
            item.Star=!item.Star;Commit();Notice(item.Star?"已加入收藏":"已取消收藏");
        }
        static string PageName(string s)=>s==""?"全部应用":s=="*"?"我的收藏":s=="@"?"最近启动":Library.Leaf(s);
        void Nav(string key,int count,bool group,int depth=0){
            var row=new DockPanel{LastChildFill=true};
            bool active=(Search.Text.Trim()==""?page:"")==key;
            var color=active?"#84BDFF":"#A8B7CF";
            bool branch=group&&lib.Children(key).Any();
            string glyph=branch?(expanded.Contains(key)?"\uE70D":"\uE76C"):Glyphs.ContainsKey(key)?Glyphs[key]:"\uE8B7";
            var icon=Ico(glyph,branch?12:depth>0?14:16,depth>0?"#82A9ED":color);icon.Width=depth>0?21:27;
            if(depth>0&&!branch){
                var miniature=new Viewbox{Width=15,Height=15,Margin=new Thickness(0,0,7,0),VerticalAlignment=VerticalAlignment.Center,Child=FolderArt(false)};
                row.Children.Add(miniature);
            }else row.Children.Add(icon);
            var num=Txt(count.ToString(),12,active?"#94BEFF":"#8695AF");
            DockPanel.SetDock(num,Dock.Right);row.Children.Add(num);
            row.Children.Add(Txt(PageName(key),depth>0?13:14,active?"#A5CCFF":"#CBD4E6"));
            var button=ActionButton(row,()=>{
                if(branch&&page==key&&Search.Text.Trim()==""&&expanded.Remove(key)){Refresh(false);return;}
                Go(key);
                if(branch)RevealGroup(lib.Children(key).First());
            },depth>0?35:41);
            button.Tag=key;
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            button.Padding=new Thickness(13+Math.Min(depth,4)*14,0,group?9:13,0);button.Margin=new Thickness(0,1,0,1);
            if(active)button.Background=Ink("#243A60");
            if(group&&key!=Library.Other)ManageGroup(button,key);
            Get<StackPanel>(group?"GroupNav":"MainNav").Children.Add(button);
            if(branch&&expanded.Contains(key))GroupRows(key,depth+1);
        }
        void AcceptFiles(Button button,string key){
            button.AllowDrop=true;
            button.DragOver+=(s,e)=>{
                if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;
                e.Handled=true;e.Effects=DragDropEffects.Copy;
                HighlightButton(button);
            };
            button.Drop+=(s,e)=>{
                if(e.Data.GetData(DataFormats.FileDrop) is string[] files){
                    e.Handled=true;Go(key);AddFiles(files);
                }
            };
        }
        void Refresh(bool top){
            HighlightButton(null);
            string query=Search.Text.Trim();
            bool empty=Search.Text.Length==0;
            Get<TextBlock>("Hint").Visibility=Get<TextBlock>("KeyHint").Visibility=Visible(empty);
            Btn("Clear").Visibility=Visible(!empty);
            Get<StackPanel>("MainNav").Children.Clear();Get<StackPanel>("GroupNav").Children.Clear();
            Nav("",data.Items.Count,false);Nav("*",data.Items.Count(x=>x.Star),false);Nav("@",data.Items.Count(x=>x.Last!=0),false);
            GroupRows("",0);
            string active=query==""?page:"";
            results=lib.Results(active,query).ToList();
            quick=data.Items.OrderByDescending(x=>x.Last).ThenByDescending(x=>x.Star).Take(5).ToList();
            bool hero=query==""&&page==""&&quick.Count>0;
            Get<Border>("Hero").Visibility=Visible(hero);
            if(hero)UpdateHero();
            Get<DockPanel>("Toolbar").Margin=new Thickness(0,hero?20:3,0,13);
            Get<TextBlock>("Heading").Text=query!=""?"搜索结果":ActiveGroup!=null?"本组应用":PageName(page);
            Get<TextBlock>("Count").Text=results.Count.ToString();
            Btn("GroupAdd").Visibility=Btn("FromLibrary").Visibility=Visible(ActiveGroup!=null);
            ShowFolders();
            Btn("Sort").Content=Caption("\uE8CB",SortNames[data.Sort],13);
            Btn("Sort").Visibility=Visible(active!="@");
            foreach(string id in new[]{"Tiles","Rows"}){
                bool on=data.ListMode==(id=="Rows");
                Btn(id).Background=Ink(on?"#31466A":"Transparent");
                Btn(id).Foreground=Ink(on?"#9CCCFF":"#8696B4");
            }
            Get<StackPanel>("Empty").Visibility=Visible(results.Count==0);
            Get<TextBlock>("EmptyText").Text=query!=""?"没有匹配的项目，试试其他关键词":page=="*"?"将鼠标移到应用上，点亮星标即可收藏":page=="@"?"启动过的项目会显示在这里":"将程序、快捷方式或文件夹拖到这里";
            Btn("EmptyAdd").Visibility=Visible(active!="*"&&active!="@"&&query==""&&ActiveGroup==null);
            var cards=Get<WrapPanel>("Cards");
            cards.Children.Clear();
            foreach(var item in results)cards.Children.Add(Card(item));
            Layout();if(top)Get<ScrollViewer>("Scroller").ScrollToHome();
        }
        void Layout(){
            double w=Get<StackPanel>("Body").ActualWidth;
            if(w<1)return;
            Get<TextBlock>("Heading").MaxWidth=Math.Max(80,Math.Min(260,w-400));
            Get<Grid>("SearchArea").Width=Math.Max(160,Math.Min(396,w-247));
            var cards=Get<WrapPanel>("Cards");
            int cols=data.ListMode?1:Math.Max(3,(int)((w+12)/146));
            cards.ItemWidth=Math.Floor((w+12)/cols);
            Get<WrapPanel>("Folders").ItemWidth=Math.Floor((w+12)/Math.Max(2,(int)((w+12)/222)));
            var hero=Get<Border>("Hero");
            hero.Height=Math.Max(172,Math.Min(262,Math.Round(w*.24)));
            ((ImageBrush)hero.Background).Stretch=w>1120?Stretch.UniformToFill:Stretch.Fill;
            Get<TextBlock>("HeroName").MaxWidth=w*.56-92;
        }
        void Shift(int delta){
            selected=quick[(quick.IndexOf(current)+delta+quick.Count)%quick.Count].Id;UpdateHero();
        }
        void UpdateHero(){
            current=quick.FirstOrDefault(x=>x.Id==selected)??quick[0];
            icons.Bind(Get<Image>("HeroIcon"),lib.Resolve(current));
            Get<TextBlock>("HeroName").Text=current.Name;
            Get<TextBlock>("HeroName").ToolTip=current.Name;
            var info=Get<TextBlock>("QuickText");
            info.MaxWidth=320;info.TextTrimming=TextTrimming.CharacterEllipsis;
            info.Text=current.Last>0?"最近启动   ·   "+current.Recent:"快速启动   ·   "+current.GroupLabel;
            info.ToolTip=current.GroupLabel;
            Btn("Star").Content=StarIcon(current,18);Btn("Star").ToolTip=current.Star?"取消收藏":"加入收藏";
            var dots=Get<StackPanel>("Dots");dots.Children.Clear();
            Btn("Prev").Visibility=Btn("Next").Visibility=Visible(quick.Count>1);
            if(quick.Count>1)foreach(var it in quick)dots.Children.Add(new Border{CornerRadius=new CornerRadius(3),Width=it==current?16:5,Height=5,Margin=new Thickness(3),Background=Ink(it==current?"#F4F8FF":"#7991B9")});
        }
        TextBlock StarIcon(Item x,int size)=>Ico(x.Star?"\uE735":"\uE734",size,x.Star?"#FFCE67":"#C2D1EA");
        Grid Card(Item item){
            bool list=data.ListMode;
            var box=new Grid{Margin=new Thickness(6,0,6,list?8:12)};
            var img=new Image{Height=list?36:50,Width=list?36:50,HorizontalAlignment=HorizontalAlignment.Center};
            icons.Bind(img,lib.Resolve(item));
            var title=Txt(item.Name,14,"#E7EDFA");
            var content=new Grid{Height=list?60:122};
            if(list){
                content.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(55)});
                content.ColumnDefinitions.Add(new ColumnDefinition());
                content.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(120)});
                content.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(166)});
                content.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(70)});
                var group=Txt(item.GroupLabel,13,"#9FADCA");group.Margin=new Thickness(0,0,8,0);Grid.SetColumn(group,2);content.Children.Add(group);
                var last=Txt(item.Recent,12,"#9FADCA");Grid.SetColumn(last,3);content.Children.Add(last);
                title.Margin=new Thickness(8,0,8,0);Grid.SetColumn(title,1);
            }else{
                img.Margin=new Thickness(0,0,0,29);
                title.TextAlignment=TextAlignment.Center;title.VerticalAlignment=VerticalAlignment.Bottom;
                title.Margin=new Thickness(9,0,9,15);
            }
            content.Children.Add(img);content.Children.Add(title);
            var b=ActionButton(content,()=>Run(item),list?62:124);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.Padding=new Thickness(0);b.Background=Ink("#1B2333");b.BorderBrush=Ink("#273145");
            b.ToolTip=item.Name+"  ·  "+item.GroupLabel+"\n单击启动，右键管理，拖到左侧可加入更多分组";
            EnableLibraryDrag(b,item);
            box.Children.Add(b);
            var star=ActionButton(StarIcon(item,15),()=>Favorite(item),28);
            star.Width=28;star.Padding=new Thickness(0);star.ToolTip=item.Star?"取消收藏":"加入收藏";
            star.HorizontalAlignment=HorizontalAlignment.Right;star.VerticalAlignment=list?VerticalAlignment.Center:VerticalAlignment.Top;
            star.Margin=list?new Thickness(0,0,42,0):new Thickness(0,4,4,0);
            star.Opacity=item.Star||list?1:0;
            box.Children.Add(star);
            box.MouseEnter+=(s,e)=>{star.Opacity=1;b.BorderBrush=Ink("#5479B6");};
            box.MouseLeave+=(s,e)=>{star.Opacity=item.Star||list?1:0;b.BorderBrush=Ink("#273145");};
            box.MouseRightButtonUp+=(s,e)=>ItemMenu(item,null);
            if(list){
                var more=ActionButton(Ico("\uE712"),()=>ItemMenu(item,box),32);
                more.Width=34;more.HorizontalAlignment=HorizontalAlignment.Right;more.Margin=new Thickness(0,0,7,0);box.Children.Add(more);
            }
            return box;
        }
    }
}

