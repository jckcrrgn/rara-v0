# Rara v0 — Game Design Document

> **Scope note (Rara Day 122).** This document governs *design* — verbs, levels,
> restraints, mutters, architecture. It does **not** govern schedule, platform, or
> release scope; `game-dev-plan.md` supersedes it on all three. Where this document
> still says "60 days", "itch.io", or "v0 ships in 9 weeks", read `game-dev-plan.md`
> instead. Cassie's model, proportions, and wardrobe are governed by
> `cassie-modeling-brief.md`, which is the source of truth for every number.

## One-Line Pitch
A low-poly noir escape game where a captured detective uses Struggle, Move, Pick Up, and Kick to break free from a series of restraint scenarios — grounded rooms, escalating stakes.

## Core Info
| | |
|---|---|
| **Engine** | Unity (latest LTS, URP) |
| **Platform** | PC (itch.io release) |
| **Perspective** | Third-person, fixed or semi-fixed camera per room |
| **Art Style** | Low-poly 3D, cel-shaded with bold outlines; noir lighting — hard directional light, crushed shadows, cool/warm color split |
| **Tone** | Dry humor, noir-to-thriller escalation |
| **Target Playtime** | 30–60 minutes *(v0 figure; 12 levels is not a 30-minute game)* |
| **Dev Timeline** | ~~60 days at 1 hr/day~~ → see `game-dev-plan.md` |
| **Target Release** | itch page (donations) live since Sep 19 2026. Free demo live on itch since **Sat Nov 21 2026**. Patreon opens with the slice 2 build, **Sat Jan 30 2027** (Day 235). See `game-dev-plan.md` |

---

## Concept

You're a detective. You got too close. Now you wake up restrained in a room — tied to a chair, cuffed to a pipe, duct-taped on the floor. Each level is a new room, a new predicament, a new escape.

The game starts grounded and noir. By the end, you're defusing a bomb in the villain's study, still bound, the stakes finally external. The detective's dry commentary holds it all together — they're annoyed at first, then nervous, then completely out of their depth but still cracking jokes.

---

## Core Mechanics

### The Four Verbs
Every puzzle is solved using four actions in creative combinations. Each verb has a **strength axis** — a property that modulates its effectiveness based on what the player has access to:

| Verb | Strength axis | Source |
|------|---------------|--------|
| **Struggle** | Tool held | Pickupable items (BoxCutter, Nails…) and environmental tools. ~~Barehanded Struggle produces no progress in v0.~~ Barehand progresses since Day 201; tools are multipliers. |
| **Move** | Movement mode | Restraint type (chair=hop, floor=inch/roll, hanging=swing) |
| **Pick Up** | Reach / range | Restraint type (hands-front=in front of you, hands-behind=behind you, future variants) |
| **Kick** | Leg state | Restraint type (free=full force, floor-bound=reduced, hogtied=disabled) |

This is a deliberate design pattern: **restraints modulate verbs**. New restraint types are interesting because each one changes how the four verbs behave. No new verbs needed for new puzzle situations — just new restraint configurations.

> **Superseded for bound play (Rara Day 201–202).** Barehand Struggle progresses, so Pick
> Up no longer gates escape. Tools multiply (blade ×2.5, point ×1.6, key ×4); only bonds
> with `barehandGain` 0 (cuffs) still need one. The paragraph below and the Pick Up
> bullets are the v0 legacy path (no `BondStruggle` on the player), kept as a record.

**Verb roles in the puzzle loop:** Pick Up is the *gating* verb — the player must acquire a tool before bonds can be broken. Struggle is the *closing* verb — once a tool is held, Struggle applies it. Move connects the two by getting the detective to where the tool is. Kick is a separate solve path used when no tool exists in scene (L4) or when something needs to be struck (Act 2+ Kickables).

#### Struggle — Strain against your restraints

> **Superseded for bound play (Rara Day 201).** Barehand Struggle now makes progress;
> tools and keys are multipliers, and some bonds still need one. The rhythm Struggle
> and the listening captor are written up in **Loop-Refine Pillars**, below. The
> v0 bullets are kept as a record.

- **Tool-gated:** Bare-handed Struggle produces no bond progress. The detective is bound by professionals — rope, zip ties, cuffs — not neighborhood kids. Effort SFX and animation still play (same "you tried" pattern as L4 prone-kick suppression), but bonds don't loosen without a tool.
- Once a tool is held, Struggle applies it. Effectiveness scales with tool sharpness/force (nail = slow, scissors = fast).
- Can knock over nearby objects.
- Makes noise (which can be good or bad in stealth segments).
- Effectiveness modified by restraint type (e.g., floor-bound uses whole body, slight bonus).
- *(v1 question: a fleshed-out Struggle verb — feeling for "sweet spots" with dual thumbsticks, rubbing across both — could re-justify universal barehand struggle as a meaningful verb in its own right. See "Future Ideas.")*

#### Move — Scoot, hop, roll, or drag yourself while bound
- Movement mode is restricted by how you're restrained (chair = hop/scoot, floor = inch *or* roll, hanging = swing)
- Some restraints offer multiple movement modes with different tradeoffs. Floor restraint: **inch** (tap W) is forward, slow, quiet, precise; **roll** (Shift+A or Shift+D) is lateral-only, fast, noisy, needs open space. Player chooses based on the situation.
- Positioning matters — you need to be near things to interact with them, and for some verbs (Kick) you need to be *oriented* correctly, not just close
- Moving into objects can knock them over or push them
- Movement noise is a stealth lever in Act 2+: rolling alerts guards, inching doesn't.

#### Pick Up — Grab an object within reach
- **The gating verb.** Without a tool in hand, Struggle does nothing. Pick Up is the action that unlocks bond-breaking.
- Hands tied in front: limited grab range in front of you
- Hands tied behind: grab things behind you (post-v0 mechanical variant)
- Objects modify Struggle effectiveness (sharp edge speeds up bond-breaking) or serve as puzzle elements
- Core loop: Move to find tools → Pick Up → Struggle with tool to escape

#### Kick — Strike outward with the legs
- Force scales with leg state. Free legs deliver full force. Floor-bound legs deliver reduced force (~half) — kicking is still possible but takes more reps. Hogtied legs deliver none — the verb is suppressed.
- Used against **Kickables**: doors that burst open, shelves that topple to drop a tool, guards that go down (finale).
- **Posture-gated** in some scenarios (e.g. L4 the van door). When the detective is prone, kicks don't land effectively — the legs can't deliver force face-down. Flipping to supine unlocks kick effectiveness. Out-of-posture kicks land as a "thud" — diegetic feedback that nothing happened.
- **Position-gating** (must be near AND oriented toward a target) is reserved for Act 2+ Kickables where appropriate.
- Kicking anything that isn't a Kickable just thuds. The detective can kick the wall of a van out of frustration. It does nothing useful. It feels right.

### Feign (State, not a Verb)

> **Updated Rara Day 202 (VS_Demo).** Hidden hands *are* feign (`IsFeigning`), toggled by
> Hide (LB / G). Feign no longer locks struggling. Untie, pick-up with free hands and the
> strike bring the hands out. The bullets below are the v0 design, kept as a record.

The detective can voluntarily re-enter a "looks bound" state after freeing themselves. This is not a fifth verb — it's a *state* the player toggles, modifying how the existing verbs behave.

- **Toggle**: F (or context prompt when a guard is approaching). Note: F is also Kick when not feigning. Context-sensitive — feign is only available post-escape, kick is the verb otherwise.
- **In Feign state**: Move is disabled (you're holding still). Struggle and Pick Up are disabled. **Kick is the only available verb** — the detective is coiled, waiting for the right moment to strike.
- **Visual tell**: Detective slumps into bound posture, restraints visually re-applied (loose, but reads as bound from a distance).
- **Purpose**: Lets the player weaponize stillness. Plants the seed in Act 2 (avoid detection by feigning), pays off in the finale (turn the tables on the gloating guard with a single decisive kick).

### Controls

> **v0 keyboard map, legacy path.** The BondStruggle path uses the Day 202 pad map — see
> **Merge into VS_Demo**, below.

- **WASD / Left Stick** — Move (contextual: hop, scoot, inch, swing based on restraint type)
- **Shift+A / Shift+D** — Roll left / right (floor restraint only; lateral-only, fast, noisy)
- **Space** — Struggle
- **E** — Pick Up (interact with nearest pickupable)
- **F** — Kick (default) / Feign toggle (when free of bonds and context-appropriate)
- **R** — Reset room to starting state
- **No inventory system** — you use objects in place or carry one thing at a time
- **No combat** — Kick is structural, not a combat verb; this is still a brain game

### Restraint Types (Vary Per Level)
- **Chair** — tied to a wooden/metal chair. Can hop, scoot, tip over. Classic. Kick disabled (legs anchored to chair).
- **Floor** — hands bound, lying down. Can inch or roll. Reduced-force kick available.
- **Cuffed to fixture** — handcuffed to a pipe, radiator, railing. Limited radius of movement. Free legs — full kick.
- **Hanging** — suspended by wrists. Can swing, kick, use momentum. Full kick force at the right swing point.
- **Hogtied** *(post-v0)* — wrists and ankles bound together. No kick. Movement reduced to wriggle.
- **Duct tape / zip ties** — can be weakened by Struggle over time, unlike rope or cuffs.

Each restraint type changes how the four verbs behave, giving levels distinct feel without adding new mechanics.

---

## Loop-Refine Pillars — Struggle vs. Captor (prototype, Rara Day 197–201)

> **Status.** Governs bound-state Struggle and captor attention. Source of truth for
> values: `StruggleProto.cs` (greybox scene, no Cassie, no existing scripts touched).
> **Not yet prototyped:** the free walk-around state, patrol/chase, drag-back,
> escalating restraint types, and the "taken" timer. The four pillars (stated Day 197):
> captor AI, free state, Struggle rework, attention as activation energy.

### Struggle while bound
- **One bond at a time.** A direction selects the bond and a pull works it.
  Progress = gain × accuracy ÷ tightness.
- **Pull on the pulse** (`beatInterval` 0.7 s). Accuracy below `goodWindow` 0.6 is
  off-beat: no progress, and it makes noise.
- **Spam** (pulls < 0.25 s apart) makes loud noise and no progress.
- **Even a clean pull makes some sound** (0.05). Steady on-beat pulling never
  reaches the glance threshold, so it can't draw him by itself. Off-beat pulls and
  spam are what draw him.

### Free hands: untie, and the risk flips
- Struggling the wrists free frees her hands. Bonds she can reach (not elbows) can
  then be **untied**: follow a knot sequence of directions, ~10 correct inputs per
  bond at tightness 1. Untying is quiet (0.01). A wrong direction is a fumble (0.1).
- Struggling still works, ×1.5 with free hands.
- **The risk flips from noise to being seen.** Untying puts her hands out, and he
  must not see free hands. Hide (F / LB) takes 0.4 s. He sees free hands at
  attention ≥ 0.75.
- **Hands stay out until she hides them**, including while she struggles. Nothing
  hides them automatically. Hiding is a conscious choice to feign (Day 201).
- **Caught with free hands = escalation:** wrists back to zero, +0.3 extra tightness
  on top of the normal catch.

### The captor listens — greybox proto rules (`StruggleProto` only)

> **Does not govern VS_Demo.** The Day 202 revision does: noise never catches her, it
> only decides how often he looks. Seen free hands is the only catch, and a catch
> resets her to start. See **Merge into VS_Demo**, below. *Superseded Day 211:*
> **Guard watch states** adds the bond-check light catch and misses as a tell.

- **Attention as activation energy.** The noise that gets her caught slides from
  0.85 (on his phone) down to 0.045 (watching). While he's watching, any pull gets
  her caught. **While he's on his phone, noise never catches her. It draws him over.**
- **Two tiers of reaction:**
  - noise ≥ 0.3 → **glance**: a short partial look, peaking at 0.6. That's below
    0.75, so a glance can't see free hands. More noise ≥ 0.3 during a glance → inspect.
  - noise ≥ 0.6 → **inspect**: fast turn (0.8 s), long full look (4–7 s).
- **Spent noise.** The sound that drew him is zeroed. What catches her is the
  *next* sound. That's why an inspection works as a warning, not as a catch.
- **Randomise when he looks, never how fast he turns.** Phone spells are random
  (3–10 s), a spell ends in a glance 40% of the time, and look length is random.
  Turn speed is fixed (look 1.4 s, inspect 0.8 s). The turn is the tell, and players
  learn its speed.
- **Caught:** input locked 1.5 s while he re-ties, −0.3 progress on every bond,
  +0.3 tightness, new knots, then a 3 s stare. The third catch = taken (loss).

### Hide budgets
Time from the start of a turn to the last safe hide press.
Budget = turn time × 0.75 − 0.4.

| Turn | Budget |
|---|---|
| Look (1.4 s) | **0.65 s** |
| Inspect (0.8 s) | **0.20 s** |
| Inspect escalated from a glance (starts at 0.6) | **−0.10 s** — always seen |

So if her hands are out during a glance that escalates, she's always seen, and a
cold inspect leaves only 0.20 s. In practice, inspect punishes making noise with
your hands out. Whether that's intended is listed under Open.

### Locked values (Day 200)

| Field | Value | Why |
|---|---|---|
| `glanceNoise` | 0.3 | ~~Two quick off-beat pulls, or two spams~~ → re-derived Day 206: rushing or mashing, not honest misses. See **Noise thresholds** below |
| `inspectNoise` | 0.6 | One loud event, or escalation from a glance |
| `glancePeak` | 0.6 | Below `seenAttention`: a glance can't see hands |
| `turnTime` | 1.4 | Look budget 0.65 s; measured hides 0.40–0.53 s fit inside |

Current tuning, not locked: `noiseDecay` 0.1, `distractedTime` 3–10,
`spontaneousGlanceChance` 0.4, `untieGain` 0.1, `handsBackTime` 0.4,
`seenAttention` 0.75, `maxCatches` 3.

### Playtest data (Day 200 — dev's own runs, 8)
- **6 clean, 2 sloppy.** Clean: 35–51 s, 0 catches, 96–100% on-beat. Sloppy:
  46 s / 0 catches / 71%, and 78 s / 1 catch / 60%.
- **He reacts to how you play.** Glances he *heard* vs glances he took on his own
  (idle): 1:7 in clean runs → 13:2 in sloppy ones.
- **Inspections read as warnings:** 3 of 4 survived.
- **Hide reaction on looks: 0.40–0.53 s**, against the 0.65 s budget.
- **Seen with free hands: 0 times in 8 runs.**
- **Caveat:** at least 5 of the 6 clean runs used stale scene values (`noiseDecay`
  0.2, `turnTime` 1.2, `distractedTime` 4–9), set Day 200. Twice the noise decay
  means fewer heard glances, so the clean-vs-sloppy split mixes skill with tuning.
  Re-check it on the current values.

### Open
- [ ] **Seen never fired: skill, or the hands just weren't out?** About 20 untie
      inputs fit inside one phone spell. The Day 201 telemetry (closest call,
      hands-out time) settles it. Fallback: `untieGain` 0.07 (~14 inputs per bond).
- [ ] **Inspect escalated from a glance is always seen.** Intended punishment, or
      give a sliver of budget?
- [x] ~~Should struggling put her hands back automatically?~~ **No (Day 201).**
      Hands stay out after untying, including while she struggles, until the player
      chooses to hide them. Hiding is a conscious choice to feign.
- [ ] **Cold playtest** (Day 201 build): do testers get seen? Do they read a glance
      as "hide"? Do they describe him as a person or a metronome?
- [ ] Feel verdict: does he feel like a person or like RNG?

### Merge into VS_Demo (Rara Day 202)

> **Status.** Code written (`BondStruggle`, `BondStruggleHUD`, `RaraInput`, plus patches
> to PlayerController, ChairRestraint, GuardController and MutterSystem). Played in
> VS_Demo Day 202; decision 1 revised after first play. `StruggleProto` stays as the
> greybox reference.

**Opt-in, per level.** `BondStruggle` on the player means the new path runs. Without it,
the legacy single-`Bond` path runs (tool-gated, barehand = 0). L1–L6 are untouched.
Barehand progress makes their nail, cutter and scissors optional, so bringing them over
is a design pass, not a drop-in. That's tied to the Oct 2 "knit the scenes into one
level" pivot, and stays parked for the weekly review.

**Decisions (Day 202):**
1. **Captor = offstage, noise calls him.** The check-in loop stays. Offstage he's "on his
   phone": noise can't catch her. Glance-level noise → he calls out (background mutter,
   1.6 s alert window). Inspect-level noise, or glance-level again while he's alerted →
   hurried approach (2.5 s, 0.8 s turn). Approaching: attention 0 until the last
   `turnTime` (1.4 s), then it ramps. Door + lean-in = watching. Leaving ramps down
   over 0.8 s, then he's listening again and can turn back. The door evidence check is
   off on these levels. Inspection is continuous.
   *Day 266: from the door until he's in the picture he can only hear her. See **He sees her
   once we can see him**.*
   **Revised Day 202 after first play: noise never catches her.** He doesn't punish
   sound. He likes watching her struggle. What he's stopping is the escape, so the
   only catch is free hands out at attention ≥ 0.75. Noise only decides how often he
   looks, and therefore how much untie time she gets. Every catch is a seen catch:
   wrists from scratch, extra tight. A catch returns her to her start position.
   *Superseded Day 211: see **Guard watch states** (bond-check light catch, misses
   build suspicion).*
2. **LT held = move layer.** Left stick moves the chair only while LT (keyboard: Shift)
   is held. Otherwise it picks bonds. Every hop is noise (0.12; back-scoot 0.06).
3. **Bonds: wrists + Ankles at start** (the L/R ankle pair became one Ankles bond,
   Day 208: her ankles are tied together). **Elbows tied on at the first catch** (struggle-
   only, can't untie). Later catches only tighten. Escalation line: "My ELBOWS? Really?"
   *Day 267: the first catch also ties her above her knees, and the second below them. See **Every rope costs her**.*
4. **Every bond free = slipped out.** A stub second win alongside the bottle strike.
   The guard stands down, Cassie says "Rookie knots.", and `OnPlayerFreed` fires. The
   real free state (pillar 2) replaces this.
   *Day 268: not in front of him. See **She gets loose in front of him**.*

**Hands = feign.** Hidden hands *are* `IsFeigning`, so CassieSitDriver's feign pose
follows. Feign no longer locks struggling. Untie, pick-up with free hands, and strike
bring the hands out. A bottle in free hands counts as hands out.

**Bottle vs. untie (Day 214).** Untie takes both hands, so holding the bottle blocks it
and hides the knot cue (Day 212). The Day 212 rule had no way back: picking it up
committed her to the strike. Playtest called that wrong. **A again sets it down.** In
reach of where she took it, it goes back on the table and nothing's out of place. Anywhere
else, it goes on the floor beside her (`setDownOffset`), where she can pick it up again.
Hands come out, `noisePerSetDown` 0.05, the knot cue returns.
**A bottle on the floor is evidence.** One roll per visit, made when his body first comes
within `strayNoticeRange` 2 m of it while watching (so once he's well into the room):
`strayNoticeChance` 0.4 that he notices: +`suspicionPerStray` 0.65 and a line. That's past
the tell, so one miss after it sends him in to check. On a check or a catch he puts it back
on the table. **Bottle in hand = hands out, and it shows:** hands out carries it to her lap,
LB tucks it behind her back (`heldItemShowsOut`; before, it always sat behind her while
the guard counted her hands as out). Not a one-handed untie: that needs a new hands pose
four days before freeze, and it removes the choice.

**Tools are multipliers:** blade ×2.5, point ×1.6, key ×4. The TableEdge is its own
×1.75 (`envToolMult`, Day 220) and reaches the wrists and elbows (elbows added Day 220).
See **The table edge is the shortcut**. A held tool works the wrists while she's bound, then the untieable bonds
once her hands are free. A bond with `barehandGain` 0 (cuffs) needs one.

**Catches:** the proto rules, applied under the fade. Respawn, disarm and the caught
lines are the VS ones. A seen catch has its own guard line. The 3rd catch = taken:
guard line over black, then the end card (`EndCard`, Day 215; the scene no longer
reloads). You hear him tie her up while it's dark, and the new rope shines when the lights
come back: see **Hearing him tie her up** (Day 265).

**Which bond (Day 265, Jack):** "The RS to choose a bond is starting to feel vestigial... I occasionally
have the realization of 'oh yeah, I can choose the bond', quickly followed by 'but why would I?'" So she takes
them in order: elbows, wrists, then down her legs. `chooseBond` on `BondStruggle` brings the choice back, for when a freed
limb changes what she can do (legs free: walk, kick; elbows free: the wrists go quicker; get up off the chair).
Not before Jan 30.

**Pad map (Day 251, 265):** left stick = her body (flick ←/→ rocks; LT + left stick moves the
chair) · right stick = nothing on the beat · RT pull (brace in the cinch duel,
Day 238) · D-pad untie · LB hide · A pick up / set down · X strike · Start restart (Day 214). Mutters are
self-dismissing bubbles (Day 210), so A no longer dismisses them in the demo; the old
dismiss path only runs with `bubbleMode` off. Keyboard (Day 252, mirrors the pad): A / D
rock · Shift + WASD move · Space · IJKL · G · E · H · R.
**With feel for the give on:** both sticks are her hands, nothing to hold. LT held gives the chair both of them:
left moves it, right flicked ←/→ rocks it. Keys: click once and the mouse is her hands, Esc gives it back.

**Open (Day 202):**
- [x] ~~First play in VS_Demo. Start `offstageRange` at 8–16 s.~~ Played. Now 6–12 s
      (Day 219). The ~11 s / ~4–5 s wrist times here went stale at `gainPerPull` 0.05;
      current numbers in **The table edge is the shortcut**.
- [x] ~~The approach footsteps are a free-noise window.~~ Moot: noise no longer catches.
- [ ] "He likes it": should struggling in front of him keep him watching longer? That
      would make noise cost untie time while he's in the room as well.
- [x] ~~The beat now lives in Cassie (CassieStruggleDriver sways on the pulse, idle 0.4).
      The HUD pulse bar is gone. Next: bias the sway toward the selected bond.~~ Closed:
      idle sway removed by bout mode (**Struggle on demand**, Day 211); selection reads
      on her body via Bond look (Day 208).
- [x] TableEdge on the wrists (×1.75 since Day 220). It used to be silently blocked when
      the bottle was the nearest interactable. Fixed: environmental tools are now searched
      directly.
- [ ] L6 rocking has no binding on the move layer (Shift is taken). Rebind before L6
      opts in.
- [ ] Kick has no pad binding (suppressed in the chair anyway).
- [ ] The HUD is OnGUI greybox. The bonds need to show the rhythm on the model.

### Beat timing — body cue (Rara Day 203–204)

**Diagnosis (Day 203).** Pulling "with her" was consistently off, on the same clock,
with no drift. The Day 202 sway (`CosineHold`) held her at the extremes on the beat and
put her *fastest* motion, the snap through neutral, on the half-beat. **Players lock
onto the motion event, not the pose.** `YankOnBeat` fixes the shape: still at neutral,
a sharp peak on the beat, magnitude (1 − 2d)^`beatShape`, where d is the distance to the
nearest beat. Fastest motion, simulated: CosineHold −350 ms (the half-beat), YankOnBeat
k=2 at 0 ms.

**Telemetry.** `BondStruggle.Pull` logs each pull's signed error to the nearest beat
(+ = late). A TIMING summary prints on unload, on play stop, and from the ContextMenu
"Dump timing". Uses circular stats, because −340 and +340 ms are the same miss and a
plain mean cancels them.
- **offset:** circular mean error.
- **R:** consistency, 0–1.
- **In window:** share within ±140 ms (`goodWindow` 0.6 at `beatInterval` 0.7).
- **Near half-beat:** share 250 ms or more off.
- Spam is logged but left out of the summary. **The dump is cumulative since scene
  load**, so a mid-run dump includes everything before it.

**Runs (dev's own, HUD off).** Day 204 lines are labelled by sample size. Their
mapping to shapes was inferred from the numbers.

| Day | Line | Shape | In window | R | Offset |
|---|---|---|---|---|---|
| 203 | Run 1 | Cosine | 19% | — | **+325 ms** |
| 203 | Run 2 | Yank | 54% | 0.61 | −123 ms |
| 204 | n=50 (mid-run dump) | Yank | 76% | 0.87 | −93 ms |
| 204 | n=130 (same run, end) | Yank | 71% | 0.80 | −102 ms |
| 204 | n=76 | Cosine | 25% | 0.52 | **−252 ms** |
| 204 | ~~n=215~~ | mixed? | 43% | 0.08 | −105 ms |

n=215 is **discarded**. R 0.08 means no lock at all, and with 27% near the half-beat
it looks like both shapes were played in one run.

**Result.** Cosine locks near the half-beat twice (+325, −252). Yank hits the window
about 3× as often, with high R. **`YankOnBeat` is the code default (Day 204).**

**The steady early offset (~−100 ms) is perceptual, not lag.** Input lag pushes
offsets *late*, so it can't explain an early one. Held steady at high R across every
Yank line, it's where players hear the beat in her motion: the rise into the peak,
not the peak itself.

**Open:**
- [x] ~~`beatShape` 3 + `idleIntensity` 0.7, 3 Yank runs.~~ **Day 237, bout cue, clean
      day:** n=69 / 75 / 77, offset −5 / −48 / −58 ms, R 0.97 / 0.95 / 0.94, in window
      100 / 99 / 100%. Pooled ~−38 ms. The sharper yank fixed the cue (−100 → ~−40, R up
      from 0.80–0.87). Offset drifts earlier run to run (anticipation as he settles in).
- [x] ~~Judge offset.~~ **Day 237:** `BondStruggle.judgeOffset` −35 ms. Scoring centres
      there; the cue doesn't move. The residual is a small steady lean, not a broken cue,
      so this is calibration, not a cover-up. Within-run spread is ~±35 ms (1 SD), wider
      than A's ±25 ms Perfect band: centring it matters (~1 in 4 Perfect at 0, ~1 in 2
      at −35). The log stays raw; the TIMING line adds the judged Perfect-band share.
      Re-check against testers' runs.
- [x] ~~`noisePerMiss` 0.15 → 0.08.~~ **Day 206.** Reasoning re-derived in **Noise
      thresholds**, below. Feel check pending a clean day.

### The calm wriggle (Rara Day 263)

**Jack, on the yank:** "too violent... too much of a jerk, each peak. She should look like she's
struggling against ropes that are giving oh-so-gradually, dipping her head in concentration or
craning her neck to look back at her progress when she finds purchase. She wants to wiggle whatever
bound limbs she's focused on out of the bonds, but said bonds are stopping her." The yank had been
throwing her head at about 11 g.

**`SwayShape.Wriggle`** (the demo room uses its Day 265 version, below). One slow swing a beat, side to side, no cusp anywhere.
- **The beat is where she crosses the middle.** That's her fastest moment, so the Day 203 rule holds.
  Measured on screen, her fastest motion is 10–30 ms from the beat for every bond. It's a softer cue
  than the yank: the speed rises and falls about 85% as much.
- **At each end the rope stops her** and she strains on, gaining a little.
- **The bond she's on decides how she moves.** Wrists: one shoulder down, then the other, her
  wrists working past each other. Elbows: she twists, and the pair of them shift behind her.
  Ankles: she leans over them, knees swing, one heel lifts and then the other.
- **It grows as the rope gives**, from 0.8 when it's tight to 1.25 when it's nearly off.
- **Her head** stays down on the work. On a Perfect, on every 20% won, or when she turns to another
  bond, she cranes round to look (at least 3.5 s between looks).
- **Under his eye** she sits up, holds his gaze and does less of it. The covert Perfect's shoulder
  drop stays, eased.
- **Legs** press and sway with her instead of driving off the floor.

`YankOnBeat` is still there: Sway Shape on Cassie_D136's `CassieStruggleDriver`.

**Voids the Day 237 numbers** (offset, R, and the −35 ms `judgeOffset` they set). Same test, new cue.

### The rope stops her on the beat (Rara Day 265)

**Jack, after playing the wriggle:** "The animation itself looks good", but "the beat is much harder to
find... we need more feedback of some kind. Looking for the beat feels too much like guessing."

**Why it was hard.** The eye catches change: a stop, a turn. In the wriggle every one of those fell
halfway between two beats, and on the beat she only passed through the middle. Measured on screen, its
biggest change was 112 ms off the beat and barely bigger than the next one (1.2 times).

**`SwayShape.RopeCatches`**, set in the demo room. The same wriggle, with the beat moved to where the
rope stops her. His own brief had it: "she wants to wiggle out of the bonds, but said bonds are stopping
her."
- She swings across with nothing holding her, faster and faster, and bows into it.
- **The rope stops all of her at once, on the beat.** It gives a little and springs back.
- She strains on against it for about a third of a beat, straightens, and goes the other way.
- It's how a bouncing ball shows you when it will land: you see it coming, and you see it hit.

Measured the same way: the biggest change is within 15 ms of the beat for every bond, and about 3 times
the next. Her head takes about a seventh of the jolt the yank gave it (16 against 106 m/s2). Under his
eye she does less of it and hardly bows, and it still lands on the beat.

Knobs on Cassie_D136's `CassieStruggleDriver`: **Catch Stop** (shorter = crisper and harder), **Catch
Swing** (size), **Catch Bow**. Sway Shape = Wriggle is Monday's version.

**Still her body only.** No sound and nothing on screen marks the beat.

**Open:**
- [ ] Jack: can you find it without guessing? Is it still calm enough?
- [ ] Clean-day timing runs on this cue, and `judgeOffset` again. If in-window is well under the yank's
      99%, shorten Catch Stop before touching the window.
- [ ] If it's still not enough: she visibly gains on a pull that lands and loses it on one that doesn't.

### Feel for the give (PROTOTYPE, Rara Day 263, judged Jan 2)

**Jack:** "I'm starting to wonder if we need some kind of wrinkle in the system to keep struggling
from becoming too monotonous, rote... controller players would feel around for a sweet spot on each
of the sticks, then rubbing back and forth along said sweet spot would wear down the bond... I'm a
simulationist trying to capture the feel of escaping when tied up."

It sits beside the beat behind one switch: **Feel For The Give** on `BondStruggle`, or **F5** while
playing (editor and Development builds). Off by default, so it can sit on main. The rules are in
`BondFeel.cs`. If the beat wins on Jan 2, that file and what calls it go. If this wins, the beat's
timing work goes with it.

**Version 2 (Rara Day 265), Jack after playing the first:** "Instead of sweeping back and forth on a sweet
spot that cuts across the whole thumbstick, I want it to be a randomized point along the edge of each
thumbstick, and rubbing back and forth (i.e. if the sweet spot is at 90 degrees, rubbing from 85 degrees
to 95 and back to 85 would constitute a successful struggle, one that finds purchase)... Perhaps crossing
both thumbsticks' sweet spots simultaneously constitutes a perfect."

**Version 3 (Rara Day 265), Jack after playing the second:** "The sound effects are too much, and wrong to
boot. Too swishy. They should be the sound of creaking rope and creaking chair. In addition, the animations
are too tied to the thumbstick activity in a way that no longer reads as a woman struggling against bonds...
As the player settles into the groove of finding and working the sweet spots, Cass settles into the
good-looking animations. I, as a playtester, find myself seeking the good looking animation, like it's a
reward in itself. That could be our positive feedback." The sticks play as they did. What you see and hear
is new.

**Version 4 (Rara Day 265), Jack after playing the third:** "There's promise there, but it feels opaque. Even
though I could find the sweet spots no problem, it was unclear to me what was making noise or arousing
suspicion, and I usually got caught. I also don't think I ever got a perfect struggle, even though I know
intellectually what constitutes one." And "holding RT in addition to moving the sticks is too much of a
strain." So: nothing to hold, one rule for noise that you can hear, and he answers it.

- **The sticks are her two hands.** Push one out and it's on the rope. Each has one spot on its rim where the
  rope gives. Nothing on screen shows it (F1 does, for tuning).
- **Finding it:** push a stick out and roll it round. Within about 50 degrees the pad starts to purr in that
  hand, stronger as you get closer. Rolling round is free.
- **Rubbing:** back and forth across the spot. A rub is one way across: there and back is two. It counts if it
  started close by, so tight ones are worth the most and going right round is worth nothing. The pad ticks each
  time you cross it. Two rubs with each hand make a pull.
- **Speed is noise, and nothing else is.** Up to about 5 rubs a second (two or three times there and back) he
  never hears her. Faster and **the creak turns to a squeal**: what you hear is what he knows. Up close, with
  him looking, the line is at about 4. On the spot or off it makes no difference.
- **He answers.** Outside you hear him pace. Squeal for a second or two and **his steps stop**: he's listening.
  Ease off and he walks on. Keep it up and he calls out, then he comes. Up close his line ("the tell") comes
  after two or three seconds of it, and he checks after about four. Ease off at the line and he doesn't.
- **Both sticks crossing their spots at the same moment, every time, is a Perfect.** The rope gives: its own
  sound, climbing with the streak, two thumps in the pad, and she swings further than it let her before. Up
  to one every 0.9 s. One stick alone works, at half the rate, and never better than Good.
- **The bond slips a notch every 20%.** The rope jumps, she cranes round to look, both spots have moved.
- **The groove is what you see.** The sticks don't move her. While you're feeling for it she looks round at
  the rope and only tries it: one side, hold, then the other, a bit harder where it's about to give. A second
  or two of good rubs and she's in it: her head goes down and it's the calm wriggle (above) at full size, on
  her own time, 0.6 to 0.8 s a swing. Both sticks crossing together gets her there sooner.
- **Lose the spot and she comes out of it,** over about three seconds. Find the next one quicker than that and
  she never stops. That's the reward for being good at it.
- **What you hear is her, not the thumbs.** The rope creaks as it stops her at the end of a swing, and every
  second or third swing the chair creaks as her weight goes over. Faint while she's trying it.
- **Scrubbing hard where nothing gives bites:** she grunts, and it tightens a little.
- **Each bond has its own move.** Wrists: a spot for each hand. Elbows: squeeze them together, so the spots
  mirror. Ankles: rub them past each other, so the spots are opposite. Find one and you know the other.
- **Something sharp finds it for her:** at the table edge the spots are at the top of both sticks, with a
  blade they're on the outer sides, and they stay put.
- **Mouse:** click once and it's both her hands. It turns one spot's dial: circle it to feel, rub it back and
  forth to work. With one spot there's nothing to cross together, so a Perfect is keeping the rub close round it.
- **Left alone:** the cinch duel, untying and his ears on the beat. Cutting a rope at the knot, with a blade in
  her free hands, is still on the beat.

**Why he usually got caught in version 3,** besides not being told anything: her creaks cut the sound of the guard
coming off partway through (`AudioManager` gave a playing source to the next sound), his steps were 9 dB
quieter than her creaks and began two seconds late, and a slightly shaky thumb was measured as a fast one.

**Checked outside Unity** by simulated thumbs on the real scripts, with him coming and going. Tight to off,
bare hands: wrists about 38 s, elbows and ankles about 22 s. About half as long again done carefully, about 30%
quicker flat out. At a comfortable pace he never notices. Flat out from the first pull his steps stop after a
second and a half, he calls out after three and he's on his way after six or seven. Rubbing at a guess, or
rolling round and round, gets nowhere.

**Not settled yet:** both at once = Perfect was a "perhaps". Jack said he'd mull over how the two sticks
interact. And at a comfortable pace he's hardly a threat: if that's dull, the next thing to try is making it
matter where he is (go hard while his steps are far off).

The creaks, the squeal and his steps are stand-ins for the SFX pass, cut together from sounds already in the game
(`Assets/Resources/BondFeel`, `Assets/Resources/GuardSteps`). To try others, fill Rope Creaks, Chair Creaks and
Squeals on `BondStruggle` (Feel), and the clips under Steps on `GuardController`. How fast is too fast: **Quiet Pace**,
**Loud Pace** and **Noise A Second**. How soon she's in the groove and how long it lasts: **Groove In** and
**Groove Lasts**. How she looks doing it is on Cassie_D136's `CassieStruggleDriver`: **Groove Swing**, **Groove
Effort**, **Try Swing**, **Try Size**, **Perfect Swing**.

**To judge on Jan 2:** is finding it the good part or the chore? Does the pad say enough without
looking? Is getting her into it a reward you play for? Do you know why he came in? Each notch logs how long it
took and how much of that was looking for it (`[BondFeel]` in the console), and F1 shows the spots, the groove
and the pace, with the line on it.

### His steps, and the door (Rara Day 265)

Both ways of struggling. On `BondStruggle` levels his feet are heard one step at a time (`GuardSteps`):

| You hear | It means |
|---|---|
| Muffled steps, up and down, left and right | He's outside and hasn't heard a thing |
| The steps stop | He's heard something and he's listening (noise 0.12). Under 0.06 for a bit over a second and he walks on |
| Steps getting louder | He's on his way in. Quicker if he heard something |
| The handle, and the door opening | Her last chance: 2.7 s before he can see her. 2 s if he heard something, and he's rougher with it. His steps are clear from here on (Day 266) |
| His steps stop in the doorway | He's listening. Any noise brings him straight in (Day 266) |
| The door shutting | He's gone. His steps are muffled again |

A line on screen says it the first two times: "He's stopped to listen. Ease off."

**The door is Jack's:** "We should add a door sound when he enters and leaves." It opens just before he's through it
(`turnTime`, `heardTurnTime`), so she always hears it before he can see her. It stays open while he's in the room.
If he turns round before he's out, it never shut, and there's no second sound. After a catch he leaves in the dark:
it bangs just as the lights are back. When he takes her, or goes down, there's no door. If she slips out behind his back
she waits for it to shut (Day 268). Sound only: the camera never gets as far as the door. `GuardDoor` on `GuardController`, clips in
`Assets/Resources/GuardDoor`.

- [ ] The door clips are stand-ins, like the steps: SFX pass.

### He sees her once we can see him (Rara Day 266)

Jack, after playing the door: "Having the check run when he's in the doorway (and therefore offscreen) feels too soon.
Let's run it when he gets close enough that WE can see HIM. That way the door sound functions as a 'last chance'
indicator to the player."

| On his way in | What he can tell | Lasts |
|---|---|---|
| The door opens | He can hear her. A miss counts, and so does the rope squealing. Her hands don't | 1.4 s (0.8 s if he heard something) |
| Half the time he stops in the doorway and listens (Jack's pick from three) | The same. A miss or a fumbled knot ends it and he comes straight in. A good pull doesn't | 0.8 to 1.5 s |
| He walks in. His boots come into the picture | The same | 1.3 s |
| His belt is in the picture | He sees her: free hands out are a catch, and pulls under his eye count | until he turns to go |

So the door gives her 2.7 s, up to 4.2 s if he stops, and never less than 2 s. She needs 0.4 s of it to get her
hands back (`handsBackTime`).

- In the picture means the game camera's picture, measured (`InThePicture`). Move the camera and it follows. Leaning
  over her he always sees her, wherever the camera is.
- He never stops in the doorway when a noise brought him. How long he listens is random, how fast he looks isn't.
- With the broom he takes one look at her as he comes into the picture, then minds the floor.
- Knobs on `GuardController`, under "Coming in": `seesHerFrom`, `earsOnly`, `stopsInDoorway`, `doorwayListens`,
  `doorwayHears`.

### She looks round at him (Rara Day 268)

**Jack:** "She should look towards him when he enters."

The door goes and she wants to know who it is, how close he is and how long she's got. He's coming in behind her, and she's
tied to a chair. So her head comes round first, over her shoulder, and then as much of her chest as the ropes let her.

- She looks at the door, and then at him, all the way in. Where she's looking is where he is, before he's in the picture.
- Once he can see her she holds his eye for 0.8 s. Then she turns her back on him: nothing to see here. The struggle under
  his eye is the one it was.
- It's only her face and her chest. Her hands stay on their knot or go on hiding, and her shoulders still show the beat.
- Right behind her she keeps to the side she started on. On her side on the floor she doesn't look round.
- When she gets free behind his back (**She gets loose in front of him**) she watches him out of the door.

**Code:** `CassieLookDriver`, which `ChairRestraint` puts on her when the level starts. Nobody in the room, and it does
nothing at all. `GuardController.Face` says where to look.

### She gets loose in front of him (Rara Day 268)

**Jack:** "If she escape while he's in the room and facing her (i.e. after he enters but before he reaches her) he should
rush over and she should get caught. Right now he just vanishes."

| Her last rope goes | |
|---|---|
| He's anywhere between her and the door: in the doorway, on his way to her, leaning over her, checking her ropes, sweeping | He stops short, a fifth of a second, and runs at her. He has her in 0.2 to 1.5 s |
| He's on his way out, his back to her | She gets away. She sits tight until he's shut the door, and then her hands come out |
| He's outside | She gets away, as before |

It's a catch like any other after that: the dark, the rope, back in her chair. From when he starts to run there's nothing she
can do. She can't take her eyes off him, and she shrinks away from him as he gets to her.

He runs at 4 m/s (he walks at 1.5), leaning into it, with legs that run and both hands out for her at the end. If he had the
broom he drops it. `GuardRun` has how he runs, and `rushAfter`, `rushSpeed` and `rushGrab` are on `GuardController`. His
twelve boxes are in `GuardBoxes`, for the run and the sweep both.

**"Oh no you don't!"** (Jack's line) as he starts to run. It cuts in over whatever's being said, his own gloat too, and it
stays up for its second and a half even if he has her sooner. `rushGuardLine` on `GuardController`.

- [ ] His ordinary walk still glides. The legs are there for it now.

### Hearing him tie her up (Rara Day 265)

**Jack:** "We need sfx to communicate that the guard is tying her up during the catch and fade-to-black. I'm
thinking rope sounds and a muffled (read: gagged) cry of feminine indignation. (Think "ow! Hey!" muffled by a gag)"

It starts with the fade: rope hauled tight, her cry through the gag, another haul, two tugs on the knot. A different cry
for each catch. `TieUpSounds` on `GuardController`, clips in `Assets/Resources/TieUp`.

**His line in the dark, hers with the lights (Rara Day 268).** Jack: "The timing on the line deliveries when she gets
caught feels off. They fire on the fade back in. Let's fire them over the black screen... alongside the caught sounds (the
rope, the 'ow hey')." And when he'd played that: "Let's have HER line play on the fade-in, but HIS line plays over the
black." It's how Beat 6 was written for L6: his line is the re-tying, the picture comes back on what he did to her, and
her line is the player finding out.

| | Before | Now |
|---|---|---|
| His line | 2.3 s in, when he's done with the rope | 0.5 s in, as it goes black, over the rope |
| The rope | all done before he speaks | one more haul and one more tug when he's said it, and that's the one she complains about |
| The lights, and her line | 4.7 s in | 4.1 s in |
| She can move | when she's done talking: 6.5 s in on the first catch, 11 s on the second | as soon as you can see her: 4.6 s and 4.8 s |

**The second catch: he says "Sit tight" to her face, and she answers when he's gone (Rara Day 268).** It used to be tacked
on to his first line. Jack: "Right now they combine, which feels rushed. Let's play the first one over the black, and then
fire the 2nd one ('sit tight') on the fade back in." So the lights come back on him leaning over her, where he leans in on
any visit. "Sit tight. We'll be leaving soon." Then he straightens up and walks out. On the other catches he's gone when
the lights come back.

Her line waits. Jack: "Her 'pretty sharp for a henchman' plays after he leaves the room." So it comes when the door has shut
behind him (**Answers After Door** on `GuardController`, 0.3 s), five seconds after his.

- If a noise turns him round before he's out, she says it when he does leave. If he checks her ropes first, or her hands
  come loose, she doesn't.
- She has her keys as soon as you can see her. Until he's said it (two seconds) nothing she does counts against her: he
  has just tied every rope himself, the next catch is the last one, and a player who's still tapping from before the
  dark shouldn't lose the game for it. After that he notices what he always does.
- Glass on the floor: he grumbles about the lamp on his way out and comes back with the broom, as after any visit. A broom
  he put down to get to her, he takes with him.

- [ ] **The cries are PLACEHOLDERS,** bent out of two of her grunts. Jack records "ow! Hey!" (his line). Any file in
      that folder whose name starts with "cry" and doesn't say PLACEHOLDER replaces them.
- [ ] Hauls and cinches: SFX pass.

### The rope pops (Rara Day 265)

**Jack:** "The bonds themselves are too dull-colored from the game camera's view. I want them to pop more, be more
eye-catching, while still reading as ropes. To highlight the escalation of bonds."

The old rope was the tan of her sweater and her trousers, 5 pixels wide, and as dark as the room. He picked **lit-up
hemp** from pictures: pale gold, 8 pixels wide, a twist you can see, and it never gets darker than three quarters of
its own colour (`_MinLight` in `CelShaded.shader`, off for everything else). Red was "impossible to miss, but it reads
as fetish". Blue jeans made the rope pop but took her away from "stylish collegiate".

**Her sweater is forest green** (Jack, same day, from pictures of four colourings). The old cream was tinted tan and
read as skin, and it hid the rope. The trousers stay brown. Only the sweater's flat in `cassie_body_D.png` changed. The
material's Base Color still tints everything on her, so that flat is painted lighter and bluer than it looks in game.

**What he's added shines.** After a catch, the rope she didn't have on before is twice as bright when the lights come
back, and settles over two and a half seconds. Everything is under Colour on `BondRopes`, and moves while you play.

### Every rope costs her (Rara Day 267)

**Jack:** "Bonds are the literal and mechanical constraints on Cass, and each one must matter. The cost of each bond
is that she must expend time and energy escaping each one. All this means: even if her hands are free, she has to
untie each bond on her legs, and we need the animations to match."

So a rope you can see round a limb is a bond, with a knot of its own. Before this the game drew three ropes on her
legs and counted one: her ankles. She untied those, and the two round her knees fell off with them.

- **What he adds.** His first catch ties her above her knees, as well as her elbows. His second ties her below them.
- **She works down:** elbows, wrists, above her knees, below her knees, ankles. A cutter in her hands goes the same way.
- **One knot at a time.** She turns to face her legs, leans as far as that knot needs, and looks at it. The prompt sits
  on the knot you can see. When the rope's off it falls by itself, and her hands go on to the next one.
- **Caught again,** any she'd got off go back on. He undoes 30% of each and ties it tighter, the same as her other bonds.

| Caught | Ropes on her legs | Correct presses, from the start | Before |
|---|---|---|---|
| Never | Ankles | 10 | 10 |
| Once | Above her knees, ankles | 13 + 13 = 26 | 13 |
| Twice | Above, below, ankles | 16 + 13 + 16 = 45 | 16 |

**Her hands work the knot.** Jack, on the first version: "Her palms are up, and the hands move together in lockstep. It
gives the impression that her hands are still bound. She wants to untie the bonds. Against her are the knots and time."

- **Two hands, two jobs.** One digs its fingers in under the loop and the other holds the knot down. They come at it
  from either side, palms to the rope, elbows out.
- **A right press** draws a length of rope out the way the loop points, in her fingers where you can see it. She lets it
  fall and goes back in for more. The next loop says whose turn it is.
- **Against her, the knot.** Tight, it gives her 7 cm at a time. Nearly undone, 11. A wrong press jams: hardly any rope
  comes, and the knot jerks her other hand along.
- **Against her, time.** No press, no pull. Jack: "If the player isn't giving input, her hands shouldn't be moving."
  Between pulls she holds still, one hand with its fingers already in under the loop.
- **With something sharp,** her right hand cuts and her left one holds.
- **Nothing to untie, or holding the bottle,** her hands lie palm down on her thighs, apart, with the bottle standing up
  out of her right fist. They used to be clasped palms up, and the bottle went through her leg.

**Code:** `kneeRopes` on `BondStruggle` puts "Knees" and "Shins" in the list just before the ankles, so a scene saved
with the old list gets them too. `BondRopes` draws each and says where its knot is, and takes its loose end to her hand
while she's pulling it. The moves are under "Her knees", "Torso", "Timing" and "Working a knot" on `CassieHandsDriver`.
`Draw Out` is how far she pulls, if it needs to be bigger on screen.

**Never turn her collarbones.** They aren't in her avatar, so `CassieRig` can't put them back after a frame. Turned a
little every frame, they spin: that's what bunched her arms and her chest ropes at her sternum on Day 267.

**Open:**
- [x] ~~Jack's eye on her hands at each knot.~~ "Much better."
- [ ] How long her legs take now: is 45 presses a cost or a chore?
- [ ] The wraps round her chest still come off with her elbows, as one rope.
- [ ] **Rope on the floor.** Jack: "the spent bonds on the floor are eye-catching, and they would be to the guard,
      too." For a design session of its own. It matters more now, because there's rope on the floor while she's still
      working on the rest.

### She moves the chair (Rara Day 267)

Before this the chair moved and she sat in it. Now it moves because of what she does. Jack's four briefs are in
`Design/day255-chair-animation-briefs.md`, in his words.

- **Scoot back.** "Her ankles are bound together. She braces them on the ground in front of her and pushes the chair
  backwards, then replants her feet near the base of the chair." She folds over to set her feet, 8 cm out. Then she
  throws her back against the chair and it goes. Her feet stay on their spot on the floor, her legs straighten behind
  them, and at the end of it they step back in.
- **Scoot back, caught once.** From his first catch her ankles are tied to the chair's leg too: "she's only able to push
  against the ground little by little." Her feet can't go out in front of her, so all she has is her toes and her weight
  thrown back. One short shove, the rope creaks as it stops her, and she has to get her breath back before the next.
  (Day 268. The first version gave her two in the time of one: "about 2x too fast", and "barely anything" each. Now it's
  one, 2.1 times as far, his number: a touch faster overall than it was.) There's a
  rope to see: round both her shins and the leg behind them, above the one round her ankles. It's the same bond and comes
  off with it.
- **Hop.** "She gathers herself and heaves her weight up and forwards." She folds down over her knees, then heaves, and the
  back legs leave the floor first. Her feet push off last and come through to land. The landing folds her again.
- **Turn.** Not one of the four, but it's a hop too. She winds up the other way and throws a shoulder round.
- **Tip.** "She heaves herself to the side to try to tip the chair." Every push is her whole weight, head last, and she hangs
  out there for as long as it's still going her way. When it goes, she tucks her head in.
- **Inch along the floor.** "She heaves to inch along the ground." She curls away from where she wants to go, then throws
  herself at it and the chair drags after her. The drag is a sound now; those heaves were silent.
- **A grunt with every one of them** (Day 268). Jack: "attach grunt sfx to each chair movement to help sell her effort." Her
  mouth's shut on the gag, so it's a push of breath and not a cry. Small ones for a turn, a scoot and the first push to
  rock it. Big ones for a hop, the pushes after that, and a heave along the floor. He doesn't hear any more than he did:
  the move was already counted.

| | Before | Now |
|---|---|---|
| Hop | leaves the floor as the key goes down | 0.16 s later, after the gather. As far and as high |
| Turn hop | the same | 0.1 s later |
| Scoot back | 28 cm a second | the same |
| Scoot back, caught | 18 cm a second | one push a second, 5.5 cm each (8.4 with her elbows free), half as loud |
| Tip | | the same pushes, as strong, caught or not |
| Heave on the floor | moves as the key goes down | 0.14 s later. As often and as far |

With her hands out on a knot she does a third of it and her feet stay in. A hop or a push to tip stops a scoot; nothing
stops a hop.

**Code:** `ChairRestraint` still moves the chair, and says what she's in the middle of (`Doing`, `At`, `Through`).
`CassieChairDriver` acts that out on top of everything else she's doing. It puts itself on her when the level starts, so
no scene had to change, and it only changes what you see. Her poses are a table at the top of it, with a slider for how
much of each. `hopGather`, `turnGather`, `backScootBrace`, `tiedPushDistance` and `wiggleGather` are on `ChairRestraint`.
Which catch ties her to the chair is `chairLegFromCatch` on `BondStruggle`, and `BondRopes` draws that rope. The grunts are
`Effort` on `BondStruggle`, out of the one mouth she has (**Her voice**, Day 241), with clips in `Assets/Resources/Effort`.

**Open:**
- [x] Jack's eye on each move (Day 267): "looks really good."
- [ ] **The grunts are PLACEHOLDERS,** made from five of her own. Jack's recordings go in the same folder, named small...
      and big..., and the stand-ins stop playing.
- [ ] Still silent, with empty slots: leaving the floor, a push to tip, and the crash when she goes over. SFX pass.

### Making sure he's down (Rara Day 267)

**Jack:** "After the strike, she wants to make sure he's down and she wants to be ready in case he's not. I'm
picturing the hand not holding the bottle (her left) gripping the chair seat on her left side to give her leverage.
Her body is tensed and ready to act further if needs be. But once he's down, she relaxes a bit and delivers her line
with poise and confidence and a touch of sass."

Before this her hands ended up hanging between her knees while she looked at her own lap.

- **It lands.** Her eyes go to him. The swing itself hasn't changed.
- **Braced,** a third of a second after the swing. Her left hand grips the edge of the seat and she leans off it
  towards him, her right hand back up, with the neck of the bottle still in it, broken end out.
- **Watching.** She stays like that while he goes down, and half a second longer in case he moves.
- **Eased,** over three quarters of a second. A flick of her wrist sends the neck back over her shoulder, and it
  clinks on the floor behind her. She turns back and sits up. Her right hand comes down on her thigh, and her left
  lies on the edge of the seat.
- **Her gag and her line,** as they were. Her left hand leaves the seat for the gag and goes back to it.

**The neck** is Jack's pick: "Yes, and she drops it once he's down." The bottle still shatters on him, so this is
what's left in her hand. If she only opens her hand, it falls through her own forearm and the seat. So she tosses
it, and that's also how you know she's satisfied he's down.

It all fits in the pause that was already there (`SliceCoordinator.beatPause`, 1.5 s), so the ending is no longer.
It works wherever he's standing. With her chair on the floor she settles the way she used to, and keeps no neck.

**Code:** `CassieStrikeDriver`, under "Making sure he's down" in the Inspector, with a tick box to turn it off.
`CassieArm` puts her hand where it's told; her gag uses it too. `BottleNeck` is what's left of the bottle, made when
`BottleSmashOnContact` hides the whole one (`Leaves Neck` there turns it off, and she raises a bare fist).

**Open:**
- [x] ~~Jack's eye on the pose, the toss and the timing.~~ "It looks good."
- [ ] The neck's clink is a stand-in: SFX pass.

### Her gag comes down (Rara Day 263)

**Jack:** "She wants to deliver her line and show she's unbothered by her ordeal, so she hooks the gag
down with a little flourish reminiscent of a hair flip. She's sassy and self-possessed." It ends up
hanging loose round her neck.

**Before her line, in both endings** (the bottle strike, and every rope off). It adds 1.4 s.
- Her hand comes up and her head tips to meet it. She hooks the cloth at the corner of her mouth.
- Down past her chin. She lets go, tosses her head the other way, and the hand carries on out to her
  side and turns palm up.
- She looks at who she's talking to and says it. The hand stays up until her last sentence is out.
- It's her left hand: the bottle's in her right. Lying on her left side, she uses the right. On the
  floor her elbow rests on it instead of going through it.
- The cloth is the gag she was wearing, the same length all the way. It hangs under her collar with
  the crease where she bit it, a bit fuller and with a dark edge so it shows in the light through the
  blinds. Knot at her nape.

**Who she's talking to (Rara Day 265).** Jack: "It feels like she's talking to the camera, which I'm not
sure about. In the event that she performs the strike, I want her to address HIM." She never looks at
the camera now.
- **After the strike:** the guard, on the floor. "I've had worse. How about you?" The coordinator hands
  her his middle (`GuardController.Middle`), so it works wherever he fell. When he's behind her (he
  usually is) her chest goes round 22 degrees and her head 55, and she says it over her shoulder. Any
  further and the player sees the back of her head.
- **Slipped out:** "Pathetic ropework." to the rope at her feet, "Not exactly a Boy Scout, is he?" to the
  door he's behind. Claude's pick; Jack hasn't seen it yet.
- Her head nods with her words. She has no mouth under the gag, modelled or painted, and nothing is
  drawn there any more (the Day 263 stand-in smirk is gone).

**While an ending plays, the ropes and the chair don't answer** (`BondStruggle.Ending`). Untying her
ankles after the strike used to start the slipped-out ending on top of the strike's, with the wrong
end card.

**Code:** `CassieGagDriver` (her head, arm and timing), `BondRopes.GagDown` (the cloth). Dev key F4 takes
every rope off, to see the slipped-out one without playing up to it.

**Open:**
- [x] Jack's eye on the timing and the pose: "I like the flourish; it gives her a lot of character."
- [ ] Jack's eye on where she looks, both endings.
- [ ] A cloth sound (SFX pass).
- [ ] Her ponytail is stiff: it has no bone. One bone and it swings on the toss.
- [ ] A ragdoll for the guard, with a guard model that looks less like a fridge (backlog, after Jan 30).

### Struggle on demand (Rara Day 211)

**She sits still until the player starts her.** The always-on idle sway (Day 202,
`idleIntensity` 0.4) is gone from the default. The first RT press starts a **bout**. That
press *is* beat 0: it isn't scored, makes no progress and costs one clean pull of noise.
From there the player holds the tempo (`beatInterval` 0.7). Any press, hit or miss, keeps
the bout alive. `boutTimeoutBeats` (2) with no press ends it and she settles. A catch ends
it too.

**Why.** The constant writhe read as an animation playing, not as her struggling. Still
by default also gives composure a body: in front of him, still is what calm looks like.

**Code.** `BondStruggle.boutMode` (off = the Day 202 global clock). `Beats`, `Pulse01` and
the pull phase measure from the bout's beat 0. `CassieStruggleDriver` holds the idle
floor only `InBout`.

**Voids the Day 204 timing baseline.** The −100 ms offset was measured on an always-on cue.
The `beatShape` 3 runs (clean day) now test this cue, not that one.

**Open:**
- [ ] Play: does the first press feel like starting her, or like a dropped input?
- [ ] Is 2 beats the right settle? Shorter is stiller, longer forgives a missed beat.

### Feedback channels (Rara Day 205)

**One channel per job.** Each cue answers exactly one question, so the player never has
two clocks to choose between.

| Channel | Job | Rule |
|---|---|---|
| **Body** (Cassie's sway) | **The beat.** When to pull. | The only beat cue in a player build. The motion event sits on the beat (see above). |
| **Audio** (hit / miss / spam) | **Hit confirm.** Did that pull land? | Plays *after* the press, never ahead of it. Never a beat cue. Miss must read as different from hit at a glance. |
| **Player readout** (bonds + selected, hands, knot, catches) | **State.** What can I act on? | Every build. Never the beat. Interim (Day 207): bond choice and knot move onto her body post-demo. |
| **Debug HUD** (noise, captor, attention, last result) | **Debug.** | F1, editor / Development only. Off for timing runs. Noise and attention are read from *him*, never a bar. |

**Why.** Day 203 showed players lock onto one motion event and ignore the rest. A
second beat source, such as a tick or a pulse bar, either agrees exactly with her body
and adds nothing, or disagrees and becomes the metronome. Then Cassie is decoration
again. Audio confirm after the press can't compete, because it answers a different
question. Keeping the beat in her body is also *capable, not helpless*: the rhythm is
hers, not the UI's.

Already true in code: the HUD pulse bar is gone (Day 202), and the SFX hooks fire
after `Pull` resolves (Day 204: `hitClip`, `missClip`, `spamClip`; unassigned =
silent).

**Open:**
- [ ] **Music vs. the beat.** Act 2 music is specced "pulsing, heartbeat-like". A pulse
      under a bound struggle is a second beat channel. Either the music drops its pulse
      while she's bound, or it locks to `beatInterval` and the body's ~−100 ms perceptual
      offset has to be settled first, or the two cues will disagree by 100 ms.
- [x] ~~Bias the sway toward the selected bond (carried from Day 202). The body is now
      the beat *and* the bond selector. Check that the second job doesn't blur the
      first.~~ Closed: Bond look (Day 208) carries selection on the head; the torso
      keeps the beat.

### Diegetic feedback (Rara Day 207)

**Rule. While she struggles, the eyes stay on her.** The room is read for tools and
openings. The bonds are read off her body. The player readout (Day 207) is interim and
dies when this lands. **In the demo** (decided Day 207).

| Job | Channel | Status |
|---|---|---|
| Beat | Her sway: the rope stops her on it (RopeCatches, Day 265; Wriggle Day 263; YankOnBeat before) | Timing runs to redo |
| Give (prototype) | The pad's purr finds it. Working it puts her into the wriggle (the groove). Replaces Beat if it wins | Prototype Day 263, version 4 Day 265, judged Jan 2 |
| Too loud (prototype) | The rope squeals, then his steps stop | Day 265 |
| Where he is | His steps: pacing, stopped, coming. The door: last chance, he's gone. He sees her once you see him | Day 265, 266 |
| Hit / miss | Audio after the press | Done |
| **Which bond** | Head and eyes go to it (wrists, an ankle, over the shoulder for elbows). Sway biased toward that limb | Code Day 208 (`CassieStruggleDriver` Bond look). Values by eye, pending |
| **Progress** | The rope gives: it goes from tight and neat to loose and sloppy on her, and drops when it's free (`BondRopes`, Day 262). Nothing on screen: the bar under the bond went Day 266 | Done |
| Hands out / hidden | Feign pose (`IsFeigning`) | Done |
| Catches | You hear him tie her (Day 265), then his line. The rope he's added shines when the lights come back | Done, cries are PLACEHOLDERS |
| **Knot** | Bight glyph pinned to the knot, pointing `knot[0]` (Day 212) | Code Day 212 (`BondStruggleHUD` knot cue). Interim for the 3D bight |

**The knot — open.** Its job is a **speed tier**: struggle (slow, hands can stay hidden)
→ untie (faster, hands out) → cut (future: fastest, needs a blade, hands out). Each step
up is faster and more exposed. The knot is the linchpin of a bond.

**Keep the sequence.** Following it reads as really untying a knot. The open question
is how the rope itself shows the next direction, with nothing on screen.
Considered, not chosen: she leads with a hand tug and you follow (A); drop the sequence
and untie on the beat (B); hold to untie; fingers at double time.

**Leading candidate (Day 208): the bight points the way.** A bight (a loop of rope)
stands proud of the knot, pointing the next direction on screen. A correct input pulls
it through, the knot loosens, and the next bight shows. A wrong input cinches it back
(the fumble noise is already in). A bight, not a tail: pulling a tail tightens a knot,
pulling a bight loosens it. Only `knot[0]` shows. Reading it puts the eyes on her ankle
while his threat is at the door, so untying costs attention as well as hidden hands.
Risk: the bight is small at over-the-shoulder distance. Fixes in order: oversize it with
a contrasting colour, let the Day 208 head-look lead the eye, nudge the camera toward the
ankle while she unties. Test: read the direction from a Game-view still in under 0.3 s.

**Decided Day 212: a screen glyph pinned to the knot, for the demo.** No ankle rope
exists yet, so a 3D bight would be a loop floating on bare ankles. It would also be small
at OTS distance. Instead: a rope-loop glyph (cream, dark outline, darker knot disc) drawn
at the knot's screen position. `CassieHandsDriver.TryKnotWorld` is the single source, so
the glyph and the IK hands share one point. Fixed size (7% of screen height), so hands and
knees never hide it. Only `knot[0]` shows. **Hit:** the loop pulls through its own way,
and the next one grows in (0.15 s). **Fumble:** it cinches, shrinking and flushing red
(0.22 s). Dimmed (0.45) while the hands are hidden and untie is available. Full strength
once they're out. The KNOT sequence line is debug-only (F1).
**Post-demo:** the same cue becomes a 3D bight on the real ankle rope.
- [ ] Read test: direction from a Game-view still in under 0.3 s.
- [ ] Does the glyph over her hands bother anyone? `knotCueStandOff` pushes it out.

**Bond look (Day 208).** Head eases to the bond (τ 0.08, ~0.25 s). The head's beat yaw
drops to ×0.3 while a bond is selected, so the head reads selection and the torso reads
the beat. Torso bias is a constant offset with the sway centred on it, so the beat event
doesn't move. Her ankles are tied together, so they're one **Ankles** bond with one look
(one knot, no side shift). Hands out with an ankle selected: head all the way down to the knot.
Hiding the hands lifts it. Defaults are unverified on this rig, so flip signs by eye.

**Bond selection (Day 208): relative, in screen space.** A flick moves the selection from
the current bond to the nearest bound bond that way *on screen*. Down from wrists is
ankles, up is elbows. Down from her knees is the rope below them, then her ankles (Day 267). Later, with each
ankle tied to its own chair leg, left and right step between them as the camera shows them. Each bond sits
at the midpoint of its anchor bones (default by limb, overridable per bond). Cone ±45°;
closest wins, alignment breaks near-ties. One flick, one step: holding doesn't repeat.
Nothing that way: stay put. A freed bond hands the selection to the nearest one still tied.
Why screen space: it never contradicts the picture, whatever the camera does.

**Elbows tied block untie (Day 208).** Elbows bound behind her = her hands can't reach the
knots in front. Escalation after the first catch: wrists, then elbows, then untie.

**Hands (Day 208): three states, three poses.** Mechanically the game draws hard lines
between bound, feigning and hands out, so the body has to as well.

| State | Arms | Reads as |
|---|---|---|
| Bound | Behind her back, wrists together, the grind | "Struggle" |
| Feigning | **Identical to bound**, plus the compliant dip. Player's tell: the slack wrist rope (with rope progress) | He can't tell |
| Hands out | Forward on the selected knot (`CassieHandsDriver`, two-bone IK). Each untie input draws rope out along the pressed direction, the bight's direction: **Every rope costs her** | "Exposed, working" |

Out in 0.25 s. Back in `handsBackTime` (0.4 s), which is the hide budget, so the picture
matches what he sees. Hands out with nothing untieable selected: hands in her lap. The
strike and a held item own the arms; the layer fades out for them. Knot = the bond's
anchor midpoint + `knotOffset` until the ropes carry it. IK runs in a post-apply pass on
`CassieRig` so it sees the torso lean. The ropes round her knees are bonds too (Day 267), and her hands go to the
knot you can see: **Every rope costs her**.

**Hiding them (Rara Day 266).** Jack: "we need to animate her hiding her hands. Right now they just snap
back there." From her lap, or holding the bottle, they did it in one frame. From her ankles they went
straight through the seat and her hips. Now her elbows go out, each hand goes round her side and in behind
her, and her right wrist lands first with the left one across it, while she sits up. It's still 0.4 s, and
it ends in exactly the pose she's in when they've never been out, so he still can't tell. Bringing them out
goes the same way round, in 0.25 s. The bottle goes round with her hand. With her chair on its side it's
the same move: her hands, elbows and lean go by her own up, not the room's.
- [ ] Set targets, pole, lean in VS_Demo by eye (Debug Force Reach holds the pose).
- [ ] Untested: can she reach her ankles seated without the arms locking straight? If not,
      more lean, then knot higher on the rope.

- [ ] Set the look values in VS_Demo (selection holds, use the debug scrub to freeze a frame).
- [ ] Clean day: does the bias or the head-look blur the beat? (Timing runs vs −100 ms.)

### Noise thresholds (Rara Day 206)

**`noisePerMiss` 0.15 → 0.08.** Under the Day 202 revision noise never catches her, it
only decides how often he looks. So the question is *which play earns a look.*

**The rule this sets: honest misses are quiet; rushing and mashing call him.** Decay is
0.1/s, which is 0.07 per 0.7 s beat. A 0.08 miss at tempo nearly decays out before the
next pull. Pulling faster than the beat, or mashing, outruns the decay.

Simulated (no spend, first crossing; `noisePerPull` 0.05, spam 0.25, decay 0.1):

| Play | 0.15 (old) | **0.08 (new)** |
|---|---|---|
| 2 off-beat pulls, 0.26 s apart | peak 0.27, no glance | peak 0.13, no glance |
| All misses, at tempo (1 / beat) | glance 1.4 s, inspect 4.2 s | **glance 16 s, never inspect** |
| Half misses, at tempo | glance 4.9 s | **never** |
| Rushing, 2 pulls / beat, all miss | glance 0.7 s | glance 1.8 s (~6 pulls), inspect 4.2 s |
| Mash (miss + spams, 0.15 s) | glance 2nd press | glance 2nd press, inspect 3rd–4th |
| Clean pulls at tempo | never | never |

**The old "two quick off-beat pulls" was already wrong.** It peaks at 0.27 under decay
0.1 (it took three). It was probably calibrated on an earlier decay.

**What it costs.** Day 200's best signal was "he reacts to how you play": heard vs
idle glances 1:7 clean, 13:2 sloppy. At 0.08 a sloppy player *at tempo* no longer
draws him. Only rushing and mashing do. If the cold test reads him as random again,
this is the first knob. The middle is 0.10–0.12.

**Open:**
- [ ] Feel check at 0.08 on a clean day: does a sloppy run still feel watched?
- [ ] Hops. `noisePerHop` 0.12: two quick hops peak at 0.21, three at ~0.30, right
      on the line. The old tooltip said two hops = call-out. Decide: 0.15 (two hops
      call him) or leave it (moving the chair is cheap).

### Guard watch states (Rara Day 211)

> Replaces "noise never catches her" (Day 202 rev). A same-day draft (mash in front of
> him = warning, then catch) was dropped: it didn't fit the fiction.

**Three states.**
1. **Not paying attention** (offstage, on his phone). Noise calls him. As now.
2. **Watching** (drawn in by noise, or a routine check-in). Mashing amuses him. He taunts
   ("Putting on a show? Nobody can hear you."), and lingers to enjoy it, which costs untie
   time but never catches her. On-beat pulls are just squirming. **Misses are a tell**:
   each miss in his sight builds suspicion, and a tool miss (sawing the table edge) builds
   a lot. Full suspicion = he checks.
3. **Checking her bonds.** He walks in and looks. **Evidence decides:** any bond past ~50%
   = light catch (`RegisterCatch(false)`). Otherwise "Still tight." and he cinches the bond
   he checked (small setback). That's pillar 1's re-secure.

Free hands seen while he's watching are still the instant, heavy catch.

**Built (Day 211, `day211-guard-suspicion`).** Values, all on `GuardController`:

| Field | Value | Reads as |
|---|---|---|
| `suspicionPerMiss` | 0.35 | 3 barehand misses in his sight = check |
| `suspicionPerToolMiss` | 0.7 | 2 missed saws, or 1 saw + 1 squirm |
| `suspicionTellAt` | 0.5 | "...Hm." once per visit: the warning |
| `checkEvidence` | 0.5 | any bond ≥ 50% = caught (light) |
| `checkDuration` | 1.2 s | he examines, at her side |
| `cinchSetback` | 0.15 | "Still tight." tugs the most loosened bond |
| `tauntCooldown` / `tauntLinger` / `maxLingerPerVisit` | 4 s / 2 s / 6 s | mashing keeps him watching |

- Suspicion resets every visit and after a clean check. Only pulls made while he's
  looking count (attention > 0). A freed bond counts as evidence (100%).
- Filled on the approach: he finishes walking up, then checks. From the door he takes the
  lean-in route; from inside the room he goes straight to her. (Day 266: filled in the doorway,
  he comes straight in and checks.)
- New state `Checking` (attention 1, no strike window). `BondStruggle.OnPullResolved`
  (Start / Hit / Miss / Spam, tool engaged) is what he reads.

**Open:**
- [ ] Play: does "...Hm." read as the warning? Is 3 misses too few for a sloppy player?
- [ ] Mashing never catches. Mashing is also loud, so offstage it still calls him in. Check
      that it doesn't feel like a free action in front of him.
- [ ] Hands hidden + wrists already free = evidence 100% on a check. Intended: feign only
      holds until he looks closely.

**Day 214: misses need him close.** A miss builds suspicion only within `missNoticeRange`
2.5 m of her (flat). From the door (~6 m) a miss looks like any other squirm; on the walk in
and at the lean-in (`leanInStandoff` 1 m) he can tell. Free hands and mashing still read from
the door. A stray bottle works the same way (`strayNoticeRange`, see Bottle vs. untie).
*Day 254: misses count at any range. Day 266: free hands read once he's in the picture.*

**Day 254 (Jack, Dec 19): pulls under his eye.** Recording the perfect-pull GIF, Cass
pulled a 10-Perfect streak while he leaned over her and was free seconds after he left.
That makes him too lax. An automatic catch on any seen pull is too harsh. The middle ground:
struggling in front of him is a risk, and the beat is how you manage it.

| Under his eye | Result |
|---|---|
| Perfect, within `missNoticeRange` | Covert: no suspicion, `coveredPerfectGain` 0.5 of its gain (she can't put her back into it). The streak still climbs. A shimmy, not a heave (Day 255, `CassieStruggleDriver`: one shoulder drops with a bit of torso twist, on the sway's side so a streak alternates shoulders; head holds still; she sits up while he's close: streak lean out, struggle lean cut 6 of 10 deg). |
| Great / Good, within range | `suspicionPerGreat` 0.12 / `suspicionPerGood` 0.15. About 7 Goods = a check. |
| Miss, any range | Her frustrated grunt; he hears it. `suspicionPerMiss` 0.35 → **0.5**: one = the tell line, two = a check. |
| Table edge, any press | ~~Caught, like the seen table bump.~~ Day 255 (Jack: "1-shots by enemies in games rarely feel good"): the first is a warning (`edgeWarningLine`, Jack's: "What are you up to?") and puts him at the tell. After `edgeWarnGrace` 1.5 s, the next one sends him in to check her bonds (`edgeCheckLine`, Jack's: "Where do you think you're going?"): caught if a bond is past `checkEvidence`, else the cinch duel. The warning lasts until his next check or catch, across visits. |

Offstage: `noisePerMiss` 0.08 → **0.25** (reverses Day 206). The grunt draws him: one on top
of steady pulling makes him call out; a second inside the alert window brings him in.
Because a check catches only a bond past `checkEvidence`, the risk grows with her progress:
early, a check costs a cinch; past half loose, it's a catch.

### The table edge is the shortcut (Rara Day 219–220)

**Day 219: cold playtests with M.** Run 1: out in ~1 min. He read the beat at once, and
the guard never mattered, because on-beat pulls never alert him; a good-rhythm run was
just pulling time. Tuned (values only): `gainPerPull` 0.08 → 0.05 (~20 good pulls per
bond, ~1.6× the work), `offstageRange` 8–16 → 6–12 s. Target: ~2 min for a player that
good, with at least 2 visits. Run 2: ~1:50, froze on every visit, 0 catches.

**Day 220 (Nov 14 design): make the edge matter.** At those values the wrists took
~17.5 s barehand vs ~7 s on the edge. Now barehand costs time and the edge is the
shortcut.

| Field | Value | Reads as |
|---|---|---|
| wrist `barehandGain` | 1 → **0.4** | barehand wrists are slow |
| `envToolMult` (new) | **1.75** | the table edge; held blades keep `bladeMult` 2.5 |
| result, 0.8 accuracy | ~44 s barehand vs ~10 s on the edge | was ~17.5 s vs ~7 s |
| elbows `envToolsReach` | on | the edge saws the elbows too, at 1.75 |
| elbows `barehandGain` | 1 (unchanged) | |

Same in VS_Demo and the code defaults.

**Making the edge readable.**
- **Sound.** `edgeHitClip` plays instead of the leather creak on a good pull at the edge.
  Placeholder: ripBedsheet.wav (0.4 s tear) until a real rasp.
- ~~**Bond bar.** Each pull shed a piece of it; the edge shed a bigger one.~~ Gone Day 266: Jack's happy
  with "the way progress is shown on the bonds themselves". An edge pull loosens the rope on her about
  four times as much as a barehand one, and it sounds different.
- **Cassie hints** (`EdgeHintMutters`, lines by Jack). After 8 good barehand wrist pulls:
  "There's gotta be something around here I can use to cut these ropes." Inside the edge's
  reach with wrists bound: "The table edge..." On her first good pull against it: "Yes!"
  (Day 266), because with the bar gone something has to say that this is the better way.
  Background mutters, once each, never with him in the room. The first waits until he's out
  in the hall, and isn't needed once she's seen the edge. Neither hint is once she's used it.
- **The cost.** A missed saw in his sight is `suspicionPerToolMiss` 0.7 (Day 211): the
  edge is fast, and loud with him watching.

**Scissors on the ankles: a snip, not a beat.** Free hands holding a cutting tool on an
untieable bond = a cut. Her hands come out to the knot like untying (`CanCut`). Each press
is one snip, at most one per 0.5 s, 20% of the bond (tightness divides it). No bout, no
sway, no timing grade; small noise. Each good cut is one stroke of her right hand, and her left one holds the rope (Day 267).
`snipClip` falls back to the edge hit. Wrists while bound keep the rhythm path.

**Demo pass test:** a cold player uses the table edge without being told.

**Open:**
- [ ] Cold tester: do they use the edge unprompted? Do the hint mutters land? Does the
      snip read?
- [ ] Real rasp and snip clips (`edgeHitClip` / `snipClip` slots, no code).
- [ ] Clean day: feel check of edge timing, barehand vs edge.
- [ ] Post-demo: elbows barehand (1) is now faster than wrists barehand (0.4).
- [~] Post-demo: perfect-pull feedback. **Day 237 (slice A, code):** tiers Good 0.6–0.85 ×0.6 ·
      Great 0.85–0.93 ×0.8 · Perfect ≥ 0.93 ×1.2 (2× Good), replacing the straight accuracy
      line. Streak: +0.25 per consecutive Perfect after the first, cap ×2; any non-Perfect pull
      or a new bout resets it. `perfectClip` (empty = normal hit) and `OnPerfectPull(streak)`
      for her reaction. Still open: assign the clip, her reaction (breath / smirk), the
      flash. Pacing: at ~56% Perfect, escapes run roughly 30% faster than before; tune by feel.

---

## Character

**Cassie** — the detective. Low-poly, cel-shaded, defined face. Animate for personality: frustrated squirming, exasperated head shakes, smug grin when she figures something out.

**Canonical design is locked and lives in `cassie-modeling-brief.md`.** Summary only, and if this summary and the brief ever disagree, the brief wins:

- **Hair:** auburn-red, high ponytail, slightly loose and tousled, face-framing strands at the temples, small gold hair tie.
- **Face:** defined, light freckles, full lips, arched brows, hazel-green eyes. Resting expression reads dry and unimpressed — never afraid.
- **Top:** forest green (was cream until Rara Day 265) ribbed cropped long-sleeve, high mock/funnel neck.
- **Trousers:** ultra high-waisted brown/camel, pleated, waistband above the navel. Beltless contoured waistband, no belt loops.
- **Midriff:** narrow strip only. **Jewellery:** small gold hoops.
- Height 1.68 m, 7.5 heads — half a head shorter than the guard.

The trench-coat/rumpled-suit description in earlier drafts is dead. Superseded Rara Day 118.

**The governing test, everywhere:** *capable, not helpless.* Peril is the cover promise; competence is the payoff. Both, simultaneously, never one at the expense of the other. She escapes on her own competence, every time, with no rescuer.

**Voice / Muttering:** Cassie thinks aloud. This serves three purposes:
1. **Personality** — "Tied to a chair. Again. Wonderful."
2. **Hints** — "That drawer's half open... if I could reach it." (Contextual, triggers after idle time or failed attempts)
3. **Tonal escalation** — Early levels: calm, annoyed. Mid levels: nervous, talking faster. Late levels: panicked one-liners. "A bomb. Of course there's a bomb."

Keep lines short. 5–10 words max. No voice acting needed for v0. Mutters are self-dismissing bubbles with a character-by-character reveal (Day 210). Voice can be added later.

---

## Level Structure (12 Levels)

### Act 1 — Noir (Levels 1–5)
**Setting:** Grounded, gritty. Back rooms, storage units, a parked van, a basement office.
**Tension:** None. Pure puzzle solving. Take your time.
**Restraints:** Chair (L1–3), floor (L4), cuffed to pipe (L5).
**Detective mood:** Annoyed, confident. "Not my first time."

- **L1 — The Back Room:** Tied to a wooden chair. Room has a nail sticking out of the wall. Move to the wall, Struggle against the nail to cut rope. (Tutorial: Struggle + Move. The nail is an environmental tool — Struggle gates on being adjacent to it.)
- **L2 — The Storage Unit:** Chair again. A shelf nearby has a box cutter on the edge. Move to the shelf, bump it to knock the cutter down, Pick Up, Struggle to cut free. (Tutorial: Pick Up — tools must be acquired before Struggle works.)
- **L3 — The Office:** Chair, hands behind back. Desk nearby has a drawer slightly ajar with scissors inside. Move to desk, bump it to jostle the drawer open, Pick Up scissors, Struggle with scissors to cut through rope. (Tutorial: tools have different speeds — scissors are faster than the L1 nail or L2 cutter.)
- **L4 — The Van:** Duct-taped on the floor of a van, starting prone (face-down). Bonds are unbreakable bare-handed (no tools in scene). The only escape is to kick the back doors open. The detective must **flip to supine** (face-up) before kicks will land — prone kicks are suppressed (thud, no progress) since the legs can't deliver force face-down. Movement to the door is flexible: inch while prone, or flip first and scoot while supine. Once at the door in supine posture, Kick repeatedly. Floor-bound kicks are reduced force, so this takes ~6 reps. The sixth bursts the door open. (Tutorial: Kick verb. Tutorial: *posture* gates verb effectiveness — same "you tried" suppression pattern as barehand Struggle, but here the gate is body state rather than tool possession.)
- **L5 — The Basement:** Cuffed to a radiator pipe. Reach radius is limited. Must use objects within range creatively. First real multi-step puzzle combining Struggle, Move, and Pick Up.

### Act 2 — Thriller (Levels 6–10)
**Setting:** Escalating. A hotel room, a shipping container, a penthouse, a warehouse with catwalks.
**Tension:** Soft timers. Guards checking in on a schedule. You hear footsteps. A door opening down the hall. A voice saying "I'll be back in five minutes."
**Restraints:** Mix of all types, more complex setups (chair + handcuffs, floor + locked room).
**Detective mood:** Nervous, improvising. "Okay. Okay okay okay. Think."

- Puzzles require 4–6 steps
- Introduce guards as environmental obstacles (time your escape around their patrols, avoid detection)
- One level where you're restrained in a new way mid-level (freed from chair but room locks down)
- **Introduce Feign** in one Act 2 level: player frees themselves, hears a guard approaching, must Feign to avoid detection. Guard passes, scene continues. Plants the seed for the finale — Feign and Kick are introduced separately in Act 1 and Act 2 so the finale's combination of them lands.
- **At least one Kick puzzle that isn't a door:** e.g. floor-restrained, the only tool is on a high shelf. Kick the shelf to knock it down, then Pick Up. Demonstrates that Kick is a verb with general utility, not a one-trick L4 mechanic.
- At least one "aha moment" where a verb does something unexpected

**Pacing principle:** The antagonist guard is *unseen* in L6 — a voice and footsteps offstage — and only becomes *physically present* in L7/L8. Letting the guard be a threat-as-sound for a full level before becoming a body in the room is the thriller pacing that makes the Feign debut land harder when it arrives.

- **L6 — The Hotel Room** *(threshold into Act 2)*: A cheap hotel room with noir trappings. Cassie is tied to a wooden chair, hands behind back. The detective must escape before the guard returns — but he's never seen in this level. Offstage audio + mutter triggers convey his proximity (footsteps in hall, voice down the corridor, key in lock). Solve path: bump nightstand to knock a tool to the floor → **tip the chair** (debut mechanic) to bring hands within reach → Pick Up tool → Move while tipped → Struggle with tool to cut chair bonds → exit (likely bathroom, away from approaching guard). **Failure loop:** if the timer expires before escape, cut to black + offstage guard mutter (per-character speaker styling debuts here) → fade in with Cassie re-bound, **elbow bond added** (visible second bond), tool returned to start. Second attempt has degraded mechanics — chair-tipping range shorter, Move slower, Struggle harder — but the solve path remains the same, just worse. After second failure: true game over, level restart. **First level with a real fail state.** Tutorials: soft timer, chair-tipping mechanic, failure has consequence, the enemy adapts to your progress. Infrastructure built: runtime bond-state change on `RestraintBase`, per-character mutter styling, game-over flow. **L6-exclusive in v0:** rocking input (Shift+A/D) and chair-tip → floor handoff are gated behind ChairRestraint.rockingEnabled (default false); only L6's chair instance flips it true and wires floorRestraintOnBreak. L1–L3 chairs cannot tip. The stand-up verb (the floor → chair recovery counterpart) is L7's spotlight mechanic and is not in v0.

  **L6 mutter chain (Day 37 design):** L6 has more to teach than any prior level — soft timer, rocking input, tipping consequences, bump-to-jostle (familiar from Act 1), failure-loop semantics, and the per-character mutter styling debut. The chain mirrors L1's three-beat shape (entry → failure-of-obvious → proximity-to-affordance) and adds three L6-specific beats. All Cassie mutters use her established styling; the guard's mutters use the new per-character styling.

  | # | Trigger | Speaker | Content |
  |---|---------|---------|---------|
  | 1 | Level start | Cassie | "Hotel room. Cheap one. ...he'll be back. Find something sharp, get out." |
  | 2 | After 5 barehand struggles, fire-once | Cassie | "Tight. Tighter than usual. ...not getting out of this without help." |
  | 3 | MutterTrigger near nightstand, fire-once | Cassie | "That nightstand. Something in the drawer?" |
  | 4 | After tool falls from drawer, fire-once | Cassie | "There. ...can't reach it like this." |
  | 5 | Timer at ~50% AND player has not tipped yet | Guard (offstage) | "I'll check on her in a minute. She's a little tied up right now." |
  | 6a | Failure-loop entry, during cut-to-black | Guard (offstage) | "That ought to hold you." |
  | 6b | Failure-loop entry, on fade-in | Cassie | "My ELBOWS? Really? Good thing I stretched." |

  **Design notes:**
  - Beat 1 establishes location (per-character styling needs the player to feel where they are), timer pressure ("he'll be back"), and the goal in Cassie-words ("something sharp" — deliberate echo of the L1 entry, same detective).
  - Beat 2 punishes Space-mashing diegetically, same shape as L1's "I'm tied too tight. Think, Cass..." beat. "Tighter than usual" seeds the failure-loop concept and is a deliberate continuity hook — Acts 2-3 can echo or contradict.
  - Beat 3 names the affordance (nightstand) without prescribing action. Question form implies exploration not direction.
  - Beat 4 is the rocking-verb teaching beat. Per the Day 37 diegetic-teaching decision, the mutter does NOT explain rhythm or name the input — it states the problem ("can't reach it like this") and trusts the ControlHintsPanel + physics to teach the verb. Rocking input is gradient (rhythm-builds-amplitude), so the player needs the panel-and-experimentation loop, not a verbalized tutorial.
  - Beat 5 is the offstage-guard pressure beat. Per-character styling debut. The pun ("a little tied up") characterizes the guard as pleased-with-himself henchman, not as a serious antagonist — sets up his comeuppance as satisfying. The not-yet-tipped gate avoids spamming pressure on a player who's already mid-solve.
  - Beat 6 is the failure-loop entry, two-beat. Per design, the guard's "That ought to hold you" is the audio you hear *during* the cut-to-black — the line IS the re-binding from Cassie's POV. The fade-in reveals what he did to her. Cassie's reaction is the player's discovery too. Her indignant tone ("My ELBOWS? Really?") keeps swagger on second attempt — failure offends her, doesn't dim her. Critical for player motivation: a despondent Cassie on the second attempt risks "this is unwinnable" reads.

  **Infrastructure prerequisites (must build before L6 mutters land):**
  - **Per-character speaker styling** in MutterSystem. Guard needs distinct grunt pool and text styling from Cassie. Already on the L6 infrastructure list above.
  - **Mutter queue.** Beat 6 fires two mutters back-to-back (guard, then Cassie); the current MutterSystem drops the second on active-mutter Play(). Already flagged in ideas.md as "reconsider once a level wants two mutters back-to-back" — L6 is that level. Pair the queue build with per-character styling.
  - **Mutter emphasis support.** Beat 6b uses "ELBOWS" in caps for emphasis. Either mutter rendering supports this directly, OR the per-word grunt cadence handles it via word-spacing, OR we strip the caps for v0 and accept the line plays flat. Lowest priority of the three; revisit during L6 implementation.

  **Scene-design constraint from Beat 4:** the tool's landing position after the nightstand bump must be visible from chair-height — Cassie shouldn't react to something she can't see. Verify when L6 is blocked out. If the tool lands out of line-of-sight (under nightstand, behind chair), Beat 4 needs to fire on tool *audible* (drawer rattle + thud) rather than visible.

  **✓ Resolved Day 233: option 2. The demo room is L7.** See the decision below the
  options.

  **L6 design vs. the vertical slice beat — recorded Rara Day 122.** The VS
  beat built in `VS_Turnaround.unity` runs *struggle → free → pick up → conceal →
  check-in → strike → KO*, with a bottle and a guard who is physically present and
  gets hit. The L6 design above has no bottle, no strike, no KO, and rests on a
  **pacing principle that the L6 guard is never seen** — he becomes a body in the
  room in L7, and Feign debuts there so the finale lands.

  Both cannot be L6. Three ways out, in rough order of cheapness:

  1. **The clip is a showcase, not L6 gameplay.** The launch plan already says the
     September scope is a 48-second clip and explicitly not a playable build. The
     beat can be staged in the L6 *set* without being the L6 *level*. Costs nothing
     today; costs honesty on the Patreon page, which should not claim the clip is
     gameplay if it isn't.
  2. **Move the beat to L7** and dress L7's set instead. Preserves the pacing
     principle intact. Expensive — L7 is TBD and undesigned, and the whole
     September schedule is built on L6.
  3. **Rewrite L6** to include the visible guard and the strike. Cheapest for the
     clip, but it spends the unseen-guard pacing beat and pulls Feign's setup
     forward, which weakens the L12 payoff the whole three-act structure is aimed at.

  *History (Day 205):* it drifted. VS_Demo got a visible guard, a bottle strike and
  the BondStruggle loop, and shipped as the free demo on Nov 21, staged on the L6
  hotel set. The decision waited until after the demo.

  **Decision (Rara Day 233): the demo room is L7, not L6.** Option 2 turned cheap:
  the L7 spec below (visible guard, Feign debut, re-tie on a catch, same hotel
  setting) is what VS_Demo already plays as. Hidden hands = feign (Day 201), and a
  catch ties on elbows and tightens.
  - **L6 keeps its spec above:** unseen guard, offstage audio, soft timer, tool and
    chair tip. It's the setup level, still unbuilt. The pacing principle stands:
    he's a sound before he's a body.
  - **The next slice (A perfect pulls + B cinch duel) deepens L7.**
  - **Open, not blocking:** (1) The bottle strike is in L7 now, so L12's
    feign-and-kick has to land bigger than it. (2) The stand-up verb was pencilled
    as L7's spotlight mechanic, so it moves later or joins L7.

- **L7 — The Hotel Room, guard in the room** *(Feign debut, visible guard; built as VS_Demo, the Nov 21 free demo; decided Day 233)*: Continuation of L6's hotel/thriller setting. The offstage guard from L6 becomes physical — visible model, line-of-sight or proximity awareness, investigation behavior. Cassie escapes initial restraint, hears the guard approaching, must **Feign** (debut) to avoid detection: re-pose into bound posture, drift threshold determines whether guard is fooled or escalates to re-restraint. Pays off the offstage threat seeded in L6. Builds: guard AI, Feign verb + drift/detection mechanic, visible guard model + animations.
  **Slice 2 (Day 248–254):** the room becomes a puzzle. The lamp is her one big bait: bump the table (3 hops) to walk it off the open edge, and the crash brings him. The glass is her blade, reached by **tipping the chair** (it stays whole; she lies on her side, still tied). He finds her down ("Going somewhere?"), hauls her upright, checks, then the cinch duel. The glass stays on the floor until he sweeps it (below). See `game-dev-plan.md` Next.
  **Room pass 1 (Day 255): her body is chair-sized.** Her physics box was a 1 m cube (the guard read as a forcefield, she couldn't get flush to the table, and the tipped chair floated). In VS_Demo it is now 0.5 wide × 1 high × 0.6 deep, centre 5 cm forward for her knees (a scene override; Levels 1–6 keep the cube). The code reads the box instead of assuming the cube: wiggle and lay-down overlap checks, lay-down height, the tip markers 1 cm outside its sides. `tipOverAngle` 45° lowers her centre of mass so she still goes over at the lean the rock was tuned on (a 0.5 m box alone goes at ~27°). First play (Jack): the forcefield is gone, but turn-hops spun ~90° and tips were too forceful (the narrow box has a third of the cube's turning inertia, and a lower centre of mass halves the energy a tip takes). Fix: `keepCubeInertia` pins the cube's inertia; the rock impulses scale ×0.7 (`rockAngularImpulse` 0.4 → 0.28, `rockLateralImpulse` 1.5 → 1.05) so a tip takes the same pumping.
  **Room pass 2 (Day 256): the table has legs.** It was a solid 1 m block sunk into the floor, so a tip beside it hit a wall. Now: a 5 cm tabletop (the Table's own collider, so the lamp walk and the bump work as before; top still at 0.77 m) on four 6 cm legs, one of them the TableEdge post. Upright she's taller than the gap and still bumps the top; tipped she's 0.5 m and can lie half under it. When the guard hauls her up from under it, `Upright` slides her out past the nearest edge of the top first (`PushClear` / `SideEscape`; his own collider is ignored).
  **Room fixes (Day 256, Jack).** Lowering her centre of mass to keep the cube's 45° lean was wrong: it's instantly noticeable and breaks the player's sense of physics (bottom-heavy, she eased over instead of crashing). It's back at the middle of her box (`centreOfMassHeight` 0 = 0.5 m; she goes over at ~27°), and the rock is tuned instead: Jack's values `rockLateralImpulse` 0.6, `rockAngularImpulse` 0.1. Rule: tune the input, not the body. Also fixed: after a haul-up she couldn't lean or turn (Unity doesn't restore a custom inertia when FreezeAll comes off), so `Upright` re-applies her body.
  **Room pass 3 (Day 258, Jack): a warehouse office.** The old room was 8×12 m with the play in a 3 m patch and an off-kilter table that dropped glass into corners. Now a 5×8 m night-shift office in a warehouse, laid out like a real lived-in room, everything squared to the walls: work on the west wall (foreman's desk, drawer facing the room, filing cabinets), break on the east (counter, coffee maker, microwave, mini-fridge, the card table with a green felt top and two chairs; hers is the missing third), rest on the south (couch, space heater, a steel shelf of zip ties, tape and rope). The lamp is on the card table because the overhead tube is dead. The table sits against the east wall, so its open side is the room and the lamp only falls into open floor. Distances from her start match the old room (table about 1 m, desk drawer about 2 m); the fixed camera is re-centred on the room so the desk and the table both frame. The guard's walk from offstage to the door keeps its old length. Storytelling: a MISSING flyer of a college girl (distinctly not Cassie) lies on the card table; the face is a placeholder silhouette until Jack supplies one. Show, don't tell.
  **The glass sweep (Day 263, Jack's calls; reworked Day 266).** The glass is on a clock. When the guard has seen it he grumbles off for a broom (the line shrinks to nothing as he walks off screen: that's her warning). He's gone looking for it for 10 to 16 seconds (`broomHunt`), and once the door has shut behind him he's out of earshot: his steps fade away down the hall, and nothing she does brings him back. That's when she can go over, the loudest thing she does. From the door shutting to him seeing her it's 21 to 27 seconds, and his steps coming back are her warning. Go over while the door's still open and he hears it and turns round. Next visit he sweeps it all up, piece by piece, with his eyes on the floor: he hears a miss and a loud noise makes him look up, but he doesn't watch her hands. Swept glass is gone for good. If he finds her tipped over in it he hauls her up and leaves the glass where it is. After the usual check and duel he sweeps it, if he has the broom with him, or goes off for one. If he sees her take a piece he realises what she's trying to do: he hauls her up, takes that one and all the rest, and it goes on to the usual cinch duel, not a catch. A piece she took while he wasn't looking, she keeps. Knobs are on the GuardController (when and what) and the GuardBroom on the Guard (how he moves).
  *Why it changed (Day 266, Jack):* "It feels like the lamp shards are almost impossible to make use of." Going over brought him back, so he saw her 3.8 seconds after she landed, and he cleared all the glass as he hauled her up. A longer trip for the broom couldn't fix that on its own. He had to be out of earshot too, and leave the glass alone.

### Act 3 — Showpiece + Finale (Levels 11–12)
**Setting:** Confined and personal. The villain's study (L11), then a wider room in the same building (L12). Bookshelves, a desk, framed degrees on the wall, a humidor — the *person* responsible is finally implied by the space, not just by goons offstage. No environmental hazard systems (no rising water, no electrified floors, no tilting rooms, no conveyor belts, no laser grids — all cut from scope).
**Tension:** Showpiece-puzzle difficulty in L11; hard timer in L12 (the bomb).
**Restraints:** Layered/showpiece restraint in L11, designed to exercise the full verb vocabulary in sequence. L12 returns to a familiar restraint type to keep the finale's cognitive load on the *Feign* payoff, not on a new puzzle to learn.
**Detective mood:** Out of depth but quipping. The escalation from Act 2 is *stakes*, not *setting* — the world is the same Acts 1–2 world, but the consequences have gone external.

- Puzzles in L11 require 6–10 steps and exercise every verb in sequence — the hardest puzzle in the game, but a *puzzle*, not a hazard-management scenario
- L12 trades puzzle depth for tension: the restraint is solvable in 3–5 steps, but a hard timer + the Feign phase shift create the climactic pressure

- **L11 — The Villain's Study (Showpiece Restraint).** Cassie is finally face-to-face with the antagonist — offscreen-but-present: in another room, on a TV monitor, walking past the door while making tea. The threat is no longer "the goons will come back" but "the person who has been doing this all along is twenty feet away." She's in a layered restraint: multiple bonds, multiple steps to undo, each step a callback to a verb or tool from Acts 1–2. No hard timer, no environmental hazard — *the puzzle is the threat*. The hardest design challenge in the game; the most satisfying solve when it lands.

- **L12 — The Finale: Turn the Tables.** A bomb in the room. Hard timer, visible countdown. The most complex room. Multiple phases. Uses every restraint type and verb in sequence. The detective escapes a final, layered restraint — and just as the last bond falls, footsteps approach. Phase shift: the player must **Feign** before the guard enters, holding still while he saunters in to gloat over his apparently helpless captive. With Feign active, only Kick is available — and only when the guard is in range. Time the kick: too early, he's out of range and it thuds harmlessly; correctly timed, the detective kicks him, takes his keys (Pick Up), and walks out the door. Satisfying payoff that recontextualizes every verb the player has learned — Move becomes stillness, Struggle becomes patience, Pick Up becomes the keys, Kick becomes the strike. The bomb provides hard-timer tension without volcano-lair scaffolding.

**Why Act 3 was cut from 5 levels to 2 (scope decision, Day 40):** The original Act 3 ("Absurd") was a tonal pivot to James Bond — volcano lair, underwater base, rising water, electrified floors, conveyor belts, laser grids. Three problems: (1) the grounded "Cassie in real rooms" premise is the *interesting* thing about Rara, and a spy-pastiche pivot risked reading as the dev getting bored of his own premise; (2) every Act 3 level as originally written was 2–3× the build cost of an Act 1 level due to new environmental hazard systems; (3) the *threat escalation* (from "you'll get caught again" to "people will die") is a real escalation that doesn't require a vibe shift to land — externalizing the stakes via the bomb does the work that "the room is filling with water" was reaching for. Cutting Act 3 to two levels preserves the Feign payoff and the "uses every verb" finale, saves three levels of design/build/polish, and lets Act 2's visual identity extend into Act 3.

---

## Art Direction

### Environments
- Clean low-poly geometry, flat-shaded materials, no complex textures
- Each room has a distinct color accent (Act 1: muted greens/browns; Act 2: blues/grays; Act 3: Act 2's palette extended darker — the same world, just the lights are lower and the walls are closing in)
- Lighting tells the story: dim and moody early, harsh fluorescent mid, dramatic colored lighting late
- Interactive objects are visually distinct — slight glow, brighter color, or subtle animation (a drawer slightly ajar, a blade catching the light, a rope fraying)

### Character
- Low-poly, cel-shaded. Head is large relative to the body, so the face gets **fewer, larger, simpler** features than a realistic reference would suggest
- Silhouette read order: V-to-waist taper → visible neck → hip flare → ponytail mass → slim tapered limbs
- Second test, always paired with *capable, not helpless*: **the anti-guard.** Where he is a bald slab — broad, heavy, planted — she is slim, tapered, mobile, poised. Drop the two silhouettes side by side; if the reads are close, the pass failed
- Needs idle animations per restraint type (squirming in chair, struggling on floor, swinging while hanging)
- Needs a kick animation per kick-capable restraint (free-leg side kick, floor-bound mule kick, hanging swing-kick)
- Satisfying "freed" animation when you escape

### Props — locked dimensions

Dimensions that other geometry depends on. Locked means a change here breaks something downstream, so change it deliberately.

**Bottle — neck outer diameter ≤ 21 mm.** *(Locked Rara Day 122.)*

Derived from the hand, not chosen for the bottle. Cassie's grip tunnel — the clear gap between palm surface and nearest fingertip — measures 21.2 mm, and the hard ceiling for her finger section is about 23.5 mm, reachable only at a dead-straight 90° plate with no visible curl. She has no finger bones; the grip is modelled geometry in a fixed pose and cannot open wider at runtime.

Build to 21 and keep the margin. **Only the neck is constrained** — she grips the neck and swings the body.

Suggested full prop: **21 mm neck, 55–60 mm body, 260–280 mm tall.** That is wine/spirits proportion rather than beer — a slimmer neck on a full body. Reads more noir, gives the shard burst more mass to throw, and lands at roughly 1.7× her hand length, which is what a real bottle-to-hand ratio looks like.

If the bottle is ever specced wider: lengthen the finger section (changes hand length, currently on spec), shrink the bottle, or accept the fingers sinking into it and rely on camera distance. The third is probably survivable at L6 distance, but it should be a decision rather than a discovery while framing shot 5.

### UI
- Minimal HUD. *(Verb selection bar cut: verbs map to inputs directly; the control hints panel shows verb + key.)*
- Room number / act shown briefly on level start
- Timer (when present) integrated into the world if possible (a clock on the wall, a bomb display, water level rising) — not a floating UI bar
- Mutters: self-dismissing bubbles, character-by-character reveal (Day 210)
- Pause menu, level select, settings — clean and simple

---

## Audio Direction

### SFX (Priority — get these in early)
- Struggle: rope creaking, chain rattling, tape stretching, wood straining
- Move: chair legs scraping, body dragging, hopping thuds
- Pick Up: object grab, metallic clink, sliding
- Kick: per-target thuds (door=hollow boom, wall=dull thud, shelf=rattling clatter, guard=meaty hit)
- Success: rope snap, cuff click open, satisfying "free" sound
- Failure: guard alert sound, buzzer, ominous door opening
- Timer: ticking, beeping (escalates as time runs out)

### Music
- Act 1: Low-key jazz or noir ambient. Calm, moody.
- Act 2: Tension building. Pulsing, minimal. Heartbeat-like.
- Act 3: Act 2's track intensified — the same instrumentation, faster, with the bomb-timer's tick layered in. Reinforces "same world, higher stakes."
- Can be 2 tracks total (Act 1 + Act 2/3 shared with an intensification pass). Source from free libraries or commission later.

---

## Technical Architecture (Unity)

### Scene Structure
- `MainMenu` — Title screen, level select, credits button
- `Level_XX` — One scene per level (12 levels) or dynamic loading from level data
- `Credits` — Simple scroll

### Key Scripts
- `PlayerController` — Input routing, verb dispatch (Struggle, Pick Up, Kick), interaction raycasting. Movement is delegated to the active restraint.
- `RestraintBase` — Abstract base for restraints. Defines movement input handling, struggle/kick modifiers, struggle gating. Concrete: `ChairRestraint`, `FloorRestraint`, `CuffedRestraint`, `HangingRestraint`, future `HogtiedRestraint`.
- `BondStruggle` — Per-limb bonds with the rhythm struggle, untie, hide and catches (opt-in per level, VS_Demo). Legacy `Bond` (per-restraint, tool-gated) still runs where `BondStruggle` isn't on the player.
- `InteractableBase` — Base for all interactive objects.
- `Pickupable` — Items the Pick Up verb consumes. Carry tool type.
- `Kickable` — Abstract base for things the Kick verb targets. Concrete: `KickableDoor` (L4), `KickableShelf` (Act 2 puzzle), `KickableGuard` (finale).
- `EnvironmentalTool` — Stationary tools that modify Struggle (the wall nail, the radiator edge).
- `GuardController` — Watch states, check-ins and catches (VS_Demo; `StrikeableGuard` takes the bottle strike). Patrol for Act 2–3 is not built.
- `TimerSystem` — Soft and hard timers, failure state.
- `MutterSystem` — Triggers character lines based on context (idle, hint, success, failure).
- `LevelManager` — Scene loading, progression, completion.
- `AudioManager` — SFX and music singleton.
- `UIManager` — Verb HUD, mutter text, menus, timer display.

### Data
- Level completion and best times stored in PlayerPrefs
- Restraint type configs as ScriptableObjects
- Mutter lines as ScriptableObjects (tagged by context: idle, hint, success, act)
- Puzzle step sequences defined per-level (ScriptableObject or serialized in-scene)

---

## Repo Structure
```
rara-v0/
├── Assets/
│   ├── Scripts/
│   │   ├── Player/
│   │   │   ├── PlayerController.cs
│   │   │   ├── RestraintBase.cs
│   │   │   ├── ChairRestraint.cs
│   │   │   ├── FloorRestraint.cs
│   │   │   └── ...
│   │   ├── Verbs/
│   │   │   ├── Bond.cs
│   │   │   ├── Pickupable.cs
│   │   │   └── Kickable.cs
│   │   ├── Puzzle/
│   │   │   ├── InteractableBase.cs
│   │   │   ├── KickableDoor.cs
│   │   │   ├── KickableShelf.cs
│   │   │   └── EnvironmentalTool.cs
│   │   ├── AI/
│   │   │   └── GuardAI.cs
│   │   ├── Systems/
│   │   │   ├── TimerSystem.cs
│   │   │   └── MutterSystem.cs
│   │   ├── Managers/
│   │   │   ├── LevelManager.cs
│   │   │   ├── AudioManager.cs
│   │   │   └── UIManager.cs
│   │   └── UI/
│   ├── Prefabs/
│   ├── Scenes/
│   ├── Art/
│   ├── Audio/
│   ├── ScriptableObjects/
│   └── Resources/
├── Packages/
├── ProjectSettings/
├── .gitignore
├── .gitattributes
├── rara-v0-gdd.md
└── README.md
```

---

## Milestone Schedule (~60 days) — **SUPERSEDED, kept as a build record**

> This schedule assumed a small complete game shipped to itch.io in 13 weeks. Rara
> is a 12-level three-act game and will take years, not weeks; every milestone below
> was measuring the wrong thing. **`game-dev-plan.md` is the live schedule.**
>
> Kept because the ticked boxes are an accurate record of what actually exists in
> the project. Do not plan against the unticked ones — plan against the vertical
> slice.

### Weeks 1–2 (Days 1–14): Foundation
- [x] Repo setup, Unity project, folder structure
- [x] PlayerController: chair-based movement (hop, scoot, tip)
- [x] Verb system: Struggle, Pick Up, with context-sensitive interact
- [x] One interactable object (rope on nail — cut free with Struggle)
- [x] Level 1 fully playable with placeholder art (Unity primitives)
- [x] Basic mutter system (text popup near character) — partial (worldspace bond meter scaffolding)

### Weeks 3–4 (Days 15–28): Core Systems
- [x] Second restraint type (floor) with different movement
- [x] Pick Up verb functional (tool-modified Struggle)
- [x] Kick verb introduced (L4 implementation)
- [ ] Levels 1–5 playable (Act 1 complete)
- [ ] Level progression (complete room → load next)
- [ ] Core SFX (struggle, move, pick up, kick, success, failure)
- [ ] Placeholder character model (can be Unity primitive humanoid or free asset)

### Weeks 5–6 (Days 29–42): Content + Polish
- [ ] Third restraint type (cuffed to fixture)
- [ ] Guard AI for Act 2 (simple patrol, alert state)
- [ ] Soft timer system
- [ ] Levels 6–10 designed and playable (Act 2 complete) — includes a non-door Kickable puzzle
- [ ] Visual polish: materials, lighting, color per room
- [ ] Level select screen
- [ ] Playtest #1

### Weeks 7–8 (Days 43–56): Final Act + Ship Prep
- [ ] Fourth restraint type (hanging)
- [ ] Hard timer system
- [ ] Levels 11–12 designed and playable (Act 3 complete)
- [ ] Title screen, credits
- [ ] Music integrated (1 track per act)
- [ ] Mutter lines written and implemented for all levels
- [ ] Playtest #2 and #3
- [ ] Bug fixing

### Week 9 (Days 57–63): Ship It
- [ ] Final bug pass and polish
- [ ] PC build
- [ ] itch.io page: screenshots, description, tags
- [ ] Upload and publish
- [ ] Share in 2–3 communities (Reddit, Discord, itch.io)

---

## Future Ideas (DO NOT BUILD THESE NOW)
- Additional level packs / "cases"
- Voice acting for mutter lines
- Star rating per level (time-based, move-count-based)
- Alternate solutions leaderboard
- Mobile port (touch controls for verb selection)
- Cosmetic unlocks (different detective outfits)
- Level editor / community levels
- Overarching story connecting all rooms (who keeps capturing this detective?)
- Co-op mode (two detectives in connected rooms, must communicate)
- Chair tipping as a restraint state transition — struggling too hard or physics collisions tip the chair, moving player from "chair" to "floor" restraint mid-level
- Body-Part Bonds — bonds scoped per limb (wrists, ankles, elbows) instead of package-deal restraints. Would let "legs free" emerge naturally from bond state instead of being a per-restraint configuration. **→ Promoted Day 202: `BondStruggle` bonds are wrists, L/R ankle, elbows.**
- Hands-behind as Pick Up range modifier — pickup cone limited to behind the player; combos with chair-tipping for emergent puzzle solutions.
- Stealth-between-escapes — guard AI segments where capture transitions to a new escape state instead of game over. Probably v1.0 or sequel. **→ Promoted: Loop-Refine pillars 1–2 (captor AI, free state). In progress; post-demo.**
- Double-cuffed escape — wrists AND elbows cuffed; freeing wrists from a pole still leaves elbows bound.
- **Struggle as a real mechanical verb (v1).** v0's choice to make barehand Struggle do nothing is correct given the current Space-spam implementation — but it tacitly admits Struggle has no mechanical body to it. A previous prototype involved feeling around for "sweet spots" on dual thumbsticks and rubbing across both simultaneously to work bonds loose. A fleshed-out Struggle of that kind could re-justify universal barehand struggle as a meaningful verb in its own right — and would change the puzzle grammar significantly (bonds become a real time/effort cost rather than a tool-presence binary). Park for v1 / sequel. **→ No longer parked: prototyped Day 197–201 as rhythm Struggle. See Loop-Refine Pillars.** **→ Day 263: the sweet-spot version itself is a prototype next to the beat. See Feel for the give.**
