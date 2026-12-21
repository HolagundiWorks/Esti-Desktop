// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: 2026 Holgundi Consulting Works

using System;
using System.Linq;
using System.Globalization;
using HCW.AutoCAD.Plugin.Logic;
using Xunit;

namespace HCW.Logic.Tests
{
    public class EstiTakeoffTests
    {
        private static TakeoffEntry Wall() => new TakeoffEntry
        {
            Floor = "B1", Mark = "B1-WF-FULL-230-001", Kind = "WF", Type = "FULL-230", Length = 20, Width = .23m, Height = 2.75m,
            Source = "34", Geometry = "example"
        };

        private static TakeoffEntry Opening(TakeoffEntry wall, decimal width, decimal height, decimal offset, decimal sill = 0) => new TakeoffEntry
        {
            Mark = "B1-OP-D2-001", Parent = wall.Mark, Floor = wall.Floor, Kind = "OP", Type = "D2",
            Length = width, Height = height, Offset = offset, Sill = sill, Source = "35", Note = "Manual measurement"
        };

        [Fact]
        public void MarksKeepTheSequenceAcrossRetirementsAndResetByFloorAndType()
        {
            var old = Wall();
            old.Retired = true;
            var current = Wall();
            Assert.Equal("B1-WF-FULL-230-002", EstiTakeoff.Next(current, new[] { old }));
            current.Floor = "GF";
            Assert.Equal("GF-WF-FULL-230-001", EstiTakeoff.Next(current, new[] { old }));
            current.Floor = "B1";
            current.Type = "FULL-228-6";
            Assert.Equal("B1-WF-FULL-228-6-001", EstiTakeoff.Next(current, new[] { old }));
        }

        [Fact]
        public void OpeningsMustFitAndMayOnlyOverlapInOneDimension()
        {
            var wall = Wall();
            var door = Opening(wall, .9m, 2.1m, 2);
            EstiTakeoff.CheckOpening(wall, door, Array.Empty<TakeoffEntry>());
            EstiTakeoff.CheckOpening(wall, Opening(wall, .9m, .5m, 2, 2.1m), new[] { door });
            Assert.Throws<ArgumentException>(() => EstiTakeoff.CheckOpening(wall, Opening(wall, 1, 2, 2.5m), new[] { door }));
            Assert.Throws<ArgumentException>(() => EstiTakeoff.CheckOpening(wall, Opening(wall, 1, 2, 19.5m), new[] { door }));
            Assert.Throws<ArgumentException>(() => EstiTakeoff.CheckOpening(wall, Opening(wall, 1, 2, 5, 1), new[] { door }));
        }

        [Fact]
        public void ExportsNetMasonryConcreteSeparateSteelAndRoomFinishes()
        {
            var wall = Wall();
            var window = Opening(wall, 1.5m, 1.2m, 10, 1);
            window.Mark = "B1-OP-W4-001";
            var beam = new TakeoffEntry { Mark = "B1-BM-M25-230X450-001", Kind = "BM", Length = 5, Width = .23m, Height = .45m };
            var steel = new TakeoffEntry { Mark = "B1-RB-FE500D-16-001", Kind = "RB", Length = 8, Width = 2, Height = 1.58m,
                Parent = beam.Mark, Note = "B1 / BBS-02 revision C" };
            var room = new TakeoffEntry { Mark = "B1-RM-STORE-001", Kind = "RM", Length = 12.5m, Note = "TILE/PAINT" };
            var entries = new[] { wall, Opening(wall, .9m, 2.1m, 2), window, beam, steel, room };
            var rows = EstiTakeoff.Rows(entries, Guid.Empty).ToArray();
            Assert.Contains("\"m3\",\"11.8013\"", rows[0]);
            Assert.Contains("\"m3\",\"0.5175\"", rows[3]);
            Assert.Contains("\"kg\",\"25.28\"", rows[4]);
            Assert.Contains("B1-BM-M25-230X450-001", rows[4]);
            Assert.Contains("\"Floor finish\",\"TILE\",\"m2\",\"12.5\"", rows[5]);
            Assert.Contains("\"Ceiling finish\",\"PAINT\",\"m2\",\"12.5\"", rows[6]);
        }

        [Fact]
        public void RecordRoundTripsDecimalDimensionsAndGeometryIndependentlyOfLocale()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                var item = Opening(Wall(), 1.5m, 1.2m, 10);
                var reread = TakeoffEntry.Read(item.Pack());
                Assert.Equal(item.Pack(), reread.Pack());
                Assert.Equal(1.5m, reread.Length);
                Assert.Throws<FormatException>(() => TakeoffEntry.Read("2|OTHER"));
            }
            finally { CultureInfo.CurrentCulture = previous; }
        }

        [Fact]
        public void AreaOutlineRejectsCrossingRepeatedAndBacktrackingEdges()
        {
            var a = new P2(0, 0); var b = new P2(3, 0); var c = new P2(3, 2); var d = new P2(0, 2);
            Assert.True(EstiTakeoff.SimpleOutline(new[] { a, b, c, d }));
            Assert.False(EstiTakeoff.SimpleOutline(new[] { a, c, b, d }));
            Assert.False(EstiTakeoff.SimpleOutline(new[] { a, b, b, d }));
            Assert.False(EstiTakeoff.SimpleOutline(new[] { a, b, new P2(2, 0), d }));
        }
    }
}
