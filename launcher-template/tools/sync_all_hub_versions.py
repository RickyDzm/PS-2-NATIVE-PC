import json, os, re, subprocess

jq = '.[] | {tag: .tag_name, name: .assets[0].name, size: .assets[0].size, updatedAt: .assets[0].updated_at}'
out = subprocess.check_output(["gh", "api", "repos/RickyDzm/PS-2-NATIVE-PC/releases?per_page=50", "--jq", jq], text=True)
rels = [json.loads(line) for line in out.splitlines() if line.strip()]
by_base = {re.sub(r"-v[\d.]+$", "", r["tag"]): r for r in rels if r.get("tag")}

cs = open(r"D:\PS 2 NATIVE\ps2-native-recomp\launcher-template\GameHub.cs", encoding="utf-8").read()
blocks = re.findall(r'Title\s*=\s*"([^"]+)".*?Serial\s*=\s*"([^"]+)".*?ReleaseTag\s*=\s*"([^"]+)"', cs, re.S)
serial_to_base = {s: re.sub(r"-v[\d.]+$", "", t) for _, s, t in blocks}

games_dir = r"D:\PS 2 NATIVE\Games"
ok = 0
for folder in sorted(os.listdir(games_dir)):
    fp = os.path.join(games_dir, folder)
    gj = os.path.join(fp, "game.json")
    if not os.path.isfile(gj):
        print("NO game.json:", folder)
        continue
    serial = json.load(open(gj, encoding="utf-8"))["serial"]
    base = serial_to_base.get(serial)
    rel = by_base.get(base)
    if not rel:
        print("MISSING REL:", folder, serial, base)
        continue
    out = os.path.join(fp, ".hub_version.json")
    with open(out, "w", encoding="utf-8") as f:
        json.dump({"tag": rel["tag"], "name": rel["name"], "size": rel["size"], "updatedAt": rel["updatedAt"]}, f)
    ok += 1
    print(f"SYNCED {ok:2d}: {folder:<38} -> {rel['tag']} ({rel['size']} bytes)")
print(f"TOTAL SYNCED: {ok}/{ok}")
