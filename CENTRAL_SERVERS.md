# Central servers for ORRH (master server + server browser + VPS hosting)

This patch completes the master server and server browser that ORRH already had placeholders for: a hidden "Open Server Browser" button and a collapsed "Master Server Configuration" box. It adds three things:

1. **`OnlyRetroRobloxHere.MasterServer`**: a small web service that keeps a list of servers that are online. It runs on Linux or Windows.
2. **Launcher changes**:
   - The Host page can list your server on a master server and keep it listed while the server is running.
   - The Play page has a working **Server Browser**. Double-click a server to join it. The browser switches to the right client automatically, and servers that use auth open the key prompt.
   - A **headless dedicated mode** (`--dedicated`) runs a server on a VPS with no launcher window. It turns 3D rendering off, restarts the server if it crashes, and keeps it listed.
3. **Web server change**: the hosted server writes its live player list to a file, so the browser can show player counts and names (hover over a server to see names).

ORRH still has no central accounts and needs no central infrastructure. Anyone can run a master server, and servers that aren't listed work exactly as before.

---

## 1. Run a master server

Anywhere that has the .NET 8 runtime works: a $4 Linux VPS, the same Windows VPS that hosts your game server, or your own PC.

```bash
# Linux, from the prebuilt folder
dotnet OnlyRetroRobloxHere.MasterServer.dll --urls http://0.0.0.0:5000

# or Docker (build from the OnlyRetroRobloxHere.MasterServer folder)
docker build -t orrh-master .
docker run -d --restart unless-stopped -p 5000:5000 -e Master__HostPassword=changeme orrh-master
```

Open **TCP 5000** in the VPS firewall. Then visit `http://YOUR_VPS_IP:5000/`. That page lists the live servers and refreshes itself, so you can share it with people who aren't in the launcher.

To keep it running on Linux, use `orrh-master.service` (systemd). To keep it running on Windows, use `nssm install orrh-master "C:\Program Files\dotnet\dotnet.exe" OnlyRetroRobloxHere.MasterServer.dll`.

Settings go in `appsettings.json`, or in environment variables such as `Master__HostPassword=...`:

| Setting | Default | What it does |
|---|---|---|
| `HostPassword` | empty | If set, only hosts that know it can list servers. Anyone can still browse. |
| `AllowAddressOverride` | true | Lets hosts advertise a different IP (needed for Playit/tunnels). |
| `ServerTtlSeconds` | 60 | A server drops off the list this long after its last heartbeat. |
| `MaxServersPerIp` / `MaxServers` | 10 / 500 | Limits against spam. |
| `TrustForwardedHeaders` | false | Turn on only behind nginx, Caddy or Cloudflare. |
| `Title` | ORRH Server Browser | Heading on the web page. |

API: `GET /v1/servers`, `POST /v1/servers/heartbeat`, `POST /v1/servers/unregister`, `GET /v1/info`, `GET /health`.

## 2. Host the game server on a Windows VPS

ORRH's clients are Windows programs, so the game server itself needs a **Windows** VPS. The master server can stay on a cheap Linux box.

1. Install the patched ORRH build. Also install the **.NET 6 Desktop Runtime x64**, the **ASP.NET Core Runtime 6 x64**, and the VC++ 2005/2008 redists from `redist/`.
2. Open the game port in **both** Windows Firewall and your VPS provider's firewall:
   ```bat
   netsh advfirewall firewall add rule name="ORRH game" dir=in action=allow protocol=UDP localport=53640
   rem only if you use --auth:
   netsh advfirewall firewall add rule name="ORRH auth" dir=in action=allow protocol=TCP localport=53640
   ```
3. Start the server. You can copy `start-dedicated.example.bat` and edit it:
   ```bat
   OnlyRetroRobloxHere.exe --dedicated --client 2010M --map "Crossroads.rbxl" --port 53640 ^
     --name "m;lk's 24/7 Crossroads" --master 203.0.113.5:5000 --master-password changeme
   ```
   A console window opens and shows its status. Press Ctrl+C to stop the server and take it off the list.

**Keep it running after you disconnect.** Roblox clients need a signed-in desktop, so a Windows service won't work. Do this instead:
- Use RDP and **disconnect**, don't sign out, or the server stops.
- For start-up after a reboot, turn on auto sign-in (Sysinternals *Autologon*). Then add a Task Scheduler task with trigger **"At log on"** that runs your `.bat` file.

### `--dedicated` options

| Option | Meaning |
|---|---|
| `--client <name>` | **Required.** Client folder, e.g. `2010M` |
| `--map <path>` | **Required.** Path relative to the maps folder |
| `--port <n>` | UDP port (default 53640) |
| `--name <text>` | Name shown in the server browser |
| `--master <addr>` / `--master-password <pw>` | Master server to list on (defaults to the launcher's settings) |
| `--no-list` | Don't list the server |
| `--public-ip <addr>` / `--public-port <n>` | Advertise a different address, for tunnels or domain names |
| `--max-players <n>` | Max players shown in the browser |
| `--auth` | ORRH key authorization |
| `--autosave` | Auto save |
| `--render` | Keep 3D rendering on (it's off by default because most VPSes have no GPU) |
| `--hidden` | Hide the Roblox server window |
| `--no-restart` | Don't restart on crash or close. Without this, the launcher gives up after 5 crashes in a row within 30s each. |

Exit codes: 0 = stopped normally, 2 = bad arguments, 3 = port busy, 4 = the server failed to launch, 5 = crash loop.

## 3. Host from the launcher (home PC)

On the **Host** page, fill in **Master Server Address**, plus the password and server name if you want them. Make sure "List my server on the master server" is ticked, then press Host. The Status line shows `Listed as IP:port`. If Display IP is empty, ORRH advertises your public IPv4, because old clients can't connect over IPv6. If you use Playit, put the tunnel address in **Display IP / Display Port**. The server is removed from the list when it closes or when you close the launcher.

## 4. Joining

On the **Play** page, click **Open Server Browser**. Enter the master server address once (it's saved), then press Refresh. Servers that use a client you don't have are greyed out.

---

## Limitations

- Use one dedicated server per Windows user account. ORRH keeps its settings (including the selected map) in `%LocalAppData%`, so two servers started at the same moment by the same user could pick up each other's map. To host several, run each one under its own Windows user.
- The master server keeps its list in memory. After it restarts, hosts register again within about 15 seconds.
- Player counts need the patched `OnlyRetroRobloxHere.WebServer`. With an older one, the count shows `?`.

## Building

- Launcher and web server: Visual Studio 2022 with the .NET 6 SDK, as before.
- Master server: the .NET 8 SDK. Run `dotnet publish -c Release` in `OnlyRetroRobloxHere.MasterServer`. It's kept out of the `.sln` so the launcher still builds on a machine with only .NET 6 installed.
