# GitHub Actions & SignPath Foundation Setup

The release workflow at `.github/workflows/release.yml` builds **Windows x64**, **Linux x64**, and **ComputerRoom.Agent** on GitHub-hosted runners, performs two-stage Authenticode code signing via **SignPath Foundation**, and publishes all release artifacts + `SHA256SUMS` to GitHub Releases.

---

## 1. Required GitHub Secrets (for Unity CI Builds)
Go to **GitHub Repo -> Settings -> Secrets and variables -> Actions -> Secrets** and add:

| Secret | Description |
|---|---|
| `UNITY_LICENSE` | Contents of your Unity Personal `.ulf` license file (see [GameCI Activation](https://game.ci/docs/github/activation)) |
| `UNITY_EMAIL` | Your Unity account email (optional when using `.ulf` personal license) |
| `UNITY_PASSWORD` | Your Unity account password (optional when using `.ulf` personal license) |

---

## 2. SignPath Foundation Secrets & Variables (Once Approved)
SignPath signing is automatically skipped until `SIGNPATH_API_TOKEN` is configured, so you can test the full CI build right away. Once SignPath Foundation approves your project:

### Repository Secret
| Secret | Description |
|---|---|
| `SIGNPATH_API_TOKEN` | SignPath CI user API token (from SignPath Project -> Signing Policies -> CI User) |

### Repository Variables (**Settings -> Secrets and variables -> Actions -> Variables**)
| Variable | Default / Example |
|---|---|
| `SIGNPATH_ORG_ID` | Your SignPath Organization ID (GUID) |
| `SIGNPATH_PROJECT_SLUG` | `computer-room` (must match your SignPath project slug) |
| `SIGNPATH_SIGNING_POLICY` | `release-signing` (must match your SignPath signing policy slug) |
| `SIGNPATH_APP_ARTIFACT_CONFIG` | `windows-app-binaries` (ZIP artifact configuration signing `*.exe` and `*.dll`) |
| `SIGNPATH_INSTALLER_ARTIFACT_CONFIG` | `windows-installers` (ZIP artifact configuration signing `ComputerRoom-Setup-*.exe`) |

---

## 3. One-Time Base Mainframe Bundles Upload (for Full TK5 & VM/370-CE)
Because `mvs-tk5/`, `VM370CE.V1.R1.2/`, and `herc-http-root/` are gitignored, run this once locally so GitHub-hosted runners can package the Full TK5 and VM/370-CE editions (if skipped, CI automatically falls back to `ViewerOnly`):

```powershell
.\Packaging\Upload-Base-Bundles.ps1
```

---

## 4. Running a Signed Release
- Go to **Actions -> Build, Sign (SignPath), and Publish Release -> Run workflow**, or push a `v*` tag (e.g., `v1.2.1`).
- Stage 1 signs `ComputerRoom.exe`, `UnityCrashHandler64.exe`, and `ComputerRoom.Agent.exe`/`.dll` **before** packaging the portable ZIPs and Inno Setup installers.
- Stage 2 signs the compiled `ComputerRoom-Setup-*.exe` installers **before** generating `SHA256SUMS` and uploading to the GitHub Release.
