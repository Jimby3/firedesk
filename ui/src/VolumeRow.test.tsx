import { afterEach, describe, expect, it, vi } from 'vitest';
import { act, cleanup, fireEvent, render } from '@testing-library/preact';
import { VolumeRow } from './VolumeRow';

afterEach(() => { cleanup(); vi.useRealTimers(); });

const row = (over = {}) => <VolumeRow name="PC" target="master" level={0.2} muted={false} disabled={false} send={vi.fn()} {...over} />;
const drag = (el: HTMLElement, v: number) => { (el as HTMLInputElement).value = String(v); fireEvent.input(el); };
const tick = (ms: number) => act(() => { vi.advanceTimersByTime(ms); });

describe('VolumeRow', () => {
  it('shows the level as percent', () => {
    vi.useFakeTimers();
    const r = render(row({ level: 0.62 }));
    expect((r.getByLabelText('PC volume') as HTMLInputElement).value).toBe('62');
    expect(r.getByText('62')).toBeTruthy();
  });

  it('drag sends at once, then throttles to the last value', () => {
    vi.useFakeTimers();
    const send = vi.fn();
    const r = render(row({ send }));
    const range = r.getByLabelText('PC volume');
    for (const v of [10, 20, 30, 40, 50]) drag(range, v);
    expect(send).toHaveBeenCalledTimes(1);
    expect(send).toHaveBeenCalledWith('volume.set', 'master', 0.1);
    tick(60);
    expect(send).toHaveBeenCalledTimes(2);
    expect(send).toHaveBeenLastCalledWith('volume.set', 'master', 0.5);
    tick(1000);
    expect(send).toHaveBeenCalledTimes(2);
  });

  it('drag holds the local value against stale state, then follows the PC', () => {
    vi.useFakeTimers();
    const r = render(row());
    const range = r.getByLabelText('PC volume') as HTMLInputElement;
    drag(range, 70);
    r.rerender(row());
    expect(range.value).toBe('70');
    tick(1000);
    expect(range.value).toBe('20');
  });

  it('icon tap toggles mute', () => {
    vi.useFakeTimers();
    const send = vi.fn();
    const r = render(row({ send }));
    fireEvent.click(r.getByLabelText('Mute PC'));
    expect(send).toHaveBeenCalledWith('volume.mute', 'master', 1);
    r.rerender(row({ send, muted: true }));
    fireEvent.click(r.getByLabelText('Unmute PC'));
    expect(send).toHaveBeenLastCalledWith('volume.mute', 'master', 0);
  });

  it('disabled row sends nothing', () => {
    vi.useFakeTimers();
    const r = render(row({ disabled: true, target: null }));
    expect((r.getByLabelText('PC volume') as HTMLInputElement).disabled).toBe(true);
    expect((r.getByLabelText('Mute PC') as HTMLButtonElement).disabled).toBe(true);
  });

  it('vertical row with an icon shows the icon and a badge when muted', () => {
    vi.useFakeTimers();
    const r = render(row({ vertical: true, icon: <span class="app-letter">S</span>, muted: true, name: 'Spotify' }));
    expect(r.container.querySelector('.vol')!.className).toBe('vol vert muted');
    const btn = r.getByLabelText('Unmute Spotify');
    expect(btn.querySelector('.app-letter')).not.toBeNull();
    expect(btn.querySelector('.vol-badge')).not.toBeNull();
  });
});
