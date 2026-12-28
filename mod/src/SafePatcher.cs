using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace FastNetworkTick;

public static class SafePatcher {
	/// <summary>Patches every class in the assembly that carries a Harmony patch attribute.</summary>
	public static bool TryPatchAll(
		Harmony    harmony,
		Assembly   assembly,
		out string failure
	) {
		List<Type> types;

		try {
			types = assembly.GetTypes().ToList();
		} catch (ReflectionTypeLoadException e) {
			failure = "a class of this mod could not be loaded: " + (e.LoaderExceptions.FirstOrDefault()?.Message ?? e.Message);

			return false;
		}

		return TryPatch(harmony, types.Where(type => type.GetCustomAttributes(typeof(HarmonyPatch), true).Length > 0), out failure);
	}

	/// <summary>Patches the given classes, all or nothing.</summary>
	public static bool TryPatch(
		Harmony           harmony,
		IEnumerable<Type> patchClasses,
		out string        failure
	) {
		failure = null;

		foreach (Type type in patchClasses) {
			try {
				harmony.CreateClassProcessor(type).Patch();
			} catch (Exception e) {
				failure = $"the patch {type.Name} could not be applied: {e.GetType().Name}: {FirstLine(e.Message)}";

				try {
					harmony.UnpatchSelf();
				} catch (Exception undoError) {
					failure += $" (and removing the earlier patches also failed: {undoError.GetType().Name}: {FirstLine(undoError.Message)})";
				}

				return false;
			}
		}

		return true;
	}

	private static string FirstLine(
		string text
	) {
		int end = text.IndexOfAny(new[] { '\r', '\n' });

		return end < 0 ? text : text.Substring(0, end);
	}
}
