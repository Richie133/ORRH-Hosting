First release of **ORRH-Hosting**: Only Retro Roblox Here (ORRH-ng) with central server support, so you can host on a VPS and players can find you in a server browser.

### New
- **Master server** (`ORRH-MasterServer.zip`) runs on Linux or Windows with .NET 8. It keeps the list of online servers, can require a host password, removes servers that stop sending heartbeats, and has a public web page listing what's online.
- **Server Browser** (Play → *Open Server Browser*) shows each server's client, map and player count, with player names on hover. Double-click to join; it switches to the right client for you, and auth servers open the key prompt.
- **Host page listing**: the *Master Server Configuration* box now works. Your server is listed while it runs and removed when it closes.
- **Dedicated mode for VPS hosting**: `OnlyRetroRobloxHere.exe --dedicated --client 2010M --map "Crossroads.rbxl" --master <ip>:5000`. No launcher window, rendering off by default, restart after a crash, stays listed. See `start-dedicated.example.bat`.

### Fixes since the first patch
- A server whose IP changed, or flipped between IPv4 and IPv6, no longer appears twice.
- Player counts now work when the web server watches a different process, and on auth servers.
- Your public IPv4 is advertised when Display IP is empty, because old clients can't use IPv6.
- Replacing a listed server no longer freezes the launcher.

### Install
1. Have an ORRH-ng install. The ORRH-ng-Full package has the clients and assets.
2. Extract `ORRH-Hosting-update.zip` over it.
3. For hosting, follow [CENTRAL_SERVERS.md](https://github.com/Richie133/ORRH-Hosting/blob/main/CENTRAL_SERVERS.md).

Built automatically by GitHub Actions on Windows.
