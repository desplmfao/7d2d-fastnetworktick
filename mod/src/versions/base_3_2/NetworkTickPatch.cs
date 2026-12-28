using System.Net;
using HarmonyLib;
using LiteNetLib;
using FastNetworkTick.Shared;

namespace FastNetworkTick;

[HarmonyPatch(typeof(NetManager), nameof(NetManager.Start), new[] { typeof(IPAddress), typeof(IPAddress), typeof(int) })]
public static class NetworkTickPatch {
	public static void Prefix(
		NetManager __instance
	) {
		__instance.ChannelsCount = (byte) (1 + WorldTransferWire.MaxChannels);
		__instance.UpdateTime    = GameManager.IsDedicatedServer ? FastNetworkTickConfig.UpdateMs : 1;
	}
}
