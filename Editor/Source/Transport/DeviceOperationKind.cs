namespace Gp200.Replica;

internal enum DeviceOperationKind
{
    Query, Volatile, Persistent, Staging
}
internal static class DeviceOperations
{
    internal static Mx42Capability Required(byte service, byte operation) => (service, operation) switch
    {
        (0, 0) => 0,
        (1, 0 or 1) => Mx42Capability.Chain,
        (1, 2 or 3) => Mx42Capability.BranchPan,
        (2, 0 or 1) => Mx42Capability.SceneSnapshot,
        (2, 2 or 3 or 4 or 6) => Mx42Capability.SceneRestore,
        (2, 5) => Mx42Capability.SceneBase,
        (3, 0) => Mx42Capability.NamNames,
        (3, 1) => Mx42Capability.CabMap,
        (4, 0) => Mx42Capability.PresetAdmission,
        (5, <=4) => Mx42Capability.NamUpload,
        (5, 5) => Mx42Capability.NamRecovery,
        (DrumLive.Service, 0 or 1) => Mx42Capability.DrumLive,
        (DrumLive.Service, >=2 and <=6) => Mx42Capability.DrumBank,
        _ => throw new NotSupportedException("Unknown MXE1 operation.")
    };
    internal static DeviceOperationKind Integration(byte service, byte operation) => (service, operation) switch
    {
        (DrumLive.Service, 0 or 2 or 3) => DeviceOperationKind.Query,
        (DrumLive.Service, 1) => DeviceOperationKind.Volatile,
        (DrumLive.Service, 6) => DeviceOperationKind.Persistent,
        (0, 0) or (1, 0 or 2) or (2, 0 or 1) or (3, 0 or 1) or (4, 0) or (5, 0 or 5) => DeviceOperationKind.Query,
        (1, 1 or 3) or (2, 4 or 5) => DeviceOperationKind.Volatile,
        (2, 2 or 3 or 6) or (5, 1 or 2 or 4) or (DrumLive.Service, 4 or 5) => DeviceOperationKind.Staging,
        (5, 3) => DeviceOperationKind.Persistent,
        _ => throw new NotSupportedException("Unknown integration operation classification; no command was sent.")
    };
}
