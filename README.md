# PR Tray

A small Windows tray app that watches a GitHub pull-request search and shows a coloured circle in your system tray. The circle is green when nothing is outstanding and shades through amber to red as the count grows.

![PR Tray in the Windows taskbar: a green circle next to the clock, with its tooltip reading "PR Tray: 0 open PRs (updated 11:11)"](docs/tray.png)

- **Left-click:** opens the search in your browser.
- **Right-click:** Open in browser, Refresh now, Settings…, Exit.
- **Hover:** the tooltip shows the current count and when it was last updated. A grey circle means something went wrong (bad token, network, rate limit), and the tooltip says what.

## Download

Get the latest version from the [Releases page](https://github.com/hannah-personal/github-pr-watcher-windows/releases/latest). There are two files:

- **PrTray.exe** (recommended): works on any Windows 10 or 11 PC. It's a larger download because it includes everything it needs.
- **PrTray-lite.exe**: a much smaller download, but it only runs if the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) is installed.

There's no installer: put the exe wherever you like and run it. Windows may show a SmartScreen warning the first time, because the app isn't signed. Click **More info**, then **Run anyway**.

## Build

Requires the .NET 10 SDK.

```
dotnet build
dotnet run
```

To produce a single exe in `publish/`:

```
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

This exe needs the .NET 10 Desktop Runtime installed. If the target machine doesn't have it, use `--self-contained true`, which builds a larger exe with the runtime bundled.

## Setup

1. Download (or build) and run `PrTray.exe`. Settings opens on first run.
2. **View URL or query:** paste a URL such as `https://github.com/pulls?q=is%3Aopen+is%3Apr+review-requested%3A%40me` or a raw query such as `is:open is:pr author:@me`. If you leave out `is:pr`, the app adds it.
3. **GitHub token:** create a [classic personal access token](https://github.com/settings/tokens/new?scopes=repo&description=PR%20Tray) with the `repo` scope (needed for private repos). You can use a fine-grained token with read access to Pull requests instead. The token is encrypted by Windows for your user account and saved in `%APPDATA%\PrTray\settings.json`.
4. **Thresholds:** the lowest threshold is the count at or below which the circle shows the low colour (green by default). The highest threshold is the count at which it turns fully to the high colour (red). The middle colour falls halfway between. Click a swatch to change any of the three colours.

![The PR Tray Settings window, with fields for the view, GitHub token, check interval, thresholds and colours, and a live preview of the circle](docs/settings.png)

**Keep the icon visible:** Windows 11 hides new tray icons in the overflow (^) by default. To keep this one on the taskbar, turn on PR Tray under Settings → Personalization → Taskbar → Other system tray icons, or manually drag it out of the overflow.

## How the code fits together

| File | What it does |
| --- | --- |
| `Program.cs` | Entry point. Makes sure only one copy runs, then starts `TrayContext`. |
| `TrayContext.cs` | The app itself: owns the tray icon and menu, polls GitHub on a timer, and updates the icon and tooltip. Opens `SettingsForm` and applies the result. |
| `GitHubClient.cs` | Calls the GitHub search API and returns the match count. Turns HTTP failures into a `GitHubException` with a short message for the tooltip, plus a retry time when rate limited. |
| `QueryParser.cs` | Turns the "View URL or query" setting into a search query and a URL to open in the browser. |
| `ColorScale.cs` | Maps a PR count to a colour using the thresholds and the low/middle/high colours. |
| `IconRenderer.cs` | Draws the circle icon. Icons it creates must be released with `IconRenderer.Destroy`. |
| `Settings.cs` | The saved preferences (`%APPDATA%\PrTray\settings.json`), including the DPAPI-encrypted token. |
| `StartupRegistration.cs` | The "Start with Windows" registry entry. |
| `SettingsForm.cs` | The Settings window. Modeless: `Result` is set only when the user clicks Save. |
| `Browser.cs` | Opens a URL in the default browser. |

A refresh goes like this: the timer ticks → `TrayContext.RefreshAsync` → `QueryParser.Parse` → `GitHubClient.CountSearchResultsAsync` → `ColorScale.ForCount` → `IconRenderer.CreateIcon`.

## Releasing a new version

Bump `<Version>` in `PrTray.csproj` as part of your PR, then merge it into main. The [release workflow](.github/workflows/release.yml) builds both exes and publishes them as a GitHub release, with notes listing the merged PRs. Merges that don't change the version don't publish anything.
