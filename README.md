# SourceGit K

A fork of [SourceGit](https://github.com/sourcegit-org/sourcegit), the open-source Git GUI client, with a reworked look inspired by GitKraken.

![SourceGit K](./screenshots/sourcegitk.png)

## What's different from SourceGit

* Author avatars inside the commit graph bubbles, with flat, vivid lane colors.
* A clearer graph layout: each branch keeps its own column and color, and lines are straight with small rounded corners.
* Separate BRANCH / TAG, GRAPH and COMMIT MESSAGE columns, which can be reordered and resized.
* Compact branch and tag labels (one per commit, with a "+N" badge), lane-colored rows, date separators and a preview of the commit body.
* Commit details on the right, a softer dark theme and lighter text, in Open Sans.
* Your local changes are the first row of the graph, with the number of modified, added and deleted files. Click it to stage files and commit without leaving the history.
* A green "Stage" or red "Unstage" button on the file under the pointer, and one for all the changes at once.
* One click on a changed file opens its diff in place of the history (Esc closes it).
* A to-do list in each repository (Ctrl+4). Your tasks stay on your computer, in the repository's `.git` folder, and you can share any of them with your team through a `TODO.md` file to commit.
* Installs and runs next to SourceGit, with its own settings.

![Local changes as the first row of the graph, with the files to stage and the commit message](./screenshots/sourcegitk-local-changes.png)

![A commit's file diff in place of the history](./screenshots/sourcegitk-diff.png)

![The to-do list of a repository](./screenshots/sourcegitk-todo.png)

## Download

Download the file for your system from the [latest release](https://github.com/Mauricette/sourcegitk/releases/latest). [Git](https://git-scm.com/downloads) (>= 2.25.1) must be installed.

### Linux

| File                                        | For                                |
|---------------------------------------------|------------------------------------|
| `sourcegitk-<version>.linux.amd64.AppImage` | Any distribution, no installation  |
| `sourcegitk_<version>-1_amd64.deb`          | Debian, Ubuntu, Linux Mint…        |
| `sourcegitk-<version>-1.x86_64.rpm`         | Fedora, openSUSE…                  |

The ARM64 files are named `arm64` (AppImage, deb) and `aarch64` (rpm).

```shell
# AppImage
chmod +x sourcegitk-*.AppImage && ./sourcegitk-*.AppImage
# deb
sudo apt install ./sourcegitk_*.deb
# rpm
sudo dnf install ./sourcegitk-*.rpm
```

The deb and rpm packages add **SourceGit K** to the applications menu and a `sourcegitk` command.

* If the AppImage does not start, install FUSE 2 (`libfuse2`, or `libfuse2t64` on Ubuntu 24.04 and later).
* `xdg-open` (`xdg-utils`) must be installed to open folders in the file manager.

### macOS

Download `sourcegitk_<version>.osx-arm64.zip` (Apple Silicon) or `sourcegitk_<version>.osx-x64.zip` (Intel), unzip it and move **SourceGit K.app** to Applications.

The app is not signed by Apple, so macOS refuses to open it at first. Run this once in a terminal:

```shell
sudo xattr -cr "/Applications/SourceGit K.app"
```

Or try to open it once, then click **Open Anyway** in **System Settings → Privacy & Security**.

### Windows

Download `sourcegitk_<version>.win-x64.zip` (or `win-arm64`), unzip it and run `SourceGit.exe`. Use [Git for Windows](https://git-scm.com/download/win): MSYS Git is not supported.

## Settings

SourceGit K keeps its settings, downloaded avatars and crash logs apart from SourceGit's:

| OS      | Folder                                                                                      |
|---------|---------------------------------------------------------------------------------------------|
| Windows | `%APPDATA%\SourceGitK`                                                                      |
| Linux   | `${XDG_CONFIG_HOME}/SourceGitK` (settings), `${XDG_CACHE_HOME}/SourceGitK` (avatars, logs)  |
| macOS   | `~/Library/Application Support/SourceGitK`                                                  |

On its first launch, it copies the settings of SourceGit if SourceGit is installed: repositories, workspaces and preferences.

To keep everything next to the app instead (portable mode), create a `data` folder next to the AppImage or `SourceGit.exe`.

## Documentation

Everything else works as in SourceGit: see the [SourceGit README](https://github.com/sourcegit-org/sourcegit#readme) for the complete feature list, command-line arguments, AI commit messages, external tools and conventional commit types.

## Build from source

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download), then:

```shell
git clone --recurse-submodules https://github.com/Mauricette/sourcegitk.git
cd sourcegitk
dotnet run --project src/SourceGit.csproj
```

To build a standalone app for your computer, run `dotnet publish src/SourceGit.csproj -c Release -o publish` (on Linux, `clang` must be installed). The app is `publish/SourceGit`.

## Publishing a release

1. Set the version in `VERSION`: SourceGit's version followed by the SourceGit K revision, for example `2026.25.1`.
2. Commit, then push a matching tag. Its message becomes the release notes:
   ```shell
   git tag -a v2026.25.1 -m "What's new in this version"
   git push origin master v2026.25.1
   ```

GitHub Actions then builds the packages for Linux, macOS and Windows, and publishes them in a new release. The tag must match `VERSION`, otherwise no release is created.

## License

MIT, like SourceGit: see [LICENSE](LICENSE) and [THIRD-PARTY-LICENSES.md](THIRD-PARTY-LICENSES.md). SourceGit K is based on the work of SourceGit's authors and contributors.

SourceGit K is an independent project, not affiliated with or endorsed by Axosoft, LLC. GitKraken is a trademark of Axosoft, LLC, mentioned here only to describe the look this fork is inspired by.
