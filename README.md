## YoutubeDownloader Web (.NET 10)

YoutubeDownloader retrieves YouTube metadata and processes downloads on the server using [YoutubeExplode](https://github.com/Tyrrrz/YoutubeExplode) and [FFmpeg](https://ffmpeg.org/). The Web interface uses React, TypeScript and Vite.

### Run locally

Install the .NET 10 SDK and Node.js 22.12 or later. On Windows, the build copies FFmpeg from `YoutubeDownloader.Infrastructure/lib`. On Linux, install FFmpeg at `/usr/bin/ffmpeg`. Set `Ffmpeg__Path` to use a different executable. On Windows, point it to a current FFmpeg build for AV1 because the bundled executable predates that codec.

Download options show the quality labels from YouTube. MP4 prefers H.264 at each resolution and falls back to AV1 when the selected FFmpeg supports it, copying the video stream in both cases.

```bash
npm --prefix YoutubeDownloader.Frontend ci
npm --prefix YoutubeDownloader.Frontend run build
dotnet run --project YoutubeDownloader.Web --launch-profile http
```

The built frontend is served at the Web host's root. For live reload, run the Web host with the `http` profile and start `npm --prefix YoutubeDownloader.Frontend run dev` in a second terminal. The Vite proxy defaults to `http://localhost:5167`. Set `YTD_API_ORIGIN` to use a different local backend.

### Run locally with Docker Compose

From the repository root, run the following command and open http://localhost:8080.

```bash
docker compose -f compose.yaml -f compose.development.yaml up -d --build
```

The development file exposes the Web service on loopback. To test the VPS resource limits locally, add `-f compose.limits.yaml` before `up`. Local Nginx is available through the `tls` profile and requires certificates.

### Download storage limits

The server reserves 4 GiB per active download for the source tracks and the output together. The default managed storage budget is 12 GiB, allowing both workers to reserve space while completed downloads are retained. The free-space margin on the volume is 256 MiB. The Web host reads `Downloads__MaxJobBytes`, `Downloads__MaxStorageBytes` and `Downloads__MinFreeBytes` as byte counts.

For local development, set the variables in the shell that starts the Web host. For example, in PowerShell, `$env:Downloads__MaxJobBytes = '2147483648'` lowers the per-download budget to 2 GiB. With Docker Compose, add the setting under `web.environment` in `compose.development.yaml`.

```yaml
services:
  web:
    environment:
      Downloads__MaxJobBytes: "2147483648"
```

### Deploy with Docker Compose

During media processing, `docker compose logs -f web` shows FFmpeg errors, processed media time and encoding speed. MP3 uses libmp3lame at 192 kb/s with compression level 7 to favor faster encoding. This setting can reduce audio quality at the same bitrate.

Set `YTD_HOSTNAME` to the public hostname and `YTD_TLS_DIR` to a directory containing readable `fullchain.pem` and `privkey.pem` files for that name. The defaults are `localhost` and `./deploy/tls`. Put deployment values in an untracked `.env` file at the repository root.

```dotenv
YTD_HOSTNAME=downloads.example.com
YTD_TLS_DIR=/srv/youtubedownloader/tls
```

```bash
docker compose -f compose.yaml up --build -d
docker compose -f compose.yaml ps
```

Nginx exposes ports 80 and 443 and redirects HTTP to HTTPS. The Web container listens on the private Compose network and accepts forwarded headers from the proxy address. Set `YTD_PROXY_SUBNET`, `YTD_PROXY_IP` and `YTD_WEB_IP` together if the defaults overlap an existing network. Set `YTD_BIND_IP=127.0.0.1` to restrict published ports to loopback.

The `media` volume holds temporary files and completed downloads. Job state lives in the Web process and a restart cleans up orphaned media. The `keys` volume preserves the protected session cookie across container replacement. Both volumes are retained by `docker compose down`. FFmpeg and its dependencies come from the Ubuntu snapshot specified in the Dockerfile. Update the .NET and Node tags, Nginx tag and snapshot as part of dependency maintenance.

### Project structure

- `Domain` defines media data and commands.
- `Application` exposes the download use cases and their contracts.
- `Infrastructure` implements YouTube access, FFmpeg processing, caching and file handling.
- `Web` hosts ASP.NET Core and serves files through its download controller.
- `YoutubeDownloader.Frontend` contains the React UI.

See [migration progress](docs/PROGRESS.md) for the staged transition to the new Web interface.
### 📄 License 
This project is licensed under the LGPL License. See the [LICENSE](https://github.com/tiago-saldanha/YoutubeDownloader/blob/master/License.txt) file for details.
