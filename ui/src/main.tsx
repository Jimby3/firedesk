import { render } from 'preact';
import { useEffect, useState } from 'preact/hooks';
import { App } from './App';
import { connect, type MediaState, type Status } from './connection';
import './styles.css';

function Root() {
  const [media, setMedia] = useState<MediaState | null>(null);
  const [status, setStatus] = useState<Status>('connecting');
  const [conn, setConn] = useState<ReturnType<typeof connect>>();
  useEffect(() => {
    const c = connect(`ws://${location.host}/ws`, setMedia, setStatus);
    setConn(c);
    return c.close;
  }, []);
  return <App media={media} status={status} send={id => conn?.send(id)} onPaired={() => conn?.retry()} />;
}

// Press feedback on pointerdown, before the click lands.
document.addEventListener('pointerdown', e => (e.target as Element).closest('button')?.classList.add('pressed'));
for (const t of ['pointerup', 'pointercancel', 'pointerleave'])
  document.addEventListener(t, () => document.querySelectorAll('.pressed').forEach(b => b.classList.remove('pressed')));

render(<Root />, document.getElementById('root')!);
