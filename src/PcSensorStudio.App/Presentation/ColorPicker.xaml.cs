using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Presentation;

/// <summary>
/// Sélecteur de couleur libre. La couleur choisie est exposée sous la forme « #RRVVBB » (<see cref="SelectedColor"/>).
/// </summary>
/// <remarks>
/// La teinte est gardée à part : sur un gris (saturation nulle) ou un noir, elle ne peut pas être retrouvée à partir
/// du code, et le carré de couleur ne doit pas sauter vers le rouge pendant qu'on le parcourt.
/// </remarks>
public partial class ColorPicker : UserControl
{
    public static readonly DependencyProperty SelectedColorProperty = DependencyProperty.Register(
        nameof(SelectedColor),
        typeof(string),
        typeof(ColorPicker),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedColorChanged));

    private Hsv _hsv = ColorMath.ToHsv("#4FD1E8");
    private bool _updating;

    public ColorPicker()
    {
        InitializeComponent();
        Field.GotKeyboardFocus += (_, _) => FieldFocus.Visibility = Visibility.Visible;
        Field.LostKeyboardFocus += (_, _) => FieldFocus.Visibility = Visibility.Hidden;
        HueBar.GotKeyboardFocus += (_, _) => HueFocus.Visibility = Visibility.Visible;
        HueBar.LostKeyboardFocus += (_, _) => HueFocus.Visibility = Visibility.Hidden;
        UpdateVisuals(updateText: true);
    }

    /// <summary>Couleur choisie, « #RRVVBB ». Une valeur invalide ou vide laisse le sélecteur sur sa couleur actuelle.</summary>
    public string? SelectedColor
    {
        get => (string?)GetValue(SelectedColorProperty);
        set => SetValue(SelectedColorProperty, value);
    }

    private static void OnSelectedColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var picker = (ColorPicker)d;
        if (picker._updating || !ColorMath.TryParseHex(e.NewValue as string, out var color))
        {
            return;
        }

        // Même couleur que celle déjà affichée (à l'arrondi près) : on garde la teinte et la position exactes.
        if (string.Equals(ColorMath.ToHex(picker._hsv), color, StringComparison.Ordinal))
        {
            return;
        }

        var hsv = ColorMath.ToHsv(color);
        picker._hsv = hsv.Saturation == 0 || hsv.Value == 0 ? hsv with { Hue = picker._hsv.Hue } : hsv;
        picker.UpdateVisuals(updateText: true);
    }

    private void Select(Hsv hsv, bool updateText = true)
    {
        _hsv = hsv with
        {
            Hue = Math.Clamp(hsv.Hue, 0, 359.999),
            Saturation = Math.Clamp(hsv.Saturation, 0, 1),
            Value = Math.Clamp(hsv.Value, 0, 1),
        };
        UpdateVisuals(updateText);

        _updating = true;
        try
        {
            SelectedColor = ColorMath.ToHex(_hsv);
        }
        finally
        {
            _updating = false;
        }
    }

    private void UpdateVisuals(bool updateText)
    {
        var color = ColorMath.ToHex(_hsv);
        var (r, g, b) = ColorMath.ToRgb(color);
        Preview.Background = Frozen(Color.FromRgb(r, g, b));

        var (hr, hg, hb) = ColorMath.ToRgb(ColorMath.ToHex(new Hsv(_hsv.Hue, 1, 1)));
        var pure = Frozen(Color.FromRgb(hr, hg, hb));
        HueLayer.Background = pure;
        HueThumbFill.Fill = pure;

        Canvas.SetLeft(FieldThumb, (_hsv.Saturation * Field.ActualWidth) - (FieldThumb.Width / 2));
        Canvas.SetTop(FieldThumb, ((1 - _hsv.Value) * Field.ActualHeight) - (FieldThumb.Height / 2));
        Canvas.SetLeft(HueThumb, (_hsv.Hue / 360 * HueBar.ActualWidth) - (HueThumb.Width / 2));

        if (updateText && !HexBox.IsKeyboardFocusWithin)
        {
            _updating = true;
            HexBox.Text = color;
            _updating = false;
            HexError.Visibility = Visibility.Collapsed;
        }
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private void OnLayoutChanged(object sender, SizeChangedEventArgs e) => UpdateVisuals(updateText: false);

    private void OnFieldMouseDown(object sender, MouseButtonEventArgs e)
    {
        Field.Focus();
        Field.CaptureMouse();
        SelectFromField(e.GetPosition(Field));
        e.Handled = true;
    }

    private void OnFieldMouseMove(object sender, MouseEventArgs e)
    {
        if (Field.IsMouseCaptured)
        {
            SelectFromField(e.GetPosition(Field));
        }
    }

    private void OnHueMouseDown(object sender, MouseButtonEventArgs e)
    {
        HueBar.Focus();
        HueBar.CaptureMouse();
        SelectFromHue(e.GetPosition(HueBar));
        e.Handled = true;
    }

    private void OnHueMouseMove(object sender, MouseEventArgs e)
    {
        if (HueBar.IsMouseCaptured)
        {
            SelectFromHue(e.GetPosition(HueBar));
        }
    }

    private void OnPointerUp(object sender, MouseButtonEventArgs e) => ((UIElement)sender).ReleaseMouseCapture();

    private void SelectFromField(Point point)
    {
        if (Field.ActualWidth > 0 && Field.ActualHeight > 0)
        {
            Select(_hsv with
            {
                Saturation = Math.Clamp(point.X / Field.ActualWidth, 0, 1),
                Value = 1 - Math.Clamp(point.Y / Field.ActualHeight, 0, 1),
            });
        }
    }

    private void SelectFromHue(Point point)
    {
        if (HueBar.ActualWidth > 0)
        {
            Select(_hsv with { Hue = Math.Clamp(point.X / HueBar.ActualWidth, 0, 1) * 359.999 });
        }
    }

    private void OnFieldKeyDown(object sender, KeyEventArgs e)
    {
        var step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 0.1 : 0.02;
        var hsv = e.Key switch
        {
            Key.Left => _hsv with { Saturation = _hsv.Saturation - step },
            Key.Right => _hsv with { Saturation = _hsv.Saturation + step },
            Key.Up => _hsv with { Value = _hsv.Value + step },
            Key.Down => _hsv with { Value = _hsv.Value - step },
            _ => (Hsv?)null,
        };

        if (hsv is { } value)
        {
            Select(value);
            e.Handled = true;
        }
    }

    private void OnHueKeyDown(object sender, KeyEventArgs e)
    {
        var step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 20 : 3;
        var delta = e.Key switch
        {
            Key.Left or Key.Down => -step,
            Key.Right or Key.Up => step,
            _ => 0,
        };

        if (delta != 0)
        {
            Select(_hsv with { Hue = _hsv.Hue + delta });
            e.Handled = true;
        }
    }

    private void OnHexTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updating || !HexBox.IsKeyboardFocusWithin)
        {
            return;
        }

        // Appliqué dès que le code est complet (6 chiffres) ; la forme courte « #4DE » l'est en quittant le champ.
        var text = HexBox.Text.Trim().TrimStart('#');
        if (text.Length == 6 && ColorMath.TryParseHex(text, out var color))
        {
            ApplyTyped(color);
        }
    }

    private void OnHexKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitHex();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            UpdateVisuals(updateText: false);
            HexBox.Text = ColorMath.ToHex(_hsv);
            HexError.Visibility = Visibility.Collapsed;
            e.Handled = true;
        }
    }

    private void OnHexLostFocus(object sender, KeyboardFocusChangedEventArgs e) => CommitHex();

    private void CommitHex()
    {
        if (ColorMath.TryParseHex(HexBox.Text, out var color))
        {
            ApplyTyped(color);
            _updating = true;
            HexBox.Text = color;
            HexBox.CaretIndex = color.Length;
            _updating = false;
            HexError.Visibility = Visibility.Collapsed;
        }
        else
        {
            HexError.Visibility = Visibility.Visible;
        }
    }

    private void ApplyTyped(string color)
    {
        HexError.Visibility = Visibility.Collapsed;
        var hsv = ColorMath.ToHsv(color);
        Select(hsv.Saturation == 0 || hsv.Value == 0 ? hsv with { Hue = _hsv.Hue } : hsv, updateText: false);
    }
}
