# TermDeck

TermDeck is a desktop workspace for running several AI coding agent sessions in one window. Each session is a terminal pane. You can start Claude or Codex in a pane with one click, point a pane at a project folder, and keep notes and a to-do list beside the terminals.

This repository is the macOS version. A Windows version is the one I use daily, and its source is being cleaned up.

## What works

- **Automatic project memory.** After each Claude reply, TermDeck saves a one-line outcome. With each new prompt it gives Claude saved notes from that project that match the prompt, so sessions pick up where the last one left off. You can also add, pin and delete notes by hand. This is running daily in the Windows version and needs manual setup on the Mac port (see Status).
- **One-click Claude or Codex.** The "Terminal" dialog can open a pane that starts Claude or Codex straight away. TermDeck stores each pane's session, so when you reopen the app those panes resume the same Claude or Codex session.
- **Terminal panes.** Open several terminals side by side. Each pane runs its own login shell. Panes can be renamed, closed, resized and dragged into a new order. Copy and paste work from the keyboard and the right mouse button.
- **Connect Project.** Pick a folder with the macOS folder picker and the selected pane reopens in that folder.
- **To-do list.** A simple "Upcoming" list in the side panel.
- **Customization.** Accent color, background, terminal text color, cursor color and blink, and font sizes.
- **Machine Routing over SSH.** A switch that makes new terminals open on another computer. It works by starting the pane with an `ssh` command to a login you enter in the dialog (`user@host`), with an optional start folder. It uses the `ssh` already on your Mac and your existing keys. It is written for a Windows PC as the remote machine. Tested against one Windows PC.
- **Saved state.** Panes, theme, notes and to-dos are saved to `~/Library/Application Support/TermDeck/state.json` and restored on start.

## Build and run

You need a Mac with Apple Silicon and the [.NET 8 SDK](https://dotnet.microsoft.com/download).

```
./build-mac.sh
open ./out/TermDeck.app
```

The first build downloads the Photino.NET package, so it needs an internet connection. The app is not signed or notarized, so macOS may warn you when you open it.

To use the one-click agent buttons, the `claude` and `codex` commands must already be installed and on your path.

## How it is built

- **Window:** [Photino.NET](https://github.com/tryphotino/photino.NET) 4.0.16, which opens a native macOS window around the system web view.
- **Host:** a small .NET 8 program (`TermDeck.MacHost`). It runs a web server on `127.0.0.1` only, on a free port, and talks to the screen over a WebSocket.
- **Screen:** plain HTML, CSS and JavaScript in `TermDeck.MacHost/wwwroot`, with no framework.
- **Terminal display:** [xterm.js](https://xtermjs.org/) 5.5.0.
- **Shell:** each pane runs `zsh` through the macOS `script` command so that programs see a real terminal.
- **Folder picker:** the macOS dialog, opened through `osascript`.

`PORT-NOTES.md` describes how the Windows host pieces were replaced for macOS.

## Status

This is a first working port. Not done yet on the Mac:

- **Memory hook setup.** You register `memory-hook.js` with Claude Code yourself, and the script still expects the Windows folder layout.
- **Browser panel.** The button only shows a message.
- **Live task tracking.** The cards guess a pane's stage from terminal output instead of reading the agent's session log.
- **Installer.** No signed build and no installer.

## License

MIT. See `LICENSE`.

## Credits

- [xterm.js](https://github.com/xtermjs/xterm.js), MIT License. A copy is included in `TermDeck.MacHost/wwwroot/xterm` with its license file.
- [Photino.NET](https://github.com/tryphotino/photino.NET), Apache License 2.0, fetched by the build.
- [.NET](https://dotnet.microsoft.com/) and ASP.NET Core, MIT License.
