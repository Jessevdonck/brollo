# Development

[web/README.md](../web/README.md) explains how the page is made.

## Tests

```
dotnet test
npm test --prefix web
node --test tools/extension/server.test.js
```

In Windows PowerShell, type `npm.cmd` instead of `npm`. Tests that need a model are skipped when it is not in `models/`.

GitHub runs these tests on Windows and macOS for every pull request and every change of `main`, without the models. Only make a release from
a version that passed, and run the tests with the models before it.

## Search from the console

To try the search on a folder of photos and videos (without a folder, it uses the test photos):

```
dotnet run --project src/Brollo.Cli -- "C:\path\to\photos"
```

The first run analyzes every file and stores the result in `index/`, one file per media folder.
Later runs only analyze new and changed files. Delete the file to start over.

It hides files that score below 0.035, or below 60% of the best score. Add another minimum after the folder, such as
`0.05`, to change the first number.

## Folders

| Folder | Content |
| --- | --- |
| `src/Brollo.Api` | Local web API that scans the media folder and answers searches |
| `src/Brollo.Cli` | Console app to try the search |
| `src/Brollo.Descriptions` | Describes videos with a model in Ollama |
| `src/Brollo.Embeddings` | Turns photos and text into comparable embeddings |
| `src/Brollo.Faces` | Finds faces in photos and turns them into embeddings |
| `src/Brollo.Indexing` | Keeps what was found in a media folder up to date in SQLite: embeddings and speech |
| `src/Brollo.Places` | Finds the city, region and country of a position |
| `src/Brollo.Search` | Finds the best files and video moments for an embedding |
| `src/Brollo.Speech` | Turns the speech in videos into text with Whisper |
| `src/Brollo.Translation` | Translates a Dutch search to English |
| `src/Brollo.Video` | Reads frames and sound from videos with FFmpeg and picks the useful frames |
| `tests/Brollo.Api.Tests` | Tests for the API |
| `tests/Brollo.Descriptions.Tests` | Tests for describing videos |
| `tests/Brollo.Embeddings.Tests` | Compares the .NET output with the Python reference |
| `tests/Brollo.Faces.Tests` | Tests for finding and comparing faces |
| `tests/Brollo.Indexing.Tests` | Tests for the media index |
| `tests/Brollo.Places.Tests` | Tests for finding places |
| `tests/Brollo.Search.Tests` | Tests for ranking and grouping the results |
| `tests/Brollo.Speech.Tests` | Tests for turning speech into text |
| `tests/Brollo.Translation.Tests` | Tests for translating searches |
| `tests/Brollo.Video.Tests` | Tests for reading and picking frames |
| `tests/reference` | Test photos, portraits, a speech recording and the values Python produced for them |
| `web` | The search page, made with Angular |
| `tools/desktop-shortcut` | Starts Brollo on Windows from a shortcut on the desktop |
| `tools/embedding-reference` | The Python script that exports the model and the reference |
| `tools/extension` | Connects a desktop app with an AI assistant to Brollo |

`src/Brollo.Indexing` has a folder for each function:

| Folder | Content |
| --- | --- |
| `Database` | The SQLite file, its updates and its copies |
| `Media` | The photos and videos in the index, with their frames |
| `Scanning` | Finds new, changed, moved and removed files and makes them searchable |
| `Analyses` | Runs the analyses that come after a scan |
| `Details` | When and where a file was made |
| `People` | Faces, and the people they belong to |
| `Places` | The names of places, and estimates for files without a position |
| `Texts` | Speech and descriptions of videos |

So does `src/Brollo.Api`. Only `Program`, `BrolloApp` and `LibraryOptions` are not in a folder:

| Folder | Content |
| --- | --- |
| `Assistants` | The MCP server for AI assistants |
| `Desktop` | What the installed app needs on Windows and macOS, such as the icon next to the clock |
| `Endpoints` | The addresses of the API |
| `Folders` | Choosing the media folder, and finding files in it |
| `Indexing` | Runs the scan and the analyses in the background |
| `Models` | Finds and downloads the models |
| `Pages` | Knows whether a page is still open |
| `Search` | Searches and filters the library |
| `Thumbnails` | Makes and keeps the thumbnails |

Rules for new code:

- Projects depend on each other in one direction. `Brollo.Faces`, `Brollo.Video`, `Brollo.Speech` and the other basic
  projects never use `Brollo.Indexing` or `Brollo.Api`.
- Only make a new project for a technique that stands on its own, with its own packages or models. Otherwise a folder is
  enough.
- Give a folder the name of a function, not a collection such as `Helpers`, `Services` or `Utils`.
- A namespace has the same name as its folder.

## Make the installer

This makes the installer for Windows in `artifacts/installer`:

```
powershell -ExecutionPolicy Bypass -File tools/installer/build.ps1 -Version 0.1.0
```

It downloads FFmpeg (178 MB), the Visual C++ runtime (3 MB) and the tool that packs the installer (147 MB) once. Keep
the files of the version before it in the folder, so the update to the new version stays small.

For a release, upload the files of the new version in `artifacts/installer` to the newest release on GitHub, together
with `Brollo.mcpb` from [the extension](#make-the-extension). The website links to `Brollo-Setup-<version>.exe` and
`Brollo.mcpb` in the latest release.

The models are in their own release `models-1`, with names such as `places.cities1000.txt`. Do not mark that one as the
latest release, because the app looks there for updates. Put `LICENSE`, `THIRD-PARTY-NOTICES.md` and
`licenses/Apache-2.0.txt` in it too.

The app is installed in `%LocalAppData%\BrolloApp`. Its data stays in `%LocalAppData%\Brollo`, and removing the app
asks whether that has to go too.

To test the app without tabs opening in your browser, set the environment variable `Library__OpensPage` to `false`.

## Make the app for a Mac

This only works on a Mac. GitHub does it for you: start the workflow **Mac app** with the version, and download `mac`
from the result. It also installs the app on two versions of macOS, lets it scan and search, and updates it from an
older version. On your own Mac, with .NET, Node.js, `meson`, `ninja` and `jq`:

```
tools/installer/mac/build.sh 0.1.0
```

Add these files to the same release as the ones for Windows: `Brollo.dmg`, `Brollo-<version>.dmg`,
`releases.osx-arm64.json` and the `.nupkg` with the new version. The app looks for updates in the latest release, so
every release needs them.

The app is signed without a name, because it has no account at Apple. So macOS blocks it until someone allows it in
**System Settings**. FFmpeg is built from its source, without the parts under the GPL.

## Make the extension

This makes `artifacts/extension/Brollo.mcpb`:

```
powershell -ExecutionPolicy Bypass -File tools/extension/build.ps1
```

It passes everything on to the MCP server of Brollo and uses no packages. `tools.json` has the tools it shows while
Brollo is not running. A test compares it with `MediaTools`.

For a new version, raise `version` in `tools/extension/manifest.json`.
