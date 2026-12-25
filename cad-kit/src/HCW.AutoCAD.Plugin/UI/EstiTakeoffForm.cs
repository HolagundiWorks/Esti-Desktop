// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: 2026 Holgundi Consulting Works

using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using HCW.AutoCAD.Plugin.Logic;

namespace HCW.AutoCAD.Plugin.UI
{
    internal sealed class EstiTakeoffForm : CarbonForm
    {
        public string OpeningAction { get; private set; }

        public EstiTakeoffForm(IEnumerable<TakeoffEntry> stored)
        {
            Text = "ARTO takeoff schedule";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(940, 480);
            MinimumSize = new Size(700, 320);
            var entries = stored.Where(x => !x.Retired).OrderBy(x => x.Mark).ToList();
            var tabs = new TabControl { Dock = DockStyle.Fill };
            var members = Grid("Mark", "Floor", "Type", "Source handle", "Details");
            foreach (var x in entries.Where(x => x.Kind != "OP"))
                members.Rows.Add(x.Mark, x.Floor, x.Type, x.Source, x.Note);
            var openings = Grid("Mark", "Wall", "Type", "Width (mm)", "Height (mm)", "Sill (mm)", "Measurement");
            foreach (var x in entries.Where(x => x.Kind == "OP"))
                openings.Rows.Add(x.Mark, x.Parent, x.Type, x.Length * 1000, x.Height * 1000, x.Sill * 1000, x.Note);
            var openingPage = new TabPage("Openings");
            var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40 };
            foreach (var option in new[] { "Pick", "Manual" })
            {
                var button = new Button { Text = option == "Pick" ? "Pick from CAD…" : "Enter manually…", AutoSize = true };
                button.Click += (s, e) => { OpeningAction = option; Close(); };
                actions.Controls.Add(button);
            }
            openingPage.Controls.Add(openings);
            openingPage.Controls.Add(actions);
            var memberPage = new TabPage("Members, rooms and steel");
            memberPage.Controls.Add(members);
            tabs.TabPages.Add(openingPage);
            tabs.TabPages.Add(memberPage);
            Controls.Add(tabs);
        }

        private static DataGridView Grid(params string[] columns)
        {
            var grid = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                AllowUserToDeleteRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells, RowHeadersVisible = false };
            foreach (string column in columns) grid.Columns.Add(column, column);
            return grid;
        }
    }
}
