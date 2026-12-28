using System.Windows;
using System.Windows.Controls;
using ForgeVision.Storage;
using Microsoft.Win32;

namespace ForgeVision.Desktop;

public partial class HistoryWindow : Window
{
    private sealed record Choice(Lot Lot)
    {
        public string Label => $"{Lot.StartedUtc:yyyy-MM-dd HH:mm:ss} UTC    •    {Lot.Id:N}    •    {Translate(Lot.State)}    •    {Lot.Readings.Count}/{Lot.Quantity}";
    }

    private bool writing;

    public HistoryWindow(List<Lot> lots)
    {
        InitializeComponent();
        Selector.ItemsSource = lots.Select(l => new Choice(l)).ToList();
        Export.IsEnabled = lots.Count > 0;
        Summary.Text = "Aucun lot enregistré.";
        Selector.SelectedIndex = lots.Count == 0 ? -1 : 0;
        Closing += (_, args) => args.Cancel = writing;
    }

    private static string Translate(string value) => value switch
    {
        "Running" => "En production", "Paused" => "En pause", "Stopped" => "Arrêté",
        "Interrupted" => "Interrompu", "Completed" => "Terminé",
        "Accept" => "Conforme", "Reject" => "Rejet", "Review" => "À vérifier",
        "Scripted pass" => "Contrôle simulé conforme", "Scripted scratch" => "Rayure",
        "Scripted dent" => "Bosse", "Scripted ambiguous mark" => "Marque ambiguë",
        "Simulated camera unavailable" => "Caméra indisponible",
        _ => value
    };

    private void SelectLot(object sender, SelectionChangedEventArgs e)
    {
        if (Selector.SelectedItem is not Choice choice)
            return;
        var lot = choice.Lot;
        Rows.ItemsSource = lot.Readings.Select(r => new
        {
            r.Number, r.DetectedUtc, Decision = Translate(r.Decision),
            Reason = Translate(r.Reason), r.DurationMs
        }).ToList();
        int Count(string decision) => lot.Readings.Count(r => r.Decision == decision);
        Summary.Text = $"{lot.Source}    •    {Count("Accept")} conformes    •    {Count("Reject")} rejets    •    {Count("Review")} à vérifier";
    }

    private async void ExportLot(object sender, RoutedEventArgs e)
    {
        if (Selector.SelectedItem is not Choice choice)
            return;
        var dialog = new SaveFileDialog
        {
            FileName = $"ForgeVision-{choice.Lot.Id:N}.csv", Filter = "CSV (*.csv)|*.csv", DefaultExt = ".csv"
        };
        if (dialog.ShowDialog(this) != true)
            return;
        writing = true;
        Selector.IsEnabled = Export.IsEnabled = false;
        try
        {
            await LotCsv.ExportAsync(choice.Lot, dialog.FileName);
            Summary.Text = $"Export terminé • {dialog.FileName}";
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, "Échec de l’export");
        }
        finally
        {
            writing = false;
            Selector.IsEnabled = Export.IsEnabled = true;
        }
    }
}
