#!/usr/bin/env python3
"""Verifica cruces entre enlaces en un diagrama de casos de uso PlantUML (SVG).

Uso: python check_usecases.py diagrama.svg
Reporta cruces detectados (informativo/advertencia si son inevitables en casos compartidos)
y falla si no se detectan enlaces en el SVG.
"""
import re
import sys

ENDPOINT_EPS = 2.0


def sample_cubic(p0, p1, p2, p3, steps=8):
    pts = []
    for i in range(1, steps + 1):
        t = i / steps
        mt = 1.0 - t
        x = mt**3 * p0[0] + 3 * mt**2 * t * p1[0] + 3 * mt * t**2 * p2[0] + t**3 * p3[0]
        y = mt**3 * p0[1] + 3 * mt**2 * t * p1[1] + 3 * mt * t**2 * p2[1] + t**3 * p3[1]
        pts.append((x, y))
    return pts


def points_of(d):
    tokens = re.findall(r"[MCLQHVZmclqhvz]|-?\d+(?:\.\d+)?", d)
    pts = []
    cmd = None
    i = 0
    cur = (0.0, 0.0)
    while i < len(tokens):
        if re.match(r"[A-Za-z]", tokens[i]):
            cmd = tokens[i]
            i += 1
            if cmd in ("Z", "z"):
                continue
        if cmd == "M":
            cur = (float(tokens[i]), float(tokens[i + 1]))
            pts.append(cur)
            i += 2
            cmd = "L"
        elif cmd == "L":
            cur = (float(tokens[i]), float(tokens[i + 1]))
            pts.append(cur)
            i += 2
        elif cmd == "H":
            cur = (float(tokens[i]), cur[1])
            pts.append(cur)
            i += 1
        elif cmd == "V":
            cur = (cur[0], float(tokens[i]))
            pts.append(cur)
            i += 1
        elif cmd == "C":
            p1 = (float(tokens[i]), float(tokens[i + 1]))
            p2 = (float(tokens[i + 2]), float(tokens[i + 3]))
            p3 = (float(tokens[i + 4]), float(tokens[i + 5]))
            pts.extend(sample_cubic(cur, p1, p2, p3))
            cur = p3
            i += 6
        elif cmd == "Q":
            p1 = (float(tokens[i]), float(tokens[i + 1]))
            p2 = (float(tokens[i + 2]), float(tokens[i + 3]))
            pts.append(p1)
            pts.append(p2)
            cur = p2
            i += 4
        else:
            i += 1
    return pts


def ccw(a, b, c):
    return (c[1] - a[1]) * (b[0] - a[0]) - (b[1] - a[1]) * (c[0] - a[0])


def dist(a, b):
    return ((a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2) ** 0.5


def intersect(s1, s2):
    a, b = s1
    c, d = s2
    if min(dist(a, c), dist(a, d), dist(b, c), dist(b, d)) < ENDPOINT_EPS:
        return False
    return ccw(a, b, c) * ccw(a, b, d) < 0 and ccw(c, d, a) * ccw(c, d, b) < 0


def attr(tag, name):
    m = re.search(r'\b' + name + r'="([^"]*)"', tag)
    return m.group(1) if m else None


def extract_links(svg):
    links = {}
    # PlantUML 2.18 emits `link A to B--><path ... id="A-B" fill="none" .../>`
    for m in re.finditer(r"link\s+[^-].*?-->\s*(?:<g[^>]*>\s*)?(<path [^>]*>)", svg, re.S):
        tag = m.group(1)
        lid, d = attr(tag, "id"), attr(tag, "d")
        if lid and d and attr(tag, "fill") == "none":
            links[lid] = points_of(d)
    # Fallback for older PlantUML versions using `id="link_..."` or `-to-`/`-backto-`
    if not links:
        for tag in re.findall(r"<path [^>]*>", svg):
            lid, d = attr(tag, "id"), attr(tag, "d")
            if not lid or not d or attr(tag, "fill") != "none":
                continue
            if lid.startswith("link_") or "-to-" in lid or "-backto-" in lid:
                links[lid] = points_of(d)
    return links


def main(path):
    svg = open(path, encoding="utf-8").read()
    links = extract_links(svg)
    if not links:
        print("ERROR: no se detectaron enlaces en el SVG")
        return 1

    crossings = []
    ids = list(links)
    for i, a in enumerate(ids):
        segs_a = list(zip(links[a], links[a][1:]))
        for b in ids[i + 1:]:
            segs_b = list(zip(links[b], links[b][1:]))
            for s1 in segs_a:
                for s2 in segs_b:
                    if intersect(s1, s2):
                        crossings.append(f"CRUCE: {a} x {b}")

    crossings = sorted(set(crossings))
    print(f"enlaces analizados: {len(links)}  cruces: {len(crossings)}")
    for c in crossings:
        print(c)
    print("OK: sin cruces" if not crossings else "AVISO: revisa visualmente si estos cruces son evitables")
    return 0


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    sys.exit(main(sys.argv[1]))
