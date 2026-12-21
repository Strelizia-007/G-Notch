# Building from source

> One script, no SDK.

## Build

```powershell
.\build.ps1
```

The script uses the C# compiler in `C:\Windows\Microsoft.NET\Framework64\v4.0.30319` and writes `GermuNotch.exe`. Quit G-Notch first, or the file is in use. That compiler knows C# 5: no string interpolation, no `?.`, no expression-bodied members.

## Check

| Command | Does |
|---|---|
| `GermuNotch.exe --selftest` | Runs the built-in checks and writes `%TEMP%\germu-selftest.txt` |
| `GermuNotch.exe --render C:\some\folder` | Draws every settings page and panel as a picture |
| `GermuNotch.exe --quiet` | Starts without opening the settings window |

Add a check to `SelfTest` in `src/App.cs` for new logic.

## Each update

1. Raise `App.Version` in `src/App.cs`.
2. Add the change to [CHANGELOG.md](../CHANGELOG.md) under today's date.
3. Build, run the self-test, and push to `beta`.

---

[← How it works](how-it-works.md) &nbsp;|&nbsp; [All pages](README.md) &nbsp;|&nbsp; [Troubleshooting →](troubleshooting.md)
