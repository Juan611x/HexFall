# Building and testing the game

This page covers the WebGL build and, near the end, the [Windows dedicated server and client](#windows-dedicated-server-and-client) builds used for the local-network match test. The sections up to "Alternative: from the editor" are about WebGL.

## Prerequisites

- Unity `6000.5.3f1` with the **WebGL Build Support** module (Unity Hub).
- Python 3 (local server only), Windows PowerShell 5.1+.
- The Unity editor **closed** for this project (batch mode needs exclusive access).

## Build

From the repo root:

```powershell
powershell -File tools/build.ps1 -Target WebGL            # output: game/Builds/WebGL
powershell -File tools/build.ps1 -Target WebGL -OutputPath Builds/Custom
powershell -File tools/build.ps1 -Target LinuxServer -DryRun   # print the Unity command line, do not build
```

- `-Target` is one of `WebGL`, `LinuxServer`, `WindowsServer`, `WindowsClient` (the last three are described [below](#windows-dedicated-server-and-client)). `-DryRun` prints the Unity command line and exits 0 without launching Unity.
- The WebGL build takes about 6 minutes. The log is `game/Builds/<target>_build.log` (`webgl_build.log`, `linux_server_build.log`, `windows_server_build.log`, `windows_client_build.log`).
- The script prints one result line and exits with Unity's exit code (0 = success):
  `HEXFALL_BUILD_RESULT Succeeded errors=0 size=<bytes> output=<path>`
- Scenes come from **File > Build Profiles** (enabled scenes only).
- Set `UNITY_EDITOR` to a `Unity.exe` path if the editor is not in the default Hub location.

Output layout (git-ignored):

```
game/Builds/WebGL/
  index.html        custom template (Assets/WebGLTemplates/HexFall)
  Build/            *.wasm.br, *.data.br, *.framework.js.br, *.loader.js
```

## Serve locally

```powershell
python tools/serve_webgl.py            # http://127.0.0.1:8765/
python tools/serve_webgl.py --dir game/Builds/WebGL --port 9000
```

Why not a plain static server: Unity emits Brotli files (`.br`). Browsers need
`Content-Encoding: br` plus the real MIME type, or loading fails. The script sets:

| File | Content-Type |
|------|--------------|
| `*.wasm.br` | `application/wasm` |
| `*.framework.js.br` | `application/javascript` |
| `*.data.br` | `application/octet-stream` |

It also disables caching and binds to `127.0.0.1` only.

## Expected behavior

- **FSR warning (benign):** the browser console shows
  `Shader 'Hidden/Universal Render Pipeline/Edge Adaptive Spatial Upsampling' is not supported (in 'Blit FSR Upscaling')`.
  URP builds every post-process pass, and EASU needs Shader Model 4.5, which WebGL 2 lacks.
  Only the FSR pass disables itself. The project uses Nearest-Neighbor upscaling at render
  scale 0.5, so FSR is never used. Do not switch to FSR for web.
- **Audio starts after the first click/tap.** Browsers block audio before a user gesture
  (see [AUDIO.md](AUDIO.md)).

## Build side effects

A batch build re-serializes tracked files and creates a folder. **Do not commit them.**
After a build, restore (a batch EditMode test run was observed not to touch them):

```bash
git restore game/Assets/Settings game/ProjectSettings/ProjectSettings.asset
rm -rf game/Data
```

Touched: `Assets/Settings/*_RPAsset.asset`, `UniversalRenderPipelineGlobalSettings.asset`,
`DefaultVolumeProfile.asset`, `ProjectSettings/ProjectSettings.asset`, and `game/Data/Plugins`
(Burst libraries).

## Production hosting

Static hosting (for example S3 + CloudFront) must serve the same metadata as the local server:
`Content-Encoding: br` and the MIME types above on the `.br` files. Without them the
game does not load.

## Alternative: from the editor

- Menu **HexFall > Build > WebGL** builds to `Builds/WebGL` using the same code path.
- Or **File > Build Profiles > WebGL > Build And Run**, which serves the build with Unity's
  own local server (not yet tried on this project).

## Windows dedicated server and client

Two more builds support the local-network test (a WebGL page served over HTTPS cannot open a plain `ws://` connection to a LAN server, so both PCs use the Windows client):

| Build | Output | Entry scene |
|-------|--------|-------------|
| Dedicated server (Windows) | `game/Builds/Server/HexFallServer.exe` | `MatchServer` |
| Client (Windows 64-bit player) | `game/Builds/WindowsClient/HexFall.exe` | `MainMenu` |

Both outputs are git-ignored (`/game/[Bb]uilds/`).

### Prerequisites

- Unity `6000.5.3f1` with the **Windows Build Support** and **Windows Dedicated Server Build Support** modules (Unity Hub). Both are installed in the development editor.
- The **Linux** dedicated server build (the container image for AWS Fargate) requires the **Linux Dedicated Server Build Support** module, which is not installed yet. Without it the Linux build fails at once with a `HEXFALL_BUILD_RESULT Failed` line that names the missing module; add it in Unity Hub (Installs > Add modules).
- The first build for a platform switches the editor's active build target and reimports assets, which can take several minutes. Switch back to WebGL afterwards if you keep working on the web build.

### Build from the editor

- **HexFall > Build > Windows Dedicated Server**
- **HexFall > Build > Linux Dedicated Server** (output `game/Builds/LinuxServer/HexFallServer.x86_64`, same scene rules as the Windows server)
- **HexFall > Build > Windows Client**

Both use the enabled scenes of **File > Build Profiles** and only reorder them inside the build call (the project's scene order is not modified): the server puts `Assets/_Project/Scenes/MatchServer.unity` first and fails with a clear error if that scene is not enabled; the client puts `MainMenu` first. Both builds keep all enabled scenes: Netcode for GameObjects (NGO) identifies scenes by a hash of their path and resolves it against the scenes of the local build, so the player needs `MatchServer` and `NetworkSandbox` in its list.

Each build logs one result line in the editor console:
`HEXFALL_BUILD_RESULT Succeeded errors=0 size=<bytes> output=<path>`

### Build in batch mode

Close the editor first (batch mode needs exclusive access to the project). From the repo root:

```powershell
powershell -File tools/build.ps1 -Target WindowsServer   # game/Builds/Server/HexFallServer.exe
powershell -File tools/build.ps1 -Target WindowsClient   # game/Builds/WindowsClient/HexFall.exe
powershell -File tools/build.ps1 -Target LinuxServer     # game/Builds/LinuxServer/HexFallServer.x86_64
```

Add `-OutputPath <path>` to change the output file (passed to Unity as `-buildOutput`). The script maps each target to its entry point and Unity arguments (`-buildTarget Win64` or `Linux64`, and `-standaloneBuildSubtarget Server` for the dedicated servers, `Player` for the client); `-DryRun` shows them. Each target writes its own log under `game/Builds/`. The editor exits with 0 on success and 1 otherwise, and the script returns that code. (The batch-mode builds are not run yet: the editor was open while this script was written, so only `-DryRun` was verified; the builds were verified from the editor menu code path.)

### Container image (Linux server)

`server/Dockerfile` packages `game/Builds/LinuxServer` as a Debian-slim image that runs `HexFallServer.x86_64 -port 7777 -wsPath /match -logFile -` as a non-root user. `tools/publish_server_image.py` builds and pushes it to ECR; see [DEPLOY.md, Match server](DEPLOY.md#match-server-layer-2). A successful `-Target LinuxServer` build also writes `build-commit.txt` (the HEAD commit, plus a `dirty` line when the tree had uncommitted changes when the build started) next to the binary; the publish script refuses a build whose stamp is missing, differs from HEAD or says `dirty` (unless `--allow-dirty`), so commit first and rebuild.

### Run the server

```powershell
game\Builds\Server\HexFallServer.exe -port 7777 -logFile server.log
game\Builds\Server\HexFallServer.exe -port 7777 -listen 0.0.0.0 -logFile -   # log to the console
```

- A dedicated server build always runs as the match server (`UNITY_SERVER`), so `-server` is not needed. It is also headless, so `-batchmode -nographics` are not needed (Unity prints `Unknown arg: -batchmode` if you pass them; harmless).
- `-server` matters only for a regular (non-server) player build. There, a headless batch-mode run is also treated as the server.
- `-port` defaults to `7777` and `-listen` to `0.0.0.0` (all interfaces). `-listen` accepts a full dotted IPv4 address or an IPv6 literal.
- `-wsPath <path>` (default `/`) is the URL path the server accepts WebSocket connections on, for example `-wsPath /match` behind a load balancer that routes `/match*`. The server matches the path **exactly** and answers anything else with 404, so it must equal the path the client asks for (`matchServer.path` in the client's `config.json`). A value that does not start with `/` or contains spaces, `?` or `#` is ignored with a warning and `/` is used.
- The log contains `[Server] Listening on 0.0.0.0:7777 (WebSockets)` once the server is ready. If the port cannot be bound the process exits with a non-zero code.
- The server boots into the `MatchServer` waiting scene and moves everyone into the arena when two players have connected.

**Windows firewall:** the first run opens a Windows Defender Firewall prompt; allow `HexFallServer.exe` on **private networks**, or create a rule for inbound TCP on the chosen port. Without it, other PCs cannot connect.

### Configure the client

The Windows client reads `config.json` from the folder of `HexFall.exe` (see [DEPLOY.md](DEPLOY.md#4-publish)). The file is optional and the build does not create it: create it by hand next to the exe and do not commit it. For the LAN test, point `matchServer` at the server PC:

```json
{
  "matchServer": { "address": "192.168.1.20", "port": 7777 }
}
```

- `address` is the LAN IP of the PC running the server (`ipconfig`), `port` the value passed to `-port`.
- Optional `secure` (default `false`) connects over `wss://` instead of `ws://`, and `path` (default `/`) is the WebSocket URL path; use them for a server behind TLS (see [DEPLOY.md](DEPLOY.md#4-publish)). `address` may then be a host name, and the certificate is checked against it. A `path` that does not start with `/` (or has spaces, `?` or `#`) falls back to `/`.
- Without the file (or without the `matchServer` section) the client uses `127.0.0.1:7777`, which works for a server on the same PC.
- The other fields (`environment`, `region`, `apiBaseUrl`, `realtimeUrl`, `cognito.userPoolId`, `cognito.clientId`) are optional; without Cognito values the client uses the in-memory fake accounts.
- `Builds/` is git-ignored, so a `config.json` inside `game/Builds/WindowsClient/` stays out of git; the copy in the `game/` project folder (used by the Editor) is git-ignored as well.
