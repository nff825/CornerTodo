using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

namespace CornerTodo
{
    /// <summary>Shared, resolution-independent artwork for the panel and its menus.</summary>
    internal static class MenuDesign
    {
        private static readonly Dictionary<string, string> Paths = new Dictionary<string, string> {
            {"left","M15,5 L8,12 15,19"}, {"up","M5,15 L12,8 19,15"},
            {"down","M5,9 L12,16 19,9"},
            {"right","M9,5 L16,12 9,19"},
            {"plus","M12,4 L12,20 M4,12 L20,12"},
            {"calendar","M6,5H18Q21,5 21,8V18Q21,21 18,21H6Q3,21 3,18V8Q3,5 6,5 M3,10H21 M8,3V7 M16,3V7 M8,14H10 M14,14H16 M8,17H10"},
            {"grid","M4,4H10V10H4Z M14,4H20V10H14Z M4,14H10V20H4Z M14,14H20V20H14Z"},
            {"done","M20,12A8,8 0 1 1 16,5 M8,11L11,14 20,5"},
            {"repeat","M4,10V8Q4,5 7,5H20L17,2 M17,8L20,5 M20,14V16Q20,19 17,19H4L7,22 M7,16L4,19"},
            {"files","M3,7Q3,5 5,5H10L12,8H19Q21,8 21,10V18Q21,20 19,20H5Q3,20 3,18Z"},
            {"look","M3,12A9,9 0 1 1 21,12Q21,16 18,16H15Q13,16 14,19Q15,22 10,21Q3,20 3,12Z M7,11h.6 M10,7h.6 M15,8h.6 M17,12h.6"},
            {"progress","M4,8H20Q22,8 22,10V14Q22,16 20,16H4Q2,16 2,14V10Q2,8 4,8Z M6,12H13"},
            {"display","M5,4H19Q21,4 21,6V15Q21,17 19,17H5Q3,17 3,15V6Q3,4 5,4Z M12,17V21 M8,21H16"},
            {"sliders","M3,7H8 M12,7H21 M8,7A2,2 0 1 0 12,7A2,2 0 1 0 8,7 M3,17H13 M17,17H21 M13,17A2,2 0 1 0 17,17A2,2 0 1 0 13,17"},
            {"power","M12,2V11 M6,6A8.5,8.5 0 1 0 18,6"},
            {"help","M3,12A9,9 0 1 1 21,12A9,9 0 1 1 3,12 M9,9Q9,6 12,6Q15,6 15,9Q15,11 12,12V13 M12,17V17.4"},
            {"exit","M11,3H5Q3,3 3,5V19Q3,21 5,21H11 M10,12H22 M17,7L22,12 17,17"},
            {"tick","M4,13L10,18 20,6"},
            {"trash","M3,6H21 M9,6V3H15V6 M6,7L7,21H17L18,7 M10,10V17 M14,10V17"},
            {"pen","M4,16L17,3 21,7 8,20 3,21Z M14,6L18,10"},
            {"pause","M8,5V19 M16,5V19"},
            {"stop","M5,5H19V19H5Z"}
        };

        internal static FrameworkElement Icon(string name, Brush color, double size = 17)
        {
            var canvas = new Canvas { Width = 24, Height = 24 };
            if (name == "more") {
                foreach (int x in new[] { 4, 12, 20 }) {
                    var dot = new Ellipse { Width = 3.6, Height = 3.6, Fill = color };
                    Canvas.SetLeft(dot, x - 1.8); Canvas.SetTop(dot, 10.2);
                    canvas.Children.Add(dot);
                }
            } else {
                bool arrow = name == "left" || name == "right" || name == "up" || name == "down" || name == "tick";
                canvas.Children.Add(new Path { Data = Geometry.Parse(Paths[name]), Stroke = color,
                    StrokeThickness = arrow ? 2.5 : 1.8, StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round });
            }
            return new Viewbox { Child = canvas, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false };
        }

        // Templates are parsed once. Keep native menu navigation, focus, check state and popup placement.
        private const string Namespaces = " xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' ";
        private const string Contents = @"
            <Border CornerRadius='9' BorderBrush='#C9DFE6' BorderThickness='1' Background='White' Padding='5'>
              <ScrollViewer Focusable='False' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'
                CanContentScroll='False'><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Cycle'/></ScrollViewer>
            </Border>";
        private static readonly ControlTemplate Surface = (ControlTemplate)XamlReader.Parse(
            "<ControlTemplate" + Namespaces + "TargetType='ContextMenu'>" + Contents + "</ControlTemplate>");
        private static readonly ControlTemplate Divider = (ControlTemplate)XamlReader.Parse(
            "<ControlTemplate" + Namespaces + "TargetType='Separator'><Border Background='#DBE7EC' Height='1' Margin='8,4'/></ControlTemplate>");
        private static readonly ControlTemplate Entry = (ControlTemplate)XamlReader.Parse(
            "<ControlTemplate" + Namespaces + @"TargetType='MenuItem'>
              <Grid>
                <Border x:Name='Row' CornerRadius='6' Background='Transparent' Padding='9,4' MinHeight='29'>
                  <Grid>
                    <Grid.ColumnDefinitions>
                      <ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/>
                      <ColumnDefinition Width='Auto'/><ColumnDefinition Width='Auto'/>
                    </Grid.ColumnDefinitions>
                    <Grid Width='18' Margin='0,0,10,0' x:Name='Symbol'>
                      <ContentPresenter ContentSource='Icon' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                      <Path x:Name='Check' Visibility='Collapsed' Data='M 2,8 L 6,12 15,3' Stroke='#087B7D' StrokeThickness='2'
                        StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' VerticalAlignment='Center'/>
                    </Grid>
                    <ContentPresenter Grid.Column='1' ContentSource='Header' VerticalAlignment='Center' RecognizesAccessKey='True'/>
                    <TextBlock Grid.Column='2' Margin='12,0,0,0' Text='{TemplateBinding InputGestureText}' FontSize='12'
                       Foreground='#537486' VerticalAlignment='Center'/>
                    <Path Grid.Column='3' Visibility='Collapsed' x:Name='Arrow' Data='M 1,1 L 6,6 1,11'
                       Stroke='#537486' StrokeThickness='1.4' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'
                       VerticalAlignment='Center' Margin='9,0,2,0'/>
                  </Grid>
                </Border>
                <Popup x:Name='PART_Popup' Placement='Right' HorizontalOffset='-2' VerticalOffset='-6' AllowsTransparency='True'
                   IsOpen='{Binding IsSubmenuOpen, RelativeSource={RelativeSource TemplatedParent}}'
                   Focusable='False' PopupAnimation='None'>" + Contents + @"</Popup>
              </Grid>
              <ControlTemplate.Triggers>
                <Trigger Property='HasItems' Value='True'><Setter TargetName='Arrow' Property='Visibility' Value='Visible'/></Trigger>
                <Trigger Property='IsChecked' Value='True'>
                  <Setter TargetName='Check' Property='Visibility' Value='Visible'/>
                  <Setter TargetName='Row' Property='Background' Value='#E6F5F4'/>
                  <Setter Property='Foreground' Value='#087777'/>
                  <Setter Property='FontWeight' Value='SemiBold'/>
                </Trigger>
                <Trigger Property='IsSubmenuOpen' Value='True'><Setter TargetName='Row' Property='Background' Value='#E8F5F5'/></Trigger>
                <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Row' Property='Background' Value='#D9EEEF'/></Trigger>
                <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Row' Property='Opacity' Value='0.54'/></Trigger>
                <Trigger Property='Tag' Value='startup-details'><Setter TargetName='Symbol' Property='Visibility' Value='Collapsed'/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate>");

        internal static void Apply(ContextMenu menu)
        {
            if (SystemParameters.HighContrast) return;
            menu.FontFamily = new FontFamily("Microsoft YaHei UI");
            menu.FontSize = 14; menu.Foreground = Theme.Ink;
            menu.Template = Surface; menu.SnapsToDevicePixels = true;
            menu.UseLayoutRounding = true;
            ApplyItems(menu.Items);
        }

        private static void ApplyItems(ItemCollection items)
        {
            foreach (object value in items) {
                var item = value as MenuItem;
                if (item == null) {
                    var separator = value as Separator;
                    if (separator != null) separator.Template = Divider;
                    continue;
                }
                item.Template = Entry;
                if (item.HasItems) ApplyItems(item.Items);
            }
        }
    }
}
