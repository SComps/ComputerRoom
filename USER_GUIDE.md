# IBM System/370 Computer Room — User Guide

Welcome to the **IBM System/370 Computer Room** interactive raised-floor data center simulator. Walk around the computer center, inspect classic mainframe hardware, and interact directly with a live **Hercules** mainframe instance (or explore in Offline Simulation mode).

---

## 0. Quick Start (Bundled MVS TK5 & First-Time Setup)

On first launch, Computer Room opens the **First-Time Setup Wizard**:
- **Bundled MVS 3.8j TK5 (Zero-Config Recommended)**: If an `mvs-tk5` folder is present alongside Computer Room (containing `mvs.bat` / `mvs` and `conf/tk5.cnf`), click **Start Bundled MVS TK5 & Enter Room**. Computer Room will automatically:
  1. Launch `mvs.bat` (Windows) or `./mvs` (Linux/macOS) in the background so MVS 3.8j TK5 IPLs on `0390`.
  2. Configure Hercules HTTP (`http://127.0.0.1:8038`), TN3270 (`:3270`), and the local `tape`, `jcl`, `pch`, and `prt` folders.
  3. Sync all discovered TK5 DASD, 3420 tape, 3505/3525 card, 1403 printer, `0009` console, and `00C0`–`00C6` VTAM 3279 terminals.
  - On future launches, if Bundled MVS TK5 is configured and not yet running, Computer Room starts it automatically.
  - You can also switch to or launch Bundled MVS TK5 anytime via **`F10` Settings**.
- **Custom / External Hercules**: Enter your existing Hercules HTTP URL (e.g., `http://10.10.10.101:8038`), optional HTTP auth, and optional Flashback URL, then click **Connect to Custom Hercules**.
- **Offline Simulation**: Click **Run Without Hercules (Offline)** to explore the computer room without a Hercules backend.
- **Note**: Exiting Computer Room (via the **Exit Door** or `F10`) closes only the 3D viewer — your Hercules instance remains running.

---

## 1. Controls & Navigation

### Walking & Looking
| Action | Keyboard & Mouse | Xbox Controller |
| :--- | :--- | :--- |
| **Walk / Strafe** | `W`, `A`, `S`, `D` or Arrow Keys | **Left Stick** |
| **Sprint** | Hold `Left Shift` | Press **Left Stick (L3)** |
| **Look Around** | Move **Mouse** | **Right Stick** |
| **Interact with Device** | `E` or **Left Mouse Click** | **`A` Button** |
| **Close Open Panel** | `Esc` | **`B` Button** |
| **Open / Close Settings & Exit Menu** | `F10` | **`Start` Button** |
| **Exit Computer Room** *(Hercules stays running)* | Walk to the **South Wall Entry/Exit Door** (`E`/Click) → **Leave**, or `F10` → **Exit** | **`A`** at the **Exit Door**, or **`Start`** → **Exit** |
| **Free / Re-lock Mouse Cursor** | `Esc` (to free) / Left-Click viewport (to re-lock) | *(Not required)* |

### Quick-Teleport Station Hotkeys
Jump directly to any hardware station without walking:

| Key / Button | Destination Station |
| :--- | :--- |
| **`1`** or **D-Pad Up** | **IBM System/370 Mainframe** |
| **`2`** | **System Operator Console (`3215` / `3270`)** |
| **`3`** or **D-Pad Right** | **IBM 3420 Magnetic Tape Drive Bank** |
| **`4`** or **D-Pad Down** | **IBM 2540 / 3505+3525 Card Reader / Punch** |
| **`5`** or **D-Pad Left** | **IBM 3279 Color Display Terminals** |
| **`6`** | **IBM 1403 Model N1 Line Printer** |
| **`7`** | **IBM 3350 / 3380 / 3390 / 2314 DASD Storage Wing** |
| **`8`** | **MVS Master Console 3279 (`0010`, LU=`CONSOLE`)** |

---

## 2. How to Interact with Devices

Aim the small center-screen reticle at any cabinet or workstation within reach (about 4 meters). The unit's highlight trim illuminates and a bottom-center prompt appears showing its CUU address and live status. Press **`E`** (or **Left-Click** / Xbox **`A`**) to open its control panel.

### IBM System/370 Mainframe
- **System/370 Control Panel Tab**:
  - Displays the active Era Profile, live Hercules architecture mode (`S/370`, `ESA/390`, or `z/Arch`), and running state.
  - Enter an IPL CUU address (e.g., `0150`) and click **IPL**, or use **Start CPU**, **Stop CPU**, and **Discover & Sync Devices**.
- **Discovered Hercules Device Inventory Tab**:
  - Lists **every** device returned by Hercules `devlist` (Consoles, Tape Drives, Card Readers/Punches, Printers, Terminals, DASD) with a real-time filter box by CUU, device type, category, or attached filename.

### System Operator Console (`3215-C` / `3270`)
- Displays all configured Hercules console devices (e.g., `0009 3215-C` and `0010 3270 GROUP=CONSOLE`).
- **Live Hercules Syslog**: Automatically refreshes every 2 seconds while the panel is open (toggleable via **Live Auto-Refresh (2s)** or manual **Refresh Syslog**).
- **Command Entry**:
  - Type any Hercules command (e.g., `devlist`, `archmode`, `cpu`, `version`) or MVS operator command prefixed with `/` (e.g., `/d a,l`, `/d u,tape`, `/d t`).
  - Press **`Enter`** or click **Send** to execute.
  - Use the **`▲` / `▼`** buttons beside the input box to cycle through your command history.

### IBM 3420 Magnetic Tape Drives (`0100`–`0103`, `0310`–`0313`)
- Lists all `.aws` and `.het` tape image files found in your configured **Tape Directory** (automatically reading and displaying the `VOL1` tape volume label when present).
- Select a tape file and click **Mount Selected Tape** to issue `devinit <cuu> "<filepath>"` to Hercules. Mounted drives illuminate their green **Ready LED** and spin their 3D tape reels.
- Click **Dismount / Unload** to issue `devinit <cuu> *`.

### IBM 2540 / 3505+3525 Card Reader & Punch (`000C`, `001A`, `001C`, `000D`, `001D`)
- **Card Reader Tab**:
  - Choose any discovered Hercules reader (automatically detects `sockdev` TCP socket readers like `000C` on port `3505` ASCII or `001A` on port `3506` EBCDIC, as well as file-based readers like `001C`).
  - Browse `.jcl`, `.txt`, `.crd`, `.ebcdic`, and `.deck` files in your **Card Reader Directory**.
  - Preview 80-column card images with **Preview/Send as EBCDIC CP037** toggle, then click **Submit Selected Deck**.
- **Card Punch Tab**:
  - Browse punched output files in your **Card Punch Directory** and inspect them in 80-column ASCII or EBCDIC CP037 format.

### IBM 1403 Model N1 Line Printer (`000E`, `000F`, `0015`)
- **Flashback Web Printer**: Click **Open Flashback PDF Portal** to launch your configured Flashback URL (default `https://zospi.nmare.net/printer/?printer=MVS&subuser=PRINTER1`) in your web browser.
- **Local Printer Output Fallback**: Browse local `.txt`, `.prt`, `.log`, `.out`, or `.pdf` files in your **Printer Output Directory**, tail 132-column listings in-app, or click **Open PDF in Viewer** for local PDF printouts.

### IBM 3350 / 3380 / 3390 / 2314 DASD Storage Wing
- Each dual-spindle cabinet displays its bound Hercules DASD volumes (CUU address, model, backing image path, online status, and total I/O count) plus a `/d u,dasd,online` quick button.
- When syncing with a Hercules instance that has more DASD volumes than the default 6 cabinets, the room **automatically spawns additional cabinets and enlarges the raised floor, walls, and ceiling** to fit.

### IBM 3279 Color Display Terminals (`0400`+) — Built-in `j3270`
- **Live on Startup**: When connected to Hercules, each 3279 workstation automatically starts its built-in `j3270` session (connecting to Hercules' IP and auto-discovered `cnslport` / device port, e.g., `10.10.10.101:3270`) and displays the live 24×80 7-color MVS/CE screen directly on the 3D CRT monitors as soon as you enter the room.
- **Instant Terminal Interaction**: Press **`E`** / **Left-Click** / Xbox **`A`** on any 3279 workstation to open directly into the live `j3270` terminal window (auto-connecting immediately if not already connected).
- **Keyboard & 3270 AID Keys**: Type directly on your keyboard (`Tab`, `Backspace`, Arrow Keys, `Enter` or `Right Ctrl` for 3270 ENTER, `F1`–`F12`) or click the on-screen **`Enter`**, **`Clear`**, **`Tab`**, **`PA1`**, **`PA2`**, and **`PF1`–`PF12`** buttons. *(Ported from `j3270` / `lib3270j` under the Unlicense.)*

---

## 3. Settings & Hercules Configuration (`F10` / Xbox `Start`)

Press **`F10`** (or **`Start`** on an Xbox controller) at any time to configure:
- **Hercules HTTP URL**: Default `http://10.10.10.101:8038` (change to any local or remote Hercules HTTP server).
- **HTTP Auth User / Pass**: Optional HTTP Basic Auth credentials if enabled in `hercules.cnf`.
- **Tape Dir (`.aws`/`.het`)**: Default `E:\ComputerRoom\ExternalData\Tapes`.
- **Card Reader Dir / Card Punch Dir**: Default `E:\ComputerRoom\ExternalData\Cards\Reader` & `...\Punch`.
- **Printer Output Dir**: Default `E:\ComputerRoom\ExternalData\Printers`.
- **Flashback Web URL**: Default `https://zospi.nmare.net/printer/?printer=MVS&subuser=PRINTER1` (clear this field if you do not use Flashback).
- **Auto-connect built-in `j3270` terminals on startup**: Automatically connects 3279 workstations to Hercules' IP and discovered 3270 port when the room opens so their 3D CRT monitors display live MVS/CE screens right away.
- **Optional External Terminal**: Leave blank to use built-in `j3270`, or specify an optional `.exe` / `.jar` path if you also want an external terminal launcher button.
- **Force Offline Simulation Mode**: Explore and test all device panels without connecting to a live Hercules server.
- **Keep showcase cabinets visible**: Keeps empty showcase cabinets visible even when Hercules reports fewer devices.

Click **Save & Discover Devices from Hercules** to persist changes and immediately re-sync the room. Settings are saved to:
`%USERPROFILE%\AppData\LocalLow\<CompanyName>\ComputerRoom\computer_room_config.json`

---

## 4. Building Standalone Applications (Windows & Linux)

### Windows (`x86_64`)
1. In Unity Editor, ensure `Assets/Scenes/ComputerRoom.unity` is up to date (run **Tools → Computer Room → Rebuild All Prefabs & Scene** if you made script changes).
2. Open **File → Build Profiles** (or `Ctrl+Shift+B`).
3. Select **Windows** (Architecture: **Intel 64-bit / x86_64**) and confirm `Assets/Scenes/ComputerRoom.unity` is checked in the Scene List.
4. Click **Build** (or **Build And Run**), choose an output folder (e.g., `E:\ComputerRoom\Build`), and launch `ComputerRoom.exe`.

### Linux (`x86_64`)
1. In **Unity Hub**, install **Linux Build Support (Mono)** under **Installs → `6000.6.10f1` → Add modules**.
2. Open **File → Build Profiles → Linux (`x86_64`)** and click **Build**.
3. On the target Linux machine (Vulkan or OpenGL 4.5+ GPU drivers), run `chmod +x ComputerRoom.x86_64` and launch `./ComputerRoom.x86_64`.
4. Config and default `ExternalData/` folders are automatically created under `~/.config/unity3d/ComputerRoom/ComputerRoom/` (customizable anytime via **`F10` Settings**).
