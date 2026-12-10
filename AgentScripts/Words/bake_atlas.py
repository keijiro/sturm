"""Bake the Words stage's ink coverage with Pillow and the macOS typefaces."""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

rainbow = """
Smiling Bad Trying Meet Grow Apart Cry Stop End Gone Life Learn
夢 愛して 暗闇 信じた 崩れ去って
Time Think Leave World Blame Happy Unlucky Chasing Rainbow Believe Seasons Rolling Myself
""".split()

mori1 = """
アイシテル パジャマ 哀しい 気持ち 閉じ込めて 夢を見たの 森の中 裸足
逃げて 夢中 ときめき 倖せ 夢の出口 光の渦 荊棘 右手の傷
""".split()

mori2 = """
青い霧 立ち込める 飲み込まれ 最後 歌も花も 枯れてゆく 未来 何処に
星や風が 消えてゆく 愛さえ 心に愛が 響く
""".split()

spiral = """
月の光
花を盗み
猫の真似
見える
見えない
背中の羽
パジャマ
幽霊ごっこ
男の子
女の子
いいこと
わるいこと
螺旋上
恋びとたち
face the fact
spiral lovers
パステル色
朝霧の虹
ヌードの肩
ハッカタバコ
けむりの向こう
やさしい瞳
かなしい瞳
いること
いないこと
まばたき
もういちど
流線型
光の近く
""".strip().splitlines()

words = rainbow + mori1 + mori2 + spiral
fonts = Path("/System/Library/Fonts")
roman = ImageFont.truetype(str(fonts / "Times.ttc"), 220)
mincho = ImageFont.truetype(str(next(fonts.glob("*明朝 ProN.ttc"))), 174)

# Most cells share an em scale within a script, so a single kanji
# occupies one character's width when the stage wraps it around a strip.
columns = 4
width, height = 1024, 256
rows = 32
assert len(words) <= columns * rows
atlas = Image.new("L", (columns * width, rows * height))
draw = ImageDraw.Draw(atlas)
for i, word in enumerate(words):
    font = roman if word.isascii() else mincho
    left, top, right, bottom = font.getbbox(word)
    if right - left > width - 32:
        font = font.font_variant(size=font.size * (width - 32) // (right - left))
        left, top, right, bottom = font.getbbox(word)
    assert right - left <= width - 32 and bottom - top <= height - 32
    x = (i % columns + 0.5) * width - (left + right) / 2
    y = (i // columns + 0.5) * height - (top + bottom) / 2
    draw.text((x, y), word, font=font, fill=255)

root = Path(__file__).resolve().parents[2]
atlas.save(root / "Assets/Words/WordAtlas.png")
