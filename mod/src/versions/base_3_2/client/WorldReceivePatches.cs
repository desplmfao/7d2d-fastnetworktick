using HarmonyLib;
using LiteNetLib;
using FastNetworkTick.Shared;

namespace FastNetworkTick;

[HarmonyPatch(typeof(NetworkClientLiteNetLib.LiteNetLibAuthWrapperClient), nameof(NetworkClientLiteNetLib.LiteNetLibAuthWrapperClient.OnPeerConnectedEvent))]
public static class HelloPatch {
	public static void Postfix(
		NetPeer _peer
	) {
		WorldAssembler.OnConnected(_peer);

		byte[] hello = WorldTransferWire.MakeHello();

		_peer.Send(hello, 0, hello.Length, WorldTransferWire.FirstChannel, DeliveryMethod.ReliableOrdered);
	}
}

[HarmonyPatch(typeof(NetworkClientLiteNetLib.LiteNetLibAuthWrapperClient), nameof(NetworkClientLiteNetLib.LiteNetLibAuthWrapperClient.OnNetworkReceiveEvent))]
public static class ClientExtraChannelPatch {
	public static bool Prefix(
		NetPacketReader _reader,
		byte            _channel
	) {
		if (_channel < WorldTransferWire.FirstChannel) {
			return true;
		}

		WorldAssembler.Enqueue(_reader.GetRemainingBytes());

		return false;
	}
}

[HarmonyPatch(typeof(XUiC_ProgressWindow), nameof(XUiC_ProgressWindow.SetText))]
public static class ProgressNoticePatch {
	public static void Prefix(
		ref string _text
	) {
		string notice = WorldAssembler.CurrentNotice();

		if (notice.Length > 0) {
			_text = _text + "\n" + notice;
		}
	}
}
