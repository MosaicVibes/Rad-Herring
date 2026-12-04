# Change this; meet that

These are the actual delivered files. No C# build is needed for these changes.
Keep the game closed while changing/exporting the sheet and its timeline.

## First edit: one line of dialogue

Open `../i18n/default.json` in a text editor and find this entry:

```json
"scene.check.tail": "Check under the tail."
```

Change only the words inside the second pair of quotes, for example:

```json
"scene.check.tail": "Inspect the suspicious tail."
```

Keep the key, comma and surrounding file structure. On the next ordinary game
load, the mute-hunt choice uses your words. This does not reset a fish whose
prank you have already completed; use your test farmer's next eligible scene.
No compiler, Python script or artwork export is involved in this change.

## The prank's words and timing

Open `../scenes/plaque.json`. Inside its single `Changes` patch,
`Entries.Herring` is the scene supplied by Content Patcher's **EditData**
action. The file is included from `content.json`, so CP expands its ordinary
translation/config tokens. A plain Load does not expand a JSON body's tokens,
and EditData does not accept FromFile.

- `Timing.AfterDanceMs`: change `3000` to `5000` for five active, free-moving
  seconds after the last thought page closes. Pausing or another menu does not
  spend those seconds. The little native movement freeze expires first.
- `Timing.StartleAtMs`, `QuestionAtMs`: change the initial reaction and question
  timings; the question must not be earlier than the startle.
- `Playback`: trigger/rearm radii in tiles, cooldown in seconds, and volume
  from zero to one. The rearm radius must be at least the trigger radius.
- `Checks`: reorder or change the actual choices. `Completion: "all-distinct"`
  means earlier distinct checks miss and the final remaining check mutes. One,
  two, three or four checks are not secretly forced to take three attempts.
  IDs must be unique; `Leave` and `Toggle` are reserved native answers.
- Each check has a `Label`, `Miss` response and `Facing` treatment: `none`,
  `plaque`, `clockwise`, `opposite` or `down`. Reactions and jump strength live
  beside the timings. Native emote IDs are numbers, not prose.

The default labels and lines point to `../i18n/default.json`. Edit that one
source of English or add another locale file beside it. For example, change
`scene.check.tail` there to change the tail choice without compiling anything.
Add a translation key and reference it from a new check in the same way.
`scene.muted` uses native `#` page separators. Leave is always appended last by
the native question owner, so cancelling does not count as finding mute.

The switch's `@state` marker is filled from the current **placed fish**, after
CP has supplied the translated on/off words. Leave that marker in a translation
that wants to show the actual switch state.

`EarnedSongs`, cue IDs, furniture IDs and the asset names are references, not
translation copy. Change matching registrations too if you deliberately rename
them. The first saved story still belongs to the real furniture instance.

## The catch and the letter

CP's ordinary `config.json` controls `QualifyingFish` and `DeliveryDelay`.
`../modder/catches.json` supplies the prepared join with those same values;
`../modder/catch-patches.json` keeps the ordinary BETAS and native DayStarted /
AddMail recipe. A spawned or bought fish does not become a witnessed catch.

## The art

`Herring.aseprite` is the layered, tagged source master. The default wall
painting uses 32×32 frames, enlarged by the game at its normal scale.

1. Open that source in an editor that supports Aseprite files and make your edit.
2. Export a full, untrimmed/unrotated PNG sprite sheet and JSON metadata. Preserve
   the `Idle`, `Turn`, `Sing`, `Return` tags and the contiguous last three ranges.
3. Run the deliberately separate exporter, supplying your exported files:

   ```powershell
   python export-art.py --sheet 'Herring-sheet.png' --data 'Herring-sheet.json'
   ```

It copies that PNG into the CP assets and updates the frame rectangles/timings.
It preserves the two actual recording durations and does not render music,
download samples, repaint the source or rebuild the DLL. If you change the
recordings, update their actual durations in `../assets/animation.json` too.

You can also edit `../assets/Herring.png` directly with an image editor when
you keep the existing sheet layout. No exporter runs automatically when the
game loads or when this maker pack is assembled. Your edit is not an invitation
for the author's old drawing to overwrite it.

## What this candidate has not yet established

Real CP asset loading and an earlier provider-absent farm outing have happened;
the current sound-switch/copy edition still needs its full in-game outing.
Normal BETAS play, other choice orders, long-text visual wrapping and the final
public reuse handoff remain on the current checklist. This candidate uses its
declared wrench for the exact per-instance timeline, not an installed Furniture
Framework join. The Support Pack is kept separately; do not put both runtime
constructions into one Mods profile.
