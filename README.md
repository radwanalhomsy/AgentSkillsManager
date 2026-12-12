# Agent Skills Manager

A VB.NET Windows Forms application for detecting installed AI agents, scanning, validating, previewing, and installing Agent Skills (`SKILL.md`).

![Agent Skills Manager screenshot](docs/screenshot.png)

## Install (Windows)

Download the latest `AgentSkillsManager-1.0.0-x64.msi` from the [Releases page](https://github.com/radwanalhomsy/AgentSkillsManager/releases) and run it. The MSI installs to `C:\Program Files\Agent Skills Manager` with Start Menu and desktop shortcuts, and requires no separate .NET runtime (self-contained win-x64 build).

Uninstall through **Settings > Apps > Installed apps** or **Add or remove programs**.

## Requirements (building from source)
- Windows 10/11
- Visual Studio 2022/2026 with the .NET desktop development workload
- .NET 8 SDK (or update the target framework in the project file)
- WiX Toolset v5 for the MSI: `dotnet tool install --global wix`

## Open and run
1. Clone or download the repository.
2. Open `AgentSkillsManager.vbproj` in Visual Studio.
3. Restore/build and run.
4. Select a skills root folder and click **Scan skills**.

## Build the MSI

```powershell
.\installer\build-installer.ps1 -Version 1.0.0
```

This publishes a self-contained `win-x64` build to `publish\win-x64` and writes the installer to `dist\AgentSkillsManager-1.0.0-x64.msi`.


## Current behavior
- Detects installed agent applications (Claude Code, OpenCode, GitHub Copilot, Codex, Gemini CLI, Cursor, Windsurf, LM Studio/Bionic, Cline, Roo Code, Continue, Goose, Amp, Qoder, Trae, Kiro, Antigravity, OpenClaw, and the shared `~/.agents/skills` folder) using skill folders, config folders, PATH commands, VS Code extensions, installed program folders, and the Windows uninstall registry.
- Adds each detected agent's skills folder to the **Skills root folder** dropdown automatically. Choose one agent or **All detected agent folders** and scan everything in one pass.
- **Detect** re-runs detection on demand; detection also runs automatically when the window opens.
- Recursively discovers files named exactly `SKILL.md`.
- Scans on a background thread with live folder/skill counts, a busy progress bar, and a **Cancel scan** action.
- Reads YAML frontmatter and checks required `name` and `description`.
- Checks the recommended portable skill-name format (lowercase letters, digits, hyphens; up to 64 chars) and description length (up to 1024 chars).
- Estimates whether a skill needs internet access, using `requires_internet` / `requires_network` frontmatter values plus heuristics over `SKILL.md` and common script/text files. Results are shown as **required**, **possibly required**, or **not detected** and marked in the skill list.
- Search and category filters with validation status in the skill list.
- Theme button cycles **System -> Light -> Dark**; System follows the Windows app theme.
- Shows the full Markdown source in the right pane.
- Copies the complete skill directory (including references/scripts/assets) to the selected detected agent's skills folder or another chosen folder, refusing to overwrite an existing skill.
- Exports a ZIP for ChatGPT's Skills upload flow.

## Agent notes
- The **Install target** dropdown lists every detected agent with its skills folder. Select an agent to fill in the destination automatically; choose **Custom folder...** to override it.
- Common personal skills folders: Claude Code `%USERPROFILE%\.claude\skills`, OpenCode `%USERPROFILE%\.config\opencode\skills`, GitHub Copilot `%USERPROFILE%\.copilot\skills`, Codex `%USERPROFILE%\.codex\skills`, Gemini CLI `%USERPROFILE%\.gemini\skills`, Cursor `%USERPROFILE%\.cursor\skills`, Windsurf `%USERPROFILE%\.codeium\windsurf\skills`, LM Studio/Bionic `%USERPROFILE%\.lmstudio\skills`, and the shared `%USERPROFILE%\.agents\skills`.
- Detection is best-effort: if an agent is installed in an unusual location or uses a custom skills folder, use **Browse...** to select it manually.
- ChatGPT: the ZIP is an export package, not a direct install. Import it through ChatGPT's Skills interface where available.

## Compatibility caveat
The app validates the portable Agent Skills core (`name`, `description`, Markdown body). A valid file is a strong format-level compatibility signal, not a guarantee that every host feature, script, tool, or frontmatter extension is supported. Agent-specific extensions and execution capabilities may differ.

Internet detection is a heuristic over text and script patterns, not a sandboxed runtime check. A skill marked **not detected** may still reach the network through compiled binaries, obfuscated code, or behavior outside the scanned files. A skill marked **required** may only need the connection during setup. Use the result as a hint for local-model compatibility, not as a guarantee.

## Suggested next improvements
- Full YAML parser and stricter spec validation.
- Sort controls and saved filter state.
- Duplicate detection and safe overwrite/update workflow.
- Install one skill to multiple detected agents at once.
- Uninstall and backup/restore.
- Markdown rendering instead of source-text preview.
