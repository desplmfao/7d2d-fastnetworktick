using System.Net;
using System.Net.Sockets;

namespace FastNetworkTick.Shared;

public static class NetworkAddresses {
	public static bool IsLocalNetwork(
		IPAddress address
	) {
		if (address == null) {
			return false;
		}

		if (address.IsIPv4MappedToIPv6) {
			address = address.MapToIPv4();
		}

		if (IPAddress.IsLoopback(address)) {
			return true;
		}

		byte[] bytes = address.GetAddressBytes();

		if (address.AddressFamily == AddressFamily.InterNetwork) {
			return bytes[0] == 10
				|| (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
				|| (bytes[0] == 192 && bytes[1] == 168)
				|| (bytes[0] == 169 && bytes[1] == 254);
		}

		if (address.AddressFamily == AddressFamily.InterNetworkV6) {
			bool linkLocal   = bytes[0] == 0xFE && (bytes[1] & 0xC0) == 0x80;
			bool uniqueLocal = (bytes[0] & 0xFE) == 0xFC;

			return linkLocal || uniqueLocal;
		}

		return false;
	}
}
