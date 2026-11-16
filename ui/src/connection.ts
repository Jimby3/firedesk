export type MediaState = {
  title: string | null; artist: string | null; album: string | null;
  status: 'playing' | 'paused' | 'stopped' | 'none';
  artKey: string | null; positionMs: number; durationMs: number;
};
export type Status = 'connecting' | 'open' | 'reconnecting';

const BACKOFF_MS = [500, 1000, 2000, 5000];

/** One WebSocket to the companion. Reconnects forever with backoff. */
// shortcut: no heartbeat, so a silent Wi-Fi drop waits for the browser to notice; add ping in Slice 2.
export function connect(
  url: string,
  onState: (m: MediaState) => void,
  onStatus: (s: Status) => void,
  socketFactory: (u: string) => WebSocket = u => new WebSocket(u),
) {
  let ws: WebSocket, tries = 0, closed = false, req = 0;
  let timer: ReturnType<typeof setTimeout> | undefined;
  const open = () => {
    ws = socketFactory(url);
    ws.onopen = () => { tries = 0; onStatus('open'); };
    ws.onmessage = e => {
      try {
        const m = JSON.parse(e.data);
        if (m.type === 'state') onState(m.media);
      } catch { /* ignore bad frames */ }
    };
    ws.onclose = () => {
      if (closed) return;
      onStatus('reconnecting');
      timer = setTimeout(open, BACKOFF_MS[Math.min(tries++, BACKOFF_MS.length - 1)]);
    };
  };
  onStatus('connecting');
  open();
  return {
    send(id: string) {
      if (ws.readyState === 1) ws.send(JSON.stringify({ type: 'action', id, req: ++req }));
    },
    close() { closed = true; clearTimeout(timer); ws.close(); },
  };
}
