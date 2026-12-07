# IBM Mainframe Computer Room — New User Manual (v1.2)

Welcome to **IBM Mainframe Computer Room**, an interactive 3D raised-floor data center simulator for **Hercules** (MVS 3.8j TK5, VM/370 Community Edition, z/OS ADCD, and custom System/370 or IBM Z setups). Walk the floor, operate live 3270 terminals, mount 9-track tapes, submit JCL card decks, view greenbar PDF printouts, and design your own custom computer room layout.

---

## 1. Choosing an Edition & Installing

Three editions are published for **Windows (x64)** and **Linux (x64)**:

| Edition | Includes | Best For |
| :--- | :--- | :--- |
| **Full MVS TK5** | 3D Viewer + bundled **MVS 3.8j TK5** + Sidecar Agent | First-time users wanting a zero-config MVS mainframe |
| **VM/370-CE** | 3D Viewer + bundled **VM/370 Community Edition** + Sidecar Agent | VM/370 & CMS users |
| **Viewer-Only** | 3D Viewer + Sidecar Agent *(no mainframe OS)* | Connecting to an existing local or remote Hercules server, or upgrading an existing install without a large download |

### Windows Installation
- **Setup Installer (`ComputerRoom-Setup-*.exe`)**:
  - Run the installer. If any previous Computer Room installation (any edition) is detected, Setup displays **Existing Computer Room Installations Detected** so you can upgrade it in place or choose a new folder.
  - Setup always displays the **Select Destination Location** screen.
  - When upgrading over an existing `mvs-tk5` or `VM370CE.V1.R1.2` installation, Setup prompts you to **keep your existing mainframe folder untouched** (preserving your DASD volumes, tapes, JCL, and configs).
  - Any custom folders you place inside the install directory (such as your own Hercules distributions, tapes, or JCL) are **preserved on install, upgrade, and uninstall**.
- **Portable ZIP (`ComputerRoom-Windows-Portable-*.zip`)**: Extract anywhere user-writable (for example `C:\Games\ComputerRoom` or `D:\ComputerRoom`) and run `ComputerRoom.exe`.

### Linux Installation
- Extract `ComputerRoom-Linux-x64-*.tar.gz` to a folder in your home directory (for example `~/ComputerRoom`) and run `./ComputerRoom.x86_64` (or the included launcher script).

---

## 2. Where Files Are Stored

### Application Folder (`{install_dir}`)
- **Windows default folder**: **`C:\ComputerRoom`** *(unified, self-contained, space-free, and outside `Program Files` so Hercules DASD, logs, tapes, and JCL never hit Windows write-protection)*.
  - You can install **MVS TK5**, **VM/370-CE**, or **Viewer-Only** into the **same `C:\ComputerRoom` folder** — they share one `ComputerRoom.exe` runtime and `Profiles\` directory (saving ~250+ MB per extra system), and Setup automatically creates separate Desktop shortcuts for each bundled system (`-p "MVS-TK5"`, `-p "VM370-CE"`).
  - *(If you have an older installation inside `Program Files`, Setup automatically offers to migrate your `mvs-tk5`, `VM370CE.V1.R1.2`, custom folders, and saved config paths cleanly into `C:\ComputerRoom`.)*
- **Key subfolders inside `{install_dir}`**:
  - `ComputerRoom.exe` / `ComputerRoom.x86_64` — main 3D application
  - `Profiles/` — active configuration (`computer_room_config.json`) and named profile JSON files (`MVS-TK5.json`, `VM370-CE.json`, etc.)
  - `mvs-tk5/` and/or `VM370CE.V1.R1.2/` — bundled Hercules mainframe distributions (can coexist side by side)
  - `agent/` — local copy of `ComputerRoom.Agent` (the remote Sidecar Agent)
  - `USER_GUIDE.md` / `USER_GUIDE.pdf` — this manual

### User Settings, Profiles & Logs
Your active configuration, named profiles, saved terminal connections, and custom floor plans are stored right inside **`{install_dir}\Profiles\`** so you can easily inspect, edit, back up, or delete profiles without hunting inside hidden `AppData` folders:

- **Profiles & Config**: `{install_dir}\Profiles\` *(contains `computer_room_config.json` and `<ProfileName>.json`; any older `AppData\LocalLow` config is automatically migrated here on first launch, and `{install_dir}\Profiles\` is preserved across upgrades and uninstalls)*
- **Unity Runtime Log (`Player.log`, for troubleshooting)**:
  - **Windows**: `%USERPROFILE%\AppData\LocalLow\ComputerRoom\ComputerRoom\Player.log`
  - **Linux**: `~/.config/unity3d/ComputerRoom/ComputerRoom/Player.log`

---

## 3. Hercules & Your System `PATH`

### When Hercules Needs to Be in Your `PATH`
- **Bundled MVS TK5 (Windows)**: Includes its own Hercules binary inside `mvs-tk5\hercules\windows\`, so no `PATH` setup is needed.
- **Bundled VM/370-CE, Linux, or Custom Local Hercules Installs**: Startup scripts such as `vm370ce.cmd`, `vm370ce`, or custom `./mvs` scripts often invoke `hercules` directly without a full path. **If `hercules` is not on your system `PATH`, those scripts will fail to launch Hercules.**

### How to Check & Add `hercules` to `PATH`
1. Open a terminal / PowerShell and run:
   ```text
   hercules --version
   ```
   If a Hercules version prints, `hercules` is already in your `PATH`.
2. **Windows (add to User `PATH`)**:
   - Open **Start** → search **"Edit environment variables for your account"**.
   - Select **`Path`** under *User variables* → **Edit** → **New** → add the folder containing `hercules.exe` (for example `C:\hercules\bin` or `C:\Program Files\Hercules`).
   - Click **OK** and restart Computer Room.
3. **Linux (add to `~/.bashrc` or `~/.profile`)**:
   ```bash
   export PATH="/usr/local/bin:/opt/hercules/bin:$PATH"
   ```
   *(Or install Hercules via your package manager / SDL-Hyperion `.deb`/`.rpm` so it is installed directly into `/usr/bin/hercules`.)*

### Required Hercules HTTP Configuration
Computer Room discovers live devices and telemetry through Hercules' built-in HTTP server (default port **`8038`**). Make sure your Hercules `.cnf` file contains:
```text
HTTPPORT 8038 NOAUTH
```
*(If you enable HTTP Basic Auth in Hercules, enter the username and password in **`F10` → Hercules & Dirs**.)*

---

## 4. First-Time Setup & Multi-System Profiles (`F10`)

On first launch, the **First-Time Setup Wizard** lets you:
1. **Start Bundled MVS TK5 / VM/370-CE** *(recommended if bundled)* — automatically checks if Hercules is already running on port `8038`, starts it if needed, configures directories, and populates the room.
2. **Connect to a Custom / Remote Hercules** — enter your Hercules HTTP URL (e.g., `http://192.168.1.10:8038`), directories (or Sidecar Agent details), and click **Save & Discover**.
3. **Continue Offline** — explore the room in Offline Simulation mode without Hercules.

### Switching Between Multiple Mainframes (`F10` → Profiles & `-p` Shortcuts)
Press **`F10`** anytime to open Settings:
- **Profiles Tab**: Create, clone, switch, or delete separate profiles (for example **MVS-TK5**, **VM370-CE**, and **Remote z/OS ADCD**). Each profile saves its own Hercules URL, directories, Sidecar credentials, **SCP OS command prefix** (such as `/` or `.` — matching whatever prefix character is configured on your Hercules `3215-C` console line), hardware era (`Auto`, `System/370`, or `IBM Z`), and **its own custom floor plan**.
- **Launching a Specific Profile via Command Line (`-p`)**:
  ```text
  ComputerRoom.exe -p "MVS-TK5"
  ComputerRoom.exe -p "VM370-CE"
  ComputerRoom.exe -p "MyRemoteZos"
  ```
  Setup automatically creates per-profile Desktop shortcuts when `mvs-tk5` and/or `VM370CE.V1.R1.2` are present under `C:\ComputerRoom`.
- **Running-Hercules Conflict Protection**: Before launching or attaching to a local profile, Computer Room checks whether a Hercules process is already running from a *different* mainframe folder (for example, MVS TK5 is still running when you launch `-p VM370-CE`). If a conflict is detected, Computer Room warns you so you can shut down the other Hercules cleanly, switch profiles, or explicitly click **Connect Anyway**.
- **Audio & Room Tab**: Adjust Master, Printer, Fan, and Cat volumes, toggle the **Operator Alert Beacons**, or **enable/disable Patch the Cat** (disabling Patch hides him completely with zero CPU/GPU overhead).

> **Note:** Leaving Computer Room (via the **South Exit Door** or **`F12`**) closes only the 3D viewer—your Hercules mainframe continues running unless you explicitly shut it down from the Mainframe CPU panel.

---

## 5. Controls & Navigation

| Action | Keyboard & Mouse | Gamepad (Xbox / PS) |
| :--- | :--- | :--- |
| **Walk / Strafe** | `W`, `A`, `S`, `D` or Arrow Keys | Left Stick |
| **Sprint** | Hold `Left Shift` | Press Left Stick (`L3`) |
| **Look Around / Zoom** | Mouse Move / Mouse Wheel *(Middle-Click resets zoom)* | Right Stick |
| **Interact (2D Panel)** | `E` or Left-Click | `A` / `Cross` |
| **Focus 3D Screen (Direct Type)** | `T` or Right-Click *(on 3279/3472 or `0009` Console)* | `Y` / `Triangle` |
| **Open / Close Floor Plan Map** | `M` | — |
| **Toggle Night-Shift (Lights-Out)** | `L` | — |
| **Quick-Teleport Stations** | Keys `1`–`8` | D-Pad |
| **Settings Menu** | `F10` | `Start` / `Options` |
| **Exit Prompt** | `F12` | `View` / `Select` |
| **Close Panel / Step Back** | `Esc` | `B` / `Circle` |

---

## 6. Interacting with Mainframe Devices

Aim the center reticle at any unit (within ~4 meters) and press **`E`** (2D control panel) or **`T` / Right-Click** (3D direct-type focus on terminals and the `0009` console).

### Mainframe CPU (`S/370` or `IBM Z`)
- View live architecture mode (`S/370`, `ESA/390`, `z/Arch`), MIPS, SIO/s, PSW state, and full discovered Hercules device inventory.
- Enter an IPL address (e.g., `0390` for TK5, `0141` for VM/370-CE) and click **IPL**, or use **Start CPU**, **Stop CPU**, and **Shutdown**.

### Operator Console (`0009`) & Master Console (`0010` / `0700` / `0060`)
- **`0009` Hercules Console**: Type Hercules commands (`devlist`, `archmode`, `cpu`) or **OS commands** prefixed with whatever SCP prefix character is configured on your Hercules `3215-C` device line (commonly `/` or `.`, though Hercules allows almost any prefix character) directly on the live 24-line CRT screen (both in 3D Focus and 2D Window). Use **Up/Down Arrows** for command history.
- **Right-Hand S/370 Formica Counter**: Hosts the Master Console (`0010`) when defined, or automatically seats your first user 3270 terminal on systems like VM/370-CE.

### 3279 / 3472 Terminals (Built-in `j3270`)
- Connect to your local Hercules TN3270 port or any external mainframe host (`[lu@]host[:port]`). Save favorite connections and switch terminal models (`Mod 2`–`Mod 5`) or visual cabinet styles (`3278`, `3279`, `3472`).
- **3270 Keyboard Shortcuts (work in both 3D Focus and 2D Window)**:

| Key | 3270 Function | Key | 3270 Function |
| :--- | :--- | :--- | :--- |
| `Enter` / `Right Ctrl` | **ENTER** | **`Alt+C`** or `Pause` | **CLEAR** *(clears VM/370 `MORE...` / `HOLDING`)* |
| `Tab` / `Shift+Tab` | Next / Previous Field | **`Alt+1` / `Alt+2` / `Alt+3`** | **PA1 / PA2 / PA3** *(VM CP break, attention)* |
| `F1`–`F12` | **PF1–PF12** | **`Alt+R`** | **RESET** *(unlock keyboard)* |
| `Shift+F1`–`F12` | **PF13–PF24** | **`Alt+S`** | **SYSREQ** |
| `PageUp` / `PageDown` | **PF7 / PF8** | **`Alt+A`** | **ATTN** |
| `Home` / `End` | Home / Erase EOF | **`Alt+E`** / **`Alt+I`** | **Erase EOF** / **Erase Input** |
| `Insert` / `Delete` | Insert Mode / Delete | `Esc` | Step back out of 3D Focus |

- **IND$FILE File Transfer** (2D Terminal Window): Click **IND$FILE** to **Send (PUT)** *(amber)* or **Receive (GET)** *(blue)* files with TSO/CMS. After a successful transfer, the drawer auto-hides with a HUD confirmation toast, and the host dataset/member field clears after a Send to help prevent accidental overwrites.

### 3420 Tape Drives & 3494 Automated Tape Library
- Browse `.aws` / `.het` images in your Tape Directory (or remote Sidecar `tapes` root), inspect `VOL1` labels, **Mount** (`devinit`), or **Dismount / Unload**.

### 3505 Card Reader & 3525 Card Punch
- Submit `.jcl` / `.crd` / `.deck` files to either `sockdev` TCP readers (e.g., port `3505`/`3506`) or file-based readers with optional EBCDIC CP037 preview. Inspect punched card output on the 3525 Card Punch.

### 1403 / 3211 Line Printers & 3287 Cluster Printers
- Completed print jobs automatically render to **greenbar PDFs** (1403/3211) or **plain tractor-paper PDFs** (3287) and can be read in-app using the built-in **PDFium PDF Viewer** (with page jump, zoom, and external open).
- Continuous log printers (such as `hardcopy.log`) automatically keep a lightweight **4-page (264-line) rolling buffer** in the viewer without modifying the log file on disk or generating fragment PDFs.

### DASD Storage Wing & Patch the Cat
- **DASD Cabinets**: Inspect bound volumes, CUU addresses, online status, and I/O counts.
- **Patch the Cat**: Press **`E`** to pet Patch, **`T` / Right-Click** to pick him up, and **`T` / Right-Click** again to set him down on a desk, cabinet top, or floor. You can disable Patch anytime in **`F10` → Audio & Room**.

---

## 7. Floor Plan Map & Custom Room Editor (`M` Key)

Press **`M`** while roaming to open the live **Computer Room Floor Plan** (press **`M`** or **`Esc`** again to close).

### View Mode (Default)
- Displays a live top-down blueprint of your room's exact dimensions, every active Hercules device (color-coded by category with CUU labels), your **`YOU`** position and facing direction, and **`Patch`**.
- **Click-to-Teleport**: Hover over any device to read its live status; **left-click** it to teleport directly in front of it.

### Edit Layout Mode (`Edit Layout` Button)
Click **`Edit Layout`** in the top-right of the Floor Plan window to customize the room for the **currently active profile**:
- **Move Devices & Floor Props**: **Left-drag** any device or floor prop (`0.5m` raised-floor tile snap; hold **`Shift`** for `0.1m` fine positioning). Objects automatically prevent overlapping each other.
- **Rotate 90°**: **Right-click** any rotatable item (or select it and press **`R`**). A **bright cyan bar + pointer nub** (gold when selected) marks the **front face** of every unit so you can orient cabinets accurately.
- **S/370 Formica Counter Anchoring**: In System/370 mode, the `0009` Console and right-counter terminal are anchored to the S/370's twin Formica counters—drag or rotate the **S/370 CPU** to move the entire mainframe + counters + terminals together.
- **Move Wall-Hanging Props**: Left-drag any of the 7 wall-hanging props (`Pin-up Poster`, `Dartboard`, `Schedule Board`, `No Smoking Sign`, `S/370 Architecture Chart`, `Temp/Humidity Recorder`, `Tile Puller`)—they automatically snap flush to the nearest **North, West, or East** wall and face cleanly into the room.
- **Resize the Room**: Use **`Width - / +`**, **`Depth - / +`**, or **`Auto`** in the right sidebar (`16m–44m` × `14m–38m`).
- **Show / Hide Built-in Props**: Uncheck any of the 14 built-in props in the sidebar checklist (or select a prop and press **`Delete`**) to declutter your room.
- **Add Atmospheric IBM Props (`+ Add Atmospheric IBM Prop`)**: Spawn extra classic IBM hardware cabinets (**IBM 3272 Control Unit**, **IBM 3174 Establishment Controller**, **IBM 3803 Tape Control Unit**, **IBM 3705 Comm Controller**). Select an added prop and click **Remove** (or press **`Delete`**) to delete it.
- **Per-Profile Persistence & Reset**: Every edit saves automatically to the active profile so each mainframe profile can have its own unique layout. Click **Reset to Default Layout** (twice to confirm) to restore the default layout anytime.

---

## 8. Installing & Using the Remote Sidecar Agent (`ComputerRoom.Agent`)

### Why It May Be Needed — and When It Is NOT Required

**When you do NOT need the Sidecar Agent:**
- **Hercules runs on the same PC as Computer Room** (bundled MVS TK5, bundled VM/370-CE, or a local custom Hercules install)—Computer Room accesses your local `tape/`, `jcl/`, `pch/`, and `prt/` folders directly.
- **Hercules is remote, and you only use 3270 terminals / `0009` console / `sockdev` TCP card readers**, or you already have the remote Hercules folders mounted over **SMB/NFS** and mapped via the Remote Path Prefix fields in `F10`.

**Why you MAY need the Sidecar Agent:**
- Hercules' built-in HTTP server (`:8038`) can issue commands like `devinit`, but it **cannot** list files on the remote host, upload `.aws`/`.het` tapes or `.jcl` card decks from your PC to the remote host, or tail/download remote printer output files.
- If Hercules runs on a **different machine** (for example a Linux server, Raspberry Pi / DietPi, or another Windows PC) and you don't want to configure SMB/NFS file shares, **`ComputerRoom.Agent`** runs alongside Hercules and lets Computer Room securely browse, upload, create, and tail remote `tapes`, `cards`, `punch`, and `printouts` files over a single encrypted port (`8039`).

All session traffic uses **X25519 ECDH + HKDF-SHA256** authentication and **AES-256-CBC Encrypt-then-MAC (`CRENC1`)** encryption. Live **`dasd/` directories are intentionally blocked by design**.

### Security Checklist (Before Starting the Agent)
1. **Use a dedicated, least-privilege OS account** (never `root` on Linux, never `Administrator`/`SYSTEM` on Windows) with permissions **only** on `tapes`, `cards`, `punch`, and read-only on `printouts` (never `dasd`).
2. **Restrict `AllowedClientIps`** in `agent.config.json` to your Computer Room PC's IP/CIDR.
3. **Generate a strong random `ApiToken`** (32+ characters; the agent refuses requests if left at the placeholder).
4. **Never expose port `8039` to the public internet**—keep it on a trusted LAN, WireGuard/Tailscale VPN, or SSH tunnel (`ssh -L 8039:127.0.0.1:8039 user@hercules-host`).

### Step 1 — Get the Agent Binary
Download **`ComputerRoom-Agent-<version>.zip`** from the GitHub release (contains self-contained `win-x64`, `linux-x64`, and `linux-arm64` builds—no `.NET` runtime required), or use the local copy in `{install_dir}/agent/`.

### Step 2 — Configure `agent.config.json`
Copy `agent.config.example.json` to `agent.config.json` and edit it for your Hercules host:
```json
{
  "BindAddress": "192.168.1.10",
  "Port": 8039,
  "ApiToken": "REPLACE-WITH-48-HEX-CHAR-RANDOM-TOKEN",
  "AllowedClientIps": [ "127.0.0.1", "::1", "192.168.1.50" ],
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
Generate a random token:
- **Linux**: `openssl rand -hex 24`
- **Windows (PowerShell)**: `-join ((1..24) | ForEach-Object { '{0:x2}' -f (Get-Random -Max 256) })`

### Step 3 — Install & Start the Service
- **Linux (`linux-x64` or `linux-arm64`, check with `uname -m`)**:
  ```bash
  sudo mkdir -p /opt/computerroom-agent
  sudo cp ComputerRoom.Agent agent.config.json /opt/computerroom-agent/
  sudo cp computerroom-agent.service /etc/systemd/system/
  sudo chmod +x /opt/computerroom-agent/ComputerRoom.Agent
  sudo useradd --system --no-create-home --shell /usr/sbin/nologin cragent
  sudo chown -R cragent:cragent /opt/computerroom-agent
  sudo chmod 600 /opt/computerroom-agent/agent.config.json
  sudo systemctl daemon-reload && sudo systemctl enable --now computerroom-agent
  ```
- **Windows (`win-x64`)**:
  - Extract `win-x64\` and `agent.config.json` to a folder such as `C:\ProgramData\ComputerRoomAgent\`, edit `agent.config.json`, then run `.\install-windows-service.ps1` from an elevated PowerShell window (or run `ComputerRoom.Agent.exe` directly in a terminal for testing).

### Step 4 — Connect Computer Room to the Agent
1. In Computer Room, press **`F10` → Hercules & Dirs** and scroll to **Remote Sidecar Agent**.
2. Enter **Sidecar Host** (leave blank if same IP as your Hercules HTTP URL), **Sidecar Port** (`8039`), and **Sidecar API Token** (matching `ApiToken` in `agent.config.json`).
3. Click **Save & Discover Devices**—a green Sidecar status confirms connection. You can now browse remote files and upload local tapes/JCL decks directly from the 3420 Tape Drive and 3505 Card Reader panels (with HUD completion toasts).

---

## 9. Quick Troubleshooting

- **Bundled VM/370-CE or custom script fails to start Hercules**: Verify `hercules --version` works in a terminal and that Hercules' `bin` folder is on your system `PATH`.
- **Cannot connect to Hercules (`http://...:8038`)**: Confirm `HTTPPORT 8038 NOAUTH` is present in your Hercules `.cnf` file and that your firewall allows port `8038` (and `3270` for terminals).
- **Windows Desktop shortcut pauses and doesn't open**: Right-click `ComputerRoom.exe` directly in your install folder (or check Windows Defender / SmartScreen and `%USERPROFILE%\AppData\LocalLow\ComputerRoom\ComputerRoom\Player.log`).
- **Upgrading without losing DASD/configs**: Run the Setup installer over your existing install folder and click **Yes** when prompted to keep your existing `mvs-tk5` or `VM370CE.V1.R1.2` directory.
