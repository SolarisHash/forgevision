using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using ForgeVision.Core;
using ForgeVision.Vision;
using Microsoft.Win32;

namespace ForgeVision.Desktop;

public partial class VisionWindow : Window
{
    private readonly IImageInspector inspector = new NutInspector();

    public VisionWindow() => InitializeComponent();

    private async void CleanExample(object sender, RoutedEventArgs e) =>
        await Inspect("Exemple synthétique • sans marque", () => Examples.Nut(false));

    private async void MarkedExample(object sender, RoutedEventArgs e) =>
        await Inspect("Exemple synthétique • avec marque", () => Examples.Nut(true));

    private async void ChooseImage(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Images |*.png;*.jpg;*.jpeg" };
        if (dialog.ShowDialog(this) != true)
            return;
        var path = dialog.FileName;
        await Inspect("Fichier local • " + Path.GetFileName(path), () =>
        {
            if (new FileInfo(path).Length > 16_000_000)
                throw new InvalidDataException("Taille maximale de 16 Mo dépassée.");
            return File.ReadAllBytes(path);
        });
    }

    private static BitmapImage Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.DecodePixelWidth = 700;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private async Task Inspect(string source, Func<byte[]> load)
    {
        Actions.IsEnabled = false;
        Original.Source = Overlay.Source = null;
        Origin.Text = source;
        Scores.Text = "";
        Outcome.Text = "Analyse en cours…";
        try
        {
            var (original, overlay, result, elapsed) = await Task.Run(() =>
            {
                var bytes = load();
                var watch = Stopwatch.StartNew();
                var finding = inspector.Inspect(bytes);
                watch.Stop();
                return (Decode(bytes), finding.Preview.Length == 0 ? null : Decode(finding.Preview),
                    finding, watch.Elapsed.TotalMilliseconds);
            });
            Original.Source = original;
            Overlay.Source = overlay;
            Outcome.Text = result.Reason switch
            {
                "Within limits" => "Aucun signal détecté",
                "Color anomaly" => "Couleur inhabituelle",
                "Local contrast" => "Contraste local inhabituel",
                "Asymmetry" => "Asymétrie de la silhouette",
                "Bore appearance" => "Luminosité inhabituelle autour du trou",
                "Missing bore" => "À vérifier • trou central non identifié",
                _ => "À vérifier • contrôlez le format, le cadrage et l’éclairage"
            };
            if (result.Decision != Decision.Review)
                Scores.Text = $"Couleur {result.Color:F0}   •   Contraste {result.Contrast:F0}   •   Asymétrie {result.Shape:F1} %   •   Couronne {result.Rim:F1}   •   {elapsed:F1} ms";
        }
        catch (Exception error)
        {
            Outcome.Text = "À vérifier • analyse indisponible";
            Scores.Text = error.GetBaseException().Message;
        }
        finally { Actions.IsEnabled = true; }
    }
}
