# ADR 0009 · WinUI 3 desktop migration

Accepted 2026-12-02. Owner ESTI development.

ESTI will migrate its Windows presentation layer from WPF to WinUI 3. Keep one native window and a project sidebar that holds project, office and resource navigation, with workbook commands on the Projects and Project details pages, and Carbon semantic colors and IBM Plex typography. Use WinUI framework controls, theme resources, keyboard behavior and UI Automation. Retain the brand mark in the sidebar footer.

The WinUI host uses the existing application contracts and SQLite adapters. Projects, approved estimates, rate snapshots and agreements remain compatible. Keep installed and portable paths and retain app-local deployment of the desktop runtime. Use the stable, serviced Windows App SDK. [Microsoft release channels](https://learn.microsoft.com/windows/apps/windows-app-sdk/release-channels) · [Unpackaged deployment](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/unpackage-winui-app)

Use only built-in WinUI 3 controls and panels for ESTI screens, with native Windows system dialogs for file selection. Compose screens from stock controls using XAML or code, and retain their default control templates and automation peers. Theme resources, typography, branding assets and data templates composed of built-in controls are allowed. Custom controls, custom-drawn widgets, third-party control libraries, and embedded WPF or web UI are excluded. If a ported workflow has no direct WinUI equivalent, design it with the available stock controls and verify the workflow against the migration gates.

Port and verify the startup shell and projects first, then office directories and RateCard, followed by agreements and the estimate, measurement, drawing, pricing and report workflows. Replace WPF in the distribution only after the WinUI candidate passes feature parity, workbook round-trip, accessibility, offline launch and relocation tests. Keep the existing Windows deliverable available during verification. XAML Islands and browser hosting were considered. Both would add integration complexity and fail the native WinUI presentation requirement.
