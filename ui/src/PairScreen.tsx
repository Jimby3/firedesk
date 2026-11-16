import { useState } from 'preact/hooks';

export function PairScreen({ onPaired }: { onPaired: () => void }) {
  const [code, setCode] = useState('');
  const [error, setError] = useState('');
  const submit = async (e: Event) => {
    e.preventDefault();
    setError('');
    try {
      const r = await fetch('/pair', {
        method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ code }),
      });
      if (r.ok) onPaired();
      else setError(r.status === 403 ? 'Wrong code' : 'Pairing failed');
    } catch { setError('PC not reachable'); }
  };
  return (
    <form class="pair" onSubmit={submit}>
      <h1>Pair with your PC</h1>
      <p>Enter the 6-digit code from the FireDesk companion.</p>
      <input aria-label="Pair code" inputMode="numeric" autoComplete="off" maxLength={6} value={code}
        onInput={e => setCode(e.currentTarget.value.replace(/\D/g, ''))} />
      <button class="pair-btn" type="submit" disabled={code.length !== 6}>Pair</button>
      <p class="error" role="alert">{error}</p>
    </form>
  );
}
