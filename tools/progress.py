#!/usr/bin/env python3
"""Recalcule le tableau de bord de docs/04-plan-detaille.md.

Usage : python3 tools/progress.py

Compte, pour chaque section "## M<n>." et "## Pistes externes" :
  - les tâches    : lignes "- [ ] **M1.2.3** ..." ou "- [ ] **X1** ..."
  - les critères  : lignes "- [ ] **CS-M1.2** ..."
et lit l'estimation dans la ligne "**Estimation** : 9,5 j".
Ne modifie que le bloc entre les marqueurs DASHBOARD:START et DASHBOARD:END.
"""
import re
import sys
from pathlib import Path

PLAN = Path(__file__).resolve().parent.parent / "docs" / "04-plan-detaille.md"
START, END = "<!-- DASHBOARD:START -->", "<!-- DASHBOARD:END -->"

H2 = re.compile(r"^## (M\d+)\. (.+)$|^## (Pistes externes)")
TASK = re.compile(r"^- \[( |x|X)\] \*\*(M\d+\.\d+\.\d+|X\d+)\*\*")
CRIT = re.compile(r"^- \[( |x|X)\] \*\*CS-")
EST = re.compile(r"\*\*Estimation\*\* : ([\d,\.]+) j")


def parse(lines):
    sections, cur = [], None
    for line in lines:
        m = H2.match(line)
        if m:
            if m.group(1):
                cur = {"id": m.group(1), "title": m.group(2).split(" *(")[0].strip(),
                       "t": [0, 0], "c": [0, 0], "est": 0.0}
            else:
                cur = {"id": "Ext.", "title": "Pistes externes",
                       "t": [0, 0], "c": [0, 0], "est": 0.0}
            sections.append(cur)
            continue
        if line.startswith("## "):
            cur = None
            continue
        if cur is None:
            continue
        e = EST.search(line)
        if e:
            cur["est"] = float(e.group(1).replace(",", "."))
        t = TASK.match(line)
        if t:
            cur["t"][1] += 1
            cur["t"][0] += t.group(1) in "xX"
        c = CRIT.match(line)
        if c:
            cur["c"][1] += 1
            cur["c"][0] += c.group(1) in "xX"
    return sections


def status(s):
    done = s["t"][0] + s["c"][0]
    total = s["t"][1] + s["c"][1]
    if total and done == total:
        return "✅ Terminé"
    return "🟦 En cours" if done else "⬜ À faire"


def fmt(x):
    return f"{x:g}".replace(".", ",")


def render(sections):
    rows = ["| Jalon | Intitulé | Statut | Tâches | Critères de sortie | Estimation |",
            "|---|---|---|---|---|---|"]
    tt = [0, 0]
    ct = [0, 0]
    est = 0.0
    for s in sections:
        crit = f"{s['c'][0]}/{s['c'][1]}" if s["c"][1] else "n/a"
        rows.append(f"| **{s['id']}** | {s['title']} | {status(s)} | "
                    f"{s['t'][0]}/{s['t'][1]} | {crit} | {fmt(s['est'])} j |")
        tt[0] += s["t"][0]; tt[1] += s["t"][1]
        ct[0] += s["c"][0]; ct[1] += s["c"][1]
        est += s["est"]
    pct = round(100 * (tt[0] + ct[0]) / max(1, tt[1] + ct[1]))
    rows.append(f"| **Total** |  | **{pct} %** | **{tt[0]}/{tt[1]}** | "
                f"**{ct[0]}/{ct[1]}** | **{fmt(est)} j** (≈ {fmt(round(est / 5, 1))} sem.) |")
    return "\n".join(rows)


def main():
    text = PLAN.read_text(encoding="utf-8")
    if START not in text or END not in text:
        sys.exit("Marqueurs de tableau de bord introuvables.")
    sections = parse(text.splitlines())
    block = f"{START}\n{render(sections)}\n{END}"
    new = re.sub(re.escape(START) + r".*?" + re.escape(END), lambda _: block, text, flags=re.S)
    PLAN.write_text(new, encoding="utf-8")
    print(render(sections))


if __name__ == "__main__":
    main()
