## YoutubeDownloader Web (.NET 10)

YoutubeDownloader retrieves YouTube metadata and processes downloads on the server using [YoutubeExplode](https://github.com/Tyrrrz/YoutubeExplode) and [FFmpeg](https://ffmpeg.org/). The Web interface uses React, TypeScript and Vite.

### Run locally

Install the .NET 10 SDK and Node.js 22.12 or later. On Windows, the build copies FFmpeg from `YoutubeDownloader.Infrastructure/lib`. On Linux, install FFmpeg at `/usr/bin/ffmpeg`. Set `Ffmpeg__Path` to use a different executable. On Windows, point it to a current FFmpeg build for AV1 because the bundled executable predates that codec.

```bash
npm --prefix frontend ci
npm --prefix frontend run build
dotnet run --project YoutubeDownloader.Web --launch-profile http
```

The built frontend is served at the Web host's root. For live reload, run the Web host with the `http` profile and start `npm --prefix frontend run dev` in a second terminal. The Vite proxy defaults to `http://localhost:5167`. Set `YTD_API_ORIGIN` to use a different local backend.

### Project structure

- `Domain` defines media data and commands.
- `Application` exposes the download use cases and their contracts.
- `Infrastructure` implements YouTube access, FFmpeg processing, caching and file handling.
- `Web` hosts ASP.NET Core and serves files through its download controller.
- `frontend` contains the React UI.
- `SharedUI` provides the legacy Blazor fallback when the React build is absent.

See [migration progress](docs/PROGRESS.md) for the staged transition to the new Web interface.
### 📄 License 
This project is licensed under the LGPL License. See the [LICENSE](https://github.com/tiago-saldanha/YoutubeDownloader/blob/master/License.txt) file for details.
