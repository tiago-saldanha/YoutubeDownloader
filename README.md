## YoutubeDownloader Web (.NET 10)

YoutubeDownloader retrieves YouTube metadata and processes downloads on the server using [YoutubeExplode](https://github.com/Tyrrrz/YoutubeExplode) and [FFmpeg](https://ffmpeg.org/). The current Web interface uses Blazor and MudBlazor.

### Run locally

Install the .NET 10 SDK. On Windows, the build copies FFmpeg from `YoutubeDownloader.Infrastructure/lib`. On Linux, install FFmpeg at `/usr/bin/ffmpeg`. Set `Ffmpeg__Path` to use a different executable. On Windows, point it to a current FFmpeg build for AV1 because the bundled executable predates that codec.

```bash
dotnet build YoutubeDownloader.sln
dotnet run --project YoutubeDownloader.Web
```

### Project structure

- `Domain` defines media data and commands.
- `Application` exposes the download use cases and their contracts.
- `Infrastructure` implements YouTube access, FFmpeg processing, caching and file handling.
- `Web` hosts ASP.NET Core and serves files through its download controller.
- `SharedUI` contains the current Blazor pages and components.

See [migration progress](docs/PROGRESS.md) for the staged transition to the new Web interface.
### 📄 License 
This project is licensed under the LGPL License. See the [LICENSE](https://github.com/tiago-saldanha/YoutubeDownloader/blob/master/License.txt) file for details.
