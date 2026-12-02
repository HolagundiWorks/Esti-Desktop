# ProjectWindow and desktop shell

<Window x:Class="Esti.WinUI.ProjectWindow"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <Grid x:Name="ShellRoot" Background="{ThemeResource EstiBackground}">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>
        <Grid.KeyboardAccelerators>
            <KeyboardAccelerator Key="F6" Invoked="FocusWorkspace" />
        </Grid.KeyboardAccelerators>
        <Grid Padding="12,8,12,4" ColumnSpacing="4"
              AutomationProperties.Name="ESTI main menu">
            <Grid.Resources>
                <Style TargetType="Button" BasedOn="{StaticResource SubtleButtonStyle}">
                    <Setter Property="MinHeight" Value="40" />
                    <Setter Property="MinWidth" Value="0" />
                    <Setter Property="Padding" Value="6,4" />
                    <Setter Property="HorizontalAlignment" Value="Stretch" />
                    <Setter Property="VerticalAlignment" Value="Stretch" />
                    <Setter Property="HorizontalContentAlignment" Value="Center" />
                </Style>
            </Grid.Resources>
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*" />
                <ColumnDefinition Width="*" />
                <ColumnDefinition Width="*" />
                <ColumnDefinition Width="*" />
                <ColumnDefinition Width="*" />
            </Grid.ColumnDefinitions>
            <Button>
                <TextBlock Text="Projects" TextWrapping="Wrap" TextAlignment="Center" />
                <Button.Flyout>
                    <MenuFlyout Placement="Bottom">
                        <MenuFlyoutItem Text="Project list" Click="ShowProjectList" />
                        <MenuFlyoutSeparator />
                        <MenuFlyoutItem Text="New project" Click="NewProject" />
                        <MenuFlyoutItem Text="Open projectâ€¦" Click="OpenProject" />
                        <MenuFlyoutItem Text="Open as read-onlyâ€¦" Click="OpenReadOnly" />
                        <MenuFlyoutItem Text="Save project" Click="SaveProject" />
                        <MenuFlyoutItem Text="Save project asâ€¦" Click="DuplicateProject" />
                        <MenuFlyoutItem Text="Close project" Click="CloseProject" />
                        <MenuFlyoutSeparator />
                        <MenuFlyoutItem Text="Create backupâ€¦" Click="BackupProject" />
                        <MenuFlyoutItem Text="Restore backupâ€¦" Click="RestoreProject" />
                        <MenuFlyoutItem Text="Export project packageâ€¦" Click="ExportProjectPackage" />
                        <MenuFlyoutItem Text="Restore project packageâ€¦" Click="RestoreProjectPackage" />
                        <MenuFlyoutSeparator />
                        <MenuFlyoutItem Text="Export pinned resourcesâ€¦" Click="ExportResourcePackage" />
                        <MenuFlyoutItem Text="Import pinned resourcesâ€¦" Click="ImportResourcePackage" />
                    </MenuFlyout>
                </Button.Flyout>
            </Button>
            <Button Grid.Column="1" Click="ShowCompany">
                <TextBlock Text="Company settings" TextWrapping="Wrap" TextAlignment="Center" />
            </Button>
            <Button Grid.Column="2" Click="ShowClients">
                <TextBlock Text="Clients" TextWrapping="Wrap" TextAlignment="Center" />
            </Button>
            <Button Grid.Column="3" Click="ShowContractors">
                <TextBlock Text="Contractors" TextWrapping="Wrap" TextAlignment="Center" />
            </Button>
            <Button Grid.Column="4" Click="ShowRates">
                <TextBlock Text="RateCard" TextWrapping="Wrap" TextAlignment="Center" />
            </Button>
        </Grid>
        <NavigationView x:Name="Sidebar" Grid.Row="1" PaneDisplayMode="Auto"
                        IsSettingsVisible="True" IsBackButtonVisible="Collapsed"
                        IsPaneToggleButtonVisible="True"
                        CompactModeThresholdWidth="640" ExpandedModeThresholdWidth="960"
                        OpenPaneLength="224" SelectionChanged="SelectSection"
                        Background="{ThemeResource EstiBackground}" AutomationProperties.Name="Project navigation">
            <NavigationView.PaneHeader>
                <StackPanel x:Name="ProjectIdentity" Padding="16,12" Spacing="4" Visibility="Collapsed">
                    <TextBlock x:Name="ProjectTitle" FontFamily="{StaticResource EstiFont}" FontWeight="SemiBold" TextWrapping="Wrap" />
                    <TextBlock x:Name="ProjectNumber" Style="{StaticResource CaptionTextBlockStyle}" TextWrapping="Wrap"
                               Foreground="{ThemeResource TextFillColorSecondaryBrush}" />
                </StackPanel>
            </NavigationView.PaneHeader>
            <NavigationView.MenuItems>
                <NavigationViewItem x:Name="ProjectsLink" Content="Projects" Tag="projects" Icon="Folder" />
                <NavigationViewItem x:Name="DetailsLink" Content="Project details" Tag="details" Icon="Document" Visibility="Collapsed" />
                <NavigationViewItem x:Name="EstimatesLink" Content="Estimates" Tag="estimates" Icon="Calculator" Visibility="Collapsed" />
                <NavigationViewItem x:Name="AgreementLink" Content="Agreement" Tag="agreement" Icon="Contact" Visibility="Collapsed" />
            </NavigationView.MenuItems>
            <NavigationView.PaneCustomContent>
                <StackPanel x:Name="RateNavigation" Visibility="Collapsed" Padding="12,4" Spacing="4">
                    <ComboBox x:Name="RateVersions" Header="Rate version" DisplayMemberPath="Label" HorizontalAlignment="Stretch" SelectionChanged="RefreshRates" />
                    <Button Content="Materials" Tag="Materials" Click="ChooseRateCategory" HorizontalAlignment="Stretch" />
                    <Expander Header="Works" IsExpanded="True" HorizontalAlignment="Stretch">
                        <StackPanel Spacing="4">
                            <Button Content="Work items" Tag="Works" Click="ChooseRateCategory" />
                            <Button Content="Notes" Tag="Notes" Click="ChooseRateCategory" />
                            <ComboBox x:Name="RateChapters" Header="Work category" DisplayMemberPath="Value"
                                      SelectedValuePath="Key" SelectionChanged="RefreshRates" />
                        </StackPanel>
                    </Expander>
                    <Button Content="Labour" Tag="Labour" Click="ChooseRateCategory" HorizontalAlignment="Stretch" />
                    <Button Content="Hire charges" Tag="Hire charges" Click="ChooseRateCategory" HorizontalAlignment="Stretch" />
                </StackPanel>
            </NavigationView.PaneCustomContent>
            <NavigationView.PaneFooter>
                <Border Padding="16,12">
                    <Grid>
                        <Image x:Name="BrandImage" Source="{ThemeResource EstiBrandImage}" Height="48" HorizontalAlignment="Left"
                               AutomationProperties.Name="ESTI" />
                        <TextBlock x:Name="BrandLabel" Text="ESTI" FontWeight="SemiBold" Visibility="Collapsed"
                                   Foreground="{ThemeResource TextFillColorPrimaryBrush}" />
                    </Grid>
                </Border>
            </NavigationView.PaneFooter>
            <Border Background="{ThemeResource EstiLayer}" BorderBrush="{ThemeResource EstiBorder}"
                    BorderThickness="1" CornerRadius="12" Margin="8,4,12,4">
                <ContentControl x:Name="Workspace" HorizontalContentAlignment="Stretch" VerticalContentAlignment="Stretch"
                                AutomationProperties.LandmarkType="Main" AutomationProperties.Name="Workspace" />
            </Border>
        </NavigationView>
        <Border Grid.Row="2" Padding="16,8">
            <TextBlock x:Name="Status" Text="Ready" TextWrapping="Wrap"
                       Style="{StaticResource CaptionTextBlockStyle}"
                       AutomationProperties.LiveSetting="Polite" />
        </Border>
    </Grid>
</Window>
