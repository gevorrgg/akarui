"""Speaks every phrase with Kokoro-82M and joins the clips into one recording with an index.

Run by tools/speech/build.ts, which makes the Python environment; not meant to be run by hand.

    synthesize.py <phrases.json> <cache dir> <out.wav> <out-index.json> <voice> [<worker> <workers>]

With a worker number, a process only speaks its share of the phrases into the cache, so that several
can run at once; the run without one joins the clips (speaking any that are still missing).

Each phrase is kana. The model's own reading of kana splits some words into pieces (にち as "ni chi",
キョウ as "kyo u") and reads a lone は and へ as particles ("wa", "e"), so the phonemes are made here:
from the phrase in hiragana, with the pieces joined, and は and へ said as letters. Clips are kept in
the cache by phrase and phonemes, so a build that stops goes on where it was.
"""

import hashlib
import json
import os
import sys

import jaconv
import numpy as np
import soundfile
import torch
from kokoro import KModel, KPipeline
from misaki import ja

SAMPLE_RATE = 24000
# Quiet left at each end of a clip, so that it starts and ends softly, and so that reading a clip
# from the joined recording never takes in the neighbouring one.
EDGE_SECONDS = 0.05
SILENCE_LEVEL = 0.01
PEAK = 0.89
LETTERS_READ_AS_PARTICLES = {'は': 'ha', 'へ': 'he'}
VOWELS = set('aeiouɯɨː') | set('ɴ')


def make_phonemes(g2p, phrase):
    hiragana = jaconv.kata2hira(phrase)
    if hiragana in LETTERS_READ_AS_PARTICLES:
        return LETTERS_READ_AS_PARTICLES[hiragana]
    phonemes = g2p(hiragana)[0] or ''
    return phonemes.replace(' ', '')


def trim(audio):
    loud = np.where(np.abs(audio) > SILENCE_LEVEL)[0]
    if len(loud) == 0:
        return None
    edge = int(EDGE_SECONDS * SAMPLE_RATE)
    clip = audio[max(0, loud[0] - edge): loud[-1] + edge]
    return clip * (PEAK / max(1e-6, np.abs(clip).max()))


def main():
    phrases_path, cache_dir, out_wav, out_index, voice = sys.argv[1:6]
    worker, workers = (int(sys.argv[6]), int(sys.argv[7])) if len(sys.argv) > 7 else (None, None)
    phrases = json.load(open(phrases_path, encoding='utf-8'))
    os.makedirs(cache_dir, exist_ok=True)
    # The first worker speaks on the GPU where there is one (Apple's MPS); the others on two threads
    # of the CPU each, as more threads than performance cores only slow each other down.
    # One process on the GPU; one started again after a failure runs on the CPU (AKARUI_SPEECH_CPU).
    use_gpu = worker == 0 and not os.environ.get('AKARUI_SPEECH_CPU') and torch.backends.mps.is_available()
    device = 'mps' if use_gpu else 'cpu'
    if worker is not None:
        phrases = phrases[worker::workers]
        torch.set_num_threads(2)

    g2p = ja.JAG2P()
    model = KModel(repo_id='hexgrad/Kokoro-82M').eval().to(device)
    pipeline = KPipeline(lang_code='j', repo_id='hexgrad/Kokoro-82M', model=False)
    pack = pipeline.load_voice(voice).to(device)

    clips, index, skipped = [], {}, []
    position = 0
    for number, phrase in enumerate(phrases, 1):
        phonemes = make_phonemes(g2p, phrase)
        if not any(sound in VOWELS for sound in phonemes):
            skipped.append(phrase)
            continue

        key = hashlib.sha1(f'{voice}|{phrase}|{phonemes}'.encode()).hexdigest()
        cached = os.path.join(cache_dir, key + '.npy')
        if os.path.exists(cached):
            clip = np.load(cached)
        else:
            with torch.no_grad():
                audio = KPipeline.infer(model, phonemes, pack).audio.cpu().numpy()
            clip = trim(audio)
            if clip is None:
                skipped.append(phrase)
                continue
            partial = cached + '.partial.npy'
            np.save(partial, clip.astype(np.float32))
            os.replace(partial, cached)

        if worker is not None:
            continue
        index[phrase] = [position, len(clip)]
        clips.append(clip)
        position += len(clip)
        if number % 500 == 0:
            print(f'{number} / {len(phrases)}', flush=True)

    if worker is not None:
        return
    soundfile.write(out_wav, np.concatenate(clips), SAMPLE_RATE, subtype='PCM_16')
    json.dump({'sampleRate': SAMPLE_RATE, 'clips': index, 'skipped': skipped}, open(out_index, 'w', encoding='utf-8'), ensure_ascii=False)
    print(f'{len(index)} clips, {len(skipped)} skipped, {position / SAMPLE_RATE / 60:.1f} minutes', flush=True)


if __name__ == '__main__':
    main()
