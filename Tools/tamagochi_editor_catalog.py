"""G.2B: the catalogue of every Tamagochi Editor field.

One row per parameter the game publishes (TamagochiEditorBridge: the writable primitive PetState fields,
the statistics, the player's Stars). The editor builds its tabs, controls, validation and the help
panel from this table; the G.2B report lists the same rows. Nothing here edits the game: every
change still goes through the one TamagochiEditorBridge request and its validation (PetState.Validate,
TamagochiStatistics.ValidateEditor). A parameter the game does not publish is never invented here.
"""

# Tab order of the editor (G.2B). "Experience" (learned preferences) and the read-only
# "Diagnostics" keep the existing working views.
TABS = ("General", "Stats", "Evolution", "Personality", "Experience", "Emotions", "Relationships",
        "Reproduction", "Lessons", "Health", "Toys", "Appearance", "DNA", "Diagnostics")

# Sections that exist in the design but have no game data yet: shown disabled, never editable.
NOT_IMPLEMENTED = {
    "Evolution": ("Natural conditions of the Chaos form",
                  "Not agreed yet, so the garden never starts a Chaos cocoon by itself. The button above and the checks can."),
    "Appearance": ("Appearance editing (shell colour, textures, accessories)",
                   "Not implemented yet: the shell colour is chosen when an egg is bought or inherited and is shown read-only."),
    "DNA": ("Genetics and pedigree",
            "Not implemented yet (planned G.10): inheritance of grades and personality exists, but no editable genes. "
            "Parents and children are shown read-only in Reproduction."),
    "Toys": ("Toy collection, favourite-toy history",
             "Not implemented yet: only the favourite toy and instrument below are stored."),
    "Relationships": ("Social traits (shy, bossy, friendly…)",
                      "Not implemented yet: social behaviour comes from the innate personality traits."),
}


def P(tab, section, kind, label, help, rng=None, choices=None, readonly=False, source="PetState",
      visual=False, actions="none", related=""):
    return dict(tab=tab, section=section, kind=kind, label=label, help=help, range=rng, choices=choices,
                readonly=readonly, source=source, visual=visual, actions=actions, related=related)


STAGES = ("Egg", "Child", "Adult", "Chaos")
SPECIALIZATIONS = ("Normal", "Swim", "Fly", "Run", "Power")
SKILLS = ("", "Swim", "Fly", "Run", "Power")
TOYS = ("", "Toy Car", "Rattle", "Beach Ball")
FRUITS = ("Blue Square Fruit", "Yellow Triangle Fruit", "Red Round Fruit", "Green Diamond Fruit")
INSTRUMENTS = ("Flute", "Electric Guitar", "Synthesizer", "Drums", "None")

PARAMETERS = {
    # ---- General ----
    "Name": P("General", "Identity", "text", "Name", "The Tamagochi's name (1–18 characters; blank becomes Mori).",
              rng=(1, 18), visual=True, related="Shown above the Tamagochi and in every list."),
    "Joy": P("General", "Wellbeing", "float", "Happiness (Joy)",
             "Happiness. Falls 0.018/s; care, play and favourite food raise it. Low Joy makes the Tamagochi sad (face, emotion orb).",
             rng=(0, 100), visual=True, actions="Mood and expression change at once; the running action continues.",
             related="Joy is long-term happiness; Fun is short-term boredom (Emotions)."),
    "AgeSeconds": P("General", "Life cycle", "float", "Age (active seconds)",
                    "Total active life time. Age in years = AgeSeconds / 11 520 (192 minutes per Tamagochi year).", rng=(0, 10_000_000),
                    related="Age only counts; stage changes come from EggSeconds, CocoonSeconds and evolution times."),
    "IsEgg": P("General", "Life cycle", "bool", "Is an egg",
               "True while the Tamagochi has not hatched. Only a seed-form Tamagochi can be an egg.", visual=True,
               actions="Turning it on ends every action (an egg cannot act).", related="Egg and cocoon are exclusive."),
    "EggSeconds": P("General", "Life cycle", "float", "Egg time left (s)", "Seconds until hatching (egg only).", rng=(0, 100_000)),
    "CocoonSeconds": P("General", "Life cycle", "float", "Cocoon time left (s)",
                       "Seconds left in the evolution cocoon; > 0 means a child is in its cocoon. A grown Pet's cocoon is started by the Chaos button in Evolution.", rng=(0, 100_000), visual=True,
                       actions="A cocoon ends every action and courtship."),
    "BestScore": P("General", "Records", "int", "Best mini-game score", "Best result of the garden mini-game (0–8).", rng=(0, 8)),

    # ---- Stats (abilities outside the statistics grid) ----
    "Agility": P("Stats", "Other abilities", "int", "Agility", "Legacy agility value used by older movement checks.",
                 rng=(0, 100_000), related="Not one of the seven statistics; has no grade or level."),
    "Initiative": P("Stats", "Other abilities", "int", "Initiative (thinking speed)",
                    "Shortens the thought before an action (0–990: up to −0.9 s).", rng=(0, 990),
                    related="Initiative changes thinking time, not action choice."),

    # ---- Evolution ----
    "Stage": P("Evolution", "Form and evolution", "choice", "Stage of development",
               "Egg, Child, Adult or the rare Chaos form. A change here skips the cocoon and starts the timers of the new stage "
               "from the beginning. A child moved to Adult gets the specialization of its dominant ability.",
               choices=STAGES, visual=True, actions="The model is rebuilt; an egg cannot act.",
               related="Moving back to Child or Egg clears the specialization: the next cocoon decides it again."),
    "Specialization": P("Evolution", "Form and evolution", "choice", "Specialization",
                        "What a grown Pet became in its first cocoon: Normal, Swim, Fly, Run or Power. In the game it never changes "
                        "again, whatever is trained later, and the Chaos form keeps it. An egg or a child has none yet.",
                        choices=SPECIALIZATIONS, visual=True, actions="The model is rebuilt; a running action continues.",
                        related="Independent of the abilities in Stats: training does not change it and it does not change them."),
    "AlignmentValue": P("Evolution", "Form and evolution", "float", "Alignment (−100 Dark … 100 Light)",
                        "Grows with the player's care (petting, food from the hand, animals, the doctor) and falls when the Pet is "
                        "thrown, disturbed or refused. From 30 on it is Light, from −30 down Dark, Neutral between them. The heroes "
                        "themselves are neutral: holding a Pet changes nothing.", rng=(-100, 100),
                        related="Grown Pets change at half the pace of children; the Chaos form keeps its Alignment."),
    "Form": P("Evolution", "Form and evolution", "text", "Body name (old field)",
              "Made of the stage and the specialization: seed = child, bloom = Normal, tide = Swim, comet = Fly, swift = Run, "
              "stone = Power. Kept for older saves.", readonly=True, visual=True, source="Stage and Specialization (adapter)"),
    "RecentAnimalSkill": P("Evolution", "Form and evolution", "choice", "Recent animal skill",
                           "The last animal skill learned. It no longer decides the evolution: the whole practice of the child does.", choices=SKILLS),
    "ChildSeconds": P("Evolution", "Evolution timers", "float", "Child time (s)", "Seconds lived as a child.", rng=(0, 10_000_000)),
    "AdultSeconds": P("Evolution", "Evolution timers", "float", "Adult time (s)",
                      "Seconds lived as an adult; drives the second evolution.", rng=(0, 10_000_000)),
    "EvolutionFoodSeconds": P("Evolution", "Evolution timers", "float", "Evolution food time (s)",
                              "Accumulated time of evolution food effects.", rng=(0, 10_000_000)),

    # ---- Personality: individual preferences and legacy adapters ----
    "FavoriteFruit": P("Personality", "Individual preferences", "choice", "Favourite fruit",
                       "The fruit this Tamagochi loves (gift bonus, longer approach).", choices=FRUITS,
                       related="Fixed favourite; learned fruit preferences are in Experience."),
    "Sociability": P("Personality", "Individual values", "int", "Sociability", "Social drive 0–100 (legacy, still read).", rng=(0, 100)),
    "ActivityPreference": P("Personality", "Individual values", "int", "Activity preference", "Preferred activity level 1–5.", rng=(1, 5)),
    "Manners": P("Personality", "Individual values", "int", "Manners", "0–100 (legacy value).", rng=(0, 100)),
    "Aggressiveness": P("Personality", "Individual values", "int", "Aggressiveness", "−100…100 (legacy value).", rng=(-100, 100)),
    "Clumsy": P("Personality", "Individual values", "bool", "Clumsy", "Stumbles more often."),
    "Dexterous": P("Personality", "Individual values", "bool", "Dexterous", "Handles items well."),
    "Curiosity": P("Personality", "Legacy adapters", "int", "Curiosity", "Read-only adapter of the Curious trait.", readonly=True,
                   source="Personality (adapter)", related="Edit the Curious trait in Innate traits."),
    "Kindness": P("Personality", "Legacy adapters", "int", "Kindness", "Read-only adapter of the personality traits.", readonly=True,
                  source="Personality (adapter)"),
    "Glutton": P("Personality", "Legacy adapters", "bool", "Glutton", "Read-only adapter of the personality traits.", readonly=True,
                 source="Personality (adapter)"),
    "Crybaby": P("Personality", "Legacy adapters", "bool", "Crybaby", "Read-only adapter of the personality traits.", readonly=True,
                 source="Personality (adapter)"),

    # ---- Emotions and needs ----
    "Fullness": P("Emotions", "Needs", "float", "Fullness (hunger)", "100 = full. Falls 0.035/s; eating raises it. Below ~45 the Tamagochi looks for food.",
                  rng=(0, 100), actions="The next choice uses the new value; a running meal continues.",
                  related="Fullness is hunger; Energy is fatigue."),
    "Energy": P("Emotions", "Needs", "float", "Energy (fatigue)", "100 = rested. Falls while awake, +5/s asleep. Low Energy leads to sleep.",
                rng=(0, 100), actions="Low values make the next choice a rest.", related="Energy is fatigue; Fun is boredom."),
    "Fun": P("Emotions", "Needs", "float", "Fun", "Falls 0.07/s awake; play raises it. Low Fun makes toys attractive.", rng=(0, 100),
             related="Fun is short-term; Joy is long-term happiness."),
    "SocialNeed": P("Emotions", "Needs", "float", "Social need", "0 = satisfied, 100 = lonely. Drives social activities.", rng=(0, 100)),

    # ---- Relationships with the player ----
    "Bond": P("Relationships", "With the player", "int", "Bond", "Attachment to the player; care and gifts raise it, upsets lower it.", rng=(0, 100_000),
              related="Bond is with the player; Tamagochi-to-Tamagochi affinity is edited below."),
    "Care": P("Relationships", "With the player", "int", "Care received", "Accumulated care points from the player.", rng=(0, 100_000)),

    # ---- Reproduction (G.2A) ----
    "CourtshipReadiness": P("Reproduction", "Courtship readiness", "float", "Courtship readiness",
                            "One scale 0–100. Accumulates +1/72 per s; at 100 the free Tamagochi sits among flowers. From then on it "
                            "decays to 0 over 300 s of game time (also held or elsewhere). An egg spends it.",
                            rng=(0, 100), visual=True,
                            actions="Setting 100 lets a free Tamagochi bloom; setting 0 ends a bloom (flowers removed, the Tamagochi stands up).",
                            related="Readiness is the only scale: there is no second timer."),
    "CourtshipBlooming": P("Reproduction", "Courtship readiness", "bool", "Blooming (flowers appeared)",
                           "Owned by the courtship executor: true from the flowers until the readiness is spent.", readonly=True,
                           source="GardenCourtship / TamagochiPhysiology"),
    "BloomRemaining": P("Reproduction", "Courtship readiness", "float", "Legacy bloom timer",
                        "Old save field, migrated into the readiness on load; always 0 now.", readonly=True, source="Legacy save"),

    # ---- Toys ----
    "FavoriteToy": P("Toys", "Favourites", "choice", "Favourite toy", "The toy this Tamagochi prefers (blank = none).", choices=TOYS),
    "FavoriteInstrument": P("Toys", "Favourites", "choice", "Favourite instrument", "Preferred instrument for music.", choices=INSTRUMENTS),
    "LikesToyCars": P("Toys", "Favourites", "bool", "Likes toy cars", "Whether the toy car is attractive at all."),
    "BagFruit": P("Toys", "Player bag (stored on Mori)", "int", "Fruit in the bag", "Ordinary fruit in the player's bag (0–12).", rng=(0, 12)),
    "BagHeartFruit": P("Toys", "Player bag (stored on Mori)", "int", "Heart fruit in the bag",
                       "Heart fruit in the player's bag (0–12). Eating one sets readiness to 100.", rng=(0, 12)),

    # ---- Diagnostics (read-only runtime values) ----
    "GardenSleepAvailability": P("Diagnostics", "Runtime values", "text", "Garden sleep availability",
                                 "Last probe of a free sleeping place (runtime, not saved).", readonly=True, source="TamagochiRest executor"),
    "SocialDuplicates": P("Diagnostics", "Runtime values", "int", "Social duplicate refusals",
                          "Count of refused duplicate social credits (runtime).", readonly=True, source="TamagochiSocial"),
}

STATISTICS = ("Swim", "Fly", "Run", "Power", "Stamina", "Intelligence", "Luck")
HIDDEN_STATS = ("Luck", "Intelligence")
STAT_FIELDS = {
    "Grade": "Grade E–S (hidden stats 0–255): growth per level. Does not set strength directly.",
    "Level": "Level 0–99: how many times the stat levelled up.",
    "Points": "Points: the actual ability value (strength). Visible stats 0–3266, hidden 0–4000.",
    "Progress": "Progress 0–99 toward the next level.",
}
STAT_HELP = ("Points are the ability itself. Level counts level-ups; Grade sets how many points a level adds; "
             "Progress is the way to the next level. The four never stand in for each other.")

LESSONS_HELP = ("Lessons are learned at the Tamagochi Academy (Garden Plaza). Implemented skills can be set here "
                "(0 = not learned … max level); the game validates every level. Planned lessons are shown read-only. "
                "The pupil's current lesson, progress and time left belong to the academy and are read-only: "
                "a level set here is never added to again when a lesson finishes. Singing (0-5): each finished singing "
                "lesson adds one level; the next performance uses the level set here, and 0 stops a song in progress. "
                "Drawing (0-5): each finished drawing lesson adds one level; the level decides how well the Tamagochi draws "
                "(1 scribbles … 5 little scenes). A new level is used only for future drawings: kept drawings never "
                "change, and 0 stops a drawing in progress (it is not kept). Kept drawings can be viewed, not edited. "
                "Dancing (0-5): each finished dancing lesson adds one level; the level decides how long, how steady and "
                "how rich the dances are (1 shy swaying … 5 a little performance). The next dance uses the level set "
                "here, and 0 stops a dance in progress.")

HEALTH_HELP = ("Illness is one shared record per Tamagochi (G.3B): at most one illness at a time, which ends by itself "
               "after its duration or at once when the doctor at the Tamagochi Academy treats it. It never changes needs, "
               "abilities or the life span. Here you can give an illness, make the Tamagochi healthy or change the illness's "
               "total duration; the game validates every change and applies it only after you confirm.")

PLAYER_HELP = ("Stars belong to the player, not to a Tamagochi: one balance for the whole profile, edited only by the "
               "Set Stars button (0–999 999 999).")


def describe(name, row=None):
    """Help text of one field for the right panel."""
    row = row or PARAMETERS.get(name)
    if row is None:
        return f"{name}\n\nPublished by the game; no description yet. Edited as typed by the game."
    lines = [row["label"], "", row["help"], ""]
    if row["range"] is not None and row["kind"] != "text":
        lines.append(f"Range: {row['range'][0]} – {row['range'][1]}")
    elif row["kind"] == "text" and row["range"]:
        lines.append(f"Length: {row['range'][0]} – {row['range'][1]} characters")
    if row["choices"]:
        lines.append("Values: " + ", ".join(c or "(none)" for c in row["choices"]))
    lines.append("Editable: " + ("no (read-only)" if row["readonly"] else "yes, sent on Apply changes"))
    lines.append("Source: " + row["source"])
    lines.append("Model refresh: " + ("yes" if row["visual"] else "no"))
    lines.append("Effect on current action: " + row["actions"])
    if row["related"]:
        lines += ["", row["related"]]
    return "\n".join(lines)


def inventory():
    """Rows of the parameter inventory (G.2B report)."""
    rows = []
    for name, row in PARAMETERS.items():
        rng = "—" if row["range"] is None else f"{row['range'][0]}…{row['range'][1]}"
        if row["choices"]:
            rng = " / ".join(c or "∅" for c in row["choices"])
        rows.append((row["tab"], name, row["kind"], rng, "read-only" if row["readonly"] else "editable",
                     row["source"], "yes" if row["visual"] else "no", row["actions"]))
    for stat in STATISTICS:
        hidden = stat in HIDDEN_STATS
        rows.append(("Stats", f"{stat}.Grade/Level/Points/Progress", "int",
                     f"Grade {'0…255' if hidden else 'E…S'}, Level 0…99, Points 0…{4000 if hidden else 3266}, Progress 0…99",
                     "editable", "PetState.Statistics (TamagochiStatistics.ValidateEditor)", "no", "next ability check"))
    rows.append(("Player", "Stars", "int", "0…999999999", "editable (Set Stars)", "PetState.Stars (player request)", "no", "none"))
    return rows
