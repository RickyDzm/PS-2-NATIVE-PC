import json, os, re, subprocess, zipfile, glob

ROOT = r"D:\PS 2 NATIVE"
REPO = os.path.join(ROOT, "ps2-native-recomp")
GAMES_DIR = os.path.join(ROOT, "Games")
REL_DIR = os.path.join(ROOT, "Releases")

def fetch_gh_releases():
    jq = '.[] | {tag: .tag_name, name: .assets[0].name, size: .assets[0].size, url: .assets[0].browser_download_url, updatedAt: .assets[0].updated_at}'
    r = subprocess.run(["gh", "api", "repos/RickyDzm/PS-2-NATIVE-PC/releases?per_page=50", "--jq", jq], text=True, capture_output=True)
    if r.returncode != 0:
        raise RuntimeError(r.stderr.strip())
    return [json.loads(l) for l in r.stdout.splitlines() if l.strip()]

issues = []
warnings = []

print("=== 1. LOCAL ROOT ===")
for fn in ["PS2 Native Hub.exe", "creator_logo.png"]:
    p = os.path.join(ROOT, fn)
    if not os.path.isfile(p):
        issues.append(f"ROOT MISSING: {fn}")
    else:
        print(f"OK {fn}: {os.path.getsize(p)} bytes")

print("\n=== 2. GAMES FOLDERS ===")
game_folders = sorted(d for d in os.listdir(GAMES_DIR) if os.path.isdir(os.path.join(GAMES_DIR, d)))
print(f"Count: {len(game_folders)}")
local_by_serial = {}

for folder in game_folders:
    gp = os.path.join(GAMES_DIR, folder)
    req = [
        "game.json", "launcher_settings.json", ".hub_version.json",
        "creator_logo.png", os.path.join("bin", "ps2run.exe"),
        os.path.join("game", "banner.jpg"), os.path.join("game", "icon.ico"),
        os.path.join("game", "cheats.pnach"), os.path.join("game", "cheats_disabled.txt"),
    ]
    for r in req:
        if not os.path.isfile(os.path.join(gp, r)):
            issues.append(f"[{folder}] missing {r}")
    launchers = [f for f in os.listdir(gp) if f.lower().endswith("launcher.exe")]
    if len(launchers) != 1:
        issues.append(f"[{folder}] expected 1 launcher exe, found: {launchers}")
    if not os.path.isfile(os.path.join(gp, "game", "keys.ini")):
        warnings.append(f"[{folder}] missing game/keys.ini")

    try:
        gj = json.load(open(os.path.join(gp, "game.json"), encoding="utf-8-sig"))
        serial = gj["serial"]
        local_by_serial[serial] = (folder, launchers[0] if launchers else None, gj)
        iso = gj.get("defaultIso", "")
        if iso and not os.path.isfile(iso):
            warnings.append(f"[{folder}] defaultIso not found: {iso}")
    except Exception as e:
        issues.append(f"[{folder}] bad game.json: {e}")

    try:
        ls = json.load(open(os.path.join(gp, "launcher_settings.json"), encoding="utf-8-sig"))
    except Exception as e:
        issues.append(f"[{folder}] bad launcher_settings.json: {e}")

    try:
        hv = json.load(open(os.path.join(gp, ".hub_version.json"), encoding="utf-8-sig"))
    except Exception as e:
        issues.append(f"[{folder}] bad .hub_version.json: {e}")

    # Check cheats.pnach sections vs cheats_disabled.txt
    pnach_p = os.path.join(gp, "game", "cheats.pnach")
    dis_p = os.path.join(gp, "game", "cheats_disabled.txt")
    if os.path.isfile(pnach_p):
        txt = open(pnach_p, encoding="utf-8", errors="replace").read()
        secs = re.findall(r"^\[([^\]]+)\]", txt, re.M)
        if os.path.isfile(dis_p):
            dis = [l.strip() for l in open(dis_p, encoding="utf-8", errors="replace") if l.strip()]
            extra = [d for d in dis if d not in secs]
            if extra:
                warnings.append(f"[{folder}] cheats_disabled.txt has unknown section(s): {extra}")

print(f"Parsed {len(local_by_serial)} serials")

print("\n=== 3. RELEASES ZIPS ===")
zips = sorted(glob.glob(os.path.join(REL_DIR, "*.zip")))
print(f"Count: {len(zips)}")
for zp in zips:
    bn = os.path.basename(zp)
    try:
        with zipfile.ZipFile(zp, "r") as zf:
            bad = zf.testzip()
            if bad:
                issues.append(f"[ZIP {bn}] corrupt entry: {bad}")
            names = zf.namelist()
            leaked = [n for n in names if "/saves/" in n or n.endswith(".hub_version.json") or n.endswith(".hub_user_state.json") or n.endswith("launcher_settings.json")]
            if leaked:
                issues.append(f"[ZIP {bn}] leaked files: {leaked[:3]}")
    except Exception as e:
        issues.append(f"[ZIP {bn}] failed to open: {e}")

print("\n=== 4. CODE CONSISTENCY (GameHub.cs, GameLauncher.cs, publish_update.ps1, README.md) ===")
hub_cs = open(os.path.join(REPO, "launcher-template", "GameHub.cs"), encoding="utf-8").read()
hub_entries = re.findall(
    r'Title\s*=\s*"([^"]+)".*?Serial\s*=\s*"([^"]+)".*?Tag\s*=\s*"([^"]+)".*?ReleaseTag\s*=\s*"([^"]+)".*?SizeLabel\s*=\s*"([^"]+)".*?DownloadUrl\s*=\s*"([^"]+)".*?ReleaseUrl\s*=\s*"([^"]+)"',
    hub_cs, re.S
)
print(f"GameHub.cs entries: {len(hub_entries)}")
hub_serials = {e[1] for e in hub_entries}
for s in local_by_serial:
    if s not in hub_serials:
        issues.append(f"[GameHub.cs] missing serial {s} ({local_by_serial[s][0]})")
for t, s, tag, rtag, szl, durl, rurl in hub_entries:
    if s not in local_by_serial:
        warnings.append(f"[GameHub.cs] serial {s} ({t}) not in local Games/")

gl_cs = open(os.path.join(REPO, "launcher-template", "GameLauncher.cs"), encoding="utf-8").read()
for s, (folder, _, _) in local_by_serial.items():
    if s not in gl_cs:
        issues.append(f"[GameLauncher.cs] missing theme for serial {s} ({folder})")

pub_ps1 = open(os.path.join(REPO, "launcher-template", "publish_update.ps1"), encoding="utf-8").read()
pub_entries = re.findall(r'Slug\s*=\s*"([^"]+)".*?Base\s*=\s*"([^"]+)".*?TagBase\s*=\s*"([^"]+)".*?Launcher\s*=\s*"([^"]+)"', pub_ps1)
print(f"publish_update.ps1 entries: {len(pub_entries)}")
pub_by_base = {b: (sl, tb, la) for sl, b, tb, la in pub_entries}
for folder in game_folders:
    if folder not in pub_by_base:
        issues.append(f"[publish_update.ps1] missing Base='{folder}'")
    else:
        _, _, la = pub_by_base[folder]
        if not os.path.isfile(os.path.join(GAMES_DIR, folder, la)):
            issues.append(f"[publish_update.ps1] launcher mismatch for '{folder}': {la}")

readme = open(os.path.join(REPO, "README.md"), encoding="utf-8").read()
readme_urls = set(re.findall(r"https://github\.com/RickyDzm/PS-2-NATIVE-PC/releases/download/[^\s\)\"]+", readme))
print(f"README.md download URLs: {len(readme_urls)}")

print("\n=== 5. GITHUB RELEASES CROSS-CHECK ===")
if True:
    rels = fetch_gh_releases()
    by_tag = {r["tag"]: r for r in rels}
    print(f"GitHub releases fetched: {len(rels)}")

    # Check GameHub.cs URLs & sizes vs GitHub
    for t, s, tag, rtag, szl, durl, rurl in hub_entries:
        base = re.sub(r"-v[\d.]+$", "", rtag)
        # Find latest matching tag on GH
        matched = [r for r in rels if re.sub(r"-v[\d.]+$", "", r["tag"]) == base]
        if not matched:
            issues.append(f"[GH] no release for GameHub entry {t} ({rtag})")
            continue
        r = matched[0]
        if r["tag"] != rtag:
            warnings.append(f"[GameHub.cs] stale ReleaseTag for {t}: {rtag} (GH has {r['tag']})")
        if not durl.endswith("/" + r["url"].split("/")[-1]):
            issues.append(f"[GameHub.cs] DownloadUrl mismatch for {t}:\n  Hub: {durl}\n  GH:  {r['url']}")
        actual_mb = r["size"] / (1024 * 1024)
        m = re.match(r"([\d.]+)\s*MB", szl)
        if m:
            diff = abs(float(m.group(1)) - actual_mb)
            if diff > 0.25:
                warnings.append(f"[GameHub.cs] SizeLabel mismatch for {t}: '{szl}' vs actual {actual_mb:.2f} MB")
        # Check local .hub_version.json matches GH
        if s in local_by_serial:
            folder = local_by_serial[s][0]
            hv = json.load(open(os.path.join(GAMES_DIR, folder, ".hub_version.json"), encoding="utf-8-sig"))
            if hv.get("tag") != r["tag"] or hv.get("size") != r["size"] or hv.get("name") != r["name"]:
                issues.append(f"[.hub_version.json] mismatch for {folder}: local={hv} vs GH tag={r['tag']} name={r['name']} size={r['size']}")

    # Check README download URLs exist on GH
    gh_urls = {r["url"] for r in rels if r.get("url")}
    for u in sorted(readme_urls):
        if u not in gh_urls:
            issues.append(f"[README.md] broken/mismatched download URL: {u}")

    # Check all 26 game branches (clean 3-file tree + valid download URLs)
    branches = [
        b for b in subprocess.check_output(
            ["git", "-C", REPO, "for-each-ref", "--format=%(refname:short)", "refs/heads"], text=True
        ).splitlines() if b != "main"
    ]
    print(f"Game branches checked: {len(branches)}")
    for b in sorted(branches):
        files = subprocess.check_output(["git", "-C", REPO, "ls-tree", "-r", "--name-only", b], text=True).splitlines()
        if sorted(files) != ["README.md", "docs/banner.jpg", "docs/launcher.png"]:
            warnings.append(f"[branch {b}] unexpected tree files: {files}")
        b_rm = subprocess.check_output(["git", "-C", REPO, "show", f"{b}:README.md"], text=True, encoding="utf-8", errors="replace")
        for bu in set(re.findall(r"https://github\.com/RickyDzm/PS-2-NATIVE-PC/releases/download/[^\s\)\"]+", b_rm)):
            if bu not in gh_urls:
                issues.append(f"[branch {b} README.md] broken/mismatched download URL: {bu}")

print("\n=== SUMMARY ===")
print(f"ISSUES:   {len(issues)}")
for x in issues:
    print("  [ERROR]", x)
print(f"WARNINGS: {len(warnings)}")
for x in warnings:
    print("  [WARN] ", x)
