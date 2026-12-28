# Fast Network Tick

A 7 Days to Die mod that cuts the world download time, from minutes to seconds.

World download time for a 78 MiB world on 3.3:

| | Game's own transfer | Only the server has the mod | Server and player have it |
|---|---|---|---|
| Same machine | about 190 s | 20 s | 3.3 s |
| 50 ms round trip, 1% packet loss | about 160 s | 139 s | 4.2 s |

## Install

Run `scripts/release.sh` (Windows: `scripts\release.bat`) and copy `build/release/FastNetworkTick/` into the game's `Mods/` folder. Put it on the server. Players get the full speed if they have it too, and still download faster without it.

The build needs the game's files. On Windows and Linux it finds your install through Steam's library list. If it does not, copy `.env.example` to `.env` and set `SEVEN_DAYS_DIR` to the folder that contains `7DaysToDie_Data`. A path set there is used instead of the search.

## Game versions

| Version | Status |
|---|---|
| 3.2, 3.3, 3.4, 3.5 | Tested with a real client and server. |

## Why the game's own download is slow

- The server sends the world one 64 KiB piece per server frame, so it can never go faster than about 1.3 MB/s at 20 frames per second, however fast your internet or the servers internet is. `ServerMaxWorldTransferSpeedKiBs` (default 512) lowers that further. Setting it to 0 does not remove the limit, it falls back to 256 KiB/s. In the test above it came to about 0.4 MB/s.
- All of it travels on one LiteNetLib channel, which has a fixed window of 64 unacknowledged packets, about 90 KB. That is at most one window per round trip, so the speed depends on ping: at most about 1.8 MB/s at 50 ms, 0.6 MB/s at 150 ms and 0.3 MB/s at 300 ms, before any packet loss. When a packet is lost, the channel also waits for its resend before it can send more. With the game's own speed limit removed, one channel did 78 MiB in 20 s on one machine and 139 s with 50 ms ping and 1% packet loss.
- LiteNetLib only sends and acknowledges every 15 ms by default.

## License

Licensed under [MIT](LICENSE-MIT) or [Apache 2.0](LICENSE-APACHE), at your option.
