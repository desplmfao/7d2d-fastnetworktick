using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using LiteNetLib;
using FastNetworkTick.Shared;
using UnityEngine;

namespace FastNetworkTick;

public static class WorldAssembler {
	/// <summary>The most out-of-order data held while waiting for an earlier chunk, so a server that withholds one cannot fill memory.</summary>
	private const long MaxWaitingBytes = 128L * 1024 * 1024;

	/// <summary>How long to wait for the server to confirm it stopped before asking for the world again anyway.</summary>
	private const float AckWaitSeconds = 3f;

	/// <summary>How long the reason stays under the loading screen's text.</summary>
	private const float NoticeSeconds = 10f;

	private static readonly ConcurrentQueue<byte[]> Inbox   = new ConcurrentQueue<byte[]>();
	private static readonly Dictionary<int, byte[]> Waiting = new Dictionary<int, byte[]>();

	private static NetPeer      serverPeer;
	private static bool         gaveUp;
	private static bool         waitingForAck;
	private static volatile bool ackReceived;
	private static float        askedAt;
	private static float        noticeUntil;
	private static string       notice = "";

	private static long         waitingBytes;
	private static int          chunkCount;
	private static long         totalBytes;
	private static byte[]       expectedHash;
	private static int          nextToWrite;
	private static long         written;
	private static SHA256       hash;
	private static MemoryStream target;

	public static void Install() {
		ModEvents.UnityUpdate.RegisterHandler(OnUpdate);
	}

	public static void OnConnected(
		NetPeer peer
	) {
		serverPeer    = peer;
		gaveUp        = false;
		waitingForAck = false;
		ackReceived   = false;
		hash          = null;
		target        = null;
		expectedHash  = null;
		waitingBytes  = 0;
		written       = 0;
		nextToWrite   = 0;

		// Messages that arrived from the last connection must not be read as if they came from this one.
		while (Inbox.TryDequeue(out byte[] _)) {
		}

		Waiting.Clear();
	}

	public static void Enqueue(
		byte[] message
	) {
		if (message.Length == 1 && message[0] == WorldTransferWire.KindDeclineAck) {
			ackReceived = true;

			return;
		}

		Inbox.Enqueue(message);
	}

	public static void ShowFailureNotice(
		string reasonKey
	) {
		notice      = string.Format(Localization.Get("fastNetworkTickDownloadFailed"), Localization.Get(reasonKey)) + "\n" + Localization.Get("fastNetworkTickFallingBack");
		noticeUntil = Time.realtimeSinceStartup + NoticeSeconds;

		ShowProgress();
	}

	public static string CurrentNotice() {
		return Time.realtimeSinceStartup < noticeUntil ? notice : "";
	}

	private static void OnUpdate(
		ref ModEvents.SUnityUpdateData data
	) {
		try {
			while (Inbox.TryDequeue(out byte[] message)) {
				Handle(message);
			}

			if (waitingForAck && (ackReceived || Time.realtimeSinceStartup > askedAt + AckWaitSeconds)) {
				waitingForAck = false;

				AskForWorldAgain();
			}
		} catch (Exception e) {
			Log.Error($"[FastNetworkTick] error while receiving the world: {e.GetType().Name}: {e.Message}");

			if (!gaveUp) {
				try {
					GiveUp($"an error while receiving: {e.Message}", "fastNetworkTickReasonError");
				} catch (Exception) {
					gaveUp = true;
				}
			}
		}
	}

	private static void Handle(
		byte[] message
	) {
		if (gaveUp) {
			return;
		}

		if (WorldTransferWire.TryReadHeader(message, out int count, out long total, out byte[] sha)) {
			Begin(count, total, sha);

			return;
		}

		if (hash == null || !WorldTransferWire.TryReadChunk(message, out int index, out byte[] chunk)) {
			return;
		}

		if (target != NetPackageWorldFolder.ReceiveStream || index < nextToWrite || index >= chunkCount) {
			return;
		}

		if (Waiting.ContainsKey(index)) {
			return;
		}

		Waiting[index] = chunk;
		waitingBytes  += chunk.Length;

		while (Waiting.TryGetValue(nextToWrite, out byte[] ready)) {
			target.Write(ready, 0, ready.Length);
			hash.TransformBlock(ready, 0, ready.Length, null, 0);

			written      += ready.Length;
			waitingBytes -= ready.Length;

			Waiting.Remove(nextToWrite);

			nextToWrite++;
		}

		if (written > totalBytes) {
			GiveUp($"more world data arrived ({written} bytes) than the server announced ({totalBytes} bytes)", "fastNetworkTickReasonTooMuchData");

			return;
		}

		if (waitingBytes > MaxWaitingBytes) {
			GiveUp($"{waitingBytes / 1048576} MiB of later chunks arrived while chunk {nextToWrite} is still missing, which is more than the {MaxWaitingBytes / 1048576} MiB held back at most", "fastNetworkTickReasonChunkMissing");

			return;
		}

		ShowProgress();

		if (nextToWrite == chunkCount) {
			Finish();
		}
	}

	private static void Begin(
		int    count,
		long   total,
		byte[] sha
	) {
		if (NetPackageWorldFolder.ReceiveStream == null || NetPackageWorldFolder.WorldReceivedAndUncompressed) {
			return;
		}

		hash?.Dispose();

		Waiting.Clear();

		waitingBytes = 0;
		chunkCount   = count;
		totalBytes   = total;
		expectedHash = sha;
		nextToWrite  = 0;
		written      = 0;
		hash         = SHA256.Create();
		target       = NetPackageWorldFolder.ReceiveStream;

		Log.Out($"[FastNetworkTick] receiving the world over parallel channels: {count} chunks, {total} bytes");
	}

	private static void Finish() {
		hash.TransformFinalBlock(new byte[0], 0, 0);

		byte[] actualHash = hash.Hash;

		hash.Dispose();

		hash = null;

		if (written != totalBytes) {
			GiveUp($"the world is the wrong size: the server announced {totalBytes} bytes and {written} arrived", "fastNetworkTickReasonWrongSize");

			return;
		}

		if (!SameBytes(actualHash, expectedHash)) {
			GiveUp($"the world's SHA-256 does not match: the server announced {Hex(expectedHash)} and the data received hashes to {Hex(actualHash)}", "fastNetworkTickReasonChecksum");

			return;
		}

		Log.Out("[FastNetworkTick] world received and verified");

		ThreadManager.StartCoroutine(NetPackageWorldFolder.uncompressWorld());
	}

	private static void GiveUp(
		string reason,
		string reasonKey
	) {
		Log.Error($"[FastNetworkTick] download failed: {reason}. Falling back to traditional transport.");

		hash?.Dispose();

		hash = null;

		Waiting.Clear();

		gaveUp = true;

		ShowFailureNotice(reasonKey);

		if (serverPeer == null) {
			AskForWorldAgain();

			return;
		}

		byte[] decline = WorldTransferWire.MakeDecline();

		serverPeer.Send(decline, 0, decline.Length, WorldTransferWire.FirstChannel, DeliveryMethod.ReliableOrdered);

		ackReceived   = false;
		waitingForAck = true;
		askedAt       = Time.realtimeSinceStartup;
	}

	private static void AskForWorldAgain() {
		NetPackageWorldFolder.ReceiveStream                = new MemoryStream();
		NetPackageWorldFolder.WorldReceivedAndUncompressed = false;

		SingletonMonoBehaviour<ConnectionManager>.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageWorldFolder>());
	}

	private static void ShowProgress() {
		float fraction = chunkCount > 0 && !gaveUp ? (float) nextToWrite / chunkCount : 0f;

		XUiC_ProgressWindow.SetText(LocalPlayerUI.primaryUI, string.Format(Localization.Get("uiLoadDownloadingWorld"), fraction));
	}

	private static string Hex(
		byte[] bytes
	) {
		return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
	}

	private static bool SameBytes(
		byte[] a,
		byte[] b
	) {
		int diff = a.Length ^ b.Length;

		for (int i = 0; i < a.Length && i < b.Length; i++) {
			diff |= a[i] ^ b[i];
		}

		return diff == 0;
	}
}
