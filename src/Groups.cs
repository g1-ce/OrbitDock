using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Orbit {
    partial class Launcher {
        readonly HashSet<string> expanded=new HashSet<string>();

        void GroupRows(string parent,int depth){
            foreach(string child in lib.Children(parent))
                Nav(child,data.Items.Count(x=>x.InGroup(child)),true,depth);
        }
        void RevealGroup(string key){
            var rows=Get<StackPanel>("GroupNav");
            var row=rows.Children.OfType<Button>().FirstOrDefault(b=>(string)b.Tag==key);
            if(row!=null){rows.UpdateLayout();row.BringIntoView();}
        }
        void Up(){
            if(ActiveGroup!=null)Go(Library.Parent(page));
        }
        void ManageGroup(Button button,string key){
            button.ToolTip=key+"\n拖到其他分组可嵌套，拖到左栏空白处可移到顶层。右键管理分组。";
            EnableLibraryDrag(button);
            AcceptFiles(button,key);
            button.MouseRightButtonUp+=(s,e)=>{
                e.Handled=true;
                Menu(null,
                    Choice("\uE8F4","新建子组",()=>GroupEditor(null,key)),
                    Choice("\uE8DE","移动到…",()=>MoveGroup(key)),
                    Choice("\uE70F","重命名分组",()=>GroupEditor(key)),
                    Choice("\uE74D","删除分组",()=>{
                        if(!Confirm("删除分组「"+key+"」？\n子组会保留并上移一级。本组应用仍保留在库中和其他分组里。"))return;
                        string error=lib.ChangeGroup(key,null);
                        if(error!=null){Warn(error);return;}
                        FinishGroupChange(key,null);
                    }));
            };
        }
        void FinishGroupChange(string old,string destination,bool showParent=false){
            if(old!=null){
                foreach(string path in expanded.Where(path=>Library.Within(path,old)).ToArray()){
                    expanded.Remove(path);
                    if(destination!=null)expanded.Add(destination+path.Substring(old.Length));
                    else if(path!=old)expanded.Add(Library.Under(Library.Parent(old),path.Substring(old.Length+Library.Divider.Length)));
                }
            }
            // Leave newly created child folders visible so another can be added beside them.
            if(destination==null)page=Library.Within(page,old)?Library.Parent(old):page;
            else if((old==null||showParent)&&Library.Parent(destination)!="")page=Library.Parent(destination);
            else page=destination;
            expanded.UnionWith(lib.Ancestors(page));
            if(lib.Children(page).Any()&&page!="")expanded.Add(page);
            Search.Clear();Commit(true);
            RevealGroup(destination??page);
            if(showParent&&page!=destination){
                var card=Get<WrapPanel>("Folders").Children.OfType<Button>().FirstOrDefault(b=>(string)b.Tag==destination);
                if(card!=null){card.UpdateLayout();card.BringIntoView();}
            }
        }
        void MoveGroup(string key){
            var panel=new StackPanel();
            var label=Label("将「"+Library.Leaf(key)+"」和它的子组一起移到");label.TextWrapping=TextWrapping.Wrap;
            panel.Children.Add(label);
            string chosen=null;
            foreach(var parent in new[]{""}.Concat(lib.Tree().Where(g=>g!=Library.Other&&!Library.Within(g,key)))){
                bool same=parent==Library.Parent(key);
                var caption=Txt((parent==""?"我的分组（顶层）":parent)+(same?"  ·  当前位置":""),14,same?"#8394AD":"#E1EBFC");
                caption.TextWrapping=TextWrapping.Wrap;
                var option=new RadioButton{Content=caption,IsEnabled=!same,Margin=new Thickness(2,8,4,8),
                    VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(6,0,0,0)};
                option.Checked+=(s,e)=>chosen=parent;
                panel.Children.Add(option);
            }
            string destination=null;
            var dialog=Dialog("移动分组",panel,"移动",()=>{
                if(chosen==null)return "请选择新的上级分组";
                destination=Library.Under(chosen,Library.Leaf(key));
                return lib.ChangeGroup(key,destination);
            },460);
            if(dialog.ShowDialog()==true)FinishGroupChange(key,destination);
        }
        void ShowFolders(){
            var panel=Get<WrapPanel>("Folders");
            var trail=Get<WrapPanel>("Trail");
            panel.Children.Clear();trail.Children.Clear();
            Get<StackPanel>("FolderArea").Visibility=Visible(ActiveGroup!=null);
            if(ActiveGroup==null)return;
            Btn("Up").ToolTip=Library.Parent(page)==""?"返回全部应用  Alt + ←":"返回上一级  Alt + ←";
            foreach(string path in lib.Ancestors(page).Reverse()){
                var label=Txt(Library.Leaf(path),14,"#A4B9DF");label.MaxWidth=148;
                var jump=ActionButton(label,()=>Go(path),32);jump.Tag=path;jump.ToolTip=path;
                trail.Children.Add(jump);
                var arrow=Ico("\uE76C",11,"#7185A9");arrow.Margin=new Thickness(1,0,3,0);
                trail.Children.Add(arrow);
            }
            var heading=Txt(Library.Leaf(page),21,"#F2F6FF");
            heading.FontWeight=FontWeights.Bold;heading.Margin=new Thickness(6,0,0,0);heading.ToolTip=page;
            heading.MaxWidth=430;
            trail.Children.Add(heading);
            foreach(string key in lib.Children(page))panel.Children.Add(FolderTile(key));
            panel.Children.Add(FolderTile(null));
        }
        static Grid FolderArt(bool add){
            var icon=new Grid{Width=46,Height=42,VerticalAlignment=VerticalAlignment.Center};
            icon.Children.Add(new Path{
                Data=Geometry.Parse("M1,9 Q1,4 6,4 L16,4 Q18,4 20,6 L24,10 L40,10 Q45,10 45,15 L45,33 Q45,38 40,38 L6,38 Q1,38 1,33 Z"),
                Fill=Ink(add?"#354967":"#456DCF")
            });
            icon.Children.Add(new Border{Margin=new Thickness(5,12,5,9),Background=Ink(add?"#5C7499":"#CBE4FF"),CornerRadius=new CornerRadius(2)});
            icon.Children.Add(new Path{
                Data=Geometry.Parse("M0,19 Q0,15 4,15 L42,15 Q46,15 46,19 L44,35 Q44,39 39,39 L7,39 Q2,39 2,35 Z"),
                Fill=new LinearGradientBrush(Ink(add?"#4D6A94":"#83CBFF").Color,Ink(add?"#354F79":"#4381EA").Color,90)
            });
            if(add){
                var plus=Ico("\uE710",15,"#ECF4FF");plus.HorizontalAlignment=HorizontalAlignment.Center;
                plus.Margin=new Thickness(0,12,0,0);icon.Children.Add(plus);
            }
            return icon;
        }
        Button FolderTile(string key){
            bool add=key==null;
            var row=new DockPanel();
            var icon=FolderArt(add);icon.Margin=new Thickness(0,0,13,0);
            row.Children.Add(icon);
            if(!add){
                var arrow=Ico("\uE76C",12,"#879FC2");DockPanel.SetDock(arrow,Dock.Right);
                arrow.Margin=new Thickness(6,0,0,0);row.Children.Add(arrow);
            }
            var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            var title=Txt(add?"新建子组":Library.Leaf(key),15,add?"#ADCBFC":"#E8F2FF");
            title.FontWeight=FontWeights.SemiBold;labels.Children.Add(title);
            if(!add){
                int count=lib.Children(key).Count();
                string stats=data.Items.Count(x=>x.InGroup(key))+" 个应用"+(count==0?"":"  ·  "+count+" 个子组");
                var detail=Txt(stats,12,"#94A9C8");detail.Margin=new Thickness(0,4,0,0);labels.Children.Add(detail);
            }
            row.Children.Add(labels);
            var tile=ActionButton(row,()=>{if(add)GroupEditor(null,page);else Go(key);},83);
            tile.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            tile.Margin=new Thickness(6,0,6,12);tile.Padding=new Thickness(15,0,13,0);
            tile.Tag=key;tile.Background=Ink(add?"#161F31":"#1B2941");tile.BorderBrush=Ink(add?"#344968":"#2A405F");
            if(!add)ManageGroup(tile,key);
            else tile.ToolTip="在「"+page+"」中新建子组";
            return tile;
        }
    }
}
