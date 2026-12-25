"""Says which Japanese sounds are heard in a recording, for tools/speech/listener.ts.

A recogniser of single sounds (HuBERT, prj-beatrice/japanese-hubert-base-phoneme-ctc) knows no words, so
it does not guess what was meant: a swallowed d is reported as missing.

Reads one JSON object a line, {"samples": 16-bit mono in base64, "sampleRate": number, "phonemes": [...]},
and answers each with {"heard": [...], "clarity": number}. The clarity is how much surer the recogniser
is of the first sound than of the sound it is most easily taken for (logarithm of the odds).

Needs: pip install torch transformers scipy
"""
import base64
import json
import math
import os
import sys

import numpy as np
import torch
from scipy.signal import resample_poly
from transformers import HubertForCTC
from huggingface_hub import hf_hub_download

MODEL = os.environ.get("AKARUI_LISTENER_MODEL", "prj-beatrice/japanese-hubert-base-phoneme-ctc")
RATE = 16000
SILENCE_BEFORE = np.zeros(int(0.3 * RATE))
SILENCE_AFTER = np.zeros(int(0.2 * RATE))

# The sounds each first sound is mistaken for; None is the word without it.
MISTAKEN_FOR = {
    "b": ["h", "p", "w", "m", None],
    "d": ["t", "n", "r", None],
    "g": ["k", "h", None],
    "z": ["s", None],
    "j": ["sh", "ch", None],
    "m": ["b", "n", None],
    "t": ["d", "k", None],
    "k": ["g", "t", None],
    "s": ["z", "t", None],
}


def load_sounds():
    folder_file = os.path.join(MODEL, "vocab.json")
    path = folder_file if os.path.exists(folder_file) else hf_hub_download(MODEL, "vocab.json")
    with open(path, encoding="utf8") as file:
        return json.load(file)


# Several listeners work side by side, so each keeps to one processor core.
torch.set_num_threads(1)
model = HubertForCTC.from_pretrained(MODEL).eval()
sound_numbers = load_sounds()
sound_names = {number: name for name, number in sound_numbers.items()}
blank = model.config.pad_token_id


def recognise(samples, sample_rate):
    divisor = math.gcd(RATE, sample_rate)
    resampled = resample_poly(samples, RATE // divisor, sample_rate // divisor)
    padded = np.concatenate([SILENCE_BEFORE, resampled, SILENCE_AFTER])
    levelled = (padded - padded.mean()) / (padded.std() + 1e-7)
    with torch.no_grad():
        return torch.log_softmax(model(torch.tensor(levelled, dtype=torch.float32)[None]).logits[0], -1)


def name_sounds(likelihoods):
    heard, previous = [], None
    for number in likelihoods.argmax(-1).tolist():
        if number != previous and number != blank:
            heard.append(sound_names[number])
        previous = number
    return heard


def rate_sounds(likelihoods, sounds):
    numbers = [sound_numbers[sound] for sound in sounds if sound in sound_numbers]
    if not numbers:
        return -math.inf
    loss = torch.nn.functional.ctc_loss(
        likelihoods[:, None], torch.tensor([numbers]), torch.tensor([len(likelihoods)]), torch.tensor([len(numbers)]),
        blank=blank, reduction="sum", zero_infinity=False)
    return -float(loss)


def measure_clarity(likelihoods, sounds):
    wanted = rate_sounds(likelihoods, sounds)
    rivals = MISTAKEN_FOR.get(sounds[0], [None])
    rival_ratings = [rate_sounds(likelihoods, ([rival] if rival else []) + sounds[1:]) for rival in rivals]
    clarity = wanted - max(rival_ratings)
    return max(-99.0, min(99.0, clarity)) if not math.isnan(clarity) else 0.0


for line in sys.stdin:
    question = json.loads(line)
    recording = np.frombuffer(base64.b64decode(question["samples"]), dtype="<i2").astype(float)
    found = recognise(recording, question["sampleRate"])
    answer = {"heard": name_sounds(found), "clarity": measure_clarity(found, question["phonemes"])}
    print(json.dumps(answer), flush=True)
