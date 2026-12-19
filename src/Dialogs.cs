using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shell;
using Forms=System.Windows.Forms;

namespace Orbit {
    partial class Launcher {
        class Option { public string Symbol,Title;public Action Action; }
        Option Choice(string glyph,string text,Action action)=>new Option{Symbol=glyph,Title=text,Action=action};
        Popup popup;
        void Menu(FrameworkElement anchor,params Option[] options){
            if(popup!=null)popup.IsOpen=false;
            var wrap=new StackPanel();
            foreach(var opt in options){
                var choice=ActionButton(Caption(opt.Symbol,opt.Title),()=>{popup.IsOpen=false;opt.Action();},37);
                choice.HorizontalContentAlignment=HorizontalAlignment.Left;choice.MinWidth=160;
                choice.Style=(Style)win.FindResource(typeof(Button));
                wrap.Children.Add(choice);
            }
            var frame=new Border{Child=new ScrollViewer{Content=wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=370},Padding=new Thickness(5),CornerRadius=new CornerRadius(10),Background=Ink("#202A3D"),BorderBrush=Ink("#3A4962"),BorderThickness=new Thickness(1)};
            popup=new Popup{Child=frame,PlacementTarget=anchor??win,Placement=anchor==null?PlacementMode.MousePoint:PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true,VerticalOffset=4};
            popup.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)popup.IsOpen=false;};
            popup.IsOpen=true;
            if(wrap.Children.Count>0)wrap.Children[0].Focus();
        }
        string ActiveGroup=>page!=Library.Other&&data.Groups.Contains(page)&&Search.Text.Trim()==""?page:null;
        void AddMenu(FrameworkElement b){
            var actions=new List<Option>();
            if(ActiveGroup!=null)actions.Add(Choice("\uE710","从库中添加",()=>Picker(true)));
            if(ActiveGroup!=null)actions.Add(Choice("\uE8F4","新建子组",()=>GroupEditor(null,page)));
            actions.Add(Choice("\uE8E5","程序或文件",()=>{
                var picker=new Microsoft.Win32.OpenFileDialog{Title="添加程序、快捷方式或文件",Multiselect=true,DereferenceLinks=false,Filter="所有文件|*.*|程序与快捷方式|*.exe;*.lnk;*.url"};
                if(picker.ShowDialog(win)==true)AddFiles(picker.FileNames);
            }));
            actions.Add(Choice("\uE8B7","文件夹",()=>{
                using(var picker=new Forms.FolderBrowserDialog{Description="选择要加入星港的文件夹",ShowNewFolderButton=false})
                    if(picker.ShowDialog()==Forms.DialogResult.OK)AddFiles(new[]{picker.SelectedPath});
            }));
            actions.Add(Choice("\uE774","网站",Website));
            actions.Add(Choice("\uE8B5","批量导入",()=>Picker(false)));
            Menu(b,actions.ToArray());
        }
        void AddFiles(string[] files,string name=null){
            string group=data.Groups.Contains(page)&&Search.Text.Trim()==""?page:null;
            var errors=new List<string>();
            int count=lib.Import(files,group,errors,name);
            if(count>0){
                if(group==null)page="";
                Search.Clear();Commit();
                var cards=Get<WrapPanel>("Cards");
                if(cards.Children.Count!=0 && data.Sort==0)Get<ScrollViewer>("Scroller").ScrollToEnd();
            }
            Notice("已添加 "+count+" 项"+(group!=null?"到「"+group+"」":"")+(files.Length-count-errors.Count>0?"，跳过重复 "+(files.Length-count-errors.Count)+" 项":""));
            if(errors.Count>0)Warn("有 "+errors.Count+" 项未能添加\n"+string.Join("\n",errors.Take(4)));
        }
        void ItemMenu(Item it,FrameworkElement anchor){
            var actions=new List<Option>{
                Choice("\uE768","启动",()=>Run(it)),
                Choice("\uE734",it.Star?"取消收藏":"加入收藏",()=>Favorite(it)),
                Choice("\uE70F","编辑名称和分组",()=>Edit(it)),
                Choice("\uE8C8",it.Website?"复制网址":"复制启动路径",()=>{
                    try{Clipboard.SetText(lib.Resolve(it));Notice("已复制");}catch(Exception ex){Warn(ex.Message);}
                })
            };
            if(!it.Website)actions.Add(Choice("\uE8B7","打开所在位置",()=>{
                try{Process.Start("explorer.exe","/select,\""+(File.Exists(it.Source)?it.Source:lib.Resolve(it))+"\"");}catch(Exception ex){Warn(ex.Message);}
            }));
            if(!it.Website)actions.Add(Choice("\uE72C","刷新图标",()=>{
                icons.Invalidate(lib.Resolve(it));Refresh(false);
            }));
            // Global search can include cards outside the selected group. Never offer
            // a whole-library removal as a fallback for a missing membership.
            string group=page;
            if(data.Groups.Contains(group)&&group!=Library.Other&&it.InGroup(group)){
                actions.Add(Choice("\uE738","移出「"+Library.Leaf(group)+"」",()=>{
                    if(!it.Memberships.Remove(group))return;
                    if(Search.Text.Length!=0)Search.Clear();
                    Commit();
                    Notice("已移出「"+group+"」，仍在「"+it.GroupLabel+"」中");
                }));
            }else if(page==""&&Search.Text.Trim()==""){
                actions.Add(Choice("\uE74D","从应用库及所有分组移除",()=>{
                    string detail=it.Memberships.Count==0?"":"\n将同时移出以下分组\n"+it.GroupLabel+"\n";
                    if(!Confirm("从应用库移除「"+it.Name+"」？\n"+detail+"\n该项目的收藏和启动记录也会移除，原程序和文件将保留。"))return;
                    data.Items.Remove(it);Commit();
                }));
            }
            Menu(anchor,actions.ToArray());
        }
        static TextBlock Label(string name) {
            var t=Txt(name,13,"#A8B9D6");t.Margin=new Thickness(0,12,0,7);return t;
        }
        static TextBox Field(string initial="")=>new TextBox{Height=38,Text=initial,MaxLength=2048};
        static CheckBox Check(string title,bool value){
            return new CheckBox{Content=title,IsChecked=value,Foreground=Ink("#E3EBF9"),Padding=new Thickness(5,0,0,0),VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(2,8,0,8),Cursor=Cursors.Hand};
        }
        Window Dialog(string title,StackPanel panel,string ok,Func<string> commit,int width=420){
            var w=new Window{Title=title,Owner=win,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=Math.Min(width,SystemParameters.WorkArea.Width-40),SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStyle=WindowStyle.None,Background=Ink("#191F2F"),Foreground=Brushes.White,FontSize=14,FontFamily=win.FontFamily,UseLayoutRounding=true};
            foreach(object key in win.Resources.Keys)w.Resources[key]=win.Resources[key];
            var stack=new StackPanel();
            var header=Txt(title,20);header.FontWeight=FontWeights.Bold;header.Margin=new Thickness(0,0,0,12);
            header.MouseLeftButtonDown+=(s,e)=>w.DragMove();stack.Children.Add(header);
            stack.Children.Add(new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=Math.Max(160,SystemParameters.WorkArea.Height-215)});
            var msg=Txt("",12,"#FFA6A6");msg.Margin=new Thickness(0,7,0,0);msg.TextWrapping=TextWrapping.Wrap;
            stack.Children.Add(msg);
            var cancel=ActionButton("取消",()=>w.Close());cancel.IsCancel=true;cancel.Width=80;
            var save=ActionButton(ok,()=>{string error=commit();if(string.IsNullOrEmpty(error))w.DialogResult=true;else msg.Text=error;});
            save.IsDefault=true;save.MinWidth=92;save.Background=Ink("#396DE6");save.Foreground=Brushes.White;
            var buttons=Line(cancel,save);buttons.HorizontalAlignment=HorizontalAlignment.Right;buttons.Margin=new Thickness(0,12,0,0);
            stack.Children.Add(buttons);
            w.Content=new Border{BorderBrush=Ink("#40516C"),BorderThickness=new Thickness(1),Padding=new Thickness(24,21,24,20),Child=stack};
            return w;
        }
        void Website(){
            var panel=new StackPanel();var name=Field();var url=Field("https://");
            panel.Children.Add(Label("网址"));panel.Children.Add(url);panel.Children.Add(Label("名称（可选）"));panel.Children.Add(name);
            var w=Dialog("添加网站",panel,"添加",()=>Library.IsWeb(url.Text.Trim())?null:"请输入完整的 http 或 https 网址");
            w.Loaded+=(s,e)=>{url.Focus();url.CaretIndex=url.Text.Length;};
            if(w.ShowDialog()==true)AddFiles(new[]{url.Text.Trim()},string.IsNullOrWhiteSpace(name.Text)?null:name.Text.Trim());
        }
        void GroupEditor(string old,string parent=""){
            if(old!=null)parent=Library.Parent(old);
            var panel=new StackPanel();var input=Field(old==null?"":Library.Leaf(old));input.MaxLength=24;
            if(parent!=""){
                var path=Label("上级分组    "+parent);path.TextWrapping=TextWrapping.Wrap;
                panel.Children.Add(path);
            }
            panel.Children.Add(Label("分组名称"));panel.Children.Add(input);
            string destination=null;
            var w=Dialog(old!=null?"重命名分组":parent==""?"新建分组":"新建子组",panel,"保存",()=>{
                string name=input.Text.Trim();
                if(name==""||name=="@"||name=="*"||name.Contains("›")||new[]{"全部应用","我的收藏","最近启动",Library.Other}.Contains(name))return "请换一个分组名称";
                destination=Library.Under(parent,name);
                return old==null?lib.CreateGroup(parent,name):lib.ChangeGroup(old,destination);
            });
            w.Loaded+=(s,e)=>{input.Focus();input.SelectAll();};
            if(w.ShowDialog()==true)FinishGroupChange(old,destination);
        }
        void Edit(Item item){
            var panel=new StackPanel();var name=Field(item.Name);
            panel.Children.Add(Label("显示名称"));panel.Children.Add(name);
            panel.Children.Add(Label("所属分组（可多选，全部取消即为未分组）"));
            var options=new WrapPanel();
            var checks=new List<CheckBox>();
            foreach(var group in lib.Tree().Where(g=>g!=Library.Other)){
                var check=Check("",item.InGroup(group));
                var groupPath=Txt(group,13);groupPath.MaxWidth=334;
                check.Content=groupPath;check.Tag=group;check.ToolTip=group;
                check.Margin=new Thickness(2,6,16,6);
                options.Children.Add(check);checks.Add(check);
            }
            panel.Children.Add(options);panel.Children.Add(Label("原始位置"));
            var path=Txt(item.Source,13,"#BCCAE1");path.TextWrapping=TextWrapping.Wrap;panel.Children.Add(path);
            panel.Children.Add(Label("累计启动 "+item.Count+" 次   ·   "+item.Recent));
            var w=Dialog("编辑项目",panel,"保存",()=>{
                if(name.Text.Trim()=="")return "请输入名称";
                item.Name=name.Text.Trim();
                item.Memberships=checks.Where(x=>x.IsChecked==true).Select(x=>(string)x.Tag).ToList();
                return null;
            },465);
            if(w.ShowDialog()==true)Commit();
        }
        void Settings(){
            var panel=new StackPanel();
            var hot=Check("使用 Ctrl + Alt + 空格 唤出星港",data.Hotkey);
            var hide=Check("启动项目后最小化窗口",data.HideAfter);
            var keep=Check("关闭窗口时保留在系统托盘",data.Tray);
            panel.Children.Add(hot);panel.Children.Add(hide);panel.Children.Add(keep);
            panel.Children.Add(Label("使用提示"));
            var tips=Txt("把卡片拖到左侧可加入多个分组。右键卡片可单独移出当前分组。要从整个库中移除，请打开「全部应用」并清空搜索。按 Ctrl + K 搜索，回车启动第一项。",13,"#CDD9EF");
            tips.TextWrapping=TextWrapping.Wrap;panel.Children.Add(tips);
            panel.Children.Add(Label("本机资料库"));
            var text=Txt("快捷方式会保留独立副本。普通文件和文件夹只记录路径，移动后需要重新添加。",13,"#CDD9EF");text.TextWrapping=TextWrapping.Wrap;panel.Children.Add(text);
            var folder=ActionButton(Caption("\uE8B7","打开资料库目录"),()=>Process.Start("explorer.exe","\""+lib.Root+"\""));
            folder.HorizontalAlignment=HorizontalAlignment.Left;folder.Margin=new Thickness(0,9,0,0);
            var shortcut=ActionButton(Caption("\uE710","添加到开始菜单"),()=>{
                try {
                    string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"星港启动器.lnk");
                    if(File.Exists(file)){MessageBox.Show("开始菜单中已有「星港启动器」，未修改原快捷方式。","星港启动器");return;}
                    dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                    dynamic entry=shell.CreateShortcut(file);
                    entry.TargetPath=typeof(Launcher).Assembly.Location;
                    entry.WorkingDirectory=Path.GetDirectoryName(typeof(Launcher).Assembly.Location);
                    entry.Save();
                    MessageBox.Show("已添加。按 Windows 键搜索「星港启动器」即可打开。","星港启动器");
                }catch(Exception ex){MessageBox.Show(ex.Message,"星港启动器");}
            });
            shortcut.Margin=folder.Margin;
            panel.Children.Add(Line(folder,shortcut));
            if(Dialog("设置",panel,"保存",()=>null,452).ShowDialog()==true){
                data.Hotkey=hot.IsChecked==true;data.Tray=keep.IsChecked==true;data.HideAfter=hide.IsChecked==true;
                Configure();Commit();
            }
        }
        void Picker(bool fromLibrary){
            var panel=new StackPanel();var query=Field();
            var selectedPaths=new HashSet<string>();
            string group=ActiveGroup;
            var existing=new HashSet<string>(data.Items.Where(x=>group==null||x.InGroup(group)).Select(x=>x.Key));
            var available=data.Items.Where(x=>!existing.Contains(x.Key)).ToDictionary(x=>x.Source);
            var choices=new StackPanel();
            var summary=Label("");var toggle=new Button{Height=32,Content="开始菜单"};
            var library=new Button{Height=32,Content="应用库",Visibility=Visible(group!=null)};
            var desktop=new Button{Height=32,Content="桌面"};
            var all=new Button{Height=32,Content="全选当前页"};var reset=new Button{Height=32,Content="清空"};
            var buttons=Line(library,desktop,toggle,all,reset);
            Button tab=fromLibrary&&group!=null?library:desktop;
            foreach(Button b in buttons.Children)b.Margin=new Thickness(0,0,7,0);
            panel.Children.Add(buttons);panel.Children.Add(Label("搜索项目"));panel.Children.Add(query);panel.Children.Add(summary);
            panel.Children.Add(new ScrollViewer{Content=choices,Height=Math.Min(318,Math.Max(130,SystemParameters.WorkArea.Height-385)),VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            List<string> paths=null,shown=null;
            Action status=()=>summary.Text="可添加 "+shown.Count+" 项    ·    已选择 "+selectedPaths.Count+" 项";
            Action draw=()=>{
                choices.Children.Clear();
                shown=paths.Where(p=>(tab==library?available[p].Name+" "+available[p].GroupLabel:Path.GetFileName(p))
                    .IndexOf(query.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0).ToList();
                status();
                if(shown.Count==0)choices.Children.Add(Label(query.Text.Trim()!=""?"没有匹配的项目":group==null?"没有可添加的快捷方式，库中已有的项目会自动跳过。":"没有可添加的项目，当前分组已有的项目会自动跳过。"));
                foreach(var p in shown){
                    var box=Check("",selectedPaths.Contains(p));box.ToolTip=p;
                    if(tab==library){
                        var item=available[p];
                        var icon=new Image{Width=23,Height=23,Margin=new Thickness(0,0,10,0)};
                        icons.Bind(icon,lib.Resolve(item));
                        var name=Txt(item.Name,13);name.Width=225;
                        var groups=Txt(item.GroupLabel,12,"#A4B6D2");groups.Width=145;
                        box.Content=Line(icon,name,groups);
                        box.ToolTip=item.Name+"  ·  "+item.GroupLabel+"\n"+p;
                    }else{
                        var label=Txt(Library.Title(p),13);label.MaxWidth=400;
                        box.Content=label;
                    }
                    box.Click+=(s,e)=>{if(box.IsChecked==true)selectedPaths.Add(p);else selectedPaths.Remove(p);status();};
                    choices.Children.Add(box);
                }
            };
            Action load=()=>{
                foreach(var b in new[]{library,desktop,toggle})b.Background=tab==b?Ink("#335087"):Brushes.Transparent;
                paths=tab==library?available.Values.OrderBy(x=>x.Name).Select(x=>x.Source).ToList():
                    Library.FindLinks(tab==toggle).Where(p=>!existing.Contains(Library.KeyOf(p))).OrderBy(p=>Path.GetFileName(p)).ToList();
                draw();
            };
            foreach(var b in new[]{library,desktop,toggle})b.Click+=(s,e)=>{tab=b;load();};
            all.Click+=(s,e)=>{selectedPaths.UnionWith(shown);draw();};
            reset.Click+=(s,e)=>{selectedPaths.Clear();draw();};
            query.TextChanged+=(s,e)=>draw();load();
            var w=Dialog(group==null?"批量导入":"添加到「"+Library.Leaf(group)+"」",panel,group==null?"导入":"添加",()=>selectedPaths.Count==0?"请先勾选要添加的项目":null,530);
            if(w.ShowDialog()==true)AddFiles(selectedPaths.ToArray());
        }
    }
}
