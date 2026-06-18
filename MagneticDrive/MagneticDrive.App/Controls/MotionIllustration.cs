using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MagneticDrive.Models;

namespace MagneticDrive.Controls;

/// <summary>
/// 运动模式图示控件：用等轴测三维示意显示坐标轴、运动平面、轨迹和磁场方向。
/// </summary>
public class MotionIllustration : Canvas
{
    public static readonly DependencyProperty ModeProperty =
        DependencyProperty.Register(nameof(Mode), typeof(MotionMode), typeof(MotionIllustration),
            new FrameworkPropertyMetadata(MotionMode.Rotation, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AxisProperty =
        DependencyProperty.Register(nameof(Axis), typeof(Axis), typeof(MotionIllustration),
            new FrameworkPropertyMetadata(Axis.X, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DirectionProperty =
        DependencyProperty.Register(nameof(Direction), typeof(RotationDirection), typeof(MotionIllustration),
            new FrameworkPropertyMetadata(RotationDirection.Forward, FrameworkPropertyMetadataOptions.AffectsRender));

    public MotionMode Mode { get => (MotionMode)GetValue(ModeProperty); set => SetValue(ModeProperty, value); }
    public Axis Axis { get => (Axis)GetValue(AxisProperty); set => SetValue(AxisProperty, value); }
    public RotationDirection Direction { get => (RotationDirection)GetValue(DirectionProperty); set => SetValue(DirectionProperty, value); }

    private static readonly Brush BackgroundBrush = Brush("#18212B");
    private static readonly Brush PanelBrush = Brush("#202B36");
    private static readonly Brush GridBrush = Brush("#314050", 0x70);
    private static readonly Brush PlaneBrush = Brush("#FF9500", 0x24);
    private static readonly Brush PlaneStrokeBrush = Brush("#FFB800", 0x75);
    private static readonly Brush AxisBrush = Brush("#7F8FA3");
    private static readonly Brush XBrush = Brush("#FF6B6B");
    private static readonly Brush YBrush = Brush("#4FC3F7");
    private static readonly Brush ZBrush = Brush("#B26DFF");
    private static readonly Brush ActiveBrush = Brush("#FFB800");
    private static readonly Brush ParticleBrush = Brush("#FFFFFF");
    private static readonly Brush ParticleGlowBrush = Brush("#FFB800", 0x70);
    private static readonly Brush ShadowBrush = Brush("#000000", 0x35);
    private static readonly Brush TextBrush = Brush("#B9C4D0");
    private static readonly Brush ActiveAxisBrush = Brush("#FFB800");
    private static readonly Typeface LabelTypeface = new("Microsoft YaHei UI");

    private static readonly Pen GridPen = Pen(GridBrush, 1);
    private static readonly Pen PlanePen = Pen(PlaneStrokeBrush, 1.3);
    private static readonly Pen AxisPen = Pen(AxisBrush, 1.6);
    private static readonly Pen XPen = Pen(XBrush, 2.4);
    private static readonly Pen YPen = Pen(YBrush, 2.4);
    private static readonly Pen ZPen = Pen(ZBrush, 2.4);
    private static readonly Pen ActiveAxisPen = Pen(ActiveAxisBrush, 2.8);
    private static readonly Pen ActivePen = Pen(ActiveBrush, 2.8);
    private static readonly Pen MotionGlowPen = Pen(Brush("#FFB800", 0x38), 7);
    private static readonly Pen MotionPen = Pen(ActiveBrush, 2.6);
    private static readonly Pen MotionDashPen = Pen(ActiveBrush, 2.2, DashStyles.Dash);
    private static readonly Pen OffsetPen = Pen(ZBrush, 2.5);

    static MotionIllustration()
    {
        foreach (var freezable in new Freezable[]
        {
            (Freezable)BackgroundBrush, (Freezable)PanelBrush, (Freezable)GridBrush,
            (Freezable)PlaneBrush, (Freezable)PlaneStrokeBrush, (Freezable)AxisBrush,
            (Freezable)XBrush, (Freezable)YBrush, (Freezable)ZBrush, (Freezable)ActiveBrush,
            (Freezable)ParticleBrush, (Freezable)ParticleGlowBrush, (Freezable)ShadowBrush,
            (Freezable)TextBrush, (Freezable)ActiveAxisBrush, GridPen, PlanePen, AxisPen, XPen, YPen, ZPen, ActiveAxisPen, ActivePen,
            MotionGlowPen, MotionPen, MotionDashPen, OffsetPen
        })
        {
            freezable.Freeze();
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        var w = ActualWidth > 0 ? ActualWidth : 260;
        var h = ActualHeight > 0 ? ActualHeight : 220;
        var bounds = new Rect(0, 0, w, h);
        var origin = new Point(w * 0.5, h * 0.58);
        var len = Math.Min(w, h) * 0.34;

        DrawBackdrop(dc, bounds, origin, len);
        DrawActivePlane(dc, origin, len);
        DrawAxes(dc, origin, len);
        DrawMode(dc, origin, len);
    }

    private static Point Project(double x, double y, double z, Point origin)
    {
        return new Point(
            origin.X + x * 0.74 - y * 0.74,
            origin.Y + x * 0.34 + y * 0.34 - z * 0.86);
    }

    private static (double X, double Y, double Z) Vec(Axis axis)
    {
        return axis switch
        {
            Axis.X => (1, 0, 0),
            Axis.Y => (0, 1, 0),
            _ => (0, 0, 1)
        };
    }

    private static ((double X, double Y, double Z) A, (double X, double Y, double Z) B) PlaneBasis(Axis axis)
    {
        return axis switch
        {
            Axis.X => ((0, 1, 0), (0, 0, 1)),
            Axis.Y => ((1, 0, 0), (0, 0, 1)),
            _ => ((1, 0, 0), (0, 1, 0))
        };
    }

    private static Point ProjectVec((double X, double Y, double Z) v, Point origin, double scale)
    {
        return Project(v.X * scale, v.Y * scale, v.Z * scale, origin);
    }

    private static (double X, double Y, double Z) Add(
        (double X, double Y, double Z) a,
        (double X, double Y, double Z) b,
        double bScale = 1)
    {
        return (a.X + b.X * bScale, a.Y + b.Y * bScale, a.Z + b.Z * bScale);
    }

    private static (double X, double Y, double Z) Mul((double X, double Y, double Z) v, double scale)
    {
        return (v.X * scale, v.Y * scale, v.Z * scale);
    }

    private void DrawBackdrop(DrawingContext dc, Rect bounds, Point origin, double len)
    {
        dc.DrawRoundedRectangle(BackgroundBrush, null, bounds, 8, 8);
        dc.DrawRoundedRectangle(PanelBrush, null, new Rect(10, 10, Math.Max(0, bounds.Width - 20), Math.Max(0, bounds.Height - 20)), 8, 8);

        for (var i = -2; i <= 2; i++)
        {
            var a = Project(-len, i * len * 0.32, 0, origin);
            var b = Project(len, i * len * 0.32, 0, origin);
            var c = Project(i * len * 0.32, -len, 0, origin);
            var d = Project(i * len * 0.32, len, 0, origin);
            dc.DrawLine(GridPen, a, b);
            dc.DrawLine(GridPen, c, d);
        }

        var shadow = new Rect(origin.X - len * 0.72, origin.Y + len * 0.12, len * 1.44, len * 0.36);
        dc.DrawEllipse(ShadowBrush, null, new Point(shadow.X + shadow.Width / 2, shadow.Y + shadow.Height / 2), shadow.Width / 2, shadow.Height / 2);
    }

    private void DrawAxes(DrawingContext dc, Point origin, double len)
    {
        DrawAxis(dc, origin, Axis.X, len, "X", XPen, Axis == Axis.X);
        DrawAxis(dc, origin, Axis.Y, len, "Y", YPen, Axis == Axis.Y);
        DrawAxis(dc, origin, Axis.Z, len, "Z", ZPen, Axis == Axis.Z);

        dc.DrawEllipse(Brush("#DDE6F0"), null, origin, 3.4, 3.4);
    }

    private void DrawAxis(DrawingContext dc, Point origin, Axis axis, double len, string label, Pen colorPen, bool active)
    {
        var v = Vec(axis);
        var end = ProjectVec(v, origin, len);
        var pen = active ? ActiveAxisPen : colorPen;

        dc.DrawLine(AxisPen, origin, ProjectVec(Mul(v, -0.25), origin, len));
        dc.DrawLine(pen, origin, end);
        DrawArrowHead(dc, origin, end, pen.Brush, 8);

        var labelOffset = axis switch
        {
            Axis.X => new Vector(10, 3),
            Axis.Y => new Vector(-22, 3),
            _ => new Vector(-5, -22)
        };
        DrawLabel(dc, label, end + labelOffset, active ? pen.Brush : TextBrush, active ? 13 : 12);
    }

    private void DrawActivePlane(DrawingContext dc, Point origin, double len)
    {
        if (Mode is MotionMode.ShakingSwing or MotionMode.Directional)
            return;

        var points = OrbitPoints(Axis, origin, len, 0.47, 0.11, 80, true);
        var geometry = BuildPolyline(points, close: true);
        dc.DrawGeometry(PlaneBrush, PlanePen, geometry);
    }

    private void DrawMode(DrawingContext dc, Point origin, double len)
    {
        switch (Mode)
        {
            case MotionMode.Rotation:
                DrawOrbit(dc, origin, len, "旋转轨迹");
                break;
            case MotionMode.Rolling:
                DrawRolling(dc, origin, len);
                break;
            case MotionMode.RealTime:
                DrawOrbit(dc, origin, len, "实时旋转");
                break;
            case MotionMode.Helical:
                DrawHelix(dc, origin, len);
                break;
            case MotionMode.ConicalSwing:
                DrawOrbit(dc, origin, len, "旋转分量");
                DrawOffsetArrow(dc, origin, len);
                break;
            case MotionMode.ShakingSwing:
                DrawShaking(dc, origin, len);
                break;
            case MotionMode.Directional:
                DrawDirectional(dc, origin, len);
                break;
        }
    }

    private void DrawOrbit(DrawingContext dc, Point origin, double len, string label)
    {
        var points = OrbitPoints(Axis, origin, len, 0.52, 0.14, 64, false);
        if (Direction == RotationDirection.Reverse)
            points.Reverse();

        var path = BuildPolyline(points, close: false);
        dc.DrawGeometry(null, MotionGlowPen, path);
        dc.DrawGeometry(null, MotionPen, path);
        DrawArrowHead(dc, points[3], points[0], MotionPen.Brush, 8);
        DrawArrowHead(dc, points[^3], points[^1], MotionPen.Brush, 9);

        DrawParticle(dc, points[(int)(points.Count * 0.72)]);
        DrawSmallCaption(dc, label, points[10]);
    }

    private void DrawRolling(DrawingContext dc, Point origin, double len)
    {
        var axis = Vec(Axis);
        var basis = PlaneBasis(Axis);
        var dir = Direction == RotationDirection.Forward ? 1 : -1;
        var pathPoints = new List<Point>();
        var wheelPoints = new List<Point>();
        var wheelCenter = Add(Mul(axis, 0.24 * dir), basis.B, -0.08);
        var guidePoints = new List<Point>();

        for (var i = 0; i <= 72; i++)
        {
            var t = i / 72.0;
            var advance = (t - 0.5) * 1.15 * dir;
            var ripple = Math.Sin(t * Math.PI * 4) * 0.045;
            pathPoints.Add(ProjectVec(Add(Mul(axis, advance), basis.B, ripple), origin, len));
        }

        for (var i = 0; i <= 18; i++)
        {
            var t = i / 18.0;
            var advance = (t - 0.5) * 1.05 * dir;
            guidePoints.Add(ProjectVec(Add(Mul(axis, advance), basis.B, -0.18), origin, len));
        }

        for (var i = 0; i <= 64; i++)
        {
            var a = i / 64.0 * Math.PI * 2;
            var p = Add(wheelCenter, basis.A, Math.Cos(a) * 0.16);
            p = Add(p, basis.B, Math.Sin(a) * 0.16);
            wheelPoints.Add(ProjectVec(p, origin, len));
        }

        var advancePath = BuildPolyline(pathPoints, false);
        var wheelPath = BuildPolyline(wheelPoints, true);
        var guidePath = BuildPolyline(guidePoints, false);
        dc.DrawGeometry(null, MotionGlowPen, advancePath);
        dc.DrawGeometry(null, MotionPen, advancePath);
        dc.DrawGeometry(null, PlanePen, wheelPath);
        dc.DrawGeometry(null, MotionDashPen, guidePath);
        DrawArrowHead(dc, pathPoints[^4], pathPoints[^1], MotionPen.Brush, 9);
        DrawArrowHead(dc, guidePoints[^4], guidePoints[^1], MotionDashPen.Brush, 8);
        DrawParticle(dc, wheelPoints[16]);
        DrawSmallCaption(dc, "滚动推进", pathPoints[8]);
    }

    private void DrawHelix(DrawingContext dc, Point origin, double len)
    {
        var axis = Vec(Axis);
        var basis = PlaneBasis(Axis);
        var points = new List<Point>();
        var dir = Direction == RotationDirection.Forward ? 1 : -1;
        var axisStart = ProjectVec(Mul(axis, -0.62 * dir), origin, len);
        var axisEnd = ProjectVec(Mul(axis, 0.62 * dir), origin, len);

        for (var i = 0; i <= 100; i++)
        {
            var t = (i / 100.0 - 0.5) * 1.1;
            var angle = dir * i / 100.0 * Math.PI * 5.0;
            var center = Mul(axis, t);
            var ring = Add(Mul(basis.A, Math.Cos(angle) * 0.18), basis.B, Math.Sin(angle) * 0.18);
            points.Add(ProjectVec(Add(center, ring), origin, len));
        }

        var path = BuildPolyline(points, false);
        dc.DrawLine(MotionDashPen, axisStart, axisEnd);
        DrawArrowHead(dc, axisStart, axisEnd, MotionDashPen.Brush, 9);
        dc.DrawGeometry(null, MotionGlowPen, path);
        dc.DrawGeometry(null, MotionPen, path);
        DrawArrowHead(dc, points[^4], points[^1], MotionPen.Brush, 9);
        DrawParticle(dc, points[^1]);
        DrawSmallCaption(dc, Direction == RotationDirection.Forward ? "正向螺旋" : "反向螺旋", points[18]);
    }

    private void DrawShaking(DrawingContext dc, Point origin, double len)
    {
        var axis = Vec(Axis);
        var basis = PlaneBasis(Axis).B;
        var points = new List<Point>();

        for (var i = 0; i <= 60; i++)
        {
            var t = i / 60.0;
            var p = (t - 0.5) * 1.25;
            var wobble = Math.Sin(t * Math.PI * 4) * 0.08;
            points.Add(ProjectVec(Add(Mul(axis, p), basis, wobble), origin, len));
        }

        var path = BuildPolyline(points, false);
        dc.DrawGeometry(null, MotionGlowPen, path);
        dc.DrawGeometry(null, MotionDashPen, path);
        DrawArrowHead(dc, points[8], points[0], MotionDashPen.Brush, 8);
        DrawArrowHead(dc, points[^9], points[^1], MotionDashPen.Brush, 8);
        DrawParticle(dc, points[points.Count / 2]);
        DrawSmallCaption(dc, "往复摆动", points[6]);
    }

    private void DrawDirectional(DrawingContext dc, Point origin, double len)
    {
        DrawFieldArrow(dc, origin, Axis.X, len * 0.58, XBrush, "X");
        DrawFieldArrow(dc, origin, Axis.Y, len * 0.58, YBrush, "Y");
        DrawFieldArrow(dc, origin, Axis.Z, len * 0.58, ZBrush, "Z");

        var sum = Project(len * 0.34, len * 0.34, len * 0.34, origin);
        dc.DrawLine(MotionGlowPen, origin, sum);
        dc.DrawLine(MotionPen, origin, sum);
        DrawArrowHead(dc, origin, sum, MotionPen.Brush, 10);
        DrawParticle(dc, sum);
        DrawSmallCaption(dc, "合成磁场", sum + new Vector(8, -18));
    }

    private void DrawFieldArrow(DrawingContext dc, Point origin, Axis axis, double len, Brush brush, string label)
    {
        var end = ProjectVec(Vec(axis), origin, len);
        var pen = Pen(brush, 2.0);
        dc.DrawLine(pen, origin, end);
        DrawArrowHead(dc, origin, end, brush, 8);
        DrawLabel(dc, label, end + new Vector(5, 2), brush, 11);
    }

    private void DrawOffsetArrow(DrawingContext dc, Point origin, double len)
    {
        var start = ProjectVec(Vec(Axis), origin, len * 0.18);
        var end = ProjectVec(Vec(Axis), origin, len * 0.86);
        dc.DrawLine(OffsetPen, start, end);
        DrawArrowHead(dc, start, end, OffsetPen.Brush, 10);
        DrawSmallCaption(dc, "直流偏置", end + new Vector(8, -10));
    }

    private static List<Point> OrbitPoints(Axis axis, Point origin, double len, double radius, double offset, int count, bool full)
    {
        var basis = PlaneBasis(axis);
        var normal = Vec(axis);
        var points = new List<Point>(count + 1);
        var start = full ? 0 : -0.25 * Math.PI;
        var sweep = full ? Math.PI * 2 : Math.PI * 1.62;

        for (var i = 0; i <= count; i++)
        {
            var a = start + sweep * i / count;
            var p = Mul(normal, offset);
            p = Add(p, basis.A, Math.Cos(a) * radius);
            p = Add(p, basis.B, Math.Sin(a) * radius);
            points.Add(ProjectVec(p, origin, len));
        }

        return points;
    }

    private static StreamGeometry BuildPolyline(IReadOnlyList<Point> points, bool close)
    {
        var geo = new StreamGeometry();
        using var ctx = geo.Open();
        ctx.BeginFigure(points[0], close, close);
        for (var i = 1; i < points.Count; i++)
            ctx.LineTo(points[i], true, true);
        geo.Freeze();
        return geo;
    }

    private static void DrawParticle(DrawingContext dc, Point p)
    {
        dc.DrawEllipse(ParticleGlowBrush, null, p, 11, 11);
        dc.DrawEllipse(ParticleBrush, Pen(ActiveBrush, 1.2), p, 4.3, 4.3);
    }

    private static void DrawArrowHead(DrawingContext dc, Point from, Point to, Brush brush, double size)
    {
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 0.5)
            return;

        var nx = dx / length;
        var ny = dy / length;
        var p1 = new Point(to.X - size * (nx - ny * 0.42), to.Y - size * (ny + nx * 0.42));
        var p2 = new Point(to.X - size * (nx + ny * 0.42), to.Y - size * (ny - nx * 0.42));

        var geo = new StreamGeometry();
        using var ctx = geo.Open();
        ctx.BeginFigure(to, true, true);
        ctx.LineTo(p1, true, false);
        ctx.LineTo(p2, true, false);
        geo.Freeze();
        dc.DrawGeometry(brush, null, geo);
    }

    private void DrawLabel(DrawingContext dc, string text, Point position, Brush brush, double size)
    {
        var ft = new FormattedText(
            text,
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            LabelTypeface,
            size,
            brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(ft, position);
    }

    private void DrawSmallCaption(DrawingContext dc, string text, Point position)
    {
        var ft = new FormattedText(
            text,
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            LabelTypeface,
            11,
            TextBrush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

        var rect = new Rect(position.X - 6, position.Y - 3, ft.Width + 12, ft.Height + 6);
        dc.DrawRoundedRectangle(Brush("#111820", 0xCC), Pen(Brush("#3A4755", 0xAA), 1), rect, 4, 4);
        dc.DrawText(ft, new Point(position.X, position.Y));
    }

    private static SolidColorBrush Brush(string hex, byte alpha = 0xFF)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        color.A = alpha;
        return new SolidColorBrush(color);
    }

    private static Pen Pen(Brush brush, double thickness, DashStyle? dashStyle = null)
    {
        var pen = new Pen(brush, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round,
            DashStyle = dashStyle
        };
        return pen;
    }
}
