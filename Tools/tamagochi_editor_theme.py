"""G.10: the look of the Tamagochi Editor: warm paper, round cards, one green for what can be pressed and one pink for
what is chosen. Every picture of a control is drawn here in memory; the editor needs nothing but Python and Tk."""
import math
import struct
import tkinter as tk
import zlib
from tkinter import ttk

PAPER = "#f4ecdf"     # the window
CARD = "#fffdf8"      # cards and fields
INK = "#453b33"
SOFT = "#85776a"      # explanations
LINE = "#e2d5c1"
GREEN = "#5c9c84"
GREEN_DARK = "#477f69"
PINK = "#e88fa4"
PINK_SOFT = "#fbe3e8"
AMBER = "#c2701c"     # a value that was changed and not sent yet
SAND = "#efe5d5"
FAINT = "#b9ac9b"

BAR_COLOURS = {"Joy": "#eb9bac", "Fullness": "#e9a55a", "Energy": "#5c9c84", "Fun": "#7aa7d6"}


def rgb(colour):
    return tuple(int(colour[i:i + 2], 16) for i in (1, 3, 5))


def png(width, height, pixel, grow=(0, 0)):
    """A picture from pixel(x, y) -> (r, g, b, a). "grow" repeats its middle column and row that many times."""
    rows = bytearray()
    for y in range(height):
        line = [bytes(pixel(x, y)) for x in range(width)]
        row = b"\0" + b"".join(line[:width // 2]) + line[width // 2] * grow[0] + b"".join(line[width // 2:])
        rows.extend(row * (1 + grow[1]) if y == height // 2 else row)
    width, height = width + grow[0], height + grow[1]

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(bytes(rows), 9)) + chunk(b"IEND", b""))


def _outside(x, y, width, height, radius):
    """Distance of a pixel to the edge of a rounded rectangle (negative inside)."""
    dx = abs(x + .5 - width / 2) - (width / 2 - radius)
    dy = abs(y + .5 - height / 2) - (height / 2 - radius)
    return math.hypot(max(dx, 0), max(dy, 0)) + min(max(dx, dy), 0) - radius


def rounded(width, height, radius, fill, border=None, around=None, grow=(120, 0)):
    """A rounded plate; "around" is what lies behind it (none: transparent)."""
    inner, edge = rgb(fill), rgb(border or fill)
    back = rgb(around) if around else None

    def pixel(x, y):
        out = _outside(x, y, width, height, radius)
        cover = min(1, max(0, .5 - out))
        line = min(1, max(0, .5 - (out + 1.2))) if border else 1
        colour = tuple(round(e + (i - e) * line) for i, e in zip(inner, edge))
        if back is None:
            return (*colour, round(255 * cover))
        return (*(round(b + (c - b) * cover) for c, b in zip(colour, back)), 255)
    return png(width, height, pixel, grow)


def disc(size, fill, border=None, shine=False):
    """A round swatch or knob; "shine" adds the light of a shiny coat."""
    base = rgb(fill)
    edge = rgb(border or fill)

    def pixel(x, y):
        out = math.hypot(x + .5 - size / 2, y + .5 - size / 2) - size / 2 + .6
        cover = min(1, max(0, .5 - out))
        line = min(1, max(0, .5 - (out + 1.3))) if border else 1
        colour = [e + (b - e) * line for b, e in zip(base, edge)]
        if shine:
            light = max(0, 1 - math.hypot(x - size * .34, y - size * .30) / (size * .24))
            colour = [c + (255 - c) * min(1, light * 1.5) for c in colour]
        return (*(round(c) for c in colour), round(255 * cover))
    return png(size, size, pixel)


def half_disc(size, left, right, border=LINE, shine=False):
    """Two colours in one swatch: a Two-tone coat."""
    a, b, edge = rgb(left), rgb(right), rgb(border)

    def pixel(x, y):
        out = math.hypot(x + .5 - size / 2, y + .5 - size / 2) - size / 2 + .6
        cover = min(1, max(0, .5 - out))
        line = min(1, max(0, .5 - (out + 1.3)))
        colour = a if x + y < size else b
        colour = [e + (c - e) * line for c, e in zip(colour, edge)]
        if shine:
            light = max(0, 1 - math.hypot(x - size * .34, y - size * .30) / (size * .24))
            colour = [c + (255 - c) * min(1, light * 1.5) for c in colour]
        return (*(round(c) for c in colour), round(255 * cover))
    return png(size, size, pixel)


def _switch(on, off=False):
    """A small sliding switch for yes and no."""
    width, height = 34, 20
    body = rgb(GREEN if on else "#d6c9b6")
    if off:
        body = tuple(round(c + (255 - c) * .5) for c in body)
    middle = width - height / 2 if on else height / 2

    def pixel(x, y):
        cover = min(1, max(0, .5 - _outside(x, y, width, height, height / 2)))
        knob = min(1, max(0, height / 2 - 2.5 - math.hypot(x + .5 - middle, y + .5 - height / 2) + .5))
        return (*(round(c + (255 - c) * knob) for c in body), round(255 * cover))
    return png(width, height, pixel)


def _arrow(up=False, colour=SOFT, size=16):
    ink = rgb(colour)

    def pixel(x, y):
        px, py = x + .5 - size / 2, (y + .5 - size / 2) * (-1 if up else 1)
        distance = abs(py - (1.8 - abs(px) * .9)) / 1.35 if abs(px) < 4.4 else 9
        return (*ink, round(255 * min(1, max(0, 1.35 - distance))))
    return png(size, size, pixel)


class Theme:
    """Applies the look to one window and keeps its pictures alive."""

    def __init__(self, window):
        self.window = window
        self.images = {}
        style = ttk.Style(window)
        style.theme_use("clam")
        window.configure(background=PAPER)
        for name, value in (("*Canvas.background", CARD), ("*Text.background", CARD), ("*Text.foreground", INK), ("*Text.relief", "flat"),
                            ("*Text.borderWidth", 0), ("*Text.highlightThickness", 0), ("*Text.font", "TkDefaultFont"),
                            ("*TCombobox*Listbox.background", CARD), ("*TCombobox*Listbox.foreground", INK), ("*TCombobox*Listbox.font", "TkDefaultFont"),
                            ("*TCombobox*Listbox.selectBackground", PINK_SOFT), ("*TCombobox*Listbox.selectForeground", INK),
                            ("*TCombobox*Listbox.borderWidth", 0), ("*Menu.background", CARD), ("*Menu.foreground", INK),
                            ("*Menu.activeBackground", PINK_SOFT), ("*Menu.activeForeground", INK)):
            window.option_add(name, value)
        import tkinter.font as fonts
        for name in ("TkDefaultFont", "TkTextFont", "TkMenuFont", "TkHeadingFont"):
            fonts.nametofont(name, root=window).configure(family="Segoe UI", size=9 if name != "TkHeadingFont" else 9)
        style.configure(".", background=CARD, foreground=INK, fieldbackground=CARD, bordercolor=LINE, lightcolor=CARD, darkcolor=CARD,
                        troughcolor=SAND, focuscolor=GREEN, selectbackground=PINK_SOFT, selectforeground=INK, insertcolor=INK, font="TkDefaultFont")
        style.map(".", foreground=[("disabled", FAINT)])
        # Plates: the ground of the window, cards on it.
        style.configure("Ground.TFrame", background=PAPER)
        style.configure("Ground.TLabel", background=PAPER)
        style.configure("GroundSoft.TLabel", background=PAPER, foreground=SOFT)
        style.configure("Soft.TLabel", foreground=SOFT)
        style.configure("Changed.TLabel", foreground=AMBER)
        style.configure("Title.TLabel", font=("Segoe UI Semibold", 15))
        style.configure("Subject.TLabel", font=("Segoe UI Semibold", 15))
        style.configure("Help.TLabel", foreground=SOFT)
        style.configure("Strong.TLabel", font=("Segoe UI Semibold", 10))
        self.plate(style, "Card", {"": rounded(28, 28, 10, CARD, LINE, PAPER, (420, 320))}, 11, padding=2)
        style.layout("Card.TFrame", [("Card.plate", {"sticky": "nswe"})])
        style.configure("Card.TFrame", background=CARD, padding=6)
        # Buttons.
        self.plate(style, "Button", {"": rounded(24, 24, 8, CARD, LINE), "disabled": rounded(24, 24, 8, "#f8f2e7", "#ece1cf"),
                                     "pressed": rounded(24, 24, 8, "#f3cfd7", PINK), "active": rounded(24, 24, 8, PINK_SOFT, PINK)}, 9)
        self.plate(style, "Accent", {"": rounded(24, 24, 8, GREEN), "disabled": rounded(24, 24, 8, "#cfdcd2"),
                                     "pressed": rounded(24, 24, 8, "#3b6d5a"), "active": rounded(24, 24, 8, GREEN_DARK)}, 9)
        self.plate(style, "Tab", {"": rounded(24, 24, 8, PAPER), "selected": rounded(24, 24, 8, GREEN), "active": rounded(24, 24, 8, SAND)}, 9)
        self.plate(style, "Pill", {"": rounded(24, 24, 8, SAND), "disabled": rounded(24, 24, 8, "#f8f2e7"), "selected": rounded(24, 24, 8, PINK),
                                   "active": rounded(24, 24, 8, PINK_SOFT)}, 9)
        for name, plate, padding in (("TButton", "Button", (13, 6)), ("Accent.TButton", "Accent", (18, 8)), ("Tab.Toolbutton", "Tab", (11, 6)),
                                     ("Pill.Toolbutton", "Pill", (10, 5))):
            kind = "Toolbutton" if name.endswith("Toolbutton") else "Button"
            style.layout(name, [(plate + ".plate", {"sticky": "nswe", "children": [(kind + ".padding", {"sticky": "nswe", "children": [
                (kind + ".label", {"sticky": "nswe"})]})]})])
            style.configure(name, padding=padding, background=PAPER if name in ("Accent.TButton", "Tab.Toolbutton") else CARD, anchor="center")
        style.configure("Accent.TButton", foreground="#ffffff", font=("Segoe UI Semibold", 9))
        style.map("Accent.TButton", foreground=[("disabled", "#ffffff")], background=[])
        style.map("Tab.Toolbutton", foreground=[("selected", "#ffffff")], background=[])
        style.map("Pill.Toolbutton", foreground=[("selected", "#ffffff"), ("disabled", FAINT)], background=[])
        style.map("TButton", foreground=[("disabled", FAINT)], background=[])
        style.configure("Bottom.TButton", background=PAPER)
        style.layout("Section.TButton", [("Button.padding", {"sticky": "nswe", "children": [("Button.label", {"sticky": "nswe"})]})])
        style.configure("Section.TButton", anchor="w", padding=(4, 3), font=("Segoe UI Semibold", 10), background=CARD, foreground=INK, relief="flat")
        style.map("Section.TButton", foreground=[("active", GREEN_DARK)], background=[])
        # Fields.
        self.plate(style, "Field", {"": rounded(24, 24, 7, "#ffffff", LINE), "disabled": rounded(24, 24, 7, "#f8f2e7", "#ece1cf"),
                                    "focus": rounded(24, 24, 7, "#ffffff", GREEN)}, 8)
        self.picture("down", _arrow())
        self.picture("up", _arrow(True))
        self.picture("down-small", _arrow(size=11))
        self.picture("up-small", _arrow(True, size=11))
        style.element_create("Pick.arrow", "image", self.images["down"], width=20, sticky="")
        style.layout("TEntry", [("Field.plate", {"sticky": "nswe", "children": [("Entry.padding", {"sticky": "nswe", "children": [("Entry.textarea", {"sticky": "nswe"})]})]})])
        style.layout("TCombobox", [("Field.plate", {"sticky": "nswe", "children": [("Pick.arrow", {"side": "right", "sticky": "ns"}),
                                   ("Combobox.padding", {"sticky": "nswe", "expand": 1, "children": [("Combobox.textarea", {"sticky": "nswe"})]})]})])
        # (ttk finds the parts it works with by the last word of their names: uparrow, slider, thumb, pbar.)
        style.element_create("Mori.uparrow", "image", self.images["up-small"], width=16, sticky="")
        style.element_create("Mori.downarrow", "image", self.images["down-small"], width=16, sticky="")
        style.layout("TSpinbox", [("Field.plate", {"sticky": "nswe", "children": [("null", {"side": "right", "sticky": "", "children": [
            ("Mori.uparrow", {"side": "top", "sticky": "e"}), ("Mori.downarrow", {"side": "bottom", "sticky": "e"})]}),
            ("Spinbox.padding", {"sticky": "nswe", "children": [("Spinbox.textarea", {"sticky": "nswe"})]})]})])
        for name in ("TEntry", "TCombobox", "TSpinbox"):
            style.configure(name, padding=(9, 6) if name != "TSpinbox" else (9, 5), background=CARD, fieldbackground="#ffffff", foreground=INK, insertcolor=INK)
            style.map(name, foreground=[("disabled", FAINT)], fieldbackground=[], selectbackground=[("!focus", "#ffffff")], selectforeground=[("!focus", INK)])
        # Yes and no.
        for name, data in (("on", _switch(True)), ("off", _switch(False)), ("on-dim", _switch(True, True)), ("off-dim", _switch(False, True))):
            self.picture("switch-" + name, data)
        style.element_create("Switch.indicator", "image", self.images["switch-off"], ("disabled", "selected", self.images["switch-on-dim"]),
                             ("disabled", self.images["switch-off-dim"]), ("selected", self.images["switch-on"]), width=40, sticky="w")
        style.layout("TCheckbutton", [("Checkbutton.padding", {"sticky": "nswe", "children": [("Switch.indicator", {"side": "left", "sticky": ""}),
                                      ("Checkbutton.label", {"side": "left", "sticky": "nswe"})]})])
        style.configure("TCheckbutton", padding=2, background=CARD)
        style.map("TCheckbutton", background=[])
        # Sliders, bars, scroll bars.
        self.picture("track", png(12, 18, lambda x, y: (*rgb(SAND), round(255 * min(1, max(0, .5 - _outside(x, y - 6, 12, 6, 3))))), (240, 0)))
        self.picture("knob", disc(18, "#ffffff", GREEN))
        self.picture("knob-on", disc(18, PINK, "#ffffff"))
        self.picture("knob-dim", disc(18, "#f8f2e7", "#d8ccb8"))
        style.element_create("Slide.trough", "image", self.images["track"], border=(4, 0), sticky="we", width=30)
        style.element_create("Slide.slider", "image", self.images["knob"], ("disabled", self.images["knob-dim"]), ("pressed", self.images["knob-on"]),
                             ("active", self.images["knob-on"]), sticky="")
        style.layout("Horizontal.TScale", [("Slide.trough", {"sticky": "we", "children": [("Slide.slider", {"side": "left", "sticky": ""})]})])
        style.configure("Horizontal.TScale", background=CARD)
        style.map("Horizontal.TScale", background=[])
        self.plate(style, "Bar", {"": rounded(12, 10, 5, SAND)}, (5, 0))
        for name, colour in (("Horizontal.TProgressbar", GREEN), *((f"{need}.Horizontal.TProgressbar", c) for need, c in BAR_COLOURS.items())):
            part = "Fill" + name.split(".")[0]
            self.plate(style, part, {"": rounded(12, 10, 5, colour)}, (5, 0), "pbar")
            style.layout(name, [("Bar.plate", {"sticky": "we", "children": [(part + ".pbar", {"side": "left", "sticky": "ns"})]})])
            style.configure(name, background=CARD, thickness=10)
        for way in ("Vertical", "Horizontal"):
            size, grow = ((10, 30), (0, 160)) if way == "Vertical" else ((30, 10), (160, 0))
            self.plate(style, way + "Thumb", {"": rounded(*size, 4, "#d9cbb5", CARD, CARD, grow), "active": rounded(*size, 4, FAINT, CARD, CARD, grow),
                                              "disabled": rounded(*size, 4, CARD, CARD, CARD, grow)}, 5, "thumb")
            style.layout(way + ".TScrollbar", [(way + ".Scrollbar.trough", {"sticky": "nswe", "children": [(way + "Thumb.thumb", {"expand": 1, "sticky": "nswe"})]})])
            style.configure(way + ".TScrollbar", troughcolor=CARD, bordercolor=CARD, background=CARD, relief="flat", borderwidth=0)
        style.configure("Ground.Vertical.TScrollbar", troughcolor=PAPER, bordercolor=PAPER)
        # Lists, groups, inner tabs.
        style.configure("Treeview", background=CARD, fieldbackground=CARD, foreground=INK, rowheight=34, borderwidth=0, relief="flat")
        style.layout("Treeview", [("Treeview.treearea", {"sticky": "nswe"})])
        style.map("Treeview", background=[("selected", PINK_SOFT)], foreground=[("selected", INK)])
        style.configure("Treeview.Heading", background=CARD, foreground=SOFT, relief="flat", borderwidth=0, padding=(4, 3), anchor="w")
        style.map("Treeview.Heading", background=[])
        style.layout("TLabelframe", [("Card.plate", {"sticky": "nswe"})])
        style.configure("TLabelframe", background=CARD, borderwidth=0, padding=8, labelmargins=(6, 6, 0, 2), labeloutside=False)
        style.configure("TLabelframe.Label", background=CARD, foreground=SOFT, font=("Segoe UI Semibold", 9))
        style.configure("TNotebook", background=CARD, borderwidth=0, bordercolor=CARD, lightcolor=CARD, darkcolor=CARD, tabmargins=(0, 0, 0, 4))
        self.plate(style, "Leaf", {"": rounded(24, 24, 8, SAND, around=CARD), "selected": rounded(24, 24, 8, PINK, around=CARD),
                                   "active": rounded(24, 24, 8, PINK_SOFT, around=CARD)}, 9)
        style.layout("TNotebook.Tab", [("Leaf.plate", {"sticky": "nswe", "children": [("Notebook.padding", {"sticky": "nswe", "children": [("Notebook.label", {"sticky": ""})]})]})])
        style.configure("TNotebook.Tab", padding=(11, 6), background=CARD, borderwidth=0)
        style.map("TNotebook.Tab", foreground=[("selected", "#ffffff")], background=[], padding=[], expand=[], lightcolor=[], bordercolor=[])
        style.configure("TPanedwindow", background=PAPER)
        style.configure("Sash", sashthickness=8, gripcount=0, background=PAPER, bordercolor=PAPER, lightcolor=PAPER, darkcolor=PAPER)
        self.style = style

    def picture(self, name, data=None, file=None):
        if name not in self.images:
            self.images[name] = tk.PhotoImage(master=self.window, data=data) if data is not None else tk.PhotoImage(master=self.window, file=file)
        return self.images[name]

    def plate(self, style, name, states, border, part="plate", padding=0):
        """One stretching plate with a picture for every state. Tk does not stretch the middle of a picture but lays it
        side by side, and slowly: so the middle is a large one, and the plate says itself how small it may become."""
        pictures = {state: self.picture(f"{name}-{state}", data) for state, data in states.items()}
        order = [s for s in ("disabled", "pressed", "selected", "active", "focus") if s in pictures]
        style.element_create(f"{name}.{part}", "image", pictures[""], *((s, pictures[s]) for s in order), border=border, sticky="nswe",
                             width=2 * (border if isinstance(border, int) else border[0]), height=2 * border if isinstance(border, int) else 10, padding=padding)

    def swatch(self, first, second=None, shine=False, size=20):
        """The colour of a coat, two colours for a Two-tone one."""
        name = f"swatch-{first}-{second}-{shine}-{size}"
        if name not in self.images:
            self.picture(name, disc(size, first, LINE, shine) if second is None else half_disc(size, first, second, LINE, shine))
        return self.images[name]
