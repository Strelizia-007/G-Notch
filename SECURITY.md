# Security

## Supported versions

Only the newest version on `beta` gets fixes.

## Report a problem

Please don't open a public issue. Use [Report a vulnerability](https://github.com/Strelizia-007/G-Notch/security/advisories/new) on the Security page, and say what you did, what happened and which version you use. This is a free project kept up in spare time, so an answer can take some days.

## What to look at

| Part | Meant to hold |
|---|---|
| Phone sharing, port 47616 | Off by default. Only devices on the same network with the secret code, only ordinary file types, only into one folder |
| Chrome helper, port 47617 | Browser extensions on this PC only, never websites |
| Frame rate | Adds your account to Windows' Performance Log Users group, only after you allow it |

Known limit: phone sharing uses plain HTTP, so someone on the same Wi-Fi with the right tools could read what is sent. See [Phone sharing](docs/phone-sharing.md) and [Privacy](docs/privacy.md).
