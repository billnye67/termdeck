(() => {
  const listeners = new Set();
  let socket;
  const queue = [];

  function emit(data) {
    for (const listener of listeners) {
      try { listener({ data }); } catch (e) { console.error(e); }
    }
  }

  function connect() {
    const scheme = location.protocol === 'https:' ? 'wss:' : 'ws:';
    socket = new WebSocket(`${scheme}//${location.host}/bridge`);
    socket.onopen = () => {
      while (queue.length) socket.send(JSON.stringify(queue.shift()));
    };
    socket.onmessage = event => {
      try { emit(JSON.parse(event.data)); }
      catch { emit(event.data); }
    };
    socket.onclose = () => setTimeout(connect, 500);
  }

  const webview = {
    postMessage(message) {
      if (socket && socket.readyState === WebSocket.OPEN) socket.send(JSON.stringify(message));
      else queue.push(message);
    },
    addEventListener(type, listener) {
      if (type === 'message') listeners.add(listener);
    },
    removeEventListener(type, listener) {
      if (type === 'message') listeners.delete(listener);
    }
  };

  window.chrome ??= {};
  window.chrome.webview = webview;
  connect();
})();
