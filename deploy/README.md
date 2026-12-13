# Deploying the API to the serverbox

The game is a static Unity WebGL build on Cloudflare (`wordsearch.xennso.net`,
deployed from the Xennso repository). Its API (ASP.NET 8, WebSockets and
Postgres) can't run on Cloudflare's free tier, so it runs in Docker on the
serverbox and is published through the serverbox's **Cloudflare Tunnel**:

```
browser ─ https/wss ─> Cloudflare ─ tunnel ─> cloudflared ─ front ─> wordsearch-api:8080 ─ backend ─> db:5432
          wordsearch-api.xennso.net          (media stack)          (this stack)                    (this stack)
```

- Everything is deployed **from Windows** with the `docker-serverbox` Docker
  context: `docker compose` runs here, the daemon on the server builds and runs
  the containers. No code checkout or `git pull` on the server.
- The tunnel is the one the serverbox already has: the `cloudflared` container
  of the media stack (`/opt/media/docker-compose.yml`), on the external `front`
  Docker network. It dials **out** to Cloudflare, so the server opens no ports.
- The API joins `front` under the alias `wordsearch-api`; the tunnel's public
  hostname `wordsearch-api.xennso.net` points at `http://wordsearch-api:8080`,
  the same way `jellyseerr.edenmor.com` points at `http://jellyseerr:5055`.
- The database is on an internal network that only the API can reach.

Files here:

| File | What it is |
|---|---|
| `compose.yaml` | The stack: `db` and `api` (compose project `wordsearch`) |
| `db/Dockerfile`, `db/init-db.sql` | Postgres 17 with the API's tables, created on first start |
| `db/migrations/` | SQL that brings an existing database up to date (see *Updating*) |

The hostname is one level under `xennso.net`, so Cloudflare's free certificate
(`*.xennso.net`) covers it. A deeper name like `api.wordsearch.xennso.net` would
not be covered.

---

## 1. One time: the Docker context

The context exists on this machine: `docker-serverbox` →
`ssh://home-lab-admin@10.10.10.1`. (To create it again:
`docker context create docker-serverbox --docker "host=ssh://home-lab-admin@10.10.10.1"`.)

Docker can't answer an SSH prompt, so the login must work without one:

- The key is `id_ed25519`, which has a passphrase. Docker uses **Windows'**
  OpenSSH (`C:\Windows\System32\OpenSSH\ssh.exe`), which gets the key from the
  Windows `ssh-agent` service, where it is loaded (`ssh-add -l` lists it). Git
  Bash's `ssh` can't use that agent, so run `docker --context docker-serverbox …`
  from PowerShell, not Git Bash.
- The server runs OpenSSH 10, whose `PerSourcePenalties` refuses every
  connection from an address for a while after failed logins: the symptom is
  `Connection closed by 10.10.10.1 port 22` before any authentication. Stop
  retrying, fix the cause (usually the agent), and it lets you in again after
  a short wait.
- `home-lab-admin` is in the `docker` group, so no `sudo` is needed for Docker.
- Deploying needs the server reachable at `10.10.10.1` (the `Home-lab`
  network). The game reaches the API through the tunnel, not that address.

Check it:

```powershell
docker --context docker-serverbox ps
```

## 2. One time: secrets on the server (done)

The API and Postgres read their secrets from files (Docker secrets, mounted at
`/run/secrets/`) in `/opt/wordsearch/secrets` on the server: `postgres-u.txt`
(`wordsearch`), `postgres-p.txt` (48 random hex characters) and `jwt-key.txt`
(64 random hex characters). The folder is `700 root`, the files `644` (the API
runs as the image's non-root `app` user and reads them through the mount).

They were made on the server through Docker, since `sudo` there asks for a
password, and never left it. To make them again on a new server, run this from
PowerShell (it leaves existing files alone):

```powershell
"true`nd=/host/opt/wordsearch/secrets`n[ -s `$d/jwt-key.txt ] && { echo exists; exit 0; }`nmkdir -p `$d`nprintf %s wordsearch > `$d/postgres-u.txt`nhexdump -vn24 -e '1/1 `"%02x`"' /dev/urandom > `$d/postgres-p.txt`nhexdump -vn32 -e '1/1 `"%02x`"' /dev/urandom > `$d/jwt-key.txt`nchmod 700 `$d; chmod 644 `$d/*.txt`n" | docker --context docker-serverbox run --rm -i -v /opt:/host/opt alpine:3 sh
```

(The script goes in on standard input because Windows PowerShell splits a
multi-line argument to a native program. The first line is `true` because it
also puts a byte-order mark in front of what it pipes.)

Postgres reads the user and password only on its first start, into the empty
`wordsearch_db-data` volume. Changing the files later needs the password
changed in the database too (`ALTER USER`).

## 3. One time: the public hostname on the tunnel

In the Cloudflare dashboard: **Zero Trust → Networks → Tunnels →** the
serverbox's tunnel (the one with the `edenmor.com` and `jellyfin.edenmor.com`
routes) **→ Edit → Public hostnames** (the newer dashboard calls these
*published application routes*) **→ Add**:

| Field | Value |
|---|---|
| Subdomain | `wordsearch-api` |
| Domain | `xennso.net` |
| Path | (empty) |
| Service type | `HTTP` |
| URL | `wordsearch-api:8080` |

Cloudflare creates the DNS record. WebSockets (the game's `/ws`) need
**xennso.net → Network → WebSockets** on, which is the default.

## 4. Deploy

From the repository root, in PowerShell:

```powershell
docker --context docker-serverbox compose -f deploy/compose.yaml up -d --build
```

This uploads the build context (`.dockerignore` keeps the Unity project,
`bin`/`obj` and local secret files out), builds both images on the server,
starts Postgres (creating the tables on the first start), then the API once
Postgres is healthy.

Compose prints `secret file wordsearch_… does not exist` warnings: it looks for
`/opt/wordsearch/secrets/…` on Windows. Harmless; the server has them.

Check it:

```powershell
docker --context docker-serverbox compose -f deploy/compose.yaml ps
docker --context docker-serverbox compose -f deploy/compose.yaml logs -f api
docker --context docker-serverbox run --rm --network front curlimages/curl -s http://wordsearch-api:8080/
curl.exe https://wordsearch-api.xennso.net/
curl.exe https://wordsearch-api.xennso.net/WordSearch/GetPublicGames
```

The third line asks the API the way the tunnel does, from the `front` network.
The answers are `API Works`, then `[]` from `GetPublicGames` (no public rooms
yet; an answer at all means the database login and tables work).

## 5. Point the game at it

`WordSearchBattleGame/Assets/Scripts/API/Constants.cs` has
`SERVER_URI = "wordsearch-api.xennso.net"`, and the API's CORS policy
(`Program.cs`) allows `https://wordsearch.xennso.net`, the origin the game page
runs on inside the hub. Rebuild the WebGL player into the Xennso repository's
`games/wordsearch/web/` and deploy it there:

```powershell
.\Deploy-Game.ps1 wordsearch
```

## Updating

Same command as the first deploy; only what changed is rebuilt and recreated.
The database's data lives in the `wordsearch_db-data` volume and survives.

```powershell
docker --context docker-serverbox compose -f deploy/compose.yaml up -d --build
```

### Database changes

`init-db.sql` runs only on an empty volume, so a change to the tables also needs
SQL for the database that already exists. Those scripts are in `db/migrations/`
and are safe to run more than once. Run any new one **before** deploying the API
that needs it (the old API keeps working with the new tables), from the
repository root (shown for `001-room-list.sql`; use the new script's name):

```powershell
docker --context docker-serverbox compose -f deploy/compose.yaml cp deploy/db/migrations/001-room-list.sql db:/tmp/migration.sql
docker --context docker-serverbox compose -f deploy/compose.yaml exec db psql -U wordsearch -d wordsearch -v ON_ERROR_STOP=1 -f /tmp/migration.sql
```

| Script | For | What it does |
|---|---|---|
| `001-room-list.sql` | #22, room list from the database | `MaxPlayers` on `GameSessions`; `PlayerGameSessions` rebuilt with its own key and `PlayerName` (it only holds live rooms, so nothing is lost) |
| `002-room-settings.sql` | #19, room settings chosen by the host | `WordCount` (default 10), `Theme` (default `''`, a random theme each round) and `TimeLimitSeconds` (default 0, no limit) on `GameSessions` |
| `003-tie-breaker.sql` | #37, tie breaker mode | `TieBreaker` (default `false`, off) on `GameSessions` |
| `004-longest-word.sql` | #36, longest word chosen by the host | `MaxWordLength` (default 0, no cap) on `GameSessions` |

`001-room-list.sql` is:

```sql
ALTER TABLE "gameData"."GameSessions"
    ADD COLUMN IF NOT EXISTS "MaxPlayers" integer NOT NULL DEFAULT 6;

DROP TABLE IF EXISTS "gameData"."PlayerGameSessions";

CREATE TABLE "gameData"."PlayerGameSessions" (
    "PlayerGameSessionId" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    "GameSessionId"       integer NOT NULL,
    "PlayerId"            integer NOT NULL,
    "PlayerName"          text
);

CREATE INDEX "IX_PlayerGameSessions_GameSessionId" ON "gameData"."PlayerGameSessions" ("GameSessionId");
```

## Backups

Dump the database inside the container and copy the file to Windows:

```powershell
docker --context docker-serverbox compose -f deploy/compose.yaml exec db sh -c 'pg_dump -U wordsearch -d wordsearch -f /tmp/wordsearch.sql'
docker --context docker-serverbox compose -f deploy/compose.yaml cp db:/tmp/wordsearch.sql .\wordsearch.sql
```

## Troubleshooting

| Symptom | Cause |
|---|---|
| `Connection closed by 10.10.10.1 port 22` | SSH is refusing this address after failed logins (step 1). Usually Git Bash instead of PowerShell, or the key not in the Windows agent. |
| `network front declared as external, but could not be found` | The media stack (which creates `front`) isn't up on the server. |
| `bind source path does not exist: /opt/wordsearch/secrets/...` | Step 2 wasn't done on this server. |
| API log: `Secret file not found` or `password authentication failed` | A secret file is missing, or the volume was first created with other credentials. |
| `502` / `Bad gateway` from the hostname | The public hostname's service isn't `HTTP` + `wordsearch-api:8080` (not `https`, not `localhost`), or the API isn't running (`logs api`). |
| The game can't list or join rooms, CORS error in the browser console | The page's origin isn't in `WithOrigins` in `Program.cs`. |
| Tables missing | `init-db.sql` runs only on an empty volume. To start over **(deletes all data)**: `… compose -f deploy/compose.yaml down -v`, then `up -d --build`. |

## The old deployment

The repository root's `docker-compose.yml` is the earlier setup (Traefik and
`wordsearchbattle.api.edenmor.com`). It isn't running on the serverbox, and the
serverbox's tunnel has no route for that hostname any more. This stack replaces
it; its database wasn't carried over (it held only rooms in progress and words
found).
