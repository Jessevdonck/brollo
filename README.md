<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/logo-dark.svg">
  <img src="docs/logo-light.svg" alt="" width="112">
</picture>

# Brollo

Find any moment in your own photos and videos by typing what you remember, all on your own computer.

[![Website](https://img.shields.io/badge/website-brollo.jessevdonck.com-6e6e73?labelColor=2c2c2e)](https://brollo.jessevdonck.com)
[![Tests](https://img.shields.io/github/actions/workflow/status/Jessevdonck/brollo/tests.yml?branch=main&label=tests&labelColor=2c2c2e)](https://github.com/Jessevdonck/brollo/actions/workflows/tests.yml?query=branch%3Amain)
[![Release](https://img.shields.io/github/v/release/Jessevdonck/brollo?label=release&labelColor=2c2c2e&color=6e6e73)](https://github.com/Jessevdonck/brollo/releases/latest)
[![License](https://img.shields.io/github/license/Jessevdonck/brollo?label=license&labelColor=2c2c2e&color=6e6e73)](LICENSE)
![Platform](https://img.shields.io/badge/platform-Windows%20%7C%20macOS-6e6e73?labelColor=2c2c2e)

[![Download for Windows or Mac](docs/download.svg)](../../releases/latest)

<picture>
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/screenshots/library.jpg">
  <img src="docs/screenshots/search.gif" alt="Typing &quot;blowing out candles&quot; finds a video and opens it at that moment">
</picture>

</div>

- Finds photos, and the exact moment in videos, by what they show, such as "hiking in the forest"
- Filters by date, and by photo or video
- Never changes your files

[Optional](docs/optional-features.md): search by spoken words, people, places, in Dutch, or in descriptions of videos.

## On a Mac

Brollo needs an Apple chip (M1 or newer) and macOS 14 or later. Open `Brollo.dmg` and drag Brollo to **Applications**.
macOS blocks it the first time, because Apple has not checked it. Open it once, choose **Done**, then open
**System Settings** > **Privacy & Security**, scroll down and choose **Open Anyway**.

Brollo searches folders. To search photos that are in the Photos app, export them to a folder first.

## Run from source

You need [Git](https://git-scm.com/downloads), the [.NET 10 SDK](https://dotnet.microsoft.com/download),
[Node.js](https://nodejs.org) 24 or later, [FFmpeg](https://ffmpeg.org/download.html) on the PATH and
[uv](https://docs.astral.sh/uv/getting-started/installation/).

1. Get the code:

   ```
   git clone https://github.com/Jessevdonck/brollo.git
   cd brollo
   ```

2. Create the search model once. This downloads about 1.5 GB, plus the Python packages it needs:

   ```
   uv run --project tools/embedding-reference tools/embedding-reference/generate_reference.py --models-only
   ```

3. Start Brollo. The first time, this also builds the page, which takes about a minute:

   ```
   dotnet run --project src/Brollo.Api
   ```

4. Open http://localhost:5210 and choose the folder with your photos and videos.

On Windows, this makes a shortcut on your desktop for the next time:

```
powershell -ExecutionPolicy Bypass -File tools/desktop-shortcut/create.ps1
```

## More

- [Optional features](docs/optional-features.md)
- [Settings](docs/settings.md)
- [API and AI assistants](docs/api.md)
- [Development](docs/development.md)

## License

[MIT](LICENSE). The models and libraries have [their own licenses](THIRD-PARTY-NOTICES.md).
