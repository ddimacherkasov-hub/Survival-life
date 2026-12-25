"""Иконки экранных кнопок (комиксный стиль: белая заливка + толстая чёрная обводка).

Запуск: python3 Tools/touch_icons.py  →  Assets/_Project/Resources/UI/TouchIcons/*.png (256×256).
Нужен cairocffi (pip install cairocffi). Перерисовал — закоммить PNG (метафайлы не трогать).
"""
import math
import os

import cairocffi as cairo

S = 256
OUT = os.path.join(os.path.dirname(__file__), '..', 'Assets', '_Project', 'Resources', 'UI', 'TouchIcons')
INK = (0.05, 0.04, 0.04)
WHITE = (0.97, 0.95, 0.9)
RED = (0.86, 0.16, 0.12)
EDGE = 16  # толщина чёрной обводки (снаружи половина)


def canvas():
    surface = cairo.ImageSurface(cairo.FORMAT_ARGB32, S, S)
    ctx = cairo.Context(surface)
    ctx.set_line_join(cairo.LINE_JOIN_ROUND)
    ctx.set_line_cap(cairo.LINE_CAP_ROUND)
    return surface, ctx


def save(surface, name):
    os.makedirs(OUT, exist_ok=True)
    surface.write_to_png(os.path.join(OUT, name + '.png'))


def shape(ctx, draw, fill=WHITE):
    """Залитая фигура: сначала толстый чёрный контур, потом заливка поверх."""
    draw(ctx)
    ctx.set_source_rgb(*INK)
    ctx.set_line_width(EDGE * 2)
    ctx.stroke_preserve()
    ctx.set_source_rgb(*fill)
    ctx.fill()


def lines(ctx, draw, width, color=WHITE):
    """Линии: чёрная подложка шире, белая линия сверху."""
    draw(ctx)
    path = ctx.copy_path()
    ctx.set_source_rgb(*INK)
    ctx.set_line_width(width + EDGE * 2)
    ctx.stroke()
    ctx.append_path(path)
    ctx.set_source_rgb(*color)
    ctx.set_line_width(width)
    ctx.stroke()


def rounded(ctx, x0, y0, x1, y1, r):
    ctx.new_sub_path()
    ctx.arc(x1 - r, y0 + r, r, -math.pi / 2, 0)
    ctx.arc(x1 - r, y1 - r, r, 0, math.pi / 2)
    ctx.arc(x0 + r, y1 - r, r, math.pi / 2, math.pi)
    ctx.arc(x0 + r, y0 + r, r, math.pi, 1.5 * math.pi)
    ctx.close_path()


def arrow_head(ctx, x, y, angle, size):
    """Треугольник-наконечник в точке (x, y), смотрит по углу angle."""
    ctx.move_to(x + math.cos(angle) * size, y + math.sin(angle) * size)
    ctx.line_to(x + math.cos(angle + 2.3) * size, y + math.sin(angle + 2.3) * size)
    ctx.line_to(x + math.cos(angle - 2.3) * size, y + math.sin(angle - 2.3) * size)
    ctx.close_path()


def arc_arrow(ctx, cx, cy, r, a0, a1, width, head):
    """Дуга по часовой от a0 до a1 с наконечником на конце."""
    def body(c):
        c.new_path()
        c.arc(cx, cy, r, a0, a1)
    lines(ctx, body, width)
    ex, ey = cx + math.cos(a1) * r, cy + math.sin(a1) * r
    shape(ctx, lambda c: arrow_head(c, ex, ey, a1 + math.pi / 2, head))


# ---------- Иконки ----------

def fire():
    surface, ctx = canvas()
    c = S / 2

    def ring(x):
        x.new_path()
        x.arc(c, c, 74, 0, 2 * math.pi)
    lines(ctx, ring, 18)

    def ticks(x):
        x.new_path()
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            x.move_to(c + dx * 44, c + dy * 44)
            x.line_to(c + dx * 112, c + dy * 112)
    lines(ctx, ticks, 18)
    shape(ctx, lambda x: (x.new_path(), x.arc(c, c, 13, 0, 2 * math.pi)), RED)
    save(surface, 'fire')


def reload():
    surface, ctx = canvas()
    c = S / 2
    arc_arrow(ctx, c, c, 76, math.radians(200), math.radians(330), 22, 34)
    arc_arrow(ctx, c, c, 76, math.radians(20), math.radians(150), 22, 34)
    save(surface, 'reload')


def grenade_shape(ctx, ox=0.0, oy=0.0, k=1.0):
    def p(x, y):
        return ox + x * k, oy + y * k

    def lever(c):
        c.new_path()
        c.move_to(*p(150, 66))
        c.line_to(*p(186, 76))
        c.line_to(*p(178, 132))
    lines(ctx, lever, 16 * k)

    def ring(c):
        c.new_path()
        x, y = p(84, 66)
        c.arc(x, y, 22 * k, 0, 2 * math.pi)
    lines(ctx, ring, 10 * k)

    def body(c):
        c.new_path()
        x, y = p(128, 158)
        c.save()
        c.translate(x, y)
        c.scale(70 * k, 80 * k)
        c.arc(0, 0, 1, 0, 2 * math.pi)
        c.restore()
    shape(ctx, body)

    def cap(c):
        x0, y0 = p(100, 54)
        x1, y1 = p(156, 86)
        rounded(c, x0, y0, x1, y1, 8 * k)
    shape(ctx, cap)

    # Насечки «лимонки»
    ctx.set_source_rgb(*INK)
    ctx.set_line_width(7 * k)
    ctx.move_to(*p(62, 158))
    ctx.line_to(*p(194, 158))
    ctx.move_to(*p(128, 82))
    ctx.line_to(*p(128, 236))
    ctx.stroke()


def grenade():
    surface, ctx = canvas()
    grenade_shape(ctx, 0, -8)
    save(surface, 'grenade')


def cycle():
    """Следующий метательный предмет: маленькая граната + шеврон."""
    surface, ctx = canvas()
    grenade_shape(ctx, -12, 26, 0.72)

    def chevron(c):
        c.new_path()
        c.move_to(178, 84)
        c.line_to(224, 128)
        c.line_to(178, 172)
    lines(ctx, chevron, 24)
    save(surface, 'cycle')


def swap():
    surface, ctx = canvas()

    def top(c):
        c.new_path()
        c.move_to(48, 92)
        c.line_to(176, 92)
    lines(ctx, top, 24)
    shape(ctx, lambda c: arrow_head(c, 196, 92, 0, 40))

    def bottom(c):
        c.new_path()
        c.move_to(208, 168)
        c.line_to(80, 168)
    lines(ctx, bottom, 24)
    shape(ctx, lambda c: arrow_head(c, 60, 168, math.pi, 40))
    save(surface, 'swap')


def bag():
    surface, ctx = canvas()

    def handle(c):
        c.new_path()
        c.move_to(100, 72)
        c.curve_to(100, 30, 156, 30, 156, 72)
    lines(ctx, handle, 14)
    shape(ctx, lambda c: rounded(c, 62, 64, 194, 226, 34))
    # Клапан и карман
    ctx.set_source_rgb(*INK)
    ctx.set_line_width(8)
    ctx.move_to(64, 112)
    ctx.curve_to(100, 136, 156, 136, 192, 112)
    ctx.stroke()
    shape(ctx, lambda c: rounded(c, 92, 158, 164, 206, 12))
    ctx.set_source_rgb(*INK)
    ctx.set_line_width(8)
    ctx.move_to(92, 176)
    ctx.line_to(164, 176)
    ctx.stroke()
    save(surface, 'bag')


def heal():
    surface, ctx = canvas()

    def handle(c):
        c.new_path()
        c.move_to(98, 66)
        c.line_to(98, 44)
        c.line_to(158, 44)
        c.line_to(158, 66)
    lines(ctx, handle, 14)
    shape(ctx, lambda c: rounded(c, 40, 64, 216, 212, 26))

    def cross(c):
        c.new_path()
        c.rectangle(110, 82, 36, 112)
        c.rectangle(72, 120, 112, 36)
    cross_path = cross
    cross_path(ctx)
    ctx.set_source_rgb(*RED)
    ctx.fill()
    save(surface, 'heal')


# ---------- Подложки (белые, красятся в игре) ----------

def disc():
    surface, ctx = canvas()
    ctx.arc(S / 2, S / 2, S / 2 - 2, 0, 2 * math.pi)
    ctx.set_source_rgb(1, 1, 1)
    ctx.fill()
    save(surface, 'disc')


def ring():
    surface, ctx = canvas()
    ctx.arc(S / 2, S / 2, S / 2 - 10, 0, 2 * math.pi)
    ctx.set_source_rgb(1, 1, 1)
    ctx.set_line_width(14)
    ctx.stroke()
    save(surface, 'ring')


def melee():
    """Бита наискосок и две черты взмаха."""
    surface, ctx = canvas()

    for radius in (128, 176):
        def arc(x):
            x.new_path()
            x.arc(44, 212, radius, -0.5 * math.pi, -0.37 * math.pi)
        lines(ctx, arc, 14, RED)
    ctx.translate(136, 146)
    ctx.rotate(math.radians(45))

    def bat(x):
        x.new_path()
        x.move_to(-9, 92)
        x.line_to(-10, 30)
        x.curve_to(-14, 0, -25, -30, -25, -74)
        x.arc(0, -74, 25, math.pi, 2 * math.pi)
        x.curve_to(25, -30, 14, 0, 10, 30)
        x.line_to(9, 92)
        x.close_path()
    shape(ctx, bat)
    shape(ctx, lambda x: rounded(x, -17, 88, 17, 104, 7))
    ctx.set_source_rgb(*INK)
    ctx.set_line_width(5)
    for y in (46, 60, 74):
        ctx.move_to(-9, y + 4)
        ctx.line_to(9, y - 4)
        ctx.stroke()
    save(surface, 'melee')


def lock():
    """Навесной замок: дужка, корпус и скважина (серые локации в окне «Куда дальше?»)."""
    surface, ctx = canvas()

    def shackle(c):
        c.new_path()
        c.move_to(84, 130)
        c.line_to(84, 88)
        c.arc(128, 88, 44, math.pi, 2 * math.pi)
        c.line_to(172, 130)
    lines(ctx, shackle, 20)
    shape(ctx, lambda c: rounded(c, 50, 116, 206, 230, 22))
    ctx.set_source_rgb(*INK)
    ctx.arc(128, 160, 16, 0, 2 * math.pi)
    ctx.fill()
    ctx.set_line_width(14)
    ctx.move_to(128, 164)
    ctx.line_to(128, 196)
    ctx.stroke()
    save(surface, 'lock')


def stick_base():
    """Основа стика: тёмный круг, светлый ободок и четыре метки направлений."""
    surface, ctx = canvas()
    c = S / 2
    ctx.arc(c, c, c - 4, 0, 2 * math.pi)
    ctx.set_source_rgba(0.05, 0.04, 0.04, 0.45)
    ctx.fill()
    ctx.arc(c, c, c - 9, 0, 2 * math.pi)
    ctx.set_source_rgba(1, 1, 1, 0.85)
    ctx.set_line_width(8)
    ctx.stroke()
    ctx.set_source_rgba(1, 1, 1, 0.7)
    for angle in (0, 90, 180, 270):
        a = math.radians(angle)
        arrow_head(ctx, c + math.cos(a) * (c - 34), c + math.sin(a) * (c - 34), a, 14)
        ctx.fill()
    save(surface, 'stick_base')


def stick_knob():
    surface, ctx = canvas()
    c = S / 2
    ctx.arc(c, c, c - 8, 0, 2 * math.pi)
    ctx.set_source_rgb(*WHITE)
    ctx.fill_preserve()
    ctx.set_source_rgb(*INK)
    ctx.set_line_width(14)
    ctx.stroke()
    ctx.arc(c, c, c * 0.42, 0, 2 * math.pi)
    ctx.set_source_rgba(0.05, 0.04, 0.04, 0.25)
    ctx.set_line_width(8)
    ctx.stroke()
    save(surface, 'stick_knob')


if __name__ == '__main__':
    for make in (fire, reload, melee, grenade, cycle, swap, bag, heal, lock, disc, ring, stick_base, stick_knob):
        make()
    print('ok →', os.path.normpath(OUT))
