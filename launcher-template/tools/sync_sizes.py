import json, os, re, subprocess

jq = '.[] | {tag: .tag_name, name: .assets[0].name, size: .assets[0].size, url: .assets[0].browser_download_url, updatedAt: .assets[0].updated_at}'
out = subprocess.check_output(["gh", "api", "repos/RickyDzm/PS-2-NATIVE-PC/releases?per_page=50", "--jq", jq], text=True)
rels = [json.loads(l) for l in out.splitlines() if l.strip()]
by_base = {re.sub(r"-v[\d.]+$", "", r["tag"]): r for r in rels if r.get("tag")}

hub_path = r"D:\PS 2 NATIVE\ps2-native-recomp\launcher-template\GameHub.cs"
txt = open(hub_path, encoding="utf-8").read()
diffs = 0

def chk(m):
    global diffs
    blk = m.group(0)
    t = re.search(r'Title\s*=\s*"([^"]+)"', blk).group(1)
    rt = re.search(r'ReleaseTag\s*=\s*"([^"]+)"', blk).group(1)
    sz = re.search(r'SizeLabel\s*=\s*"([^"]+)"', blk).group(1)
    base = re.sub(r"-v[\d.]+$", "", rt)
    r = by_base.get(base)
    if r:
        want = f"{r['size'] / (1024 * 1024):.1f} MB"
        if sz != want:
            print(f"DIFF {t}: {sz!r} -> {want!r}")
            diffs += 1
        blk = re.sub(r'(SizeLabel\s*=\s*")[^"]+(")', rf"\g<1>{want}\g<2>", blk)
    return blk

new_txt = re.sub(r"new CatalogGame\s*\{[^}]+\}", chk, txt)
if new_txt != txt:
    open(hub_path, "w", encoding="utf-8", newline="\n").write(new_txt)
    print(f"UPDATED GameHub.cs ({diffs} diff(s))")
else:
    print("ALL SIZELABELS ALREADY EXACT")

# Also update main README.md ZIP sizes for the 8 upgraded banners
rm_path = r"D:\PS 2 NATIVE\ps2-native-recomp\README.md"
rm = open(rm_path, encoding="utf-8").read()
rm_diffs = 0
for base, r in by_base.items():
    if base == "ps2-native-hub":
        continue
    mb = f"{r['size'] / (1024 * 1024):.2f} MB"
    pat = rf"(\[)\d+\.\d+ MB(\]\(https://github\.com/RickyDzm/PS-2-NATIVE-PC/releases/download/{re.escape(r['tag'])}/[^\)]+\))"
    new_rm, n = re.subn(pat, rf"\g<1>{mb}\g<2>", rm)
    if new_rm != rm:
        print(f"README DIFF {base}: -> {mb}")
        rm = new_rm
        rm_diffs += 1
if rm_diffs:
    open(rm_path, "w", encoding="utf-8", newline="\n").write(rm)
    print(f"UPDATED README.md ({rm_diffs} diff(s))")
else:
    print("ALL README SIZES ALREADY EXACT")
