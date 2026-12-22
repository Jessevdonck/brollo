# Brollo

Search your own photos and videos by typing what you remember, such as "hiking in the forest". Everything runs on your
own computer.

[![Download for Windows](docs/download.svg)](../../releases/latest)

![The search bar above a grid of photos](docs/screenshots/library.jpg)

- Finds photos, and the exact moment in videos, by what they show
- Filters by date, and by photo or video
- Never changes your files

[Optional](docs/optional-features.md): search by spoken words, people, places, in Dutch, or in descriptions of videos.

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

3. Build the page. In Windows PowerShell, type `npm.cmd` instead of `npm`:

   ```
   npm ci --prefix web
   npm run build --prefix web
   ```

4. Start Brollo:

   ```
   dotnet run --project src/Brollo.Api
   ```

5. Open http://localhost:5210 and choose the folder with your photos and videos.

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
