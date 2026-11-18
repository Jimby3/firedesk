import { useState } from 'preact/hooks';
import { VolumeRow } from './VolumeRow';
import type { Send } from './App';
import type { AppVolume, VolumeState } from './connection';

/** App icon from the PC. A first-letter tile when the PC has none. */
function AppIcon({ app }: { app: AppVolume }) {
  const [failed, setFailed] = useState(false);
  return failed
    ? <span class="app-letter" aria-hidden="true">{(app.name[0] ?? '?').toUpperCase()}</span>
    : <img class="app-icon" src={`/icon/${encodeURIComponent(app.key)}`} alt="" onError={() => setFailed(true)} />;
}

type Props = { volume: VolumeState | null; disabled: boolean; send: Send };

/** Output switch on top, then the PC master column, a divider, and one column per app with an audio session, in PC order. */
export function Mixer({ volume, disabled, send }: Props) {
  const apps = volume?.apps ?? [];
  const outputs = volume?.outputs ?? [];
  return (
    <div class="mixer-page">
      {outputs.length > 0 &&
        <div class="outputs" role="group" aria-label="Output device">
          {outputs.map(o => (
            <button key={o.key} class="output" aria-pressed={o.active} disabled={disabled}
              onClick={() => { if (!o.active) send('output.set', o.key); }}>{o.name}</button>
          ))}
        </div>}
      <div class="mixer">
        <VolumeRow vertical name="PC" target="master" level={volume?.master.level ?? 0} muted={volume?.master.muted ?? false}
          disabled={disabled} send={send} />
        <div class="mixer-div" aria-hidden="true" />
        {apps.map(a => (
          <VolumeRow vertical key={a.key} name={a.name} target={a.key} level={a.level} muted={a.muted}
            disabled={disabled} send={send} icon={<AppIcon app={a} />} />
        ))}
        {apps.length === 0 && <p class="mixer-empty">No apps are using audio</p>}
      </div>
    </div>
  );
}
