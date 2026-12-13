# B. The cinch duel — design (Rara Day 238, Dec 3 2026)

*Builds on `day227-where-the-fun-is.md` §B. Slice 2 = A + B in L7. B done by Jan 16 (cinch-duel GIF).
Status: **decided by Jack, Dec 3** (tempo, hold, farming, streak). Numbers are starting values for the feel pass.*

## The one-line version

When he checks her and finds nothing, he doesn't just take back 0.15. He re-ties the bond with
**3 tugs**, and she **braces through each one** (press RT on the yank, hold, let go). Good timing cancels his tug, perfect timing banks
slack. Ignore him and you lose the 0.15 you lose today. Out-tense him and the bond ends **looser
than before he came in**. Baiting him becomes a strategy: she's conning him.

## What exists (read from the code, Dec 3)

- `GuardController.CheckBondsPhase`: walks in, leans in, `checkDuration` 1.2 s, then
  `MostLoosened`. ≥ `checkEvidence` 0.5 = caught (light). Otherwise `Cinch(i, cinchSetback 0.15)`,
  "Still tight.", suspicion → 0, leaves.
- He only checks when **suspicion fills**: misses while he's watching, within `missNoticeRange`
  2.5 m (tool miss 0.7, miss 0.35). So baiting = pull a bond up to ~40%, get his attention,
  miss on purpose once he's close.
- A (Day 237): tiers off the beat accuracy, `judgeOffset` −35 ms, the heave on a Perfect, her grunt.

## The duel, beat by beat

1. **The check ends clean.** Line: "Still tight." → "...Let's make sure." He takes the rope.
   (No line change needed for the catch path.)
2. **Three tugs at HIS tempo**, not her beat (**decided**). ~1.0 s apart with ±0.15 s jitter, so you
   read him instead of counting. Her bout clock pauses for the duel (she isn't struggling, she's bracing).
3. **Each tug reads on HER body** (Day 207 rule: eyes on her). The bond's limb is yanked toward him,
   fastest at the peak (`YankOnBeat` lesson: players lock onto the motion event). A short
   take-up-the-slack lean ~0.25 s before is the wind-up you read. Rope creak lands *on* the tug,
   never ahead of it (audio = confirm, not cue).
4. **Brace, hold, let go** (**decided**: a hold, made active). Per tug:
   - **Brace as he yanks:** the RT press is scored against the yank peak with A's tiers (same
     skill, same `judgeOffset` until his cue is measured). Pressed more than ~0.4 s
     (`braceEarly`) before the peak = she goes rigid too soon: **flinch**.
   - **Hold through the yank** until the rope settles (~0.3 s after the peak, `holdThrough`).
     Released early = he gets that tug in full; the press earned nothing.
   - **Let go before his next wind-up.** Still braced when he winds up = **flinch**.
   - Three decisions in about a second: timing, nerve, release. It's the real trick: tense while
     he ties, relax so he doesn't notice. Works on keyboard (no analog pressure).
   - **On her body:** the brace is a visible stiffening (shoulders up, arms locked); the release
     a small sag. You read your own hold on her.
5. Her bout clock pauses for the duel; RT here is the brace, not a pull.

## Per-tug outcome (starting numbers)

| Her tense | Effect on that bond | 3 in a row |
|---|---|---|
| None / miss / released early | −0.05 (his full tug) | −0.15 (= today) |
| Good | −0.01 | ≈ −0.03 (≈ break-even) |
| Great | +0.01 | +0.03 |
| **Perfect** | **+0.03**, the heave + her grunt (A's feedback) | **+0.09 net slack** |
| **Flinch** (braced too early, still braced at his wind-up, or a mash) | his full tug, "Quit squirming.", **one extra tug** (max 1) | — |

The flinch is a tell, not a catch. Suspicion is already spent by the check, so it costs a tug.

## Farming — his wariness (decided)

Bait → duel → bait forever has to cost something. ★ **Each duel makes him warier**, and it fades
while he's offstage:
- his `checkEvidence` drops a step per duel (0.5 → 0.4 → 0.3): he looks harder, so the bond you
  banked slack on is closer to getting you caught next time.
- misses read faster (suspicion per miss ×1.25 per duel).
- decays back one step per ~45 s offstage.

That keeps it greed vs. evidence, and it fits the fiction (he's getting suspicious), no hard cap or
UI needed. Rejected: a flat slack cap per duel (invisible rule), a second check in the same visit
(slow, and it's another state).

## Which bond he tugs — the most loosened (as now)

It's where her work is, so it's where the stakes are, and it's already in the code. "The one he
watched her work" needs tracking for little gain.

## Not in B

- The catch re-tie as a big duel, surrender, moods (C, later).
- His own tug animation: the guard model only leans in. The read lives on her body; his arms are
  a polish pass if there's time.
- Calibration of his cue: re-measure once B plays (clean day). His tug may not share her −35 ms.

## Build order (one branch each)

1. `BondStruggle`: duel mode, tense scoring, per-tug outcome, flinch. Debug key to start a duel
   without the guard.
2. `CassieStruggleDriver`: the tug on her body (wind-up + yank), the tense pose.
3. `GuardController`: the check hands off to the duel, the lines, wariness.
4. Feel pass + numbers. Then the clean-day calibration run on his cue.

## Decisions (Jack, Dec 3)

- [x] Tempo: his own (~1.0 s, jitter).
- [x] Input: brace-hold-release on RT (above). Plain hold rejected as too passive.
- [x] Farming: his wariness.
- [x] The duel is its own thing; it doesn't feed A's streak. A Perfect brace still gets A's heave
      and grunt as feedback.
- [ ] Numbers: feel pass.

## Dec 5 (Day 240): first play of the handoff

- Baiting rarely reached the duel: three misses in his sight take long enough that a bond is
  past 50% (console: wrists 81%), so he catches instead. F7 (debug) sends him in to check now.
- Nothing told the player THAT to brace or WHEN. Fixes, in order:
  1. A Brace prompt (TutorialPrompts) while the duel runs, gone after a Good brace.
  2. [x] **Sound may cue here (Jack, Dec 5):** his effort breath on the wind-up,
     ~0.25 s before each yank (`windupBreathClip`). His body's tell, like a pitcher's windup.
     The creak stays on the peak as the confirm.
  3. Next: a bigger, slower wind-up lean on her body (`tugLead`), after a play with 1 + 2.

## Dec 7 (Day 242): feel pass 1 — timing works, fiction doesn't

Jack (clean day): could call the yank; braces −119 / +3 / 0 ms. "Floaty and vague... still feels like
guessing, and it doesn't feel like the fiction." Diagnosis: (1) he stands at her face in a static
lean while the yank pulls her back: nothing links him to the rope; (2) her brace reads as resisting,
not a covert trick; (3) the con never pays off. Order decided: A payoff → B him on the rope →
C covert brace pose. Also: his breath slot held one of HER grunts (female-grunts0): needs a male clip.

A (this branch): per-tug result sound at the peak (`tugCinchClip` unbraced, `tugHeldClip` braced);
after he turns away, her exhale (CassieStruggleDriver) and a line by net (≥ +1%: "Thanks for the
slack." / "Amateur."; ≤ −10%: "...Tight." / "Damn it."; between: silent).

## Dec 9 (Day 244): B, him on the rope
Feel pass 1 said the duel was floaty: he stood at her face while the yank pulled her back, so nothing linked him to the rope. Now, after "...Let's make sure.", he straightens, steps to the side of the bond being tied (`ropeSideOffset` 0.8 m sideways from the bond, nearer side, never closer than 0.6 m to her), faces the bond and bends to it. During the duel his body runs on her clock: he leans back over the take-up (`ropeWindupLean` 5°) and rocks back on the yank (`ropeYankLean` 9°, `ropeYankStep` 0.1 m), settling over 0.3 s, so his pull and her jolt are one event. Static models, so it's the whole body tipping from the feet: greybox. Feel pass next.
Feel pass (same day): he's at her side and in sync, but "they both lean back and pull forward together": it reads as a dance, not a rope. A rope means opposite motion. Fix (244b): the yank pulls her TOWARD where he hauls from (her lean splits into forward/back pitch + side bend by his position; F6 with no guard stays straight back). Braced, she doesn't come (`ropeBracedScale` 0.15) and his haul stops dead short (`ropeBracedStop` 0.35): his pull hits a wall. Next if still unclear: a visible rope line, slack → taut.

## Dec 10 (Day 245): C, the covert brace
Her brace read as resisting him (chest heave, head up, tremor), not as a trick. Now (`covertBrace` on, toggle to compare): small and square. Chest draws back 1.5° (was 4), head stays still (was 3 up), tremor 0.15° (was 0.6), and with hands bound her forearms push apart 4° each way while braced: the slack trick. Kept small on purpose: ~20° once walked a wrist out of the lashing (Day 156). Spread axis is forearm local Z (transverse on Cassie_D136); negate `covertWristSpread` if they close instead of open.
Same day: jitter 0.15 → 0.05 made it stiffer; the real problem (Jack): "scissors opening, not 2 people interacting." Both bodies ran the same curve at the same instant. Fix (245b): he LEADS (`ropeLeadTime` 0.1 s ahead of her jolt, which stays on the peak so brace timing is unchanged) and follows through (`ropeFollowThrough` +0.2 s settle); each tug's size varies ±20% (`duelTugVariation` on BondStruggle), shared by both bodies, so a bigger haul jerks her harder. Jitter back to 0.15. Sound: game grunt packs are all over the top ("Link jumping"); Jack to record the guard's effort himself (closed-mouth, through the nose).

## Dec 11 (Day 246): a brace covers the bite, it doesn't hit a beat
Jack: braces kept landing early (lead 0.15: −233 / −143 / −93 ms; lead 0.2: −206 / −94 / −74), and "surely she wouldn't have to actually time her braces? As long as she was bracing when he tightened, the technique would work." Right: the brace was scored like a rhythm pull (A's window centred on −35 ms, Good only back to −175 ms), so tensing 200 ms before the bite was a miss, which the fiction doesn't support. People brace BEFORE an impact. Now (`day246-brace-covers-peak`): rigid at the peak and held through the settle = it works. The tier is how SHORT she was rigid, because that's what keeps it covert: tensed ≤ 0.12 s before the peak = Perfect (`bracePerfectLead`), ≤ 0.25 s = Great (`braceGreatLead`), up to 0.4 s = Good, earlier = flinch (`braceEarly`, unchanged). Up to 0.06 s late still catches the bite = Good (`braceLateGrace`). Release before his next wind-up is unchanged. Under the new scoring Jack's six braces read Great / Perfect / Perfect / Great / Great / Perfect.

## Dec 12 (Day 247): numbers pass, a miss ties it back
Duels (F7): no brace −15%; best braces −1%, +0%, +3% (braces now −135 to −276 ms, earlier than Day 246). Jack: "surprised by how little the bonds are tightened if she doesn't brace at all. If she completely fails to brace, the bonds are fully tightened, so there's more at stake." Now (`day247-miss-reties-fully`, `missRetiesFully` on): each unbraced tug takes back a third of the progress she had when he took the rope (1/`duelTugs`, never less than `tugMiss` 5%), so ignoring all three ties the bond fully tight. Braced tugs unchanged (Good −1%, Great +1%, Perfect +3%), so the duel is now mostly about not missing. Still open: the WHEN still feels vague even with the wide window. That's the breath cue's job (it's in B's cap).

## Dec 13 (Day 248): his breath, in Jack's own voice
Jack recorded 9 takes (Yeti, Audacity, hauling a towel on a door handle; `guard-effort-takes.wav`, raw). Each is a nasal intake on the set, a short gap, then a closed-mouth push on the haul. Cut to 8 (`guard-effort-01..08`; take 2 dropped, its intake ran 0.56 s ahead of the push): high-passed at 80 Hz, every push RMS-matched, the set peaking at −3 dBFS, the push starting exactly 0.45 s into each clip. `windupBreathVariants` picks one at random, no repeats in a row. `windupBreathLead` 0.65 lands his push ~0.2 s before the peak, on his body's haul (he leads by `ropeLeadTime`), with the intake ~0.3–0.45 s earlier as the read. Importer normalize is off so the matched levels hold. Feel pass: can you call the brace by ear?
