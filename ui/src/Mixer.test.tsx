import { afterEach, describe, expect, it, vi } from 'vitest';
import { cleanup, fireEvent, render } from '@testing-library/preact';
import { Mixer } from './Mixer';
import type { VolumeState } from './connection';

afterEach(cleanup);

const vol: VolumeState = {
  master: { level: 0.62, muted: false },
  apps: [
    { key: 'chrome', name: 'Google Chrome', level: 0.25, muted: false },
    { key: 'spotify', name: 'Spotify', level: 0.8, muted: true },
  ],
  playing: 'spotify',
};
const names = (c: Element) => Array.from(c.querySelectorAll('.vol-name'), e => e.textContent);

describe('Mixer', () => {
  it('shows PC first, then one vertical column per app in order', () => {
    const r = render(<Mixer volume={vol} disabled={false} send={vi.fn()} />);
    expect(names(r.container)).toEqual(['PC', 'Google Chrome', 'Spotify']);
    expect(r.container.querySelectorAll('.vol.vert').length).toBe(3);
    expect((r.getByLabelText('Spotify volume') as HTMLInputElement).value).toBe('80');
  });

  it('apps appear and disappear with the state', () => {
    const r = render(<Mixer volume={{ ...vol, apps: [] }} disabled={false} send={vi.fn()} />);
    expect(names(r.container)).toEqual(['PC']);
    expect(r.getByText('No apps are using audio')).toBeTruthy();
    r.rerender(<Mixer volume={vol} disabled={false} send={vi.fn()} />);
    expect(names(r.container)).toEqual(['PC', 'Google Chrome', 'Spotify']);
    expect(r.queryByText('No apps are using audio')).toBeNull();
    r.rerender(<Mixer volume={{ ...vol, apps: [vol.apps[1]] }} disabled={false} send={vi.fn()} />);
    expect(names(r.container)).toEqual(['PC', 'Spotify']);
  });

  it('app icon loads from the PC and falls back to the first letter', () => {
    const r = render(<Mixer volume={vol} disabled={false} send={vi.fn()} />);
    const img = r.getByLabelText('Mute Google Chrome').querySelector('img')!;
    expect(img.getAttribute('src')).toBe('/icon/chrome');
    fireEvent.error(img);
    expect(r.getByLabelText('Mute Google Chrome').textContent).toBe('G');
  });

  it('only the muted app shows the badge', () => {
    const r = render(<Mixer volume={vol} disabled={false} send={vi.fn()} />);
    expect(r.getByLabelText('Unmute Spotify').querySelector('.vol-badge')).not.toBeNull();
    expect(r.getByLabelText('Mute Google Chrome').querySelector('.vol-badge')).toBeNull();
  });

  it('app slider and icon send the app key', () => {
    const send = vi.fn();
    const r = render(<Mixer volume={vol} disabled={false} send={send} />);
    const s = r.getByLabelText('Google Chrome volume') as HTMLInputElement;
    s.value = '40';
    fireEvent.input(s);
    expect(send).toHaveBeenCalledWith('volume.set', 'chrome', 0.4);
    fireEvent.click(r.getByLabelText('Unmute Spotify'));
    expect(send).toHaveBeenCalledWith('volume.mute', 'spotify', 0);
  });

  it('no state gives a disabled PC column only', () => {
    const r = render(<Mixer volume={null} disabled send={vi.fn()} />);
    expect(names(r.container)).toEqual(['PC']);
    expect((r.getByLabelText('PC volume') as HTMLInputElement).disabled).toBe(true);
  });

  const withOut: VolumeState = {
    ...vol,
    outputs: [{ key: 'headset', name: 'Headset', active: true }, { key: 'speaker', name: 'Speaker', active: false }],
  };

  it('shows the output switch with the active one pressed', () => {
    const r = render(<Mixer volume={withOut} disabled={false} send={vi.fn()} />);
    expect(r.getByText('Headset').getAttribute('aria-pressed')).toBe('true');
    expect(r.getByText('Speaker').getAttribute('aria-pressed')).toBe('false');
  });

  it('tapping the other output sends output.set', () => {
    const send = vi.fn();
    const r = render(<Mixer volume={withOut} disabled={false} send={send} />);
    fireEvent.click(r.getByText('Speaker'));
    expect(send).toHaveBeenCalledWith('output.set', 'speaker');
    fireEvent.click(r.getByText('Headset'));
    expect(send).toHaveBeenCalledTimes(1);
  });

  it('no outputs gives no switch', () => {
    const r = render(<Mixer volume={vol} disabled={false} send={vi.fn()} />);
    expect(r.queryByRole('group', { name: 'Output device' })).toBeNull();
  });

  it('disabled state disables the switch', () => {
    const r = render(<Mixer volume={withOut} disabled send={vi.fn()} />);
    expect((r.getByText('Headset') as HTMLButtonElement).disabled).toBe(true);
    expect((r.getByText('Speaker') as HTMLButtonElement).disabled).toBe(true);
  });
});
