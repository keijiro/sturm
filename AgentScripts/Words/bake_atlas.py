"""Bake the Words stage's ink coverage with Pillow and the macOS typefaces."""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

words = """
Smiling Bad Trying Meet Grow Apart Cry Stop End Gone Life Learn
夢 愛して 暗闇 信じた 崩れ去って
Time Think Leave World Blame Happy Unlucky Chasing Rainbow Believe Seasons Rolling Myself
""".split()

fonts = Path("/System/Library/Fonts")
roman = ImageFont.truetype(str(fonts / "Times.ttc"), 220)
mincho = ImageFont.truetype(str(next(fonts.glob("*明朝 ProN.ttc"))), 174)

# Each cell has the same em scale within a script, so a single kanji
# occupies one character's width when the stage wraps it around a strip.
columns = 4
width, height = 1024, 256
rows = (len(words) + columns - 1) // columns
atlas = Image.new("L", (columns * width, rows * height))
draw = ImageDraw.Draw(atlas)
for i, word in enumerate(words):
    font = roman if word.isascii() else mincho
    left, top, right, bottom = font.getbbox(word)
    assert right - left <= width - 32 and bottom - top <= height - 32
    x = (i % columns + 0.5) * width - (left + right) / 2
    y = (i // columns + 0.5) * height - (top + bottom) / 2
    draw.text((x, y), word, font=font, fill=255)

root = Path(__file__).resolve().parents[2]
atlas.save(root / "Assets/Words/WordAtlas.png")
