# ORRH-Hosting
Orrh hosting. Host your own server.

**ORRH-Hosting** is Only Retro Roblox Here ([ORRH-ng](https://github.com/guio13233/OnlyRetroRobloxHere-ng)) with **central server support** added:

- **Master server**: a small service you run on any VPS (Linux or Windows) that keeps a list of online servers and shows them on a web page.
- **Server Browser**: Play → *Open Server Browser*. Shows every listed server with its client, map and players. Double-click to join, and it switches to the right client for you.
- **Server listing from the Host page**: fill in *Master Server Configuration* and your server is listed while it's running.
- **Dedicated mode**: run a 24/7 server on a Windows VPS with no launcher window. Rendering is off and it restarts after a crash:
  ```bat
  OnlyRetroRobloxHere.exe --dedicated --client 2010M --map "Crossroads.rbxl" --name "My Server" --master 203.0.113.5:5000
  ```

The full setup guide is in **[CENTRAL_SERVERS.md](CENTRAL_SERVERS.md)**.

## Download

Go to [Releases](../../releases):

| File | What it is |
|---|---|
| `ORRH-Hosting-update.zip` | The launcher build. Extract it **over an existing ORRH-ng install** (ORRH-ng-Full.zip has the clients and assets) |
| `ORRH-MasterServer.zip` | The master server. Needs the .NET 8 runtime. Run `dotnet OnlyRetroRobloxHere.MasterServer.dll --urls http://0.0.0.0:5000` |
| `start-dedicated.example.bat` | Example script for dedicated mode |

## Building

- Launcher and web server: Visual Studio 2022 with the .NET 6 SDK and ASP.NET Core. Open `OnlyRetroRobloxHere.sln` and build. The output goes to `OnlyRetroRobloxHere/bin`.
- Master server: the .NET 8 SDK. Run `dotnet publish -c Release` in `OnlyRetroRobloxHere.MasterServer/`.
- Pushing a `v*` tag builds both on GitHub Actions and attaches them to a release.

## Credits

- **Matt**: the original creator of Only Retro Roblox Here, who did the vast majority of the work.
- **[@soundseraph](https://github.com/soundseraph)** and the ORRH-ng project: the continuation of ORRH 1.2.0.1 that this is based on.
- tommy: the patch that enables UGC hats.

This project is a fan project. It is not affiliated with, endorsed by, or connected to Roblox Corporation, and it ships no Roblox clients.
