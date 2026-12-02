# Carbon surfaces, IBM Plex and platform control states

<Application x:Class="Esti.WinUI.App"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <Application.Resources>
        <ResourceDictionary>
            <ResourceDictionary.MergedDictionaries>
                <XamlControlsResources xmlns="using:Microsoft.UI.Xaml.Controls" />
            </ResourceDictionary.MergedDictionaries>
            <ResourceDictionary.ThemeDictionaries>
                <ResourceDictionary x:Key="Light">
                    <SolidColorBrush x:Key="EstiBackground" Color="#F4F4F4" />
                    <SolidColorBrush x:Key="EstiLayer" Color="#FFFFFF" />
                    <SolidColorBrush x:Key="EstiBorder" Color="#C6C6C6" />
                    <BitmapImage x:Key="EstiBrandImage" UriSource="ms-appx:///Assets/esti-light.png" />
                </ResourceDictionary>
                <ResourceDictionary x:Key="Default">
                    <SolidColorBrush x:Key="EstiBackground" Color="#161616" />
                    <SolidColorBrush x:Key="EstiLayer" Color="#262626" />
                    <SolidColorBrush x:Key="EstiBorder" Color="#525252" />
                    <BitmapImage x:Key="EstiBrandImage" UriSource="ms-appx:///Assets/esti-dark.png" />
                </ResourceDictionary>
                <ResourceDictionary x:Key="HighContrast">
                    <SolidColorBrush x:Key="EstiBackground" Color="{ThemeResource SystemColorWindowColor}" />
                    <SolidColorBrush x:Key="EstiLayer" Color="{ThemeResource SystemColorWindowColor}" />
                    <SolidColorBrush x:Key="EstiBorder" Color="{ThemeResource SystemColorWindowTextColor}" />
                    <BitmapImage x:Key="EstiBrandImage" UriSource="ms-appx:///Assets/esti-dark.png" />
                </ResourceDictionary>
            </ResourceDictionary.ThemeDictionaries>
            <FontFamily x:Key="EstiFont">ms-appx:///Assets/IBMPlexSans-Regular.ttf#IBM Plex Sans</FontFamily>
            <Style x:Key="WorkspaceHeading" TargetType="TextBlock" BasedOn="{StaticResource TitleTextBlockStyle}">
                <Setter Property="FontFamily" Value="{StaticResource EstiFont}" />
                <Setter Property="FontSize" Value="32" />
                <Setter Property="Margin" Value="0,0,0,4" />
                <Setter Property="TextWrapping" Value="Wrap" />
            </Style>
            <Style x:Key="WorkspaceSectionHeading" TargetType="TextBlock" BasedOn="{StaticResource SubtitleTextBlockStyle}">
                <Setter Property="FontFamily" Value="{StaticResource EstiFont}" />
                <Setter Property="TextWrapping" Value="Wrap" />
            </Style>
            <Style x:Key="WorkspacePanel" TargetType="Border">
                <Setter Property="BorderBrush" Value="{ThemeResource EstiBorder}" />
                <Setter Property="BorderThickness" Value="1" />
                <Setter Property="CornerRadius" Value="8" />
                <Setter Property="Padding" Value="16" />
            </Style>
            <DataTemplate x:Key="RateRowTemplate">
                <Border BorderBrush="{ThemeResource EstiBorder}" BorderThickness="0,0,0,1">
                    <StackPanel Spacing="6" Padding="4,12">
                        <TextBlock Text="{Binding Title}" FontWeight="SemiBold" TextWrapping="Wrap" />
                        <TextBlock Text="{Binding Parents}" TextWrapping="Wrap" Visibility="{Binding ParentVisible}" />
                        <TextBlock Text="{Binding Specification}" TextWrapping="Wrap" Visibility="{Binding ParentHidden}" />
                        <TextBlock Text="{Binding Specification}" TextWrapping="Wrap" Visibility="{Binding ParentVisible}" FontWeight="Bold" />
                        <TextBlock Text="{Binding Metadata}" TextWrapping="Wrap" Style="{StaticResource CaptionTextBlockStyle}"
                                   Foreground="{ThemeResource TextFillColorSecondaryBrush}" />
                    </StackPanel>
                </Border>
            </DataTemplate>
        </ResourceDictionary>
    </Application.Resources>
</Application>
