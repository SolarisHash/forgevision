using ForgeVision.Core;
using ForgeVision.Simulation;

if (args is ["--maintenance-report"])
{
    Console.WriteLine(FormattableString.Invariant($"Calibration threshold: {EquipmentMonitor.Threshold:F6}"));
    Console.WriteLine("scenario,trials,false_or_early,triggered,correct_channel,silent,mean_delay_cycles");
    foreach (var r in MaintenanceEvaluation.Run())
        Console.WriteLine(FormattableString.Invariant($"{r.Scenario},{r.Trials},{r.Early},{r.Triggered},{r.CorrectChannel},{r.Silent},{r.MeanDelay:F3}"));
    return 0;
}

if (args.Length > 1 || (args.Length == 1 && args[0] is not ("--stop" or "--fault")))
{
    Console.Error.WriteLine("Usage: ForgeVision.Console [--stop | --fault | --maintenance-report]");
    return 2;
}

var conveyor = new Conveyor(TimeProvider.System);
var line = conveyor.Line;
Console.WriteLine($"SIMULATION | Scripted decisions | No images or hardware | Lot {line.LotId}");
line.Start();
Console.WriteLine(line.State);

while (line.State == LineState.Running)
{
    var fault = args.Contains("--fault") && line.Results.Count == 3;
    var result = conveyor.Step(cameraAvailable: !fault);
    Console.WriteLine($"{result.Part.Number,2}  {result.Decision,-7} {result.Reason}");

    if (line.State == LineState.Paused)
    {
        Console.WriteLine("Paused | Operator intervention required");
        break;
    }

    if (line.Results.Count == 4)
    {
        line.Pause();
        Console.WriteLine(line.State);
        if (args.Contains("--stop"))
            line.Stop();
        else
            line.Resume();
        Console.WriteLine(line.State);
    }
}

Console.WriteLine($"{line.State} | Processed {line.Results.Count}/{line.Quantity} | " +
    $"Accepted {line.Count(Decision.Accept)} | Rejected {line.Count(Decision.Reject)} | " +
    $"Review {line.Count(Decision.Review)}");
return line.State == LineState.Paused ? 1 : 0;
