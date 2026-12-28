using System.Runtime.CompilerServices;

namespace FastNetworkTick;

public class ModApi : IModApi {
	public void InitMod(
		Mod _modInstance
	) {
		try {
			FastNetworkTickConfig.Load(_modInstance.Path);

			Select();
		} catch (System.Exception e) {
			Log.Error("[FastNetworkTick] could not start. " + e.GetType().Name + ": " + e.Message);
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void Select() {
		string running = Constants.cVersionInformation.LongStringNoBuild;

		GameVersions.Entry entry = GameVersions.For(running);

		if (entry == null) {
			Log.Error($"[FastNetworkTick] this mod has support for game version {running} (it supports {GameVersions.SupportedList()}).");

			return;
		}

		System.Collections.Generic.List<string> missing = entry.Missing();

		if (missing.Count > 0) {
			Log.Error($"[FastNetworkTick] this game build is different from what {entry.Folder} expects. " + string.Join("; ", missing));

			return;
		}

		entry.Start();
	}
}
