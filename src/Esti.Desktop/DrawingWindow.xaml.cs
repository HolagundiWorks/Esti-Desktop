using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Esti.Application;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.Win32;
using PDFtoImage;
using SkiaSharp;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;

namespace Esti.Desktop;

public partial class DrawingWindow : WorkspaceView
{
    private readonly IProjectWorkbook store;
    private readonly string path;
    private readonly string projectId;
    private readonly Action<DrawingEvidence>? link;
    private readonly DrawingEvidence? review;
    private readonly List<DrawingPoint> trace = [];
    private IReadOnlyList<DrawingPoint>? calibrationPoints;
    private decimal? knownMetres;
    private DrawingEntry? selected;
    private DxfTakeoff? dxf;
    private byte[]? bytes;
    private int page;
    private int pageCount;
    private IReadOnlyList<System.Drawing.SizeF> pageSizes = [];
    private decimal scale;
    private double zoom = 1;
    private bool calibrating;
    private bool refreshing;
    private bool busy;
    internal override bool CanLeave() => !busy;
    private const string AllLayers = "(all layers)";

    public sealed record DrawingChoice(DrawingEntry Entry)
    {
        public string Label => $"{Entry.Number} · r{Entry.Revision} · {Entry.Label}";
    }

    public DrawingWindow(IProjectWorkbook store, string path, string projectId, bool canImport, Action<DrawingEvidence>? link,
        DrawingEvidence? review = null)
    {
        InitializeComponent();
        this.store = store;
        this.path = path;
        this.projectId = projectId;
        this.link = link;
        this.review = review;
        ImportButton.IsEnabled = canImport;
        LinkButton.IsEnabled = link is not null;
        RefreshRegister(review?.DrawingId);
    }

    private void RefreshRegister(string? id)
    {
        var items = store.ListDrawings(path).Select(entry => new DrawingChoice(entry)).ToArray();
        Drawings.ItemsSource = items;
        Drawings.SelectedItem = items.FirstOrDefault(item => item.Entry.Id == id) ?? items.FirstOrDefault();
    }

    private async void Import(object sender, RoutedEventArgs args)
    {
        var dialog = new OpenFileDialog { Filter = "DXF drawings (*.dxf)|*.dxf" };
        if (dialog.ShowDialog(Shell) != true) return;
        // The filter does not stop a typed file name. PDF drawings already in a project can still be opened.
        if (!System.IO.Path.GetExtension(dialog.FileName).Equals(".dxf", StringComparison.OrdinalIgnoreCase))
        {
            Status.Text = "Choose a DXF drawing. PDF drawings can no longer be added.";
            return;
        }
        var number = Number.Text;
        var title = DrawingTitle.Text;
        DrawingEntry? entry = null;
        await Run(async () => entry = await Task.Run(() => store.AddDrawing(path, projectId, number, title, dialog.FileName)));
        if (entry is not null) RefreshRegister(entry.Id);
    }

    private async void SelectDrawing(object sender, SelectionChangedEventArgs args)
    {
        if (Drawings.SelectedItem is not DrawingChoice choice) return;
        selected = choice.Entry;
        bytes = null;
        dxf = null;
        page = review?.DrawingId == choice.Entry.Id ? Math.Max(0,review.Page-1) : 0;
        Units.SelectedIndex = -1;
        ResetPage();
        Picture.Source = null;
        await Run(async () =>
        {
            var drawing = await Task.Run(() => store.ReadDrawing(path, choice.Entry.Id));
            bytes = drawing;
            if (System.IO.Path.GetExtension(choice.Entry.FileName).Equals(".dxf",StringComparison.OrdinalIgnoreCase))
            {
                var model = await Task.Run(() => DxfTakeoff.Read(drawing));
                dxf = model;
                pageCount = 1;
                refreshing = true;
                Layers.ItemsSource = new[] { AllLayers }.Concat(model.Paths.Select(item => item.Layer).Distinct().Order()).ToArray();
                Layers.SelectedIndex = 0;
                refreshing = false;
                RenderDxf(model.Paths);
            }
            else
            {
                Layers.ItemsSource = null;
                pageSizes = await Task.Run(() => Conversion.GetPageSizes(drawing).ToArray());
                pageCount = pageSizes.Count;
                if (pageCount == 0) throw new InvalidDataException("The PDF has no pages.");
                page=Math.Min(page,pageCount-1);
                await RenderPdf(drawing);
            }
            var source = await Task.Run(() => SourceStatus(choice.Entry));
            var newer = Drawings.Items.OfType<DrawingChoice>().Any(item =>
                string.Equals(item.Entry.Number,choice.Entry.Number,StringComparison.OrdinalIgnoreCase) &&
                item.Entry.Revision > choice.Entry.Revision);
            DrawingInfo.Text = (newer ? "Superseded version · " : "") + source + (dxf is { } cad
                ? $" · DXF unit hint {cad.UnitHint} · {cad.Skipped} unsupported entities" : $" · Page {page+1}/{pageCount}");
            Status.Text = "Confirm DXF units or calibrate against two points before linking.";
            if (review is { } saved && saved.DrawingId == choice.Entry.Id && saved.Page == page+1)
            {
                if (saved.Entity.Length > 0)
                    Entities.SelectedItem = Entities.Items.OfType<DrawingPath>().FirstOrDefault(item => item.Id == saved.Entity);
                else
                    trace.AddRange(saved.Points);
                calibrationPoints = saved.CalibrationPoints;
                knownMetres = saved.KnownMetres;
                scale = saved.Scale;
                DrawOverlay();
                Status.Text = $"Stored takeoff · {saved.Quantity():G29} {saved.Unit}";
            }
        });
    }

    private static string SourceStatus(DrawingEntry entry)
    {
        if (!File.Exists(entry.SourcePath)) return "Original source missing · embedded copy available";
        try
        {
            using var original = File.OpenRead(entry.SourcePath);
            if (original.Length > 32 * 1024 * 1024) return "Original source changed · embedded version displayed";
            return Convert.ToHexString(SHA256.HashData(original)) == entry.Hash
                ? "Original source verified" : "Original source changed · embedded version displayed";
        }
        catch (IOException) { return "Original source unavailable · embedded version displayed"; }
        catch (UnauthorizedAccessException) { return "Original source unavailable · embedded version displayed"; }
    }

    private void ChangeLayer(object sender, SelectionChangedEventArgs args)
    {
        if (refreshing || dxf is not { } model) return;
        var layer = Layers.SelectedItem as string;
        RenderDxf(layer == AllLayers ? model.Paths : model.Paths.Where(item=>item.Layer==layer).ToArray());
    }

    private void RenderDxf(IReadOnlyList<DrawingPath> paths)
    {
        using var bitmap = new SKBitmap(1200,800);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(CarbonColor("layer-01"));
        var points = paths.SelectMany(item=>item.Points).ToArray();
        if (points.Length > 0)
        {
            var left=points.Min(p=>p.X); var top=points.Max(p=>p.Y);
            var factor=Math.Min(1140/Math.Max(1e-9,points.Max(p=>p.X)-left),740/Math.Max(1e-9,top-points.Min(p=>p.Y)));
            DrawingPoint Project(DrawingPoint p) => new(30+(p.X-left)*factor,30+(top-p.Y)*factor);
            using var paint = new SKPaint { Color=CarbonColor("text-primary"), StrokeWidth=1, IsAntialias=true };
            foreach (var item in paths)
            {
                var mapped = item.Points.Select(Project).ToArray();
                if (mapped.Length==1) canvas.DrawCircle((float)mapped[0].X,(float)mapped[0].Y,2,paint);
                for(var i=1;i<mapped.Length;i++)
                    canvas.DrawLine((float)mapped[i-1].X,(float)mapped[i-1].Y,(float)mapped[i].X,(float)mapped[i].Y,paint);
            }
            displayPaths = paths.Select(item => item with { Points = item.Points.Select(Project).ToArray() }).ToArray();
        }
        else displayPaths = [];
        trace.Clear();
        Entities.ItemsSource = paths;
        SetPicture(Encode(bitmap));
        DrawOverlay();
    }

    private SKColor CarbonColor(string token)
    {
        var color = ((SolidColorBrush)FindResource(token)).Color;
        return new SKColor(color.R,color.G,color.B,color.A);
    }

    private IReadOnlyList<DrawingPath> displayPaths = [];

    private async Task RenderPdf(byte[] data)
    {
        var index = page;
        var size = pageSizes[index];
        if (!float.IsFinite(size.Width) || !float.IsFinite(size.Height) || size.Width <= 0 || size.Height <= 0)
            throw new InvalidDataException("Invalid PDF page size.");
        var rendered = await Task.Run(() =>
        {
            var options = new PDFtoImage.RenderOptions(
                Width: size.Width >= size.Height ? 1400 : null,
                Height: size.Width < size.Height ? 1400 : null,
                WithAspectRatio: true);
            using var bitmap = Conversion.ToImage(data,index,options: options);
            var vectors = PdfPaths(data,index,bitmap.Width,bitmap.Height);
            return (Image:Encode(bitmap),vectors);
        });
        displayPaths = rendered.vectors;
        Entities.ItemsSource = displayPaths;
        SetPicture(rendered.Image);
    }

    private static IReadOnlyList<DrawingPath> PdfPaths(byte[] bytes,int index,int width,int height)
    {
        try
        {
            using var doc=PdfDocument.Open(bytes);
            var page=doc.GetPage(index+1);
            var box=page.CropBox.Bounds;
            // Use raster tracing when the vector and raster coordinate transforms cannot be matched.
            if (page.Rotation.Value != 0 || box.Left != 0 || box.Bottom != 0 || page.Width <= 0 || page.Height <= 0)
                return [];
            DrawingPoint Map(PdfPoint p)=>new(p.X*width/page.Width,(page.Height-p.Y)*height/page.Height);
            var paths = new List<DrawingPath>();
            foreach(var path in page.Paths.SelectMany(path=>path))
            {
                List<DrawingPoint> points=[];
                var closed=false;
                var supported=true;
                foreach(var command in path.Commands)
                {
                    switch(command)
                    {
                        case PdfSubpath.Move move when points.Count==0: points.Add(Map(move.Location));break;
                        case PdfSubpath.Line line:
                            if(points.Count==0) points.Add(Map(line.From));
                            points.Add(Map(line.To));break;
                        case PdfSubpath.Close when points.Count>0: points.Add(points[0]);closed=true;break;
                        default:supported=false;break;
                    }
                    if(!supported || points.Count>10000) break;
                }
                if(supported && points.Count>1 && points.Count<=10000)
                    paths.Add(new($"PDF path {paths.Count+1}","PDF",points,closed));
                if(paths.Count>=10000) break;
            }
            return paths;
        }
        catch (Exception error) when (error is IOException or InvalidOperationException or ArgumentException
            or NotSupportedException or PdfDocumentFormatException) { return []; }
    }

    private static byte[] Encode(SKBitmap bitmap)
    {
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png,100);
        return encoded.ToArray();
    }

    private void SetPicture(byte[] png)
    {
        using var stream=new MemoryStream(png);
        var frame=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
        Picture.Source=frame;
        Surface.Width=frame.PixelWidth;
        Surface.Height=frame.PixelHeight;
    }

    private async void Previous(object sender,RoutedEventArgs args) => await Page(-1);
    private async void Next(object sender,RoutedEventArgs args) => await Page(1);
    private async Task Page(int delta)
    {
        if (dxf is not null || bytes is not { } data || page+delta<0 || page+delta>=pageCount) return;
        await Run(async ()=>{
            page+=delta;
            ResetPage();
            Picture.Source=null;
            await RenderPdf(data);
            DrawingInfo.Text=$"Page {page+1}/{pageCount}";
            Status.Text=displayPaths.Count==0 ? "Calibrate this page and trace on the raster image."
                : "Calibrate this page, then trace or select a vector path.";
        });
    }

    private void ResetPage()
    {
        trace.Clear(); calibrationPoints=null; knownMetres=null; scale=0; calibrating=false;
        displayPaths=[]; Entities.ItemsSource=null;
        Overlay.Children.Clear();
    }

    private void ZoomIn(object sender,RoutedEventArgs args)=>Zoom(1.25);
    private void ZoomOut(object sender,RoutedEventArgs args)=>Zoom(.8);
    private void Zoom(double factor)
    {
        zoom=Math.Clamp(zoom*factor,.2,5);
        Surface.LayoutTransform=new ScaleTransform(zoom,zoom);
    }

    private void ChangeUnits(object sender, SelectionChangedEventArgs args)
    {
        if (dxf is null || Units.SelectedItem is not ComboBoxItem { Content:string unit }) return;
        scale=MeasurementCalculator.ConvertQuantity(1,unit,"m");
        Status.Text=$"DXF unit confirmed · {unit}";
    }

    private void Calibrate(object sender,RoutedEventArgs args)
    {
        if (dxf is not null || Picture.Source is null) return;
        if(!decimal.TryParse(Known.Text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var metres)||metres<=0)
        { Status.Text="Enter a positive known length in metres using a decimal point.";return; }
        Clear(sender,args); knownMetres=metres; scale=0; calibrationPoints=null; calibrating=true;
        Status.Text="Select the two ends of the known distance.";
    }

    private void Pick(object sender,MouseButtonEventArgs args)
    {
        if(Picture.Source is null)return;
        var p=args.GetPosition(Surface);
        if(dxf is not null)
        {
            var closest=displayPaths.Select((path,index)=>(index, distance: HitDistance(path,new(p.X,p.Y))))
                .MinBy(candidate=>candidate.distance);
            if (displayPaths.Count>0 && closest.distance<=12/zoom) Entities.SelectedIndex=closest.index;
            return;
        }
        if(trace.Count>=10000)return;
        Entities.SelectedIndex=-1;
        trace.Add(new(p.X,p.Y));
        if(calibrating && trace.Count==2)
        {
            try
            {
                scale=DrawingEvidence.Calibrate(trace[0],trace[1],knownMetres!.Value);
                calibrationPoints=trace.ToArray();
                Status.Text="Page calibrated. Select a vector path or trace points.";
            }
            catch(ArgumentException error) { Status.Text=error.Message; }
            calibrating=false;trace.Clear();
        }
        DrawOverlay();
    }

    private static double HitDistance(DrawingPath path,DrawingPoint point)
    {
        static double Distance(DrawingPoint a,DrawingPoint b) => Math.Sqrt(Math.Pow(a.X-b.X,2)+Math.Pow(a.Y-b.Y,2));
        var best=Distance(path.Points[0],point);
        for(var i=1;i<path.Points.Count;i++)
        {
            var a=path.Points[i-1];var b=path.Points[i];var x=b.X-a.X;var y=b.Y-a.Y;
            var length=x*x+y*y;
            if(length==0)continue;
            var fraction=Math.Clamp(((point.X-a.X)*x+(point.Y-a.Y)*y)/length,0,1);
            best=Math.Min(best,Distance(new(a.X+fraction*x,a.Y+fraction*y),point));
        }
        return best;
    }

    private void SelectEntity(object sender,SelectionChangedEventArgs args)
    {
        if(Entities.SelectedIndex>=0){trace.Clear();calibrating=false;}
        DrawOverlay();
    }

    private void Clear(object sender,RoutedEventArgs args)
    {
        trace.Clear();Entities.SelectedIndex=-1;calibrating=false;DrawOverlay();
    }

    private void DrawOverlay()
    {
        if(Overlay is null)return;
        Overlay.Children.Clear();
        if(calibrationPoints is not null) Draw(calibrationPoints,"support-error");
        var selectedPoints=Entities.SelectedIndex>=0 && Entities.SelectedIndex<displayPaths.Count
            ? displayPaths[Entities.SelectedIndex].Points : trace;
        Draw(selectedPoints,"border-interactive");

        void Draw(IEnumerable<DrawingPoint> points, string colorToken)
        {
            var line=new Polyline { StrokeThickness=2 };
            line.SetResourceReference(Shape.StrokeProperty,colorToken);
            foreach(var point in points)
            {
                line.Points.Add(new(point.X,point.Y));
                var mark=new Ellipse { Width=6,Height=6 };
                mark.SetResourceReference(Shape.FillProperty,colorToken);
                Canvas.SetLeft(mark,point.X-3);Canvas.SetTop(mark,point.Y-3);
                Overlay.Children.Add(mark);
            }
            Overlay.Children.Add(line);
        }
    }

    private DrawingEvidence Evidence()
    {
        if(selected is null || Picture.Source is not BitmapSource image) throw new ArgumentException("Open a drawing first.");
        if(scale<=0) throw new ArgumentException("Confirm DXF units or calibrate this PDF page before measuring.");
        var mode=(string)((ComboBoxItem)Mode.SelectedItem).Content;
        var path=Entities.SelectedItem as DrawingPath;
        if(mode=="Area" && path is {Closed:false})throw new ArgumentException("Select a closed vector path for area.");
        var points=path?.Points??trace.ToArray();
        if(mode=="Count" && path is not null)points=[path.Points[0]];
        return new(selected.Id,selected.Hash,page+1,mode,mode switch {"Length"=>"m","Area"=>"m²",_=>"each"},
            scale,points,path?.Id??"",calibrationPoints,knownMetres) { ViewWidth=image.PixelWidth,ViewHeight=image.PixelHeight };
    }

    private async void Preview(object sender,RoutedEventArgs args) => await Run(() =>
    {
        var evidence=Evidence();
        Status.Text=$"{evidence.Quantity():G29} {evidence.Unit}";
        return Task.CompletedTask;
    });

    private async void Link(object sender,RoutedEventArgs args) => await Run(() =>
    {
        var evidence=Evidence();
        var quantity=evidence.Quantity();
        link?.Invoke(evidence);
        Status.Text=$"Linked {quantity:G29} {evidence.Unit} to selected item.";
        return Task.CompletedTask;
    });

    private async Task Run(Func<Task> action)
    {
        if(busy)return;
        busy=true; IsEnabled=false;
        try{await action();}
        catch(Exception error)when(error is IOException or InvalidDataException or ArgumentException or InvalidOperationException
            or DbException or UnauthorizedAccessException or OverflowException or NotSupportedException or PDFtoImage.Exceptions.PdfException)
        {Status.Text=error.Message;}
        finally{busy=false;IsEnabled=true;}
    }
}
