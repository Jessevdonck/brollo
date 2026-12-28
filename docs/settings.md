# Settings and behavior

Change a setting by adding it to the start command, such as `-- --Library:UseGpu false`, or in
`src/Brollo.Api/appsettings.json`.

## Starting and stopping

Double-click "Brollo" on the desktop, or the [shortcut](../README.md#run-from-source) of the project, to start the app
and open the page in your browser. Brollo keeps running when you close the page. Its icon next to the clock has a menu
with **Open** and **Quit**. On a Mac, that icon is in the menu bar. Windows can hide the icon behind the arrow there.
When Brollo already runs, the shortcut only opens the page. A scan that was still running when you quit continues at the
next start. Make the shortcut of the project again after moving the folder.

To stop Brollo with the page, set `Library:StopAfterPageCloses` to the time it has to wait, such as `00:00:10`. That
leaves time to reload the page. A browser can clear a tab that was in the background for long, and Brollo can't tell
that apart from closing the whole browser. So when nobody looked at the page for an hour, only closing its tab stops
Brollo, not closing the browser.

## Media folder

The API listens on `http://localhost:5210` only and scans the folder when it starts. The folder button on the page opens
another folder. You can select a folder there or paste its path, but only on the computer that runs Brollo. In the app
for Windows or Mac, **Browse** opens the folder window of the system there. Elsewhere, the page lists the folders itself.
A reverse proxy on that computer counts as the computer itself, so everyone who can use the proxy can also see the names
of your folders and open them on your screen. Every folder has its own index, so the names you gave to people are still
there when you go back to it. To always start with the same folder, add `-- --Library:MediaFolder "C:\path\to\photos"`
to the command. Leave it out to start with the folder you used last.

On a Mac, a scan skips the library of the Photos app. Export the photos in it to a folder to search them.

Click the name below an open photo or video to show the file in its folder.

## Index and scan

The indexes and the list of folders are stored in your local application data folder, unless `Library:DataFolder` says
otherwise. Thumbnails are made when they are first shown and kept next to the index, never in the media folder.
`Library:IndexPath` chooses another index for the folder in `Library:MediaFolder`. Do not use the same one for two
folders: an index follows one media folder, so a different folder replaces its content. While a scan runs, finished
files become searchable every 30 seconds, or less often in a very large library.

After that, Brollo listens to the videos, one by one. This is slow without a GPU, but the photos and videos are
already searchable. It continues where it stopped when you close the app or look for new files. Set
`Library:SpeechModelPath` if the speech model is not next to the folder of the image model. Without the model, only
speech is left out. The same goes for faces: `Library:FaceModelFolder` is the folder with both face models, and without
them only people are left out.

People and their faces are only stored in the index. When you delete a photo or video, the next scan also removes the
faces in it. A person without any faces left is removed too, together with the name you gave.

When more than half of the files are gone or different, that can also be another drive that got the same letter. Brollo
then first makes a copy of an index with names, such as `photos.names-2026-12-22-201500.backup`, and says so in the
log. It keeps the last three. To get the names back, quit Brollo, connect the right drive and give the copy the name of
the index, such as `photos.db`. Delete `photos.db-wal` and `photos.db-shm` first if they are there.

When a new version of Brollo has to change an index, it first makes a copy next to it, such as `photos.v7.backup`. An
older version can't open the changed index, so rename the copy to the name of the index to go back.

Brollo was called Framefind before. At the first start, it copies the indexes from `%LocalAppData%\Framefind`, with the
names of people in them. That folder stays as it was, so you can delete it when everything works.

## Models and GPU

Brollo looks for `models/siglip2-base-patch16-224` in your local application data folder (`%LocalAppData%\Brollo`
on Windows, `~/Library/Application Support/Brollo` on a Mac), then in the folder of the project and the folders above
it. Set `Library:ModelFolder` when the models are somewhere else.

Brollo can also download the models itself. `Library:ModelCatalog` is the file that lists them, with their size and
SHA-256 (`models.json` next to the app by default). `Library:ModelDownloadUrl` is the address of the files in that list
that have no address of their own.

On Windows, photos and video frames are analyzed on the GPU through DirectML, which needs no extra installs. When
that fails, the log says why and the CPU takes over. On a Mac, they are analyzed on the CPU. Set `Library:UseGpu` to
`false` to always use the CPU. Models created with an older version of the script only run on the CPU, so run the script
again for those. The DirectML library is not open source: it comes with its own
[Microsoft license](https://www.nuget.org/packages/Microsoft.AI.DirectML/1.15.4/License), which allows shipping it with
Windows apps.

## Privacy

The app from the installer asks GitHub at every start, and every twelve hours after that, whether there is a newer
version. It sends its version number and the type of system and processor, and nothing about you or your files. An
empty `Library:UpdateUrl` turns this off.

Your photos, videos and searches never leave your computer. Brollo also turns off the usage data that ONNX Runtime
collects for Microsoft. On Linux and macOS, ONNX Runtime can report that it started before Brollo gets to turn
this off. Set the environment variable `ORT_DISABLE_TELEMETRY=1` to prevent that too.
