# IBM System/370 Computer Room

**Step back onto the raised floor.**

*IBM System/370 Computer Room* is a live, walkable 3D 1970s mainframe data center for **Windows x64** and **Linux x64** that connects to your **emulated Hercules** System/370 environment — complete with blinking operator consoles, clattering line printers, spinning 9-track tape reels, reference manuals, and a resident computer-room cat.

> **Latest Release:** [Download v1.0 on GitHub Releases](https://github.com/SComps/ComputerRoom/releases)

---

## Highlights

- **Interactive Emulated Hardware**  
  Walk up to live **IBM System/370**, **3279 color terminals**, **3420 tape drives**, **2314 / 3350 / 3380 / 3390 DASD**, **3505 / 3525 card reader & punch**, **1403 / 3211 / 3203 line printers**, and an **IBM 3287** cluster printer — all driven by real-time Hercules telemetry.
- **Built-In TN3270 / TN3270E Terminals**  
  Click any 3279 terminal to operate emulated MVS, VM, or remote Hercules hosts right inside the room, with authentic **Model 2–5** geometry, **Insert mode**, **PF / PA / SysReq** keys, per-terminal saved connections, and smooth mouse-wheel camera zoom.
- **Authentic Printing & Built-In PDF Viewer**  
  Hear exact line-by-line 1403 chain impacts and 3287 dot-matrix passes, automatically render printouts to **IBM Plex Mono** greenbar, bluebar, or plain-paper **PDFs**, and read them directly in the built-in **PDFium** viewer.
- **Walkable Reference Manuals Bookshelf**  
  Browse local `.pdf`, `.txt`, and `.md` mainframe manuals right from the computer room rack (configurable in **F10 Settings**).
- **1970s Raised-Floor Atmosphere**  
  Fluorescent troffers, CRAC cooling units, walnut observation hallway, System/370 architecture wall chart, vintage sysprog details — and **Patch**, the computer-room cat (who naps on warm hardware until a 1403 starts hammering).
- **Independent Audio Mix Controls**  
  Adjust **Master**, **Printers**, and **AC / Mainframe Fans** volumes independently (or **Mute All**) live from **F10 Settings**.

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

| Input | Action |
| :--- | :--- |
| `W` `A` `S` `D` + Mouse | Walk around the computer room |
| `Left Click` / `E` | Interact with the device you're aiming at |
| `Mouse Wheel` / `Middle Click` | Smooth zoom in/out along view / reset zoom |
| `1` – `8` | Quick-teleport to major computer room stations |
| `F10` | Open Settings (Hercules, Printers/PDF, Manuals, Audio Mix, Terminal Connections) |
| `Esc` | Close active panel or release mouse cursor |

See [USER_GUIDE.md](USER_GUIDE.md) for full setup, Hercules configuration, and operating instructions.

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
