export type MediaState = {
  title: string | null; artist: string | null; album: string | null;
  status: 'playing' | 'paused' | 'stopped' | 'none';
  artKey: string | null; positionMs: number; durationMs: number;
  app?: string | null;
};
export type VolumeLevel = { level: number; muted: boolean };
export type AppVolume = { key: string; name: string; level: number; muted: boolean };
export type Output = { key: string; name: string; active: boolean };
export type VolumeState = { master: VolumeLevel; apps: AppVolume[]; playing: string | null; outputs?: Output[] | null };
export type PcState = { media: MediaState; volume: VolumeState | null };
export type Status = 'connecting' | 'open' | 'reconnecting' | 'unpaired';

const BACKOFF_MS = [500, 1000, 2000, 5000];
/** The PC pings every 10 s. This much silence means the link is dead. */
const SILENCE_MS = 25000;
const UNPAIRED = 4401;

/** One WebSocket to the companion. Reconnects forever with backoff, except when unpaired. */
export function connect(
  url: string,
  onState: (s: PcState) => void,
  onStatus: (s: Status) => void,
  socketFactory: (u: string) => WebSocket = u => new WebSocket(u),
) {
  let ws: WebSocket, tries = 0, closed = false, req = 0;
  let retryTimer: ReturnType<typeof setTimeout> | undefined;
  let watchdog: ReturnType<typeof setTimeout> | undefined;

  const reconnect = () => {
    clearTimeout(watchdog);
    onStatus('reconnecting');
    retryTimer = setTimeout(open, BACKOFF_MS[Math.min(tries++, BACKOFF_MS.length - 1)]);
  };
  const feed = () => {
    clearTimeout(watchdog);
    // A dead link may never fire close, so drop the socket and reconnect ourselves.
    watchdog = setTimeout(() => { ws.onclose = null; ws.close(); reconnect(); }, SILENCE_MS);
  };
  const open = () => {
    ws = socketFactory(url);
    feed();
    ws.onopen = () => { tries = 0; feed(); onStatus('open'); };
    ws.onmessage = e => {
      feed();
      try {
        const m = JSON.parse(e.data);
        if (m.type === 'state') onState({ media: m.media, volume: m.volume ?? null });
      } catch { /* ignore bad frames */ }
    };
    ws.onclose = e => {
      if (closed) return;
      if (e?.code === UNPAIRED) { clearTimeout(watchdog); onStatus('unpaired'); return; }
      reconnect();
    };
  };
  onStatus('connecting');
  open();
  return {
    send(id: string, target?: string, value?: number) {
      if (ws.readyState === 1) ws.send(JSON.stringify({ type: 'action', id, req: ++req, target, value }));
    },
    retry() { clearTimeout(retryTimer); tries = 0; onStatus('connecting'); open(); },
    close() { closed = true; clearTimeout(retryTimer); clearTimeout(watchdog); ws.close(); },
  };
}
