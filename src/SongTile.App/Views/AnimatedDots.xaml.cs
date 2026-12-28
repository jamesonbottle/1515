using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace SongTile.Views;

/// <summary>Three dots that appear one by one, after the text of something in progress.</summary>
public sealed partial class AnimatedDots : UserControl
{
    public static readonly DependencyProperty IsRunningProperty = DependencyProperty.Register(
        nameof(IsRunning), typeof(bool), typeof(AnimatedDots), new PropertyMetadata(false, OnIsRunningChanged));

    public AnimatedDots() => InitializeComponent();

    public bool IsRunning
    {
        get => (bool)GetValue(IsRunningProperty);
        set => SetValue(IsRunningProperty, value);
    }

    private static void OnIsRunningChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var dots = (AnimatedDots)sender;
        if ((bool)args.NewValue) dots.Dots.Begin();
        else dots.Dots.Stop();
    }
}
