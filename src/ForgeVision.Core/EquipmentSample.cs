namespace ForgeVision.Core;

public enum EquipmentScenario { Normal, BearingWear, CoolingLoss, Overload, SensorLoss }
public enum Signal { None, Temperature, Vibration, Power, Missing }

public sealed record EquipmentSample(Guid LotId, int Number, DateTime ObservedUtc,
    EquipmentScenario Scenario, double? TemperatureC, double? VibrationMmS, double? PowerKw,
    double? Score, int? Health, Signal Suspect, Signal Alarm, bool Incident);
