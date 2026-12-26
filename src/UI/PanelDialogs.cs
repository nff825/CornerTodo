using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CornerTodo
{
    internal sealed class DecisionDialog : Window
    {
        internal DecisionDialog(string heading, string subject, string result, string action)
        {
            Title = heading;
            Width = Math.Min(424, Math.Max(240, SystemParameters.WorkArea.Width - 24));
            MaxHeight = Math.Max(160, SystemParameters.WorkArea.Height - 24);
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = Brushes.White;
            FontFamily = new FontFamily("Microsoft YaHei UI");
            var root = new DockPanel { Margin = new Thickness(22, 18, 22, 18) };
            var cancel = new Button { Content = "取消", Style = Theme.FlatButton(), IsCancel = true, IsDefault = true,
                MinWidth = 72, Margin = new Thickness(0, 0, 9, 0), Foreground = Theme.Ink };
            var accept = new Button { Content = action, Style = Theme.PrimaryButton(), Background = Theme.Warning, BorderBrush = Theme.Warning };
            accept.Click += delegate { DialogResult = true; };
            var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 18, 0, 0) };
            footer.Children.Add(cancel); footer.Children.Add(accept);
            DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
            var content = new StackPanel();
            var name = Theme.Text(subject, 17, Theme.Warning); name.FontWeight = FontWeights.SemiBold;
            name.Margin = new Thickness(0, 0, 0, 8);
            content.Children.Add(name);
            content.Children.Add(Theme.Text(result, 14, Theme.Ink));
            root.Children.Add(new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
            Content = root;
            Loaded += delegate { Keyboard.Focus(cancel); };
        }
    }

    internal sealed class PanelHelp : Window
    {
        internal PanelHelp(string path)
        {
            EditorStyles.Apply(this);
            Title = "使用说明"; ShowInTaskbar = false;
            Width = 500; Height = 520; MinHeight = 260; MinWidth = 330;
            Background = Theme.Brush("#F4F9FB"); FontFamily = new FontFamily("Microsoft YaHei UI");
            var root = new DockPanel { Margin = new Thickness(20, 16, 20, 14) };
            var footer = new Button { Content = "关闭", IsCancel = true, Style = Theme.PrimaryButton(),
                HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
            var topics = new StackPanel();
            root.Children.Add(new ScrollViewer { Content = topics, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Style = Theme.PanelScrollViewer(), Foreground = Theme.Muted });
            Topic(topics, "pen", "记录与编辑", true,
                "按 Ctrl + N 添加待办，双击任务或右键编辑。点击圆圈完成或恢复，点击备注图标查看或修改备注。",
                "日期可以单独设置。时刻支持点选或输入，采用 24 小时制。按 Ctrl + Enter 保存。",
                "清单右上角可以切换截止时间优先或优先级优先。文件和文件夹可以拖到任务行，只会保存路径。");
            Topic(topics, "progress", "时间、完成进度与重复", false,
                "时间条随时间推进，到截止时满格。开启「跟踪完成进度」后，点击完成条或百分比可输入或拖动。回车保存，Esc 取消，保存 100% 会完成任务。",
                "在「进度显示」中选择清单进度条，或在收起后查看四象限平均进度。",
                "「按重复日期」指这一期按规则应生成的那天。即使周二才补建周一的任务，计划开始日期仍是周一。规则生效日决定从哪天开始匹配。",
                "在「重复任务」中管理规则、处理遗漏。新的一期从 0% 开始跟踪。");
            Topic(topics, "calendar", "截止与自动扩大", false,
                "距离截止不超过 6 小时为紧急。只设置截止日期时，当天结束后才逾期。",
                "在「面板行为」中开启「随截止时间扩大」后，面板以右上角为锚点放大，最大占桌面宽度的一半、高度约 72%。逾期时默认放大至上限。");
            Topic(topics, "display", "移动、显示与贴边", false,
                "按住空白处移动，拖动下方两角调整大小。自动扩大时只调整本轮大小，关闭自动扩大后可调整常态大小。",
                "「显示方式」可切换仅在桌面显示和悬浮置顶。两种模式分别记住自动扩大开关，悬浮默认使用常态大小。",
                "开启「面板行为 → 贴边自动收起」后，拖到主屏右侧并移开鼠标即可收起。点击胶囊展开，拖离右边缘可取消贴边。",
                "编辑或菜单打开时不会自动收起。贴边期间沿用显示方式，到期时不会自动展开。找不到面板时，双击程序或用「面板行为 → 恢复右上角位置」。");
            var data = Topic(topics, "files", "自启、备份与数据位置", false,
                "开机自启默认关闭，开启后在当前账号登录时启动。退出只结束本次运行，移动程序后需更新自启位置。",
                "从「数据与备份」可导出记录、导入旧数据或恢复历史备份。导入或恢复会先备份当前数据，再替换清单和设置。下方是当前存档路径。");
            data.Children.Add(new TextBox { Text = path, IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
                BorderThickness = new Thickness(0), Background = Background, Padding = new Thickness(7), Foreground = Theme.Muted, FontSize = 13 });
            Content = root;
        }

        private static StackPanel Topic(Panel parent, string icon, string heading, bool isOpen, params string[] paragraphs)
        {
            var body = new StackPanel { Margin = new Thickness(6, 6, 5, 0) };
            foreach (string p in paragraphs) {
                var line = Theme.Text(p, 14, Theme.Ink);
                line.Margin = new Thickness(0, 3, 0, 7); line.LineHeight = 22; body.Children.Add(line);
            }
            var label = new StackPanel { Orientation = Orientation.Horizontal };
            label.Children.Add(MenuDesign.Icon(icon, Theme.Accent, 18));
            var title = Theme.Text(heading, 15, Theme.Ink); title.Margin = new Thickness(7, 0, 0, 0);
            title.FontWeight = FontWeights.SemiBold; label.Children.Add(title);
            var expander = new Expander { Header = label, Content = body, IsExpanded = isOpen };
            System.Windows.Automation.AutomationProperties.SetName(expander, heading);
            parent.Children.Add(new Border { Child = expander, Background = Brushes.White, BorderBrush = Theme.Brush("#D8E6EB"),
                BorderThickness = new Thickness(1), Padding = new Thickness(10), CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 6, 8) });
            return body;
        }
    }
}
