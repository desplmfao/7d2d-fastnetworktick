using System;
using System.Collections.Generic;

namespace FastNetworkTick;

public static class GameVersions {
	/// <summary>A supported version: its folder name, the game versions it covers, and how to check the game's parts.</summary>
	public sealed class Entry {
		public string                Folder;
		public string[]              Covers;
		public Func<List<string>>    Missing;
		public Action                Start;
	}

	/// <summary>The supported versions, newest first.</summary>
	private static readonly Entry[] Supported = {
		new Entry {
			Folder  = "base_3_2",
			Covers  = new[] { "3.2", "3.3", "3.4", "3.5" },
			Missing = Base32.GameCompatibility.Missing,
			Start   = Base32.Startup.Run
		}
	};

	/// <summary>The entry for a game version written as "V 3.2.0", or null when no folder fits it.</summary>
	public static Entry For(
		string gameVersion
	) {
		string[] parts = gameVersion.TrimStart('V', ' ').Split('.');

		if (parts.Length < 2) {
			return null;
		}

		string majorMinor = parts[0] + "." + parts[1];

		foreach (Entry entry in Supported) {
			if (Array.IndexOf(entry.Covers, majorMinor) >= 0) {
				return entry;
			}
		}

		return null;
	}

	/// <summary>The versions this mod supports, for the message shown when the running game is not one of them.</summary>
	public static string SupportedList() {
		List<string> covers = new List<string>();

		foreach (Entry entry in Supported) {
			covers.AddRange(entry.Covers);
		}

		return string.Join(", ", covers);
	}
}
