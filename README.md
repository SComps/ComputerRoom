# IBM Mainframe Computer Room

**Step back onto the raised floor.**

*IBM Mainframe Computer Room* is a live, walkable 3D mainframe data center for **Windows x64** and **Linux x64** that connects to your **emulated Hercules** **System/370** or **IBM Z (`z/Arch`)** environment — complete with blinking operator consoles, clattering line printers, spinning tape drives & 3494 libraries, rotating alert beacons, reference manuals, and a resident computer-room cat.

> **Latest Release:** [Download v1.1 on GitHub Releases](https://github.com/SComps/ComputerRoom/releases)

![ISPF Primary Option Menu in 3D Direct-Type Terminal Focus Mode](docs/screenshots/ispf_3d_focus.jpg)

---

## Highlights

- **Classic System/370 & Modern IBM Z Data Center Modes**  
  Automatically morphs between a 1970s **IBM System/370** raised floor (**3420** tape drives, **2314 / 3350 / 3380 / 3390** DASD, **3505 / 3525** card reader & punch, **1403 / 3211 / 3203** line printers) and a modern **IBM Z (`z/Arch`)** data center (**IBM zEnterprise** dual-frame CPU, **DS8000** storage frames, **IBM 3494** tape library with virtual auto-mount, **Brocade X6-8** FICON Director, and **Cisco Catalyst** switch rack) — or pick your preferred era in **F10 Settings**.
- **Built-In TN3270 / TN3270E Terminals & 3D Direct-Type Focus**  
  Click (`E` / Left-Click / `A`) any **3279** terminal for the full 2D console window, or press **`T` / Right-Click / `Y` (Triangle)** to smoothly lean in and type directly onto the curved **3D CRT screen** with zero keybinding conflicts. Supports **Model 2–5** geometry, **Insert mode**, **PF1–PF24 / PA / SysReq**, and automatic MVS / z/OS Master Console activation.
- **Multi-Profile Manager & Live Hardware Provisioning**  
  Switch seamlessly between local **TK5**, **VM/370-CE**, and remote **z/OS / Hercules** profiles in **F10 Settings → Profiles**, create & attach new **DASD volumes** (`dasdinit64` / `dasdinit`) and **virtual tapes** (`.aws` / `hetinit`) right from the room, and track uptime on the wall-mounted **`SINCE LAST IPL`** 7-segment LED sign.
- **Operator Alert System (Rotating Beacons & Annunciator)**  
  Live Hercules syslog monitoring drives twin overhead **Amber & Red rotating dome beacons**, a backlit 4-tile **Wall Annunciator Panel** (`WTOR REPLY`, `TAPE MOUNT`, `PRINT ATTN`, `CRIT ALARM`), and synthesized **3279 console beeps & critical chimes** — with one-click silence or shut-off controls.
- **Authentic Printing, Flashback Spool Browser & Built-In PDF Viewer**  
  Hear exact 1403 chain impacts and 3287 dot-matrix passes, browse remote **Flashback** or `sockdev` print queues in-room, automatically render printouts to **IBM Plex Mono** greenbar, bluebar, or plain-paper **PDFs**, and read them directly in the built-in **PDFium** viewer.
- **Walkable Reference Manuals & Raised-Floor Atmosphere**  
  Browse local `.pdf`, `.txt`, and `.md` mainframe manuals on the computer room rack, dial in independent **Master**, **Printers**, and **AC / Fans** volumes, and hang out with **Patch**, the computer-room cat.

---

## Screenshots

| Live z/OS Master Console (3D) | Operator Alert Beacons & Wall Annunciator |
| :---: | :---: |
| ![Live z/OS Master Console on 3D 3279 CRT](docs/screenshots/zos_master_console_3d.jpg) | ![Operator Alert Rotating Beacons and Backlit Annunciator](docs/screenshots/operator_alert_beacons.jpg) |

| Built-In 2D TN3270E Master Console Window |
| :---: |
| ![Built-In 2D TN3270E Master Console Window over IBM Z Floor](docs/screenshots/zos_master_console_2d.jpg) |

---

## Editions (Windows x64 & Linux x64)

All editions are available on the [Releases page](https://github.com/SComps/ComputerRoom/releases) with `SHA256SUMS` verification:

| Edition | Best For |
| :--- | :--- |
| **MVS 3.8j TK5 Bundle** | Turnkey out-of-the-box experience — install or unzip, launch, and IPL MVS 3.8j TK5. |
| **VM/370-CE Bundle** | Turnkey VM/370 Community Edition with isolated configuration and spool directories. |
| **Viewer-Only Edition** | Lightweight build for connecting to your own existing local or remote Hercules instance (MVS, VM, z/OS, etc.). |

> Each bundled edition stores its configuration and generated printouts in its own profile folder so you can run MVS TK5, VM/370-CE, and Viewer-Only side by side without conflicts.

---

## Quick Controls

Full **Keyboard + Mouse** and **Game Controller** (Xbox, PlayStation, Nintendo Switch, and generic gamepads, with automatic button prompts) navigation are supported:

| Action | Keyboard / Mouse | Game Controller |
| :--- | :--- | :--- |
| Walk / Sprint | `W` `A` `S` `D` or Arrow Keys (`Shift` to sprint) | Left Stick (click Left Stick to sprint) |
| Look Around | Mouse | Right Stick |
| Smooth Zoom / Reset | `Mouse Wheel` / `Middle Click` | — |
| Interact with Device (2D Window) | `Left Click` or `E` | `A` (Xbox) / `Cross` (PS) / `B` (Switch) |
| Focus 3D Terminal Screen | `Right Click` or `T` | `Y` (Xbox) / `Triangle` (PS) / `X` (Switch) |
| Quick-Teleport Stations | `1` – `8` | D-Pad |
| Settings | `F10` | `Menu` / `Options` / `+` / `Start` |
| Exit Prompt | `F12` | `View` / `Select` / `Share` |
| Close Panel / Step Back | `Esc` | `B` (Xbox) / `Circle` (PS) / `A` (Switch) |

See the included `USER_GUIDE.md` in each download for full setup, Hercules configuration, and operating instructions.

---

## Special Thanks

A huge thank you to **Rudi**, **misterspock1**, **MarXtevens**, and the awesome community on the **Mainframe Enthusiasts** Discord server — you've been helpful, supportive, and extraordinarily patient throughout this project!

---

## Credits & Acknowledgments

This project stands on the shoulders of decades of mainframe emulation and preservation work by their respective creators and communities:

- **Hercules** (SDL-Hercules / Hyperion) — created by Roger Bowler, Jay Maynard, the SDL-Hercules team, and contributors.
- **MVS 3.8j Tur(n)key 5 (TK5)** — Rob Prins, Jürgen Winkelmann (TK4-), Volker Bandke (TK3), and the MVS hobbyist community.
- **VM/370 Community Edition (VM/370-CE)** — the VM/370-CE maintainers and community.
- **IBM Plex Mono** — IBM Corporation.
- **PDFium** — PDFium authors / Google.

*IBM, System/370, MVS, VM/370, and related model numbers are trademarks of International Business Machines Corporation. This is an independent hobbyist project and is not affiliated with or endorsed by IBM.*
