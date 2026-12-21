// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: 2026 Holgundi Consulting Works
// Generated from AORMS-UI eb82b5e48f6f59b8cac20d728ad3708b3d7d140f by build/Sync-CarbonTheme.ps1.

using System.Drawing;

namespace HCW.AutoCAD.Plugin.UI
{
    internal sealed class CarbonPalette
    {
        public static readonly CarbonPalette Light = new CarbonPalette(
            Color.FromArgb(0xF4, 0xF4, 0xF4),
            Color.FromArgb(0xFF, 0xFF, 0xFF),
            Color.FromArgb(0x16, 0x16, 0x16),
            Color.FromArgb(0xE0, 0xE0, 0xE0),
            Color.FromArgb(0x0F, 0x62, 0xFE),
            Color.FromArgb(0xFF, 0xFF, 0xFF));
        public static readonly CarbonPalette Dark = new CarbonPalette(
            Color.FromArgb(0x16, 0x16, 0x16),
            Color.FromArgb(0x26, 0x26, 0x26),
            Color.FromArgb(0xF4, 0xF4, 0xF4),
            Color.FromArgb(0x39, 0x39, 0x39),
            Color.FromArgb(0x78, 0xA9, 0xFF),
            Color.FromArgb(0x16, 0x16, 0x16));

        private CarbonPalette(Color background, Color surface, Color ink, Color border, Color accent, Color onAccent)
        {
            Background = background;
            Surface = surface;
            Ink = ink;
            Border = border;
            Accent = accent;
            OnAccent = onAccent;
        }

        public Color Background { get; }
        public Color Surface { get; }
        public Color Ink { get; }
        public Color Border { get; }
        public Color Accent { get; }
        public Color OnAccent { get; }
    }
}
