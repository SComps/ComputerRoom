# ComputerRoom.Agent — Remote Hercules Sidecar

> **SECURITY NOTICE & DISCLAIMER OF LIABILITY**
>
> `ComputerRoom.Agent` is an optional network service provided **"AS IS"**, without warranty of any kind. **You are solely responsible for securing your host system, network, firewall rules, and Hercules environment.** The authors and contributors of IBM Mainframe Computer Room assume **no responsibility or liability** for unauthorized access, data loss, data corruption, system compromise, or any damages resulting from running this software.
>
> **Mandatory Hardening Checklist Before Running:**
> 1. **Run under a dedicated, least-privilege OS account** (never `root` on Linux, never `Administrator` or `SYSTEM` on Windows). Grant that user account filesystem permissions **only** to the specific `tape/`, `jcl/`, `pch/`, and `prt/` directories it needs — and **no** access to `dasd/`, system files, or other users' data.
> 2. **Restrict `AllowedClientIps`** in `agent.config.json` to the exact IP address(es) of your game machine(s) (defaults to loopback `127.0.0.1` / `::1`).
> 3. **Set a strong random `ApiToken`** (at least 32 random characters). The agent fails closed (`503`) if left unset or using the placeholder.
> 4. **Never expose this port directly to the public internet.** Keep it on a trusted LAN, WireGuard/Tailscale VPN, or SSH tunnel (`ssh -L 8039:127.0.0.1:8039 ...`).
> 5. **Never point the agent at DASD directories.** Live mainframe DASD images must never be copied or backed up out from under a running Hercules instance; the agent intentionally blocks `dasd` roots and DASD extensions.

## Quick Setup
1. Copy `agent.config.example.json` to `agent.config.json`.
2. Set `BindAddress`, `Port` (default `8039`), a strong random `ApiToken`, `AllowedClientIps`, and the exact paths under `Roots` (`tapes`, `cards`, `punch`, `printouts`).
3. Ensure the dedicated service account owns or has read/write access **only** to `tapes`, `cards`, and `punch`, and **read-only** access to `printouts`.
4. Start the agent:
   - **Linux**: Edit `computerroom-agent.service` (set `User=` / `Group=` to your restricted service user) and install under `/etc/systemd/system/`.
   - **Windows**: Run `ComputerRoom.Agent.exe agent.config.json` under a restricted standard user account, or configure the Windows Service (`install-windows-service.ps1`) to log on as a dedicated low-privilege local user account rather than `LocalSystem`.
   - CLI overrides: `--config <path>`, `--bind <ip>`, `--port <port>`.
