# ComputerRoom.Agent — Remote Hercules Sidecar Architecture

> **SECURITY NOTICE & DISCLAIMER OF LIABILITY**
>
> `ComputerRoom.Agent` is an optional network service provided **"AS IS"**, without warranty of any kind. **The end user is solely responsible for securing their host operating system, network perimeter, firewall rules, and Hercules environment.** The authors and contributors assume **no responsibility or liability** for unauthorized access, data loss, data corruption, or any damages resulting from deploying or operating this sidecar.
>
> **Least-Privilege Requirement**: Always run `ComputerRoom.Agent` under a **dedicated, unprivileged OS account** (never `root`, `Administrator`, or `SYSTEM`) whose filesystem permissions are strictly limited to the specific `tape/`, `jcl/`, `pch/`, and `prt/` directories required — with **no** read or write access to `dasd/` or the rest of the host filesystem. Never expose the sidecar port directly to the public internet; use a trusted LAN, VPN (WireGuard/Tailscale), or SSH tunnel.

## Purpose
`ComputerRoom.Agent` is a lightweight, self-contained companion daemon that runs alongside Hercules on a **remote Linux or Windows host**. It bridges the gap between the Unity 3D Computer Room client and a remote Hercules filesystem **without requiring SMB/NFS mounts or `SHCMDOPT ENABLE` in Hercules**.

## Key Capabilities
1. **Sandboxed Directory Browsing**: Browse subdirectories under strictly authorized roots (`tapes`, `cards`, `punch`, `printouts` only — **DASD is explicitly forbidden** because live mainframe DASD must never be backed up or transferred while running).
2. **Binary File Transfer & Tape Backup (Upload & Download)**:
   - Stream `.aws` / `.het` tape images (including backing up tapes), `.jcl` / EBCDIC card decks, `.pch` punch files, and printouts over HTTP.
   - **Per-root file extension allowlist** (`.aws`/`.het` for tapes, `.jcl`/`.txt`/`.crd`/etc. for cards, `.pch`/`.txt`/etc. for punch, `.txt`/`.prt`/`.log`/`.out`/`.pdf` for printouts).
   - **Overwrite protection by default** (`overwrite=false` returns `409 Conflict` if the target file already exists).
   - Returns `SHA-256` hash + byte count on upload for integrity verification.
3. **Live Printout & Punch Tailing**:
   - Byte-offset incremental reads (`GET /api/v1/files/printouts/tail?path=prt00e.txt&offset=12345`) so remote 1403 greenbar animation, impact audio, and per-job PDF spool capture work identically to local Hercules.

## Security Model
- **Strict IP Allowlist (`AllowedClientIps`)**: Defaults to `["127.0.0.1", "::1"]` and supports exact IPv4/IPv6 addresses and CIDR subnets (e.g. `"192.168.1.42"`, `"192.168.1.0/24"`). Unauthorized IPs are rejected (`403`) before handshake.
- **Ephemeral ECDH P-256 + HKDF-SHA256 Handshake + Chunked AES-256-CBC/HMAC-SHA256 (`CRENC1`)**:
  1. `POST /api/v1/handshake/init` (requires `X-CR-Client: ComputerRoom/...`) exchanges ephemeral ECDH P-256 public keys (`0x04 || X || Y`) and nonces (15-second TTL).
  2. Both sides derive independent 256-bit `macKey` and `encKey` via HKDF-SHA256 over `ecdhSharedSecret || ApiToken || clientNonce || serverNonce` — **neither `ApiToken` nor the derived keys ever traverse the network**.
  3. `POST /api/v1/handshake/verify` mutually authenticates the full transcript (client proof + server proof, preventing MITM) and creates an IP-bound ephemeral session.
  4. Every request carries `X-CR-Session`, `X-CR-Timestamp`, `X-CR-Nonce`, and `X-CR-Signature` (`±30s` replay window + nonce cache).
  5. File uploads and downloads stream in authenticated 64 KiB `CRENC1` chunks (`AES-256-CBC` + Encrypt-then-MAC `HMAC-SHA256` per chunk + authenticated EOF tag) with forward secrecy.
  6. **Brute-Force Lockout**: 5 failed handshake attempts from an IP triggers a 5-minute `429` lockout.
- **Fail-Closed Auth & Safe Defaults**: Defaults to `127.0.0.1:8039` and returns `503` if `ApiToken` is unset, `< 16` chars, or left as placeholder.
- **Authorized Roots Only (No DASD)**: Only `tapes`, `cards`, `punch`, and `printouts` are accepted; `dasd` and any arbitrary root names are dropped on config load and rejected with `403 Forbidden`. `printouts` is strictly read/tail-only.
- **Path-Jail & Symlink Defense**: Rejects absolute paths, `..` traversal, null bytes, and symbolic links / reparse points (`AllowSymlinks: false` by default, so tricks like `evil.aws -> /etc/passwd` are always blocked with `403 Forbidden`).
- **No Arbitrary Command Execution**: The sidecar never exposes a generic shell endpoint.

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
