import { describe, expect, it, vi } from 'vitest';
import { connect } from './connection';

class FakeSocket {
  readyState = 0;
  sent: string[] = [];
  onopen?: () => void;
  onmessage?: (e: { data: string }) => void;
  onclose?: () => void;
  send(s: string) { this.sent.push(s); }
  close() { this.onclose?.(); }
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
    expect(onState).toHaveBeenCalledWith(media);
  });

  it('close triggers reconnecting then reconnect after 500ms', () => {
    vi.useFakeTimers();
    const { sockets, onStatus } = setup();
    sockets[0].onclose!();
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
});
