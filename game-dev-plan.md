# Rara — Plan
**Status Rara Day 263 / 2026-12-28:** free demo live on itch since Sat Nov 21 (donations).
**Progress:** A done in code (Day 241); the perfect-pull GIF is left. B done Day 248 (cap
met: the guard's breath in Jack's voice, a missed brace re-ties fully). Lamp + chair tip
joined the slice early (Day 248–249): bump the table to walk the lamp off, the crash
brings him; tip without breaking, he finds her down and hauls her up; pad scheme Day 251. Room pass done
Day 258, the visible tip fall Day 261, rope and the cloth gag on her body Day 262.
**Feature freeze Sat Jan 16 (Day 254).** Then fixes + the cold test only.
**Active milestone: slice 2, A + B + lamp + tip in L7** (the demo room; L6 call, Day 233).
**First public build Sat Jan 30 2027** (confirmed at the weekly review, Day 235).
Patreon opens with that build.
*Refreshed Day 235, progress Day 263. The Day 205 demo plan is collapsed to a record below.*

---

## The project (locked)

Twelve levels, three acts:

| Act | Levels | Register |
|-----|--------|----------|
| Act 1 | L1–5   | Noir |
| Act 2 | L6–10  | Thriller |
| Act 3 | L11–12 | Showpiece + Finale |

**Cassie:** auburn-red hair in a high ponytail, slightly loose and tousled, with
face-framing strands and a small gold hair tie. Forest green ribbed cropped
long-sleeve with a high mock/funnel neck. Ultra high-waisted brown/camel pleated
trousers, waistband above the navel, narrow midriff strip. Small gold hoops.
Sardonic detective. Escapes on her own competence, every time, with no rescuer.

**The governing test, everywhere:** *capable, not helpless.* Peril is the cover
promise; competence is the payoff. Both, simultaneously, never one at the expense
of the other.

**What it takes:** years, not weeks. Ship slices, build an audience on each, fund the
rest. Revenue is a lagging indicator; an audience with expectations is the thing.

---

## Next — slice 2: A + B in L7

**Launch read (Day 227):** views flat at 3–4/day, 3 downloads (mostly retests),
2 Discord joins. Nobody has been pointed at the page yet. Jack's own read: not fun
yet, near-graybox. The struggle-out is the least fun part (monotonous); the fun was
baiting the guard into tying her tighter. Notes: `Design/day227-where-the-fun-is.md`.

**Decided:**
- **The slice is A + B in L7** (Jack, Nov 25; level call Day 233, see the GDD L6/L7
  entries). A = perfect pulls + streak (perfect ~2× gain, its own creak/snap and a
  Cassie reaction; consecutive perfects step the multiplier). B = cinch duel (he
  re-ties over 3 visible tugs, she tenses on each, perfect tenses = net slack; she's
  conning him). One branch each, then a cold tester. Tests "is the guard the fun"
  before any new pillar. C (catch re-tie duel, surrender, readable guard) comes later.
- **Escalation on a catch** is already in VS_Demo, so it's in.
- **Lamp gate: passed early (Day 248).** A + B were done by Dec 13, so the lamp smash
  joined (loud = baits him; shards = blade). **The chair tip joined too (Day 249):** it's
  how she reaches floor glass (no shard stays on the table). If the tip isn't playing by
  ~Jan 9 it moves to the next slice. The shelf kick stays parked. The full L1–L6
  synthesis by Jan 30 is not realistic.
- **Scope to the freeze (Day 254):** IN: room pass (her collider to chair size, a legged
  table, a lived-in layout), step 3b glass sweep (he sweeps what he can see; a palmed
  shard survives; if he watched, he takes it all), SFX pass (table bump, lamp crash,
  rock, tip). IF TIME: the guard tracks her while she hops; Cass's tip animation.
  NEXT SLICE: ~~hop/scoot animation~~ (done early, Day 267), the kick, anything new.
- **Where that stands (Day 263):** room pass ✓ (Day 258). Visible rope joined the slice Dec 27
  and is done ✓ (Day 262, 13 days before its cutoff). Animation: the tip falls instead of
  snapping ✓ (Day 261), and she wriggles slowly against the rope, legs and all, instead of
  yanking at it (Day 263). Free, she hooks her gag down with a flourish before her line, in both
  endings; it hangs round her neck (Day 263, her mouth is a stand-in). Glass sweep (Day 263,
  Jack's calls): he grumbles, goes off for a broom, and sweeps on his next visit, eyes on the
  floor. Swept glass is gone for good. If he sees her take a piece he clears it all on the
  spot. Finding her down in it, he leaves it for the broom (Day 266). Left for the freeze: SFX pass (the broom, the glass, the
  rope drop, the rope rubbing and the bottle's neck have stand-in sounds, the gag has none).
- **On trial (Day 263):** "feel for the give", another way to struggle, behind a switch next to the
  beat (F5). Jack plays it from Dec 30 and judges it at the Jan 2 review. The beat ships on Jan 30
  unless this clearly beats it.
- **Backlog, from Jack's Dec 30 play (Day 265):**
  - [ ] **The other chairs match hers.** Replace them with copies of the chair Cass is tied to, for
    consistency. In VS_Demo: HisChair, CardChair_N, CardChair_S and RollingChair.
  - [x] **He checks when we can see him** (Day 266). He used to see her from the doorway, off the top of
    the picture, 1.1 s after the door opened, and that "feels too soon". Now it's when his belt is in the
    picture, so the door is the player's last chance: 2.7 s, or up to 4.2 s when he stops in the doorway
    to listen, which he does half the time (Jack's pick). Until then he can only hear her.
  - [x] **No more bond progress bar** (Day 266). The ropes show it: "I'm satisfied with the way progress is
    shown on the bonds themselves." The F1 readout still lists every bond.
  - [x] **Animate her hiding her hands** (Day 266). "Right now they just snap back there." They go round
    her sides and in behind her, the right one first, in the same 0.4 s (`handsBackTime`), because that's
    also how long she needs before he sees them.
  - [x] **What her hands do after the strike** (Day 267). "Right now her hands just kinda float in front of
    her. It looks like she doesn't know what to do with her hands." She grips the seat with her left,
    raises the broken neck of the bottle in her right and watches him go down. Then she tosses it over her
    shoulder, eases off and says her line. In the GDD: **Making sure he's down**.
- **From Jack's Dec 31 play (Day 266):**
  - [x] **Make the lamp's glass usable.** "It feels like the lamp shards are almost impossible to make use
    of." He's off looking for the broom for longer and can't hear her from there (Jack's pick), so she has
    21 to 27 s with the glass instead of 4. Hauling her up, he leaves it on the floor.
  - [x] **Tell the player what the table edge does** (Day 266). Two lines from Cass, by Jack: "There's gotta be
    something around here I can use to cut these ropes" in place of "This could take a while...", and "Yes!"
    on her first good pull against the edge. She says neither with him in the room.
- **From Jack's Jan 1 play (Day 267):**
  - [x] **Each rope on her legs has to be untied** (Day 267). "Once she finishes, all bonds on her legs drop away.
    This is wrong." Above her knees, below them and her ankles are three ropes now, each with its own knot. In the
    GDD: **Every rope costs her**.
  - [x] **Her hands untying read as free** (Day 267). "Her palms are up, and the hands move together in lockstep. It
    gives the impression that her hands are still bound." One holds the knot and the other draws the rope out.
  - [x] **Animate her chair moves** (Day 267, pulled in from the next slice). "I count 4": scooting back, hopping,
    tipping, and inching along the floor. Once he's caught her, her ankles are tied to the chair's leg, and a scoot
    gets her 5 cm a second instead of 18. In the GDD: **She moves the chair**.
  - [x] **Four notes on those** (Day 268, his evening play on Day 267: "looks really good. a couple notes"). Tied to the
    chair's leg she gets one push a second instead of two, each 2.1 times as far. There's a grunt with every
    move of the chair (stand-ins). If her last rope goes while he's in the room he runs at her and catches her. She looks
    round at him when he comes in. In the GDD: **She moves the chair**, **She looks round at him** and **She gets loose
    in front of him**.
  - [x] **His line over the black, hers on the fade-in** (Day 268). "The timing on the line deliveries when she gets caught
    feels off. They fire on the fade back in." His comes as it goes black, over the rope and her cry. Hers comes with the
    picture, and she can move as soon as it's there. And he shouts as he runs at her: "Oh no you don't!"
    The second catch has two lines from him, and they don't run together any more: "Sit tight. We'll be leaving soon." is
    to her face as the lights come back. Then he goes, the door shuts, and she says "Pretty sharp for a henchman."
    In the GDD: **Hearing him tie her up**.
  - [ ] **Rope on the floor gives her away.** "The spent bonds on the floor are eye-catching, and they would be to
    the guard, too." Maybe she picks it up and wraps it back round herself to feign, maybe she sits so he can't see
    it. "Probably deserves it's own design session."

**Checkpoints (confirmed Day 235):**

| When | What |
|------|------|
| ✓ Dec 2 | Beat offset re-measured on the bout cue (beatShape 3; judgeOffset −35 ms now centres the perfect window) |
| ~Sat Jan 9 | 1–2 async testers named for the Jan 18 cold test (Dec 5 target missed; ask parked, Jack's call when) |
| ✓ Dec 6 | A done in code (perfect-pull GIF due Dec 19) |
| ✓ Dec 13 | B done; lamp gate passed early, lamp + tip joined |
| ~Sat Jan 9 | Tip playing, or it moves to the next slice |
| **Sat Jan 16** | **Feature freeze** |
| week of Jan 18 | Cold tester + fixes |
| **Sat Jan 30** | **First public build of slice 2** |

Budget: ~9 weeks × 1 h ≈ 60 h, minus holidays and the assumed bad week ≈ 45 h.
A ~1–2 wk, B ~2–3 wk, tester + fixes ~1 wk = 4–6 wk of work.

**Decided at the weekly review (Day 235, Nov 30):**
- **Membership: Patreon**, opening with the Jan 30 build, not before (an empty
  membership page reads as abandoned). See Platform.
- **Members get:** builds one slice early, plus the devlog backlog.
- **Discovery:** one post per checkpoint. Perfect-pull GIF ~Dec 19, cinch-duel GIF
  ~Jan 16, launch post Jan 30.
- **Testers:** 1–2 named by Sat Dec 5.

- **Public name (Dec 6): Jack's own name.** The repo stays public (portfolio).

## Platform

**itch is the address.** `jckcrrgn.itch.io/cassie-conroy`. Donations until Jan 30.

**Membership: Patreon (Day 235), opens with the Jan 30 build.** Why Patreon over
SubscribeStar: reach (far more players already have a Patreon login and a saved card,
so fewer drop at checkout) plus the itch integration (gate a build on the existing
page to pledgers at a tier). Neither platform is a takedown hedge: itch (Jul 2025
list: "Non-consensual content (real or implied)") and SubscribeStar (soft-banned
Degrees of Lewdity Sep 2025; noncon/SM bans Mar 2026) both bend to payment
processors. The hedge is the content line plus owned channels.

**Content line (Jack, Day 235; revised Day 247): not explicit. No nudity, no sex, ever.**
Being tied up is the seed of the project and stays front and centre. Rara is a
damsel-in-distress (DID) game, and itch analytics show "tied up" is how most players
find it. Denying that splits the project in its marrow.
- Tags and page copy: tied up, damsel in distress, escape, stealth, puzzle, noir.
- Risk accepted (Day 247): itch's "non-consensual (real or implied)" line and
  processor pressure could get it delisted. A game that owns its DID theme builds the
  following that survives that. Owned channels (Patreon, Discord, devlog) are the hedge.
- Gags, if used, have a job (muffled lines, a composure tell).
- The pitch is still her competence: she's conning him.

- [x] SubscribeStar handle claimed (not the platform; Patreon chosen Day 235).
- [ ] Patreon page: tiers + itch gate, live with the Jan 30 build.
- [x] itch page live (Day 125 / Sep 19).
- [x] itch tax interview. Payouts unblocked.
- [x] Owned channel: Discord, linked from the end card.
- [x] Free demo live (Nov 21).
- [ ] Export the Discord member list monthly.

---

## Audience

**Launched to an empty room (Nov 21), on purpose for now.** Wide attention waits until
it's fun (Day 227). Until then: 1–2 trusted async testers (screen-record while thinking
out loud; never mention the table edge), not a crowd.

**Rule, once there's something to show:** two posts a week, ~15 minutes each, outside
the dev hour. If it eats dev time, it's being done wrong. Backlog to post from: the
wrist-drift story, the bone-roll invariant, blockout → refine, cel shader tests, the act
structure, why she never gets rescued, the half-beat lock (players pull on her fastest
motion, not her pose).

Public copy never says "one hour a day."

---

## Habit rules (carried forward — these worked)

- One focused hour daily. The clock time floats (it drifts with the day); the daily
  session is the habit. Close everything else.
- **Minimum viable session = 20 minutes.** Rough day, do 20 and stop. Don't skip.
- No coding energy → do design work. The habit is showing up.
- End every session with the devlog row. 30 seconds now saves 10 minutes tomorrow.
- **Feature creep goes to `ideas.md`, never into the build.**
- One headline mechanic per level plus its payoff. That's the budget.
- Design decisions before code. Read the actual files before proposing fixes.

---

## Invariants — do not violate under deadline pressure

- **Bone rolls are a hard project invariant.** Changing one silently invalidates
  every authored strike Euler.
- **The six authored strike Eulers + `contactAt` live in the scene, not the script.**
  Never press Revert All. Never `git checkout` the scene to "clean up."
- **Refine the blockout mesh in place.** No rebuild, no retopo, no new file.
- Full values and reasoning: `cassie-modeling-brief.md` and the dated comment
  block in `CassieStrikeDriver.cs`.

---

## Known risks

**Not fun yet.** The demo is a working loop, not a fun one (Jack, Day 227). Fix the
loop before adding pillars: free state, patrol and chase are each multi-week.

**Empty room.** The page has had no push. Fine while the loop isn't fun; not fine
forever. The monetization call (still open, weekly review) has to include how people find it.

**Right wrist / forearm strain.** Typed field values over gizmo drags, left-hand
mouse, hotkeys, 30-minute movement breaks. Red flags (numbness, tingling, weakness,
grip failing) mean stop and get it looked at.

**A bad week.** Assume one.

---

## Record — Free demo (Day 205 → Nov 21)

Promised mid-October; the Oct 17 date slipped to Oct 24, then was pulled Oct 20 ("not
fun", the old TableEdge → bottle loop). The rhythm-struggle loop replaced it (tested
fun Oct 21, merged Day 202). **Shipped Sat Nov 21** as a free Windows build in
`VS_Demo.unity`: RT-start beat, guard watch states (suspicion → bond check → light
catch or cinch; seen free hands = heavy), table edge as the shortcut (~44 s barehand
vs ~10 s), scissors snip, Discord end card. The Nov 13 freeze was bent on purpose for
the table-edge fix; no pillars crept in. Cold test: Molli ×2 on Nov 14, both before
the edge fix; no stranger yet. Full dates, budget and fix list are in git history
(this file before Day 228).

**Lesson (Day 166):** shoot scenes switch off gameplay to get clean frames.
**Diff active states against the last playable scene before building from a shoot scene.**

---

## Record — Slice 1 launch (Day 117 → Sep 19)

The original plan scoped a small complete game shipped to itch in 13 weeks; it died
when Rara turned out to be a 12-level, multi-year project. The Day 117 plan replaced
it: refine Cassie in place (Sep 1 gate met — exported Day 138), dress and light L6,
shoot a seven-shot hook clip, launch Sep 19 on Patreon. Budget ran over; pre-committed
cuts were taken in order. **Launched Sep 19 as an itch page with donations; Patreon was
not opened.** Full schedule, budget, cut order and shot list are in git history
(this file before Day 205) and `cassie-hook-clip.md`.
