using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Orbit {
    partial class Launcher {
        Button dragSource;
        Border highlight;
        Item draggedItem;
        Cursor oldCursor;
        DispatcherTimer scrollDrag;
        Grid dragRoot;
        Border rootDrop,paneDrop,badge;
        TextBlock dragTitle,dragDetail;

        void InitLibraryDragging(){
            dragRoot=Get<Grid>("Root");
            rootDrop=Get<Border>("RootDrop");paneDrop=Get<Border>("PaneDrop");
            badge=Get<Border>("DragBadge");
            dragTitle=Get<TextBlock>("DragTitle");dragDetail=Get<TextBlock>("DragDetail");
            scrollDrag=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(45)};
            scrollDrag.Tick+=(s,e)=>ScrollWhileDragging();
            win.PreviewMouseMove+=(s,e)=>{
                if(dragSource==null)return;
                e.Handled=true;
                if(e.LeftButton!=MouseButtonState.Pressed)EndLibraryDrag(null);
                else PreviewLibraryDrop(e.GetPosition(dragRoot));
            };
            win.PreviewMouseLeftButtonUp+=(s,e)=>{
                if(dragSource==null)return;
                e.Handled=true;EndLibraryDrag(e.GetPosition(dragRoot));
            };
            win.PreviewMouseRightButtonDown+=(s,e)=>{
                if(dragSource!=null){e.Handled=true;EndLibraryDrag(null);}
            };
            win.Deactivated+=(s,e)=>{HighlightButton(null);EndLibraryDrag(null);};
            win.LostMouseCapture+=(s,e)=>{
                if(e.OriginalSource==win)EndLibraryDrag(null);
            };
        }
        void EnableLibraryDrag(Button button,Item item=null){
            Point? origin=null;
            button.PreviewMouseLeftButtonDown+=(s,e)=>origin=e.GetPosition(dragRoot);
            button.PreviewMouseLeftButtonUp+=(s,e)=>origin=null;
            button.LostMouseCapture+=(s,e)=>origin=null;
            button.PreviewMouseMove+=(s,e)=>{
                if(!origin.HasValue||!button.IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed)return;
                var point=e.GetPosition(dragRoot);
                var delta=point-origin.Value;
                if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance&&
                   Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
                origin=null;
                // Transfer capture from the pressed button to suppress its normal click.
                if(!win.CaptureMouse())return;
                e.Handled=true;
                BeginLibraryDrag(button,item);
                PreviewLibraryDrop(point);
                scrollDrag.Start();
            };
        }
        internal void BeginLibraryDrag(Button source,Item item=null){
            dragSource=source;
            draggedItem=item;
            oldCursor=Mouse.OverrideCursor;
            dragTitle.Text=item==null?"移动「"+Library.Leaf((string)source.Tag)+"」":"添加「"+item.Name+"」";
            source.Opacity=0.52;
            Get<Border>("Toast").Visibility=Visibility.Collapsed;
            badge.Visibility=Visibility.Visible;
            rootDrop.Visibility=Visible(item==null);
            rootDrop.UpdateLayout();
        }
        // null means outside a destination. An empty path means the top level.
        string DropParent(Point point,out Button target){
            target=null;
            for(var node=dragRoot.InputHitTest(point) as DependencyObject;node!=null;){
                if(node is ScrollBar)return null;
                if(node is Button b){
                    if(b.Tag is string path&&(data.Groups.Contains(path)||(draggedItem!=null&&path=="*"))){
                        if(path==Library.Other)return null;
                        target=b;return path;
                    }
                    if(Get<Border>("Sidebar").IsAncestorOf(b))return null;
                }
                if(node==Get<Border>("Sidebar"))return draggedItem==null?"":null;
                if(node==Get<ScrollViewer>("Scroller"))return draggedItem==null?ActiveGroup:null;
                node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node);
            }
            return null;
        }
        string DropError(string source,string parent,Item item){
            if(item!=null){
                if(parent==null)return "拖到分组、子组文件夹或我的收藏";
                if(parent=="*")return item.Star?"已经收藏":null;
                return item.InGroup(parent)?"已在「"+parent+"」中":null;
            }
            if(parent==null)return "拖到分组、本组应用或左栏空白处";
            if(Library.Within(parent,source))return "不能移到自身或自己的子组中";
            if(Library.Parent(source)==parent)return parent==""?"已经是顶层分组":"已在该分组中";
            if(data.Groups.Contains(Library.Under(parent,Library.Leaf(source))))return "这里已有同名分组，请先重命名";
            return null;
        }
        // Keep selection and theme brushes untouched. There is only one live drop overlay.
        void HighlightButton(Button button){
            var overlay=button==null?null:button.Template.FindName("DropGlow",button) as Border;
            if(overlay==highlight)return;
            if(highlight!=null)highlight.Visibility=Visibility.Collapsed;
            highlight=overlay;
            if(highlight!=null)highlight.Visibility=Visibility.Visible;
        }
        void HighlightDestination(Button button,bool top,bool pane){
            HighlightButton(button);
            paneDrop.Visibility=Visible(pane);
            if(rootDrop.Tag is bool active&&active==top)return;
            rootDrop.Tag=top;
            rootDrop.Background=Ink(top?"#295388":"#1A2B46");
            rootDrop.BorderBrush=Ink(top?"#95D3FF":"#456494");
        }
        internal void PreviewLibraryDrop(Point point){
            var parent=DropParent(point,out Button button);
            string error=DropError((string)dragSource.Tag,parent,draggedItem);
            bool ok=error==null;
            HighlightDestination(ok?button:null,ok&&parent=="",ok&&parent!=""&&button==null);
            Mouse.OverrideCursor=ok?Cursors.SizeAll:Cursors.No;
            dragDetail.Text=error??(draggedItem!=null?"松开加入「"+(parent=="*"?"我的收藏":parent)+"」":
                parent==""?"松开移到顶层":"松开移入「"+parent+"」");
            dragDetail.Foreground=Ink(ok?"#B2D6FF":"#FFCA99");
            badge.Measure(new Size(335,double.PositiveInfinity));
            var size=badge.DesiredSize;
            double x=point.X+17,y=point.Y+19;
            if(x+size.Width>dragRoot.ActualWidth-8)x=point.X-size.Width-15;
            if(y+size.Height>dragRoot.ActualHeight-8)y=point.Y-size.Height-15;
            Canvas.SetLeft(badge,Math.Max(8,x));Canvas.SetTop(badge,Math.Max(8,y));
        }
        void ScrollWhileDragging(){
            if(dragSource==null)return;
            foreach(string name in new[]{"GroupScroll","Scroller"}){
                var viewer=Get<ScrollViewer>(name);
                var p=Mouse.GetPosition(viewer);
                if(viewer.ScrollableHeight<=0||p.X<0||p.X>=viewer.ActualWidth||p.Y<0||p.Y>=viewer.ActualHeight)continue;
                double dy=p.Y<18?-12:p.Y>viewer.ActualHeight-18?12:0;
                if(dy==0)return;
                double next=Math.Max(0,Math.Min(viewer.ScrollableHeight,viewer.VerticalOffset+dy));
                if(next==viewer.VerticalOffset)return;
                viewer.ScrollToVerticalOffset(next);viewer.UpdateLayout();
                PreviewLibraryDrop(Mouse.GetPosition(dragRoot));
                return;
            }
        }
        internal void EndLibraryDrag(Point? release){
            if(dragSource==null)return;
            string source=(string)dragSource.Tag;
            var item=draggedItem;
            // Read the destination before removing the temporary top-level drop zone.
            string parent=release.HasValue?DropParent(release.Value,out _):null;
            scrollDrag.Stop();
            var pressed=dragSource;
            dragSource.Opacity=1;dragSource=null;draggedItem=null;
            HighlightDestination(null,false,false);
            rootDrop.Visibility=badge.Visibility=Visibility.Collapsed;
            Mouse.OverrideCursor=oldCursor;
            if(win.IsMouseCaptured)win.ReleaseMouseCapture();
            if(pressed.IsKeyboardFocused)Keyboard.ClearFocus();
            if(parent==null)return;
            string error=DropError(source,parent,item);
            if(error!=null){Notice(error);return;}
            if(item!=null){
                if(parent=="*")item.Star=true;else item.Join(parent);
                Commit();Notice("已加入「"+PageName(parent)+"」");
                return;
            }
            string destination=Library.Under(parent,Library.Leaf(source));
            error=lib.ChangeGroup(source,destination);
            if(error!=null){Warn(error);return;}
            FinishGroupChange(source,destination,true);
            Notice("「"+Library.Leaf(source)+"」已移到"+(parent==""?"顶层":"「"+parent+"」"));
        }
    }
}
