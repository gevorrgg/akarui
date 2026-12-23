let audioContext: AudioContext | undefined;

function playTone(frequency: number, startDelay: number, duration: number): void {
  audioContext ??= new AudioContext();
  const startTime = audioContext.currentTime + startDelay;
  const oscillator = audioContext.createOscillator();
  const volume = audioContext.createGain();

  oscillator.type = 'sine';
  oscillator.frequency.value = frequency;
  volume.gain.setValueAtTime(0, startTime);
  volume.gain.linearRampToValueAtTime(0.09, startTime + 0.012);
  volume.gain.exponentialRampToValueAtTime(0.0001, startTime + duration);

  oscillator.connect(volume).connect(audioContext.destination);
  oscillator.start(startTime);
  oscillator.stop(startTime + duration);
}

export function playCorrectSound(): void {
  playTone(587, 0, 0.18);
  playTone(880, 0.09, 0.28);
}

export function playMissedSound(): void {
  playTone(247, 0, 0.26);
}
