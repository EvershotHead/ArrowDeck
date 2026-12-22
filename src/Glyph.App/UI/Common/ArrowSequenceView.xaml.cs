using UserControl = System.Windows.Controls.UserControl;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;

namespace ArrowDeck.UI.Common;

public sealed class ArrowGlyphItem
{
    public ArrowDeck.Core.Direction Direction { get; init; }
    public DirectionGlyphVisualState State { get; init; } = DirectionGlyphVisualState.Default;
    public Thickness Margin { get; init; }
}

/// <summary>
/// Displays a sequence of Direction values as uniform arrow keycaps (never W/A/S/D text).
/// </summary>
public partial class ArrowSequenceView : UserControl
{
    public static readonly DependencyProperty KeycapSizeProperty =
        DependencyProperty.Register(nameof(KeycapSize), typeof(double), typeof(ArrowSequenceView),
            new PropertyMetadata(24.0, OnSizingChanged));

    public static readonly DependencyProperty ItemSpacingProperty =
        DependencyProperty.Register(nameof(ItemSpacing), typeof(double), typeof(ArrowSequenceView),
            new PropertyMetadata(4.0, OnSizingChanged));

    public static readonly DependencyProperty SequenceProperty =
        DependencyProperty.Register(nameof(Sequence), typeof(IEnumerable<ArrowDeck.Core.Direction>), typeof(ArrowSequenceView),
            new PropertyMetadata(null, OnSequenceChanged));

    private ObservableCollection<ArrowGlyphItem> _items = new();

    public ArrowSequenceView()
    {
        InitializeComponent();
        GlyphItems.ItemsSource = _items;
        UpdateItems();
    }

    public double KeycapSize
    {
        get => (double)GetValue(KeycapSizeProperty);
        set => SetValue(KeycapSizeProperty, value);
    }

    public double ItemSpacing
    {
        get => (double)GetValue(ItemSpacingProperty);
        set => SetValue(ItemSpacingProperty, value);
    }

    public IEnumerable<ArrowDeck.Core.Direction>? Sequence
    {
        get => (IEnumerable<ArrowDeck.Core.Direction>?)GetValue(SequenceProperty);
        set => SetValue(SequenceProperty, value);
    }

    private static void OnSizingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ArrowSequenceView v) v.UpdateItems();
    }

    private static void OnSequenceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ArrowSequenceView v) v.UpdateItems();
    }

    private void UpdateItems()
    {
        if (GlyphItems is null) return;
        _items.Clear();
        var seq = Sequence?.ToList();
        if (seq is null || seq.Count == 0) return;
        for (int i = 0; i < seq.Count; i++)
        {
            _items.Add(new ArrowGlyphItem
            {
                Direction = seq[i],
                State = DirectionGlyphVisualState.Default,
                Margin = new Thickness(0, 0, i < seq.Count - 1 ? ItemSpacing : 0, 0)
            });
        }
    }
}

