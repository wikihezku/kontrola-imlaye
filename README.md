# Kontrola Îmlayê

Kontrola Îmlayê ("spelling check") is a mobile-friendly web tool for fixing spelling mistakes on
Kurdish Wikipedia (ku.wikipedia.org), one word at a time. Articles are scanned with the KurdiSpell
engine; editors sign in with their Wikimedia account, go through the words found, and each page
they fixed is saved as one edit under their own name.

The interface is in Kurmancî. Soranî (right to left) and English can be added in `imla/i18n.py`.

The tool runs on Toolforge as `kontrola-imlaye` (https://kontrola-imlaye.toolforge.org/). The Python
package, the `IMLA_*` settings and the checker program keep the short name `imla`.

## How it fits together

```
 scan job (Python)                 checker (.NET 8)                web app (Flask)
 ─────────────────                 ────────────────                ───────────────
 reads pages (API or dump)  ─────▶ imla-checker: KurdiSpell.Core   start → finding → review → saved
 masks wikitext markup      ◀───── findings, suggestions,          claims findings, checks them against
 stores findings in the DB          meanings, translations          the current page, saves with OAuth
```

- **`engine/`** is the KurdiSpell engine (`KurdiSpell.Core`), its tests and its open dictionary data
  (Wîkîferheng, Kurdish Wikipedia title names). `engine/VERSION` names the engine release it was
  copied from with `scripts/sync-engine.sh`.
- **`checker/Imla.Checker`** is a small .NET 8 console program around the engine. It reads one JSON
  request per line on stdin (`{"id": "1", "text": "..."}`) and answers one JSON line with the unknown
  words, their offsets, up to five suggestions and a confidence grade (high: a word-list rule or only
  marks such as i/î; medium: one edit; low: names, italics, far guesses). Each suggestion carries a
  short Wîkîferheng meaning, and with the Weqf dictionary up to three of the Weqf's Turkish, English
  and Persian translations. Only unknown words are reported: writing rules (spacing, quotes, numbers)
  and words with two accepted spellings are left alone.
- **`imla/wikitext.py`** masks everything that is not prose (templates, references, file and category
  links, link targets, quotations, code, comments) without moving any character, so the checker's
  offsets point straight into the wikitext. Words that touch markup are left out, so every fix is a
  plain text replacement.
- **The scan** (`flask --app imla scan`) stores findings in a database (SQLite locally, ToolsDB on
  Toolforge). Pages with the most sure findings come first.
- **The web app** claims a list of 10 or 20 findings for one editor, or an endless list ("Bêsînor") that claims 30 at a time, drops any word that has
  already changed on the wiki, and after the last word of a page (or when the editor ends the list)
  shows that page's changes. Nothing is written until the editor presses "Qeyd bike"; "Qeyd neke"
  leaves the page alone and puts its words back in the list. "Qeyd bike" saves the page as one edit. The
  edit is made against the current revision (`baserevid`), each word is found again by its
  surroundings, and if the page changed in a way that moved a word, nothing is saved and the
  "Rûpel piştî kontrolê hatiye guhartin" screen is shown.
- **Decisions** (word, suggestion offered, replacement, outcome, confidence) are logged without user
  names. A word marked "Ev kelîme rast e" is not shown again for that page.
- **Contributions** (words fixed, pages, words marked correct or skipped) are counted per editor and day
  under a keyed hash of the user name, like the translation limit, and shown on the home screen and at
  the end of a list. In a dry run they are kept in the session only. A new `IMLA_SECRET_KEY` starts
  the counts again.
- **Light or dark colours** follow the system until the editor picks one with the switch; the choice
  is kept in the `imla_theme` cookie.
- **Pictures** (the logo, favicon, step icons and the "kitab → kitêb" example) are inline SVG and CSS;
  the page loads nothing from other sites. The example stays still when the system asks for reduced motion.

### Why the checker runs in the scan job, not in the web app

Toolforge's build service makes an image with one language (Python *or* .NET, plus Node). The web
app only needs the stored findings, so it stays a plain Python image. The scan job runs in the same
image and starts a self-contained Linux build of the checker that CI publishes as a release and that
is installed in the tool's home folder.

## Layout

| Path | Contents |
|---|---|
| `imla/` | Flask app: screens (`views.py`), sign-in (`auth.py`), storage (`db.py`), scanning (`scan.py`, `wikitext.py`, `checker.py`), saving (`fixes.py`, `mediawiki.py`), text (`i18n.py`) |
| `checker/Imla.Checker/` | .NET 8 checker program (`PageChecker.cs`, `Program.cs`) and its publish scripts |
| `checker/Imla.Checker.Tests/` | xUnit tests for the checker |
| `engine/` | KurdiSpell engine, its tests and its open dictionary data |
| `tests/` | pytest tests, a small sample dump and a made-up Weqf-format sample |
| `scripts/` | `sync-engine.sh` (refreshes `engine/`), `check-public.sh` (run by CI) |
| `toolforge/` | jobs file and the checker install script |
| `Procfile`, `requirements.txt`, `service.template` | Toolforge build service files |

## Running it locally

Needs Python 3.11+ and the .NET 8 SDK.

```bash
git clone https://github.com/wikihezku/kontrola-imlaye.git
cd kontrola-imlaye
python -m venv .venv
. .venv/bin/activate            # Windows: .venv\Scripts\activate
pip install -r requirements-dev.txt
dotnet build -c Release checker/Imla.Checker
```

Development mode signs you in without OAuth and never writes to the wiki:

```bash
export IMLA_DEV_LOGIN=1 IMLA_DRY_RUN=1 IMLA_SECURE_COOKIES=0
flask --app imla scan --dump tests/fixtures/sample-dump.xml     # or --random 50, --titles "Mêrdîn|Amed"
flask --app imla run
```

On Windows PowerShell set the variables with `$env:IMLA_DEV_LOGIN = "1"` and so on.
Open http://127.0.0.1:5000, press the sign-in button and start a round.
`flask --app imla stats` prints counts of findings and decisions.

Tests:

```bash
dotnet test engine/tests/KurdiSpell.Core.Tests
dotnet test checker/Imla.Checker.Tests
pytest
scripts/check-public.sh
```

## The Weqf dictionary

The Weqfa Mezopotamyayê dictionary is used with the foundation's permission. Its files are not
part of this repository (`.gitignore` keeps `ku_mezopotamya.*`, `*.trans` and `weqf/` out, and
`scripts/check-public.sh` fails if one is added). On Toolforge they sit in a folder in the tool's
home that only the tool's maintainers can open, and the scan job uses them when `IMLA_WEQF_DIR`
points there; without it the checker uses Wîkîferheng.

The folder holds `ku_mezopotamya.aff` and `.dic` (needed), `ku_mezopotamya.trans` (translations,
shown when present), and `.reasons`, `.disputed`, `.wiki`, `.alias`, `.lower`, `.nominal`,
`.masculine`, `.light`, `.compound` (used when present).

The translations are never offered in bulk:

- they are looked up only for the suggestions of a finding, at most three per suggestion, and stored
  with that finding in the tool's database;
- they are shown only to signed-in editors, one finding at a time, with no API, export or JSON route;
- each editor sees translations for at most `IMLA_TRANSLATION_LIMIT` findings a day (300 by default);
  after that the findings show without them. The count is kept per day under a keyed hash of the
  user name, and rows older than a day are removed;
- they are not written to logs or error pages and are not in any static file.

With the Weqf dictionary its correction rules apply with default settings, except -îy-
(partiyê → partîyê), which is off: Kurdish Wikipedia writes many words with -iy-. `IMLA_RULES_OFF`
sets the rules that are off (default `Correction.Iy`; `none` turns all of them on); the checker
names the known rules if one is misspelled.

The tests use a made-up sample in the same format (`tests/fixtures/weqf-sample`), not Weqf data.

## Configuration

Everything comes from environment variables; no secrets are kept in the repository.

| Variable | Default | Meaning |
|---|---|---|
| `IMLA_SECRET_KEY` | none (required) | Signs the session cookie and keys the daily translation count |
| `IMLA_DATABASE_URL` | `sqlite:///instance/imla.sqlite` | SQLAlchemy URL; ToolsDB: `mysql+pymysql://USER:PASS@tools.db.svc.wikimedia.cloud/USER__imla?charset=utf8mb4` (USER and PASS from `~/replica.my.cnf`) |
| `IMLA_OAUTH_KEY`, `IMLA_OAUTH_SECRET` | none | OAuth 1.0a consumer token |
| `IMLA_OAUTH_MWURI` | `https://meta.wikimedia.org/w/index.php` | Where the consumer is registered |
| `IMLA_WIKI_API`, `IMLA_WIKI_URL` | ku.wikipedia.org | The wiki that is read and edited |
| `IMLA_EDIT_TAG` | empty | Change tag for edits (for example `KurdiSpell`); a wiki admin must create it on Special:Tags first |
| `IMLA_MIN_CONFIDENCE` | `2` | `2` shows only sure findings, `1` also one-letter fixes |
| `IMLA_CHECKER_CMD` | the local build | Command that starts the checker, for example `/data/project/kontrola-imlaye/checker/imla-checker --data /data/project/kontrola-imlaye/checker/data` |
| `IMLA_WEQF_DIR` | none | Folder with the Weqf dictionary files; without it Wîkîferheng is used |
| `IMLA_RULES_OFF` | `Correction.Iy` | Weqf correction rules that are off, comma separated; `none` turns all of them on |
| `IMLA_TRANSLATION_LIMIT` | `300` | Findings per editor and day shown with Weqf translations |
| `IMLA_USER_AGENT` | `KontrolaImlaye/0.1 (...)` | User agent for API requests |
| `IMLA_DEV_LOGIN` | off | Sign-in without OAuth, under any name (no Wikimedia account) |
| `IMLA_DRY_RUN` | off | Send no edits to the wiki and store no decisions: a trial mode |

## Deploying to Toolforge

The tool is `kontrola-imlaye`; its home is `/data/project/kontrola-imlaye`. Toolforge builds one
Python image from this repository for both the web app and the scan jobs; the checker comes from a
release that CI builds.

1. **Publish the checker.** Push a tag such as `v0.1.0`; CI (`.github/workflows/ci.yml`) builds the
   self-contained Linux checker and attaches `imla-checker-linux-x64.tar.gz` to a release.
2. **Register an OAuth 1.0a consumer** on Meta-Wiki at Special:OAuthConsumerRegistration/propose:
   callback `https://kontrola-imlaye.toolforge.org/oauth-callback`, grant "Edit existing pages",
   project `kuwiki` (or all projects). Keep the consumer key and secret for step 5.
3. **Log in and become the tool:**
   ```bash
   ssh <shell-name>@login.toolforge.org
   become kontrola-imlaye
   ```
4. **Create the ToolsDB database:** `sql tools`, then `CREATE DATABASE <USER>__imla;` where `<USER>`
   is the `user` in `~/replica.my.cnf`.
5. **Set the environment** (`toolforge envvars create NAME` asks for the value without showing it):
   ```bash
   toolforge envvars create IMLA_SECRET_KEY        # a long random string: python3 -c 'import secrets; print(secrets.token_hex(32))'
   toolforge envvars create IMLA_OAUTH_KEY         # consumer key from step 2
   toolforge envvars create IMLA_OAUTH_SECRET      # consumer secret from step 2
   toolforge envvars create IMLA_DATABASE_URL      # mysql+pymysql://USER:PASS@tools.db.svc.wikimedia.cloud/USER__imla?charset=utf8mb4
   toolforge envvars create IMLA_CHECKER_CMD       # /data/project/kontrola-imlaye/checker/imla-checker --data /data/project/kontrola-imlaye/checker/data
   ```
6. **Install the checker** from the release of step 1:
   ```bash
   curl -fsSLO https://raw.githubusercontent.com/wikihezku/kontrola-imlaye/main/toolforge/install-checker.sh
   bash install-checker.sh https://github.com/wikihezku/kontrola-imlaye/releases/download/v0.1.0/imla-checker-linux-x64.tar.gz
   ```
   It ends by printing `{"ready":true,"source":"wikiferheng"}`.
7. **Add the Weqf dictionary** (optional). As the tool, make a folder only maintainers can open:
   `mkdir -p ~/weqf && chmod 2770 ~/weqf`. From PowerShell on your computer, in the folder that holds
   the `ku_mezopotamya.*` files:
   ```powershell
   scp ku_mezopotamya.* <shell-name>@login.toolforge.org:/data/project/kontrola-imlaye/weqf/
   ```
   Then, as the tool: `chmod -R o-rwx ~/weqf` and `toolforge envvars create IMLA_WEQF_DIR` with the
   value `/data/project/kontrola-imlaye/weqf`. Check it with
   `IMLA_WEQF_DIR=~/weqf ~/checker/imla-checker --data ~/checker/data <<< '{"ping":true}'`, which
   prints `"source":"mezopotamya"`.
8. **Build and start the web app:**
   ```bash
   toolforge build start https://github.com/wikihezku/kontrola-imlaye.git
   toolforge webservice start
   ```
9. **Scan.** A first scan, then the schedule:
   ```bash
   toolforge jobs run first-scan --image tool-kontrola-imlaye/tool-kontrola-imlaye:latest --command "scan --random 500" --mount all --wait
   toolforge jobs load toolforge/jobs.yaml
   ```
   The jobs scan the twice-monthly dump and 1000 random articles every Monday. The scan prints
   which dictionary it used (`"source": "mezopotamya"` or `"wikiferheng"`).

After a code change: `toolforge build start …` again, then `toolforge webservice restart`. After an
engine change: a new tag (step 1) and step 6 with its release URL.

## Licences

The code in this repository, the engine included, is under the MIT licence (`LICENSE`).
Wîkîferheng dictionary data: CC BY-SA 4.0 (`engine/data/wikiferheng/LICENSE`). Kurdish Wikipedia
title names: CC BY-SA 4.0 (`engine/data/wikipedia/SOURCE.md`). The Weqf dictionary is not part of
this repository.
