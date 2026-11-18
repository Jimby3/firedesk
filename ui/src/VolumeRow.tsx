import { useEffect, useRef, useState } from 'preact/hooks';
import type { ComponentChildren } from 'preact';
import type { Send } from './App';

/** At most one volume.set per this many ms while dragging. The last value always goes out. */
export const THROTTLE_MS = 60;
/** Show the local value this long after the last input, so stale PC state does not pull the thumb back. */
export const HOLD_MS = 1000;

const SPEAKER = 'M3 9v6h4l5 5V4L7 9H3zm13.5 3A4.5 4.5 0 0 0 14 7.97v8.05c1.48-.73 2.5-2.25 2.5-4.02zM14 3.23v2.06c2.89.86 5 3.54 5 6.71s-2.11 5.85-5 6.71v2.06c4.01-.91 7-4.49 7-8.77s-2.99-7.86-7-8.77z';
const SPEAKER_OFF = 'M16.5 12A4.5 4.5 0 0 0 14 7.97v2.21l2.45 2.45c.03-.2.05-.41.05-.63zm2.5 0c0 .94-.2 1.82-.54 2.64l1.51 1.51A8.8 8.8 0 0 0 21 12c0-4.28-2.99-7.86-7-8.77v2.06c2.89.86 5 3.54 5 6.71zM4.27 3 3 4.27 7.73 9H3v6h4l5 5v-6.73l4.25 4.25c-.67.52-1.42.93-2.25 1.18v2.06a8.99 8.99 0 0 0 3.69-1.81L19.73 21 21 19.73l-9-9L4.27 3zM12 4 9.91 6.09 12 8.18V4z';

type Props = { name: string; target: string | null; level: number; muted: boolean; disabled: boolean; send: Send; vertical?: boolean; icon?: ComponentChildren };

/** One volume control: mute button, name, slider, percent. target is "master" or an app key. vertical stacks it as a column. icon replaces the speaker. */
export function VolumeRow({ name, target, level, muted, disabled, send, vertical = false, icon }: Props) {
  const [local, setLocal] = useState<number | null>(null);
  const lastSent = useRef(0);
  const pending = useRef<number | null>(null);
  const trail = useRef<ReturnType<typeof setTimeout>>();
  const hold = useRef<ReturnType<typeof setTimeout>>();
  useEffect(() => () => { clearTimeout(trail.current); clearTimeout(hold.current); }, []);

  const flush = () => {
    trail.current = undefined;
    if (pending.current === null || !target) return;
    send('volume.set', target, pending.current);
    pending.current = null;
    lastSent.current = Date.now();
  };
  const onInput = (e: Event) => {
    const v = Number((e.currentTarget as HTMLInputElement).value) / 100;
    setLocal(v);
    pending.current = v;
    clearTimeout(hold.current);
    hold.current = setTimeout(() => setLocal(null), HOLD_MS);
    const wait = THROTTLE_MS - (Date.now() - lastSent.current);
    if (wait <= 0) { clearTimeout(trail.current); flush(); }
    else if (!trail.current) trail.current = setTimeout(flush, wait);
  };

  const pct = Math.round((local ?? level) * 100);
  return (
    <div class={`vol${vertical ? ' vert' : ''}${muted ? ' muted' : ''}`}>
      <button class="vol-icon" aria-label={`${muted ? 'Unmute' : 'Mute'} ${name}`} disabled={disabled}
        onClick={() => target && send('volume.mute', target, muted ? 0 : 1)}>
        {icon
          ? <>{icon}{muted && <svg class="vol-badge" viewBox="0 0 24 24" aria-hidden="true"><path d={SPEAKER_OFF} /></svg>}</>
          : <svg viewBox="0 0 24 24" aria-hidden="true"><path d={muted ? SPEAKER_OFF : SPEAKER} /></svg>}
      </button>
      <span class="vol-name">{name}</span>
      <input type="range" min={0} max={100} step={1} value={pct} disabled={disabled}
        aria-label={`${name} volume`} style={{ '--p': `${pct}%` }} onInput={onInput} />
      <span class="vol-pct">{pct}</span>
    </div>
  );
}
