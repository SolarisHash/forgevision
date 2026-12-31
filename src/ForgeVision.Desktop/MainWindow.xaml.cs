using System.IO;
using System.Windows;
using ForgeVision.Core;
using ForgeVision.Presentation;
using ForgeVision.Storage;

namespace ForgeVision.Desktop;

public partial class MainWindow : Window
{
    private readonly Dashboard dashboard = new(TimeProvider.System);
    private readonly PeriodicTimer frames = new(TimeSpan.FromMilliseconds(33));
    private LotStore store = null!;
    private bool busy;
    private bool closeRequested;

    private readonly bool demo;

    internal MainWindow(bool demo, bool checkOnly = false)
    {
        InitializeComponent();
        DataContext = dashboard;
        this.demo = demo;
        Title = demo ? "ForgeVision • Démonstration • Historique séparé" : "ForgeVision • Supervision";
        if (demo)
            dashboard.SelectScenario(EquipmentScenario.BearingWear);
        if (!checkOnly)
        {
            SetBusy(true);
            ContentRendered += RunFrames;
        }
        Closing += (_, args) =>
        {
            if (busy)
                args.Cancel = closeRequested = true;
        };
        Closed += (_, _) =>
        {
            dashboard.CancelPending();
            imageBatch?.Dispose();
            shutdown.Cancel();
            frames.Dispose();
            store?.Dispose();
        };
    }

    private void SetBusy(bool value)
    {
        busy = value;
        IsEnabled = !value;
        if (!busy && closeRequested)
            Dispatcher.InvokeAsync(Close);
    }

    private async void RunFrames(object? sender, EventArgs e)
    {
        ContentRendered -= RunFrames;
        try
        {
            var path = DemoCheck.Database(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), demo);
            store = await Task.Run(() => new LotStore(path));
            dashboard.Checkpoint += Persist;
            if (store.Recovered > 0)
                MessageBox.Show(this, $"Lots interrompus archivés : {store.Recovered}. Consultez l’historique.", "ForgeVision");
        }
        catch (Exception error)
        {
            MessageBox.Show(this, $"Historique inaccessible. Vérifiez les droits et fermez toute autre instance.\n{error.Message}", "ForgeVision");
            closeRequested = true;
            return;
        }
        finally { SetBusy(false); }

        var clock = TimeProvider.System;
        var previous = clock.GetTimestamp();
        while (await frames.WaitForNextTickAsync())
        {
            var now = clock.GetTimestamp();
            if (!busy && !closeRequested)
                dashboard.Advance(clock.GetElapsedTime(previous, now));
            previous = now;
        }
    }

    // Commands and simulation frames stay gated until the checkpoint commits.
    private async void Persist(LotSnapshot snapshot)
    {
        SetBusy(true);
        try
        {
            while (true)
            {
                try
                {
                    await Task.Run(() => store.Save(snapshot));
                    return;
                }
                catch (Exception error)
                {
                    var retry = MessageBox.Show(this,
                        $"Échec de sauvegarde. Réessayer ? Non ferme l’application et perd les changements non enregistrés.\n{error.Message}",
                        "ForgeVision", MessageBoxButton.YesNo, MessageBoxImage.Error);
                    if (retry == MessageBoxResult.Yes)
                        continue;
                    closeRequested = true;
                    return;
                }
            }
        }
        finally { SetBusy(false); }
    }

    private MaintenanceWindow? maintenance;

    private async void OpenMaintenance(object sender, RoutedEventArgs e)
    {
        if (maintenance != null)
        {
            maintenance.WindowState = WindowState.Normal;
            maintenance.Activate();
            return;
        }
        SetBusy(true);
        try
        {
            var history = await Task.Run(store.Incidents);
            if (closeRequested) return;
            maintenance = new MaintenanceWindow(dashboard, history) { Owner = this };
            maintenance.Closed += (_, _) => maintenance = null;
            maintenance.Show();
        }
        catch (Exception error)
        {
            maintenance = null;
            MessageBox.Show(this, error.Message, "Maintenance indisponible");
        }
        finally { SetBusy(false); }
    }

    private void OpenVision(object sender, RoutedEventArgs e)
    {
        if (dashboard.State == LineState.Running)
        {
            MessageBox.Show(this, "Mettez la ligne en pause avant le contrôle hors ligne.", "ForgeVision");
            return;
        }
        new VisionWindow() { Owner = this }.ShowDialog();
    }

    private async void OpenReports(object sender, RoutedEventArgs e)
    {
        if (dashboard.State == LineState.Running)
        {
            MessageBox.Show(this, "Mettez la ligne en pause avant de consulter les lots.", "ForgeVision");
            return;
        }
        SetBusy(true);
        try
        {
            var lots = await Task.Run(store.History);
            if (!closeRequested)
            {
                Window dialog = sender == StatsButton ? new AnalyticsWindow(lots) : new HistoryWindow(lots);
                dialog.Owner = this;
                dialog.ShowDialog();
            }
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, "Historique indisponible");
        }
        finally { SetBusy(false); }
    }
}
