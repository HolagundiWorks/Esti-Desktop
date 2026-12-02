# ADR 0009 · WinUI 3 desktop migration

Accepted 2026-12-02. Owner ESTI development.

ESTI will migrate its Windows presentation layer from WPF to WinUI 3. Keep one native window, the approved top menu and project sidebar, and Carbon semantic colors and IBM Plex typography. Use WinUI framework controls, theme resources, keyboard behavior and UI Automation. Retain the brand mark in the sidebar footer.

The WinUI host uses the existing application contracts and SQLite adapters. Projects, approved estimates, rate snapshots and agreements remain compatible. Keep installed and portable paths and retain app-local deployment of the desktop runtime. Use the stable, serviced Windows App SDK. [Microsoft release channels](https://learn.microsoft.com/windows/apps/windows-app-sdk/release-channels) · [Unpackaged deployment](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/unpackage-winui-app)

Port and verify the startup shell and projects first, then office directories and RateCard, followed by agreements and the estimate, measurement, drawing, pricing and report workflows. Replace WPF in the distribution only after the WinUI candidate passes feature parity, workbook round-trip, accessibility, offline launch and relocation tests. Keep the existing Windows deliverable available during verification. XAML Islands and browser hosting were considered. Both would add integration complexity and fail the native WinUI presentation requirement.
