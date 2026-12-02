# ComputerRoom.Agent — Remote Hercules Sidecar Architecture

## Purpose
`ComputerRoom.Agent` is a lightweight, self-contained companion daemon that runs alongside Hercules on a **remote Linux or Windows host**. It bridges the gap between the Unity 3D Computer Room client and a remote Hercules filesystem **without requiring SMB/NFS mounts or `SHCMDOPT ENABLE` in Hercules**.

## Key Capabilities
1. **Sandboxed Directory Browsing**: Browse subdirectories under configured roots (`tapes`, `cards`, `punch`, `printouts`, `dasd`) with strict path-jail validation (no `..` traversal outside configured roots).
2. **Binary File Transfer (Upload & Download)**:
   - Stream `.aws` / `.het` tape images, `.jcl` / EBCDIC card decks, `.pch` punch files, and `.cckd` DASD images directly over HTTP.
   - **Overwrite protection by default** (`overwrite=false` returns `409 Conflict` if the target file already exists).
   - Returns `SHA-256` hash + byte count on upload for integrity verification.
3. **Live Printout & Punch Tailing**:
   - Byte-offset incremental reads (`GET /api/v1/files/printouts/tail?path=prt00e.txt&offset=12345`) so remote 1403 greenbar animation, impact audio, and per-job PDF spool capture work identically to local Hercules.
4. **Safe Media Creation (Future Phase)**:
   - Optional endpoints to create brand-new `.aws` tapes (pure C# VOL1/HDR1 writer or `hetinit`), new `.jcl` decks, and new punch output files directly on the remote host without opening Hercules's `sh` shell.

## Security Model
- **Bearer Token Auth**: Every `/api/v1/*` endpoint (except `/api/v1/health`) requires `Authorization: Bearer <token>`.
- **Path-Jail Sandboxing**: Every root (`tapes`, `cards`, `punch`, `printouts`, `dasd`) is explicitly mapped in `agent.config.json`. Requests are resolved via `Path.GetFullPath()` and rejected with `403 Forbidden` if they leave the root directory.
- **No Arbitrary Command Execution**: The sidecar never exposes a generic shell endpoint.
- **TLS / Reverse Proxy**: Bind to `127.0.0.1` behind SSH tunnel / WireGuard / Tailscale / Nginx, or bind to LAN IP with HTTPS certificate.

## REST API v1 Endpoints
| Method | Endpoint | Purpose |
|---|---|---|
| `GET` | `/api/v1/health` | Unauthenticated liveness probe (`200 OK`) |
| `GET` | `/api/v1/info` | Host OS, machine name, agent version, enabled roots |
| `GET` | `/api/v1/files/{root}?subpath=` | List subdirectories and files in `{root}/{subpath}` |
| `GET` | `/api/v1/files/{root}/download?path=` | Binary streaming download of a file |
| `PUT` | `/api/v1/files/{root}/upload?path=&overwrite=false` | Binary streaming upload (default refuses overwrite with `409`) |
| `GET` | `/api/v1/files/{root}/tail?path=&offset=0&maxBytes=65536` | Incremental byte-offset tail for live printouts/punches |
| `POST` | `/api/v1/files/{root}/mkdir?path=` | Create a subdirectory inside `{root}` |

## Deployment (Linux & Windows)
- **Single-File Cross-Platform Binaries** (built from `Sidecar/ComputerRoom.Agent/build-sidecar.ps1`):
  - `win-x64` (`ComputerRoom.Agent.exe`) — runs interactively or as a Windows Service (`deploy/install-windows-service.ps1`).
  - `linux-x64` / `linux-arm64` (`ComputerRoom.Agent`) — runs interactively or via `systemd` (`deploy/computerroom-agent.service`).

## Planned Unity Client Integration (Future Phase)
- Optional `SidecarBaseUrl` and `SidecarApiToken` fields in `RoomConfig` (per remote profile).
- When configured and reachable, `TapeLibraryService`, `CardDeckService`, and `PrinterSpoolService` automatically use the sidecar API for remote browsing, binary upload/download, and live printout tailing — falling back cleanly to the existing Remote Path Prefix / `sockdev` / manual-copy workflow when no sidecar is present.
