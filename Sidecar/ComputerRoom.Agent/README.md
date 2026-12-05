# ComputerRoom.Agent — Installation, Setup & Usage Guide

`ComputerRoom.Agent` is a lightweight, self-contained `.NET 10` remote sidecar service that runs on the machine hosting **Hercules** (Windows x64, Linux x64, or Linux ARM64 such as Raspberry Pi / DietPi). It lets **IBM Mainframe Computer Room** securely browse, upload, create, and tail files on a remote Hercules host without needing SMB/NFS network shares.

All session traffic after handshake uses **RFC 7748 X25519 (Curve25519) ECDH + HKDF-SHA256** mutual authentication, replay-proof per-request HMAC headers, and chunked **AES-256-CBC Encrypt-then-MAC (`CRENC1`)** payload encryption.

---

> ## SECURITY NOTICE & DISCLAIMER OF LIABILITY
>
> `ComputerRoom.Agent` is an optional network service provided **"AS IS"**, without warranty of any kind. **You are solely responsible for securing your host system, network, firewall rules, and Hercules environment.** The authors and contributors of IBM Mainframe Computer Room assume **no responsibility or liability** for unauthorized access, data loss, data corruption, system compromise, or any damages resulting from running this software.
>
> **Mandatory Hardening Checklist Before Running:**
> 1. **Run under a dedicated, least-privilege OS account** (never `root` on Linux, never `Administrator` or `SYSTEM` on Windows). Grant that user account filesystem permissions **only** to the specific `tapes`, `cards`, `punch`, and `printouts` directories it needs — and **no** access to `dasd/`, system files, or other users' data.
> 2. **Restrict `AllowedClientIps`** in `agent.config.json` to the exact IP address(es) or CIDR subnet(s) of your Computer Room machine(s) (defaults to loopback `127.0.0.1` / `::1`).
> 3. **Set a strong random `ApiToken`** (minimum 16 characters; 32+ random characters recommended). The agent fails closed (`503 Service Unavailable`) if left unset or using the placeholder.
> 4. **Never expose port `8039` directly to the public internet.** Keep it on a trusted LAN, WireGuard/Tailscale VPN, or SSH tunnel (`ssh -L 8039:127.0.0.1:8039 ...`).
> 5. **Never point the agent at DASD directories.** Live mainframe DASD images must never be copied or backed up out from under a running Hercules instance; the agent intentionally forbids `dasd` roots and DASD file extensions.

---

## 1. What the Agent Supports (and What It Blocks)

| Root Key | Mainframe Devices | Access Mode | Allowed Extensions |
| :--- | :--- | :--- | :--- |
| `tapes` | 3420 Tape Drives, 3494 Tape Library | List, Browse Subdirs, Upload, Create | `.aws`, `.het`, `.tdf`, `.oma`, `.gz`, `.bz2`, `.zip` |
| `cards` | 3505 / 2540 Card Reader (file-based) | List, Browse Subdirs, Upload, Create | `.jcl`, `.txt`, `.crd`, `.card`, `.deck`, `.dat`, `.ebcdic`, `.bin` |
| `punch` | 3525 / 2540 Card Punch | List, Browse Subdirs, Read, Download, Create | `.pch`, `.pun`, `.txt`, `.jcl`, `.crd`, `.dat`, `.out` |
| `printouts` | 1403, 3211, 3287 Printers | **Read-Only** (List, Live Tail, Download) | `.txt`, `.prt`, `.lst`, `.out`, `.log`, `.pdf`, `.pcl` |
| `dasd` | *(Intentionally Blocked)* | **Forbidden** | Blocked by design |

- **No symlinks / reparse points** (`AllowSymlinks: false` by default) and strict root-clamped path traversal protection.
- **Brute-force protection**: 5 failed auth attempts from an IP triggers an automatic temporary lockout (`429 Too Many Requests`).

---

## 2. Package Contents & Choosing Your Architecture

The unified release archive `ComputerRoom-Agent-<version>.zip` contains all three self-contained builds (no `.NET` runtime installation required on the target machine):

```text
ComputerRoom-Agent-<version>.zip
├── README.md                      (this guide)
├── agent.config.example.json      (configuration template)
├── win-x64/
│   ├── ComputerRoom.Agent.exe
│   └── install-windows-service.ps1
├── linux-x64/
│   ├── ComputerRoom.Agent
│   └── computerroom-agent.service
└── linux-arm64/
    ├── ComputerRoom.Agent
    └── computerroom-agent.service
```

> **Note:** On Windows and Linux x64 installs of IBM Mainframe Computer Room, a local copy of the matching-architecture agent is also bundled quietly inside the app's `agent/` subfolder.

### How to Check Your Linux Architecture
Run on your Hercules host:
```bash
uname -m
```
- `x86_64` → use **`linux-x64/`**
- `aarch64` or `arm64` (Raspberry Pi 3/4/5 64-bit, DietPi ARM64, Orange Pi, ARM servers) → use **`linux-arm64/`**

---

## 3. Configuration (`agent.config.json`)

Copy `agent.config.example.json` to `agent.config.json` and edit it for your host:

```json
{
  "BindAddress": "192.168.1.10",
  "Port": 8039,
  "ApiToken": "REPLACE-WITH-YOUR-GENERATED-RANDOM-TOKEN",
  "AllowedClientIps": [
    "127.0.0.1",
    "::1",
    "192.168.1.50"
  ],
  "MaxUploadBytes": 536870912,
  "AllowSymlinks": false,
  "Roots": {
    "tapes": "/opt/hercules/tape",
    "cards": "/opt/hercules/jcl",
    "punch": "/opt/hercules/pch",
    "printouts": "/opt/hercules/prt"
  }
}
```

### Configuration Fields
- **`BindAddress`**:
  - Use `"127.0.0.1"` if you will connect exclusively over an SSH tunnel.
  - Use your Hercules host's LAN IP (e.g. `"192.168.1.10"`) or `"0.0.0.0"` if connecting directly over a trusted LAN/VPN.
- **`Port`**: Default `8039` (Hercules HTTP is typically `8038`).
- **`ApiToken`**: Shared secret (minimum 16 chars; generate 48 hex chars).
  - **Linux**: `openssl rand -hex 24`
  - **Windows (PowerShell)**: `-join ((1..24) | ForEach-Object { '{0:x2}' -f (Get-Random -Max 256) })`
- **`AllowedClientIps`**: List of allowed client IPv4/IPv6 addresses or CIDR ranges (e.g. `"192.168.1.50"` or `"192.168.1.0/24"`).
- **`MaxUploadBytes`**: Maximum single file upload size in bytes (default `536870912` = 512 MB).
- **`AllowSymlinks`**: Keep `false` to prevent symlink escapes.
- **`Roots`**: Exact host filesystem directories for `tapes`, `cards`, `punch`, and `printouts`. Any root you don't use can be omitted or left empty.

### CLI Overrides
You can override config values on the command line:
```text
ComputerRoom.Agent [--config <path>] [--bind <ip>] [--port <port>]
```
(Passing the config path as the first positional argument, e.g. `ComputerRoom.Agent /opt/computerroom-agent/agent.config.json`, is also supported.)

---

## 4. Linux Setup (`linux-x64` and `linux-arm64`)

These steps work on Debian, Ubuntu, Raspberry Pi OS (64-bit), DietPi, Fedora, and Rocky/Alma Linux.

### Step 1 — Extract & Install Binary
```bash
# Replace linux-arm64 with linux-x64 on x86_64 hosts
ARCH=linux-arm64

sudo mkdir -p /opt/computerroom-agent
unzip ComputerRoom-Agent-*.zip -d /tmp/cr-agent
sudo cp /tmp/cr-agent/$ARCH/ComputerRoom.Agent /opt/computerroom-agent/
sudo cp /tmp/cr-agent/agent.config.example.json /opt/computerroom-agent/agent.config.json
sudo cp /tmp/cr-agent/$ARCH/computerroom-agent.service /etc/systemd/system/computerroom-agent.service
sudo chmod +x /opt/computerroom-agent/ComputerRoom.Agent
rm -rf /tmp/cr-agent
```

### Step 2 — Create a Dedicated Least-Privilege Account & Permissions
If Hercules already runs under a dedicated non-root account (e.g. `hercules`), you can either run the agent as `hercules` or create a separate `cragent` user in the same group:

```bash
# Example: dedicated service user with no login shell
sudo useradd --system --no-create-home --shell /usr/sbin/nologin cragent

# Lock down agent config (contains ApiToken!)
sudo chown -R cragent:cragent /opt/computerroom-agent
sudo chmod 600 /opt/computerroom-agent/agent.config.json
```

Grant `cragent` access **only** to the Hercules peripheral folders it needs (read/write for `tape`, `jcl`, `pch`; read-only for `prt`; **none** for `dasd`):
```bash
# Adjust paths to match your Hercules directory
sudo setfacl -R -m u:cragent:rwX -d -m u:cragent:rwX /opt/hercules/tape /opt/hercules/jcl /opt/hercules/pch
sudo setfacl -R -m u:cragent:r-X -d -m u:cragent:r-X /opt/hercules/prt
```
*(If `setfacl` is not installed, install `acl` via `sudo apt install acl`, or use standard group ownership.)*

### Step 3 — Generate Token & Edit Config
```bash
openssl rand -hex 24
sudo nano /opt/computerroom-agent/agent.config.json
```
Update `BindAddress`, `ApiToken`, `AllowedClientIps`, and `Roots`.

### Step 4 — Enable & Start the `systemd` Service
Edit `/etc/systemd/system/computerroom-agent.service` so `User=` and `Group=` match your service user (e.g. `cragent` or `hercules`), then start it:
```bash
sudo nano /etc/systemd/system/computerroom-agent.service
sudo systemctl daemon-reload
sudo systemctl enable --now computerroom-agent
sudo systemctl status computerroom-agent
```

### Step 5 — Firewall (if enabled)
Allow port `8039` **only** from your Computer Room client IP:
```bash
# UFW example (replace 192.168.1.50 with your Computer Room PC's IP)
sudo ufw allow from 192.168.1.50 to any port 8039 proto tcp
```

### Step 6 — Verify Health Endpoint
```bash
curl -s http://127.0.0.1:8039/api/v1/health
```
You should see a JSON `200 OK` response reporting `"status":"ok"` and `"encryption":"x25519-aes256-cbc-hmac-sha256"`.

---

## 5. Windows Setup (`win-x64`)

### Step 1 — Extract to Install Directory
1. Extract `ComputerRoom-Agent-<version>.zip`.
2. Create `C:\ProgramData\ComputerRoomAgent`.
3. Copy `win-x64\ComputerRoom.Agent.exe`, `win-x64\install-windows-service.ps1`, and `agent.config.example.json` into `C:\ProgramData\ComputerRoomAgent`.
4. Rename `agent.config.example.json` to `agent.config.json`.

### Step 2 — Generate Token & Edit `agent.config.json`
In PowerShell:
```powershell
-join ((1..24) | ForEach-Object { '{0:x2}' -f (Get-Random -Max 256) })
```
Edit `C:\ProgramData\ComputerRoomAgent\agent.config.json` (remember to escape Windows backslashes as `\\` in JSON, e.g. `"C:\\mvs-tk5\\tape"`):
```json
{
  "BindAddress": "192.168.1.20",
  "Port": 8039,
  "ApiToken": "YOUR-48-CHAR-HEX-TOKEN",
  "AllowedClientIps": [
    "127.0.0.1",
    "::1",
    "192.168.1.50"
  ],
  "MaxUploadBytes": 536870912,
  "AllowSymlinks": false,
  "Roots": {
    "tapes": "C:\\mvs-tk5\\tape",
    "cards": "C:\\mvs-tk5\\jcl",
    "punch": "C:\\mvs-tk5\\pch",
    "printouts": "C:\\mvs-tk5\\prt"
  }
}
```

### Step 3 — Run Interactively (Quick Test) or Install as a Windows Service
- **Interactive test** (as a standard non-admin user):
  ```powershell
  C:\ProgramData\ComputerRoomAgent\ComputerRoom.Agent.exe C:\ProgramData\ComputerRoomAgent\agent.config.json
  ```
- **Windows Service** (run PowerShell as Administrator):
  ```powershell
  cd C:\ProgramData\ComputerRoomAgent
  .\install-windows-service.ps1
  ```
  **Important Hardening Step:** Open `services.msc` → **Computer Room Remote Hercules Agent** → **Properties** → **Log On** tab → switch from `Local System account` to a dedicated low-privilege local user account that has NTFS permissions **only** on `C:\ProgramData\ComputerRoomAgent` and your Hercules `tape`, `jcl`, `pch` (Modify) and `prt` (Read) folders. Then restart the service.

### Step 4 — Windows Firewall Rule (LAN only)
In an elevated PowerShell window (replace `192.168.1.50` with your Computer Room PC's IP):
```powershell
New-NetFirewallRule -DisplayName "ComputerRoom Agent (LAN)" `
  -Direction Inbound -Protocol TCP -LocalPort 8039 `
  -RemoteAddress 192.168.1.50 -Action Allow
```

### Step 5 — Verify Health Endpoint
```powershell
Invoke-RestMethod http://127.0.0.1:8039/api/v1/health
```

---

## 6. Optional: Connecting Over an SSH Tunnel (Zero Open Firewall Ports)

If you prefer **not** to open port `8039` on your LAN firewall:
1. Leave `"BindAddress": "127.0.0.1"` and `"AllowedClientIps": ["127.0.0.1", "::1"]` in `agent.config.json`.
2. From the machine running IBM Mainframe Computer Room, open an SSH tunnel to your Hercules host:
   ```bash
   ssh -N -L 8039:127.0.0.1:8039 user@hercules-host
   ```
3. In Computer Room Settings, set the Sidecar Agent URL to `http://127.0.0.1:8039`.

---

## 7. Connecting from IBM Mainframe Computer Room

1. Launch **IBM Mainframe Computer Room** and press **`F10`** (or click **Settings**).
2. Scroll to **Remote Hercules Sidecar Agent**:
   - **Enable Sidecar Agent**: Checked
   - **Agent URL**: `http://<hercules-host-ip>:8039` (or `http://127.0.0.1:8039` if using an SSH tunnel)
   - **API Token**: Paste the exact `ApiToken` from `agent.config.json`
3. Click **Test Connection** — you should see an encrypted handshake success message (`X25519 + AES-256-CBC`) along with the latency in ms.
4. Click **Save**.

Once connected, the following in-room devices automatically use the encrypted sidecar when talking to a remote Hercules host:
- **3420 Tape Drives & 3494 Tape Library** — browse subdirectories, upload/create tapes, mount & unload.
- **3505 / 2540 Card Reader** — browse JCL decks, upload/create new decks, submit.
- **3525 / 2540 Card Punch** — browse punched output, create new punch files, download.
- **1403 / 3211 / 3287 Printers** — browse printouts and live-tail active printer output.

---

## 8. Troubleshooting

| Symptom / Status | Likely Cause & Fix |
| :--- | :--- |
| **`503 Service Unavailable`** | `ApiToken` is still empty, shorter than 16 characters, or left as `CHANGE-ME-TO-A-LONG-RANDOM-SECRET`. Set a real random token and restart the agent. |
| **`403 Forbidden`** | Your Computer Room PC's IP is not in `AllowedClientIps`. Add the exact IP (or CIDR subnet like `192.168.1.0/24`) and restart. |
| **`401 Unauthorized`** | `ApiToken` in Computer Room Settings does not match `agent.config.json`, or system clocks differ wildly. Verify the token matches character-for-character. |
| **`429 Too Many Requests`** | 5 consecutive failed authentication attempts triggered the brute-force lockout. Wait for the lockout window to expire (or restart the agent after fixing the token). |
| **Connection refused / timeout** | Check that `BindAddress` is not `127.0.0.1` (unless using an SSH tunnel), the service is running (`systemctl status computerroom-agent`), and your host firewall allows TCP `8039` from the client IP. |
| **Permission denied reading/writing files** | Ensure the agent's OS user has read/write permission on `tapes`, `cards`, `punch`, and read permission on `printouts`. |
| **Linux binary won't execute (`Exec format error`)** | Wrong architecture binary — check `uname -m` (`x86_64` → `linux-x64`, `aarch64` → `linux-arm64`) and ensure `chmod +x ComputerRoom.Agent`. |
