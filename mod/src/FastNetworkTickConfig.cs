using System;
using System.IO;
using System.Xml.Linq;
using FastNetworkTick.Shared;

namespace FastNetworkTick;

public static class FastNetworkTickConfig {
	/// <summary>Bytes per second one player</summary>
	public static long MaxBytesPerSecond { get; private set; } = 25L * 1024 * 1024;

	public static long TotalBytesPerSecond { get; private set; } = 100L * 1024 * 1024;

	public static int MaxSimultaneousTransfers { get; private set; } = 16;

	public static int MaxTransfersPerPlayer { get; private set; } = 3;

	public static TimeSpan TransferWindow { get; private set; } = TimeSpan.FromMinutes(10);

	public static bool ExemptLocalNetwork { get; private set; } = true;

	public static TimeSpan StallTimeout { get; private set; } = TimeSpan.FromSeconds(30);

	public static int Channels { get; private set; } = WorldTransferWire.MaxChannels;

	public static int UpdateMs { get; private set; } = 2;

	private static readonly string[] KnownElements = { "networkTick", "worldTransfer", "serverLimits", "rateLimiter", "localNetwork" };

	public static void Load(
		string modPath
	) {
		string path = Path.Combine(modPath, "fastnetworktick.xml");

		if (!File.Exists(path)) {
			Log.Warning("[FastNetworkTick] no fastnetworktick.xml; using the defaults");

			return;
		}

		XElement root = XDocument.Load(path).Root;

		foreach (XElement element in root.Elements()) {
			if (!Array.Exists(KnownElements, name => name == element.Name.LocalName)) {
				Log.Warning($"[FastNetworkTick] fastnetworktick.xml: <{element.Name.LocalName}> is not a setting and is ignored (settings: {string.Join(", ", KnownElements)})");
			}
		}

		XElement tick  = root.Element("networkTick");
		XElement world = root.Element("worldTransfer");
		XElement limits = root.Element("serverLimits");
		XElement limiter = root.Element("rateLimiter");
		XElement local  = root.Element("localNetwork");

		if (bool.TryParse((string) local?.Attribute("exemptFromLimits"), out bool exempt)) {
			ExemptLocalNetwork = exempt;
		}

		if (double.TryParse((string) limits?.Attribute("totalMBps"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double total)) {
			TotalBytesPerSecond = total <= 0 ? 0 : (long) (total * 1024 * 1024);
		}

		if (int.TryParse((string) limits?.Attribute("maxSimultaneousTransfers"), out int simultaneous)) {
			MaxSimultaneousTransfers = Math.Max(0, simultaneous);
		}

		if (int.TryParse((string) limiter?.Attribute("maxTransfersPerPlayer"), out int perPlayer)) {
			MaxTransfersPerPlayer = Math.Max(0, perPlayer);
		}

		if (int.TryParse((string) limiter?.Attribute("perMinutes"), out int minutes) && minutes > 0) {
			TransferWindow = TimeSpan.FromMinutes(minutes);
		}

		if (int.TryParse((string) limiter?.Attribute("stallSeconds"), out int stall) && stall > 0) {
			StallTimeout = TimeSpan.FromSeconds(stall);
		}

		if (double.TryParse((string) world?.Attribute("maxMBps"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double mbps)) {
			MaxBytesPerSecond = mbps <= 0 ? 0 : (long) (mbps * 1024 * 1024);
		}

		if (int.TryParse((string) world?.Attribute("channels"), out int channels)) {
			Channels = Math.Max(1, Math.Min(WorldTransferWire.MaxChannels, channels));
		}

		if (int.TryParse((string) tick?.Attribute("intervalMs"), out int ms)) {
			UpdateMs = Math.Max(1, Math.Min(15, ms));
		}
	}
}
