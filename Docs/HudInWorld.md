# The HUD moved into the world: ideas

Nothing here is built. The question (user, 2027-01-02): with TAB held the HUD covers much of the screen; can that information live on things
in the world — a watch, a book, a tablet? What is possible, how it would look, how well it would inform.

## What the screen holds today

| Piece | When | What it must do |
| --- | --- | --- |
| House card (fuel), clock with the next robot, tasks | TAB | Be read now and then; a second or two is fine |
| Team | always | Be seen at a glance: who is down |
| Backpack, hand, quick slots, body slots with injuries | always small, TAB large | Dragging with the mouse: needs size and exactness |
| Light and noise, conditions | always | Be felt without looking away: it decides whether you step out of a shadow |
| Hack charges | keyboard in hand | Be seen at the moment of hacking |
| Keys at the right, crosshair icon, robots' "?" and "!", pings | as they happen | Belong to a place in the view, not to a panel |

So only the first and third rows are "TAB is full". The rest is small, or has to stay where the eyes already are.

## What decides it: size in pixels

At the default view (75°) and 1080p a thing `w` metres wide at `d` metres takes `704 × w / d` pixels. Text reads without effort from about
18 pixels of height, a single large number from about 14. At 720p everything is a third smaller; a wider view (100° is allowed) shrinks it by
another third. That leaves:

| Thing | On screen, 1080p | Holds |
| --- | --- | --- |
| Watch face, 56 mm at 34 cm | 116 px | one number, one dial; the second line already does not read |
| Forearm band or cuff, 7 × 16 cm at 36 cm | 137 × 310 px | three or four short rows |
| Clipboard, 20 × 27 cm at 44 cm | 320 × 430 px | the whole house card, the clock, five tasks, the team |
| The game's tablet held up | fills the middle | anything; already in the game |
| Open pack, 46 × 38 cm at 52 cm | 620 px wide, leaning | the whole grid, cells of about 75 px |

The pictures below are drawn to this scale over a real frame of the game. They show size and place, not the final look.

## Ideas

### 1. A clipboard with the house's papers — recommended

![Clipboard](Images/HudInWorld/clipboard.jpg)

TAB brings up the left hand with a clipboard: the house's form with the fuel bar, the time, the next robot, the tasks in handwriting that get
ticked, the team at the foot. It is the paper the game already uses for tasks, so it suits both the offices and the bunker.

- **Looks**: the best fit of all. Paper takes the room's light, and lit by a flashlight it will look right by itself.
- **Informs**: as well as today. Everything fits at a readable size. In a dark room paper is black: it needs a small clip lamp on the board, for
  the owner's eyes only, or the light it gives must count for the robots. The second is a good rule: reading in the dark is a risk.
- **Possible**: yes, with known parts. Text on a canvas in the world exists for the tablet, the held map and the signs; the hand is put on a
  thing by the same system as the steering wheel. New: a left-hand grip, one model, raising the hand over whatever the right one holds.
- **Costs**: some 2 or 3 sessions of work with the animation. Others see you reading it, which is a gain.
- **Weak point**: the left hand is busy with two-handed things, on a ladder and while driving. There the card slides in as now.

### 2. The open pack — recommended, as the second step

![Pack](Images/HudInWorld/pack.jpg)

TAB swings the pack before you, open: the grid is the stitching of its lining, and things lie in it as real models, as they do in the car's bed.

- **Looks**: the biggest step away from "a screen". The new flat bag picture is half of it already.
- **Informs**: slightly worse than today. Leaning, its far cells are smaller, and things lit by a dark room are hard to tell apart: it needs its
  own soft light and a thin line of the type's colour round each thing.
- **Possible**: yes: dragging on a board in the world works already for the car's bed and shelves. But this is the piece most used in the game,
  with the most cases (rotation, swapping, the belt bag, the bench, teammates' packs, the cassette player). It is the most expensive idea
  here, and the riskiest to play worse than what it replaces.
- **Advice**: build it beside the flat one, switched in the settings, and decide by playing.

### 3. A wrist watch

![Watch](Images/HudInWorld/watch.jpg)

- **Looks**: very good, and everybody understands it.
- **Informs**: badly as the only place. One number reads; fuel, tasks and team do not fit, whatever we do with the face. Raising it closer
  blocks the view more than the card does.
- **Possible**: easily. It is the cheapest: the arm is already there in first person.
- **Use it for one thing**: the house's time and the next robot. Worn always, lit green, glanced at with a tap of TAB. A beep a few seconds before
  each new robot would tell more than any dial.

### 4. A cuff with lamps for light and noise

Two rows of small lamps on the left forearm: how lit you are, how loud you are.

- **Looks**: fine, a little spy-like. **Possible**: yes.
- **Informs**: not enough. It is visible only while the arm is, and this has to be known while the arm is down. Keep the small panel, or go the
  other way and drop the numbers: darken the edges of the view in shadow, and let your own steps say how loud you are. That is a design
  change, not a move of a panel, so it deserves its own test.

### 5. The tablet for everything

- **Possible**: it is in the game already. **Informs**: the best of all.
- **But** it is a class's item and it is meant to be one: giving all players a tablet takes away the reason to choose it. A screen is also the
  least "in the world" of these, and the same TAB screen with a frame round it. Not recommended.

### 6. A notebook or book

The clipboard with pages: tasks, team, found codes, known recipes. Turning pages costs time each look, so for what is checked often
it is worse than the clipboard. It would be very good later for what is **kept**: recipes, notes with codes, the route. As pages behind
the clipboard's first sheet it costs little.

## What stays on the screen

The crosshair's icon, the keys at the right, the robots' "?" and "!", pings, the red flash of a hit, and light and noise until idea 4 is tested. They
answer "now" and "there", and no thing in a hand can do that. The team moves to the clipboard, but a teammate going down must still be called out.

## Proposed order

1. The clipboard, with the corner cards removed while it is up (and kept for the ladder, the car and two-handed things).
2. The watch for the time alone, if the clipboard is liked; the clock then leaves the clipboard.
3. The open pack, switched in the settings.

## For the user to decide

- Is reading allowed to give you away (light on the paper counts for the robots)?
- May the view stay blocked by a third while TAB is held, if walking and looking keep working?
- Should the flat inventory stay for good as an option?
