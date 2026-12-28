using System.Runtime.CompilerServices;
using HarmonyLib;
using LiteNetLib;
using FastNetworkTick.Shared;

namespace FastNetworkTick;

public static class CapablePlayers {
	private static readonly ConditionalWeakTable<NetPeer, object> Marked = new ConditionalWeakTable<NetPeer, object>();

	public static bool Has(
		NetPeer peer
	) {
		return peer != null && Marked.TryGetValue(peer, out _);
	}

	public static void Add(
		NetPeer peer
	) {
		Marked.GetValue(peer, _ => new object());
	}

	public static bool HasDeclined(
		NetPeer peer
	) {
		return peer != null && Declined.TryGetValue(peer, out _);
	}

	public static bool Decline(
		NetPeer peer
	) {
		bool first = false;

		Declined.GetValue(peer, _ => {
			first = true;

			return new object();
		});

		StrongBox<long> lastAnswered = LastAnswered.GetOrCreateValue(peer);
		long            now          = System.Diagnostics.Stopwatch.GetTimestamp() * 1000 / System.Diagnostics.Stopwatch.Frequency;

		if (!first && now - lastAnswered.Value < 1000) {
			return false;
		}

		lastAnswered.Value = now;

		return true;
	}

	private static readonly ConditionalWeakTable<NetPeer, StrongBox<long>> LastAnswered = new ConditionalWeakTable<NetPeer, StrongBox<long>>();

	private static readonly ConditionalWeakTable<NetPeer, object> Declined = new ConditionalWeakTable<NetPeer, object>();
}

[HarmonyPatch(typeof(NetworkServerLiteNetLib.LiteNetLibAuthWrapperServer), nameof(NetworkServerLiteNetLib.LiteNetLibAuthWrapperServer.OnNetworkReceiveEvent))]
public static class ServerExtraChannelPatch {
	public static bool Prefix(
		NetPeer          _peer,
		NetPacketReader  _reader,
		byte             _channel
	) {
		if (_channel < WorldTransferWire.FirstChannel) {
			return true;
		}

		if (_reader.AvailableBytes < 1) {
			return false;
		}

		byte kind = _reader.PeekByte();

		if (kind == WorldTransferWire.KindHello) {
			CapablePlayers.Add(_peer);
		} else if (kind == WorldTransferWire.KindDecline) {
			if (CapablePlayers.Decline(_peer)) {
				byte[] ack = WorldTransferWire.MakeDeclineAck();

				_peer.Send(ack, 0, ack.Length, WorldTransferWire.FirstChannel, DeliveryMethod.ReliableOrdered);

				Log.Out($"[FastNetworkTick] {_peer.Address} gave up on the fast world transfer; the game's own sender takes over for it");
			}
		}

		return false;
	}
}
