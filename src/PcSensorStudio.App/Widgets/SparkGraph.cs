using System.Windows;
using System.Windows.Media;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Courbe légère : une ligne et un dégradé dessous. Les points valent entre 0 (bas) et 1 (haut), régulièrement
/// espacés dans le temps ; un point NaN (aucune mesure) interrompt la courbe au lieu d'inventer une valeur.
/// </summary>
/// <remarks>Dessin direct, sans élément par point : une mise à jour par seconde ne coûte presque rien.</remarks>
public sealed class SparkGraph : FrameworkElement
{
    public static readonly DependencyProperty SamplesProperty = DependencyProperty.Register(
        nameof(Samples), typeof(IReadOnlyList<double>), typeof(SparkGraph), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(SparkGraph), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender, OnStrokeChanged));

    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(
        nameof(StrokeThickness), typeof(double), typeof(SparkGraph), new FrameworkPropertyMetadata(1.5, FrameworkPropertyMetadataOptions.AffectsRender, OnStrokeChanged));

    public static readonly DependencyProperty GridBrushProperty = DependencyProperty.Register(
        nameof(GridBrush), typeof(Brush), typeof(SparkGraph), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnStrokeChanged));

    private Pen? _pen;
    private Pen? _gridPen;
    private Brush? _fill;

    /// <summary>Points de la courbe (0 à 1, NaN pour un trou).</summary>
    public IReadOnlyList<double>? Samples
    {
        get => (IReadOnlyList<double>?)GetValue(SamplesProperty);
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
        var step = points.Count > 1 ? width / (points.Count - 1) : 0;

        var line = new StreamGeometry();
        var area = new StreamGeometry();
        using (var lineContext = line.Open())
        using (var areaContext = area.Open())
        {
            var start = -1;
            for (var i = 0; i <= points.Count; i++)
            {
                var gap = i == points.Count || double.IsNaN(points[i]);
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
        drawingContext.DrawGeometry(_fill, null, area);
        drawingContext.DrawGeometry(null, _pen, line);

        void DrawSegment(StreamGeometryContext lineContext, StreamGeometryContext areaContext, IReadOnlyList<double> values, int first, int last)
        {
            Point At(int index) => new(index * step, inset + ((1 - values[index]) * usable));

            // Un point isolé est dessiné comme un petit trait, pour rester visible.
            var single = first == last;
            var begin = single ? new Point(Math.Max(0, (first * step) - 1.5), At(first).Y) : At(first);
            var end = single ? new Point(Math.Min(width, (first * step) + 1.5), At(first).Y) : At(last);

            lineContext.BeginFigure(begin, false, false);
            areaContext.BeginFigure(new Point(begin.X, height), true, true);
            areaContext.LineTo(begin, false, false);
            for (var i = first + 1; i <= last; i++)
            {
                lineContext.LineTo(At(i), true, true);
                areaContext.LineTo(At(i), false, false);
            }

            if (single)
            {
                lineContext.LineTo(end, true, false);
                areaContext.LineTo(end, false, false);
            }

            areaContext.LineTo(new Point(end.X, height), false, false);
        }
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
            var fill = new LinearGradientBrush(Color.FromArgb(90, color.R, color.G, color.B), Color.FromArgb(0, color.R, color.G, color.B), 90);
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
