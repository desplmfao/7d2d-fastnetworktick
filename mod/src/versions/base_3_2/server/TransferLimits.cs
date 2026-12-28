using FastNetworkTick.Shared;

namespace FastNetworkTick;

public static class TransferLimits {
	/// <summary>Who may start a fast transfer: how many at once, and how many per player within a time window.</summary>
	public static readonly TransferGate Gate = new TransferGate(
		FastNetworkTickConfig.MaxSimultaneousTransfers,
		FastNetworkTickConfig.MaxTransfersPerPlayer,
		FastNetworkTickConfig.TransferWindow
	);

	/// <summary>The speed all fast transfers share.</summary>
	public static readonly SharedRate Shared = new SharedRate(FastNetworkTickConfig.TotalBytesPerSecond);
}
