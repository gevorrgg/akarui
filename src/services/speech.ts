/**
 * Japanese speech. The app only talks to this interface, so a native voice can replace the
 * browser's own inside an iOS or Android app.
 */
export interface SpeechOptions {
  speed: number;
  repetitions: number;
  voiceName: string;
}

export interface Speech {
  readonly isAvailable: boolean;
  readonly voiceNames: string[];
  speak(text: string, options: SpeechOptions): void;
  stop(): void;
  /** Voices can arrive some time after the page has loaded. */
  subscribe(listener: () => void): () => void;
}

function getVoicePriority(voice: SpeechSynthesisVoice): number {
  if (/natural|online|premium|enhanced/i.test(voice.name)) {
    return 0;
  }

  return /google|kyoko|o-ren/i.test(voice.name) ? 1 : 2;
}

export class BrowserSpeech implements Speech {
  private readonly synthesis: SpeechSynthesis | undefined = globalThis.speechSynthesis;
  private readonly listeners = new Set<() => void>();
  private voices: SpeechSynthesisVoice[] = [];

  constructor() {
    this.findVoices();
    this.synthesis?.addEventListener?.('voiceschanged', () => this.findVoices());
  }

  private findVoices(): void {
    const allVoices = this.synthesis?.getVoices() ?? [];
    const japaneseVoices = allVoices.filter(voice => /^ja/i.test(voice.lang));
    this.voices = japaneseVoices.toSorted((first, second) => getVoicePriority(first) - getVoicePriority(second));
    this.listeners.forEach(listener => listener());
  }

  get isAvailable(): boolean {
    return this.voices.length > 0;
  }

  get voiceNames(): string[] {
    return this.voices.map(voice => voice.name);
  }

  speak(text: string, { speed, repetitions, voiceName }: SpeechOptions): void {
    if (!this.synthesis || !this.isAvailable) {
      return;
    }

    this.synthesis.cancel();
    const voice = this.voices.find(({ name }) => name === voiceName) ?? this.voices[0];

    for (let count = 0; count < repetitions; count++) {
      const utterance = new SpeechSynthesisUtterance(text);
      utterance.lang = 'ja-JP';
      utterance.voice = voice;
      utterance.rate = speed;
      this.synthesis.speak(utterance);
    }
  }

  stop(): void {
    this.synthesis?.cancel();
  }

  subscribe(listener: () => void): () => void {
    this.listeners.add(listener);

    return () => this.listeners.delete(listener);
  }
}
