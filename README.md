This is a game taking the property trading concepts of Monopoly by Hasbro and the multiverse time travel concepts of 5D Chess with Multiverse Time Travel by Thunkspace, and combines them into one strange amalgamation. It is an independent project, not made with or endorsed by either Hasbro or Thunkspace.

**Setup Instructions**

*Prerequisites*

This game is currently a Windows WPF desktop app targeting `net10.0-windows`, so use Windows 10/11.

Install these first:

- **Git for Windows**: used to download and update the code from GitHub. Download from [gitforwindows.org](https://gitforwindows.org/) or install with `winget`.
- **.NET 10 SDK**: used to build and run the game from source. This must be the **SDK**, not just the Runtime. The SDK includes the runtime plus the build tools. Download from the official [.NET 10 download page](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).

Quick install with PowerShell:

```powershell
winget install --id Git.Git -e
winget install --id Microsoft.DotNet.SDK.10 -e
```


*Downloading*

Go to the correct directory, replacing $env:USERPROFILE with yours:

```powershell
cd $env:USERPROFILE\source\repos
```

If that doesn't exist yet, make it with inside $env:USERPROFILE:

```powershell
mkdir source
cd source
mkdir repos
cd repos
```

Enter these in powershell to clone the repository:

```powershell
git clone https://github.com/spacefun101/Monopoly5D.git
cd Monopoly5D
```

If the folder already exists and you just want the latest version:

```powershell
cd $env:USERPROFILE\source\repos\Monopoly5D
git pull
```


*Build and Run*

From the repository folder:

```powershell
dotnet restore .\Monopoly5D.slnx
dotnet build .\Monopoly5D.slnx
dotnet run --project .\Monopoly5D\Monopoly5D.csproj
```


*Online Multiplayer*

Host:
1. Open the game.
2. Click Start Online Game.
3. Set up players and rules.
4. Share the room code with other players.
5. Press Start Game once everyone is ready.

Guest:
1. Open the game.
2. Click Join Online Game.
3. Enter the room code.
4. Join the lobby.
5. Wait for the host to start.

There is likely a limit to the amount of online games that can occur at once. If this is reached, I might upgrade the server.


*LAN Multiplayer*

Host:
1. Set Online server mode to LAN / Local.
2. Click Start Online Game.
3. If Windows Firewall asks, allow access on private networks.
4. Share the room code.

Guest:
1. Set Online server mode to LAN / Local.
2. Click Join Online Game.
3. Enter the room code.


*Custom Tunnel Multiplayer*

Recommended public URL: https://play.trading5d.com

For a custom server:
1. Open Settings.
2. Set Online server mode to Custom Server.
3. Enter the base URL only, such as: https://play.trading5d.com

Do not include /multiplayer; the app adds that automatically.

If hosting through Cloudflare Tunnel, the tunnel should forward the public URL to the local game server, usually: http://127.0.0.1:5055

The host machine must keep the game open while players are connected.


*Saving and Rejoining*

Only the host saves the game.

Use Settings -> Save Game or Settings -> Save As while playing as host to save to one of 8 save slots.

Guests do not save the authoritative game state.

Use Join Existing Game when reconnecting to a game that has already started.

This is for:
1. Rejoining after disconnecting.
2. Rejoining a game the host loaded from a save.
3. Reclaiming a player slot after the host marks it abandoned.

The host must have the game open and online for others to rejoin.

The host can use Settings -> Manage Players to kick and reassign players during the game.


*Troubleshooting*

If dotnet build says Monopoly5D.exe is being used by another process, close every running game window or end Monopoly5D.exe in Task Manager.

If guests cannot join on LAN, make sure everyone is on the same network, Windows Firewall allows the app, and the host is using LAN / Local mode.

If guests cannot join through the public server, make sure the host is also using Public Server mode and the server/tunnel is running.

If a room code does not work, verify that the host has not closed the lobby or started a different game with a new code.



**Final Notes**

Please report any bugs and issues here. Also join the discord at https://discord.gg/M6mScPYKDB to speak to developers, contribute, report issues, and find people to play with. I hope you enjoy.
