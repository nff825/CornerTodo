using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace CornerTodo
{
    // Scoped to the opt-in dialog root. Keep native high-contrast styles and any explicit control styles.
    internal static class EditorStyles
    {
        [ThreadStatic] private static ResourceDictionary resources;

        internal static void Apply(FrameworkElement root)
        {
            if (SystemParameters.HighContrast) return;
            if (resources == null) resources = (ResourceDictionary)XamlReader.Parse(Controls);
            if (!root.Resources.MergedDictionaries.Contains(resources)) root.Resources.MergedDictionaries.Add(resources);
        }

        private const string Controls = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='CheckBox'>
    <Setter Property='Foreground' Value='#193C50'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
      <DockPanel Background='Transparent' MinHeight='22'>
        <Border x:Name='Box' Width='14' Height='14' BorderBrush='#7F9FAF' BorderThickness='1' CornerRadius='3'
                Background='White' Margin='0,0,6,0' VerticalAlignment='Center'>
          <Path x:Name='Mark' Visibility='Collapsed' HorizontalAlignment='Center' VerticalAlignment='Center'
                Stroke='White' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'
                StrokeThickness='1.6' Data='M 0,3 L 3,6 L 8,0'/>
        </Border>
        <ContentPresenter VerticalAlignment='Center' RecognizesAccessKey='True' Margin='{TemplateBinding Padding}'/>
      </DockPanel>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='#127D82'/></Trigger>
        <Trigger Property='IsChecked' Value='True'>
          <Setter TargetName='Box' Property='Background' Value='#117C83'/><Setter TargetName='Box' Property='BorderBrush' Value='#117C83'/>
          <Setter TargetName='Mark' Property='Visibility' Value='Visible'/>
        </Trigger>
        <Trigger Property='IsChecked' Value='{x:Null}'>
          <Setter TargetName='Mark' Property='Visibility' Value='Visible'/><Setter TargetName='Mark' Property='Data' Value='M 0,0 L 7,0'/>
          <Setter TargetName='Mark' Property='Stroke' Value='#117C83'/>
        </Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='#143E52'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.62'/><Setter TargetName='Box' Property='Background' Value='#E5F0F3'/><Setter TargetName='Mark' Property='Stroke' Value='#117C83'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='ComboBox'>
    <Setter Property='Foreground' Value='#193C50'/><Setter Property='Background' Value='White'/>
    <Setter Property='BorderBrush' Value='#B9D0DA'/><Setter Property='MinHeight' Value='29'/>
    <Setter Property='Padding' Value='7,4,3,4'/><Setter Property='ScrollViewer.CanContentScroll' Value='True'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'>
      <Grid x:Name='Grid'>
        <Border x:Name='Outer' BorderBrush='{TemplateBinding BorderBrush}' Background='{TemplateBinding Background}' BorderThickness='1' CornerRadius='5'/>
        <ToggleButton Focusable='False' ClickMode='Press'
                      IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'>
          <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>
            <Grid Background='Transparent'>
              <Path HorizontalAlignment='Right' VerticalAlignment='Center' Stroke='#537486' StrokeThickness='1.4'
                    StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'
                    Margin='0,0,7,0' Data='M 0,0 L 3,3 L 6,0'/>
            </Grid>
          </ControlTemplate></ToggleButton.Template>
        </ToggleButton>
        <Grid Margin='1,1,18,1'>
          <ContentPresenter x:Name='Display' IsHitTestVisible='False' VerticalAlignment='Center'
             Margin='{TemplateBinding Padding}' Content='{TemplateBinding SelectionBoxItem}'
             ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' ContentTemplateSelector='{TemplateBinding ItemTemplateSelector}'
             ContentStringFormat='{TemplateBinding SelectionBoxItemStringFormat}'/>
          <TextBox x:Name='PART_EditableTextBox' Visibility='Hidden' Background='Transparent' Foreground='{TemplateBinding Foreground}'
                   VerticalContentAlignment='Center' Padding='{TemplateBinding Padding}' IsReadOnly='{TemplateBinding IsReadOnly}'
                   FocusVisualStyle='{x:Null}' BorderThickness='0'>
            <TextBox.Template><ControlTemplate TargetType='TextBox'>
              <Border Background='{TemplateBinding Background}'>
                <ScrollViewer x:Name='PART_ContentHost' Focusable='False' HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='Hidden'/>
              </Border>
            </ControlTemplate></TextBox.Template>
          </TextBox>
        </Grid>
        <Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False'>
          <Border Background='White' BorderBrush='#B9D0DA' BorderThickness='1' CornerRadius='5' Padding='2'
                  MaxHeight='{TemplateBinding MaxDropDownHeight}' MinWidth='{Binding ActualWidth, ElementName=Grid}'>
            <ScrollViewer CanContentScroll='{TemplateBinding ScrollViewer.CanContentScroll}' VerticalScrollBarVisibility='Auto'>
              <ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained' SnapsToDevicePixels='True'/>
            </ScrollViewer>
          </Border>
        </Popup>
      </Grid>
      <ControlTemplate.Triggers>
        <Trigger Property='IsEditable' Value='True'>
          <Setter TargetName='Display' Property='Visibility' Value='Collapsed'/>
          <Setter TargetName='PART_EditableTextBox' Property='Visibility' Value='Visible'/>
        </Trigger>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Outer' Property='BorderBrush' Value='#498CA0'/></Trigger>
        <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='Outer' Property='BorderBrush' Value='#117C83'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Outer' Property='Background' Value='#EFF4F6'/><Setter Property='Opacity' Value='0.62'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
    <Style.Triggers><Trigger Property='IsEditable' Value='True'><Setter Property='IsTabStop' Value='False'/></Trigger></Style.Triggers>
  </Style>
  <Style TargetType='Expander'>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Expander'>
      <StackPanel>
        <ToggleButton Content='{TemplateBinding Header}' ContentTemplate='{TemplateBinding HeaderTemplate}'
                      Foreground='{TemplateBinding Foreground}' FontWeight='SemiBold'
                      IsChecked='{Binding IsExpanded, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'>
          <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>
            <DockPanel x:Name='Heading' Background='Transparent' MinHeight='26'>
              <Path x:Name='Arrow' Stroke='#117C83' StrokeThickness='1.7' StrokeLineJoin='Round'
                    StrokeStartLineCap='Round' StrokeEndLineCap='Round' VerticalAlignment='Center'
                    Margin='3,0,10,0' Data='M 0,0 L 4,4 L 0,8'/>
              <ContentPresenter VerticalAlignment='Center' RecognizesAccessKey='True'/>
            </DockPanel>
            <ControlTemplate.Triggers>
              <Trigger Property='IsChecked' Value='True'><Setter TargetName='Arrow' Property='Data' Value='M 0,0 L 4,4 L 8,0'/></Trigger>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Heading' Property='Background' Value='#EDF7F7'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate></ToggleButton.Template>
        </ToggleButton>
        <ContentPresenter x:Name='Body' Visibility='Collapsed'/>
      </StackPanel>
      <ControlTemplate.Triggers>
        <Trigger Property='IsExpanded' Value='True'><Setter TargetName='Body' Property='Visibility' Value='Visible'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
</ResourceDictionary>";
    }
}
