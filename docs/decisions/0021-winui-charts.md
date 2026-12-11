# ADR 0021 WinUI chart library

Resolved 2026-12-11 for the WinUI design system rollout.

ESTI uses the MIT-licensed LiveChartsCore.SkiaSharpView 2.2.0 package for offline charts. WinUI presents the CPU-rendered output with a native Image and an accessible text equivalent. This keeps rendering independent of a WinUI swap chain. Hosted charts would add a browser or network dependency. The Windows App SDK experimental chart control would require changing the SDK release channel.

The WinUI project pins SkiaSharp.HarfBuzz to 4.150.1 to match the existing image stack. The normal and installer restores lock the full dependency graphs. The release builder collects package licence declarations and supplied notices into the installer. Public redistribution still follows the release qualification gate.

Charts display a limited set of already calculated values. The billing table and exported reports remain the sources of exact amounts. The chart uses Carbon resources for ink and series colors, Windows system colors in High Contrast, and a short Carbon Productive entrance only when Windows animations are enabled.

See the [LiveCharts2 package](https://www.nuget.org/packages/LiveChartsCore.SkiaSharpView/2.2.0) and [Carbon Productive motion](https://v10.carbondesignsystem.com/guidelines/motion/overview/).
