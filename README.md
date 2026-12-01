# TermDeck

TermDeck is a desktop workspace for running several AI coding agent sessions in one window. Each session is a terminal pane. You can start Claude or Codex in a pane with one click, point a pane at a project folder, and keep notes and a to-do list beside the terminals.

This repository is the macOS version. A Windows version is the one I use daily, and its source is being cleaned up.

## What works

- **Terminal panes.** Open several terminals side by side. Each pane runs its own login shell. Panes can be renamed, closed, resized and dragged into a new order. Copy and paste work from the keyboard and the right mouse button.
- **One-click Claude or Codex.** The "Terminal" dialog can open a pane that starts Claude or Codex straight away. TermDeck stores each pane's session, so when you reopen the app those panes resume the same Claude or Codex session.
- **Connect Project.** Pick a folder with the macOS folder picker and the selected pane reopens in that folder.
- **Memory notes.** Write short notes that are kept with TermDeck, either for all projects or for the current project folder. Notes can be pinned and deleted. A small script (`memory-hook.js`) can also be registered as a Claude Code hook: it saves a one-line outcome after each Claude reply and hands Claude up to four relevant notes with each prompt. See Status for what is not finished here.
- **To-do list.** A simple "Upcoming" list in the side panel.
- **Customization.** Accent color, background, terminal text color, cursor color and blink, and font sizes.
- **Machine Routing over SSH.** A switch that makes new terminals open on another computer. It works by starting the pane with an `ssh` command to a login you enter in the dialog (`user@host`), with an optional start folder. It uses the `ssh` already on your Mac and your existing keys. It is written for a Windows PC as the remote machine.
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

This is a first working port, not a finished product. Not done yet:

- **Browser panel.** The Browser button exists but only shows a message on macOS.
- **Terminal resize.** The pane resizes on screen, but the new size is not passed to the shell after it starts.
- **Live task tracking.** The side panel shows a card per pane with a stage and a progress bar. On macOS the host does not read the agents' session logs yet, so the cards fall back to guessing from words in the terminal output.
- **Memory hook setup.** Nothing registers `memory-hook.js` with Claude Code for you. The script was written for the Windows folder layout and has not been adapted to where the Mac version keeps its state file.
- **Codex and memory.** The Memory dialog says Codex receives relevant notes at launch. That is not implemented; Codex is started with a plain `codex` command.
- **Machine Routing.** Only tested by the author against one Windows PC. There is no machine picker and no setup help for SSH.
- **Packaging.** No signed build and no installer.

## License

MIT. See `LICENSE`.

## Credits

- [xterm.js](https://github.com/xtermjs/xterm.js), MIT License. A copy is included in `TermDeck.MacHost/wwwroot/xterm` with its license file.
- [Photino.NET](https://github.com/tryphotino/photino.NET), Apache License 2.0, fetched by the build.
- [.NET](https://dotnet.microsoft.com/) and ASP.NET Core, MIT License.
