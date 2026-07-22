"""
Generates original placeholder art (icons, avatar frame, card back, panels,
buttons, table felt) matching the navy+gold reference palette the user
shared — not copied from any existing app's specific art assets, just the
same general color story and shapes (circular avatars, rounded gold-bordered
panels, suit-compass icon).

Everything is drawn with primitive shapes at 4x supersampling then
downscaled for clean anti-aliased edges — no external art/fonts beyond the
suit glyphs' geometry, which is generic and un-ownable.
"""
import math
import os
from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "Generated")
os.makedirs(OUT, exist_ok=True)

SS = 4  # supersample factor

NAVY_DARK = (10, 24, 46, 255)
NAVY = (16, 38, 74, 255)
NAVY_LIGHT = (26, 58, 104, 255)
GOLD = (232, 184, 75, 255)
GOLD_LIGHT = (245, 214, 140, 255)
CREAM = (240, 236, 224, 255)
RED = (196, 57, 47, 255)
BLACK_INK = (24, 24, 26, 255)
FELT_DARK = (5, 32, 20, 255)
FELT = (9, 51, 30, 255)
BLUE_ACCENT = (74, 144, 226, 255)


def canvas(size):
    w, h = size
    img = Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))
    return img, ImageDraw.Draw(img)


def finish(img, size, path):
    img = img.resize(size, Image.LANCZOS)
    img.save(os.path.join(OUT, path))
    print("wrote", path, size)


def rounded_rect(draw, box, radius, fill=None, outline=None, width=1):
    draw.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)


def lerp_color(c1, c2, t):
    return tuple(int(a + (b - a) * t) for a, b in zip(c1, c2))


def vertical_gradient_rounded_panel(size, radius, top, bottom, border=None, border_w=0):
    img, draw = canvas(size)
    w, h = img.size
    steps = 96
    for i in range(steps):
        t0 = i / steps
        t1 = (i + 1) / steps
        color = lerp_color(top, bottom, t0)
        band = Image.new("RGBA", (w, int(h / steps) + 2), color)
        img.alpha_composite(band, (0, int(t0 * h)))
    mask, mdraw = canvas(size)
    mdraw.rounded_rectangle([0, 0, w - 1, h - 1], radius=radius * SS, fill=(255, 255, 255, 255))
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    out.paste(img, (0, 0), mask.split()[3])
    if border and border_w:
        bdraw = ImageDraw.Draw(out)
        bdraw.rounded_rectangle([border_w * SS // 2, border_w * SS // 2, w - 1 - border_w * SS // 2,
                                  h - 1 - border_w * SS // 2],
                                 radius=radius * SS, outline=border, width=border_w * SS)
    return out


# ---- Panels & buttons -------------------------------------------------

def make_panel():
    img = vertical_gradient_rounded_panel((256, 256), 28, NAVY_LIGHT, NAVY_DARK, border=GOLD, border_w=3)
    finish(img, (256, 256), "panel_navy.png")


def make_button():
    img = vertical_gradient_rounded_panel((256, 128), 40, GOLD_LIGHT, GOLD, border=(70, 46, 10, 255), border_w=3)
    finish(img, (256, 128), "button_gold.png")


def make_dropdown_bg():
    img = vertical_gradient_rounded_panel((256, 128), 24, NAVY, NAVY_DARK, border=GOLD, border_w=2)
    finish(img, (256, 128), "dropdown_bg.png")


def make_modal_box():
    img = vertical_gradient_rounded_panel((256, 256), 32, NAVY_LIGHT, NAVY_DARK, border=GOLD, border_w=4)
    finish(img, (256, 256), "modal_box.png")


# ---- Table felt --------------------------------------------------------

def make_table_felt():
    size = (512, 512)
    img, draw = canvas(size)
    w, h = img.size
    cx, cy = w / 2, h / 2
    max_r = math.hypot(cx, cy)
    steps = 64
    for i in range(steps, 0, -1):
        t = i / steps
        r = max_r * t
        color = lerp_color(FELT, FELT_DARK, 1 - t)
        draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=color)
    # subtle border vignette ring
    draw.ellipse([8 * SS, 8 * SS, w - 8 * SS, h - 8 * SS], outline=(0, 0, 0, 60), width=6 * SS)
    finish(img, size, "table_felt.png")


# ---- Avatar -------------------------------------------------------------

def make_avatar_placeholder():
    size = (256, 256)
    img, draw = canvas(size)
    w, h = img.size
    cx, cy = w / 2, h / 2
    r = w / 2 - 6 * SS
    # background disc
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=NAVY_LIGHT)
    # generic silhouette bust
    head_r = r * 0.34
    draw.ellipse([cx - head_r, cy - r * 0.62 - head_r, cx + head_r, cy - r * 0.62 + head_r], fill=(60, 88, 130, 255))
    body_top = cy - r * 0.05
    draw.pieslice([cx - r * 0.85, body_top - r * 0.85, cx + r * 0.85, body_top + r * 0.85], 180, 360,
                  fill=(60, 88, 130, 255))
    # gold ring frame
    draw.ellipse([4 * SS, 4 * SS, w - 4 * SS, h - 4 * SS], outline=GOLD, width=8 * SS)
    finish(img, size, "avatar_placeholder.png")


# ---- Suit glyphs (generic geometric shapes, not copied from any font/app) --

def _heart_path(cx, cy, s):
    pts = []
    for t in range(0, 361, 4):
        a = math.radians(t)
        x = 16 * math.sin(a) ** 3
        y = 13 * math.cos(a) - 5 * math.cos(2 * a) - 2 * math.cos(3 * a) - math.cos(4 * a)
        pts.append((cx + x * s, cy - y * s))
    return pts


def make_suit(name, color, shape):
    size = (200, 200)
    img, draw = canvas(size)
    w, h = img.size
    cx, cy = w / 2, h / 2
    s = (size[0] / 44) * SS  # scale in supersampled-pixel space; size[0] is the LOGICAL size, not img.size

    if shape == "heart":
        draw.polygon(_heart_path(cx, cy, s), fill=color)
    elif shape == "spade":
        pts = _heart_path(cx, cy, s)
        pts = [(x, h - y + 2 * cy - h) for x, y in pts]  # flip vertically about center
        draw.polygon(pts, fill=color)
        draw.polygon([(cx - 5 * s, cy + 14 * s), (cx + 5 * s, cy + 14 * s), (cx, cy + 8 * s)], fill=color)
    elif shape == "diamond":
        r = 15 * s
        draw.polygon([(cx, cy - r), (cx + r * 0.72, cy), (cx, cy + r), (cx - r * 0.72, cy)], fill=color)
    elif shape == "club":
        lobe = 8.5 * s
        draw.ellipse([cx - lobe, cy - 14 * s, cx + lobe, cy - 14 * s + 2 * lobe], fill=color)
        draw.ellipse([cx - 14 * s, cy - 2 * s, cx - 14 * s + 2 * lobe, cy - 2 * s + 2 * lobe], fill=color)
        draw.ellipse([cx + 14 * s - 2 * lobe, cy - 2 * s, cx + 14 * s, cy - 2 * s + 2 * lobe], fill=color)
        draw.polygon([(cx - 5 * s, cy + 16 * s), (cx + 5 * s, cy + 16 * s), (cx, cy + 6 * s)], fill=color)
    elif shape == "sun":
        r = 8 * s
        draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=color)
        for i in range(12):
            a = math.radians(i * 30)
            x0, y0 = cx + math.cos(a) * r * 1.35, cy + math.sin(a) * r * 1.35
            x1, y1 = cx + math.cos(a) * r * 2.0, cy + math.sin(a) * r * 2.0
            draw.line([x0, y0, x1, y1], fill=color, width=int(2.2 * s))

    finish(img, size, f"suit_{name}.png")


# ---- HUD icons ------------------------------------------------------------

def make_icon_settings():
    size = (160, 160)
    img, draw = canvas(size)
    w, h = img.size
    cx, cy = w / 2, h / 2
    outer_r = w * 0.34
    inner_r = w * 0.16
    teeth = 8
    tooth_len = w * 0.09
    for i in range(teeth):
        a = math.radians(i * 360 / teeth)
        x0 = cx + math.cos(a) * (outer_r - tooth_len * 0.3)
        y0 = cy + math.sin(a) * (outer_r - tooth_len * 0.3)
        x1 = cx + math.cos(a) * (outer_r + tooth_len)
        y1 = cy + math.sin(a) * (outer_r + tooth_len)
        draw.line([x0, y0, x1, y1], fill=GOLD, width=int(w * 0.11))
    draw.ellipse([cx - outer_r, cy - outer_r, cx + outer_r, cy + outer_r], fill=GOLD)
    draw.ellipse([cx - inner_r, cy - inner_r, cx + inner_r, cy + inner_r], fill=(0, 0, 0, 0))
    # cut the center hole using composite mask
    hole = Image.new("RGBA", img.size, (0, 0, 0, 0))
    hdraw = ImageDraw.Draw(hole)
    hdraw.ellipse([cx - inner_r, cy - inner_r, cx + inner_r, cy + inner_r], fill=(255, 255, 255, 255))
    img = Image.alpha_composite(img, Image.new("RGBA", img.size, (0, 0, 0, 0)))
    r, g, b, a = img.split()
    hole_mask = hole.split()[3].point(lambda v: 255 - v)
    a = Image.composite(a, Image.new("L", img.size, 0), hole_mask)
    img = Image.merge("RGBA", (r, g, b, a))
    finish(img, size, "icon_settings.png")


def make_icon_chat():
    size = (160, 160)
    img, draw = canvas(size)
    w, h = img.size
    rounded_rect(draw, [w * 0.1, h * 0.12, w * 0.9, h * 0.68], radius=int(w * 0.14), fill=GOLD)
    draw.polygon([(w * 0.28, h * 0.66), (w * 0.42, h * 0.66), (w * 0.24, h * 0.86)], fill=GOLD)
    for dx in (0.32, 0.5, 0.68):
        draw.ellipse([w * dx - w * 0.035, h * 0.36, w * dx + w * 0.035, h * 0.36 + w * 0.07], fill=NAVY_DARK)
    finish(img, size, "icon_chat.png")


def make_icon_score():
    size = (160, 160)
    img, draw = canvas(size)
    w, h = img.size
    cx = w / 2
    draw.polygon([(w * 0.3, h * 0.2), (w * 0.7, h * 0.2), (w * 0.62, h * 0.55), (w * 0.38, h * 0.55)], fill=GOLD)
    draw.arc([w * 0.14, h * 0.16, w * 0.34, h * 0.42], 90, 270, fill=GOLD, width=int(w * 0.05))
    draw.arc([w * 0.66, h * 0.16, w * 0.86, h * 0.42], -90, 90, fill=GOLD, width=int(w * 0.05))
    rounded_rect(draw, [cx - w * 0.05, h * 0.55, cx + w * 0.05, h * 0.66], radius=int(w * 0.02), fill=GOLD)
    rounded_rect(draw, [w * 0.28, h * 0.66, w * 0.72, h * 0.78], radius=int(w * 0.04), fill=GOLD)
    finish(img, size, "icon_score.png")


def make_icon_king():
    size = (160, 160)
    img, draw = canvas(size)
    w, h = img.size
    base_y = h * 0.68
    pts = [(w * 0.18, base_y), (w * 0.18, h * 0.4), (w * 0.34, h * 0.55), (w * 0.5, h * 0.28),
           (w * 0.66, h * 0.55), (w * 0.82, h * 0.4), (w * 0.82, base_y)]
    draw.polygon(pts, fill=GOLD)
    rounded_rect(draw, [w * 0.16, base_y, w * 0.84, h * 0.78], radius=int(w * 0.03), fill=GOLD)
    for dx in (0.18, 0.5, 0.82):
        draw.ellipse([w * dx - w * 0.045, h * 0.24, w * dx + w * 0.045, h * 0.24 + w * 0.09], fill=RED)
    finish(img, size, "icon_king.png")


def make_icon_kooz():
    size = (160, 160)
    img, draw = canvas(size)
    w, h = img.size
    cx, cy = w / 2, h / 2
    r = w * 0.32
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=BLUE_ACCENT)
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], outline=GOLD, width=int(w * 0.03))
    r2 = r * 0.5
    draw.polygon([(cx, cy - r2), (cx + r2 * 0.87, cy - r2 * 0.5), (cx + r2 * 0.87, cy + r2 * 0.5),
                  (cx, cy + r2), (cx - r2 * 0.87, cy + r2 * 0.5), (cx - r2 * 0.87, cy - r2 * 0.5)],
                 fill=(255, 255, 255, 230))
    finish(img, size, "icon_kooz.png")


def make_icon_last_trick():
    size = (160, 160)
    img, draw = canvas(size)
    w, h = img.size
    rounded_rect(draw, [w * 0.42, h * 0.18, w * 0.86, h * 0.62], radius=int(w * 0.08),
                 fill=CREAM, outline=NAVY_DARK, width=int(w * 0.015))
    rounded_rect(draw, [w * 0.16, h * 0.3, w * 0.6, h * 0.82], radius=int(w * 0.08),
                 fill=CREAM, outline=NAVY_DARK, width=int(w * 0.02))
    finish(img, size, "icon_last_trick.png")


def make_icon_timer_ring():
    size = (160, 160)
    img, draw = canvas(size)
    w, h = img.size
    cx, cy = w / 2, h / 2
    r = w * 0.4
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], outline=GOLD, width=int(w * 0.07))
    finish(img, size, "icon_timer_ring.png")


def make_icon_timer_fill():
    # solid disc used with Image.Type.Filled (Radial360) as the depleting turn-timer.
    size = (160, 160)
    img, draw = canvas(size)
    w, h = img.size
    draw.ellipse([w * 0.08, h * 0.08, w * 0.92, h * 0.92], fill=GOLD_LIGHT)
    finish(img, size, "icon_timer_fill.png")


def make_icon_rank():
    size = (160, 160)
    img, draw = canvas(size)
    w, h = img.size
    draw.polygon([(w * 0.5, h * 0.12), (w * 0.85, h * 0.28), (w * 0.85, h * 0.6), (w * 0.5, h * 0.9),
                  (w * 0.15, h * 0.6), (w * 0.15, h * 0.28)], fill=GOLD)
    cx, cy, r = w / 2, h * 0.48, w * 0.14
    star = []
    for i in range(10):
        a = math.radians(i * 36 - 90)
        rad = r if i % 2 == 0 else r * 0.45
        star.append((cx + math.cos(a) * rad, cy + math.sin(a) * rad))
    draw.polygon(star, fill=NAVY_DARK)
    finish(img, size, "icon_rank.png")


# ---- Center table suit compass -------------------------------------------

def make_compass():
    size = (300, 300)
    img, draw = canvas(size)
    w, h = img.size
    cx, cy = w / 2, h / 2
    r = w * 0.46
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], outline=GOLD, width=int(w * 0.02))
    draw.line([cx - r, cy, cx + r, cy], fill=GOLD, width=int(w * 0.012))
    draw.line([cx, cy - r, cx, cy + r], fill=GOLD, width=int(w * 0.012))
    s = w * 0.11
    _draw_glyph_on(draw, "spade", cx, cy - r * 0.5, s, BLACK_INK, w)
    _draw_glyph_on(draw, "heart", cx + r * 0.5, cy, s, RED, w)
    _draw_glyph_on(draw, "diamond", cx, cy + r * 0.5, s, RED, w)
    _draw_glyph_on(draw, "club", cx - r * 0.5, cy, s, BLACK_INK, w)
    finish(img, size, "compass_center.png")


def _draw_glyph_on(draw, shape, cx, cy, s, color, canvas_w):
    scale = s / (canvas_w / 44)
    if shape == "heart":
        pts = _heart_path(cx, cy, scale)
        draw.polygon(pts, fill=color)
    elif shape == "spade":
        pts = _heart_path(cx, cy, scale)
        pts = [(x, 2 * cy - y) for x, y in pts]
        draw.polygon(pts, fill=color)
        draw.polygon([(cx - 5 * scale, cy + 14 * scale), (cx + 5 * scale, cy + 14 * scale),
                       (cx, cy + 8 * scale)], fill=color)
    elif shape == "diamond":
        r = 15 * scale
        draw.polygon([(cx, cy - r), (cx + r * 0.72, cy), (cx, cy + r), (cx - r * 0.72, cy)], fill=color)
    elif shape == "club":
        lobe = 8.5 * scale
        draw.ellipse([cx - lobe, cy - 14 * scale, cx + lobe, cy - 14 * scale + 2 * lobe], fill=color)
        draw.ellipse([cx - 14 * scale, cy - 2 * scale, cx - 14 * scale + 2 * lobe, cy - 2 * scale + 2 * lobe],
                      fill=color)
        draw.ellipse([cx + 14 * scale - 2 * lobe, cy - 2 * scale, cx + 14 * scale, cy - 2 * scale + 2 * lobe],
                      fill=color)
        draw.polygon([(cx - 5 * scale, cy + 16 * scale), (cx + 5 * scale, cy + 16 * scale),
                       (cx, cy + 6 * scale)], fill=color)


# ---- Card back & face frame -----------------------------------------------

def make_card_back():
    size = (220, 308)
    img, draw = canvas(size)
    w, h = img.size
    rounded_rect(draw, [4 * SS, 4 * SS, w - 4 * SS, h - 4 * SS], radius=int(w * 0.09),
                 fill=NAVY_DARK, outline=GOLD, width=int(w * 0.02))
    cx, cy = w / 2, h / 2
    rounded_rect(draw, [w * 0.14, h * 0.14, w * 0.86, h * 0.86], radius=int(w * 0.07), outline=GOLD,
                 width=int(w * 0.012))
    r = w * 0.16
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], outline=GOLD, width=int(w * 0.015))
    s = w * 0.09
    _draw_glyph_on(draw, "spade", cx, cy, s, GOLD, w)
    for dx, dy in [(-1, -1), (1, -1), (-1, 1), (1, 1)]:
        _draw_glyph_on(draw, "diamond", cx + dx * w * 0.28, cy + dy * h * 0.28, w * 0.045, GOLD, w)
    finish(img, size, "card_back.png")


def make_card_face_frame():
    size = (220, 308)
    img, draw = canvas(size)
    w, h = img.size
    rounded_rect(draw, [4 * SS, 4 * SS, w - 4 * SS, h - 4 * SS], radius=int(w * 0.09),
                 fill=CREAM, outline=(40, 30, 10, 255), width=int(w * 0.015))
    finish(img, size, "card_face_frame.png")


def make_icon_coin():
    size = (160, 160)
    img, draw = canvas(size)
    w, h = img.size
    for i, (dx, dy) in enumerate([(-10, 10), (-4, 4), (0, 0)]):
        cx, cy = w / 2 + dx * SS, h / 2 + dy * SS
        r = w * 0.32
        draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=GOLD, outline=(120, 84, 20, 255), width=int(w * 0.02))
    cx, cy = w / 2, h / 2
    r = w * 0.32
    draw.ellipse([cx - r * 0.6, cy - r * 0.6, cx + r * 0.6, cy + r * 0.6], outline=(120, 84, 20, 255),
                 width=int(w * 0.015))
    finish(img, size, "icon_coin.png")


def make_icon_flame():
    size = (160, 160)
    img, draw = canvas(size)
    w, h = img.size
    cx = w / 2
    pts = [(cx, h * 0.14), (cx + w * 0.22, h * 0.42), (cx + w * 0.16, h * 0.5), (cx + w * 0.3, h * 0.72),
           (cx, h * 0.9), (cx - w * 0.3, h * 0.72), (cx - w * 0.16, h * 0.5), (cx - w * 0.22, h * 0.42)]
    draw.polygon(pts, fill=(224, 92, 38, 255))
    pts2 = [(cx, h * 0.36), (cx + w * 0.1, h * 0.55), (cx, h * 0.78), (cx - w * 0.1, h * 0.55)]
    draw.polygon(pts2, fill=GOLD_LIGHT)
    finish(img, size, "icon_flame.png")


def make_screen_bg_navy():
    size = (512, 512)
    img, draw = canvas(size)
    w, h = img.size
    steps = 64
    for i in range(steps):
        t0 = i / steps
        color = lerp_color(NAVY_LIGHT, NAVY_DARK, t0)
        band = Image.new("RGBA", (w, int(h / steps) + 2), color)
        img.alpha_composite(band, (0, int(t0 * h)))
    finish(img, size, "screen_bg_navy.png")


def make_badge_circle():
    size = (160, 160)
    img, draw = canvas(size)
    w, h = img.size
    cx, cy = w / 2, h / 2
    r = w * 0.42
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=GOLD, outline=NAVY_DARK, width=int(w * 0.035))
    finish(img, size, "badge_circle_gold.png")


if __name__ == "__main__":
    make_panel()
    make_button()
    make_dropdown_bg()
    make_modal_box()
    make_table_felt()
    make_avatar_placeholder()
    make_suit("spade", BLACK_INK, "spade")
    make_suit("heart", RED, "heart")
    make_suit("diamond", RED, "diamond")
    make_suit("club", BLACK_INK, "club")
    make_suit("sans", GOLD, "sun")
    make_icon_settings()
    make_icon_chat()
    make_icon_score()
    make_icon_king()
    make_icon_kooz()
    make_icon_last_trick()
    make_icon_timer_ring()
    make_icon_timer_fill()
    make_icon_rank()
    make_compass()
    make_card_back()
    make_card_face_frame()
    make_badge_circle()
    make_icon_coin()
    make_icon_flame()
    make_screen_bg_navy()
    print("done")
