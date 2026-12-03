# B. The cinch duel — design (Rara Day 238, Dec 3 2026)

*Builds on `day227-where-the-fun-is.md` §B. Slice 2 = A + B in L7. B done by Jan 16 (cinch-duel GIF).
Status: **draft, decisions pending Jack.** Recommended picks are marked ★.*

## The one-line version

When he checks her and finds nothing, he doesn't just take back 0.15. He re-ties the bond with
**3 tugs**, and she **tenses on each one** (RT). Good timing cancels his tug, perfect timing banks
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
2. **Three tugs at HIS tempo**, not her beat. ★ ~1.0 s apart with ±0.15 s jitter, so you read him
   instead of counting. Her bout clock pauses for the duel (she isn't struggling, she's bracing).
3. **Each tug reads on HER body** (Day 207 rule: eyes on her). The bond's limb is yanked toward him,
   fastest at the peak (`YankOnBeat` lesson: players lock onto the motion event). A short
   take-up-the-slack lean ~0.25 s before is the wind-up you read. Rope creak lands *on* the tug,
   never ahead of it (audio = confirm, not cue).
4. **She tenses with RT** ★ (same input as a pull; a hold reads more like bracing, but it's a new
   verb. Revisit if same-input feels like "keep pulling").
5. **Scored like a pull** on the tug's peak, same tiers, same `judgeOffset` until measured.

## Per-tug outcome (starting numbers)

| Her tense | Effect on that bond | 3 in a row |
|---|---|---|
| None / miss | −0.05 (his full tug) | −0.15 (= today) |
| Good | −0.01 | ≈ −0.03 (≈ break-even) |
| Great | +0.01 | +0.03 |
| **Perfect** | **+0.03**, the heave + her grunt (A's feedback) | **+0.09 net slack** |
| **Flinch** (way off, or a mash) | his full tug, "Quit squirming.", **one extra tug** (max 1) | — |

The flinch is a tell, not a catch. Suspicion is already spent by the check, so it costs a tug.

## Farming (the open problem) — ★ his wariness

Bait → duel → bait forever has to cost something. ★ **Each duel makes him warier**, and it fades
while he's offstage:
- his `checkEvidence` drops a step per duel (0.5 → 0.4 → 0.3): he looks harder, so the bond you
  banked slack on is closer to getting you caught next time.
- misses read faster (suspicion per miss ×1.25 per duel).
- decays back one step per ~45 s offstage.

That keeps it greed vs. evidence, and it fits the fiction (he's getting suspicious), no hard cap or
UI needed. Rejected: a flat slack cap per duel (invisible rule), a second check in the same visit
(slow, and it's another state).

## Which bond he tugs — ★ the most loosened (as now)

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

## Open for Jack

- [ ] Tempo: his ~1.0 s with jitter, or her 0.7 beat?
- [ ] Tense = RT, or a hold?
- [ ] Numbers above, and the wariness answer to farming.
- [ ] Does a Perfect tense feed A's streak (pitch ladder, posture), or is the duel its own thing?
      ★ Its own thing: a fresh mini-game each time he comes in.
