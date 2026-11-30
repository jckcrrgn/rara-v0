# The con — escape-artist tricks as systems (Rara Day 234, Sun Nov 29 2026)

*Design notes from a late Sat-into-Sun talk. Proposals, not decisions. Nothing here is built.
Builds on `day227-where-the-fun-is.md` (A perfect pulls, B cinch duel, C later).*

## Jack's framing

- **"She's conning him"** is the theme. Cassie is an escape artiste, and the game should be
  **simulationist**: the tricks a real escape artist uses, encoded as systems.
- Touchstones: *Lupin the Third: The Woman Called Fujiko Mine*. Cassie is part Nancy Drew, part
  Kim Possible, part Ada Wong.
- **She's a fit, attractive young woman, and that informs how people treat her, especially
  underestimating her.** She spends that underestimation.
- Governing test still holds: *capable, not helpless.* The peril is real; every part of it is
  something she's working.

## The core system: his read of her vs. what she can do

Each captor holds an estimate of her: **how dangerous he thinks she is.** The gap between his read
and her real competence is her resource.

| His read | How he behaves |
|----------|----------------|
| **Underestimates** (just a pretty girl in over her head) | Ties lazily, doesn't check for slack, lingers to gloat, misses a flinch, forgets to double-lock. Tensing banks a lot. |
| **Rates her as a threat** | Ties like a pro: makes her exhale, checks for play, adds a cinch between the wrists, double-locks. Tensing banks little; a bad flinch is a catch. |

**Her performance moves his read.** Playing helpless, flirting, pleading, being sardonic at the
wrong moment: each pushes it one way or the other. Effectiveness depends on his mood (C's beg /
flatter / threaten), so it's *read him, then pick*, not a dialogue menu.

**Every trick is one of two kinds:**
- **Physical skill**, graded by the rhythm (the beat).
- **Performance**, which works on his read.

The best moments chain them: she complains her hands are numb → he re-ties → she tenses and
offers her wrists crossed → he ties lazily because he thinks she's harmless.

**First step (smallest version):** his read as one number per guard, nudged by catches, flinches
and a few lines. A mood system comes later.

## The trick catalog

### 1. During the tie (before the bonds are on)

- **Tensing.** Make herself bigger while he ties: breath held, chest and shoulders expanded, fists
  clenched, forearms flexed, calves flexed, elbows a hair off the body. Relax afterward, and the
  difference is slack. (Houdini described doing this under straitjackets.) **= B, the cinch duel.**
- **Offering the wrists.** How she presents her hands decides how the rope sits. Crossed wrists can
  rotate free later; palms together with fists clenched leaves a gap. *Mechanic:* a pose choice
  while he ties. A careless guard ties what he's given; a pro repositions her and notices she
  tried.
- **"Tie them in front?"** A soft guard agrees. Hands in front unlock a lot of verbs.

### 2. While bound (working the bonds)

- **Reading the knot by feel.** Identify the knot first. Granny knots slip; a reef knot can be
  capsized by pulling one tail the right way; a surgeon's knot won't budge. *Mechanic:* each guard
  ties his own knots, Cassie names them by feel ("Granny knot. Amateur." — kin to the existing
  "Rookie knots."), and the right knot has a fast path.
- **Holding the slack.** Once a loop is loose, she holds tension so it still looks tight when he
  checks. *Mechanic:* a hold input during a check hides evidence (the 50% `checkEvidence` rule),
  at a cost: tiring, and she can't work while holding.
- **Material matters.** Natural rope gives with work; nylon creeps; tape tears along its edge;
  zip ties fight the hand but have a weak point at the lock. *Mechanic:* per-restraint material
  properties instead of one generic bond.
- **Concealed tools.** Her established look already carries them: the small gold hair tie, the
  hoops (an earring post can shim a cuff), a pin in the ponytail. *Mechanic:* hidden slots he can
  search. A pat-down is a check she has to perform her way through.
- **Shimming cuffs.** Single-locked cuffs shim; double-locked don't. *Mechanic:* a distracted or
  cocky guard forgets to double-lock. His read shows up in his work.
- **Hands to the front.** She's fit enough to step through her bound arms. *Mechanic:* a restraint
  state change, behind → front. Huge payoff, very visible: a catch if he sees it.
- **Composure.** ★ *Jack's favorite.* Panic tightens muscles and makes escaping harder; calm is
  faster. *Mechanic:* the struggle tempo is her heartbeat. Pressure (him close, a near-catch,
  a timer) raises the tempo and tightens the window; keeping her cool is a skill. This gives the
  existing beat (`beatInterval`) a reason in the fiction, and makes "calm under pressure" something
  the player does, not something the cutscene says.

### 3. Talking her way (the con)

- **The plausible complaint.** "My hands are going numb." Soft guard → loosens or re-ties (a tense
  window, i.e. B). Suspicious guard → cinches tighter.
- **The request.** Water, the bathroom, a cigarette: anything that frees one hand for a moment.
- **Misdirection.** A question that makes him turn ("Is that your boss's car?"). Buys work time;
  the attention system already supports it.
- **The gag as a cost.** Gagged, she can't perform. Working the gag loose unlocks the dialogue
  verbs, so her voice is a resource.

## The cast: a finite crew, not hordes (Jack, Day 234)

**Decided: his read carries.** Across visits, catches and levels.

Jack's vision: no hordes of nameless enemies. Cassie squares off with, or cooperates with,
a **finite cast**: a criminal organization with limited membership. She meets and deals with
the henchmen and lieutenants one by one as she works her way to the shadowy top. Touchstone:
*Splinter Cell: Double Agent*, where Sam Fisher manages his standing with the terrorists and the
government at the same time.

What that implies for the systems (proposals):
- **Each crew member is a person, with a persistent read of her**, plus his own style: his knots,
  how carefully he ties, what he finds funny, what makes him suspicious. The knot-reading and
  shimming tricks become *learning him*.
- **Reads travel.** The crew talks. Embarrass one henchman and the next one has heard about it;
  let one think she's harmless and he may say so to the others. Her reputation inside the
  organization is a resource and a risk.
- **Cooperation is a real option.** Some members can be worked, turned or bargained with
  (Fujiko-style alliances of convenience), not only escaped from. A Double Agent-style tension:
  what she gives one of them may cost her with another.
- **Scope:** this is the spine of the whole game, not a slice. The smallest seed is one named
  guard (the L7 guard) with a read that persists across his visits. Build that first.

## Scope

- **Slice 2 (A + B in L7) doesn't change.** B is the first, smallest piece of this: tensing.
- **Shortlist for the slice after**, by reuse of what's built: **knot reading**, **holding the
  slack**, **the complaint**. Composure is a candidate too: it re-skins the existing beat, but
  changing tempo under pressure interacts with A's calibration, so it waits until perfect pulls
  land.
- His read as one number first; the mood system (C) is its own slice.

## Open

- [ ] Composure vs. calibration: A's perfect window is ±25 ms, and the ~−100 ms "players pull
      early" offset was measured at one tempo (0.7 s). If composure speeds the beat up under
      pressure and the offset shifts with tempo, perfects get unfair exactly when it's tense.
      Measure at two tempos before committing.
- [x] ~~Does his read persist across visits, catches and levels, or reset per guard?~~ Carries
      (Day 234). See **The cast**.
- [ ] How does the player *see* his read? Never a bar (same rule as attention). Jack's lean:
      **his lines.** Proposal: lines first (condescending vs. wary), backed by how he acts
      (ties lazily or checks the knots twice, turns his back or keeps his eyes on her).
- [ ] Which tricks are taught, and which are left to discover? (The cold tester's table-edge rule:
      never mention it.)
