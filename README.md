<div align="center">

<img src="src/Piccino/wwwroot/favicon.svg" width="96" alt="Piccino logo">

# Piccino

**Short names for the links you open every day.**<br>
Type `localhost:5211/gh` and your GitHub opens. For Windows and Linux, only on your computer.

<p>
  <a href="https://github.com/ProjectFede/Piccino/releases/latest"><img src="assets/buttons/download.svg" alt="Download"></a>
  <a href="LICENSE"><img src="assets/buttons/mit-license.svg" alt="MIT license"></a>
  <a href="src/Piccino/wwwroot/fonts/OFL.txt"><img src="assets/buttons/font-license.svg" alt="Font license"></a>
  <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="assets/buttons/dotnet.svg" alt=".NET 10"></a>
</p>

[Why it's useful](#why-its-useful) · [Getting started](#getting-started) · [Features](#features) · [Technical choices](#technical-choices) · [Privacy](#data-and-privacy)

**English** · [Italiano](README.it.md)

![Searching for a link, saving a new one, opening a group, a mistyped name and the light theme](assets/piccino.gif)

</div>

## Why it's useful

Some pages you open every day have addresses you can't remember: a repository, a ticket board, a shared document, an admin page. You end up searching for them in your history, in old chats or among hundreds of bookmarks.

With Piccino you give each one a short name and type it in the address bar. For example:

| You type | It opens |
| --- | --- |
| `localhost:5211/board` | your team's ticket board, with the filters already applied |
| `localhost:5211/timesheet` | the timesheet you fill in every Friday |
| `localhost:5211/train` | the timetable of the train you take to work |
| `p router` | your router's settings page |

To type `p` instead of `localhost:5211/`, set it up once: in Settings, next to "From the address bar", press "Set up".

> [!NOTE]
> Piccino is for the person who installs it: short names work only on your computer, while the app is running. It is not meant for creating links to send to other people.

You can also:

- **Update an address that changes.** Fix it once and keep typing the same name.
- **Set an expiry date** on links you need only for a while, such as those of a course: after that date they stop opening.
- **Move a page to your phone.** The QR code contains the original address, not the short one, so your phone opens it even without Piccino.
- **Tidy up.** Piccino shows the links that no longer work and the ones you never open.

## Getting started

### Windows app

1. Download the zip from the [latest release](https://github.com/ProjectFede/Piccino/releases/latest) and extract it.
2. Open `Piccino.exe`: Piccino opens in its own window, using Edge or Chrome. You don't need to install .NET.

Short names keep working after you close the window. To stop Piccino, press "Stop" in Settings. The app is not signed, so Windows may show a warning the first time.

### Linux app

For 64-bit PCs (x64), tested on Ubuntu 22.04. You don't need to install .NET.

1. Download the `.tar.gz` file from the [latest release](https://github.com/ProjectFede/Piccino/releases/latest) and extract it in your home folder.
2. Start Piccino: the page opens in your browser.

   ```bash
   cd ~/Piccino
   ./Piccino
   ```

Short names work while the terminal stays open. To stop Piccino, press "Stop" in Settings.

<details>
<summary><b>Start automatically, update or remove it on Linux</b></summary>

**Start automatically**

1. Create the file `~/.config/systemd/user/piccino.service`:

   ```ini
   [Unit]
   Description=Piccino

   [Service]
   ExecStart=%h/Piccino/Piccino --OpenBrowser=false

   [Install]
   WantedBy=default.target
   ```

2. Turn it on, then open [localhost:5211](http://localhost:5211):

   ```bash
   systemctl --user enable --now piccino
   ```

**Update:** stop Piccino and replace the folder. Your links stay.

**Remove:** if you turned on the automatic start, run `systemctl --user disable --now piccino` and delete the service file. Then delete `~/Piccino` and `~/.net/Piccino`. To delete your links too, delete `~/.local/share/Piccino`.

</details>

### From source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

1. Download the project:

   ```powershell
   git clone https://github.com/ProjectFede/Piccino.git
   cd Piccino
   ```

2. Run it:

   ```powershell
   dotnet run --project src/Piccino
   ```

3. Open [localhost:5211](http://localhost:5211).

Press `Ctrl+C` in the terminal to stop it. The database is created automatically on first run.

## Features

**Open**

- **One bar for everything**: type a few letters and press Enter to open a link, or paste an address to save it.
- **From the browser's address bar**: after a short setup, `p gh` opens your GitHub.
- **Extra part**: if you turn it on for `/gh`, `localhost:5211/gh/Piccino` opens that repository.
- **Groups** that open several links together, in the order you choose: `/morning` opens your mail, calendar and tickets.
- **Pinned links**: up to 5, always at the top.
- **Keyboard shortcut** of your choice to bring Piccino to the front (Windows only).

![The morning group, with the links it opens in order](assets/groups.png)

**Save**

- **Short names** chosen by you or taken from the site: `github.com` becomes `/github`.
- **Cleaner addresses**: `utm_` tracking parameters are removed from new links.
- **A button in the bookmarks bar** that saves the page you are viewing, and **import** of the bookmarks you already have.
- **Colored tags**, an optional expiry date and an optional click limit.
- **QR code** with the original address, to scan with your phone or download as an image.

**Keep in order**

- **Mistyped names**: `/trian` suggests `/trains`, or lets you create it.
- **To review**: expired links, links that no longer work and links you have never opened.
- **Statistics**: the last 7 days for each link, and the last 30 for all of them together.
- **Undo** for 10 seconds after deleting a link, and **multiple selection** to change several at once.
- **Backup** in a single file, also automatic once a week. Restoring it never overwrites your links.
- **Light and dark theme**, on a page that adapts to the window.

![The page for a name that doesn't exist: it suggests /trains and lets you create /trian](assets/missing.png)

## Technical choices

ASP.NET Core with controllers, Entity Framework Core with SQLite, xUnit. The frontend is plain HTML, CSS and JavaScript, with no framework and no build step.

- **Clicks counted in the database.** Counter and limit are checked in a single atomic update: two clicks at the same moment are both counted, and the limit is never exceeded.
- **Unique names guaranteed by the database.** A case-insensitive unique index blocks duplicates even when two requests arrive together.
- **302 redirects without caching.** Every visit goes through Piccino, so it is counted. A missing link returns 404, an expired one 410.
- **All-or-nothing bulk operations.** If one of the selected links no longer exists, or a backup is not valid, nothing changes.
- **Only `http` and `https` addresses.** What you enter never becomes HTML in the page.
- **Tests on real SQLite**, not on a simulated database, including concurrent requests.

## Data and privacy

Piccino answers only on `localhost` and uses no external services, accounts or tracking. It contacts the internet only when you press "Check links now": it asks the sites you saved whether the page still exists, without cookies and without downloading it.

Your links are in `%LOCALAPPDATA%\Piccino` on Windows and in `~/.local/share/Piccino` on Linux. To make a copy, press "Save" in Settings or turn on the automatic backup.

## Development

```powershell
dotnet build
dotnet test
```

While the app is running, you can try the API at [localhost:5211/scalar](http://localhost:5211/scalar).

```text
src/Piccino           application and API
src/Piccino/wwwroot   web page
tests/Piccino.Tests   tests
```

## License

[MIT](LICENSE). The [Space Grotesk](https://github.com/floriankarsten/space-grotesk) font is distributed under the [SIL Open Font License](src/Piccino/wwwroot/fonts/OFL.txt).
