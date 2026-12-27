"""Packs the game's own loading animation (Death peeking through a slit) for the Vita host, which shows it from a
thread of its own while the game is busy loading. The output is made from the game's files: never publish it.
Usage: animazione_caricamento.py <HaveaNiceDeath_Data> <output .bin> [<folder for PNG previews>]

File: "HLA1", then u32 frame count, ms per frame, x, y, width, height (the box on the 960x544 screen), then each frame's
width*height bytes of white on black."""
import struct
import sys

import UnityPy
from PIL import Image, ImageChops

W, H = 960, 544
ICON = 709  # UI_LoadingScreen, the prefab in sharedassets1.assets
DATA = "LoadingAnimateSpriteData"

game, out = sys.argv[1:3]
env = UnityPy.load(game + "/sharedassets1.assets")
f = next(a for a in env.assets if a.name.lower().endswith("sharedassets1.assets"))
raw = next(o.get_raw_data() for o in f.objects.values()
           if o.type.name == "MonoBehaviour" and DATA.encode() in o.get_raw_data()[:64])
p = 32 + (len(DATA) + 3) // 4 * 4  # header, name length, name
seconds, loop, random_start, count = struct.unpack_from("<fiii", raw, p)
assert 0.01 < seconds < 1 and loop == 1 and 1 <= count <= 64, (seconds, loop, count)
sprites = [f.objects[struct.unpack_from("<iq", raw, p + 16 + 12 * i)[1]].read() for i in range(count)]


def rect(t):  # a RectTransform's typetree
    return {k: (v["x"], v["y"]) for k, v in t.items() if k in ("m_AnchorMin", "m_AnchoredPosition", "m_SizeDelta", "m_Pivot", "m_LocalScale")}


def transform(go):
    return f.objects[f.objects[go].read_typetree()["m_Component"][0]["component"]["m_PathID"]].read_typetree()


icon_t = f.objects[transform(ICON)["m_Children"][0]["m_PathID"]].read_typetree()
image_t = f.objects[icon_t["m_Children"][0]["m_PathID"]].read_typetree()
icon, image = rect(icon_t), rect(image_t)
scale = icon["m_LocalScale"][0]
# The canvas is 1920x1080, matched on its width: the pivot AnimateSpriteUI gives each sprite stays at one point.
canvas = W / 1920
at = [icon["m_AnchoredPosition"][i] + scale * ((0.5 - icon["m_Pivot"][i]) * icon["m_SizeDelta"][i] + image["m_AnchoredPosition"][i])
      for i in (0, 1)]
px, py = W / 2 + at[0] * canvas, H / 2 - at[1] * canvas
k = scale * canvas

frames = []
for s in sprites:
    screen = Image.new("L", (W, H), 0)
    r = s.m_Rect
    if r.width > 2 and r.height > 2:
        img = s.image.convert("RGBA")
        white = ImageChops.multiply(img.convert("L"), img.getchannel("A"))
        whole = Image.new("L", (round(r.width), round(r.height)), 0)
        off = s.m_RD.textureRectOffset
        whole.paste(white, (round(off.x), round(r.height - off.y - white.height)))
        left, top = px - s.m_Pivot.x * r.width * k, py - (1 - s.m_Pivot.y) * r.height * k
        # Each screen pixel's centre looked up in the sprite, over an area of its own size.
        screen = whole.transform((W * 2, H * 2), Image.AFFINE, (0.5 / k, 0, -left / k, 0, 0.5 / k, -top / k), Image.BILINEAR)
        screen = screen.resize((W, H), Image.BOX)
    frames.append(screen)
box = None
for fr in frames:
    b = fr.getbbox()
    if b:
        box = b if not box else (min(box[0], b[0]), min(box[1], b[1]), max(box[2], b[2]), max(box[3], b[3]))
x, y, w, h = box[0], box[1], box[2] - box[0], box[3] - box[1]
with open(out, "wb") as o:
    o.write(b"HLA1" + struct.pack("<6I", len(frames), round(seconds * 1000), x, y, w, h))
    for fr in frames:
        o.write(fr.crop(box).tobytes())
print(f"{len(frames)} frames of {round(seconds * 1000)} ms, box {w}x{h} at {x},{y}")
if len(sys.argv) > 3:
    for i, fr in enumerate(frames):
        fr.save(f"{sys.argv[3]}/anim-{i:02d}.png")
