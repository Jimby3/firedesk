import { render } from 'preact';
import { useEffect, useState } from 'preact/hooks';
import { App } from './App';
import { connect, type PcState, type Status } from './connection';
import './styles.css';

function Root() {
  const [pc, setPc] = useState<PcState | null>(null);
  const [status, setStatus] = useState<Status>('connecting');
  const [conn, setConn] = useState<ReturnType<typeof connect>>();
  useEffect(() => {
    const c = connect(`ws://${location.host}/ws`, setPc, setStatus);
    setConn(c);
    return c.close;
  }, []);
  return <App media={pc?.media ?? null} volume={pc?.volume ?? null} status={status}
    send={(id, target, value) => conn?.send(id, target, value)} onPaired={() => conn?.retry()} />;
}

// Press feedback on pointerdown, before the click lands.
document.addEventListener('pointerdown', e => (e.target as Element).closest('button')?.classList.add('pressed'));
for (const t of ['pointerup', 'pointercancel', 'pointerleave'])
  document.addEventListener(t, () => document.querySelectorAll('.pressed').forEach(b => b.classList.remove('pressed')));

render(<Root />, document.getElementById('root')!);
