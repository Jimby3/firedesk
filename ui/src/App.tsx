import { useEffect, useMemo, useRef, useState } from 'preact/hooks';
import { PairScreen } from './PairScreen';
import { VolumeRow } from './VolumeRow';
import { Mixer } from './Mixer';
import type { MediaState, Status, VolumeState } from './connection';

const ICON = {
  prev: 'M6 6h2v12H6zm3.5 6 8.5 6V6z',
  pause: 'M6 5h4v14H6zm8 0h4v14h-4z',
  play: 'M8 5v14l11-7z',
  next: 'M16 6h2v12h-2zM6 18l8.5-6L6 6z',
};
const Icon = ({ d }: { d: string }) => <svg viewBox="0 0 24 24" aria-hidden="true"><path d={d} /></svg>;

const STATUS_TEXT: Record<Status, string> = { connecting: 'Connecting', open: 'Connected', reconnecting: 'Reconnecting', unpaired: 'Not paired' };
const EXIT_HOLD_MS = 3000;
const PAGES = ['Media', 'Mixer', 'Macros'];

declare global { interface Window { FireDesk?: { exit(): void } } }

const time = (ms: number) => {
  const s = Math.floor(ms / 1000);
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
};

function useNow(ms: number) {
  const [now, setNow] = useState(Date.now());
  useEffect(() => { const t = setInterval(() => setNow(Date.now()), ms); return () => clearInterval(t); }, [ms]);
  return now;
}

export type Send = (id: string, target?: string, value?: number) => void;
type Props = { media: MediaState | null; volume?: VolumeState | null; status: Status; send: Send; onPaired?: () => void };

/** Hold the clock for 3 s to leave kiosk mode (only inside the tablet shell). */
function useExitHold() {
  const timer = useRef<ReturnType<typeof setTimeout>>();
  const cancel = () => clearTimeout(timer.current);
  const start = () => {
    cancel();
    timer.current = setTimeout(() => { if (confirm('Exit FireDesk?')) window.FireDesk?.exit(); }, EXIT_HOLD_MS);
  };
  return { onPointerDown: start, onPointerUp: cancel, onPointerLeave: cancel, onPointerCancel: cancel };
}

// Browsers give Windows tiny video thumbnails (150x83). Show them at most 2x size, uncropped.
function capArt(e: Event) {
  const i = e.currentTarget as HTMLImageElement;
  i.style.setProperty('--w', `${i.naturalWidth * 2}px`);
  i.style.setProperty('--h', `${i.naturalHeight * 2}px`);
}

export function App({ media, volume = null, status, send, onPaired = () => {} }: Props) {
  const now = useNow(1000);
  const exitHold = useExitHold();
  const receivedAt = useMemo(() => Date.now(), [media]);
  const m = media ?? { title: null, artist: null, album: null, status: 'none', artKey: null, positionMs: 0, durationMs: 0 };
  const idle = m.status === 'none';
  const live = status === 'open' && !idle;
  const pos = Math.min(m.durationMs, m.positionMs + (m.status === 'playing' ? now - receivedAt : 0));
  const pct = m.durationMs ? (pos / m.durationMs) * 100 : 0;
  const sub = [m.artist, m.album].filter(Boolean).join(' · ');
  const playing = m.status === 'playing';
  const vinyl = /spotify/i.test(m.app ?? '');
  const volOn = status === 'open' && volume !== null;
  const app = volume?.apps.find(a => a.key === volume.playing) ?? null;
  const pages = useRef<HTMLElement>(null);
  const [pageIdx, setPageIdx] = useState(0);

  return (
    <div class="app">
      <header class="bar">
        <span class="status"><span class={status === 'open' ? 'dot ok' : 'dot warn'} />{STATUS_TEXT[status]}</span>
        <span class="clock" aria-label="Clock, hold to exit" {...exitHold}>
          {new Date(now).toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' })}
        </span>
      </header>
      {status === 'unpaired' ? <main class="page"><PairScreen onPaired={onPaired} /></main> :
      <main class="pages" ref={pages}
        onScroll={e => setPageIdx(Math.round(e.currentTarget.scrollLeft / e.currentTarget.clientWidth))}>
      <section class="page" aria-label="Media">
        <div class="media">
          {m.artKey || vinyl
            ? <div class={vinyl ? `art vinyl${playing ? ' spin' : ''}` : 'art'}>
                {m.artKey && <img class="art-img" src={`/art/${m.artKey}`} alt="Album art" onLoad={capArt} />}
                {m.artKey && <img class="art-bg" src={`/art/${m.artKey}`} alt="" aria-hidden="true" />}
              </div>
            : <div class="art art-placeholder" role="img" aria-label="No album art" />}
          <div class="meta">
            <h1>{idle ? 'Nothing playing' : m.title}</h1>
            <p>{idle ? 'Start music on the PC' : sub}</p>
            <div class="seek">
              <div class="track"><i style={{ width: `${pct}%` }} /></div>
              <div class="times"><span>{time(pos)}</span><span>{time(m.durationMs)}</span></div>
            </div>
            <div class="controls">
              <button class="btn" aria-label="Previous" disabled={!live} onClick={() => send('media.previous')}><Icon d={ICON.prev} /></button>
              <button class="btn play" aria-label={playing ? 'Pause' : 'Play'} disabled={!live} onClick={() => send('media.playPause')}>
                <Icon d={playing ? ICON.pause : ICON.play} />
              </button>
              <button class="btn" aria-label="Next" disabled={!live} onClick={() => send('media.next')}><Icon d={ICON.next} /></button>
            </div>
            <div class="vols">
              <VolumeRow name="PC" target="master" level={volume?.master.level ?? 0} muted={volume?.master.muted ?? false}
                disabled={!volOn} send={send} />
              <VolumeRow key={app?.key ?? 'none'} name={app?.name ?? 'No app playing'} target={app?.key ?? null}
                level={app?.level ?? 0} muted={app?.muted ?? false} disabled={!volOn || !app} send={send} />
            </div>
          </div>
        </div>
      </section>
      <section class="page" aria-label="Mixer">
        <Mixer volume={volume} disabled={!volOn} send={send} />
      </section>
      <section class="page empty" aria-label="Macros">
        <h2>Macros</h2>
        <p>PC shortcuts and app launchers come here next.</p>
      </section>
      </main>}
      {status !== 'unpaired' &&
        <nav class="nav">
          {PAGES.map((name, i) => (
            <button key={name} aria-current={i === pageIdx}
              onClick={() => pages.current!.scrollTo({ left: i * pages.current!.clientWidth, behavior: 'smooth' })}>
              {name}
            </button>
          ))}
        </nav>}
    </div>
  );
}
