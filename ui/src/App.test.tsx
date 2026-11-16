import { afterEach, describe, expect, it, vi } from 'vitest';
import { cleanup, fireEvent, render } from '@testing-library/preact';

afterEach(cleanup);
import { App } from './App';
import type { MediaState } from './connection';

const playing: MediaState = { title: 'Song', artist: 'Artist', album: 'Album', status: 'playing', artKey: 'abc', positionMs: 1000, durationMs: 200000 };
const none: MediaState = { title: null, artist: null, album: null, status: 'none', artKey: null, positionMs: 0, durationMs: 0 };

describe('App', () => {
  it('none state shows Nothing playing and disables play', () => {
    const r = render(<App media={none} status="open" send={vi.fn()} />);
    expect(r.getByText('Nothing playing')).toBeTruthy();
    expect((r.getByLabelText('Play') as HTMLButtonElement).disabled).toBe(true);
  });

  it('no art shows placeholder', () => {
    const r = render(<App media={{ ...playing, artKey: null }} status="open" send={vi.fn()} />);
    expect(r.container.querySelector('img')).toBeNull();
    expect(r.container.querySelector('.art-placeholder')).not.toBeNull();
  });

  it('art key renders the art url', () => {
    const r = render(<App media={playing} status="open" send={vi.fn()} />);
    expect(r.container.querySelector('img')!.getAttribute('src')).toBe('/art/abc');
  });

  it('play tap sends action', () => {
    const send = vi.fn();
    const r = render(<App media={playing} status="open" send={send} />);
    fireEvent.click(r.getByLabelText('Pause'));
    expect(send).toHaveBeenCalledWith('media.playPause');
  });

  it('reconnecting shows banner', () => {
    const r = render(<App media={playing} status="reconnecting" send={vi.fn()} />);
    expect(r.getByText('Reconnecting')).toBeTruthy();
  });
});
