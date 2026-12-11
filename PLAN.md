# Photo import: plan

A Mac tool that brings back the import workflow Picasa used to give: plug in a phone, camera card or folder, get only
the photos and videos the library doesn't already have, sorted out from screenshots and the like, renamed and dated
consistently, ready to file by hand.

## Why

Picasa's import knew every photo already in the library, so it brought in only the new ones, quickly, wherever they
had since been filed. After it, a few exiftool batch files renamed and re-dated the files, and a small tool kept each
iPhone Live Photo's video beside its picture. Nothing current does all of that:

- **Lightroom Classic** checks for duplicates against its catalogue on import, but is a subscription and very heavy
  for one screen.
- **digiKam** renames well, but its "already downloaded" list is its own download history, not what's on the
  shares.
- **Immich, PhotoPrism** de-duplicate by hash, but keep photos in their own layout, not ours.
- **LightCraft** (alpha, free) has no video or HEIC support, and its network-share imports are unreliable.

## The library

Two shares on the file server, mounted on the Mac over SMB:

- **Pictures**: one folder per year, for photos the family sees (and the TVs, through Plex).
- **Pictures Extra**: one folder per category, for the rest: hobbies no one else wants to see, and a "Test Pics"
  folder of junk and odds kept only so that import skips them next time.

Filed files are named `yyyymmdd-hhmmss-<model>-(<original name>).<ext>`, from the date taken, and their file dates
are set to it. Older files may not follow the pattern.

## The workflow

1. **Index** the library: list both shares and keep a cache (below) of what's in them.
2. **Pull** from a source into staging, copying only what the index doesn't know. Flat (a card's DCIM folders
   aren't kept), with names and last-write times kept; a name already in staging gets `_2`. Pulling again copies
   nothing twice, and the same picture twice in a source (a phone keeps every save) is copied once.
3. **Triage:** anything without a camera make or model (screenshots, saved images, app exports) goes to
   `NoCamera/`, for a quick look in Finder (Quick Look) and the bin.
4. **Shift times** for a batch whose camera clock was wrong (a time zone not set on holiday): `+/-N` hours (or
   minutes), on photos and videos, before renaming.
5. **Rename and re-date:** the pattern above; file modified and created dates set to the date taken.
6. **Pair Live Photos:** each Live Photo's video next to its picture; other videos to `Videos/`.
7. **File by hand** in Finder: Pictures/year or Pictures Extra/category. This is the judgement step, and stays
   manual (a "file to…" helper could come later).

## Knowing what's already there

The index (SQLite, on the Mac) holds, for every photo and video on both shares: path, size, last-write time, a
fingerprint (below), and the date taken, camera model and original name parsed from its name where it follows the
filed pattern. Only new or changed files (by size and last-write time) are read again on each run. Listing both
shares takes about a minute over SMB; the first run also reads 64 KB of each file.

A source file is "already there" by the first of these that matches:

1. **Name:** its date taken (from its metadata) and original name match a filed name, within 2 seconds (some filed
   names are a second off the date taken). Free: needs only the listing. Matches about 94% of a real iPhone import.
2. **Fingerprint:** its picture or video data matches a library file's, whatever either is called. Catches files
   filed before the naming pattern (about a third of the library), renamed ones, and copies whose times were
   shifted after filing. Exact copies match too, so there's no whole-file hash: it would mean reading all 220 GiB.
3. **Probable:** same original name and camera model, taken within a day. Not skipped: copied to `Probably/` for a
   look, since iPhone names wrap after `IMG_9999`.

Clock drift on its own needs nothing: the card and the filed copy carry the same wrong time.

**The fingerprint**, tested on real files shifted an hour with exiftool. Every whole-file hash changed, and most sizes
(HEIC +4 bytes, JPEG and RW2 -12 to -17 KB), so size is no part of it:

- **Photos (JPEG, HEIC, RAW) and anything else:** a hash of the last 64 KB. The metadata is at the start, so the end
  is image data: unchanged by the shift for JPEG, HEIC and RW2.
- **MOV and MP4:** a hash of the first 64 KB of the media data (the largest `mdat` box), and its length. iPhone videos
  keep their metadata (`moov`) after the media data, and exiftool moves it in front when it rewrites a date, so the
  end of the file changes; the media data doesn't.
- MTS and AVI: exiftool can't write them, so they never change.

Left out of the index and of sources: sidecars and system files (`.xmp`, `.aae`, `.ini`, `Thumbs.db`, dot files).

## Sources

- **Folders and camera cards:** a path.
- **iPhone and iPad, version 1:** Image Capture (or Photos) exports everything to a folder, then that folder is the
  source.
- **iPhone and iPad, later:** Apple's ImageCaptureCore framework lists the device's files (name, size, date) so
  that only new ones are downloaded. Worth it only if version 1's whole-device export is too slow.

## iCloud Photos

With **Optimise iPhone Storage** on, a phone keeps only some originals, and Image Capture can copy only those: an
import from the phone silently misses the rest. Photos on the Mac knows every item, downloaded or not, by its
original file name and date taken, so `photo-import photos` compares that list with the index:

- **In the library:** the same original name (and kind: a HEIC filed as a JPEG counts), taken within 2 seconds.
- **In the library, taken in another time zone:** the same, a whole number of hours apart (up to 14). The library has
  the camera's local time; Photos converts to the Mac's time zone.
- **Unclear:** the same name within a day otherwise; listed.
- **Not found:** the rest, by month, with sizes. By name only, as content needs the file: something filed under another
  name shows as not found, and `import` then finds it by content. It errs towards exporting too much, never too little.

`--album <name>` puts the not-found items in a new album (never one that exists), to export with **File → Export →
Export Unmodified Original** and `import`. It reads Photos through AppleScript (macOS asks once to let the terminal
control Photos); making that album is the only change it can make there, and it changes nothing in the library.

On a real library of 3,623 items it took 3 seconds: 1,250 in the library, 702 in another time zone, 3 unclear and 1,668
not found (8 GB); importing their export found 184 of those already filed under other names.

## Rename and dates in detail

`rename` and `shift` change files in staging only (paths elsewhere are refused). `rename` works on all of staging
but `NoCamera/` unless given paths; `shift` needs paths, since staging can hold several cameras and only one is wrong.

- **Name:** `yyyymmdd-hhmmss-<model>-(<original name>).<ext>`, the extension as it was. The model is `Model`, or
  `Make` without one; `/`, `:` and `\` become `-`. A file already named this way keeps its original name, so `rename`
  can run again (after a shift, say).
- **Date taken, photos:** `DateTimeOriginal`.
- **Date taken, videos:** `Keys:CreationDate` (iPhones: local time), then `QuickTime:CreateDate` (cameras write local
  time; phones without the Keys date write UTC, so their names come out in UTC), then `DateTimeOriginal`. The
  QuickTime dates come first because they're the ones a shift can change: exiftool can't write the EXIF block
  Panasonic puts in its MP4s, and silently leaves it.
- **File dates:** last-write and created set to the date taken (as local time on the Mac).
- **Time shifts** (`shift ±h[:mm]`, up to 48 hours): `AllDates` for photos (EXIF `DateTimeOriginal`, `CreateDate`,
  `ModifyDate`); `QuickTime:Time:All` for videos (the QuickTime and track dates and the iPhone's Keys date). Tested
  on real HEIC, JPEG, MOV and MP4: GPS times (UTC) and `OffsetTime*` are left alone, as they should be. Cameras'
  unset `0000:00:00` dates can't be shifted, and exiftool's warning about them is dropped.
- **No date taken:** moved to `NoDate/`, unrenamed, reported.
- **No camera make or model** (outside `NoCamera/`): left unrenamed, reported.
- **Name clashes** (same second, same original name, same model): the second file is left as it was and reported,
  for a look; a suffix would break the pattern.
- **Formats:** tested on JPEG, HEIC, MOV and MP4 (real files) and RW2 (shift only). exiftool can't write MTS or
  AVI, so a shift reports them as not shifted; whether their dates read well enough to rename is untested.

## Live Photos

The library keeps a Live Photo's video beside its picture in the year folders, and videos of their own mostly in
Pictures Extra's Videos folder. Staging is flat, so `pair` (after `rename`) sorts videos that way:

- **A Live Photo's video stays beside its picture**, found by Apple's content identifier (`ContentIdentifier`,
  shared by the picture's maker notes and the video's Keys), else by the same original name in the same folder
  (unless both have identifiers and they differ). A video parted from its picture in staging is moved to it.
- **A video of its own goes to `Videos/`.**
- **A Live Photo's video whose picture is already in the library** (same original name, taken within 2 seconds, by
  the index) stays put and is reported with the picture's path, to be filed beside it.
- Names are left alone (a pair's names can be a second apart, as they are in the library); running it again
  changes nothing.

On a real iPhone import, every Live Photo video (137) shared an identifier with its picture, one of them under a
different name; the 48 videos of their own had none. This replaces the old iPhoneLivePhotoMatcher, which moved
videos from a `MOV/` folder to `PIC/` by original name.

## Shape

- **.NET 10 command-line app**, `photo-import`, with commands for each step (`index`, `pull`, `shift`, `rename`,
  `pair`) and one that runs the usual sequence. A small GUI only if the command line proves awkward.
- **exiftool** does the metadata work, given the files in a list so it starts once per batch, not once per file.
  Never with `-fast`, which stops before an iPhone video's metadata at the end of the file.
- **The index** in SQLite, in `~/Library/Application Support/photo-import/`.
- **Settings** (the library's folders, the index): `~/.config/photo-import/config.env`, with `config.env.example` in
  the repository as the template. Personal details in the private notes repository only.
- **Never changes the shares:** it only reads them. Staging is the only place it writes.
- **Tests** for the naming, the matching rules and the Live Photo pairing, against small sample files made in the
  tests (no personal photos in the repository).

## Later, maybe

- When the photos move to the home server's own drives, a nightly index job there, which the Mac reads, instead of
  hashing over SMB.
- Suggest a time shift by comparing a camera's photos with the iPhone's from the same day (the phone's clock is
  right).
- The "file to…" helper for step 7.

## Steps

1. Repository set-up: solution, CI, README, CLAUDE.md.
2. The index and the three matching rules, with a test of rule 2 on real HEIC and MOV files. Done: `index`, and
   `check <folder>`, which reports what's already there without copying anything.
3. `pull` from a folder, with triage. Done: staging is `STAGING` in the settings (default `~/Pictures/Process`).
4. `rename` and `shift`. Done.
5. `pair` (Live Photos). Done.
6. The whole sequence as one command; first real import alongside the old scripts to compare. Done: `import` (one folder or several, indexed once);
   compared below. The first real imports (four folders) went
   into staging as expected.

## Compared with the old scripts

812 files sampled from three real imports (a phone's, two cameras'), one copy renamed by the old scripts' exiftool
commands and one by `rename`:

- **790 names identical.**
- **The rest are by design:** 16 with no date taken, which the old scripts left as they were, go to `NoDate/`; 2
  camera MP4s, which the old scripts couldn't rename (they had no Keys tags), now are; 4 saved images with a date
  but no camera, which the old scripts named `date-(original)`, are left (in an import, they'd be in `NoCamera/`).
- **Against the library:** 756 of the new names are already on the shares, exactly (those photos were imported
  before, by the old scripts), and `check` matches the same 756 by name.
