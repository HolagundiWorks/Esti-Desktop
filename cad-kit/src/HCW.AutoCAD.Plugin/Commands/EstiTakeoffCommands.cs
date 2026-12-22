// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: 2026 Holgundi Consulting Works

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using HCW.AutoCAD.Plugin.Logic;
using HCW.AutoCAD.Plugin.UI;

namespace HCW.AutoCAD.Plugin.Commands
{
    public sealed class EstiTakeoffCommands
    {
        private const string Store = "HCW_ESTI_TAKEOFF_V1";
        private const string Tags = "ESTI-TAKEOFF-TAGS";
        private const string FloorLayer = "ESTI-FLOOR";
        private const string CutoutLayer = "ESTI-CUTOUT";
        private static readonly string[] GridLayers = { "ESTI-GRID-FULL", "ESTI-GRID-HALF", "ESTI-GRID-BEAM" };
        private static Editor Ed => Util.Ed;
        private static Database Db => Util.Db;
        private static double Scale => Util.MmToDrawingUnits(1000);

        [CommandMethod("ESTITAKEOFF")]
        public void Takeoff()
        {
            if (!Db.TileMode || !new[] { UnitsValue.Millimeters, UnitsValue.Centimeters, UnitsValue.Meters, UnitsValue.Inches, UnitsValue.Feet }.Contains(Db.Insunits))
            {
                Ed.WriteMessage("\nUse the Model tab and set drawing units to mm, cm, m, in or ft.");
                return;
            }
            try
            {
                string action = Choice("ESTI takeoff", "Grid Wall Beam Column Opening Room Floor Concrete Steel Schedule Export Push Remove");
                if (action == "Schedule")
                {
                    using (var tr = Db.TransactionManager.StartTransaction())
                    using (var form = new EstiTakeoffForm(Load(tr)))
                    {
                        form.ShowDialog();
                        action = form.OpeningAction ?? "";
                    }
                }
                Run(action);
            }
            catch (ArgumentException ex) { Ed.WriteMessage("\nESTI takeoff: " + ex.Message); }
            catch (FormatException ex) { Ed.WriteMessage("\nESTI takeoff: " + ex.Message); }
            catch (IOException ex) { Ed.WriteMessage("\nESTI takeoff: " + ex.Message); }
            catch (UnauthorizedAccessException ex) { Ed.WriteMessage("\nESTI takeoff: " + ex.Message); }
            catch (OverflowException) { Ed.WriteMessage("\nESTI takeoff: a measurement or quantity is outside the supported range."); }
            catch (Autodesk.AutoCAD.Runtime.Exception ex) { Ed.WriteMessage("\nESTI takeoff: " + ex.Message); }
        }

        /// <summary>Sends the takeoff to the ESTI project linked to this drawing.</summary>
        [CommandMethod("ESTIPUSH")]
        public void Push()
        {
            try { Run("Push"); }
            catch (ArgumentException ex) { Ed.WriteMessage("\nESTI push: " + ex.Message); }
            catch (FormatException ex) { Ed.WriteMessage("\nESTI push: " + ex.Message); }
            catch (IOException ex) { Ed.WriteMessage("\nESTI push: " + ex.Message); }
            catch (UnauthorizedAccessException ex) { Ed.WriteMessage("\nESTI push: " + ex.Message); }
            catch (Autodesk.AutoCAD.Runtime.Exception ex) { Ed.WriteMessage("\nESTI push: " + ex.Message); }
        }

        private static void Run(string action)
        {
            if (action == "") return;
            using (var tr = Db.TransactionManager.StartTransaction())
            {
                var all = Load(tr);
                if (action == "Grid") Grid(tr);
                else if (action == "Export") Export(tr, all);
                else if (action == "Push") Export(tr, all, push: true);
                else if (action == "Remove") Remove(tr, all);
                else
                {
                    var entry = new TakeoffEntry();
                    Point3d? label;
                    switch (action)
                    {
                        case "Opening":
                        case "Pick":
                        case "Manual":
                            label = Opening(tr, all, entry, action == "Opening" ? Choice("Opening measurement", "Pick Manual") : action);
                            break;
                        case "Steel": label = Steel(tr, all, entry); break;
                        default:
                            entry.Floor = Floor(tr);
                            if (entry.Floor == "") return;
                            switch (action)
                            {
                                case "Wall":
                                case "Beam": label = Linear(tr, all, entry, action == "Beam"); break;
                                case "Column": label = Column(tr, all, entry); break;
                                case "Floor": label = FloorOutline(tr, all, entry); break;
                                default: label = PlanArea(tr, all, entry, action == "Room"); break;
                            }
                            break;
                    }
                    if (entry.Kind == "") return;
                    entry.Mark = EstiTakeoff.Next(entry, all);
                    if (label.HasValue)
                    {
                        string text = entry.Mark;
                        if (entry.Kind == "RM") text += " / " + entry.Mark + "-FL / " + entry.Mark + "-CLG";
                        var tag = new DBText { Position = label.Value, TextString = text, Height = Scale * 0.125 };
                        Add(tr, tag, Tags, 7);
                        entry.Label = tag.Handle.ToString();
                    }
                    Save(tr, entry);
                    Ed.WriteMessage("\nRecorded " + entry.Mark + ".");
                }
                tr.Commit();
            }
        }

        private static List<TakeoffEntry> Load(Transaction tr) => DrawingStore.Keys(tr, Db, Store)
            .Select(key => TakeoffEntry.Read(DrawingStore.Read(tr, Db, Store, key).Single())).ToList();

        private static void Save(Transaction tr, TakeoffEntry entry) => DrawingStore.Write(tr, Db, Store, entry.Mark, new[] { entry.Pack() });

        private static string Choice(string message, string choices)
        {
            var options = new PromptKeywordOptions("\n" + message + " [" + choices.Replace(' ', '/') + "]: ", choices);
            var result = Ed.GetKeywords(options);
            return result.Status == PromptStatus.OK ? result.StringResult : "";
        }

        private static string AskText(string message, int max = 80)
        {
            var result = Ed.GetString(new PromptStringOptions("\n" + message + ": ") { AllowSpaces = true });
            if (result.Status != PromptStatus.OK) return "";
            string value = result.StringResult.Trim();
            if (value.Length == 0 || value.Length > max || value.IndexOfAny(new[] { '|', '\r', '\n' }) >= 0)
                throw new ArgumentException("Enter 1–" + max + " characters without a pipe or newline.");
            return value;
        }

        private static decimal? Number(string message, bool zero = false)
        {
            var result = Ed.GetDouble(new PromptDoubleOptions("\n" + message + ": ") { AllowNegative = false, AllowZero = zero });
            return result.Status == PromptStatus.OK ? (decimal)result.Value : (decimal?)null;
        }

        private static Point3d? Point(string message, Point3d? from = null)
        {
            var options = new PromptPointOptions("\n" + message + ": ");
            if (from.HasValue)
            {
                options.UseBasePoint = true;
                options.BasePoint = from.Value.TransformBy(Ed.CurrentUserCoordinateSystem.Inverse());
            }
            var result = Ed.GetPoint(options);
            return result.Status == PromptStatus.OK ? result.Value.TransformBy(Ed.CurrentUserCoordinateSystem) : (Point3d?)null;
        }

        private static T Pick<T>(Transaction tr, string message) where T : Entity
        {
            var options = new PromptEntityOptions("\n" + message + ": ");
            options.SetRejectMessage("\nSelect a " + typeof(T).Name + ".");
            options.AddAllowedClass(typeof(T), true);
            var result = Ed.GetEntity(options);
            return result.Status == PromptStatus.OK ? tr.GetObject(result.ObjectId, OpenMode.ForRead) as T : null;
        }

        private static string Floor(Transaction tr)
        {
            var floors = MeasureBook.Load(tr, Db).Floors.Where(x => !string.IsNullOrWhiteSpace(x.Name)).ToList();
            if (floors.Count == 0) throw new ArgumentException("Define floors in MSCHED first.");
            var codes = floors.Select(f => EstiTakeoff.Code(f.Name)).ToList();
            if (codes.Distinct().Count() != codes.Count) throw new ArgumentException("Floor names must have distinct codes. Check the Floors tab in MSCHED.");
            for (int i = 0; i < floors.Count; i++) Ed.WriteMessage("\n  " + (i + 1) + " " + floors[i].Name + " (" + codes[i] + ")");
            var n = Ed.GetInteger(new PromptIntegerOptions("\nFloor number: ") { LowerLimit = 1, UpperLimit = floors.Count });
            return n.Status == PromptStatus.OK ? codes[n.Value - 1] : "";
        }

        private static void Add(Transaction tr, Entity entity, string layer, short color, bool plottable = true)
        {
            entity.LayerId = Util.EnsureLayer(tr, Db, layer, color, plottable: plottable);
            var space = (BlockTableRecord)tr.GetObject(Db.CurrentSpaceId, OpenMode.ForWrite);
            space.AppendEntity(entity);
            tr.AddNewlyCreatedDBObject(entity, true);
        }

        private static decimal Metres(double units) => Math.Round((decimal)(units / Scale), 6);

        private static void Grid(Transaction tr)
        {
            string kind = Choice("Grid set", "Full Half Beam");
            if (kind == "") return;
            var a = Point("Grid start");
            if (!a.HasValue) return;
            var b = Point("Grid end", a);
            if (!b.HasValue) return;
            if (Math.Abs(a.Value.Z - b.Value.Z) > Scale * 1e-6 || Metres(a.Value.DistanceTo(b.Value)) <= 0)
                throw new ArgumentException("Use a nonzero horizontal plan grid line.");
            int i = kind == "Full" ? 0 : kind == "Half" ? 1 : 2;
            Add(tr, new Line(a.Value, b.Value), GridLayers[i], (short)(i == 0 ? 1 : i == 1 ? 5 : 4), false);
        }

        private static Point3d OnLine(Line line, Point3d at)
        {
            var nearest = line.GetClosestPointTo(at, false);
            if (nearest.DistanceTo(at) > Scale * 0.001)
                throw new ArgumentException("Snap to a point within the selected line.");
            return nearest;
        }

        private static Point3d? Linear(Transaction tr, List<TakeoffEntry> all, TakeoffEntry entry, bool beam)
        {
            var axis = Pick<Line>(tr, beam ? "Pick a beam grid line" : "Pick a full- or half-brick grid line");
            if (axis == null) return null;
            int i = Array.FindIndex(GridLayers, x => string.Equals(x, axis.Layer, StringComparison.OrdinalIgnoreCase));
            if (i < 0 || beam != (i == 2)) throw new ArgumentException("Select the corresponding ESTI grid set.");
            var first = Point("Member start on grid");
            if (!first.HasValue) return null;
            var last = Point("Member end on grid", first);
            if (!last.HasValue) return null;
            var a = OnLine(axis, first.Value);
            var b = OnLine(axis, last.Value);
            decimal length = Metres(a.DistanceTo(b));
            if (length <= 0) throw new ArgumentException("The member length must be greater than zero.");
            string type = beam ? AskText("Beam standard specification code", 32) : i == 0 ? "FULL" : "HALF";
            if (type == "") return null;
            string masonry = beam ? "" : Choice("Masonry specification", "Office Custom");
            if (!beam && masonry == "") return null;
            decimal? width = masonry == "Office"
                ? (decimal)Settings.GetDouble(i == 0 ? "RegenOuterMm" : "RegenInnerMm", i == 0 ? 228.6 : 114.3)
                : Number(beam ? "Beam section width (mm)" : "Selected brick specification thickness (mm)");
            if (!width.HasValue) return null;
            if (width.Value <= 0) throw new ArgumentException("The specification width must be positive.");
            if (masonry == "Custom")
            {
                string custom = AskText("Custom masonry specification code", 16);
                if (custom == "") return null;
                type += "-" + custom;
            }
            decimal? height = Number(beam ? "Beam section depth (mm)" : "Clear wall height (mm)");
            if (!height.HasValue) return null;
            string kind = beam ? "BM" : i == 0 ? "WF" : "WH";
            type = EstiTakeoff.Code(type + "-" + EstiTakeoff.Number(width.Value) + (beam ? "X" + EstiTakeoff.Number(height.Value) : ""));
            var line = new Line(a, b);
            foreach (var other in all.Where(x => !x.Retired && x.Floor == entry.Floor &&
                (beam ? x.Kind == "BM" : EstiTakeoff.IsWall(x))))
            {
                var previous = Find(tr, other.Source) as Line;
                if (previous == null) continue;
                var direction = (b - a).GetNormal();
                var aa = previous.StartPoint - a;
                var bb = previous.EndPoint - a;
                double tolerance = Scale * 1e-6;
                if (aa.CrossProduct(direction).Length <= tolerance && bb.CrossProduct(direction).Length <= tolerance)
                {
                    var start = Math.Min(aa.DotProduct(direction), bb.DotProduct(direction));
                    var end = Math.Max(aa.DotProduct(direction), bb.DotProduct(direction));
                    if (Math.Min(a.DistanceTo(b), end) - Math.Max(0, start) > tolerance)
                        throw new ArgumentException("This member overlaps " + other.Mark + ".");
                }
            }
            Add(tr, line, "ESTI-" + kind, 7);
            Set(entry, line, kind, type, length, width.Value / 1000, height.Value / 1000);
            entry.Note = beam ? "Review beam junction and support deductions" : "";
            return Mid(a, b);
        }

        private static Point3d Mid(Point3d a, Point3d b) => a + (b - a) * 0.5;

        private static void Set(TakeoffEntry entry, Entity entity, string kind, string type, decimal length, decimal width, decimal height)
        {
            entry.Kind = kind; entry.Type = type;
            entry.Length = length; entry.Width = width; entry.Height = height;
            entry.Source = entity.Handle.ToString(); entry.Geometry = Geometry(entity);
        }

        private static Point3d? Opening(Transaction tr, List<TakeoffEntry> all, TakeoffEntry entry, string method)
        {
            if (method == "") return null;
            var line = Pick<Line>(tr, "Pick a numbered full- or half-brick wall");
            if (line == null) return null;
            var wall = RequireSource(line, all, EstiTakeoff.IsWall);
            string kind = Choice("Opening standard", "Door Window Vent Custom");
            if (kind == "") return null;
            var standards = kind == "Door" ? OpeningStandards.Doors : kind == "Window" ? OpeningStandards.Windows
                : kind == "Vent" ? new[] { OpeningStandards.Ventilator } : Array.Empty<OpeningStandards.Std>();
            string type = standards.Count > 0 ? Choice("Select standard size", string.Join(" ", standards.Select(x => x.Code))) : AskText("Custom opening type code", 32);
            if (type == "") return null;
            var standard = standards.FirstOrDefault(s => s.Code == type);
            Point3d a, b;
            decimal offset, width;
            if (method == "Pick")
            {
                var first = Point("Opening start on wall");
                if (!first.HasValue) return null;
                var last = Point("Opening end on wall", first);
                if (!last.HasValue) return null;
                a = OnLine(line, first.Value); b = OnLine(line, last.Value);
                if (a.DistanceTo(line.StartPoint) > b.DistanceTo(line.StartPoint)) (a, b) = (b, a);
                offset = Metres(a.DistanceTo(line.StartPoint));
                width = Metres(a.DistanceTo(b));
            }
            else
            {
                var start = Number("Distance from wall start (mm)", true);
                if (!start.HasValue) return null;
                offset = start.Value / 1000;
                var span = standard == null ? Number("Opening width (mm)") : (decimal?)standard.WidthMm;
                if (!span.HasValue) return null;
                width = span.Value / 1000;
                var axis = (line.EndPoint - line.StartPoint).GetNormal();
                a = line.StartPoint + axis * ((double)offset * Scale);
                b = a + axis * ((double)width * Scale);
            }
            if (standard != null && Math.Abs(width * 1000 - (decimal)standard.WidthMm) > 0.5m)
                throw new ArgumentException("The picked width differs from " + type + " (" + standard.WidthMm + " mm). Select the matching type or Custom.");
            var height = Number("Opening height (mm)");
            if (!height.HasValue) return null;
            var sill = kind == "Door" ? 0m : Number("Sill above wall base (mm)", true);
            if (!sill.HasValue) return null;
            entry.Floor = wall.Floor; entry.Parent = wall.Mark;
            entry.Length = width; entry.Offset = offset; entry.Height = height.Value / 1000; entry.Sill = sill.Value / 1000;
            EstiTakeoff.CheckOpening(wall, entry, all);
            var opening = new Line(a, b);
            Add(tr, opening, "ESTI-OPENING", 6);
            Set(entry, opening, "OP", EstiTakeoff.Code(type), width, 0, entry.Height);
            entry.Note = method == "Pick" ? "CAD point measurement" : "Manual measurement";
            return Mid(a, b) + Vector3d.YAxis * (Scale * 0.2);
        }

        private static Point3d? Column(Transaction tr, List<TakeoffEntry> all, TakeoffEntry entry)
        {
            string action = Choice("Column section", "Draw Pick CopySize");
            if (action == "") return null;
            Polyline outline = null;
            double width = 0, depth = 0;
            if (action != "Draw")
            {
                outline = Pick<Polyline>(tr, "Pick a closed rectangular column outline");
                if (outline == null) return null;
                CheckOutline(outline);
                if (outline.NumberOfVertices != 4 || !ColumnCommands.Rectangle(outline, out width, out depth))
                    throw new ArgumentException("The selected column must be a straight-sided rectangle.");
                if (action == "CopySize") outline = null;
                else CheckReuse(all, entry, outline);
            }
            Point3d centre;
            if (outline == null)
            {
                if (action == "Draw")
                {
                    var w = Number("Column width (mm)");
                    if (!w.HasValue) return null;
                    var d = Number("Column depth (mm)");
                    if (!d.HasValue) return null;
                    width = (double)w.Value / 1000 * Scale; depth = (double)d.Value / 1000 * Scale;
                }
                var point = Point("Column centre");
                if (!point.HasValue) return null;
                centre = point.Value;
            }
            else centre = Mid(outline.GetPoint3dAt(0), outline.GetPoint3dAt(2));
            var height = Number("Column measured height (mm)");
            if (!height.HasValue) return null;
            var grade = AskText("Concrete specification code", 16);
            if (grade == "") return null;
            decimal wMetres = Metres(width), dMetres = Metres(depth);
            if (wMetres <= 0 || dMetres <= 0) throw new ArgumentException("Column section dimensions are too small.");
            string type = EstiTakeoff.Code(grade + "-" + EstiTakeoff.Number(Math.Min(wMetres, dMetres) * 1000) + "X"
                + EstiTakeoff.Number(Math.Max(wMetres, dMetres) * 1000));
            if (outline == null)
            {
                outline = new Polyline(4) { Closed = true, Elevation = centre.Z };
                outline.AddVertexAt(0, new Point2d(centre.X - width / 2, centre.Y - depth / 2), 0, 0, 0);
                outline.AddVertexAt(1, new Point2d(centre.X + width / 2, centre.Y - depth / 2), 0, 0, 0);
                outline.AddVertexAt(2, new Point2d(centre.X + width / 2, centre.Y + depth / 2), 0, 0, 0);
                outline.AddVertexAt(3, new Point2d(centre.X - width / 2, centre.Y + depth / 2), 0, 0, 0);
                Add(tr, outline, "ESTI-CL", 2);
            }
            Set(entry, outline, "CL", type, wMetres, dMetres, height.Value / 1000);
            entry.Note = "Review slab and beam junction deductions";
            return centre;
        }

        // A room and a floor outline may share one boundary; "shared" names the other kind allowed on it.
        private static void CheckReuse(List<TakeoffEntry> all, TakeoffEntry entry, Entity entity, string shared = "")
        {
            if (all.Any(x => !x.Retired && x.Floor == entry.Floor && x.Source.Split('+')[0] == entity.Handle.ToString() && x.Kind != "RB" && x.Kind != shared))
                throw new ArgumentException("That geometry already has a takeoff mark on this floor.");
        }

        private static void CheckOutline(Polyline outline)
        {
            if (!outline.Closed || outline.NumberOfVertices < 3 || outline.NumberOfVertices > 512
                || Math.Abs(Math.Abs(outline.Normal.Z) - 1) > 1e-9
                || Enumerable.Range(0, outline.NumberOfVertices).Any(i => outline.GetSegmentType(i) != SegmentType.Line)
                || !EstiTakeoff.SimpleOutline(Enumerable.Range(0, outline.NumberOfVertices).Select(i =>
                {
                    var p = outline.GetPoint2dAt(i);
                    return new P2(p.X / Scale, p.Y / Scale);
                }).ToList()))
                throw new ArgumentException("Use a simple closed horizontal polyline with 3–512 straight sides and no holes.");
        }

        private static Point3d? PlanArea(Transaction tr, List<TakeoffEntry> all, TakeoffEntry entry, bool room)
        {
            string kind = room ? "Room" : Choice("Concrete plan member", "Footing Slab");
            if (kind == "") return null;
            var outline = Pick<Polyline>(tr, "Pick the closed " + kind.ToLowerInvariant() + " boundary");
            if (outline == null) return null;
            CheckOutline(outline);
            CheckReuse(all, entry, outline, room ? "FO" : "");
            string spec = AskText(room ? "Room type code" : "Concrete specification code", 32);
            if (spec == "") return null;
            string type = EstiTakeoff.Code(spec);
            string notes;
            decimal height = 0;
            if (room)
            {
                var floor = AskText("Floor finish specification code", 32);
                if (floor == "") return null;
                var ceiling = AskText("Ceiling finish specification code", 32);
                if (ceiling == "") return null;
                notes = EstiTakeoff.Code(floor) + "/" + EstiTakeoff.Code(ceiling);
            }
            else
            {
                var value = Number("Uniform concrete thickness (mm)");
                if (!value.HasValue) return null;
                height = value.Value / 1000;
                notes = "Uniform depth; review overlap deductions";
            }
            var tag = Point("Place the " + kind.ToLowerInvariant() + " mark");
            if (!tag.HasValue) return null;
            decimal area = Math.Round((decimal)(outline.Area / Scale / Scale), 6);
            if (area <= 0) throw new ArgumentException("The measured area must be greater than zero.");
            Set(entry, outline, room ? "RM" : kind == "Footing" ? "FT" : "SL", type, area, 0, height);
            entry.Note = notes;
            return tag;
        }

        private static Point3d? FloorOutline(Transaction tr, List<TakeoffEntry> all, TakeoffEntry entry)
        {
            string method = Choice("Floor (slab) outline", "Pick Draw");
            if (method == "") return null;
            var outline = method == "Draw" ? DrawOutline(tr, FloorLayer, 3, "Floor outline")
                : Pick<Polyline>(tr, "Pick the closed floor (slab) outline");
            if (outline == null) return null;
            CheckOutline(outline);
            CheckReuse(all, entry, outline, "RM");
            var holes = new List<Polyline>();
            while (true)
            {
                var options = new PromptKeywordOptions("\nAdd a cut-out (stair, lift or shaft) [Pick/Draw/Done] <Done>: ", "Pick Draw Done") { AllowNone = true };
                var next = Ed.GetKeywords(options);
                if (next.Status == PromptStatus.None || (next.Status == PromptStatus.OK && next.StringResult == "Done")) break;
                if (next.Status != PromptStatus.OK) return null;
                var hole = next.StringResult == "Draw" ? DrawOutline(tr, CutoutLayer, 1, "Cut-out")
                    : Pick<Polyline>(tr, "Pick the closed cut-out inside the floor outline");
                if (hole == null) return null;
                CheckOutline(hole);
                if (hole.ObjectId == outline.ObjectId || holes.Any(x => x.ObjectId == hole.ObjectId))
                    throw new ArgumentException("That outline is already picked.");
                holes.Add(hole);
                if (holes.Count > 50) throw new ArgumentException("A floor outline may have up to 50 cut-outs.");
            }
            var measured = EstiTakeoff.FloorOutline(Points(outline), holes.Select(Points).ToList<IReadOnlyList<P2>>());
            string spec = AskText("Slab concrete specification code", 32);
            if (spec == "") return null;
            var thickness = Number("Slab thickness (mm)");
            if (!thickness.HasValue) return null;
            var floor = OptionalCode("Floor finish specification code (Enter if rooms carry it)");
            if (floor == null) return null;
            var ceiling = OptionalCode("Ceiling finish specification code (Enter if rooms carry it)");
            if (ceiling == null) return null;
            var tag = Point("Place the floor mark");
            if (!tag.HasValue) return null;
            var parts = new[] { outline }.Concat(holes).ToList();
            // Picked outlines move to the takeoff layers, unless another mark (a room) already relies on their layer.
            for (int i = 0; i < parts.Count; i++)
            {
                if (all.Any(x => !x.Retired && x.Source.Split('+').Contains(parts[i].Handle.ToString()))) continue;
                var layer = Util.EnsureLayer(tr, Db, i == 0 ? FloorLayer : CutoutLayer, (short)(i == 0 ? 3 : 1));
                if (parts[i].LayerId == layer) continue;
                if (!parts[i].IsWriteEnabled) parts[i].UpgradeOpen();
                parts[i].LayerId = layer;
            }
            entry.Kind = "FO"; entry.Type = EstiTakeoff.Code(spec);
            entry.Length = Math.Round((decimal)measured.Area, 6);
            entry.Width = Math.Round((decimal)measured.Edge, 6);
            entry.Height = thickness.Value / 1000;
            entry.Offset = Math.Round((decimal)measured.CutArea, 6);
            entry.Sill = holes.Count;
            entry.Source = string.Join("+", parts.Select(x => x.Handle.ToString()));
            entry.Geometry = CurrentGeometry(tr, entry.Source);
            entry.Note = floor + "/" + ceiling;
            return tag;
        }

        // Draws a closed outline point by point; null when cancelled.
        private static Polyline DrawOutline(Transaction tr, string layer, short color, string name)
        {
            var first = Point(name + " first corner");
            if (!first.HasValue) return null;
            var outline = new Polyline { Elevation = first.Value.Z };
            outline.AddVertexAt(0, new Point2d(first.Value.X, first.Value.Y), 0, 0, 0);
            Add(tr, outline, layer, color);
            var last = first.Value;
            while (true)
            {
                var options = new PromptPointOptions("\n" + name + " next corner, or press Enter to close: ")
                    { AllowNone = true, UseBasePoint = true, BasePoint = last.TransformBy(Ed.CurrentUserCoordinateSystem.Inverse()) };
                var result = Ed.GetPoint(options);
                if (result.Status == PromptStatus.None) break;
                if (result.Status != PromptStatus.OK) return null;
                last = result.Value.TransformBy(Ed.CurrentUserCoordinateSystem);
                if (Math.Abs(last.Z - first.Value.Z) > Scale * 1e-6) throw new ArgumentException("Keep every corner on one level.");
                if (outline.NumberOfVertices >= 3 && last.DistanceTo(first.Value) <= Scale * 1e-6) break;
                outline.AddVertexAt(outline.NumberOfVertices, new Point2d(last.X, last.Y), 0, 0, 0);
                // Show the sides drawn so far while the command is still running.
                Db.TransactionManager.QueueForGraphicsFlush();
            }
            if (outline.NumberOfVertices < 3) throw new ArgumentException("An outline needs at least 3 corners.");
            outline.Closed = true;
            return outline;
        }
        // Blank input means no finish from this outline; null means the command was cancelled.
        private static string OptionalCode(string message)
        {
            var result = Ed.GetString(new PromptStringOptions("\n" + message + ": ") { AllowSpaces = true });
            if (result.Status != PromptStatus.OK) return null;
            return result.StringResult.Trim().Length == 0 ? "-" : EstiTakeoff.Code(result.StringResult);
        }

        private static List<P2> Points(Polyline outline) => Enumerable.Range(0, outline.NumberOfVertices).Select(i =>
        {
            var p = outline.GetPoint3dAt(i);
            return new P2(p.X / Scale, p.Y / Scale);
        }).ToList();

        // One record may span several outlines (a floor outline and its cut-outs), joined by '+'.
        private static string CurrentGeometry(Transaction tr, string source)
        {
            var hashes = source.Split('+').Select(handle =>
            {
                var entity = Find(tr, handle);
                return entity == null ? "" : Geometry(entity);
            }).ToList();
            if (hashes.Any(x => x.Length == 0)) return "";
            if (hashes.Count == 1) return hashes[0];
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join(":", hashes)))).Replace("-", "");
        }

        private static Point3d? Steel(Transaction tr, List<TakeoffEntry> all, TakeoffEntry entry)
        {
            var text = AskText("RCC member mark from the schedule");
            if (text == "") return null;
            var member = all.FirstOrDefault(x => !x.Retired && EstiTakeoff.IsRcc(x) && string.Equals(x.Mark, text, StringComparison.OrdinalIgnoreCase));
            if (member == null) throw new ArgumentException("Select an active beam, column, footing or slab mark.");
            CheckCurrent(tr, member);
            string bar = AskText("Bar mark from approved bar bending schedule", 32);
            if (bar == "") return null;
            var grade = AskText("Steel grade code", 16);
            if (grade == "") return null;
            var dia = Number("Nominal bar diameter (mm)");
            if (!dia.HasValue) return null;
            var n = Ed.GetInteger(new PromptIntegerOptions("\nBar count for this member: ") { LowerLimit = 1, UpperLimit = 1000000 });
            if (n.Status != PromptStatus.OK) return null;
            var length = Number("Approved cut length per bar, including applicable bends and laps (mm)");
            if (!length.HasValue) return null;
            var mass = Number("Specified nominal mass per metre (kg/m)");
            if (!mass.HasValue) return null;
            var reference = AskText("Steel specification edition and bar schedule drawing/revision reference", 80);
            if (reference == "") return null;
            bar = EstiTakeoff.Code(bar);
            if (all.Any(x => x.Kind == "RB" && !x.Retired && x.Parent == member.Mark && x.Note.StartsWith(bar + " / ", StringComparison.Ordinal)))
                throw new ArgumentException("This bar mark is already recorded for " + member.Mark + ".");
            entry.Kind = "RB"; entry.Type = EstiTakeoff.Code(grade + "-" + EstiTakeoff.Number(dia.Value));
            entry.Floor = member.Floor; entry.Parent = member.Mark; entry.Source = member.Source; entry.Geometry = member.Geometry;
            entry.Length = n.Value; entry.Width = length.Value / 1000; entry.Height = mass.Value;
            entry.Note = bar + " / " + reference;
            return null;
        }

        private static Entity Find(Transaction tr, string handle)
        {
            long value = long.Parse(handle, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return Db.TryGetObjectId(new Handle(value), out var id) && !id.IsErased
                ? tr.GetObject(id, OpenMode.ForRead) as Entity : null;
        }

        private static TakeoffEntry RequireSource(Entity source, List<TakeoffEntry> all, Func<TakeoffEntry, bool> predicate)
        {
            var entry = all.FirstOrDefault(x => !x.Retired && x.Source == source.Handle.ToString() && predicate(x));
            if (entry == null) throw new ArgumentException("This entity has no matching active ESTI takeoff record.");
            if (Geometry(source) != entry.Geometry) throw new ArgumentException("Geometry changed for " + entry.Mark + ". Remove and measure it again.");
            return entry;
        }

        private static void CheckCurrent(Transaction tr, TakeoffEntry entry)
        {
            if (CurrentGeometry(tr, entry.Source) != entry.Geometry)
                throw new ArgumentException("Geometry changed or was erased for " + entry.Mark + ". Remove and measure it again.");
        }

        private static string Geometry(Entity entity)
        {
            string Coordinate(Point3d p) => string.Join(",", new[] { p.X, p.Y, p.Z }.Select(x => x.ToString("R", CultureInfo.InvariantCulture)));
            string geometry;
            if (entity is Line line) geometry = "L:" + Coordinate(line.StartPoint) + ":" + Coordinate(line.EndPoint);
            else if (entity is Polyline pl) geometry = "P:" + pl.Closed + ":" + string.Join(";", Enumerable.Range(0, pl.NumberOfVertices)
                .Select(i => Coordinate(pl.GetPoint3dAt(i)) + "," + pl.GetBulgeAt(i).ToString("R", CultureInfo.InvariantCulture)));
            else return "";
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes((int)Db.Insunits + ":" + geometry))).Replace("-", "");
        }

        private static void Remove(Transaction tr, List<TakeoffEntry> all)
        {
            var mark = AskText("Takeoff mark to retire", 120);
            if (mark == "") return;
            var entry = all.FirstOrDefault(x => !x.Retired && string.Equals(x.Mark, mark, StringComparison.OrdinalIgnoreCase));
            if (entry == null) throw new ArgumentException("No active record with that mark.");
            if (all.Any(x => !x.Retired && x.Parent == entry.Mark))
                throw new ArgumentException("Remove the linked opening or steel marks first.");
            if (Choice("Retire " + entry.Mark, "Yes No") != "Yes") return;
            if (entry.Label != "")
            {
                var label = Find(tr, entry.Label);
                if (label is DBText text && text.Layer == Tags)
                {
                    text.UpgradeOpen(); text.Erase();
                }
            }
            // Keep picked source outlines and the record sequence. CAD Undo reverses the retirement.
            entry.Retired = true;
            Save(tr, entry);
        }

        // Push writes beside the drawing, where ESTI looks for the linked drawing's changes.
        private static void Export(Transaction tr, List<TakeoffEntry> all, bool push = false)
        {
            var active = all.Where(x => !x.Retired).OrderBy(x => x.Mark, StringComparer.Ordinal).ToList();
            if (active.Count == 0) throw new ArgumentException("Record some takeoff quantities first.");
            if (!File.Exists(Db.Filename) || !Guid.TryParse(Db.FingerprintGuid, out var drawingId) || drawingId == Guid.Empty)
                throw new ArgumentException("Save the DWG before exporting takeoff quantities.");
            foreach (var entry in active) CheckCurrent(tr, entry);
            string path;
            if (push) path = Path.ChangeExtension(Db.Filename, null) + ".esti-push.csv";
            else
            {
                var options = new PromptSaveFileOptions("Save ESTI draft BOQ") { Filter = "BOQ CSV (*.csv)|*.csv" };
                var result = Ed.GetFileNameForSave(options);
                if (result.Status != PromptStatus.OK) return;
                path = Path.GetFullPath(result.StringResult);
            }
            if (!string.Equals(Path.GetExtension(path), ".csv", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Choose a .csv export path.");
            var lines = new[] { EstiTakeoff.Header }.Concat(EstiTakeoff.Rows(active, drawingId));
            string temp = Path.Combine(Path.GetDirectoryName(path), Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllLines(temp, lines, new UTF8Encoding(true));
                if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            Ed.WriteMessage(push ? "\nPushed " + active.Count + " takeoff marks to ESTI. Save the drawing, then review the changes in ESTI."
                : "\nDraft BOQ saved to " + path + ". Review project measurement rules before issue.");
        }
    }
}
