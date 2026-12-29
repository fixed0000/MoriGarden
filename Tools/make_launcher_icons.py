"""Draws the two launcher icons (MoriGarden and Tamagochi Editor) into Assets/Icons.

Run once with Pillow installed:  python Tools/make_launcher_icons.py
The .ico files are committed, so ordinary players never need to run this.
"""
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "Assets" / "Icons"
SIZE = 256


def tamagochi(draw: ImageDraw.ImageDraw, cx: float, cy: float, r: float, body: str) -> None:
    """A round Tamagochi head with its floating ball and two eyes."""
    draw.ellipse((cx - r, cy - r * .92, cx + r, cy + r * .92), fill=body, outline="#2a3e45", width=6)
    # Head tip curling up, and the floating emotion ball.
    draw.polygon([(cx - r * .32, cy - r * .70), (cx + r * .32, cy - r * .70), (cx + r * .05, cy - r * 1.32)], fill=body)
    draw.ellipse((cx - r * .16, cy - r * 1.78, cx + r * .16, cy - r * 1.46), fill="#f6d55c", outline="#2a3e45", width=4)
    for side in (-1, 1):
        ex = cx + side * r * .36
        draw.ellipse((ex - r * .15, cy - r * .22, ex + r * .15, cy + r * .20), fill="#1f2d33")
        draw.ellipse((ex - r * .05, cy - r * .16, ex + r * .05, cy - r * .04), fill="white")


def garden() -> Image.Image:
    image = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle((8, 8, SIZE - 8, SIZE - 8), radius=52, fill="#8fd0ec")
    draw.ellipse((-60, 150, 190, 330), fill="#6fbf5a")
    draw.ellipse((90, 165, 330, 320), fill="#58a84a")
    tamagochi(draw, 128, 150, 62, "#9ad7f2")
    return image


def editor() -> Image.Image:
    image = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle((8, 8, SIZE - 8, SIZE - 8), radius=52, fill="#34505a")
    tamagochi(draw, 110, 150, 58, "#9ad7f2")
    # A pencil across the corner: the editor changes a Tamagochi's values.
    draw.polygon([(170, 228), (238, 160), (214, 136), (146, 204)], fill="#f2b84b", outline="#1f2d33")
    draw.polygon([(146, 204), (170, 228), (136, 238)], fill="#f4e2c0", outline="#1f2d33")
    draw.polygon([(214, 136), (238, 160), (248, 150), (224, 126)], fill="#e07a7a", outline="#1f2d33")
    return image


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    sizes = [(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)]
    garden().save(OUT / "moriGarden.ico", sizes=sizes)
    editor().save(OUT / "tamagochi-editor.ico", sizes=sizes)
    print("Icons written to", OUT)
