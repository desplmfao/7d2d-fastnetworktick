using System.Runtime.CompilerServices;
using HarmonyLib;
using System.Net;
using FastNetworkTick.Shared;
using FastNetworkTick;

namespace FastNetworkTick.Tests;

public static class Program {
	private static int failures;

	public static int Main() {
		LocalNetworkAddresses();
		TransferGateLimits();
		SharedRateLimits();
		PatchesApply();
		MissingTargetIsReported();
		NothingIsLeftWhenOneFails();

		Console.WriteLine(failures == 0 ? "all passed" : failures + " failed");

		return failures == 0 ? 0 : 1;
	}

	private static void Check(
		bool   condition,
		string name
	) {
		Console.WriteLine((condition ? "ok   " : "FAIL ") + name);

		if (!condition) {
			failures++;
		}
	}

	private static void LocalNetworkAddresses() {
		string[] local    = { "127.0.0.1", "10.1.2.3", "172.16.0.1", "172.31.255.255", "192.168.1.50", "169.254.10.10", "::1", "fe80::1", "fd12:3456::1", "::ffff:192.168.0.5" };
		string[] external = { "8.8.8.8", "172.15.0.1", "172.32.0.1", "192.169.0.1", "100.64.0.1", "203.0.113.9", "2001:db8::1", "::ffff:8.8.8.8" };

		bool allLocal    = true;
		bool noneExtern  = true;

		foreach (string text in local) {
			allLocal &= NetworkAddresses.IsLocalNetwork(IPAddress.Parse(text));
		}

		foreach (string text in external) {
			noneExtern &= !NetworkAddresses.IsLocalNetwork(IPAddress.Parse(text));
		}

		Check(allLocal, "loopback, private, link-local and unique-local addresses count as the local network");
		Check(noneExtern, "public addresses, the edges of the private ranges and carrier-grade NAT do not");
	}

	private static void TransferGateLimits() {
		DateTime       start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
		TransferGate   gate  = new TransferGate(2, 3, TimeSpan.FromMinutes(10));

		Check(gate.TryBegin("a", start), "the first transfer starts");
		Check(gate.TryBegin("b", start), "a second player's transfer starts");
		Check(!gate.TryBegin("c", start), "a third at the same time is refused when the limit is 2");

		gate.End();

		Check(gate.TryBegin("c", start), "it starts once one has finished");

		gate.End();
		gate.End();

		TransferGate  perPlayer = new TransferGate(10, 3, TimeSpan.FromMinutes(10));
		bool[]        results   = new bool[5];

		for (int i = 0; i < 5; i++) {
			results[i] = perPlayer.TryBegin("x", start.AddSeconds(i));

			perPlayer.End();
		}

		Check(results[0] && results[1] && results[2] && !results[3] && !results[4], "one player gets 3 fast transfers per window and no more");
		Check(perPlayer.TryBegin("y", start.AddSeconds(5)), "another player is not affected by that");

		perPlayer.End();

		Check(perPlayer.TryBegin("x", start.AddMinutes(11)), "the same player may start again once the window has passed");

		perPlayer.End();

		Check(perPlayer.Running == 0, "every transfer that started was ended");
	}

	private static void SharedRateLimits() {
		SharedRate limited = new SharedRate(1000 * 1000);
		long       now     = TimeSpan.TicksPerSecond * 100;
		int        allowed = 0;

		for (int i = 0; i < 100000; i++) {
			if (limited.TryTake(1000, now + i * (TimeSpan.TicksPerSecond / 100000))) {
				allowed++;
			}
		}

		Check(allowed >= 900 && allowed <= 1200, "a 1 MB/s shared limit allows about 1 MB over one second, got " + allowed + " KB");
		Check(new SharedRate(0).TryTake(int.MaxValue, 1), "a limit of 0 means no limit");
	}

	private static void PatchesApply() {
		Harmony harmony = new Harmony("test.applies");

		bool applied = SafePatcher.TryPatch(harmony, new[] { typeof(AppliesPatch) }, out string failure);

		Check(applied && failure == null && AppliesTarget.Value() == 42, "a patch whose target exists is applied");

		harmony.UnpatchSelf();
	}

	private static void MissingTargetIsReported() {
		Harmony harmony = new Harmony("test.missing");

		bool applied = SafePatcher.TryPatch(harmony, new[] { typeof(MissingPatch) }, out string failure);

		Check(!applied && failure != null && failure.Contains("MissingPatch"), "a patch whose target no longer exists is reported by name");
		Check(failure != null && !failure.Contains('\n'), "the report is one line");
	}

	private static void NothingIsLeftWhenOneFails() {
		Harmony harmony = new Harmony("test.allornothing");

		bool applied = SafePatcher.TryPatch(harmony, new[] { typeof(FirstPatch), typeof(MissingPatch) }, out _);

		Check(!applied && FirstTarget.Value() == 1, "when a later patch fails, the ones already applied are removed, so the game is as it was");
	}
}

public static class AppliesTarget {
	[MethodImpl(MethodImplOptions.NoInlining)]
	public static int Value() {
		return 1;
	}
}

public static class FirstTarget {
	[MethodImpl(MethodImplOptions.NoInlining)]
	public static int Value() {
		return 1;
	}
}

[HarmonyPatch(typeof(AppliesTarget), nameof(AppliesTarget.Value))]
public static class AppliesPatch {
	public static void Postfix(
		ref int __result
	) {
		__result = 42;
	}
}

[HarmonyPatch(typeof(FirstTarget), nameof(FirstTarget.Value))]
public static class FirstPatch {
	public static void Postfix(
		ref int __result
	) {
		__result = 42;
	}
}

[HarmonyPatch(typeof(AppliesTarget), "ThisMethodDoesNotExist")]
public static class MissingPatch {
	public static void Prefix() {
	}
}
