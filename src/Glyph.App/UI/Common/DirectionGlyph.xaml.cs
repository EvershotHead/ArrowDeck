using UserControl = System.Windows.Controls.UserControl;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Brushes = System.Windows.Media.Brushes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ArrowDeck.UI.Common;

public enum DirectionGlyphVisualState
{
    Default,
    Entered,
    Success,
    Error,
    Dimmed
}

/// <summary>
/// Renders a single direction as a vector arrow inside a uniform keycap block.
/// Never renders letters (W/A/S/D) or Unicode arrow characters.
/// </summary>
public partial class DirectionGlyph : UserControl
{
    public static readonly DependencyProperty GlyphDirectionProperty =
        DependencyProperty.Register(nameof(GlyphDirection), typeof(ArrowDeck.Core.Direction), typeof(DirectionGlyph),
            new PropertyMetadata(ArrowDeck.Core.Direction.Up, OnVisualPropertyChanged));

    public static readonly DependencyProperty KeycapSizeProperty =
        DependencyProperty.Register(nameof(KeycapSize), typeof(double), typeof(DirectionGlyph),
            new PropertyMetadata(24.0, OnVisualPropertyChanged));

    public static readonly DependencyProperty VisualStateProperty =
        DependencyProperty.Register(nameof(VisualState), typeof(DirectionGlyphVisualState), typeof(DirectionGlyph),
            new PropertyMetadata(DirectionGlyphVisualState.Default, OnVisualPropertyChanged));

    public static readonly DependencyProperty CustomKeycapBackgroundProperty =
        DependencyProperty.Register(nameof(CustomKeycapBackground), typeof(Brush), typeof(DirectionGlyph),
            new PropertyMetadata(null, OnVisualPropertyChanged));

    public DirectionGlyph()
    {
        InitializeComponent();
        RefreshVisuals();
    }

    public ArrowDeck.Core.Direction GlyphDirection
    {
        get => (ArrowDeck.Core.Direction)GetValue(GlyphDirectionProperty);
        set => SetValue(GlyphDirectionProperty, value);
    }

    public double KeycapSize
    {
        get => (double)GetValue(KeycapSizeProperty);
        set => SetValue(KeycapSizeProperty, value);
    }

    public DirectionGlyphVisualState VisualState
    {
        get => (DirectionGlyphVisualState)GetValue(VisualStateProperty);
        set => SetValue(VisualStateProperty, value);
    }

    public Brush? CustomKeycapBackground
    {
        get => (Brush?)GetValue(CustomKeycapBackgroundProperty);
        set => SetValue(CustomKeycapBackgroundProperty, value);
    }

    public Geometry GlyphGeometry => DirectionGlyphs.GetGeometry(GlyphDirection);

    public Thickness InnerPadding => new(Math.Max(2, KeycapSize * 0.16));

    public Brush ArrowBrush { get; private set; } = Brushes.White;

    private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DirectionGlyph g) g.RefreshVisuals();
    }

    private void RefreshVisuals()
    {
        if (KeycapBorder is null) return;

        Color arrowColor;
        Color bgColor;
        Color borderColor;
        var borderThickness = 1.0;
        var opacity = 1.0;

        switch (VisualState)
        {
            case DirectionGlyphVisualState.Entered:
                arrowColor = Color.FromRgb(0x1A, 0x1E, 0x24); // dark arrow on amber keycap
                bgColor = Color.FromRgb(0xE8, 0xB8, 0x40);
                borderColor = Color.FromRgb(0xFF, 0xD2, 0x66);
                borderThickness = 1.2;
                break;
            case DirectionGlyphVisualState.Success:
                arrowColor = Color.FromRgb(0x0E, 0x22, 0x16);
                bgColor = Color.FromRgb(0x7D, 0xD8, 0x7A);
                borderColor = Color.FromRgb(0xA8, 0xF0, 0xA0);
                borderThickness = 1.2;
                break;
            case DirectionGlyphVisualState.Error:
                arrowColor = Colors.White;
                bgColor = Color.FromRgb(0xC9, 0x3B, 0x3B);
                borderColor = Color.FromRgb(0xFF, 0x6B, 0x6B);
                borderThickness = 1.2;
                break;
            case DirectionGlyphVisualState.Dimmed:
                arrowColor = Color.FromRgb(0x9A, 0xA6, 0xB2);
                bgColor = Color.FromRgb(0x1C, 0x21, 0x28);
                borderColor = Color.FromRgb(0x31, 0x3A, 0x45);
                opacity = 0.55;
                break;
            default:
                arrowColor = Color.FromRgb(0xEE, 0xF2, 0xF6);
                bgColor = Color.FromRgb(0x22, 0x29, 0x31);
                borderColor = Color.FromRgb(0x46, 0x53, 0x61);
                break;
        }

        ArrowBrush = new SolidColorBrush(arrowColor);
        KeycapBorder.Background = CustomKeycapBackground ?? new SolidColorBrush(bgColor);
        KeycapBorder.BorderBrush = new SolidColorBrush(borderColor);
        KeycapBorder.BorderThickness = new Thickness(borderThickness);
        KeycapBorder.Opacity = opacity;
        KeycapBorder.Width = KeycapSize;
        KeycapBorder.Height = KeycapSize;
        ArrowViewbox.Margin = new Thickness(Math.Max(2, KeycapSize * 0.16));
        ArrowPath.Fill = ArrowBrush;
        ArrowPath.Data = GlyphGeometry;
        InvalidateVisual();
    }
}

