# API

The API listens on `http://localhost:5210`.

| Endpoint | Purpose |
| --- | --- |
| `GET /api/search?query=forest&limit=50` | Best matching files by what they show, what is said in them and their description, with the best moments for videos |
| `GET /api/search?query=Anna%20in%20the%20snow` | A name you gave someone only finds files with that person. The rest of the text searches in those files. A first name finds everyone who has it |
| `GET /api/search?query=Rose&literal=true` | Searches for the text itself, also when it is the name of a person |
| `GET /api/search/people?query=Anna%20in%20the%20snow` | The people whose names a search recognizes in this text, such as `[{"id": 3, "name": "Anna"}]` |
| `GET /api/search?person=3&person=5` | Files with all these people, newest first. Also works together with `query` |
| `GET /api/search?from=2024-07-01&to=2024-07-31` | Files made in this period, newest first. Also works together with `query` and `person` |
| `GET /api/search?place=Belgium` | Files made in this city, region or country, newest first. Also works together with the others |
| `GET /api/search?kind=Video` | Only photos (`Photo`) or videos (`Video`). Also works together with the others |
| `GET /api/search` | The newest files |
| `GET /api/search?limit=200&offset=200` | The next part of a long list. Also works together with the others |
| `GET /api/places` | The countries, regions and cities of your files, with the number of files |
| `GET /api/files/{id}/content` | The original photo or video |
| `GET /api/files/{id}/thumbnail?at=12.5&size=Small` | A JPEG of the photo, or of the video at that second (`Small` or `Large`) |
| `GET /api/files/{id}/place` | Where the photo or video was made, and whether that is an estimate |
| `GET /api/files/{id}/descriptions` | What happens in the video, for every two minutes |
| `POST /api/files/{id}/show` | Opens the folder of the photo or video, on Windows and macOS with the file selected. Only answers the computer that runs Brollo |
| `GET /api/people` | People with a name, and people in more than one file |
| `PUT /api/people/{id}/name` | Gives a person a name, or another name: `{"name": "Anna"}`. For a name that someone already has, the answer is 409, unless `"joinExisting": true` makes them one person |
| `DELETE /api/people/{id}/name` | Removes the name. The person and the faces stay |
| `GET /api/people/{id}/faces?limit=200` | The clearest faces in that group, and how many there are |
| `POST /api/faces/move` | Moves faces to a person: `{"faceIds": [12], "name": "Anna"}`. Without a name, they become a new person |
| `GET /api/faces/{id}/thumbnail` | A small image of the face |
| `GET /api/library` | The open folder, and the folders that were opened before |
| `PUT /api/library` | Opens another folder: `{"folder": "C:\\path\\to\\photos"}`. Brollo starts again with that folder, which takes a moment |
| `GET /api/folders?path=D:\photos` | The folders inside this one, or the places to start from without `path`. Only answers the computer that runs Brollo, just like opening a folder |
| `POST /api/folders/pick?start=D:\photos` | Opens the folder window of Windows or macOS and answers with the chosen folder, or `null` after Cancel: `{"folder": "D:\\photos"}`. Elsewhere, the answer is 404. Only answers the computer that runs Brollo |
| `GET /api/models` | The models that Brollo can download, which ones are there, and the progress of the download. `canSearch` tells whether the required models are there |
| `POST /api/models` | Downloads models: `{"parts": ["places", "dutch"]}`. The required ones always come along. Brollo starts again when they are there. Only answers the computer that runs Brollo |
| `DELETE /api/models/download` | Stops the download. The next one continues where it stopped. Only answers the computer that runs Brollo |
| `GET /api/index` | Progress of the scan |
| `GET /api/page` | A WebSocket that every open page keeps, so Brollo knows when the last page is closed |
| `POST /api/index` | Scan the folder again |

Without the required models or a folder, only the endpoints for models, folders, the library and the page work. The
others, such as search, give 404.

## Search with an AI assistant

Brollo is also an [MCP](https://modelcontextprotocol.io) server, so an AI assistant can search your library.

For a desktop app that installs MCP bundles, [make the extension](development.md#make-the-extension), open the page with
extensions in the settings of that app and drag `Brollo.mcpb` into it. A double-click only works when Windows knows which
app opens the file. The extension needs no settings, and only connects to Brollo on this computer.

For other assistants, start the API and add this address to one that supports MCP over HTTP:
`http://localhost:5210/mcp`. Many of them read a file like this:

```json
{
  "mcpServers": {
    "brollo": { "type": "http", "url": "http://localhost:5210/mcp" }
  }
}
```

The assistant can only reach Brollo while it runs. Brollo keeps running when you close the page.

The assistant can search, list the people you named, read the details of a file and look at a small version of it. It
cannot change anything.

**Brollo itself sends nothing to the internet, but the assistant might.** If its model runs in the cloud, the names,
texts and images it asks for go to the company behind it. Use an assistant with a local model to keep everything here.
