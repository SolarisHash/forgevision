using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ForgeVision.Storage;

namespace ForgeVision.Desktop;

public partial class AnalyticsWindow : Window
{
    private readonly List<Lot> history;
    private LotMetrics[] trend = [];
    private static readonly Brush Mint = new SolidColorBrush(Color.FromRgb(100, 224, 188));
    private static readonly Brush Cyan = new SolidColorBrush(Color.FromRgb(120, 221, 244));

    public AnalyticsWindow(List<Lot> history)
    {
        this.history = history;
        InitializeComponent();
        Language = System.Windows.Markup.XmlLanguage.GetLanguage("fr-FR");
        Sources.Items.Add("Toutes les sources");
        foreach (var source in history.Select(l => l.Source).Distinct().Order())
            Sources.Items.Add(source);
        Sources.SelectedIndex = 0;
        Scope.SelectedIndex = 0;
    }

    private static string Percent(double? value) => value?.ToString("P1", CultureInfo.GetCultureInfo("fr-FR")) ?? "—";

    private void FilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Scope?.SelectedIndex is not >= 0 || Sources?.SelectedIndex is not >= 0)
            return;
        var source = Sources.SelectedIndex == 0 ? null : (string)Sources.SelectedItem;
        int limit = Scope.SelectedIndex switch { 0 => 10, 1 => 30, _ => int.MaxValue };
        var report = new ProductionReport(history, source, limit);
        var m = report.Metrics;
        Oee.Text = Percent(m.Oee);
        Availability.Text = Percent(m.Availability);
        Performance.Text = Percent(m.Performance);
        Quality.Text = Percent(m.Parts.Quality);
        Rate.Text = m.RatePerHour is double rate ? $"{rate:N0} /h" : "—";
        Coverage.Text = m.LotCount == 0
            ? "Aucun lot chronométré terminé ou arrêté dans la sélection."
            : $"Indicateurs sur {m.LotCount}/{report.Rows.Length} lots • Cycle idéal 3 s • Marche {m.Running.TotalSeconds:N1} s • {m.Stops} pause(s) pour {m.Paused.TotalSeconds:N1} s";
        Warning.Text = m.CycleConflict
            ? "TRS indisponible • Au moins un lot dépasse la cadence théorique. Vérifiez le cycle idéal et les interruptions."
            : "Les lots sans durée, en cours ou interrompus restent visibles dans les décomptes ci-dessous.";
        var all = report.AllParts;
        Totals.Text = report.Rows.Length == 0 ? "Aucun lot enregistré. Lancez une production pour commencer."
            : $"Sélection • {report.Rows.Length} lots     {all.Total} pièces     {all.Accepted} conformes     {all.Rejected} rejets     {all.Review} à vérifier     Qualité {Percent(all.Quality)}";
        Rows.ItemsSource = report.Rows.Select(row => new
        {
            Start = row.Lot.StartedUtc,
            Code = row.Lot.Id.ToString("N")[..8].ToUpperInvariant(),
            State = row.Lot.State switch
            {
                "Completed" => "Terminé", "Stopped" => "Arrêté", "Running" => "En cours",
                "Paused" => "En pause", "Interrupted" => "Interrompu", _ => row.Lot.State
            },
            Count = row.Parts.Total, row.Parts.Rejected, row.Parts.Review, row.Parts.Quality,
            row.Metrics.Oee, Rate = row.Metrics.RatePerHour,
            Pause = row.Metrics.LotCount == 0 ? (double?)null : row.Metrics.Paused.TotalSeconds,
            row.Lot.Source
        }).ToArray();
        ShowIssues(report.Issues);
        trend = report.Rows.Take(30).Reverse().ToArray();
        DrawTrend();
    }

    private void ShowIssues(Issue[] issues)
    {
        Reasons.Children.Clear();
        if (issues.Length == 0)
            Reasons.Children.Add(new TextBlock { Text = "Aucun rejet ni contrôle en attente." });
        foreach (var issue in issues)
        {
            var name = issue.Category switch
            {
                "Scratch" => "Rayure simulée", "Dent" => "Bosse simulée",
                "Ambiguous mark" => "Marque ambiguë", "Camera" => "Panne caméra",
                "Timeout" => "Délai dépassé", "Interrupted" => "Contrôle interrompu",
                "Manual review" => "Avis requis ou isolement", "Operator reject" => "Rejet opérateur",
                "ONNX anomaly" => "Anomalie ONNX", "Unavailable" => "Analyse indisponible", _ => "Autre"
            };
            var row = new DockPanel { Margin = new Thickness(0, 3, 0, 4) };
            var count = new TextBlock { Text = issue.Count.ToString(), FontWeight = FontWeights.SemiBold };
            DockPanel.SetDock(count, Dock.Right);
            row.Children.Add(count);
            row.Children.Add(new TextBlock { Text = name });
            Reasons.Children.Add(row);
            Reasons.Children.Add(new ProgressBar
            {
                Minimum = 0, Maximum = issues.Sum(i => i.Count), Value = issue.Count, Height = 5,
                Foreground = Brushes.SandyBrown, Background = Brushes.DarkSlateGray, BorderThickness = new Thickness(0)
            });
        }
    }

    private void ResizeChart(object sender, SizeChangedEventArgs e) => DrawTrend();

    private void DrawTrend()
    {
        Trend.Children.Clear();
        double width = Trend.ActualWidth - 54;
        double height = Trend.ActualHeight - 22;
        if (width <= 0 || height <= 0)
            return;
        TrendCaption.Text = trend.Length == 0 ? "Aucune donnée" :
            $"{trend.Length} derniers lots • du plus ancien au plus récent • survolez les points";
        for (int i = 0; i <= 2; i++)
        {
            double y = 10 + height * i / 2;
            Trend.Children.Add(new Line { X1 = 44, X2 = 44 + width, Y1 = y, Y2 = y, Stroke = Brushes.DarkSlateGray });
            var tick = new TextBlock { Text = $"{100 - 50 * i} %", FontSize = 11, Foreground = Brushes.LightSteelBlue };
            Canvas.SetTop(tick, y - 7);
            Trend.Children.Add(tick);
        }
        DrawSeries(r => r.Parts.Quality, Cyan, 9);
        DrawSeries(r => r.Metrics.Oee, Mint, 6);

        void DrawSeries(Func<LotMetrics, double?> select, Brush brush, int diameter)
        {
            Point? previous = null;
            for (int i = 0; i < trend.Length; i++)
            {
                var row = trend[i];
                if (select(row) is not double value)
                {
                    previous = null;
                    continue;
                }
                var point = new Point(44 + width * (i + .5) / trend.Length, 10 + height * (1 - value));
                if (previous is Point last)
                    Trend.Children.Add(new Line { X1 = last.X, Y1 = last.Y, X2 = point.X, Y2 = point.Y,
                        Stroke = brush, StrokeThickness = 2, IsHitTestVisible = false });
                var dot = new Ellipse
                {
                    Fill = brush, Width = diameter, Height = diameter,
                    ToolTip = $"{row.Lot.StartedUtc:dd/MM/yyyy HH:mm:ss} UTC • {row.Lot.Id.ToString("N")[..8]}\nQualité {Percent(row.Parts.Quality)} • TRS {Percent(row.Metrics.Oee)}"
                };
                Canvas.SetLeft(dot, point.X - diameter / 2.0);
                Canvas.SetTop(dot, point.Y - diameter / 2.0);
                Trend.Children.Add(dot);
                previous = point;
            }
        }
    }
}
