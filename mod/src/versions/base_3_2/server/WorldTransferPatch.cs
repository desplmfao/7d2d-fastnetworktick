using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Threading;
using HarmonyLib;
using LiteNetLib;
using FastNetworkTick.Shared;

namespace FastNetworkTick;

[HarmonyPatch(typeof(NetPackageWorldFolder), nameof(NetPackageWorldFolder.sendPacketsToClient))]
public static class WorldTransferPatch {
	private const int MaxQueuedPackets  = 160;
	private const int MaxChunksPerFrame = 16;

	/// <summary>The budget never builds up past this many seconds of the limit, so a slow frame cannot cause a burst.</summary>
	private const double MaxBurstSeconds = 0.25;

	private static readonly System.Reflection.FieldInfo ChunksField = AccessTools.Field(typeof(NetPackageWorldFolder), "CompressedWorldDataChunks");

	private static readonly ConditionalWeakTable<List<byte[]>, byte[]> Hashes = new ConditionalWeakTable<List<byte[]>, byte[]>();

	/// <summary>The chunks the game prepared for the world, or null while it is still compressing them.</summary>
	private static List<byte[]> Chunks() {
		return (List<byte[]>) ChunksField.GetValue(null);
	}

	/// <summary>
	/// Decides whether this transfer gets the fast path. Players on the local network always do. Anyone else does only
	/// if the limits allow it. If not, this returns true and the game's own sender runs as if the mod were not there.
	/// </summary>
	public static bool Prefix(
		ClientInfo       _cInfo,
		ref IEnumerator __result
	) {
		NetPeer asker = (_cInfo.network as NetworkServerLiteNetLib)?.GetPeerByConnectId(_cInfo.litenetPeerConnectId);

		if (CapablePlayers.HasDeclined(asker)) {
			Log.Out($"World transfer to {_cInfo}: the client gave up on the fast path, so the game's own sender is used");

			return true;
		}

		bool local   = FastNetworkTickConfig.ExemptLocalNetwork && System.Net.IPAddress.TryParse(_cInfo.ip, out System.Net.IPAddress address) && NetworkAddresses.IsLocalNetwork(address);
		bool counted = !local;

		if (counted && !TransferLimits.Gate.TryBegin(_cInfo.PlatformId?.CombinedString ?? _cInfo.ip, DateTime.UtcNow)) {
			Log.Out($"World transfer to {_cInfo}: the fast path is not available (too many running, or this player has had their share), so the game's own sender is used");

			return true;
		}

		__result = Send(_cInfo, counted);

		return false;
	}

	private static IEnumerator Send(
		ClientInfo player,
		bool       counted
	) {
		bool handedToThread = false;

		try {
			while (Chunks() == null) {
				yield return null;
			}

			List<byte[]>            chunks  = Chunks();
			NetworkServerLiteNetLib network = player.network as NetworkServerLiteNetLib;
			NetPeer                 first   = network?.GetPeerByConnectId(player.litenetPeerConnectId);

			if (CapablePlayers.Has(first)) {
				Thread sender = new Thread(() => {
					try {
						ParallelSender.Run(player, first, chunks, HashOf(chunks), counted);
					} catch (Exception e) {
						Log.Error($"[FastNetworkTick] the world transfer to {player} failed: {e.GetType().Name}: {e.Message}");

						try {
							first.Disconnect();
						} catch (Exception) {
						}
					} finally {
						if (counted) {
							TransferLimits.Gate.End();
						}
					}
				}) { IsBackground = true, Name = "FastNetworkTick.WorldSender" };

				sender.Start();

				handedToThread = true;

				yield break;
			}

			long   limit   = FastNetworkTickConfig.MaxBytesPerSecond;
			long   started = Stopwatch.GetTimestamp();
			long   last    = started;
			double budget  = 0;
			int    next    = 0;

			Log.Out($"Starting to send world to {player} ({chunks.Count} chunks, game channel, limit {Describe(limit)})");

			while (next < chunks.Count) {
				NetPeer peer = network?.GetPeerByConnectId(player.litenetPeerConnectId);

				if (peer == null) {
					Log.Out($"Stopped sending world to {player}: the player left");

					yield break;
				}

				long   now = Stopwatch.GetTimestamp();
				double dt  = (now - last) / (double) Stopwatch.Frequency;

				last = now;

				if (limit > 0) {
					budget = Math.Min(budget + dt * limit, limit * MaxBurstSeconds + chunks[next].Length);
				}

				int sentThisFrame = 0;

				while (next < chunks.Count && sentThisFrame < MaxChunksPerFrame && peer.GetPacketsCountInReliableQueue(0, true) < MaxQueuedPackets && (limit == 0 || budget >= chunks[next].Length) && (!counted || TransferLimits.Shared.TryTake(chunks[next].Length, DateTime.UtcNow.Ticks))) {
					player.SendPackage(NetPackageManager.GetPackage<NetPackageWorldFolder>().Setup(chunks[next], next, chunks.Count));

					budget -= chunks[next].Length;

					next++;
					sentThisFrame++;
				}

				yield return null;
			}

			double seconds = (Stopwatch.GetTimestamp() - started) / (double) Stopwatch.Frequency;

			Log.Out($"Sending world to {player} done ({chunks.Count} chunks in {seconds:F1} s)");
		} finally {
			if (counted && !handedToThread) {
				TransferLimits.Gate.End();
			}
		}
	}

	private static byte[] HashOf(
		List<byte[]> chunks
	) {
		return Hashes.GetValue(chunks, list => {
			using SHA256 sha = SHA256.Create();

			foreach (byte[] chunk in list) {
				sha.TransformBlock(chunk, 0, chunk.Length, null, 0);
			}

			sha.TransformFinalBlock(new byte[0], 0, 0);

			return sha.Hash;
		});
	}

	public static string Describe(
		long bytesPerSecond
	) {
		return bytesPerSecond == 0 ? "none" : (bytesPerSecond / 1048576.0).ToString("F1") + " MB/s";
	}
}
