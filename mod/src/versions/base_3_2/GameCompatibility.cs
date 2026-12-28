using System;
using System.Collections.Generic;
using System.Linq;

using System.Reflection;
using HarmonyLib;

namespace FastNetworkTick.Base32;

public static class GameCompatibility {
	/// <summary>A type of the game and the members of it the mod uses. A member is a field, a property or a method.</summary>
	private static readonly (string Type, string[] Members)[] Required = {
		("NetPackageWorldFolder",   new[] { "CompressedWorldDataChunks", "ReceiveStream", "WorldReceivedAndUncompressed", "sendPacketsToClient", "uncompressWorld" }),
		("NetworkServerLiteNetLib", new[] { "GetPeerByConnectId" }),
		("ClientInfo",              new[] { "litenetPeerConnectId", "network", "ip", "PlatformId" }),
		("XUiC_ProgressWindow",     new[] { "SetText" }),
		("LiteNetLib.NetManager",   new[] { "Start", "ChannelsCount", "UpdateTime" }),
		("LiteNetLib.NetPeer",      new[] { "GetPacketsCountInReliableQueue", "Send", "Ping", "ConnectionState" }),
		("GameManager",             new[] { "IsDedicatedServer" })
	};

	/// <summary>Types of the game inside other types, and the members the mod uses of them.</summary>
	private static readonly (string Outer, string Inner, string[] Members)[] RequiredInner = {
		("NetworkServerLiteNetLib", "LiteNetLibAuthWrapperServer", new[] { "OnNetworkReceiveEvent" }),
		("NetworkClientLiteNetLib", "LiteNetLibAuthWrapperClient", new[] { "OnPeerConnectedEvent", "OnNetworkReceiveEvent" })
	};

	/// <summary>What is missing, as sentences. Empty when everything is there.</summary>
	public static List<string> Missing() {
		List<string> missing = new List<string>();

		foreach ((string typeName, string[] members) in Required) {
			Type type = AccessTools.TypeByName(typeName);

			if (type == null) {
				missing.Add($"the game no longer has the type {typeName}");

				continue;
			}

			AddMissingMembers(missing, type, members);
		}

		foreach ((string outerName, string innerName, string[] members) in RequiredInner) {
			Type outer = AccessTools.TypeByName(outerName);
			Type inner = outer == null ? null : AccessTools.Inner(outer, innerName);

			if (inner == null) {
				missing.Add($"the game no longer has the type {outerName}.{innerName}");

				continue;
			}

			AddMissingMembers(missing, inner, members);
		}

		return missing;
	}

	private static void AddMissingMembers(
		List<string> missing,
		Type type,
		string[] members
	) {
		foreach (string member in members) {
			// Looked up by name only, whatever the kind of member and however many overloads it has.
			if (type.GetMember(member, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy).Length == 0) {
				missing.Add($"{type.Name}.{member} is gone");
			}
		}
	}
}
