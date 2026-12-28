using System;
using System.Collections.Generic;

namespace FastNetworkTick.Shared;

public sealed class TransferGate {
	private readonly object                         sync = new object();
	private readonly int                            maxSimultaneous;
	private readonly int                            maxPerPlayer;
	private readonly TimeSpan                       window;
	private readonly Dictionary<string, Queue<DateTime>> starts = new Dictionary<string, Queue<DateTime>>();
	private int                                     running;

	public TransferGate(
		int      maxSimultaneous,
		int      maxPerPlayer,
		TimeSpan window
	) {
		this.maxSimultaneous = maxSimultaneous;
		this.maxPerPlayer    = maxPerPlayer;
		this.window          = window;
	}

	public int Running {
		get {
			lock (sync) {
				return running;
			}
		}
	}

	/// <summary>True if the player may start a fast transfer now. Call End when it finishes, whatever the reason.</summary>
	public bool TryBegin(
		string   playerId,
		DateTime now
	) {
		lock (sync) {
			Forget(now);

			if (maxSimultaneous > 0 && running >= maxSimultaneous) {
				return false;
			}

			if (!starts.TryGetValue(playerId, out Queue<DateTime> recent)) {
				recent = new Queue<DateTime>();

				starts[playerId] = recent;
			}

			if (maxPerPlayer > 0 && recent.Count >= maxPerPlayer) {
				return false;
			}

			recent.Enqueue(now);

			running++;

			return true;
		}
	}

	public void End() {
		lock (sync) {
			if (running > 0) {
				running--;
			}
		}
	}

	/// <summary>Drops starts older than the window, and players with none left, so the table cannot grow without end.</summary>
	private void Forget(
		DateTime now
	) {
		List<string> empty = null;

		foreach (KeyValuePair<string, Queue<DateTime>> entry in starts) {
			while (entry.Value.Count > 0 && now - entry.Value.Peek() > window) {
				entry.Value.Dequeue();
			}

			if (entry.Value.Count == 0) {
				(empty ?? (empty = new List<string>())).Add(entry.Key);
			}
		}

		if (empty != null) {
			foreach (string id in empty) {
				starts.Remove(id);
			}
		}
	}
}

public sealed class SharedRate {
	private const double MaxBurstSeconds = 0.1;

	private readonly object sync = new object();
	private readonly long   bytesPerSecond;
	private double          tokens;
	private long            lastTicks;

	/// <param name="bytesPerSecond">The total allowed per second. 0 means no limit.</param>
	public SharedRate(
		long bytesPerSecond
	) {
		this.bytesPerSecond = bytesPerSecond;
	}

	public bool TryTake(
		int  bytes,
		long nowTicks
	) {
		if (bytesPerSecond == 0) {
			return true;
		}

		lock (sync) {
			if (lastTicks != 0) {
				double seconds = (nowTicks - lastTicks) / (double) TimeSpan.TicksPerSecond;

				tokens = Math.Min(tokens + seconds * bytesPerSecond, bytesPerSecond * MaxBurstSeconds + bytes);
			}

			lastTicks = nowTicks;

			if (tokens < bytes) {
				return false;
			}

			tokens -= bytes;

			return true;
		}
	}
}
