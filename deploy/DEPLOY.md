# Deploying WardlineAI to one Linux VPS

Every step below is one you run. Nothing here is automated and nothing in the
repository reaches the server by itself.

**Target:** one x86 VPS, Ubuntu 24.04, 6–8 vCPU, 12 GB RAM or more, no GPU, with a
public name of the form `<subdomain>.duckdns.org`. One public service — Caddy,
on 80 and 443 — reverse-proxying the backend; Postgres, Ollama and the AI
service on an internal Docker network with no published ports at all.

The earlier Render deployment is kept in [DEPLOY-render.md](../docs/DEPLOY-render.md).
It is a different host with different trade-offs; this file replaces it for the
tournament.

## What you will have when you are done

```
                 the jury's phone / browser
                              │  HTTPS + WSS, port 443
                              ▼
            ┌───────────────────────────────────┐
            │  caddy   :80 :443   ← ONLY public │
            └───────────────┬───────────────────┘
                            │ http://backend:8080
     ┌──────────────────────┼─────────────────────────────┐
     │  wardlineai-internal │  (no published ports)       │
     │   ┌──────────────────▼────────┐                    │
     │   │ backend (ASP.NET Core)    │──► postgres:5432   │
     │   └──────────────┬────────────┘                    │
     │                  └──► ai-service:8001 ──► ollama:11434
     └─────────────────────────────────────────────────────┘
```

## 0. Before you touch the server

- [ ] A VPS with Ubuntu 24.04 and its root password or key from the provider.
- [ ] The DuckDNS subdomain created, and its A record pointing at the server's
      IPv4 address. **Do this first.** Caddy asks Let's Encrypt for a
      certificate on its first start, and Let's Encrypt resolves the name to
      check you control it. A name that does not yet resolve means a failed
      issuance, and repeated failures hit a rate limit that locks you out of
      retrying for an hour.
- [ ] A password manager open. You will generate four secrets that must not be
      lost, one of which can never be changed.
- [ ] `ollama-models.tgz` on your own machine — the model tarball the demo
      scripts make. If you do not have one:
      `docker run --rm -v wardlineai_ollama-models:/m -v "$PWD:/out" alpine tar czf /out/ollama-models.tgz -C /m .`

Check the DNS from your own machine before going further:

```bash
dig +short your-subdomain.duckdns.org
```

It must print the server's address and nothing else.

## 1. SSH key login, and shutting the password door

From **your own machine**, not the server. If you do not already have a key:

```bash
ssh-keygen -t ed25519 -C "wardlineai-vps"
```

Copy it to the server and log in once with it:

```bash
ssh-copy-id root@YOUR.SERVER.IP
ssh root@YOUR.SERVER.IP          # must not ask for a password
```

Working as root over SSH is worth avoiding. Make yourself a user, give it sudo
and the same key:

```bash
adduser --gecos "" wardline
usermod -aG sudo wardline
rsync --archive --chown=wardline:wardline ~/.ssh /home/wardline/
```

Open a **second terminal** and check `ssh wardline@YOUR.SERVER.IP` works before
you change anything else. Keep the root session open until it does — a mistake
in the next step with no working session is a trip to the provider's rescue
console.

Then turn passwords and root login off. Do **not** rely on editing
`/etc/ssh/sshd_config` for this: Ubuntu 24.04 includes
`/etc/ssh/sshd_config.d/*.conf` at the top of that file, and sshd keeps the
**first** value it reads for a setting, so a drop-in (a provider's or
cloud-init's may re-enable passwords) silently wins over anything written
further down. Put the settings in a drop-in of your own, named `00-` so that it
is read first. In the `wardline` session:

```bash
sudo tee /etc/ssh/sshd_config.d/00-wardline.conf >/dev/null <<'EOF'
PasswordAuthentication no
KbdInteractiveAuthentication no
PermitRootLogin no
EOF
sudo sshd -t && sudo systemctl restart ssh.service
```

Check what sshd will actually apply, not what the files say:

```bash
sudo sshd -T | grep -E '^(permitrootlogin|passwordauthentication|kbdinteractiveauthentication) '
```

All three lines must end in `no`.

With the root session still open, confirm from a third terminal that
`ssh wardline@YOUR.SERVER.IP` still works and that
`ssh -o PreferredAuthentications=password -o PubkeyAuthentication=no root@YOUR.SERVER.IP`
is refused.

## 2. Firewall: 22, 80 and 443, nothing else

```bash
sudo ufw default deny incoming
sudo ufw default allow outgoing
sudo ufw allow 22/tcp
sudo ufw allow 80/tcp
sudo ufw allow 443/tcp
sudo ufw enable
sudo ufw status verbose
```

`80` is not optional: Let's Encrypt's HTTP-01 challenge arrives there, and Caddy
also redirects it to HTTPS.

> **ufw does not filter Docker's published ports.** Docker writes its own
> iptables rules in the `DOCKER` chain, ahead of ufw's, so a container that
> publishes a port is reachable from the internet whatever ufw says. This is
> exactly why the production stack publishes nothing but Caddy's ports — the
> firewall is the second line here, not the first. Step 7 checks it from
> outside rather than taking it on trust.

## 3. Docker

Docker's own repository, not Ubuntu's `docker.io` package, which lags and has no
Compose v2:

```bash
sudo apt-get update
sudo apt-get install -y ca-certificates curl gnupg git
sudo install -m 0755 -d /etc/apt/keyrings
sudo curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
sudo chmod a+r /etc/apt/keyrings/docker.asc
echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu $(. /etc/os-release && echo "$VERSION_CODENAME") stable" \
  | sudo tee /etc/apt/sources.list.d/docker.list > /dev/null
sudo apt-get update
sudo apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
sudo usermod -aG docker "$USER"
```

Log out and back in for the group to take effect, then:

```bash
docker compose version      # must be v2.24 or newer
```

The version matters: `docker-compose.prod.yml` uses `!reset`, the tag that
removes the backend's published port, and Compose understood it from 2.24
onwards. Anything older silently leaves the port published.

## 4. Clone, and write the .env

```bash
cd ~
git clone https://github.com/YOUR-ACCOUNT/WardlineAI.git
cd WardlineAI
git checkout main          # or the tag you are deploying
cp .env.production.example .env
chmod 600 .env
```

Generate the four secrets **on the server**, each into the password manager as
you go:

```bash
openssl rand -hex 24       # POSTGRES_PASSWORD
openssl rand -base64 48    # JWT_SIGNING_KEY
openssl rand -base64 32    # ENCRYPTION_KEY   <-- back this one up
openssl rand -hex 32       # AI_SERVICE_API_KEY
```

Do not reuse the values from your development `.env`. A key that has been on a
laptop, in a shell history and in a screen-share is not a key for a machine with
a public address.

Then edit `.env` and set:

| Variable | Value |
| --- | --- |
| `WARDLINE_DOMAIN` | `your-subdomain.duckdns.org`, no scheme, no path |
| `CADDY_TLS` | your email address — Let's Encrypt sends expiry notices there |
| `POSTGRES_PASSWORD`, `JWT_SIGNING_KEY`, `ENCRYPTION_KEY`, `AI_SERVICE_API_KEY` | the four values above |

Every other line in the file is already right. Read the comments beside
`ENCRYPTION_KEY` before you move on: **that key can never be rotated**, and a
database dump restored without it gives you rows nobody can read.

`.env` is git-ignored, and `COMPOSE_FILE` inside it names the two production
compose files — which is why, in this directory, a bare `docker compose up -d`
already means the production stack and cannot pick up the development override
that publishes Postgres and the AI service on every interface.

## 5. Bring the model with you

The model is 2.5 GB and `ollama pull` fetches it from Hugging Face. On a fresh
VPS that is slow, and it is the one step that can fail halfway for reasons that
have nothing to do with you. Copy the tarball instead.

From **your own machine**:

```bash
scp ollama-models.tgz wardline@YOUR.SERVER.IP:/tmp/
```

On the **server**, create the volume and unpack into it. The volume has to exist
first, and the name is `<project>_ollama-models` — `wardlineai_ollama-models`
with the `COMPOSE_PROJECT_NAME` the example `.env` sets:

```bash
cd ~/WardlineAI
docker compose create ollama        # creates the named volume without starting anything
docker run --rm \
  -v wardlineai_ollama-models:/m \
  -v /tmp/ollama-models.tgz:/in/ollama-models.tgz:ro \
  alpine tar xzf /in/ollama-models.tgz -C /m
rm /tmp/ollama-models.tgz
```

## 6. First start

```bash
cd ~/WardlineAI
docker compose up -d --build
```

The first build compiles the backend and installs the AI service's
dependencies; expect several minutes. Then watch everything become healthy:

```bash
watch docker compose ps
```

All five services must reach `healthy`. On a CPU the AI service takes the
longest — it loads the model and evaluates one prompt before it reports healthy,
which is why its `start_period` is three minutes. Then:

```bash
# The model is there and loaded on the CPU
docker compose exec ollama ollama list
docker compose exec ollama ollama ps

# The app answers through the proxy, with a real certificate
curl -i https://your-subdomain.duckdns.org/health
```

`curl` must print `HTTP/2 200` and `{"status":"ok"}` with no certificate
warning. If it does not, the first place to look is Caddy:

```bash
docker compose logs caddy | grep -iE "error|obtain|certificate"
```

Almost every first-start failure here is DNS: the name does not resolve yet, or
resolves somewhere else. Fix the A record, then `docker compose restart caddy`.

## 7. Check from outside that nothing else is reachable

Do this **from your own machine**, because that is the only place the answer
means anything. Checking from the server itself tells you nothing about what the
internet can reach.

```bash
# Expected: 80 and 443 open, everything else refused or filtered
nmap -Pn -p 22,80,443,5432,8001,8080,11434 your-subdomain.duckdns.org
```

Without nmap, one port at a time:

```bash
for p in 5432 8001 8080 11434; do
  printf "%-6s " "$p"
  timeout 5 bash -c "echo > /dev/tcp/your-subdomain.duckdns.org/$p" 2>/dev/null \
    && echo "OPEN -- stop and fix this" || echo "closed"
done
```

And on the server, confirm Compose agrees that only Caddy publishes anything:

```bash
docker compose ps --format '{{.Service}}\t{{.Ports}}'
```

Only the `caddy` row may contain `0.0.0.0` or `[::]`. If `backend` shows a
published port, your Compose is older than 2.24 and ignored the `!reset` that
removes it — go back to step 3.

## 8. Measure the CPU profile

```bash
python3 scripts/bench-chat.py
```

Ten realistic Bulgarian turns through the real hub — `POST /session`, then
`POST /hubs/chat/negotiate`, then a WebSocket speaking SignalR's JSON protocol,
exactly as the Android app does. It prints the first-token and total time for
each turn, how many turns the model answered and how many fell back to the reply
bank, and cross-checks that count against the backend's own log.

Read the VERDICT at the bottom and do what it says. There is nothing to tune if
every turn was answered by the model.

Re-run it after any change to the profile, and once more on the morning of the
tournament.

## The CPU profile

The numbers live in `.env.production.example`, which is also where each one's
reasoning is written. What follows is why they are shaped the way they are.

A GPU reads a prompt in one pass over thousands of parallel cores. A CPU does
not, so on this host a chat turn costs roughly

```
first token  ≈  prompt tokens ÷ prompt tokens per second
whole reply  ≈  first token + reply tokens ÷ tokens per second
```

and both rates are small. There are only three levers: **send less**, **generate
less**, and **wait longer**. The profile pulls the first two hard and the third
only as far as it has to.

| Setting | GPU default | This profile | Why |
| --- | --- | --- | --- |
| `LLM_NUM_CTX` | 8192 | **4096** | The prompt cannot outgrow what the history settings send, and the KV cache this allocates is read on every generated token. |
| `LLM_NUM_PREDICT` | 350 | **220** | Each reply token is CPU time; the tail of a reply nobody reads costs it for nothing. |
| `LLM_NUM_THREAD` | unset | **6** | Unset means Ollama takes every logical CPU and fights the backend, Postgres and Caddy for them. See below. |
| `LLM_KEEP_ALIVE` | 30m | **-1s** | A model reload is seconds of disk and CPU charged to whoever sends the next message. A negative duration means do not unload. |
| `CHAT_HISTORY_WINDOW` | 20 | **8** | The biggest single lever on prompt length. The rolling summary carries what falls out. |
| `CHAT_SUMMARIZE_THRESHOLD` | 10 | **12** | Raised, not lowered — the measurement below is why. |
| `CHAT_SUMMARIZE_MAX_CHARS` | 10000 | **5000** | One summary request has to fit the halved context; a larger one is refused with 413. |
| `LLM_SUMMARY_NUM_PREDICT` | 512 | **256** | A shorter summary is a shorter job holding the model. |
| `CHAT_FIRST_TOKEN_TIMEOUT_SECONDS` | 30 | **75** | Measured first tokens reach the mid-30s on a cache miss. 30 would fall back constantly. |
| `OLLAMA_NUM_PARALLEL` | — | **1** | Two turns dividing the same cores both miss the deadline; a queue makes only the second caller wait. |

### What the measurement showed

Measured on a CPU-only stack — not the VPS, so treat the absolute numbers as
indicative and the *shape* as real. Ten turns, one fresh conversation:

| | `CHAT_SUMMARIZE_THRESHOLD=4` | `=12` |
| --- | --- | --- |
| Turns answered by the model | 9 of 10 | **10 of 10** |
| First token, median | 6.3s | **5.4s** |
| First token, worst | 50.0s | **34.3s** |
| Ten turns, wall clock | 342s | **195s** |

The single fallback in the first run was not a slow prompt. Ollama runs one
request at a time, so a background summary is not free work: it occupies the
model for as long as it takes — 56 seconds, in that run — and a chat turn
arriving meanwhile queues behind it. The turn behind the summary missed its
75-second deadline and was answered from the reply bank. The turn *after* that
one paid 50 seconds more, because a stored summary changes the beginning of the
prompt and throws away Ollama's prompt cache.

So every summary costs twice, and on a CPU the right move is to make summaries
**rare** rather than to make the deadline longer. That is the one setting in the
table that goes up rather than down.

### If the benchmark still falls back

In this order, re-running `bench-chat.py` after each change:

1. `CHAT_SUMMARIZE_THRESHOLD` higher still (16, 20). Cheapest and most effective.
2. `CHAT_HISTORY_WINDOW` down to 6, then 4. Shortens every prompt.
3. `LLM_NUM_PREDICT` down to 180. Shorter replies, sooner finished.
4. `LLM_NUM_THREAD`: count the cores with
   `lscpu | grep -E "^CPU\(s\)|Core\(s\) per socket|Thread\(s\) per core"`.
   On 8 vCPU that are 4 physical cores with hyperthreading, try 4 and compare
   with 6 — hyperthread siblings often add contention rather than throughput.
5. `OLLAMA_NUM_PARALLEL=2`, which stops a summary blocking a chat turn at the
   price of halving the threads each gets. Measure; do not assume.
6. Only then `CHAT_FIRST_TOKEN_TIMEOUT_SECONDS` higher. A deadline the user sits
   through is not a fix, it is a longer wait — but it is better than a reply-bank
   answer when nothing else is left.
7. As a last resort, `Chat__SummariesEnabled=false` in the backend's environment.
   Summaries stop entirely, the prompt becomes the last `CHAT_MAX_PROMPT_MESSAGES`
   messages, and the prompt cache is never invalidated. The companion loses its
   memory of anything older, which is a real loss — but a jury's conversation is
   short.

## 9. Release APK

The address is compiled into the app, so the APK and the server are a matched
pair. A Release build permits no cleartext traffic at all, which is why the
address must be `https://`; the chat's WebSocket follows the same address, so
`https://` also means `wss://`.

The exact command:

```bash
dotnet publish client/WardlineAI.Maui/WardlineAI.Maui.csproj \
  -c Release -f net10.0-android \
  -p:TargetFrameworks=net10.0-android \
  -p:WardlineApiBaseUrl=https://your-subdomain.duckdns.org \
  -p:WardlineRequireHttpsApiBaseUrl=true \
  -p:AndroidPackageFormat=apk \
  -p:AndroidKeyStore=true \
  -p:AndroidSigningKeyStore=/absolute/path/to/wardlineai-release.keystore \
  -p:AndroidSigningKeyAlias=wardlineai \
  -p:AndroidSigningStorePass="$KEYSTORE_PASSWORD" \
  -p:AndroidSigningKeyPass="$KEY_PASSWORD"
```

`WardlineRequireHttpsApiBaseUrl=true` turns the project's existing
cleartext-API warning into an error, so a build that would produce an APK unable
to reach its own server fails instead of scrolling past. CI's ordinary Release
build does not pass it and stays a warning.

The signed APK lands at
`client/WardlineAI.Maui/bin/Release/net10.0-android/publish/*-Signed.apk`.
Install it with `adb install -r <file>`.

### The release keystore

Create it once, and never again:

```bash
keytool -genkeypair -v \
  -keystore wardlineai-release.keystore \
  -alias wardlineai \
  -keyalg RSA -keysize 2048 -validity 10000 \
  -storetype PKCS12
```

What matters about it:

- **It is never committed.** `.gitignore` already refuses `*.keystore`, `*.jks`,
  `*.p12` and `*.pfx`. Keep the file outside the checkout anyway.
- **It cannot be replaced.** Android identifies an app by its signature, so an
  update signed with a different key will not install over an existing one —
  users have to uninstall first and lose their local data. Losing the keystore
  is losing the ability to ship an update.
- **Back it up where the repository is not**, with its two passwords, in the
  password manager. It and `ENCRYPTION_KEY` are the two things in this whole
  deployment that cannot be regenerated.
- The passwords go through the environment, not the command line: a failing
  MSBuild invocation echoes its command line into the log, and `ps` shows it to
  anyone on the machine.

### Attaching it to a GitHub Release

`.github/workflows/release-apk.yml` does it. One-time setup, in the repository's
**Settings → Secrets and variables → Actions**:

| Kind | Name | Value |
| --- | --- | --- |
| Variable | `WARDLINE_API_BASE_URL` | `https://your-subdomain.duckdns.org` |
| Secret | `ANDROID_KEYSTORE_BASE64` | `base64 -w0 wardlineai-release.keystore` |
| Secret | `ANDROID_KEYSTORE_PASSWORD` | the store password |
| Secret | `ANDROID_KEY_ALIAS` | `wardlineai` |
| Secret | `ANDROID_KEY_PASSWORD` | the key password |

The address is a variable rather than a secret because it is in every APK and in
the app's own traffic; there is nothing to hide and a variable is visible in the
logs, which helps when a build went to the wrong server.

Then either push a tag:

```bash
git tag v1.0.0 && git push origin v1.0.0
```

or run **Release APK** from the Actions tab and give it the tag. The job refuses
a non-`https://` address, builds the signed APK, creates the release and
attaches `WardlineAI-v1.0.0.apk` with its SHA-256 in the notes. It writes the
keystore to the runner's temporary directory, outside the checkout, and deletes
it afterwards.

## 10. Updating to a new version

```bash
cd ~/WardlineAI
git fetch --all --tags
git checkout v1.0.1          # or: git pull
docker compose up -d --build
docker compose ps
curl -i https://your-subdomain.duckdns.org/health
python3 scripts/bench-chat.py
```

Database migrations run by themselves when the backend starts, before it serves
anything. Take a dump first anyway (next section) — a migration is the one
change to this deployment that a `git checkout` of the previous tag does not
undo.

`.env` is not in git, so it survives every update. When
`.env.production.example` gains a variable, `git diff` will show it; copy it
across by hand.

The chat is down for as long as the backend takes to restart and the model takes
to load. Do not update during the tournament.

## 11. Backups, and rolling back

### Nightly pg_dump with retention

A script, then a timer. Write `/home/wardline/backup-wardlineai.sh`:

```bash
#!/usr/bin/env bash
# A nightly dump of the WardlineAI database, keeping 14 days.
set -euo pipefail

cd /home/wardline/WardlineAI

DIRECTORY=/home/wardline/backups
RETAIN_DAYS=14
STAMP=$(date -u +%Y%m%d-%H%M%S)

mkdir -p "$DIRECTORY"

# From .env, so the credentials live in exactly one place.
set -a; . ./.env; set +a

# -T: no TTY, this runs from a timer with no terminal attached.
# Written to a .part file first and renamed only on success, so a dump
# interrupted halfway cannot be mistaken for a good one.
docker compose exec -T postgres \
  pg_dump --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" --format=custom \
  > "$DIRECTORY/wardlineai-$STAMP.dump.part"

mv "$DIRECTORY/wardlineai-$STAMP.dump.part" "$DIRECTORY/wardlineai-$STAMP.dump"

find "$DIRECTORY" -name 'wardlineai-*.dump' -type f -mtime +$RETAIN_DAYS -delete
find "$DIRECTORY" -name '*.part' -type f -mtime +1 -delete

echo "wrote $DIRECTORY/wardlineai-$STAMP.dump"
```

```bash
chmod 700 /home/wardline/backup-wardlineai.sh
/home/wardline/backup-wardlineai.sh      # run it once by hand, now
```

> **A dump is only half a backup.** Chat messages, summaries and trusted
> contacts are encrypted with `ENCRYPTION_KEY`, and that key is in `.env`, not
> in the dump. A dump restored without the exact same key gives you rows nobody
> can read. Keep the key in the password manager, and copy the dumps off the
> server — a backup that only exists on the machine it is backing up is not one:
> `scp wardline@YOUR.SERVER.IP:/home/wardline/backups/\*.dump ./`

Then a systemd timer, which unlike cron records whether the run succeeded.
`/etc/systemd/system/wardlineai-backup.service`:

```ini
[Unit]
Description=Nightly WardlineAI database dump
After=docker.service

[Service]
Type=oneshot
User=wardline
ExecStart=/home/wardline/backup-wardlineai.sh
```

`/etc/systemd/system/wardlineai-backup.timer`:

```ini
[Unit]
Description=Nightly WardlineAI database dump

[Timer]
OnCalendar=*-*-* 03:20:00
RandomizedDelaySec=10m
Persistent=true

[Install]
WantedBy=timers.target
```

```bash
sudo systemctl daemon-reload
sudo systemctl enable --now wardlineai-backup.timer
systemctl list-timers wardlineai-backup.timer
sudo systemctl start wardlineai-backup.service   # prove it works now
journalctl -u wardlineai-backup.service -n 20
ls -l /home/wardline/backups/
```

`Persistent=true` makes a run missed while the server was off happen at the next
boot.

### Rolling back

Which rollback you want depends on what broke.

**The code, not the data.** The database is untouched, so go back to the tag:

```bash
cd ~/WardlineAI
git checkout v1.0.0
docker compose up -d --build
```

This does **not** undo a migration the newer version applied. Usually that is
harmless — a new column the old code ignores. If the newer version dropped or
rewrote something, you need the data rollback below.

**The data.** Restore a dump. This destroys everything written since it was
taken, so take a dump of the current state first, however broken it looks:

```bash
cd ~/WardlineAI
DUMP=/home/wardline/backups/wardlineai-20261109-032000.dump

# 1. A dump of now, so this decision is reversible.
./backup-wardlineai.sh

# 2. Stop everything that writes. Postgres stays up; it is being written to.
docker compose stop caddy backend

# 3. Replace the schema and the data.
set -a; . ./.env; set +a
docker compose exec -T postgres \
  pg_restore --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
  --clean --if-exists --no-owner < "$DUMP"

# 4. Back up. The backend reapplies any migration the dump predates.
docker compose up -d
docker compose ps
curl -i https://your-subdomain.duckdns.org/health
```

A dump taken under an **older** `ENCRYPTION_KEY` than the one in `.env` cannot be
read after restoring. If you have ever changed that key — the file warns you not
to — restore the `.env` of the same date alongside the dump.

**A total loss of the server.** Rebuild from steps 1–6 on a new VPS, with the
same `ENCRYPTION_KEY` from the password manager, then restore the newest dump as
above. The model tarball goes over `scp` again; the certificates do not need to
be carried, Caddy issues new ones once the DNS points at the new address.

## Verifying the production stack locally

Worth doing before the server, and after any change to the compose files. It
needs no domain and issues no certificate from anyone: Caddy signs its own with
`CADDY_TLS=internal`.

Use a **separate project name**, so none of it touches your development stack,
its database or its volumes:

```bash
# A throwaway .env outside the repository
cat > /tmp/prod-verify.env <<'EOF'
WARDLINE_DOMAIN=localhost
CADDY_TLS=internal
POSTGRES_USER=wardlineai
POSTGRES_DB=wardlineai
POSTGRES_PASSWORD=throwaway-not-a-secret
JWT_SIGNING_KEY=throwaway-throwaway-throwaway-throwaway
ENCRYPTION_KEY=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=
AI_SERVICE_API_KEY=throwaway-throwaway
ASPNETCORE_ENVIRONMENT=Production
API_PORT=5242
EOF

COMPOSE="docker compose --env-file /tmp/prod-verify.env -p wardline-prodcheck \
  -f docker-compose.yml -f docker-compose.prod.yml"

$COMPOSE up -d --build
$COMPOSE ps --format '{{.Service}}\t{{.Status}}\t{{.Ports}}'
```

Note the explicit `--env-file` and `-f` flags: the throwaway file deliberately
does not set `COMPOSE_FILE`, so the files are named on the command line instead.
Ports 80 and 443 must be free on your machine.

Then the four checks:

```bash
# 1. Only caddy publishes anything
$COMPOSE ps --format '{{.Service}}\t{{.Ports}}'

# 2. /health through the proxy (-k: the certificate is Caddy's own)
curl -sk https://localhost/health
curl -s -o /dev/null -w '%{http_code} -> %{redirect_url}\n' http://localhost/health   # 308

# 3. The chat hub: negotiate, a real WebSocket, and ten timed turns
python3 scripts/bench-chat.py --base-url https://localhost --insecure \
  --compose-file docker-compose.yml --compose-file docker-compose.prod.yml \
  --project wardline-prodcheck

# 4. Nothing else is bound to the host
for c in $($COMPOSE ps -q); do
  docker inspect -f '{{.Name}} {{json .HostConfig.PortBindings}}' "$c"
done
```

The last one is the honest form of the check. Probing `127.0.0.1:5432` from the
host is misleading when your development stack is also running and publishing
that very port — the question is whether *these* containers bind anything, and
only `caddy` may.

The chat will answer from the reply bank unless you also put the model in this
project's volume, which you can copy from the development one:

```bash
docker run --rm -v wardlineai_ollama-models:/src:ro \
  -v wardline-prodcheck_ollama-models:/dst alpine cp -a /src/models /dst/
$COMPOSE restart ollama ai-service
```

Tear it all down, volumes included:

```bash
$COMPOSE down -v
rm /tmp/prod-verify.env
```

## Everyday commands on the server

```bash
cd ~/WardlineAI                      # .env makes bare `docker compose` mean production

docker compose ps                    # health of all five services
docker compose logs -f --tail=100 backend
docker compose logs caddy | grep -i certificate
docker compose exec ollama ollama ps # is the model loaded, and on what
docker compose restart backend
docker stats --no-stream             # what is using the memory

python3 scripts/bench-chat.py        # is the chat still fast enough
```

**A locked-out juror.** The per-username login lockout (5 wrong passwords in a
row locks the account for a minute, then longer) is held in the backend's memory,
not in the database, so `docker compose restart backend` clears every lockout and
attempt count at once. That is the emergency reset; the chat is down for as long
as the backend takes to restart. The per-IP limit
(`LOGIN_PERMIT_LIMIT`, default 60 per 5 minutes) is in memory too.

### Creating the jury's accounts and the administrator

Two one-off commands, `seed-jury` and `seed-admin`, run **after the stack has
started once** (the backend applies the migrations at startup; the commands do
not). Their values come from environment variables set for that one run, never
from `.env`, and neither command prints a password. The variable names and the
exact `docker compose run` lines are in
[.env.production.example](../.env.production.example), under "The jury's test
accounts" and "The administrator"; the README's "The jury's two test accounts"
and "The administrator" sections explain the rules.

```bash
set -a; . ./.env; set +a
# ... export the WARDLINE_JURY_* and WARDLINE_ADMIN_* values for this shell only,
# then, for each command, pass the names bare (-e NAME) so no value lands in
# shell history or `ps`:
docker compose run --rm --no-deps -e WARDLINE_ADMIN_USERNAME -e WARDLINE_ADMIN_PASSWORD \
  backend seed-admin
```

Write `backend seed-jury` / `backend seed-admin`, **not** `backend dotnet
WardlineAI.Api.dll seed-jury`: the image's `ENTRYPOINT` is already `dotnet
WardlineAI.Api.dll`. `Demo__SeedEnabled` has nothing to do with either command
and stays `false` in production. Both commands are idempotent; running one again
with a new password is how a password is changed.
