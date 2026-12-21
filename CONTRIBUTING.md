# Contributing to G-Notch

Thank you for helping. Bug reports, ideas, documentation and code are all welcome.

## Report a bug or suggest something

Open an [issue](https://github.com/Strelizia-007/G-Notch/issues/new/choose) and pick a form. Read `germu.log` before you paste from it: it can contain names of songs and files. For a security problem, follow [SECURITY.md](SECURITY.md) instead.

## Change the code

1. Fork the repository and branch from `beta`.
2. Build with `.\build.ps1`. No SDK is needed; see [Building from source](docs/building.md).
3. Run `GermuNotch.exe --selftest`, and add a check to `SelfTest` in `src/App.cs` for new logic.
4. Add a line to [CHANGELOG.md](CHANGELOG.md).
5. Open a pull request against `beta`, with a picture if something looks different.

## House rules

- **Small changes.** One subject per pull request.
- **Light.** Nothing may run while it can't be seen. Say what a new animation or timer costs.
- **No new packages** unless Windows can't do the job.
- **Private.** No tracking and no accounts. A new online service needs a line in [Privacy](docs/privacy.md).
- **C# 5**, the version of the compiler that ships with Windows.
- Artwork must be your own or free to use, and named in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). No logos or album covers.

By contributing you agree that your work is shared under the [GNU General Public License v3.0](LICENSE).
