# TermDeck Mac port notes

The existing TermDeck screen is preserved from the Windows version.

The Windows host depended on WPF, WebView2, and ConPTY. The Mac host replaces only those host layers:

- WPF/WebView2 window -> Photino.NET native macOS window using WKWebView.
- `window.chrome.webview` -> a compatibility bridge (`termdeck-bridge.js`) over a localhost WebSocket.
- ConPTY -> macOS `script(1)` PTY wrapper around an interactive login zsh.
- Windows folder picker -> macOS folder picker via `osascript`.
- `%LOCALAPPDATA%/TermDeck/state.json` -> macOS Application Support `TermDeck/state.json`.

The original `app.js`, `styles.css`, xterm assets, imagery, dialogs, task radar, panes, TODOs, and Memory UI remain the original frontend.
