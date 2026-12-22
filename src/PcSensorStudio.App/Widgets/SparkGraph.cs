using System.Windows;
using System.Windows.Media;
using PcSensorStudio.Core.History;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Courbe légère : une ligne et un dégradé dessous. Les points vont de 0 (à gauche, en bas) à 1 (à droite, en haut) ;
/// un point dont la valeur est NaN (aucune mesure) interrompt la courbe au lieu d'inventer une valeur.
/// </summary>
/// <remarks>Dessin direct, sans élément par point : une mise à jour par seconde ne coûte presque rien.</remarks>
public sealed class SparkGraph : FrameworkElement
{
    public static readonly DependencyProperty SamplesProperty = DependencyProperty.Register(
        nameof(Samples), typeof(IReadOnlyList<GraphPoint>), typeof(SparkGraph), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(SparkGraph), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender, OnStrokeChanged));

    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(
        nameof(StrokeThickness), typeof(double), typeof(SparkGraph), new FrameworkPropertyMetadata(1.5, FrameworkPropertyMetadataOptions.AffectsRender, OnStrokeChanged));

    public static readonly DependencyProperty GridBrushProperty = DependencyProperty.Register(
        nameof(GridBrush), typeof(Brush), typeof(SparkGraph), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnStrokeChanged));

    public static readonly DependencyProperty IsSmoothProperty = DependencyProperty.Register(
        nameof(IsSmooth), typeof(bool), typeof(SparkGraph), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsFilledProperty = DependencyProperty.Register(
        nameof(IsFilled), typeof(bool), typeof(SparkGraph), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillOpacityProperty = DependencyProperty.Register(
        nameof(FillOpacity), typeof(double), typeof(SparkGraph), new FrameworkPropertyMetadata(0.35, FrameworkPropertyMetadataOptions.AffectsRender, OnStrokeChanged));

    private Pen? _pen;
    private Pen? _gridPen;
    private Brush? _fill;

    /// <summary>Points de la courbe, de gauche à droite.</summary>
    public IReadOnlyList<GraphPoint>? Samples
    {
        get => (IReadOnlyList<GraphPoint>?)GetValue(SamplesProperty);
        set => SetValue(SamplesProperty, value);
    }

    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    /// <summary>Lignes de repère (haut, milieu, bas). Vide : aucune.</summary>
    public Brush? GridBrush
    {
        get => (Brush?)GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    /// <summary>Courbe arrondie, qui passe par tous les points sans jamais les dépasser.</summary>
    public bool IsSmooth
    {
        get => (bool)GetValue(IsSmoothProperty);
        set => SetValue(IsSmoothProperty, value);
    }

    /// <summary>Dégradé sous la courbe.</summary>
    public bool IsFilled
    {
        get => (bool)GetValue(IsFilledProperty);
        set => SetValue(IsFilledProperty, value);
    }

    /// <summary>
    /// Opacité du dégradé au plus haut point visible de la courbe ; elle diminue régulièrement jusqu'à zéro en bas.
    /// </summary>
    public double FillOpacity
    {
        get => (double)GetValue(FillOpacityProperty);
        set => SetValue(FillOpacityProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        EnsureResources();
        if (_gridPen is not null)
        {
            foreach (var y in new[] { 0.5, height / 2, height - 0.5 })
            {
                drawingContext.DrawLine(_gridPen, new Point(0, y), new Point(width, y));
            }
        }

        if (Samples is not { Count: > 0 } points)
        {
            return;
        }

        var inset = StrokeThickness / 2;
        var usable = Math.Max(1, height - StrokeThickness);

        var line = new StreamGeometry();
        var area = new StreamGeometry();
        using (var lineContext = line.Open())
        using (var areaContext = area.Open())
        {
            var start = -1;
            for (var i = 0; i <= points.Count; i++)
            {
                var gap = i == points.Count || double.IsNaN(points[i].Y);
                if (!gap && start < 0)
                {
                    start = i;
                }
                else if (gap && start >= 0)
                {
                    DrawSegment(lineContext, areaContext, points, start, i - 1);
                    start = -1;
                }
            }
        }

        line.Freeze();
        area.Freeze();

        // Le point qui précède la période est hors du cadre : seul le trait qui en part est visible.
        drawingContext.PushClip(new RectangleGeometry(new Rect(0, -1, width + StrokeThickness, height + 2)));
        if (IsFilled)
        {
            drawingContext.DrawGeometry(_fill, null, area);
        }

        drawingContext.DrawGeometry(null, _pen, line);
        drawingContext.Pop();

        void DrawSegment(StreamGeometryContext lineContext, StreamGeometryContext areaContext, IReadOnlyList<GraphPoint> values, int first, int last)
        {
            Point At(int index) => new(values[index].X * width, inset + ((1 - values[index].Y) * usable));

            // Un point isolé est dessiné comme un petit trait, pour rester visible.
            var single = first == last;
            var begin = single ? new Point(Math.Max(0, At(first).X - 1.5), At(first).Y) : At(first);
            var end = single ? new Point(Math.Min(width, At(first).X + 1.5), At(first).Y) : At(last);

            lineContext.BeginFigure(begin, false, false);
            areaContext.BeginFigure(new Point(begin.X, height), true, true);
            areaContext.LineTo(begin, false, false);
            if (IsSmooth && last > first + 1)
            {
                // Tangentes horizontales à chaque sommet et à chaque creux : pas de dépassement, donc aucune valeur
                // inventée au-dessus d'un maximum ou sous un minimum.
                var slopes = Slopes(first, last, At);
                for (var i = first; i < last; i++)
                {
                    var from = At(i);
                    var to = At(i + 1);
                    var third = (to.X - from.X) / 3;
                    var control1 = new Point(from.X + third, from.Y + (slopes[i - first] * third));
                    var control2 = new Point(to.X - third, to.Y - (slopes[i + 1 - first] * third));
                    lineContext.BezierTo(control1, control2, to, true, true);
                    areaContext.BezierTo(control1, control2, to, false, false);
                }
            }
            else
            {
                for (var i = first + 1; i <= last; i++)
                {
                    lineContext.LineTo(At(i), true, true);
                    areaContext.LineTo(At(i), false, false);
                }
            }

            if (single)
            {
                lineContext.LineTo(end, true, false);
                areaContext.LineTo(end, false, false);
            }

            areaContext.LineTo(new Point(end.X, height), false, false);
        }
    }

    /// <summary>Pentes d'une courbe cubique monotone (méthode de Fritsch et Butland), pour des points de gauche à droite.</summary>
    private static double[] Slopes(int first, int last, Func<int, Point> at)
    {
        var slopes = new double[last - first + 1];
        var before = at(first + 1) - at(first);
        slopes[0] = before.Y / before.X;
        for (var i = first + 1; i < last; i++)
        {
            var after = at(i + 1) - at(i);
            if (before.Y * after.Y > 0)
            {
                var (weightBefore, weightAfter) = ((2 * after.X) + before.X, after.X + (2 * before.X));
                slopes[i - first] = (weightBefore + weightAfter) / ((weightBefore * before.X / before.Y) + (weightAfter * after.X / after.Y));
            }

            before = after;
        }

        slopes[^1] = before.Y / before.X;
        return slopes;
    }

    private static void OnStrokeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var graph = (SparkGraph)d;
        graph._pen = null;
        graph._gridPen = null;
        graph._fill = null;
    }

    private void EnsureResources()
    {
        if (_pen is null)
        {
            _pen = new Pen(Stroke, StrokeThickness) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            _pen.Freeze();

            var color = Stroke is SolidColorBrush solid ? solid.Color : Colors.Gray;
            var alpha = (byte)Math.Round(color.A * Math.Clamp(FillOpacity, 0, 1));
            var fill = new LinearGradientBrush(Color.FromArgb(alpha, color.R, color.G, color.B), Color.FromArgb(0, color.R, color.G, color.B), 90);
            fill.Freeze();
            _fill = fill;
        }

        if (_gridPen is null && GridBrush is { } gridBrush)
        {
            _gridPen = new Pen(gridBrush, 1) { DashStyle = new DashStyle([2, 3], 0) };
            _gridPen.Freeze();
        }
    }
}
