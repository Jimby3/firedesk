import { describe, expect, it, vi } from 'vitest';
import { connect } from './connection';

class FakeSocket {
  readyState = 0;
  sent: string[] = [];
  onopen?: () => void;
  onmessage?: (e: { data: string }) => void;
  onclose?: ((e: { code: number }) => void) | null;
  closed = false;
  send(s: string) { this.sent.push(s); }
  close() { this.closed = true; this.onclose?.({ code: 1000 }); }
}

function setup() {
  const sockets: FakeSocket[] = [];
  const onState = vi.fn(), onStatus = vi.fn();
  const conn = connect('ws://x/ws', onState, onStatus, () => {
    const s = new FakeSocket(); sockets.push(s); return s as unknown as WebSocket;
  });
  return { sockets, onState, onStatus, conn };
}

describe('connect', () => {
  it('state message calls onState', () => {
    const { sockets, onState } = setup();
    const media = { title: 'Song', status: 'playing' };
    sockets[0].onmessage!({ data: JSON.stringify({ type: 'state', media }) });
    expect(onState).toHaveBeenCalledWith({ media, volume: null });
  });

  it('state message passes volume', () => {
    const { sockets, onState } = setup();
    const media = { title: 'Song', status: 'playing' };
    const volume = { master: { level: 0.5, muted: false }, apps: [], playing: null };
    sockets[0].onmessage!({ data: JSON.stringify({ type: 'state', media, volume }) });
    expect(onState).toHaveBeenCalledWith({ media, volume });
  });

  it('send passes target and value', () => {
    const { sockets, conn } = setup();
    sockets[0].readyState = 1;
    conn.send('volume.set', 'master', 0.4);
    expect(JSON.parse(sockets[0].sent[0])).toMatchObject({ type: 'action', id: 'volume.set', target: 'master', value: 0.4 });
  });

  it('close triggers reconnecting then reconnect after 500ms', () => {
    vi.useFakeTimers();
    const { sockets, onStatus } = setup();
    sockets[0].onclose!({ code: 1006 });
    expect(onStatus).toHaveBeenLastCalledWith('reconnecting');
    vi.advanceTimersByTime(499);
    expect(sockets.length).toBe(1);
    vi.advanceTimersByTime(1);
    expect(sockets.length).toBe(2);
    vi.useRealTimers();
  });

  it('send while closed drops the message', () => {
    const { sockets, conn } = setup();
    conn.send('media.playPause');
    expect(sockets[0].sent).toEqual([]);
    sockets[0].readyState = 1;
    conn.send('media.playPause');
    expect(JSON.parse(sockets[0].sent[0])).toMatchObject({ type: 'action', id: 'media.playPause' });
  });

  it('4401 close sets unpaired and does not reconnect', () => {
    vi.useFakeTimers();
    const { sockets, onStatus, conn } = setup();
    sockets[0].onclose!({ code: 4401 });
    expect(onStatus).toHaveBeenLastCalledWith('unpaired');
    vi.advanceTimersByTime(10000);
    expect(sockets.length).toBe(1);
    conn.retry();
    expect(sockets.length).toBe(2);
    vi.useRealTimers();
  });

  it('silence for 25s closes the socket and reconnects', () => {
    vi.useFakeTimers();
    const { sockets, onStatus } = setup();
    sockets[0].onopen!();
    vi.advanceTimersByTime(24000);
    sockets[0].onmessage!({ data: '{"type":"ping"}' });
    vi.advanceTimersByTime(24000);
    expect(sockets[0].closed).toBe(false);
    vi.advanceTimersByTime(1000);
    expect(sockets[0].closed).toBe(true);
    expect(onStatus).toHaveBeenLastCalledWith('reconnecting');
    vi.advanceTimersByTime(500);
    expect(sockets.length).toBe(2);
    vi.useRealTimers();
  });
});
