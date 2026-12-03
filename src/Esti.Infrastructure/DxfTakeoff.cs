using System.Globalization;
using System.Text;
using Esti.Domain;

namespace Esti.Infrastructure;

public sealed record DrawingPath(string Id, string Layer, IReadOnlyList<DrawingPoint> Points, bool Closed);
public sealed record DxfTakeoff(IReadOnlyList<DrawingPath> Paths, string UnitHint, int Skipped)
{
    private sealed record Entity(string Kind, (int Code,string Value)[] Values)
    {
        public string Get(int code, string fallback = "") => Values.FirstOrDefault(x => x.Code == code).Value ?? fallback;
        public double Number(int code, double fallback = 0) => Parse(Get(code, fallback.ToString(CultureInfo.InvariantCulture)));
    }

    public static DxfTakeoff Read(byte[] bytes)
    {
        using var reader = new StreamReader(new MemoryStream(bytes, writable: false), Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true);
        var pairs = new List<(int Code,string Value)>();
        while (reader.ReadLine() is { } group)
        {
            if (pairs.Count >= 500_000) throw new InvalidDataException("DXF exceeds the supported group count.");
            if (!int.TryParse(group.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var code)
                || reader.ReadLine() is not { } value)
                throw new InvalidDataException("DXF contains a malformed group.");
            pairs.Add((code,value.Trim()));
        }

        var paths = new List<DrawingPath>();
        var entities = new List<Entity>();
        var blocks = new Dictionary<string,(DrawingPoint Base,List<Entity> Entities)>(StringComparer.OrdinalIgnoreCase);
        var section = "";
        var unitsIndex = pairs.FindIndex(pair => pair == (9,"$INSUNITS")) + 1;
        var units = unitsIndex > 0 && unitsIndex < pairs.Count && pairs[unitsIndex].Code == 70 ? pairs[unitsIndex].Value : "";
        List<Entity>? block = null;
        for (var i = 0; i < pairs.Count;)
        {
            var (code, value) = pairs[i++];
            if (code != 0) continue;
            var start = i;
            while (i < pairs.Count && pairs[i].Code != 0) i++;
            var entity = new Entity(value, pairs.GetRange(start,i-start).ToArray());
            if (value == "SECTION") { section = entity.Get(2); continue; }
            if (value == "ENDSEC") { section = ""; continue; }
            if (section == "ENTITIES") entities.Add(entity);
            if (section != "BLOCKS") continue;
            if (value == "BLOCK")
            {
                block = [];
                blocks[entity.Get(2)] = (new(entity.Number(10),entity.Number(20)),block);
            }
            else if (value == "ENDBLK") block = null;
            else block?.Add(entity);
        }
        if (!pairs.Any(pair => pair == (0,"SECTION")) || !pairs.Any(pair => pair == (0,"EOF")))
            throw new InvalidDataException("The file is missing DXF section or EOF markers.");

        var skipped = 0;
        var vertices = 0;
        var active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entity in entities) Visit(entity,p=>p,"0","",0);
        return new(paths, units switch { "1"=>"in", "2"=>"ft", "4"=>"mm", "5"=>"cm", "6"=>"m", _=>"Unspecified" },skipped);

        void Visit(Entity entity, Func<DrawingPoint,DrawingPoint> transform, string parentLayer, string prefix, int depth)
        {
            if (paths.Count >= 30_000 || vertices >= 500_000 || depth >= 16)
                throw new InvalidDataException("DXF exceeds the supported expanded geometry limit.");
            if (entity.Get(67) == "1") { skipped++; return; }
            var layer = entity.Get(8,"0");
            if (layer == "0") layer = parentLayer;
            var id = prefix + entity.Get(5,$"{paths.Count}:{skipped}");
            if (entity.Kind == "INSERT")
            {
                var name = entity.Get(2);
                if (!blocks.TryGetValue(name,out var entry) || !active.Add(name) ||
                    entity.Number(70,1)>1 || entity.Number(71,1)>1 || entity.Number(230,1)!=1)
                { skipped++; return; }
                var sx = entity.Number(41,1); var sy = entity.Number(42,1);
                var angle = entity.Number(50)*Math.PI/180;
                var cos=Math.Cos(angle); var sin=Math.Sin(angle);
                var x=entity.Number(10); var y=entity.Number(20);
                DrawingPoint Insert(DrawingPoint point)
                {
                    var a=(point.X-entry.Base.X)*sx; var b=(point.Y-entry.Base.Y)*sy;
                    return transform(new(x+a*cos-b*sin,y+a*sin+b*cos));
                }
                foreach (var child in entry.Entities) Visit(child,Insert,layer,id+"/",depth+1);
                active.Remove(name);
                return;
            }
            if (entity.Number(210)!=0 || entity.Number(220)!=0 || entity.Number(230,1)!=1)
            { skipped++; return; }
            List<DrawingPoint> points = [];
            var closed = false;
            switch(entity.Kind)
            {
                case "POINT": points.Add(new(entity.Number(10),entity.Number(20))); break;
                case "LINE":
                    if (entity.Number(30) != entity.Number(31)) { skipped++; return; }
                    points.Add(new(entity.Number(10),entity.Number(20)));
                    points.Add(new(entity.Number(11),entity.Number(21)));
                    break;
                case "CIRCLE":
                case "ARC":
                    closed = entity.Kind == "CIRCLE";
                    var startAngle = closed ? 0 : entity.Number(50);
                    var sweep = closed ? 360 : (entity.Number(51)-startAngle+360)%360;
                    var radius = entity.Number(40);
                    var center = new DrawingPoint(entity.Number(10),entity.Number(20));
                    var segments = Math.Max(1,(int)Math.Ceiling(sweep));
                    for (var i=0;i<(closed ? segments : segments+1);i++)
                    {
                        var radians=(startAngle+sweep*i/segments)*Math.PI/180;
                        points.Add(new(center.X+radius*Math.Cos(radians),center.Y+radius*Math.Sin(radians)));
                    }
                    if (closed) points.Add(points[0]);
                    break;
                case "LWPOLYLINE":
                    closed = ((int)entity.Number(70)&1) != 0;
                    var verticesWithBulge = new List<(DrawingPoint Point,double Bulge)>();
                    foreach (var value in entity.Values)
                    {
                        if (value.Code == 10) verticesWithBulge.Add((new(Parse(value.Value),0),0));
                        else if (verticesWithBulge.Count > 0 && value.Code is 20 or 42)
                        {
                            var last = verticesWithBulge[^1];
                            verticesWithBulge[^1] = value.Code == 20
                                ? (last.Point with { Y = Parse(value.Value) },last.Bulge)
                                : (last.Point,Parse(value.Value));
                        }
                    }
                    if (verticesWithBulge.Count == 0) break;
                    points.Add(verticesWithBulge[0].Point);
                    var edges = verticesWithBulge.Count - (closed ? 0 : 1);
                    for (var n=0;n<edges;n++)
                    {
                        var (a,bulge)=verticesWithBulge[n];
                        var b=verticesWithBulge[(n+1)%verticesWithBulge.Count].Point;
                        if (bulge != 0 && a != b)
                        {
                            var x=b.X-a.X;var y=b.Y-a.Y;
                            var offset=(1/bulge-bulge)/4;
                            var origin=new DrawingPoint((a.X+b.X)/2-y*offset,(a.Y+b.Y)/2+x*offset);
                            var beginning=Math.Atan2(a.Y-origin.Y,a.X-origin.X);
                            var r=Math.Sqrt(Math.Pow(a.X-origin.X,2)+Math.Pow(a.Y-origin.Y,2));
                            var turn=4*Math.Atan(bulge);
                            var count=(int)Math.Ceiling(Math.Abs(turn)*180/Math.PI);
                            for (var s=1;s<count;s++)
                            {
                                var theta=beginning+turn*s/count;
                                points.Add(new(origin.X+r*Math.Cos(theta),origin.Y+r*Math.Sin(theta)));
                            }
                        }
                        points.Add(b);
                        if (points.Count > 10000) { skipped++; return; }
                    }
                    break;
                default: skipped++; return;
            }
            if (points.Count == 0) return;
            var mapped = points.Select(transform).ToArray();
            if (mapped.Any(point => !double.IsFinite(point.X) || !double.IsFinite(point.Y)))
                throw new InvalidDataException("DXF transform produced non-finite coordinates.");
            if (mapped.Length > 500_000 - vertices)
                throw new InvalidDataException("DXF exceeds the supported expanded geometry limit.");
            vertices += mapped.Length;
            paths.Add(new(id,layer,mapped,closed));
        }
    }

    private static double Parse(string value) =>
        double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out var number)
        && double.IsFinite(number) && Math.Abs(number)<=1e12 ? number :
            throw new InvalidDataException("DXF contains an unsupported coordinate.");
}
