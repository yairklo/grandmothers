// Classic v3, P1. Follow the bridge and wait for a gap before entering a lane.
// Dispatch only input events. All simulation and scoring stay in Unity.
() => {
  let previous, priorBytes;
  const timer = setInterval(() => {
    const frame = framesQA.at(-1);
    if (!frame || frame === previous) return;
    const raw = atob(frame[2].slice(1));
    const bytes = new DataView(Uint8Array.from(raw, c => c.charCodeAt(0)).buffer);
    if (bytes.getUint8(4) !== 1) {
      clearInterval(timer);
      return;
    }
    const read = index => bytes.getInt16(index, true);
    const x = read(18), y = read(20);
    let key = 4;
    const safe = x < -4100 || Math.abs(x + 3000) < 250 ||
      Math.abs(x + 600) < 300 || Math.abs(x - 3000) < 250;
    if (Math.abs(y) > 170 && safe) key = y < 0 ? 1 : 2;
    if (key === 4 && previous) {
      for (let i = 42; i < 92; i += 5) {
        const dx = read(i) - x, dy = read(i+2) - y;
        const step = read(i+2) - priorBytes.getInt16(i+2, true);
        if (dx > 290 && dx < 550 && Math.abs(dy + step*2) < 750 && Math.abs(step) < 1000) {
          key = 0;
          break;
        }
      }
    }
    previous = frame;
    priorBytes = bytes;
    if (key) {
      const button = document.querySelector('.controls[data-player="1"] [data-key="' + key + '"]');
      button.dispatchEvent(new PointerEvent('pointerdown', {button:0, bubbles:true}));
    }
  }, 15);
}
