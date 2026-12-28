using System.Windows;
using ForgeVision.Core;
using ForgeVision.OpcUa;

namespace ForgeVision.Desktop;

public partial class MainWindow
{
    private readonly CancellationTokenSource shutdown = new();
    private CancellationTokenSource? session;

    private void SwitchMode(object sender, RoutedEventArgs e)
    {
        dashboard.SelectRemote(RemoteMode.IsChecked == true);
        RemoteMode.IsChecked = dashboard.Remote;
        if (!dashboard.Remote)
            session?.Cancel();
        ConnectButton.IsEnabled = dashboard.Remote && session is null;
    }

    private async void Connect(object sender, RoutedEventArgs e)
    {
        if (session is not null || !dashboard.Remote)
            return;
        ConnectButton.IsEnabled = false;
        ConnectButton.Content = "Connexion…";
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
        session = lifetime;
        var token = lifetime.Token;
        try
        {
            await using IPlc plc = new LocalPlc();
            while (!token.IsCancellationRequested)
            {
                var request = dashboard.Request;
                var sample = await Task.Run(() => plc.ExchangeAsync(request, token), token);
                token.ThrowIfCancellationRequested();
                if (!busy && !closeRequested)
                    dashboard.Receive(sample);
                ConnectButton.Content = "Connecté";
                await Task.Delay(150, token);
            }
        }
        catch (Exception) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            // A checkpoint can be in flight when the heartbeat fails.
            while (busy && !token.IsCancellationRequested)
                await Task.Delay(25);
            if (!token.IsCancellationRequested && !closeRequested)
            {
                dashboard.LostConnection();
                ConnectButton.ToolTip = error.Message;
            }
        }
        finally
        {
            session = null;
            ConnectButton.Content = "Connecter";
            ConnectButton.IsEnabled = dashboard.Remote;
        }
    }
}
