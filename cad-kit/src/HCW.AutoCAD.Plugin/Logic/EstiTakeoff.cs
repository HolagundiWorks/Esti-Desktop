// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: 2026 Holgundi Consulting Works

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace HCW.AutoCAD.Plugin.Logic
{
    internal sealed class TakeoffEntry
    {
        public string Mark = "", Floor = "", Kind = "", Type = "", Parent = "", Source = "", Geometry = "", Note = "", Label = "";
        public decimal Length, Width, Height, Offset, Sill;
        public bool Retired;

        // Xrecord v1. Text fields cannot contain pipe or newlines.
        public string Pack() => string.Join("|", new[] { "1", Mark, Floor, Kind, Type, Parent, Source, Geometry, Note, Label,
            EstiTakeoff.Number(Length), EstiTakeoff.Number(Width), EstiTakeoff.Number(Height),
            EstiTakeoff.Number(Offset), EstiTakeoff.Number(Sill), Retired ? "1" : "0" });

        public static TakeoffEntry Read(string value)
        {
            var p = value.Split('|');
            if (p.Length != 16 || p[0] != "1") throw new FormatException("Unsupported ARTO takeoff record.");
            decimal N(int i) => decimal.Parse(p[i], CultureInfo.InvariantCulture);
            return new TakeoffEntry { Mark = p[1], Floor = p[2], Kind = p[3], Type = p[4], Parent = p[5], Source = p[6],
                Geometry = p[7], Note = p[8], Label = p[9], Length = N(10), Width = N(11), Height = N(12),
                Offset = N(13), Sill = N(14), Retired = p[15] == "1" };
        }
    }

    internal static class EstiTakeoff
    {
        public const string Header = "drawing_id,mark,floor,work,type,unit,quantity,source,geometry_sha256,parent,inputs,basis";

        public static string Number(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);

        public static string Code(string value)
        {
            string code = Regex.Replace(value.Trim().ToUpperInvariant(), "[^A-Z0-9]+", "-").Trim('-');
            if (code.Length == 0 || code.Length > 32) throw new ArgumentException("Use a code of 1–32 letters, numbers or hyphens.");
            return code;
        }

        public static string Next(TakeoffEntry entry, IEnumerable<TakeoffEntry> stored)
        {
            string prefix = entry.Floor + "-" + entry.Kind + "-" + entry.Type + "-";
            int sequence = stored.Where(x => x.Mark.StartsWith(prefix, StringComparison.Ordinal)
                        && x.Floor == entry.Floor && x.Kind == entry.Kind && x.Type == entry.Type)
                .Select(x => int.Parse(x.Mark.Substring(prefix.Length), CultureInfo.InvariantCulture)).DefaultIfEmpty(0).Max() + 1;
            var used = new HashSet<string>(stored.Select(x => x.Mark), StringComparer.Ordinal);
            string mark;
            do { mark = prefix + (sequence++).ToString("D3", CultureInfo.InvariantCulture); } while (used.Contains(mark));
            return mark;
        }

        public static bool IsWall(TakeoffEntry entry) => entry.Kind == "WF" || entry.Kind == "WH";
        public static bool IsRcc(TakeoffEntry entry) => entry.Kind == "BM" || entry.Kind == "CL" || entry.Kind == "FT" || entry.Kind == "SL" || entry.Kind == "FO";

        /// <summary>
        /// Net plan area, total edge length and cut-out area of a floor (slab) outline and its cut-outs, in the units of the points.
        /// Cut-outs must lie wholly inside the outline without touching it or each other.
        /// </summary>
        public static (double Area, double Edge, double CutArea) FloorOutline(IReadOnlyList<P2> outline, IReadOnlyList<IReadOnlyList<P2>> cutouts)
        {
            const string Simple = "Use simple closed outlines with straight sides.";
            if (!SimpleOutline(outline)) throw new ArgumentException(Simple);
            double edge = Perimeter(outline), cut = 0;
            for (int i = 0; i < cutouts.Count; i++)
            {
                var hole = cutouts[i];
                if (!SimpleOutline(hole)) throw new ArgumentException(Simple);
                if (Touches(outline, hole) || !Inside(outline, hole[0]))
                    throw new ArgumentException("Each cut-out must lie inside the floor outline without touching it.");
                for (int j = 0; j < i; j++)
                    if (Touches(cutouts[j], hole) || Inside(cutouts[j], hole[0]) || Inside(hole, cutouts[j][0]))
                        throw new ArgumentException("Cut-outs must not overlap, touch or contain one another.");
                edge += Perimeter(hole);
                cut += PlanArea(hole);
            }
            double area = PlanArea(outline) - cut;
            if (area <= 0) throw new ArgumentException("The floor outline must have a positive net area.");
            return (area, edge, cut);
        }

        private static double Perimeter(IReadOnlyList<P2> points) =>
            Enumerable.Range(0, points.Count).Sum(i => (points[(i + 1) % points.Count] - points[i]).Length);

        private static double PlanArea(IReadOnlyList<P2> points) =>
            Math.Abs(Enumerable.Range(0, points.Count).Sum(i => P2.Cross(points[i] - points[0], points[(i + 1) % points.Count] - points[0]))) / 2;

        private static bool Inside(IReadOnlyList<P2> polygon, P2 p)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                var a = polygon[i];
                var b = polygon[j];
                if (a.Y > p.Y != b.Y > p.Y && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
            }
            return inside;
        }

        // True when any side of one polygon crosses or touches a side of the other.
        private static bool Touches(IReadOnlyList<P2> first, IReadOnlyList<P2> second)
        {
            const double tolerance = 1e-8;
            double Side(P2 start, P2 end, P2 p) => P2.Cross(end - start, p - start) / (end - start).Length;
            bool SameSide(double x, double y) => (x > tolerance && y > tolerance) || (x < -tolerance && y < -tolerance);
            for (int i = 0; i < first.Count; i++)
                for (int j = 0; j < second.Count; j++)
                {
                    P2 a = first[i], b = first[(i + 1) % first.Count], c = second[j], d = second[(j + 1) % second.Count];
                    if (Math.Max(a.X, b.X) + tolerance < Math.Min(c.X, d.X) || Math.Max(c.X, d.X) + tolerance < Math.Min(a.X, b.X)
                        || Math.Max(a.Y, b.Y) + tolerance < Math.Min(c.Y, d.Y) || Math.Max(c.Y, d.Y) + tolerance < Math.Min(a.Y, b.Y)) continue;
                    if (!SameSide(Side(a, b, c), Side(a, b, d)) && !SameSide(Side(c, d, a), Side(c, d, b))) return true;
                }
            return false;
        }

        // Every measurement a floor outline gives. Length is the net area, Width the edge length, Height the slab thickness.
        private static IEnumerable<(string Suffix, string Work, string Type, string Unit, decimal Quantity, string Basis)> FloorMeasures(TakeoffEntry x)
        {
            yield return ("CON", "Concrete", x.Type, "m3", x.Length * x.Height, "Net slab area x thickness; review beam, column and wall deductions");
            yield return ("SOF", "Soffit formwork", x.Type, "m2", x.Length, "Net slab area; review supported areas");
            yield return ("EDG", "Edge formwork", x.Type, "m2", x.Width * x.Height, "Outline and cut-out edge length x thickness");
            var finishes = x.Note.Split('/');
            if (finishes[0] != "-") yield return ("FL", "Floor finish", finishes[0], "m2", x.Length, "Net floor outline area; do not repeat room finishes");
            if (finishes[1] != "-") yield return ("CLG", "Ceiling finish", finishes[1], "m2", x.Length, "Net floor outline projection; do not repeat room finishes");
        }

        public static bool SimpleOutline(IReadOnlyList<P2> points)
        {
            const double tolerance = 1e-8;
            for (int i = 0; i < points.Count; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % points.Count];
                if ((b - a).Length <= tolerance) return false;
                var before = points[(i + points.Count - 1) % points.Count] - a;
                var after = b - a;
                if (Math.Abs(P2.Cross(before, after)) <= tolerance * before.Length * after.Length && P2.Dot(before, after) > 0) return false;
                for (int j = i + 2; j < points.Count; j++)
                {
                    if (i == 0 && j == points.Count - 1) continue;
                    var c = points[j];
                    var d = points[(j + 1) % points.Count];
                    if (Math.Max(a.X, b.X) + tolerance < Math.Min(c.X, d.X) || Math.Max(c.X, d.X) + tolerance < Math.Min(a.X, b.X)
                        || Math.Max(a.Y, b.Y) + tolerance < Math.Min(c.Y, d.Y) || Math.Max(c.Y, d.Y) + tolerance < Math.Min(a.Y, b.Y)) continue;
                    double Side(P2 start, P2 end, P2 p) => P2.Cross(end - start, p - start) / (end - start).Length;
                    bool SameSide(double x, double y) => (x > tolerance && y > tolerance) || (x < -tolerance && y < -tolerance);
                    if (!SameSide(Side(a, b, c), Side(a, b, d)) && !SameSide(Side(c, d, a), Side(c, d, b))) return false;
                }
            }
            return points.Count >= 3;
        }

        public static void CheckOpening(TakeoffEntry wall, TakeoffEntry opening, IEnumerable<TakeoffEntry> stored)
        {
            if (!IsWall(wall) || opening.Floor != wall.Floor || opening.Parent != wall.Mark
                || opening.Offset < 0 || opening.Sill < 0 || opening.Length <= 0 || opening.Height <= 0
                || opening.Offset + opening.Length > wall.Length || opening.Sill + opening.Height > wall.Height)
                throw new ArgumentException("The opening must fit within its wall length and clear height.");
            if (stored.Any(x => x.Kind == "OP" && !x.Retired && x.Parent == wall.Mark
                && opening.Offset < x.Offset + x.Length && x.Offset < opening.Offset + opening.Length
                && opening.Sill < x.Sill + x.Height && x.Sill < opening.Sill + opening.Height))
                throw new ArgumentException("The opening overlaps another opening on " + wall.Mark + ".");
        }

        public static IEnumerable<string> Rows(IEnumerable<TakeoffEntry> stored, Guid drawingId)
        {
            var active = stored.Where(x => !x.Retired).ToList();
            var openings = active.Where(x => x.Kind == "OP").ToLookup(x => x.Parent);
            string Output(TakeoffEntry entry, string mark, string work, string type, string unit, decimal quantity, string inputs, string basis) =>
                Csv(drawingId.ToString("D")) + "," + Row(entry, mark, work, type, unit, quantity, inputs, basis);
            foreach (var x in active)
            {
                if (IsWall(x))
                {
                    decimal gross = x.Length * x.Height;
                    decimal deducted = openings[x.Mark].Sum(o => o.Length * o.Height);
                    yield return Output(x, x.Mark, "Masonry", x.Type, "m3", (gross - deducted) * x.Width,
                        "L=" + Number(x.Length) + ";H=" + Number(x.Height) + ";T=" + Number(x.Width) + ";deducted m2=" + Number(deducted), "Full opening deductions; project takeoff basis");
                }
                else if (x.Kind == "OP")
                    yield return Output(x, x.Mark, "Opening", x.Type, "nr", 1,
                        "W=" + Number(x.Length) + ";H=" + Number(x.Height) + ";offset=" + Number(x.Offset) + ";sill=" + Number(x.Sill), x.Note);
                else if (x.Kind == "FO")
                {
                    var inputs = "net area m2=" + Number(x.Length) + ";edge m=" + Number(x.Width) + ";thickness m=" + Number(x.Height)
                        + ";cut-outs=" + Number(x.Sill) + ";cut-out area m2=" + Number(x.Offset);
                    foreach (var m in FloorMeasures(x))
                        yield return Output(x, x.Mark + "-" + m.Suffix, m.Work, m.Type, m.Unit, m.Quantity, inputs, m.Basis);
                }
                else if (IsRcc(x))
                {
                    bool area = x.Kind == "FT" || x.Kind == "SL";
                    decimal volume = area ? x.Length * x.Height : x.Length * x.Width * x.Height;
                    yield return Output(x, x.Mark, "Concrete", x.Type, "m3", volume,
                        (area ? "area m2=" : "L=") + Number(x.Length) + ";W=" + Number(x.Width) + ";H=" + Number(x.Height), "Gross geometric volume; " + x.Note);
                }
                else if (x.Kind == "RB")
                    yield return Output(x, x.Mark, "Reinforcement", x.Type, "kg", x.Length * x.Width * x.Height,
                        "count=" + Number(x.Length) + ";cut length m=" + Number(x.Width) + ";kg/m=" + Number(x.Height), x.Note);
                else if (x.Kind == "RM")
                {
                    var finishes = x.Note.Split('/');
                    yield return Output(x, x.Mark + "-FL", "Floor finish", finishes[0], "m2", x.Length, "plan m2=" + Number(x.Length), "Room plan area");
                    yield return Output(x, x.Mark + "-CLG", "Ceiling finish", finishes[1], "m2", x.Length, "plan m2=" + Number(x.Length), "Room plan projection");
                }
            }
        }

        private static string Row(TakeoffEntry x, string mark, string work, string type, string unit, decimal quantity, string inputs, string basis) =>
            string.Join(",", new[] { mark, x.Floor, work, type, unit, Number(quantity), x.Source, x.Geometry, x.Parent, inputs, basis }.Select(Csv));

        private static string Csv(string value)
        {
            if (value.Length > 0 && "=+-@\t\r\n".IndexOf(value[0]) >= 0) value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
