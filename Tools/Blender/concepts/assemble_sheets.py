"""Paste the tiles bunker_rooms.py rendered into labelled sheets: python assemble_sheets.py <out dir>"""
import glob
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont

for man in sorted(glob.glob(os.path.join(sys.argv[1], "*.json"))):
    with open(man, encoding="utf-8") as f:
        s = json.load(f)
    tiles, cols, (sw, sh) = s["tiles"], s["cols"], s["tile"]
    rows = (len(tiles) + cols - 1) // cols
    scale = min(1.0, 1920 / (cols * sw))
    tw, th = int(sw * scale), int(sh * scale)
    head = 60
    sheet = Image.new("RGB", (cols * tw, head + rows * th), (14, 14, 16))
    d = ImageDraw.Draw(sheet)
    font = ImageFont.truetype("arial.ttf", 30)
    big = ImageFont.truetype("arialbd.ttf", 30)
    d.text((18, 14), s["title"], fill=(225, 220, 205), font=font)
    for i, (label, p) in enumerate(tiles):
        im = Image.open(p).convert("RGB").resize((tw, th))
        x, y = (i % cols) * tw, head + (i // cols) * th
        sheet.paste(im, (x, y))
        w = d.textlength(label, font=big)
        d.rectangle([x + 8, y + 8, x + 28 + w, y + 50], fill=(0, 0, 0))
        d.text((x + 18, y + 12), label, fill=(255, 190, 90), font=big)
    sheet.save(s["out"])
    print("SHEET", s["out"])
