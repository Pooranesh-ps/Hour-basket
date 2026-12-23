"""Draws the app icon and the extension icons. Needs Pillow. Run it only when the design changes."""

from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
SCALE = 8


def draw(size: int) -> Image.Image:
    """A clock whose rim is drawn up to the present, on a rounded tile."""
    full = size * SCALE
    image = Image.new("RGBA", (full, full))
    canvas = ImageDraw.Draw(image)
    canvas.rounded_rectangle((0, 0, full - 1, full - 1), radius=full * 0.24, fill="#0F6E6A")

    width = round(full * (0.11 if size >= 32 else 0.13))
    inset = full * 0.2
    box = (inset, inset, full - inset, full - inset)
    canvas.arc(box, 0, 360, fill="#3E918D", width=width)
    canvas.arc(box, -90, 180, fill="#FFFFFF", width=width)

    centre = full / 2
    hand = round(full * 0.09)
    points = [(centre, full * 0.35), (centre, centre), (full * 0.61, centre)]
    canvas.line(points, fill="#FFFFFF", width=hand, joint="curve")
    for x, y in points:
        canvas.ellipse((x - hand / 2, y - hand / 2, x + hand / 2, y + hand / 2), fill="#FFFFFF")
    return image.resize((size, size), Image.Resampling.LANCZOS)


sizes = [16, 20, 24, 32, 48, 64, 128, 256]
images = [draw(size) for size in sizes]
images[-1].save(
    ROOT / "assets/HourBasket.ico",
    sizes=[(size, size) for size in sizes],
    append_images=images[:-1],
)
images[-1].save(ROOT / "assets/HourBasket.png")

icons = ROOT / "extensions/shared/icons"
icons.mkdir(parents=True, exist_ok=True)
for size in (16, 32, 48, 128):
    draw(size).save(icons / f"{size}.png")

# Pictures for the listings: the tile for the Microsoft Store and the small one for the Chrome Web Store.
draw(300).save(ROOT / "docs/store/app-tile-300.png")
promotion = Image.new("RGB", (440, 280), "#E6F2F1")
tile = draw(160)
promotion.paste(tile, (140, 60), tile)
promotion.save(ROOT / "docs/store/chrome-tile-440x280.png")
