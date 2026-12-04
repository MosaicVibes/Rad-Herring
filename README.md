# Rad Herring (MP) — Modder's Pack preview

A faintly wet letter, a fish trophy, and an unnecessarily persistent performance.
The pack's words, catch settings, artwork, recordings and scene timing are
editable files. Changing those does **not** require a C# build.

Part of **Mosaic Mods**, by [MosaicVibes](https://github.com/MosaicVibes).
The editable pack and matching helper source live at
[MosaicVibes/Rad-Herring](https://github.com/MosaicVibes/Rad-Herring).

For the ready-to-install pack, open [Releases](https://github.com/MosaicVibes/Rad-Herring/releases)
and choose **Rad Herring (MP).zip** under Assets. The repository's Code tab
keeps the editable files and helper source together.

**This is a development preview, not the finished public release.** Use a
separate test save while trying it. The latest sound-switch repair is in this
candidate; its complete in-game trials are still unfinished.

## What you need

| Component | Its job | Where it comes from |
| --- | --- | --- |
| Stardew Valley 1.6.15+ and [SMAPI](https://smapi.io/) 4.5.2+ | Run the game and load its mods. | Install separately. This preview declares the baseline used in our current play/asset observations; it does not claim every later combination has been tried. |
| [Content Patcher](https://www.nexusmods.com/stardewvalley/mods/1915) 2.9.1+ | Loads the furniture, music, letter, translations, settings and editable scene data. | Install separately. Required; Wrenches does not replace it. Actual CP asset receiving used 2.9.1. |
| [BETAS](https://www.nexusmods.com/stardewvalley/mods/27100) 3.5.2+ | Supplies the normal fish-pulled notification used by the catch recipe. | Install separately for the normal community-mod route. The prepared alternative below is available when that notification provider is unavailable. |
| Bayes with Wrenches 0.1.3 | Joins a registered catch and the particular placed fish to the authored scene; carries the declared repair alternative. | Included in this preview. Keep it with the CP folder. |

You do not need Furniture Framework for this candidate. The placed object is
native furniture; its exact per-fish performance timeline is a declared
Wrenches capability. You do not need Python, Aseprite, .NET or a compiler to
play it or edit its words and settings. The optional art-export workflow has
its own tools, described in `maker/CHANGE THIS.md`.

### Version target for this preview

The first public-preview target is **Stardew Valley 1.6.15, SMAPI 4.5.2,
Content Patcher 2.9.1 and BETAS 3.5.2**. The current candidate still needs its
complete native outing on that target. Earlier title/farm observations and
the current compiled source have their separate standing on the checklist.

Older Stardew/SMAPI combinations are **not supported targets yet**. The MP
and Wrenches manifests now declare that baseline. We will widen the
advertised range only after an actual older-game contact, not infer it from
a successful build against this one.
SMAPI's own dependency and compatibility checks remain in charge of loading.

### Put it in a test Mods folder

1. Close Stardew normally. Keep your usual save backup before trying a preview.
2. Install SMAPI, Content Patcher and the normal BETAS provider in the test
   setup you mean to use.
3. Unzip `Rad Herring (MP)` into that setup's `Mods` folder. Keep the included
   `[CP] Rad Herring` and `Bayes with Wrenches` folders together.
4. Start through SMAPI. Check its loading messages before opening your test
   save; a missing or rejected required dependency is reported there.

The BETAS manifest declaration is optional, without a hard `MinimumVersion`,
so an absent, rejected or older notification provider does not itself prevent
the prepared route from being admitted. SMAPI rejects an unmet dependency
minimum even when the dependency is optional but present; a hard BETAS minimum
would close that door before Wrenches could help. BETAS 3.5.2 remains the normal
provider target. This does not bypass SMAPI's own compatibility checks on BETAS.
The content pack's explicit declaration opens the prepared alternative, not an
arbitrary mod name or error string. Actual old/rejected-provider game receiving
remains separate from the provider-absent outing.

Do not install this beside the existing `[CP] Singing Herring` or its retained
`LocalSoup.SingingHerring` runtime. The CP identity is intentionally the same,
and they are alternative constructions. The helper also disables its catch
adapter if it observes the Support Pack loaded. No existing-save conversion
is supplied by this preview.

## Change something without compiling

CP creates `config.json` in `[CP] Rad Herring` on its ordinary first load.
`QualifyingFish` is the unqualified object ID (default `147`, herring).
`DeliveryDelay` is the number of game mornings to wait (default `2`). Both the
normal BETAS filter and the helper receive that same fish choice through CP.
For example, this complete `config.json` chooses a real caught sunfish and
waits four mornings:

```json
{
  "QualifyingFish": "145",
  "DeliveryDelay": "4"
}
```

A bought or spawned fish does not count. Use an ordinary text editor and keep
the quotes, commas and braces; the file is JSON, not a C# program. The supported
delay choices are `0`, `1`, `2`, `3`, `4`, `5`, `6`, `7`, `14` and `28`.
These settings do not clear an existing saved first-catch date or replay a
completed prank. A fresh test farmer gives a clean first-catch occasion.

For a smaller first edit, open `[CP] Rad Herring/i18n/default.json`, find
`scene.check.tail`, and change only the words inside its value's quotes.
For a longer ending, follow the five-second example in `maker/CHANGE THIS.md`.

The current controls belong at these plain files:

| File | What it changes |
| --- | --- |
| `[CP] Rad Herring/config.json` | Qualifying fish and morning delay. |
| `[CP] Rad Herring/i18n/default.json` | Fish name, description, song titles, letter and story copy; add other locale JSONs beside it. |
| `[CP] Rad Herring/content.json` | Native furniture, texture, audio, jukebox, letter and named scene registrations. |
| `[CP] Rad Herring/scenes/plaque.json` | CP EditData entries: checks, translated words, reactions, timings, radii and earned-song references. |
| `[CP] Rad Herring/assets/animation.json` | Frame rectangles, phase ranges, frame durations and actual recording durations. |
| `[CP] Rad Herring/modder/catches.json` | Prepared catch definitions and stable saved-date identity. CP expands its config tokens. |
| `[CP] Rad Herring/modder/catch-patches.json` | The ordinary BETAS trigger and native DayStarted/query/AddMail recipe. |
| `[CP] Rad Herring/assets/` | The actual sheet and finished recordings loaded by CP. No author-side regeneration runs on player load. |
| `[CP] Rad Herring/maker/` | The layered Aseprite master, deliberate art exporter and change-this/meet-that walkthrough. |
| `Bayes with Wrenches/i18n/` | Editable catch/plaque status, warnings and validation words; the build merges the shared runtime copy here. |

The letter's native `%item` attachment and machine IDs are syntax, not prose.
Preserve them when translating. Renaming an item or saved-date key in a fork
needs the corresponding references changed too; ordinary translations do not.
The source master and walkthrough are included. Open `maker/CHANGE THIS.md`
for a five-second after-dance, edited check labels or a different number of
distinct checks, without rebuilding the DLL. The plain CP Load supplies an
empty dictionary; ordinary **Include** files contain the **EditData** patches
that expand the actual scene and catch tokens. Inside either definition file,
open the single `Changes` patch and then `Entries.Herring`.
Wrenches does not implement token expansion or a substitute CP loader.

Runtime diagnostics are maintained in the source's `Content/i18n` and catch
diagnostics in `Wrenches/i18n`; the build merges them into the delivered helper
locale. In a received pack, translate the helper locale too, not only the CP
locale. Keep `{{token}}` names intact. IDs, Boolean values and source exception
details are data: an error from Stardew or another library is retained as
given inside the translated warning rather than rewritten by the helper.

The source has been opened through real CP with both default and edited
French/config/timing data. That French copy was a development trial, not a
packaged translation. Translation contributions are welcome; translate the
CP and helper locale files, and keep your credit with the contribution.

## What the two catch moments mean

BETAS raises its notification at the end of `pullFishFromWater`, before the
flying fish reaches the farmer and the native collection count increases.
Wrenches keeps only an ephemeral notice at that first moment. The actual
accepted collection increment commits the first date. A forced interruption
before acceptance leaves no date behind. Full inventory happens after native
registration and does not make that registration disappear.

If the expected notice does not accompany a real registered catch, the
pack-declared prepared observer records that same fact instead. A failed or
unreceived notice does not mint a catch. The native `DayStarted`, query and
`AddMail` recipe then supply the ordinary letter timing and duplicate-mail
checks; the helper does not contain a private English letter or replace CP.

`wrenches_status` reads the last catch route observed on the current screen.
It does not replay a catch, deliver a test item, reset a prank or change a save.
`wrenches_scene_status` reads the actual native plaque owner and music turn.

## The scene's owner

The real placed furniture retains its saved switch, tried/night and revealed
state. The real native farmer/question menu stays in the room; no Event's
ending fade or return warp is introduced. Checks use the explicit
`all-distinct` rule. Leave remains the last native response and awards nothing.
The next question is opened only after the preceding native menu closes.

Final mute stops the cue while the same animation remains held through all
thought pages. The configurable after-dance is armed only after the final owned
menu closes and the native movement freeze has expired. Pause/foreign menus do
not spend that interval. Forced interruption instead releases this scene's
resources; it does not borrow another owner's movement or audio.

The explicit switch changes sound, not the current performance. OFF cuts the
cue. ON during an existing dance requests sound on the next advancing,
music-ready update without rewinding the animation. The cue starts from its
beginning and ends with the remainder of that same finite performance. The
fish keeps dancing through its own switch question, but an unrelated menu,
event or explicit pause does not inherit that exception. ON at idle records
the preference for the next ordinary approach; it does not start a new dance.

The current candidate carries this exact local timeline as its declared
Wrenches capability. Furniture Framework is not a requirement. Its shared
global animation clock has no per-instance start/pause API; requiring it only
to bypass its clock would not usefully hand this job to that provider. Final
dependency/architecture choices remain open rather than an advertised FF join.

## Makers, samples and the optional C# source

Original MosaicVibes code, art, animation, music and writing are available
under **Creative Commons Attribution 4.0 International (CC BY 4.0)**. Reuse,
translate and change them with credit, the licence link and your changes
identified. [NOTICE.md](NOTICE.md) gives the scope and attribution;
[LICENSE.txt](LICENSE.txt) contains the full licence. Third-party notices
remain separate.

[CREDITS.md](CREDITS.md) names our makers and the community mod authors.
The [music credits](<[CP] Rad Herring/Music credits.md>) link the exact original
celesta/VPO/VCSL notices kept with the recordings. They distinguish our song
from the instrument makers' source material. A player does not need to download
those libraries or our rendering tools.

The included `Source/Wrenches/Wrenches.csproj`, three helper files and six
shared runtime files are the source for the included wrench, not a second mod
to install. They preserve their build relationships. There is deliberately no
second `manifest.json` under `Source/` for SMAPI to load twice.

**This section is only for someone changing the helper code.** The earlier
JSON, translation, timing, art and audio edits do not need these steps. With
a .NET SDK capable of targeting .NET 6, select your own installed game's
directory and build from this unpacked pack's root:

```powershell
$gamePath = 'C:/Program Files (x86)/Steam/steamapps/common/Stardew Valley'
$scratchPath = Join-Path $env:USERPROFILE 'Machine Exhaust/Rad Herring/Wrenches'
dotnet build './Source/Wrenches/Wrenches.csproj' -c Release "-p:GamePath=$gamePath" "-p:BaseIntermediateOutputPath=$scratchPath/obj/" "-p:OutputPath=$scratchPath/bin/"
```

The output is `LocalSoup.RadHerring.Wrenches.dll` in that scratch `bin` folder.
Keep Stardew closed while deliberately replacing the included helper DLL with
your build. The game and SMAPI assemblies are compile-time references from
your own game installation; the pack does not redistribute them. The included
source matches this preview; the repository keeps subsequent changes in its
ordinary Git history rather than separate version-named source folders.

## What is still being finished

An earlier private preview received the provider-absent catch, letter and one
whole prank in a real farm. The current sound-switch/diagnostic-copy candidate
has not yet had that full outing. Normal BETAS play, interrupted catches, the
other choice orders, long translation wrapping, and the repaired switch's
actual sound behaviour remain on the development checklist.

The compatibility baseline is stated above; wider version targets and complete
game trials are still being received. This preview is for trying and changing
the construction, not a claim that every route and save combination has been
played.
