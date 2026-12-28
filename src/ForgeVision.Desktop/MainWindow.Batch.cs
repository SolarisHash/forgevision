using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ForgeVision.Vision;
using Microsoft.Win32;

namespace ForgeVision.Desktop;

public partial class MainWindow
{
    private ImageBatch? imageBatch;

    private async void ChooseBatch(object sender, RoutedEventArgs e)
    {
        if (!dashboard.CanSwitch)
            return;
        var model = new OpenFileDialog { Filter = "ForgeVision (*.onnx)|*.onnx", Title = "Modèle local de confiance • metal-nut-v1" };
        if (model.ShowDialog(this) != true)
            return;
        var images = new OpenFileDialog
        {
            Filter = "Images |*.png;*.jpg;*.jpeg", Multiselect = true,
            Title = "1 à 10 photos de 700 × 700 pixels • ordre alphabétique"
        };
        if (images.ShowDialog(this) != true)
            return;
        var files = images.FileNames;
        var path = model.FileName;
        SetBusy(true);
        try
        {
            var next = await Task.Run(() => new ImageBatch(path, files));
            dashboard.Configure(next);
            imageBatch?.Dispose();
            imageBatch = next;
        }
        catch (Exception error)
        {
            MessageBox.Show(this, $"Configuration inchangée.\n{error.GetBaseException().Message}", "Lot IA indisponible");
        }
        finally { SetBusy(false); }
    }

    private void ClearBatch(object sender, RoutedEventArgs e)
    {
        if (!dashboard.CanSwitch)
            return;
        dashboard.Configure(null);
        imageBatch?.Dispose();
        imageBatch = null;
    }

    private void ZoomPreview(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Image { Source: { } source })
            return;
        new Window
        {
            Owner = this, Title = dashboard.Routing, Width = 620, Height = 650,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new Image { Source = source }
        }.ShowDialog();
    }
}
