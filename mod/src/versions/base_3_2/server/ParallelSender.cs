using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using LiteNetLib;
using FastNetworkTick.Shared;

namespace FastNetworkTick;

public static class ParallelSender {
	/// <summary>Packets allowed to wait in one channel's queue before the sender holds back.</summary>
	private const int MaxQueuedPackets = 160;

	private const long   StartRate        = 8L * 1024 * 1024;
	private const long   MinRate          = 512L * 1024;
	private const double ControlSeconds   = 0.1;
	private const double Growth           = 1.5;
	private const double Backoff          = 0.8;
	private const double MaxBurstSeconds  = 0.05;

	/// <summary>The round trip time counts as raised when it is above this many times the lowest seen, plus the extra milliseconds.</summary>
	private const double RaisedFactor = 2.0;
	private const int    RaisedExtraMs = 30;

	public static void Run(
		ClientInfo   player,
		NetPeer      peer,
		List<byte[]> chunks,
		byte[]       hash,
		bool         sharesServerLimit
	) {
		int  lanes   = FastNetworkTickConfig.Channels;
		long limit   = FastNetworkTickConfig.MaxBytesPerSecond;
		long ceiling = limit == 0 ? long.MaxValue : limit;
		long total   = 0;

		foreach (byte[] chunk in chunks) {
			total += chunk.Length;
		}

		Log.Out($"Starting to send world to {player} ({chunks.Count} chunks over {lanes} channels, limit {WorldTransferPatch.Describe(limit)})");

		peer.Send(WorldTransferWire.MakeHeader(chunks.Count, total, hash), WorldTransferWire.FirstChannel, DeliveryMethod.ReliableOrdered);

		long   started     = Stopwatch.GetTimestamp();
		long   last        = started;
		long   lastAdvance = started;
		double controlAt   = 0;
		double rate        = Math.Min(ceiling, StartRate);
		double budget      = 0;
		int    lowestPing  = int.MaxValue;
		int    next        = 0;

		while (next < chunks.Count) {
			if (peer.ConnectionState != ConnectionState.Connected) {
				Log.Out($"Stopped sending world to {player}: the player left");

				return;
			}

			if (CapablePlayers.HasDeclined(peer)) {
				Log.Out($"Stopped sending world to {player}: the client gave up on the fast path");

				return;
			}

			long   now = Stopwatch.GetTimestamp();
			double dt  = (now - last) / (double) Stopwatch.Frequency;

			last      = now;
			controlAt += dt;
			budget     = Math.Min(budget + dt * rate, rate * MaxBurstSeconds + chunks[next].Length);

			while (next < chunks.Count && budget >= chunks[next].Length) {
				byte lane = (byte) (WorldTransferWire.FirstChannel + next % lanes);

				if (peer.GetPacketsCountInReliableQueue(lane, true) >= MaxQueuedPackets || (sharesServerLimit && !TransferLimits.Shared.TryTake(chunks[next].Length, DateTime.UtcNow.Ticks))) {
					break;
				}

				byte[] message = WorldTransferWire.MakeChunk(next, chunks[next]);

				peer.Send(message, 0, message.Length, lane, DeliveryMethod.ReliableOrdered);

				budget -= chunks[next].Length;

				next++;

				lastAdvance = Stopwatch.GetTimestamp();
			}

			if ((Stopwatch.GetTimestamp() - lastAdvance) / (double) Stopwatch.Frequency > FastNetworkTickConfig.StallTimeout.TotalSeconds) {
				Log.Out($"Dropping {player}: the world transfer made no progress for {FastNetworkTickConfig.StallTimeout.TotalSeconds:F0} s");

				peer.Disconnect();

				return;
			}

			if (controlAt >= ControlSeconds) {
				int ping = peer.Ping;

				if (ping > 0) {
					lowestPing = Math.Min(lowestPing, ping);
				}

				bool raised = ping > 0 && lowestPing != int.MaxValue && ping > lowestPing * RaisedFactor + RaisedExtraMs;

				rate      = raised ? Math.Min(ceiling, Math.Max(MinRate, rate * Backoff)) : Math.Min(ceiling, rate * Growth);
				controlAt = 0;
			}

			Thread.Sleep(1);
		}

		double seconds = (Stopwatch.GetTimestamp() - started) / (double) Stopwatch.Frequency;

		Log.Out($"Sending world to {player} done ({chunks.Count} chunks in {seconds:F1} s, {total / 1048576.0 / seconds:F1} MB/s, final speed {rate / 1048576.0:F1} MB/s, lowest round trip {(lowestPing == int.MaxValue ? 0 : lowestPing)} ms)");
	}
}
