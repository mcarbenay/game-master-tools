// The link between the page of a game and the table, and the look of Viginti.
// How to use it: https://github.com/viginti-app/game-server-template.
(() => {
  const table = window.parent;
  const listeners = new Set();
  let state = null;
  let waiting = null;

  const look = document.createElement('link');
  look.rel = 'stylesheet';
  look.href = new URL('design/index.css', document.currentScript.src).href;
  document.head.prepend(look);
  document.documentElement.dataset.theme = 'table';

  const tell = (message) => table.postMessage({ viginti: 1, ...message }, '*');

  window.addEventListener('message', ({ source, data }) => {
    if (source !== table || data?.viginti !== 1) return;
    if (data.type === 'state') {
      state = data.state;
      document.documentElement.lang = state.language;
      listeners.forEach((listener) => listener(state));
    }
    if (data.type === 'played') {
      waiting?.(data.accepted);
      waiting = null;
    }
  });

  window.viginti = {
    /** Calls the listener with the state of the match, now and after each change. Returns how to stop it. */
    onState(listener) {
      listeners.add(listener);
      if (state) listener(state);
      return () => void listeners.delete(listener);
    },
    /** Sends a move. Answers false when it was refused, and the table then shows why. One at a time. */
    play(move) {
      if (waiting) return Promise.resolve(false);
      return new Promise((resolve) => {
        waiting = resolve;
        tell({ type: 'play', move });
      });
    },
  };

  // On a phone, the page takes the height of what it shows.
  const measure = () => tell({ type: 'height', height: Math.ceil(document.documentElement.getBoundingClientRect().height) });
  new ResizeObserver(measure).observe(document.documentElement);
  tell({ type: 'ready' });
})();
