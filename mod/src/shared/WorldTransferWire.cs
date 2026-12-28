using System;

namespace FastNetworkTick.Shared;

public static class WorldTransferWire {
	public const byte KindHello  = 1;
	public const byte KindHeader = 2;
	public const byte KindChunk  = 3;

	/// <summary>The client gives up on the fast path and wants the game's own sender. The server answers with DeclineAck.</summary>
	public const byte KindDecline    = 4;
	public const byte KindDeclineAck = 5;

	public const int HeaderSize      = 1 + 4 + 8 + 32;
	public const int ChunkHeaderSize = 1 + 4 + 4;

	/// <summary>The largest chunk accepted. The game's own chunks are 64 KiB.</summary>
	public const int MaxChunkBytes = 1 << 20;

	/// <summary>The largest world accepted, so a bad header cannot make the client reserve unbounded memory.</summary>
	public const long MaxTotalBytes = 1536L * 1024 * 1024;

	/// <summary>The first LiteNetLib channel used. Channel 0 stays the game's own.</summary>
	public const byte FirstChannel = 1;

	/// <summary>The most extra channels a transfer is spread over. Both ends must have this many plus channel 0.</summary>
	public const int MaxChannels = 63;

	public static byte[] MakeHello() {
		return new byte[] { KindHello };
	}

	public static byte[] MakeDecline() {
		return new byte[] { KindDecline };
	}

	public static byte[] MakeDeclineAck() {
		return new byte[] { KindDeclineAck };
	}

	public static byte[] MakeHeader(
		int    chunkCount,
		long   totalBytes,
		byte[] sha256
	) {
		byte[] result = new byte[HeaderSize];

		result[0] = KindHeader;

		BitConverter.GetBytes(chunkCount).CopyTo(result, 1);
		BitConverter.GetBytes(totalBytes).CopyTo(result, 5);
		Buffer.BlockCopy(sha256, 0, result, 13, 32);

		return result;
	}

	public static byte[] MakeChunk(
		int    index,
		byte[] data
	) {
		byte[] result = new byte[ChunkHeaderSize + data.Length];

		result[0] = KindChunk;

		BitConverter.GetBytes(index).CopyTo(result, 1);
		BitConverter.GetBytes(data.Length).CopyTo(result, 5);
		Buffer.BlockCopy(data, 0, result, ChunkHeaderSize, data.Length);

		return result;
	}

	public static bool TryReadHeader(
		byte[]      message,
		out int     chunkCount,
		out long    totalBytes,
		out byte[]  sha256
	) {
		chunkCount = 0;
		totalBytes = 0;
		sha256     = null;

		if (message.Length != HeaderSize || message[0] != KindHeader) {
			return false;
		}

		chunkCount = BitConverter.ToInt32(message, 1);
		totalBytes = BitConverter.ToInt64(message, 5);
		sha256     = new byte[32];

		Buffer.BlockCopy(message, 13, sha256, 0, 32);

		return chunkCount > 0 && totalBytes > 0 && totalBytes <= MaxTotalBytes && totalBytes <= (long) chunkCount * MaxChunkBytes;
	}

	public static bool TryReadChunk(
		byte[]     message,
		out int    index,
		out byte[] data
	) {
		index = 0;
		data  = null;

		if (message.Length < ChunkHeaderSize || message[0] != KindChunk) {
			return false;
		}

		index = BitConverter.ToInt32(message, 1);

		int length = BitConverter.ToInt32(message, 5);

		if (index < 0 || length < 0 || length > MaxChunkBytes || message.Length != ChunkHeaderSize + length) {
			return false;
		}

		data = new byte[length];

		Buffer.BlockCopy(message, ChunkHeaderSize, data, 0, length);

		return true;
	}
}
