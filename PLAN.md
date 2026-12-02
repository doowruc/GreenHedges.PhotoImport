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
2. **Pull** from a source into staging, copying only what the index doesn't know.
3. **Triage:** anything without a camera make or model (screenshots, saved images, app exports) goes to
   `NoCamera/`, for a quick look in Finder (Quick Look) and the bin.
4. **Shift times** for a batch whose camera clock was wrong (a time zone not set on holiday): `+/-N` hours (or
   minutes), on photos and videos, before renaming.
5. **Rename and re-date:** the pattern above; file modified and created dates set to the date taken.
6. **Pair Live Photos:** each Live Photo's video next to its picture.
7. **File by hand** in Finder: Pictures/year or Pictures Extra/category. This is the judgement step, and stays
   manual (a "file to…" helper could come later).

## Knowing what's already there

The index holds, for every file on both shares: path, size, modified time, a whole-file hash, a hash of its last
64 KB, and its original name, camera model and date taken (from the file name where it follows the pattern, else
from its metadata). Only new or changed files (by path, size and modified time) are re-read on each run; the first
run reads everything once (about 1-2 hours over SMB), in the background.

A source file is "already there" by the first of these that matches:

1. **Whole-file hash:** an exact copy.
2. **Size and end-of-file hash:** the same picture with its metadata rewritten (times shifted, tags written). In
   JPEG and RAW files the metadata is at the start and the image data at the end. *To check on real HEIC and MOV
   files before relying on it; their layout varies.*
3. **Original name, camera model, date taken within a day:** probably the same photo, times shifted. Not skipped:
   copied to `Probably/` for a look, since iPhone names wrap after `IMG_9999`.

Clock drift on its own needs nothing: the card and the filed copy carry the same wrong time.

## Sources

- **Folders and camera cards:** a path.
- **iPhone and iPad, version 1:** Image Capture (or Photos) exports everything to a folder, then that folder is the
  source.
- **iPhone and iPad, later:** Apple's ImageCaptureCore framework lists the device's files (name, size, date) so
  that only new ones are downloaded. Worth it only if version 1's whole-device export is too slow.

## Rename and dates in detail

As in the old batch files and scripts, with exiftool:

- **Photos:** name from `DateTimeOriginal` and `Model`; `FileModifyDate` and `FileCreateDate` from `DateTimeOriginal`.
- **Videos:** name and dates from QuickTime `Keys:CreationDate` (which carries its time zone) and `Keys:Model`, with
  fallbacks to `QuickTime:CreateDate` (UTC) for cameras that don't write the Keys tags.
- **Time shifts:** `AllDates` for photos; `QuickTime:AllDates` (with `-api QuickTimeUTC`) and the Keys date for
  videos; `OffsetTime*` left alone unless asked.
- **No date taken:** left unrenamed, in `NoDate/`, reported.
- **Name clashes** (two files in the same second with the same original name): the second gets a `-1` suffix and is
  reported.
- **Formats** to handle: JPEG, HEIC, Panasonic RW2, Nikon NEF and other RAW, MOV, MP4, MTS.

## Live Photos

The existing iPhoneLivePhotoMatcher (a scratch tool) moves each `(IMG_nnnn).MOV` into the pictures folder beside the
picture with the same original name, and stops on duplicates or a video with no picture. Folded in here, it pairs by
Apple's content identifier instead (`ContentIdentifier` in both the picture's maker notes and the video's Keys),
which survives renaming and `IMG_9999` wrapping, and falls back to the original name.

## Shape

- **.NET 10 command-line app**, `photo-import`, with commands for each step (`index`, `pull`, `shift`, `rename`,
  `pair`) and one that runs the usual sequence. A small GUI only if the command line proves awkward.
- **exiftool** does the metadata work, run in batches with `-stay_open` so it starts once, not once per file.
- **The index** in SQLite, in `~/Library/Application Support/`.
- **Settings** (share mount points, staging folder): a settings file outside the repository, with a committed
  example. Personal details in the private notes repository only.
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
2. The index and the three matching rules, with a test of rule 2 on real HEIC and MOV files.
3. `pull` from a folder, with triage.
4. `rename` and `shift`.
5. `pair` (Live Photos).
6. The whole sequence as one command; first real import alongside the old scripts to compare.
