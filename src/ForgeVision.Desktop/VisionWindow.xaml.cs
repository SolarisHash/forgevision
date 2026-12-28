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

    private OnnxInspector? model;
    private byte[]? current;
    private bool closed;

    public VisionWindow()
    {
        InitializeComponent();
        Closed += (_, _) =>
        {
            closed = true;
            if (Actions.IsEnabled)
                model?.Dispose();
        };
    }

    private void ResetModel(object sender, RoutedEventArgs e)
    {
        model?.Dispose();
        model = null;
        AiOverlay.Source = null;
        Reset.Visibility = AiPanel.Visibility = Visibility.Collapsed;
        Panels.Columns = 2;
        ModeLabel.Text = "OPENCV   /   HORS LIGNE";
        AiStatus.Text = "Modèle déchargé";
    }

    private async void ChooseModel(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "ForgeVision (*.onnx)|*.onnx", Title = "Choisissez un modèle local de confiance" };
        if (dialog.ShowDialog(this) != true)
            return;
        var path = dialog.FileName;
        ResetModel(sender, e);
        Actions.IsEnabled = false;
        AiStatus.Text = "Chargement…";
        try
        {
            model = await Task.Run(() => new OnnxInspector(path));
            if (closed)
                return;
            ModeLabel.Text = "OPENCV + ONNX   /   HORS LIGNE";
            Panels.Columns = 3;
            Reset.Visibility = AiPanel.Visibility = Visibility.Visible;
            AiStatus.Text = "Modèle chargé • ouvrez une photo d’écrou de 700 × 700 pixels";
            if (current is { } bytes)
                await Inspect(Origin.Text, () => bytes);
        }
        catch (Exception error)
        {
            AiStatus.Text = "ONNX indisponible • " + error.GetBaseException().Message;
        }
        finally
        {
            Actions.IsEnabled = true;
            if (closed)
                model?.Dispose();
        }
    }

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
        Original.Source = Overlay.Source = AiOverlay.Source = null;
        current = null;
        if (model != null)
            AiStatus.Text = "ONNX • analyse en cours…";
        Origin.Text = source;
        Scores.Text = "";
        Outcome.Text = "Analyse en cours…";
        try
        {
            var (original, overlay, result, elapsed, bytesRead, ai, aiPreview, aiTime) = await Task.Run(() =>
            {
                var bytes = load();
                var watch = Stopwatch.StartNew();
                var finding = inspector.Inspect(bytes);
                watch.Stop();
                var cvMs = watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                var prediction = model?.Inspect(bytes);
                watch.Stop();
                var preview = prediction is { Preview.Length: > 0 } ? Decode(prediction.Preview) : null;
                return (Decode(bytes), finding.Preview.Length == 0 ? null : Decode(finding.Preview),
                    finding, cvMs, bytes, prediction, preview, watch.Elapsed.TotalMilliseconds);
            });
            current = bytesRead;
            Original.Source = original;
            AiOverlay.Source = aiPreview;
            if (ai != null)
            {
                var message = ai.Decision switch
                {
                    Decision.Accept => "Aucun signal détecté",
                    Decision.Reject => "Anomalie détectée",
                    _ => "À vérifier • contrôlez le cadrage, le format 700 × 700 et le modèle"
                };
                AiStatus.Text = ai.Score is float score
                    ? $"ONNX • {message}   •   Score {score:F4}   •   Seuil 1,0000   •   {aiTime:F1} ms"
                    : $"ONNX • {message}";
            }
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
            Outcome.Text = "OpenCV • " + Outcome.Text;
            if (result.Decision != Decision.Review)
                Scores.Text = $"Couleur {result.Color:F0}   •   Contraste {result.Contrast:F0}   •   Asymétrie {result.Shape:F1} %   •   Couronne {result.Rim:F1}   •   {elapsed:F1} ms";
        }
        catch (Exception error)
        {
            if (model != null)
                AiStatus.Text = "ONNX • indisponible";
            Outcome.Text = "À vérifier • analyse indisponible";
            Scores.Text = error.GetBaseException().Message;
        }
        finally
        {
            Actions.IsEnabled = true;
            if (closed)
            {
                model?.Dispose();
                model = null;
            }
        }
    }
}
