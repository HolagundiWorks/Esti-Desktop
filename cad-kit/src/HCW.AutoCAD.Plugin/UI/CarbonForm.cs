// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: 2026 Holgundi Consulting Works

using System.Drawing;
using System.Windows.Forms;

namespace HCW.AutoCAD.Plugin.UI
{
    /// <summary>Applies the shared Carbon palette while retaining native WinForms controls and host windowing.</summary>
    public abstract class CarbonForm : Form
    {
        protected override void OnLoad(System.EventArgs e)
        {
            // The kit is light only, like the other apps. Windows contrast themes keep their own colours.
            if (!SystemInformation.HighContrast)
            {
                Apply(this, CarbonPalette.Light);
                // One filled button per dialog: the one Enter presses.
                if (AcceptButton is Button main)
                {
                    main.FlatStyle = FlatStyle.Flat;
                    main.FlatAppearance.BorderSize = 0;
                    main.BackColor = CarbonPalette.Light.Accent;
                    main.ForeColor = CarbonPalette.Light.OnAccent;
                }
            }
            base.OnLoad(e);
        }

        private static void Apply(Control control, CarbonPalette palette)
        {
            if (control is DataGridView grid)
            {
                grid.BackgroundColor = palette.Background;
                grid.GridColor = palette.Border;
                grid.DefaultCellStyle.BackColor = palette.Surface;
                grid.DefaultCellStyle.ForeColor = palette.Ink;
                grid.DefaultCellStyle.SelectionBackColor = palette.Accent;
                grid.DefaultCellStyle.SelectionForeColor = palette.OnAccent;
                grid.EnableHeadersVisualStyles = false;
                grid.ColumnHeadersDefaultCellStyle.BackColor = palette.Background;
                grid.ColumnHeadersDefaultCellStyle.ForeColor = palette.Ink;
                return;
            }

            if (control is TabPage tab) tab.UseVisualStyleBackColor = false;
            if (control is Form || control is Panel || control is TabPage || control is GroupBox || control is Label)
            {
                control.BackColor = control is Form ? palette.Background : palette.Surface;
                control.ForeColor = palette.Ink;
            }
            if (control is TextBoxBase || control is ComboBox || control is ListBox || control is NumericUpDown)
            {
                control.BackColor = palette.Surface;
                control.ForeColor = palette.Ink;
            }
            // Native button and check controls keep their system state rendering and contrast.
            if (control is CheckBox || control is RadioButton) control.ForeColor = palette.Ink;
            else if (control is ButtonBase) control.ForeColor = SystemColors.ControlText;
            foreach (Control child in control.Controls) Apply(child, palette);
        }
    }
}