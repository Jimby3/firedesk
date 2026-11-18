import { afterEach, describe, expect, it, vi } from 'vitest';
import { cleanup, fireEvent, render, within } from '@testing-library/preact';

afterEach(cleanup);
import { App } from './App';
import type { MediaState, VolumeState } from './connection';

const playing: MediaState = { title: 'Song', artist: 'Artist', album: 'Album', status: 'playing', artKey: 'abc', positionMs: 1000, durationMs: 200000 };
const none: MediaState = { title: null, artist: null, album: null, status: 'none', artKey: null, positionMs: 0, durationMs: 0 };
const vol: VolumeState = { master: { level: 0.62, muted: false }, apps: [{ key: 'spotify', name: 'Spotify', level: 0.8, muted: false }], playing: 'spotify' };
const mediaTab = (r: ReturnType<typeof render>) => within(r.getByLabelText('Media'));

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

  it('art is capped at 2x its pixel size', () => {
    const r = render(<App media={playing} status="open" send={vi.fn()} />);
    const img = r.getByAltText('Album art') as HTMLImageElement;
    Object.defineProperty(img, 'naturalWidth', { value: 150 });
    Object.defineProperty(img, 'naturalHeight', { value: 83 });
    fireEvent.load(img);
    expect(img.style.getPropertyValue('--w')).toBe('300px');
    expect(img.style.getPropertyValue('--h')).toBe('166px');
  });

  it('swiping to the second page marks its tab current', () => {
    const r = render(<App media={playing} status="open" send={vi.fn()} />);
    const pages = r.container.querySelector('.pages')!;
    Object.defineProperty(pages, 'clientWidth', { value: 960 });
    pages.scrollLeft = 960;
    fireEvent.scroll(pages);
    expect(r.getByText('Mixer', { selector: 'button' }).getAttribute('aria-current')).toBe('true');
    expect(r.getByText('Media', { selector: 'button' }).getAttribute('aria-current')).toBe('false');
  });

  it('spotify art is a record that spins only while playing', () => {
    const r = render(<App media={{ ...playing, app: 'Spotify.exe' }} status="open" send={vi.fn()} />);
    expect(r.container.querySelector('.art')!.className).toBe('art vinyl spin');
    r.rerender(<App media={{ ...playing, app: 'Spotify.exe', status: 'paused' }} status="open" send={vi.fn()} />);
    expect(r.container.querySelector('.art')!.className).toBe('art vinyl');
  });

  it('spotify without art is still a record', () => {
    const r = render(<App media={{ ...playing, app: 'Spotify.exe', artKey: null }} status="open" send={vi.fn()} />);
    expect(r.container.querySelector('.art')!.className).toBe('art vinyl spin');
  });

  it('browser art is not a record', () => {
    const r = render(<App media={{ ...playing, app: 'Chrome' }} status="open" send={vi.fn()} />);
    expect(r.container.querySelector('.art')!.className).toBe('art');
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

  it('pair screen shows on unpaired', () => {
    const r = render(<App media={null} status="unpaired" send={vi.fn()} onPaired={vi.fn()} />);
    expect(r.getByLabelText('Pair code')).toBeTruthy();
  });

  it('wrong code shows error', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: false, status: 403 }));
    const onPaired = vi.fn();
    const r = render(<App media={null} status="unpaired" send={vi.fn()} onPaired={onPaired} />);
    fireEvent.input(r.getByLabelText('Pair code'), { target: { value: '123456' } });
    fireEvent.click(r.getByText('Pair'));
    expect(await r.findByText('Wrong code')).toBeTruthy();
    expect(onPaired).not.toHaveBeenCalled();
    vi.unstubAllGlobals();
  });

  it('right code calls onPaired', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: true, status: 204 }));
    const onPaired = vi.fn();
    const r = render(<App media={null} status="unpaired" send={vi.fn()} onPaired={onPaired} />);
    fireEvent.input(r.getByLabelText('Pair code'), { target: { value: '123456' } });
    fireEvent.click(r.getByText('Pair'));
    await vi.waitFor(() => expect(onPaired).toHaveBeenCalled());
    vi.unstubAllGlobals();
  });

  it('long-press clock 3s calls FireDesk.exit after confirm', () => {
    vi.useFakeTimers();
    const exit = vi.fn();
    vi.stubGlobal('FireDesk', { exit });
    vi.stubGlobal('confirm', vi.fn(() => true));
    const r = render(<App media={playing} status="open" send={vi.fn()} />);
    const clock = r.getByLabelText('Clock, hold to exit');
    fireEvent.pointerDown(clock);
    vi.advanceTimersByTime(2900);
    expect(exit).not.toHaveBeenCalled();
    vi.advanceTimersByTime(100);
    expect(exit).toHaveBeenCalled();
    vi.unstubAllGlobals();
    vi.useRealTimers();
  });

  it('media tab shows PC and playing app sliders', () => {
    const r = render(<App media={playing} volume={vol} status="open" send={vi.fn()} />);
    const pc = mediaTab(r).getByLabelText('PC volume') as HTMLInputElement, sp = mediaTab(r).getByLabelText('Spotify volume') as HTMLInputElement;
    expect(pc.value).toBe('62');
    expect(sp.value).toBe('80');
    expect(pc.disabled).toBe(false);
    expect(sp.disabled).toBe(false);
  });

  it('no playing app shows a disabled row', () => {
    const r = render(<App media={playing} volume={{ ...vol, playing: null }} status="open" send={vi.fn()} />);
    expect((mediaTab(r).getByLabelText('No app playing volume') as HTMLInputElement).disabled).toBe(true);
    expect((mediaTab(r).getByLabelText('PC volume') as HTMLInputElement).disabled).toBe(false);
  });

  it('sliders are disabled while reconnecting', () => {
    const r = render(<App media={playing} volume={vol} status="reconnecting" send={vi.fn()} />);
    expect((mediaTab(r).getByLabelText('PC volume') as HTMLInputElement).disabled).toBe(true);
  });

  it('app slider sends the app key', () => {
    const send = vi.fn();
    const r = render(<App media={playing} volume={vol} status="open" send={send} />);
    const sp = mediaTab(r).getByLabelText('Spotify volume') as HTMLInputElement;
    sp.value = '30';
    fireEvent.input(sp);
    expect(send).toHaveBeenCalledWith('volume.set', 'spotify', 0.3);
  });

  it('mixer tab shows PC and a column per app', () => {
    const r = render(<App media={playing} volume={vol} status="open" send={vi.fn()} />);
    const mixer = within(r.getByLabelText('Mixer'));
    expect((mixer.getByLabelText('PC volume') as HTMLInputElement).value).toBe('62');
    expect((mixer.getByLabelText('Spotify volume') as HTMLInputElement).value).toBe('80');
    expect(r.getByText('Mixer', { selector: 'button' })).toBeTruthy();
  });
});
