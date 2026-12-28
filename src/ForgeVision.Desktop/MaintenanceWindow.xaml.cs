using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using ForgeVision.Core;
using ForgeVision.Presentation;

namespace ForgeVision.Desktop;

public partial class MaintenanceWindow : Window
{
    private static readonly string[] Profiles =
        ["Normal", "Usure du roulement", "Perte de refroidissement", "Surcharge", "Perte de capteur"];
    private readonly Dashboard dashboard;
    private readonly List<EquipmentSample> history;
    private EquipmentSample? last;

    public MaintenanceWindow(Dashboard dashboard, List<EquipmentSample> history)
    {
        InitializeComponent();
        this.dashboard = dashboard;
        this.history = history;
        DataContext = dashboard;
        Profile.ItemsSource = Profiles;
        Profile.SelectedIndex = (int)dashboard.NextScenario;
        Profile.SelectionChanged += (_, _) =>
        {
            if (dashboard.CanSwitch && Profile.SelectedIndex >= 0)
                dashboard.SelectScenario((EquipmentScenario)Profile.SelectedIndex);
        };
        dashboard.PropertyChanged += Changed;
        Closed += (_, _) => dashboard.PropertyChanged -= Changed;
        RenderSamples();
        RenderHistory();
    }

    private void Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) && last != dashboard.Samples.LastOrDefault())
        {
            RenderSamples();
            if (last is { Incident: true })
            {
                history.Insert(0, last);
                RenderHistory();
            }
        }
    }

    private static string Channel(Signal signal) => signal switch
    {
        Signal.Missing => "Mesure absente",
        Signal.Vibration => "Vibrations",
        Signal.Temperature => "Température",
        Signal.Power => "Puissance",
        _ => "—"
    };

    private static string Note(EquipmentSample row) => row.Incident ? $"Alerte • {Channel(row.Alarm)}"
        : row.Suspect == Signal.None ? "—" : $"Écart • {Channel(row.Suspect)}";

    private void RenderSamples()
    {
        last = dashboard.Samples.LastOrDefault();
        Trend.ItemsSource = dashboard.Samples.Reverse().Select(s => new
        {
            s.Number, s.TemperatureC, s.VibrationMmS, s.PowerKw, s.Score, s.Health, Note = Note(s)
        }).ToArray();
        LotTitle.Text = last == null ? "Mesures par pièce" :
            $"Lot {last.LotId.ToString("N")[..8]}   •   {Profiles[(int)last.Scenario]}   •   Mesures par pièce";
        Values.Text = last == null ? "En attente de la première pièce" :
            last.Health == null ? "Mesures et indice indisponibles" :
            $"{last.TemperatureC:F1} °C      {last.VibrationMmS:F2} mm/s      {last.PowerKw:F2} kW      Indice {last.Health}/100";
        bool pending = last is { Alarm: Signal.None, Suspect: not Signal.None };
        StatusLine.Text = pending ? $"Écart à confirmer • {Channel(last!.Suspect)}" :
            Dashboard.Advice(last?.Alarm ?? Signal.None);
        StatusLine.Foreground = dashboard.HasAlarm ? Brushes.Salmon : pending ? Brushes.Gold : Brushes.Turquoise;
    }

    private void RenderHistory()
    {
        IncidentTitle.Text = $"Historique des alertes confirmées ({history.Count})";
        History.ItemsSource = history.Select(s => new
        {
            s.ObservedUtc, Lot = s.LotId.ToString("N")[..8], s.Number,
            Scenario = Profiles[(int)s.Scenario], Alert = Channel(s.Alarm)
        }).ToArray();
    }
}
