#!/usr/bin/env python3
"""
VRitual Albatross Tribal Voice Generator (ElevenLabs SDK).
Loads ELEVENLABS_API_KEY from project-root .env via python-dotenv and generates
varied non-semantic tribal vocalizations for the Starry Courtyard waiting room.
"""
import os
from pathlib import Path
from dotenv import load_dotenv

PROJECT_ROOT = Path(__file__).resolve().parents[2]
load_dotenv(PROJECT_ROOT / ".env", override=True)

from elevenlabs import ElevenLabs, VoiceSettings

OUT_DIR = PROJECT_ROOT / "Assets" / "Audio" / "LobbyVoice"
OUT_DIR.mkdir(parents=True, exist_ok=True)

# Pre-made voices available on all plans (verified from ElevenLabs text-to-speech skill)
VOICES = {
    "guide": "EXAVITQu4vr4xnSDxMaL",   # Sarah — soft, calm, welcoming
    "elder": "onwK4e9ZLuTAKqWW03F9",   # Daniel — deep, warm, elder authority
    "male":  "JBFqnCBsd6RMkjVDRZzb",   # George — warm, narrative male
    "female": "EXAVITQu4vr4xnSDxMaL",  # Sarah — gentle, airy female
}

# Short, mystical Albatross non-semantic phrases (matching Yuki's existing 4 clips!)
CLIPS = [
    # Unisex Guide additional gentle cue phrases
    ("UnisexGuide_Cue_02.mp3", "guide", "[calmly] Mmm... na-eh, shaa-lu."),
    ("UnisexGuide_Cue_03.mp3", "guide", "[softly] Ooh-mah... tei-na."),

    # Meditating Elder additional deep slow hums
    ("Villager_ElderMeditate_02.mp3", "elder", "[sighs] Hmmmm... oooh-mah... hmm."),

    # Face-to-face Male Companion additional tribal replies
    ("Villager_MaleChat_02.mp3", "male", "[calmly] Ka-ren... su-mei, do-ra."),
    ("Villager_MaleChat_03.mp3", "male", "[softly] Mhm... va-lo, na-ri."),

    # Face-to-face Female Companion additional tribal replies
    ("Villager_FemaleChat_02.mp3", "female", "[softly] Ah-la... o-ram, ki-ya."),
    ("Villager_FemaleChat_03.mp3", "female", "[whispers] Eee-na... sha-lo, mhm."),
]


def main():
    client = ElevenLabs()
    for filename, role, text in CLIPS:
        out_path = OUT_DIR / filename
        audio = client.text_to_speech.convert(
            text=text,
            voice_id=VOICES[role],
            model_id="eleven_v4",
            output_format="mp3_44100_128",
            voice_settings=VoiceSettings(stability=0.55, similarity_boost=0.75),
        )
        with open(out_path, "wb") as f:
            for chunk in audio:
                f.write(chunk)
        print(f"[ElevenLabs] Generated {out_path.name} ({out_path.stat().st_size:,} bytes)")


if __name__ == "__main__":
    main()
