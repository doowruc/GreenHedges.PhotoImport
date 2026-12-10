# GreenHedges.PhotoImport

A .NET 10 command-line tool for the Mac (`photo-import`) that imports new photos and videos into a library of folders
on SMB shares: skip what's already there, set aside non-camera images, shift wrong clocks, rename and re-date from the
date taken, pair Live Photos. The design, the matching rules and the order of work are in `PLAN.md`; read it before
planning a change, and keep it current when a decision changes.

## Build and test

```bash
dotnet build   # warnings are errors (Directory.Build.props)
dotnet test    # all must pass
```

- One solution, `GreenHedges.PhotoImport.slnx`: the tool in `src/GreenHedges.PhotoImport/`, tests in `tests/`.
- Package versions live in `Directory.Packages.props` (central package management); project files have no versions.
- CI (`.github/workflows/ci.yml`) builds and tests on each PR and on `main`, on Linux with exiftool installed.
- When fixing a bug, add a test that fails without the fix.
- Metadata work goes through exiftool (installed on the Mac with Homebrew), not a .NET metadata library.

## The library is read-only

- The tool must never write to, rename in or delete from the library's shares: only read them. Staging is the only
  place it changes files. Treat any code path that could write to a library path as a bug.
- Tests make their own small sample files from the generated images in `tests/.../Samples` (a blank 8x8 JPEG, and a
  noise JPEG over 64 KB for fingerprint tests), writing tags with exiftool; never use real photos.

## Git and pull requests

- Never commit to `main`: one branch and PR per change. Merge only on green CI, with a merge commit, then delete the
  branch (GitHub deletes it on merge; delete the local copy too). I usually review the PR first.
- Commit messages and PRs end with Claude's attribution lines.

## Public repository, private notes

- This repository is public. Nothing personal goes in files, commit messages, PRs or issues: names, hosts, share names
  and mount points, folder categories, cameras' serial numbers, locations, or photos.
- Personal details live in the private notes repo `GreenHedges.PhotoImport.Notes`, cloned into `notes/` (git-ignored);
  it commits straight to `main`. The tool's settings live outside the repository, in
  `~/.config/photo-import/config.env` (`config.env.example` is the committed template).

## Editing files

- When suggesting a command that edits a file, use `ttt` (never `nano`, `vim` or another editor).
