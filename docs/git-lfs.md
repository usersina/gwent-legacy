# Git LFS

[Docs](README.md) › Git LFS

## Contents

- [What is in LFS](#what-is-in-lfs)
- [Setting up](#setting-up)
- [Working with it](#working-with-it)
- [Adding a file type](#adding-a-file-type)
- [When something looks wrong](#when-something-looks-wrong)
- [In the release workflow](#in-the-release-workflow)
- [The history rewrite](#the-history-rewrite)

## What is in LFS

The game's binary assets (the card art, the maps, the music, the fonts) are stored with [Git LFS](https://git-lfs.com):
Git keeps a pointer of about 130 bytes for each of them, and the files themselves are downloaded from GitHub's LFS
storage on checkout, only in the versions the checkout needs. The repository's own history is about 4 MB; the assets of
the current version are about 335 MB.

[`.gitattributes`](../.gitattributes) lists what goes to LFS, by extension and in either case (`background.PNG` too):

| Kind | Extensions |
| --- | --- |
| Images | `png` `jpg` `jpeg` `gif` `psd` `tga` `tif` `tiff` `bmp` `exr` `hdr` `webp` `ico` |
| Audio | `mp3` `wav` `ogg` `aif` `aiff` `flac` |
| Fonts | `ttf` `otf`, and TextMesh Pro's font assets (`*SDF.asset`) |
| Models and video | `fbx` `obj` `blend` `mp4` `mov` `webm` |
| Documents and archives | `pdf` `zip` `unitypackage` |

Everything Unity writes as text stays in Git: `.meta` files, scenes, prefabs, materials, ScriptableObject `.asset`s,
UXML and USS. They are small, and they are diffed and merged line by line. The one exception is the TextMesh Pro font
assets: text, but each one about 2 MB of glyph atlas that no one reads in a diff.

## Setting up

Once per computer, install Git LFS and its Git hooks:

```bash
# Arch: pacman -S git-lfs · Debian/Ubuntu: apt install git-lfs · macOS: brew install git-lfs · Windows: in Git for Windows
git lfs install
```

Then clone as usual: `git clone` fetches the LFS files of the checked-out commit along with it.

A clone made before LFS was set up holds pointers where the assets should be: run `git lfs pull` in it. A clone made
before [the history rewrite](#the-history-rewrite) can't be pulled into: clone again.

## Working with it

Nothing changes day to day. Add, commit, push, pull, switch branches as before: the LFS filter turns a tracked file into
its pointer on `git add` and back into the file on checkout, and `git push` uploads the new LFS files before the commits.

Useful commands:

| Command | What it does |
| --- | --- |
| `git lfs ls-files` | The files in LFS at the current commit (`-s` with their sizes) |
| `git check-attr filter -- <path>` | Whether a path goes to LFS (`filter: lfs`) |
| `git lfs status` | What is staged, and whether as a pointer (LFS) or as a file (Git) |
| `git lfs pull` | Downloads the missing LFS files of the checkout and puts them in place |
| `git lfs prune` | Deletes local copies of LFS files no recent commit needs, to save disk |
| `git lfs fsck` | Checks the local LFS files against their pointers |

## Adding a file type

Before the first file of a new binary type is committed, add its extension to `.gitattributes`, in either case, next to
its kind, and commit the two together:

```gitattributes
*.[aA][sS][eE][pP][rR][iI][tT][eE] filter=lfs diff=lfs merge=lfs -text
```

(`git lfs track "*.aseprite"` writes the same line, without the case matching.) To move files of that type already in
Git to LFS, `git add --renormalize .` and commit: the history keeps the earlier versions in Git, which only
[a rewrite](#the-history-rewrite) can change.

## When something looks wrong

- **Unity shows a texture as missing or a sound as broken**, and the file is about 130 bytes starting with
  `version https://git-lfs.github.com/spec/v1`: it is a pointer, not the file. Git LFS was not installed, or the download
  failed. Run `git lfs install` then `git lfs pull` (with the editor closed, or reimport the files after).
- **A binary file ended up in Git**: `git lfs migrate info --everything` lists what is still in Git by extension, the
  largest first.
- **`git push` fails while uploading LFS objects**: GitHub's LFS storage or bandwidth quota (Settings › Billing) may be
  used up.

## In the release workflow

The tests and the five builds of the [release workflow](builds-and-releases.md#releases) need the assets; the changelog
check and the release job don't, and check out pointers only. GitHub counts every LFS download, Actions' included,
against the account's monthly LFS bandwidth, and six jobs pulling 335 MB each would use it up in a few releases. So those
jobs keep `.git/lfs` in the Actions cache, keyed on the list of LFS objects, and `git lfs pull` downloads only what the
cache lacks: a release downloads the assets again only when one of them changed, and then only the changed ones.

## The history rewrite

Before December 2026 every asset was in Git, and a clone was 525 MB of history. The whole history was then rewritten so
that every version of every file above is an LFS object:

```bash
git lfs migrate import --everything --include="*.[pP][nN][gG],*.[jJ][pP][gG],...,*SDF.asset"
```

The rewrite kept every file's content and every commit (their count, which numbers Android's builds, is unchanged), but
every commit has a new hash. The ones the repository quotes were updated (`.git-blame-ignore-revs`, the last 2019.4
commit in [Development](development.md)), but those quoted elsewhere (the `BuildStamp` of builds released before, old
issues and pull requests) point to the history before it. A clone from before it must be cloned again
rather than pulled, and a branch made on the old history must be moved over with `git rebase --onto` or redone.
