using ForgeVision.Core;

namespace ForgeVision.Presentation;

public sealed partial class Dashboard
{
    private IInspectionBatch? batch;
    private Task<Prediction>? work;
    private CancellationTokenSource? cancellation;
    private string? route;
    public bool UsesImages => batch != null;
    public bool NeedsReview => Line.AwaitingReview;
    public string Mode => UsesImages ? $"SIMULATION   /   ONNX • {Quantity} images" : "SIMULATION   /   Décisions scénarisées";
    public string Routing { get; private set; } = "";
    public byte[]? Preview { get; private set; }
    public Command AcceptPart { get; }
    public Command RejectPart { get; }
    public Command IsolatePart { get; }
    private string Source => (Remote ? "OPC-UA/" : "Simulation/") + (UsesImages ? "ONNX-metal-nut-v1" : "Scripted");

    public void Configure(IInspectionBatch? images)
    {
        if (!CanSwitch || images is { Count: < 1 or > 10 })
            throw new InvalidOperationException("Cannot configure this lot.");
        batch = images;
        conveyor = new(clock, images?.Count ?? 10);
        ResetPreview();
        ResetMotor();
        revision++;
        Events.Clear();
        LastResult = "En attente de la première pièce";
        NotifyLink();
    }

    private void ResetPreview()
    {
        route = null;
        Preview = null;
        Routing = "";
    }

    private Command Disposition(Decision choice) => new(() =>
    {
        Line.Resolve(choice);
        Present(Line.Results[^1], true);
    }, () => NeedsReview && CanRun);

    private void StartInspection()
    {
        var part = Line.Detect();
        cancellation = new();
        work = Acquire(batch!, part, cancellation.Token);
        travel = Cycle;
        LastResult = $"N° {part.Number:00} • analyse ONNX…";
        Preview = null;
        Routing = "Pièce au capteur";
        NotifyLink();
    }

    private static async Task<Prediction> Acquire(IInspectionBatch images, Part part, CancellationToken token)
    {
        try { return await images.InspectAsync(part, token).ConfigureAwait(false); }
        catch (Exception ex) { return new(part, "", null, [], ex.GetType().Name); }
    }

    // Only the dashboard event loop can commit a result. In remote mode it also
    // requires a fresh, matching latched sensor read after inference finishes.
    private void PollInspection(bool confirmed)
    {
        if (Line.Pending is not { } part)
            return;
        if (!Line.CheckTimeout())
        {
            if (!confirmed || work is not { IsCompletedSuccessfully: true })
                return;
            var result = work.Result;
            if (result.Part != part)
                Line.FailInspection("Mismatched inspection");
            else if (result.Error != null || result.Score is not float score ||
                     !float.IsFinite(score) || score < 0 || result.Preview.Length == 0)
                Line.FailInspection($"Unavailable | {result.File} | {result.Error ?? "Invalid prediction"}");
            else
            {
                var decision = Sorting.Classify(score);
                var evidence = FormattableString.Invariant($"ONNX | {result.File} | score={score:R} | limits=0.95..1.05");
                if (decision == Decision.Review)
                    Line.Hold(part, evidence);
                else
                    Line.TryReport(part, decision, evidence);
                Preview = result.Preview;
            }
        }
        EndInspection();
        Refresh(false);
    }

    private void EndInspection()
    {
        cancellation?.Cancel();
        cancellation?.Dispose();
        cancellation = null;
        work = null;
        travel = TimeSpan.Zero;
        Present(Line.Results[^1]);
    }

    private void Present(Inspection row, bool manual = false)
    {
        var bin = row.Decision switch
        {
            Decision.Accept => "Conforme",
            Decision.Reject => "Rejet",
            _ => NeedsReview ? "Avis requis" : "Isolement"
        };
        route = $"{row.Part.Number}:{(NeedsReview ? "Hold" : row.Decision.ToString())}";
        Routing = $"N° {row.Part.Number:00} → {bin}" + (manual ? " • opérateur" : "");
        LastResult = row.Reason switch
        {
            "Simulated camera unavailable" => "Caméra indisponible",
            "Inspection timed out" => "Délai de contrôle dépassé",
            "Paused during inspection" => "Contrôle interrompu par une pause",
            "Stopped during inspection" => "Contrôle interrompu par un arrêt",
            "Mismatched inspection" => "Résultat reçu pour une autre pièce",
            _ when row.Reason.StartsWith("Unavailable |") => "Contrôle indisponible • " + row.Reason[14..],
            _ => row.Reason.Replace(Sorting.Pending, "").Replace("limits=", "seuils ").Replace(" | ", " • ")
        };
        Log($"Pièce {row.Part.Number:00}", Routing);
    }

    public void CancelPending() => cancellation?.Cancel();
}
