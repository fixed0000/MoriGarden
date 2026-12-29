"""G.10: the DNA tab. Both alleles of every trait, what shows of them, the ranks, the family, the look before it is
applied and the odds of the children. The genes stay in the game: the editor sends one validated "genome" request."""
import time
import tkinter as tk
from collections import Counter
from itertools import product
from tkinter import ttk

from tamagochi_editor_theme import AMBER, GREEN_DARK, SOFT

RANKS = "EDCBAS"
HIDDEN = ("Luck", "Intelligence")
NORMAL = "Normal"
SHINY, PLAIN = "Shiny", "Plain"

DNA_HELP = ("Every trait has two alleles, one from each parent. A child gets one of them by chance; the other one stays hidden "
            "and can come out in a later generation.\n\n"
            "Colour: Normal is recessive, all other colours are equal.\n"
            "Tone: Mono-tone and Two-tone are equal.\n"
            "Shiny is dominant: one allele is enough.\n"
            "Ranks: of two different ones the higher shows in three cases of four.\n\n"
            "The picture shows the coat as it is set here, also as an adult or in the Chaos form. Nothing changes in the "
            "garden before Apply changes.")
GENE_HELP = {
    "colour": "Colour\n\nTwo alleles. Normal shows only when both are Normal; of two other colours either can show: choose it under "
              "“Shows”. Colours never mix: a red and a blue parent have red or blue children.",
    "tone": "Tone\n\nMono-tone: one colour all over. Two-tone: the inherited colour together with the accents of the stage, the "
            "specialization and the Alignment. Both alleles are equal.",
    "shiny": "Shiny\n\nA coat that catches the light, in every colour and stage. Dominant: it shows with one allele.",
    "ranks": "Inherited ranks\n\nBorn with: the allele that shows. Now: the rank it has today, one step higher in the ability of its first "
             "cocoon (the step can be inherited). The rank of today is changed in Stats.",
    "paint": "Quick paint\n\nSets both alleles of the colour at once: the Pet and all its children carry it.",
    "partner": "Children\n\nWhat an egg of these two could be, from the alleles as they are in the garden now.",
}


def rank_text(name, value):
    return str(value) if name in HIDDEN else RANKS[max(0, min(5, int(value)))]


def rank_number(name, text):
    text = str(text).strip()
    if name in HIDDEN:
        if not text.isascii() or not text.isdigit() or int(text) > 255:
            raise ValueError(f"{name}: a rank allele must be a whole number from 0 to 255.")
        return int(text)
    if text not in RANKS or len(text) != 1:
        raise ValueError(f"{name}: a rank allele is one of E, D, C, B, A, S.")
    return RANKS.index(text)


def colours_that_can_show(first, second):
    """Both, except a Normal hidden behind another colour."""
    pair = [first] if first == second else [first, second]
    return [c for c in pair if c != NORMAL] or [NORMAL]


def child_odds(a, b, higher=.75):
    """The chances of one egg of two genomes: colour, two-tone, shiny and every rank."""
    def pairs(trait, one, other):
        return [(x, y, .25) for x, y in product((one[trait]["first"], one[trait]["second"]), (other[trait]["first"], other[trait]["second"]))]
    colour, tone, ranks = Counter(), Counter(), {}
    shiny = 0
    for x, y, chance in pairs("colour", a, b):
        shown = colours_that_can_show(x, y)
        for c in shown:
            colour[c] += chance / len(shown)
    for x, y, chance in pairs("tone", a, b):
        tone[x] += chance / 2
        tone[y] += chance / 2
    for x, y, chance in pairs("shiny", a, b):
        shiny += chance if x or y else 0
    for name in a["ranks"]:
        odds = ranks[name] = Counter()
        for x, y, chance in pairs(name, a["ranks"], b["ranks"]):
            if x == y:
                odds[x] += chance
            else:
                odds[max(x, y)] += chance * higher
                odds[min(x, y)] += chance * (1 - higher)
    return dict(colour=colour, tone=tone, shiny=shiny, ranks=ranks)


def look_key(colour, two_tone, shiny, stage, specialization, alignment):
    """The name of a picture of a coat (TamagochiEditorLook.Key in the game)."""
    kind = specialization if stage in ("Adult", "Chaos") else "Normal"
    return "_".join((colour.replace(" ", "-"), "two" if two_tone else "mono", "shiny" if shiny else "plain", stage, kind or "Normal",
                     "Neutral" if stage == "Egg" else alignment))


class DnaEditorMixin:
    # ---- pictures of the coats, drawn by the running game ----
    def look_image(self, key, size=""):
        """The picture if the game has drawn it already; otherwise it is asked for once in a while."""
        catalogue = getattr(self, "dna_catalogue", None)
        if not key or not catalogue:
            return None
        name = f"look-{key}{size}"
        pictures = self.theme.images
        if name in pictures:
            return pictures[name]
        folder = self.directory / catalogue.get("looks", "tamagochi-editor-looks")
        path = folder / f"{key}-r{catalogue.get('lookRevision', 1)}{size}.png"
        whole = folder / f"{key}-r{catalogue.get('lookRevision', 1)}.png"
        if whole.is_file() and path.is_file():
            try:
                return self.theme.picture(name, file=str(path))
            except tk.TclError:
                return None
        self.wanted_looks.setdefault(key, 0)
        return None

    def ask_for_looks(self):
        """One request file of its own; an edit is never held up by it."""
        import json
        if self.connection_state != "Connected" or not getattr(self, "wanted_looks", None):
            return
        now = time.time()
        fresh = [key for key, asked in self.wanted_looks.items() if now - asked > 4][:24]
        if not fresh:
            return
        path = self.directory / "tamagochi-editor-looks-request.json"
        try:
            temporary = path.with_suffix(".tmp")
            temporary.write_text(json.dumps({"session": self.live_session, "looks": fresh}), encoding="utf-8")
            temporary.replace(path)
        except OSError:
            return
        for key in fresh:
            self.wanted_looks[key] = now

    # ---- the tab ----
    def dna_title(self, colour):
        return self.dna_titles.get(colour, colour)

    def build_dna(self):
        self.dna_vars, self.dna_original = {}, {}
        self.dna_widgets = []
        self.dna_preview = None
        if "DNA" not in self.pages:
            return
        data = (getattr(self, "dna_rows", None) or {}).get(self.selected)
        catalogue = getattr(self, "dna_catalogue", None)
        coat = self.section("DNA", "Coat")
        if not data or not catalogue:
            ttk.Label(coat.body, text="Unavailable: this game version publishes no DNA.", style="Changed.TLabel").grid(row=coat.next_row(), column=0, sticky="w")
            return
        self.dna_titles = {c["id"]: c["title"] for c in catalogue["colours"]}
        self.dna_ids = {c["title"]: c["id"] for c in catalogue["colours"]}
        self.dna_paint = {c["id"]: c["paint"] for c in catalogue["colours"]}
        self.dna_snapshot = data
        self.dna_tones = tuple(catalogue["tones"])

        def var(trait, part, value):
            key = (trait, part)
            self.dna_original[key] = value
            self.dna_vars[key] = made = tk.StringVar(value=value)
            made.trace_add("write", lambda *_a, t=trait: self.dna_changed(t))
            return made

        for part in ("first", "second", "shown"):
            var("colour", part, self.dna_title(data["colour"][part]))
            var("tone", part, data["tone"][part])
            var("shiny", part, SHINY if data["shiny"][part] else PLAIN)
        for name, gene in data["ranks"].items():
            for part in ("first", "second", "shown"):
                var(name, part, rank_text(name, gene[part]))

        # The look on one side, the genes on the other; one below the other in a narrow window.
        host = ttk.Frame(coat.body)
        host.grid(row=coat.next_row(), column=0, columnspan=4, sticky="ew")
        coat.body.columnconfigure(0, weight=1)
        look, genes = ttk.Frame(host), ttk.Frame(host)
        arranged = [None]

        def arrange(_event=None):
            if not host.winfo_exists():
                return
            wide = self.pages["DNA"].canvas.winfo_width() >= look.winfo_reqwidth() + genes.winfo_reqwidth() + 70
            if wide == arranged[0]:
                return
            arranged[0] = wide
            look.grid(row=0, column=0, sticky="n", padx=(0, 18 if wide else 0))
            genes.grid(row=0 if wide else 1, column=1 if wide else 0, sticky="nw", pady=(0 if wide else 10, 0))
        look.grid(row=0, column=0, sticky="n", padx=(0, 18))
        genes.grid(row=0, column=1, sticky="nw")
        # The width of the page and what the two halves ask for decide, never the place they have got: that would change
        # with every answer.
        self.pages["DNA"].canvas.bind("<Configure>", arrange, add="+")
        self.dna_arrange = arrange
        self.build_dna_look(look)
        self.build_dna_genes(genes)
        self.build_dna_ranks(self.section("DNA", "Ranks", note="A child is born with one of the two alleles of every ability."), data)
        self.build_dna_family(data)
        self.dna_changed(None)

    def build_dna_look(self, frame):
        self.dna_preview = ttk.Label(frame, text="The game draws the picture…", anchor="center", style="Soft.TLabel", width=36)
        self.dna_preview.grid(row=0, column=0, sticky="n")
        self.dna_caption = tk.StringVar()
        ttk.Label(frame, textvariable=self.dna_caption, style="Strong.TLabel", anchor="center").grid(row=1, column=0, pady=(2, 4))
        life = (getattr(self, "life_rows", None) or {}).get(self.selected) or {}
        stage = life.get("form") or "Child"
        self.look_stage = tk.StringVar(value=stage)
        self.look_type = tk.StringVar(value=life.get("specialization") or "Normal")
        self.look_mood = tk.StringVar(value=life.get("alignment") or "Neutral")
        self.look_types = []
        for row, (variable, choices) in enumerate(((self.look_stage, ("Egg", "Child", "Adult", "Chaos")), (self.look_type, ("Normal", "Swim", "Fly", "Run", "Power")),
                                                   (self.look_mood, ("Neutral", "Light", "Dark"))), 2):
            line = ttk.Frame(frame)
            line.grid(row=row, column=0, pady=2)
            for choice in choices:
                pill = ttk.Radiobutton(line, text=choice, value=choice, variable=variable, style="Pill.Toolbutton", command=self.show_dna_look)
                pill.pack(side="left", padx=1)
                self.help_text_on(pill, "How it would look\n\nThe stage, the specialization and the Alignment of the picture only. The Pet itself keeps its own (Evolution).")
                if variable is self.look_type:
                    self.look_types.append(pill)

    def build_dna_genes(self, frame):
        for column, text in enumerate(("", "Allele 1", "Allele 2", "Shows")):
            ttk.Label(frame, text=text, style="Soft.TLabel").grid(row=0, column=column, sticky="w", padx=(0, 8), pady=(0, 2))
        self.dna_swatches = {}
        titles = tuple(self.dna_ids)
        for row, (trait, label, values, width) in enumerate((("colour", "Colour", titles, 11), ("tone", "Tone", self.dna_tones, 11),
                                                             ("shiny", "Shiny", (SHINY, PLAIN), 11)), 1):
            name = ttk.Label(frame, text=label, style="Strong.TLabel")
            name.grid(row=row, column=0, sticky="w", padx=(0, 10), pady=5)
            self.help_text_on(name, GENE_HELP[trait])
            for column, part in enumerate(("first", "second"), 1):
                cell = ttk.Frame(frame)
                cell.grid(row=row, column=column, sticky="w", padx=(0, 8))
                if trait == "colour":
                    self.dna_swatches[part] = ttk.Label(cell)
                    self.dna_swatches[part].pack(side="left", padx=(0, 4))
                box = ttk.Combobox(cell, textvariable=self.dna_vars[trait, part], values=values, state="readonly", width=width - (0 if trait == "colour" else -3))
                box.pack(side="left")
                self.help_text_on(box, GENE_HELP[trait])
                self.dna_widgets.append(box)
            shows = ttk.Frame(frame)
            shows.grid(row=row, column=3, sticky="w")
            self.dna_swatches[trait] = shows
        # One click for the usual wish.
        paint = ttk.Label(frame, text="Quick paint", style="Strong.TLabel")
        paint.grid(row=4, column=0, sticky="nw", pady=(12, 0), padx=(0, 10))
        self.help_text_on(paint, GENE_HELP["paint"])
        palette = ttk.Frame(frame)
        palette.grid(row=4, column=1, columnspan=3, sticky="w", pady=(10, 0))
        self.dna_palette = {}
        for index, (colour, title) in enumerate(self.dna_titles.items()):
            spot = ttk.Label(palette, image=self.theme.swatch(self.dna_paint[colour], size=26), cursor="hand2")
            spot.grid(row=index // 7, column=index % 7, padx=2, pady=2)
            spot.bind("<Button-1>", lambda _e, t=title: self.paint_dna(t))
            self.help_text_on(spot, title + "\n\n" + GENE_HELP["paint"])
            self.dna_palette[title] = spot
        self.dna_reset = ttk.Button(frame, text="Undo DNA edits", command=self.reset_dna)
        self.dna_reset.grid(row=5, column=1, columnspan=3, sticky="w", pady=(12, 0))

    def build_dna_ranks(self, section, data):
        body = section.body
        line = section.next_row()
        table = ttk.Frame(body)
        table.grid(row=line, column=0, columnspan=4, sticky="w")
        for column, text in enumerate(("Ability", "Allele 1", "Allele 2", "Born with", "Now")):
            ttk.Label(table, text=text, style="Soft.TLabel").grid(row=0, column=column, sticky="w", padx=(0, 14))
        self.dna_rank_boxes = {}
        for row, (name, gene) in enumerate(data["ranks"].items(), 1):
            title = ttk.Label(table, text=name)
            title.grid(row=row, column=0, sticky="w", padx=(0, 14), pady=3)
            self.help_text_on(title, name + "\n\n" + GENE_HELP["ranks"])
            for column, part in enumerate(("first", "second", "shown"), 1):
                variable = self.dna_vars[name, part]
                if name in HIDDEN and part != "shown":
                    box = ttk.Spinbox(table, textvariable=variable, from_=0, to=255, width=6)
                else:
                    box = ttk.Combobox(table, textvariable=variable, values=tuple(RANKS), state="readonly", width=4 if name not in HIDDEN else 6)
                box.grid(row=row, column=column, sticky="w", padx=(0, 14))
                self.help_text_on(box, name + "\n\n" + GENE_HELP["ranks"])
                self.dna_widgets.append(box)
                if part == "shown":
                    self.dna_rank_boxes[name] = box
            raised = data.get("raised") == name
            now = ttk.Label(table, text=rank_text(name, gene["now"]) + ("  ↑ first cocoon" if raised else ""), foreground=GREEN_DARK if raised else SOFT)
            now.grid(row=row, column=4, sticky="w")
        self.refresh_rank_choices()

    def build_dna_family(self, data):
        family = self.section("DNA", "Family")
        parents = data.get("parents") or []
        names = [f"{p['name']}" if p.get("here") else "a Pet that has left the garden" for p in parents]
        self.dna_family = tk.StringVar(value="Parents: " + (" and ".join(names) if names else "none known (an egg from the shop or the first egg)"))
        self.text_block(family, self.dna_family)
        partners = [(key, values.get("Name", key)) for key, values in self.roster.items() if key != self.selected and (self.dna_rows.get(key))]
        if not partners:
            return
        line = family.next_row()
        label = ttk.Label(family.body, text="Children with")
        label.grid(row=line, column=0, sticky="w", pady=(6, 0), padx=(0, 10))
        picker = ttk.Combobox(family.body, values=tuple(name for _key, name in partners), state="readonly", width=24)
        picker.grid(row=line, column=1, sticky="w", pady=(6, 0))
        self.help_text_on(label, GENE_HELP["partner"])
        self.help_text_on(picker, GENE_HELP["partner"])
        self.dna_odds = tk.StringVar()
        self.text_block(family, self.dna_odds)

        def show(_event=None):
            other = self.dna_rows.get(partners[max(0, picker.current())][0])
            self.dna_odds.set(self.describe_odds(data, other))
        picker.bind("<<ComboboxSelected>>", show)
        picker.current(0)
        show()

    def describe_odds(self, mine, other):
        odds = child_odds(mine, other, (self.dna_catalogue or {}).get("higherRankShare", .75))

        def line(counter, text):
            return " · ".join(f"{text(key)} {share:.0%}" for key, share in sorted(counter.items(), key=lambda p: (-p[1], str(p[0]))) if share > 0)
        lines = ["Colour: " + line(odds["colour"], self.dna_title), "Tone: " + line(odds["tone"], str), f"Shiny: {odds['shiny']:.0%}"]
        lines += [f"{name}: " + line(odds["ranks"][name], lambda v, n=name: rank_text(n, v)) for name in odds["ranks"] if name not in HIDDEN]
        return "\n".join(lines)

    # ---- editing ----
    def dna_changed(self, trait):
        """Keeps what shows possible for the two alleles, and the picture in step with both."""
        if getattr(self, "dna_loading", False) or not self.dna_vars:
            return
        self.dna_loading = True
        try:
            get = lambda t, p: self.dna_vars[t, p].get()
            possible = [self.dna_title(c) for c in colours_that_can_show(*(self.dna_ids.get(get("colour", p), NORMAL) for p in ("first", "second")))]
            if get("colour", "shown") not in possible:
                self.dna_vars["colour", "shown"].set(possible[0])
            tones = list(dict.fromkeys((get("tone", "first"), get("tone", "second"))))
            if get("tone", "shown") not in tones:
                self.dna_vars["tone", "shown"].set(tones[0])
            shiny = SHINY if SHINY in (get("shiny", "first"), get("shiny", "second")) else PLAIN
            if get("shiny", "shown") != shiny:
                self.dna_vars["shiny", "shown"].set(shiny)
            if trait in self.dna_snapshot["ranks"]:
                pair = (get(trait, "first"), get(trait, "second"))
                kept = pair == (self.dna_original[trait, "first"], self.dna_original[trait, "second"])
                if get(trait, "shown") not in pair and not (kept and get(trait, "shown") == self.dna_original[trait, "shown"]):
                    try:
                        self.dna_vars[trait, "shown"].set(max(pair, key=lambda v: rank_number(trait, v)))
                    except ValueError:
                        pass
        finally:
            self.dna_loading = False
        for part in ("first", "second"):
            self.dna_swatches[part].configure(image=self.theme.swatch(self.dna_paint[self.dna_ids.get(get("colour", part), NORMAL)]))
        self.offer("colour", possible)
        self.offer("tone", tones)
        self.offer("shiny", [shiny])
        self.refresh_rank_choices()
        self.show_dna_look()
        self.mark_changes()
        self.window.after_idle(self.dna_arrange)

    def offer(self, trait, choices):
        """What can show: a word, or two pills to choose from."""
        frame = self.dna_swatches[trait]
        if getattr(frame, "choices", None) == choices:
            return
        frame.choices = choices
        for child in frame.winfo_children():
            child.destroy()
        for choice in choices:
            if len(choices) == 1:
                ttk.Label(frame, text=choice).pack(side="left")
            else:
                pill = ttk.Radiobutton(frame, text=choice, value=choice, variable=self.dna_vars[trait, "shown"], style="Pill.Toolbutton")
                pill.pack(side="left", padx=1)
                self.help_text_on(pill, GENE_HELP[trait])

    def refresh_rank_choices(self):
        for name, box in getattr(self, "dna_rank_boxes", {}).items():
            if box.winfo_exists():
                pair = dict.fromkeys((self.dna_vars[name, "first"].get(), self.dna_vars[name, "second"].get()))
                box.configure(values=tuple(pair))

    def paint_dna(self, title):
        if self.pending is not None:
            return
        for part in ("first", "second"):
            self.dna_vars["colour", part].set(title)

    def reset_dna(self):
        self.dna_loading = True
        try:
            for key, value in self.dna_original.items():
                self.dna_vars[key].set(value)
        finally:
            self.dna_loading = False
        self.dna_changed(None)

    def dna_draft(self):
        return {key: variable.get() for key, variable in getattr(self, "dna_vars", {}).items() if variable.get() != self.dna_original[key]}

    def restore_dna_draft(self, draft):
        if not draft or not self.dna_vars:
            return
        self.dna_loading = True
        try:
            for key, value in draft.items():
                if key in self.dna_vars:
                    self.dna_vars[key].set(value)
        finally:
            self.dna_loading = False
        self.dna_changed(None)

    def dna_patch(self):
        """The "genome" section of a request: only traits that were changed, each one whole."""
        changed = {trait for trait, _part in self.dna_draft()}
        if not changed:
            return {}
        get = lambda t, p: self.dna_vars[t, p].get()
        parts = ("first", "second", "shown")
        patch = {}
        if "colour" in changed:
            patch["colour"] = {p: self.dna_ids[get("colour", p)] for p in parts}
        if "tone" in changed:
            patch["tone"] = {p: get("tone", p) for p in parts}
        if "shiny" in changed:
            patch["shiny"] = {p: get("shiny", p) == SHINY for p in parts}
        ranks = {name: {p: rank_number(name, get(name, p)) for p in parts} for name in self.dna_snapshot["ranks"] if name in changed}
        if ranks:
            patch["ranks"] = ranks
        return patch

    # ---- the look of what is set here ----
    def dna_look(self):
        get = lambda t: self.dna_vars[t, "shown"].get()
        return look_key(self.dna_ids.get(get("colour"), NORMAL), get("tone") == self.dna_tones[1], get("shiny") == SHINY,
                        self.look_stage.get(), self.look_type.get(), self.look_mood.get())

    def show_dna_look(self, tries=12):
        label = getattr(self, "dna_preview", None)
        if label is None or not label.winfo_exists() or not self.dna_vars:
            return
        grown = self.look_stage.get() in ("Adult", "Chaos")
        for pill in self.look_types:
            pill.configure(state="normal" if grown else "disabled")
        shown = [self.dna_vars[t, "shown"].get() for t in ("colour", "tone", "shiny")]
        self.dna_caption.set(" · ".join(shown[:2] + ([SHINY] if shown[2] == SHINY else [])))
        picture = self.look_image(self.dna_look())
        if picture is not None:
            label.configure(image=picture, text="", width=0)
            return
        label.configure(image="", width=36,
                        text="The game draws the picture…" if self.connection_state == "Connected" else "The picture comes from the running game.")
        self.ask_for_looks()
        if tries > 0 and self.connection_state == "Connected":
            if getattr(self, "look_timer", None):
                self.window.after_cancel(self.look_timer)
            self.look_timer = self.window.after(350, lambda: self.show_dna_look(tries - 1))
