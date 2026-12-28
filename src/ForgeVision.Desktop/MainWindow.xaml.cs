using System.Windows;
using ForgeVision.Presentation;

namespace ForgeVision.Desktop;

public partial class MainWindow : Window
{
    private readonly Dashboard dashboard = new(TimeProvider.System);
    private readonly PeriodicTimer frames = new(TimeSpan.FromMilliseconds(33));

    public MainWindow()
    {
        InitializeComponent();
        DataContext = dashboard;
        ContentRendered += RunFrames;
        Closed += (_, _) => frames.Dispose();
    }

    private async void RunFrames(object? sender, EventArgs e)
    {
        ContentRendered -= RunFrames;
        var clock = TimeProvider.System;
        var previous = clock.GetTimestamp();
        while (await frames.WaitForNextTickAsync())
        {
            var now = clock.GetTimestamp();
            dashboard.Advance(clock.GetElapsedTime(previous, now));
            previous = now;
        }
    }
}
