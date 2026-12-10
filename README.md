# GreenHedges.PhotoImport

A Mac tool for bringing new photos and videos into a library kept as folders on file shares, in the spirit of
Picasa's old import: plug in a phone, a camera card or a folder, and get only what the library doesn't already have,
with screenshots and the like set aside, renamed and dated from when each was taken
(`yyyymmdd-hhmmss-<model>-(<original name>).<ext>`), and each iPhone Live Photo's video kept beside its picture. Filing
into the library stays a job for a person, in Finder.

**Status:** every command works (`index`, `check`, `pull`, `shift`, `rename`, `pair`); one command for the usual
sequence is next. The design and the order of
work: [PLAN.md](PLAN.md).

## Commands

| Command | Does |
|---|---|
| `photo-import index` | Lists the library's shares and updates its index of what's there (fingerprints, original names, dates) |
| `photo-import check <folder> [--all]` | Says which photos and videos in a folder are already in the library, and how it knows; copies and changes nothing |
| `photo-import pull <folder>` | Copies what the library doesn't have into staging; no camera make or model → `NoCamera/`, probably in the library → `Probably/` |
| `photo-import shift <±h[:mm]> <path...>` | Shifts the date taken of staged files or folders, for a camera clock left on the wrong time zone |
| `photo-import rename [path...]` | Renames staged files to `yyyymmdd-hhmmss-model-(original).ext` and sets their file dates to the date taken |
| `photo-import pair [path...]` | Keeps each Live Photo's video beside its picture and moves videos of their own to `Videos/` |

It only ever reads the library's shares; staging is the only place it writes.

## Needs

- macOS, the .NET 10 SDK (pinned in `global.json`) and [ExifTool](https://exiftool.org/) (`brew install exiftool`).
- The library's shares mounted over SMB.
- Your settings: copy `config.env.example` to `~/.config/photo-import/config.env` (or set `PHOTO_IMPORT_CONFIG` to
  another path) and fill it in.

## Build and test

```bash
dotnet build   # warnings are errors (Directory.Build.props)
dotnet test
dotnet run --project src/GreenHedges.PhotoImport -- help
```

Package versions are in `Directory.Packages.props` (central package management). CI (`.github/workflows/ci.yml`)
builds and tests every pull request and `main`.

## Contributing

- Never commit to `main`: one branch and pull request per change, merged with a merge commit only on green CI, then
  the branch deleted. A local guard blocks pushes to `main` and force pushes; turn it on once per clone with
  `git config core.hooksPath .githooks` (one-off override: `ALLOW_PROTECTED_PUSH=1 git push …`).
- This repository is public. No personal photos, share or host names, paths or other personal details in files,
  commits, pull requests or issues; tests make their own sample files.

## Licence

[MIT](LICENSE)
