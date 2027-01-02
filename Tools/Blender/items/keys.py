"""The keyboards' keys: where each stands and what it says (items_more.py builds the caps, items/prints.py draws the legends, items/looks.py lays them on)."""

U = 0.019                                                        # (items_more.py KEY_U, _keycap: a cap is 3.4 mm narrower than its place)
NUMBERS = [("~|`", 1), ("!|1", 1), ("@|2", 1), ("#|3", 1), ("$|4", 1), ("%|5", 1), ("^|6", 1), ("&|7", 1), ("*|8", 1), ("(|9", 1), (")|0", 1), ("_|-", 1), ("+|=", 1), ("←", 2)]
MAIN = {                                                         # row: its keys from the left, (what it says, how wide), None: a gap
    4: NUMBERS,
    3: [("Tab", 1.5), *[(x, 1) for x in "QWERTYUIOP"], ("{|[", 1), ("}|]", 1), ("||\\", 1.5)],
    2: [("Caps", 1.75), *[(x, 1) for x in "ASDFGHJKL"], (":|;", 1), ("\"|'", 1), ("Enter", 2.25)],
    1: [("Shift", 2.25), *[(x, 1) for x in "ZXCVBNM"], ("<|,", 1), (">|.", 1), ("?|/", 1), ("Shift", 2.75)],
    0: [("Ctrl", 1.25), ("❖", 1.25), ("Alt", 1.25), ("", 6.25), ("Alt", 1.25), ("Fn", 1.25), ("≡", 1.25), ("Ctrl", 1.25)],
}
F_ROW = [("Esc", 1), (None, 1), *[(f"F{k}", 1) for k in range(1, 5)], (None, 0.5), *[(f"F{k}", 1) for k in range(5, 9)], (None, 0.5), *[(f"F{k}", 1) for k in range(9, 13)]]
NAV = {5.3: [("PrtSc", 1), ("ScrLk", 1), ("Pause", 1)], 4: [("Ins", 1), ("Home", 1), ("PgUp", 1)], 3: [("Del", 1), ("End", 1), ("PgDn", 1)], 1: [(None, 1), ("↑", 1)],
       0: [("←", 1), ("↓", 1), ("→", 1)]}
PAD = {4: [("Num", 1), ("/", 1), ("*", 1), ("–", 1)], 3: [("7", 1), ("8", 1), ("9", 1)], 2: [("4", 1), ("5", 1), ("6", 1)], 1: [("1", 1), ("2", 1), ("3", 1)], 0: [("0", 2), (".", 1)],
       2.5: [(None, 3), ("+", 1)], 0.5: [(None, 3), ("Enter", 1)]}
KEYBOARDS = {                                                    # its width in keys, the space row's middle (m), blocks: (from which key, its rows); its legends' colour
    "keyboard": (23, -0.052, [(0, {5.3: F_ROW, **MAIN}), (15.5, NAV), (19.5, PAD)]),
    "gamekeyboard": (18.25, -0.0505, [(0, {5.3: F_ROW, **MAIN}), (15.25, NAV)]),
    "prokeyboard": (15, -0.0405, [(0, {**MAIN, 4: [("Esc", 1), *NUMBERS[1:]]})]),
}
ROWS = (-0.5, 5.8)                                               # the picture's foot and head, in rows
PX = 4400                                                        # pixels a metre


def board(name):
    """Where a keyboard's legends lie: the picture's middle (x, y) and its size, in the model's metres."""
    wide, y0, _ = KEYBOARDS[name]
    return (0.0, y0 + (ROWS[0] + ROWS[1]) / 2 * U), (wide * U, (ROWS[1] - ROWS[0]) * U)
