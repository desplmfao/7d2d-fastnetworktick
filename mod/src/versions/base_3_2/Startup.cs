using HarmonyLib;

namespace FastNetworkTick.Base32;

public static class Startup {
	public static void Run() {
		Harmony harmony = new Harmony("fastnetworktick");

		if (!SafePatcher.TryPatchAll(harmony, typeof(Startup).Assembly, out string failure)) {
			Log.Error("[FastNetworkTick] " + failure + ". The mod is switched off and the game is left as it is.");

			return;
		}

		WorldAssembler.Install();

		if (GameManager.IsDedicatedServer) {
			Log.Out($"[FastNetworkTick] loaded on a dedicated server: limit {WorldTransferPatch.Describe(FastNetworkTickConfig.MaxBytesPerSecond)} per player, {FastNetworkTickConfig.Channels} channels, network tick {FastNetworkTickConfig.UpdateMs} ms, rate limiter {FastNetworkTickConfig.MaxTransfersPerPlayer} fast transfers per player per {FastNetworkTickConfig.TransferWindow.TotalMinutes:F0} min, stall timeout {FastNetworkTickConfig.StallTimeout.TotalSeconds:F0} s");
		} else {
			Log.Out("[FastNetworkTick] Hello, World!");
		}
	}
}
