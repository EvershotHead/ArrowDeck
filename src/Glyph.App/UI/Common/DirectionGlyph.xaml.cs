using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

using UserControl = System.Windows.Controls.UserControl;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Brushes = System.Windows.Media.Brushes;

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
/// Uses original built-in geometry by default, or user's local SVG files when provided.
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

    public DirectionGlyph()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshVisuals();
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

    public Thickness InnerPadding => new(Math.Max(2, KeycapSize * 0.18));

    private void RefreshVisuals()
    {
        if (KeycapBorder is null || ArrowViewbox is null || SvgArrowViewbox is null) return;

        var customSvg = ArrowDeckArrowSource.GetSvgSourceString(GlyphDirection);
        KeycapBorder.Width = KeycapSize;
        KeycapBorder.Height = KeycapSize;
        var pad = Math.Max(2, KeycapSize * 0.18);
        ArrowViewbox.Margin = new Thickness(pad);
        SvgArrowViewbox.Margin = new Thickness(pad);

        if (!string.IsNullOrEmpty(customSvg))
        {
            // User SVG file has its own baked fill (commonly white). Keep keycap dark for contrast and
            // communicate state via border color + subtle background tint.
            ArrowViewbox.Visibility = Visibility.Collapsed;
            SvgArrowViewbox.Visibility = Visibility.Visible;
            var targetUri = new Uri(customSvg, UriKind.Absolute);
            if (SvgArrowViewbox.Source != targetUri)
            {
                SvgArrowViewbox.Source = targetUri;
            }

            var bg = Color.FromRgb(0x1E, 0x25, 0x2E);
            var border = Color.FromRgb(0x4A, 0x58, 0x68);
            var thickness = 1.0;
            double opacity = 1.0;

            switch (VisualState)
            {
                case DirectionGlyphVisualState.Entered:
                    bg = Color.FromRgb(0x3D, 0x31, 0x14);
                    border = Color.FromRgb(0xE8, 0xB8, 0x40);
                    thickness = 1.5;
                    break;
                case DirectionGlyphVisualState.Success:
                    bg = Color.FromRgb(0x1C, 0x3A, 0x26);
                    border = Color.FromRgb(0x7D, 0xD8, 0x7A);
                    thickness = 1.5;
                    break;
                case DirectionGlyphVisualState.Error:
                    bg = Color.FromRgb(0x4A, 0x1E, 0x1E);
                    border = Color.FromRgb(0xE0, 0x55, 0x55);
                    thickness = 1.5;
                    break;
                case DirectionGlyphVisualState.Dimmed:
                    opacity = 0.5;
                    break;
            }

            KeycapBorder.Background = new SolidColorBrush(bg);
            KeycapBorder.BorderBrush = new SolidColorBrush(border);
            KeycapBorder.BorderThickness = new Thickness(thickness);
            KeycapBorder.Opacity = opacity;
            return;
        }

        SvgArrowViewbox.Visibility = Visibility.Collapsed;
        ArrowViewbox.Visibility = Visibility.Visible;

        Color arrowColor;
        Color bgColor;
        Color borderColor;
        double bThickness = 1.0;
        double alpha = 1.0;

        switch (VisualState)
        {
            case DirectionGlyphVisualState.Entered:
                arrowColor = Color.FromRgb(0x1A, 0x1E, 0x24);
                bgColor = Color.FromRgb(0xE8, 0xB8, 0x40);
                borderColor = Color.FromRgb(0xFF, 0xD2, 0x66);
                bThickness = 1.2;
                break;
            case DirectionGlyphVisualState.Success:
                arrowColor = Color.FromRgb(0x0E, 0x22, 0x16);
                bgColor = Color.FromRgb(0x7D, 0xD8, 0x7A);
                borderColor = Color.FromRgb(0xA8, 0xF0, 0xA0);
                bThickness = 1.2;
                break;
            case DirectionGlyphVisualState.Error:
                arrowColor = Colors.White;
                bgColor = Color.FromRgb(0xC9, 0x3B, 0x3B);
                borderColor = Color.FromRgb(0xFF, 0x6B, 0x6B);
                bThickness = 1.2;
                break;
            case DirectionGlyphVisualState.Dimmed:
                arrowColor = Color.FromRgb(0x9A, 0xA6, 0xB2);
                bgColor = Color.FromRgb(0x1C, 0x21, 0x28);
                borderColor = Color.FromRgb(0x31, 0x3A, 0x45);
                alpha = 0.55;
                break;
            default:
                arrowColor = Color.FromRgb(0xEE, 0xF2, 0xF6);
                bgColor = Color.FromRgb(0x22, 0x29, 0x31);
                borderColor = Color.FromRgb(0x46, 0x53, 0x61);
                break;
        }

        ArrowPath.Fill = new SolidColorBrush(arrowColor);
        ArrowPath.Data = DirectionGlyphs.GetGeometry(GlyphDirection);
        KeycapBorder.Background = new SolidColorBrush(bgColor);
        KeycapBorder.BorderBrush = new SolidColorBrush(borderColor);
        KeycapBorder.BorderThickness = new Thickness(bThickness);
        KeycapBorder.Opacity = alpha;
    }

    private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DirectionGlyph g) g.RefreshVisuals();
    }
}
