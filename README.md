# LUMOS-App-Notes

Plain-text note-taking application for [LUMOS](https://github.com/Open-System-Query/lumos).

[![License: GPL-3.0-only](https://img.shields.io/badge/License-GPL--3.0--only-blue.svg)](LICENSE)

<p>
  <img src="docs/media/preview.png" alt="LUMOS Notes" width="280" />
</p>

---

## Features

- Create, view, edit, and delete plain-text notes with the system on-screen keyboard.
- Lists notes in a scrollable index with automatic saving.
- Adapts cleanly to Light and Dark themes and the active LUMUI presentation.

## Manifest

| Field | Value |
| --- | --- |
| **App ID** | `notes` |
| **Category** | Productivity |
| **Permissions** | `storage.files` |
| **SDK Services** | `Display`, `System` |

## Storage

- `/data/lumos/notes/`: saved plain-text note files

## Building

Built independently against `LUMOS.Sdk` and packaged as a `.lumos` app:

```sh
# Standalone check
dotnet build Source/LUMOS.App.Notes/LUMOS.App.Notes.csproj -c Release

# Package and install over USB
ldb pack . ./notes.lumos
ldb install ./notes.lumos
```

## License

GPL-3.0-only. See [LICENSE](LICENSE).
