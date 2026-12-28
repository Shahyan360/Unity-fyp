"""Hair textures for the sculpted hair shells (CharacterHair.cs).

Rocketbox heads share one UV layout, and their head textures carry photographed hair.
For each listed character this writes an RGBA texture: RGB is the head texture (for
Marcus, his own face with Theo's full head of hair, graded to Marcus's hair colour),
A is "hairness", which the shell uses for its thickness and soft hairline.

Run from the repository root:  python Tools/Art/compose_hair_textures.py
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets/Art/Rocketbox"
OUT = ROOT / "Assets/Resources/CharacterHair"


def load(name, file):
    return np.asarray(Image.open(ART / name / file).convert("RGB"), dtype=np.float32) / 255.0


def hairness(rgb):
    """Dark, low-saturation pixels inside the scalp area of the head island."""
    h, w, _ = rgb.shape
    lum = rgb @ np.array([.2126, .7152, .0722], dtype=np.float32)
    warm = rgb[..., 0] - rgb[..., 2]
    dark = np.clip((0.30 - lum) / 0.12, 0, 1)
    not_skin = np.clip((0.20 - warm) / 0.10, 0, 1) * 0.35 + 0.65
    inside = (rgb.max(axis=2) > 0.025).astype(np.float32)
    y = np.arange(h, dtype=np.float32)[:, None] / h
    scalp = np.clip((0.56 - y) / 0.06, 0, 1) * np.ones((1, w), dtype=np.float32)
    x = np.arange(w, dtype=np.float32)[None, :] / w
    # Keep brows, eyes, nostrils, lips, stubble and ear rims out of the hair.
    face = ((x - .5) / .15) ** 2 + ((y - .33) / .20) ** 2 < 1
    jaw = ((x - .5) / .21) ** 2 + ((y - .52) / .10) ** 2 < 1
    ears = (((x - .245) / .042) ** 2 + ((y - .365) / .062) ** 2 < 1) | (((x - .755) / .042) ** 2 + ((y - .365) / .062) ** 2 < 1)
    keep = ~(face | jaw | ears)
    mask = dark * not_skin * inside * scalp * keep
    image = Image.fromarray((np.clip(mask, 0, 1) * 255).astype(np.uint8))
    image = image.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(6))
    return np.asarray(image, dtype=np.float32) / 255.0


def save(rgb, alpha, name):
    OUT.mkdir(parents=True, exist_ok=True)
    data = np.concatenate([np.clip(rgb, 0, 1), np.clip(alpha, 0, 1)[..., None]], axis=2)
    Image.fromarray((data * 255).astype(np.uint8), "RGBA").save(OUT / f"{name}_hair.png", optimize=True)
    # Small readable copy of the alpha, sampled per vertex by CharacterHair.cs.
    mask = Image.fromarray((np.clip(alpha, 0, 1) * 255).astype(np.uint8), "L").resize((256, 256), Image.LANCZOS)
    mask.save(OUT / f"{name}_hairmask.png", optimize=True)


def main():
    theo = load("Theo", "m013_head_color.png")
    marcus = load("Marcus", "m012_head_color.png")
    hair_theo = hairness(theo)
    hair_marcus = hairness(marcus)
    # Grade Theo's hair to the mean colour of Marcus's own side hair.
    own = hair_marcus > .6
    donor = hair_theo > .6
    ratio = marcus[own].mean(axis=0) / np.maximum(theo[donor].mean(axis=0), 1e-3)
    graded = np.clip(theo * ratio, 0, 1)
    blend = hair_theo[..., None]
    composite = marcus * (1 - blend) + graded * blend
    save(composite, np.maximum(hair_theo, hair_marcus), "Marcus")
    save(theo, hair_theo, "Theo")
    print("ratio", ratio, "coverage", float(hair_theo.mean()), float(hair_marcus.mean()))


if __name__ == "__main__":
    main()
