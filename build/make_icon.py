"""Dessine assets/redtime.ico. Relancer seulement si le dessin change : python build/make_icon.py"""
from math import cos, radians, sin
from pathlib import Path

from PIL import Image, ImageDraw

RED = (0x80, 0x16, 0x16, 255)
WHITE = (255, 255, 255, 255)
SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]


def draw(size: int) -> Image.Image:
    scale = 8
    n = size * scale
    image = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    pen = ImageDraw.Draw(image)
    small = size <= 24

    pen.rounded_rectangle((0, 0, n - 1, n - 1), radius=n * 0.22, fill=RED)

    # Cadran ouvert : il se remplit comme un compteur d'heures.
    center = n / 2
    radius = n * (0.36 if small else 0.33)
    width = n * (0.115 if small else 0.085)
    box = (center - radius, center - radius, center + radius, center + radius)
    start, end = -90, 200
    pen.arc(box, start, end, fill=WHITE, width=round(width))
    for angle in (start, end):
        x = center + (radius - width / 2) * cos(radians(angle))
        y = center + (radius - width / 2) * sin(radians(angle))
        pen.ellipse((x - width / 2, y - width / 2, x + width / 2, y + width / 2), fill=WHITE)

    # Triangle de lecture au centre, pour le jeu.
    r = n * (0.17 if small else 0.15)
    cx = center + r * 0.12
    pen.polygon([(cx - r * 0.62, center - r), (cx - r * 0.62, center + r), (cx + r, center)], fill=WHITE)

    return image.resize((size, size), Image.Resampling.LANCZOS)


root = Path(__file__).resolve().parent.parent
frames = [draw(size) for size in SIZES]
frames[-1].save(root / "assets" / "redtime.ico", append_images=frames[:-1], sizes=[(s, s) for s in SIZES])
