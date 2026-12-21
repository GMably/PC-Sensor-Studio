using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Calque posé sur l'aperçu d'un panneau : choisir un élément d'un clic, le faire glisser (avec aimantation et lignes
/// d'alignement), étirer une courbe ou une barre par ses poignées. Flèches : un pixel ; Maj + flèches : dix pixels.
/// </summary>
/// <remarks>Les coordonnées sont celles du panneau à 100 % ; l'aperçu agrandi ne change donc rien aux calculs.</remarks>
public sealed class PanelDesigner : FrameworkElement
{
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(PanelEditorViewModel), typeof(PanelDesigner), new FrameworkPropertyMetadata(null, OnEditorChanged));

    private const double SnapDistance = 5;
    private const double HandleSize = 7;

    private Drag _drag;
    private Point _grab;
    private Rect _startBounds;
    private bool _moved;
    private int _hovered = -1;
    private double? _guideX;
    private double? _guideY;

    public PanelDesigner()
    {
        Focusable = true;
        FocusVisualStyle = null;
        Loaded += (_, _) => Subscribe(Editor);
        Unloaded += (_, _) => Unsubscribe(Editor);
    }

    private enum Drag
    {
        None,
        Move,
        Width,
        Height,
        Both,
    }

    public PanelEditorViewModel? Editor
    {
        get => (PanelEditorViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <summary>Agrandissement de l'aperçu à l'écran, pour garder des traits et des poignées de taille constante.</summary>
    private double Zoom
    {
        get
        {
            if (PresentationSource.FromVisual(this)?.RootVisual is not { } root)
            {
                return 1;
            }

            var unit = TransformToAncestor(root).TransformBounds(new Rect(0, 0, 100, 100)).Width / 100;
            return unit > 0.01 ? unit : 1;
        }
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        // Surface transparente mais cliquable partout.
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (Editor is not { } editor)
        {
            return;
        }

        var zoom = Zoom;
        var brush = TryFindResource("WidgetEditBrush") as Brush ?? Brushes.DeepSkyBlue;
        var outline = new Pen(brush, 1 / zoom) { DashStyle = new DashStyle([3, 3], 0) };
        drawingContext.PushOpacity(0.55);
        drawingContext.DrawRectangle(null, outline, new Rect(RenderSize));
        if (_hovered >= 0 && _hovered < editor.Widget.Elements.Count && _hovered != editor.SelectedIndex)
        {
            drawingContext.DrawRectangle(null, new Pen(brush, 1 / zoom), Inflate(editor.Widget.Elements[_hovered].Bounds, 2 / zoom));
        }

        drawingContext.Pop();

        var guide = new Pen(brush, 1 / zoom);
        if (_guideX is { } x)
        {
            drawingContext.DrawLine(guide, new Point(x, 0), new Point(x, ActualHeight));
        }

        if (_guideY is { } y)
        {
            drawingContext.DrawLine(guide, new Point(0, y), new Point(ActualWidth, y));
        }

        if (SelectedElement is { } selected)
        {
            drawingContext.DrawRectangle(null, new Pen(brush, 1.5 / zoom), Inflate(selected.Bounds, 2 / zoom));
            if (!selected.IsText)
            {
                foreach (var (_, handle) in Handles(selected.Bounds, zoom))
                {
                    drawingContext.DrawRectangle(brush, new Pen(Brushes.White, 1 / zoom), handle);
                }
            }
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        e.Handled = true;
        if (Press(e.GetPosition(this)))
        {
            CaptureMouse();
        }
    }

    /// <summary>Choisit l'élément ou la poignée sous le curseur. Vrai si un déplacement peut commencer.</summary>
    internal bool Press(Point point)
    {
        if (Editor is not { } editor)
        {
            return false;
        }

        _drag = HandleAt(point);
        if (_drag == Drag.None)
        {
            var hit = ElementAt(point);
            editor.SelectedIndex = hit;
            if (hit < 0)
            {
                return false;
            }

            _drag = Drag.Move;
        }

        _grab = point;
        _startBounds = SelectedElement?.Bounds ?? default;
        _moved = false;
        return true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var point = e.GetPosition(this);
        if (_drag == Drag.None || !IsMouseCaptured)
        {
            var handle = HandleAt(point);
            var hovered = handle == Drag.None ? ElementAt(point) : -1;
            Cursor = handle switch
            {
                Drag.Width => Cursors.SizeWE,
                Drag.Height => Cursors.SizeNS,
                Drag.Both => Cursors.SizeNWSE,
                _ => hovered >= 0 ? Cursors.SizeAll : null,
            };
            if (hovered != _hovered)
            {
                _hovered = hovered;
                InvalidateVisual();
            }

            return;
        }

        DragTo(point, snaps: (Keyboard.Modifiers & ModifierKeys.Shift) == 0);
    }

    /// <summary>Déplace ou étire l'élément choisi jusqu'au point donné.</summary>
    internal void DragTo(Point point, bool snaps)
    {
        if (Editor is not { SelectedIndex: >= 0 } editor)
        {
            return;
        }

        var delta = point - _grab;
        if (!_moved && Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y)) * Zoom < 3)
        {
            // Un simple clic ne déplace rien, même si la main tremble un peu.
            return;
        }

        _moved = true;
        var others = editor.Widget.Elements.Where((_, i) => i != editor.SelectedIndex).Select(o => o.Bounds).ToList();
        var threshold = snaps ? SnapDistance / Math.Max(1, Zoom / 1.5) : -1;
        var edgesX = others.SelectMany(b => new[] { b.Left, b.Right }).Concat([0, PanelLayout.Margin, ActualWidth - PanelLayout.Margin, ActualWidth]);
        var edgesY = others.SelectMany(b => new[] { b.Top, b.Bottom }).Concat([0, ActualHeight]);
        if (_drag == Drag.Move)
        {
            var (left, lineX) = Snapping.Snap(
                _startBounds.Left + delta.X, _startBounds.Width, edgesX, others.Select(b => b.Left + (b.Width / 2)).Append(ActualWidth / 2), threshold);
            var (top, lineY) = Snapping.Snap(
                _startBounds.Top + delta.Y, _startBounds.Height, edgesY, others.Select(b => b.Top + (b.Height / 2)).Append(ActualHeight / 2), threshold);
            (_guideX, _guideY) = (lineX, lineY);

            // Un élément ne peut pas sortir entièrement du panneau : il deviendrait impossible à reprendre.
            left = Math.Clamp(left, 6 - _startBounds.Width, ActualWidth - 6);
            top = Math.Clamp(top, 6 - _startBounds.Height, ActualHeight - 6);
            editor.MoveTo(editor.SelectedIndex, left, top);
        }
        else
        {
            var right = _startBounds.Right;
            var bottom = _startBounds.Bottom;
            (_guideX, _guideY) = (null, null);
            if (_drag is Drag.Width or Drag.Both)
            {
                (right, _guideX) = Snapping.SnapEdge(right + delta.X, edgesX, threshold);
            }

            if (_drag is Drag.Height or Drag.Both)
            {
                (bottom, _guideY) = Snapping.SnapEdge(bottom + delta.Y, edgesY, threshold);
            }

            editor.Resize(editor.SelectedIndex, right - _startBounds.Left, bottom - _startBounds.Top);
        }

        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

    protected override void OnLostMouseCapture(MouseEventArgs e) => EndDrag();

    internal void EndDrag()
    {
        _drag = Drag.None;
        (_guideX, _guideY) = (null, null);
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        _hovered = -1;
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Editor is not { SelectedIndex: >= 0 } editor || SelectedElement is not { } selected)
        {
            return;
        }

        var step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 10 : 1;
        var (dx, dy) = e.Key switch
        {
            Key.Left => (-step, 0),
            Key.Right => (step, 0),
            Key.Up => (0, -step),
            Key.Down => (0, step),
            _ => (0, 0),
        };
        if (dx != 0 || dy != 0)
        {
            editor.ChangeElement(editor.SelectedIndex, p => p with { X = p.X + dx, Y = p.Y + dy });
            e.Handled = true;
        }
        else if (e.Key == Key.Delete)
        {
            editor.RemoveSelected();
            e.Handled = true;
        }
    }

    private PanelElementViewModel? SelectedElement =>
        Editor is { SelectedIndex: >= 0 } editor && editor.SelectedIndex < editor.Widget.Elements.Count
            ? editor.Widget.Elements[editor.SelectedIndex]
            : null;

    private static void OnEditorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var designer = (PanelDesigner)d;
        designer.Unsubscribe(e.OldValue as PanelEditorViewModel);
        designer.Subscribe(e.NewValue as PanelEditorViewModel);
        designer._hovered = -1;
        designer.InvalidateVisual();
    }

    private void Subscribe(PanelEditorViewModel? editor)
    {
        if (editor is not null)
        {
            // Retrait d'abord : l'abonnement est demandé au chargement et au changement de panneau.
            editor.Redraw -= OnRedraw;
            editor.Redraw += OnRedraw;
        }
    }

    private void Unsubscribe(PanelEditorViewModel? editor)
    {
        if (editor is not null)
        {
            editor.Redraw -= OnRedraw;
        }
    }

    private void OnRedraw(object? sender, EventArgs e) => InvalidateVisual();

    private static Rect Inflate(Rect bounds, double margin)
    {
        bounds.Inflate(margin, margin);
        return bounds;
    }

    private static IEnumerable<(Drag Drag, Rect Area)> Handles(Rect bounds, double zoom)
    {
        var size = HandleSize / zoom;
        Rect At(double x, double y) => new(x - (size / 2), y - (size / 2), size, size);
        yield return (Drag.Both, At(bounds.Right, bounds.Bottom));
        yield return (Drag.Width, At(bounds.Right, bounds.Top + (bounds.Height / 2)));
        yield return (Drag.Height, At(bounds.Left + (bounds.Width / 2), bounds.Bottom));
    }

    /// <summary>Poignée sous le curseur (zone un peu plus large que son dessin).</summary>
    private Drag HandleAt(Point point)
    {
        if (SelectedElement is not { IsText: false } selected)
        {
            return Drag.None;
        }

        var zoom = Zoom;
        return Handles(selected.Bounds, zoom).FirstOrDefault(h => Inflate(h.Area, 3 / zoom).Contains(point)).Drag;
    }

    /// <summary>Élément sous le curseur. Le plus petit l'emporte : un texte posé sur une courbe reste facile à saisir.</summary>
    private int ElementAt(Point point)
    {
        if (Editor is not { } editor)
        {
            return -1;
        }

        var margin = 3 / Zoom;
        return editor.Widget.Elements
            .Select((element, index) => (Bounds: Inflate(element.Bounds, margin), Index: index))
            .Where(e => e.Bounds.Contains(point))
            .OrderBy(e => e.Bounds.Width * e.Bounds.Height)
            .Select(e => e.Index)
            .DefaultIfEmpty(-1)
            .First();
    }
}
